// TimeLight Real Sword Sparks: 3D ballistic physics, blade-fan scatter, carbon-steel oxidation forks,
// terrain ground ricochet, dynamic 3D point-light flash pool, and live test duel choreographer.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
#if !CHECKS_STANDALONE
using Meitou.Data.World;
#endif

namespace TimeLightSparks
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct SparkInstance
    {
        public Vector4 PosKind;     // xyz camera-relative pos, w kind (0=streak, 1=flash, 2=ember)
        public Vector4 AxisSize;    // xyz velocity/tangent/spin, w width or radius
        public Vector4 ColorHdr;    // rgb linear HDR intensity*tint, a normalized life [0..1]
        public Vector4 Params;      // per-kind shader parameters
    }

    internal enum ClashStyle
    {
        SwordParry = 0,
        HeavyClash = 1,
        ArmorGlint = 2,
        RobotArc = 3
    }

    internal sealed class SparkSimulation
    {
        public const int MaxStreaks = 2400;
        public const int MaxFlashes = 48;
        public const int MaxLights = 24;
        public const int MaxInstances = MaxStreaks + MaxFlashes;

        private struct StreakParticle
        {
            public bool Alive;
            public bool IsEmber;
            public bool CanFork;
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 Tint;
            public float Age;
            public float MaxLife;
            public float Width;
            public float HdrGain;
            public float Seed;
            public float Taper;
            public float ForkAt;
            public int Bounces;
        }

        private struct ClashFlash
        {
            public bool Alive;
            public Vector3 Pos;
            public Vector3 Tangent;
            public Vector3 Tint;
            public float Age;
            public float Duration;
            public float Radius;
            public float PeakHdr;
            public float Rays;
            public float Spin;
            public float Anamorphic;
        }

        private struct ClashLight
        {
            public bool Alive;
            public Vector3 Pos;
            public Vector3 Colour;
            public float Age;
            public float Duration;
            public float PeakBrightness;
            public float Radius;
        }

        private struct ScheduledClash
        {
            public double FireAt;
            public Vector3 Pos;
            public Vector3 Normal;
            public Vector3 Tangent;
            public float Power;
            public ClashStyle Style;
        }

        private readonly StreakParticle[] _streaks = new StreakParticle[MaxStreaks];
        private readonly ClashFlash[] _flashes = new ClashFlash[MaxFlashes];
        private readonly ClashLight[] _lights = new ClashLight[MaxLights];
        private readonly List<ScheduledClash> _scheduled = new List<ScheduledClash>(16);
        private int _streakCursor;
        private int _flashCursor;
        private int _lightCursor;

        private readonly object _lock = new object();
        private uint _rngState = 0x9E3779B9u;
        private double _lastStepSec;
        private double _lastClashWall;
        private Vector3 _lastThrottlePos;

        public int ActiveStreaks { get; private set; }
        public int ActiveFlashes { get; private set; }
        public int ActiveLights { get; private set; }
        public long TotalClashesFired { get; private set; }
        public long TotalSparksSpawned { get; private set; }
        public long TotalCarbonForks { get; private set; }
        public long TotalGroundBounces { get; private set; }
        public Vector3 LastClashPos { get; private set; }

        private float NextFloat()
        {
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        private float Range(float min, float max) => min + (max - min) * NextFloat();

        private Vector3 RandomUnitVector()
        {
            float z = Range(-1f, 1f);
            float a = Range(0f, MathF.PI * 2f);
            float r = MathF.Sqrt(MathF.Max(0f, 1f - z * z));
            return new Vector3(r * MathF.Cos(a), z, r * MathF.Sin(a));
        }

        public void Clear()
        {
            lock (_lock)
            {
                Array.Clear(_streaks, 0, _streaks.Length);
                Array.Clear(_flashes, 0, _flashes.Length);
                Array.Clear(_lights, 0, _lights.Length);
                _scheduled.Clear();
                ActiveStreaks = 0;
                ActiveFlashes = 0;
                ActiveLights = 0;
            }
        }

        /// <summary>Spawn a full multi-layer sword clash: blinding HDR flash + ballistic fan streaks + carbon forks + embers + 3D dynamic light.</summary>
        public void SpawnClash(
            Vector3 worldPos,
            Vector3 impactNormal,
            Vector3 bladeTangent,
            float power,
            ClashStyle style,
            bool isNight)
        {
            var cfg = SparkConfig.Current;
            if (!cfg.On) return;

            float gScale = Math.Clamp(cfg.GlobalScale, 0.2f, 2.0f);
            float pwr = Math.Clamp(power * gScale, 0.20f, 2.8f);
            float nightMul = isNight ? cfg.NightBoost : 1.0f;

            // Spatial brawl throttle: keeps 1v1 duels 100% crisp while preventing 20v20 melee raids from strobing
            bool throttledFlash = false;
            if (cfg.ClashCooldownMs > 1f && style != ClashStyle.HeavyClash)
            {
                double dtMs = (_lastStepSec - _lastClashWall) * 1000.0;
                if (dtMs >= 0.0 && dtMs < cfg.ClashCooldownMs &&
                    Vector3.DistanceSquared(worldPos, _lastThrottlePos) < 42f * 42f)
                {
                    // Still allow subtle sparks, just suppress redundant overlapping flash + 3D light
                    throttledFlash = true;
                    pwr *= 0.55f;
                }
            }

            Vector3 nrm = impactNormal.LengthSquared() > 1e-4f ? Vector3.Normalize(impactNormal) : Vector3.UnitY;
            Vector3 tan = bladeTangent.LengthSquared() > 1e-4f ? Vector3.Normalize(bladeTangent) : Vector3.Normalize(new Vector3(Range(-1f, 1f), Range(-0.3f, 0.4f), Range(-1f, 1f)));
            Vector3 bitan = Vector3.Cross(nrm, tan);
            if (bitan.LengthSquared() < 1e-4f)
                bitan = Vector3.Cross(nrm, MathF.Abs(nrm.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
            bitan = Vector3.Normalize(bitan);
            tan = Vector3.Normalize(Vector3.Cross(bitan, nrm));

            // Style-based color tinting & energy shaping
            Vector3 flashTint = Vector3.One;
            Vector3 sparkTint = Vector3.One;
            Vector3 lightTint = SparkConfig.HexToLinearRgb(cfg.LightColorHex, new Vector3(0.32f, 0.68f, 1.0f));
            float countScale = pwr;
            float flashScale = pwr;

            switch (style)
            {
                case ClashStyle.HeavyClash:
                    countScale *= cfg.HeavyScale;
                    flashScale *= cfg.HeavyScale;
                    break;
                case ClashStyle.ArmorGlint:
                    countScale *= 0.60f;
                    flashScale *= 0.65f;
                    break;
                case ClashStyle.RobotArc:
                    // Electric sapphire/cyan arc burst for skeleton & robotic metal strikes!
                    flashTint = new Vector3(0.72f, 0.95f, 1.45f);
                    sparkTint = new Vector3(0.62f, 0.92f, 1.55f);
                    lightTint = new Vector3(0.20f, 0.64f, 1.35f);
                    countScale *= 1.15f;
                    flashScale *= 1.20f;
                    break;
            }

            lock (_lock)
            {
                TotalClashesFired++;
                LastClashPos = worldPos;
                if (!throttledFlash)
                {
                    _lastClashWall = _lastStepSec;
                    _lastThrottlePos = worldPos;
                }

                // Count currently live flashes to respect MaxActiveFlashes cap in massive raids
                int liveFlashCount = 0;
                for (int i = 0; i < MaxFlashes; i++)
                    if (_flashes[i].Alive) liveFlashCount++;

                // 1. Primary Blinding Arc-Flash + Optical Starburst + Anamorphic Blade Flare
                if (!throttledFlash && cfg.FlashIntensity > 0.05f && liveFlashCount < cfg.MaxActiveFlashes)
                {
                    ref ClashFlash f = ref _flashes[_flashCursor];
                    _flashCursor = (_flashCursor + 1) % MaxFlashes;
                    f.Alive = true;
                    f.Pos = worldPos;
                    f.Tangent = tan;
                    f.Tint = flashTint;
                    f.Age = 0f;
                    f.Duration = MathF.Max(0.02f, (cfg.FlashDurationMs / 1000f) * MathF.Sqrt(Math.Clamp(flashScale, 0.5f, 2.2f)));
                    f.Radius = cfg.FlashSize * Math.Clamp(0.68f + 0.34f * flashScale, 0.40f, 2.1f);
                    f.PeakHdr = cfg.FlashIntensity * flashScale * nightMul;
                    f.Rays = cfg.StarRays;
                    f.Spin = Range(0f, MathF.PI * 2f);
                    f.Anamorphic = cfg.AnamorphicStreak * Math.Clamp(gScale, 0.35f, 1.8f);
                }

                // 2. Real-Time 3D Dynamic Point Light (WorldLamps.Moving)
                if (!throttledFlash && cfg.DynamicLightOn && cfg.LightBrightness > 0.05f && liveFlashCount < cfg.MaxActiveFlashes)
                {
                    ref ClashLight l = ref _lights[_lightCursor];
                    _lightCursor = (_lightCursor + 1) % MaxLights;
                    l.Alive = true;
                    l.Pos = worldPos + new Vector3(0f, 1.5f, 0f);
                    l.Colour = lightTint;
                    l.Age = 0f;
                    l.Duration = MathF.Max(0.03f, cfg.LightDecayMs / 1000f);
                    l.PeakBrightness = cfg.LightBrightness * Math.Clamp(flashScale, 0.45f, 2.0f) * nightMul;
                    l.Radius = cfg.LightRadius * Math.Clamp(0.75f + 0.25f * flashScale, 0.55f, 1.8f);
                }

                // 3. Ballistic Velocity-Stretched Razor Sparks & Hot Cinders
                int total = Math.Clamp((int)MathF.Round(cfg.SparkCount * countScale), 0, 320);
                int emberCount = (int)MathF.Round(total * cfg.EmberRatio);
                int streakCount = total - emberCount;

                for (int i = 0; i < streakCount; i++)
                {
                    ref StreakParticle p = ref _streaks[_streakCursor];
                    _streakCursor = (_streakCursor + 1) % MaxStreaks;

                    // 70% spray out in a realistic blade-clash fan plane, 30% isotropic hot scatter
                    Vector3 dir;
                    if (NextFloat() < 0.70f)
                    {
                        float ang = Range(0f, MathF.PI * 2f);
                        float fanSpread = Range(-0.34f, 0.34f);
                        // Fan biased slightly upward so sparks arc dramatically over the fighters
                        dir = tan * MathF.Cos(ang) + bitan * MathF.Sin(ang) + nrm * (fanSpread + 0.16f);
                        dir = dir.LengthSquared() > 1e-4f ? Vector3.Normalize(dir) : RandomUnitVector();
                    }
                    else
                    {
                        dir = RandomUnitVector();
                        dir.Y = dir.Y * 0.85f + 0.22f;
                        dir = Vector3.Normalize(dir);
                    }

                    // Mix of ultra-fast razor darts and medium arcs
                    float speedBand = NextFloat();
                    float speedMul = speedBand < 0.25f ? Range(1.25f, 1.85f)
                                   : speedBand < 0.78f ? Range(0.55f, 1.25f)
                                                       : Range(0.25f, 0.58f);
                    float speed = cfg.SparkSpeed * speedMul * Math.Clamp(0.75f + 0.28f * pwr, 0.55f, 1.65f);

                    float lifeBase = cfg.LifetimeMs / 1000f;
                    p.Alive = true;
                    p.IsEmber = false;
                    p.Pos = worldPos + dir * Range(0.05f, 0.85f);
                    p.Vel = dir * speed;
                    // Natural forged-steel temperature variation: rare ultra-hot silver-blue fleck (~10%),
                    // crisp white-gold (~55%), rich molten amber-orange (~35%)
                    float tempVar = NextFloat();
                    p.Tint = sparkTint * (tempVar < 0.10f
                        ? new Vector3(0.92f, 1.02f, 1.22f)
                        : tempVar < 0.65f
                            ? new Vector3(1.06f, 1.02f, 0.92f)
                            : new Vector3(1.22f, 0.86f, 0.64f));
                    p.Age = 0f;
                    p.MaxLife = MathF.Max(0.07f, lifeBase * Range(0.38f, 1.48f));
                    p.Width = cfg.StreakThickness * Range(0.55f, 1.45f);
                    p.HdrGain = cfg.SparkHdrGain * Range(0.65f, 1.45f) * nightMul;
                    p.Seed = NextFloat();
                    p.Taper = Range(0.70f, 1.35f);
                    p.CanFork = NextFloat() < cfg.CarbonForkChance;
                    p.ForkAt = p.MaxLife * Range(0.32f, 0.74f);
                    p.Bounces = 0;
                    TotalSparksSpawned++;
                }

                // 4. Sizzling Hot Micro-Embers (slower glowing flecks)
                for (int i = 0; i < emberCount; i++)
                {
                    ref StreakParticle p = ref _streaks[_streakCursor];
                    _streakCursor = (_streakCursor + 1) % MaxStreaks;

                    Vector3 dir = RandomUnitVector();
                    dir.Y = MathF.Abs(dir.Y) * 0.7f + 0.15f;
                    dir = Vector3.Normalize(dir);

                    p.Alive = true;
                    p.IsEmber = true;
                    p.CanFork = false;
                    p.Pos = worldPos + dir * Range(0.1f, 1.2f);
                    p.Vel = dir * (cfg.SparkSpeed * Range(0.14f, 0.45f));
                    p.Tint = sparkTint;
                    p.Age = 0f;
                    p.MaxLife = MathF.Max(0.18f, (cfg.LifetimeMs / 1000f) * Range(0.95f, 2.25f));
                    p.Width = cfg.StreakThickness * Range(0.85f, 1.65f);
                    p.HdrGain = cfg.SparkHdrGain * Range(0.38f, 0.85f) * nightMul;
                    p.Seed = NextFloat();
                    p.Taper = 1.0f;
                    p.ForkAt = 99f;
                    p.Bounces = 0;
                    TotalSparksSpawned++;
                }
            }
        }

        /// <summary>Queue a single test clash right in front of the live camera.</summary>
        public void ScheduleTestClash(double nowSec, Vector3 pos, Vector3 right, ClashStyle style = ClashStyle.HeavyClash)
        {
            lock (_lock)
            {
                _scheduled.Add(new ScheduledClash
                {
                    FireAt = nowSec,
                    Pos = pos,
                    Normal = Vector3.UnitY,
                    Tangent = Vector3.Normalize(right + new Vector3(0f, 0.35f, 0f)),
                    Power = 1.25f,
                    Style = style
                });
            }
        }

        /// <summary>Queue a dramatic 5-hit sword fight duel exchange right in front of the live camera.</summary>
        public void ScheduleTestDuel(double nowSec, Vector3 centerPos, Vector3 right, Vector3 forward)
        {
            lock (_lock)
            {
                float[] offsetsT = { 0.00f, 0.22f, 0.48f, 0.78f, 1.12f };
                float[] offsetsX = { -3.5f, 2.8f, -1.6f, 4.2f, 0.0f };
                float[] offsetsY = { 0.8f, 2.4f, -0.6f, 1.8f, 1.2f };
                float[] powers = { 0.95f, 1.15f, 0.88f, 1.30f, 1.75f };
                ClashStyle[] styles =
                {
                    ClashStyle.SwordParry,
                    ClashStyle.SwordParry,
                    ClashStyle.ArmorGlint,
                    ClashStyle.RobotArc,
                    ClashStyle.HeavyClash
                };

                for (int i = 0; i < offsetsT.Length; i++)
                {
                    float tilt = (i % 2 == 0) ? 0.55f : -0.48f;
                    Vector3 tan = Vector3.Normalize(right + new Vector3(0f, tilt, 0f) + forward * (0.2f * (i - 2)));
                    _scheduled.Add(new ScheduledClash
                    {
                        FireAt = nowSec + offsetsT[i],
                        Pos = centerPos + right * offsetsX[i] + new Vector3(0f, offsetsY[i], 0f),
                        Normal = Vector3.UnitY,
                        Tangent = tan,
                        Power = powers[i],
                        Style = styles[i]
                    });
                }
            }
        }

        /// <summary>Advance 3D physics, carbon-steel forks, terrain ricochets, and scheduled test duels.</summary>
        public void Step(float dt, double nowSec, bool isNight, Func<float, float, float> groundHeightAt)
        {
            _lastStepSec = nowSec;
            if (dt <= 0f) return;
            float clampedDt = Math.Clamp(dt, 0.0005f, 0.05f);
            var cfg = SparkConfig.Current;

            // Fire any scheduled test clashes outside the main array update loop
            List<ScheduledClash> due = null;
            lock (_lock)
            {
                for (int i = _scheduled.Count - 1; i >= 0; i--)
                {
                    if (_scheduled[i].FireAt <= nowSec)
                    {
                        (due ??= new List<ScheduledClash>(4)).Add(_scheduled[i]);
                        _scheduled.RemoveAt(i);
                    }
                }
            }
            if (due != null)
            {
                for (int i = 0; i < due.Count; i++)
                {
                    var sc = due[i];
                    SpawnClash(sc.Pos, sc.Normal, sc.Tangent, sc.Power, sc.Style, isNight);
                }
            }

            lock (_lock)
            {
                float dragFactor = MathF.Exp(-cfg.AirDrag * clampedDt);
                float grav = cfg.Gravity;
                float turb = cfg.Turbulence;
                bool bounceOn = cfg.GroundBounce && groundHeightAt != null;
                float bounceElast = cfg.BounceElasticity;

                int aliveStreaks = 0;
                for (int i = 0; i < MaxStreaks; i++)
                {
                    ref StreakParticle p = ref _streaks[i];
                    if (!p.Alive) continue;

                    p.Age += clampedDt;
                    if (p.Age >= p.MaxLife)
                    {
                        p.Alive = false;
                        continue;
                    }

                    // Mid-air high-carbon steel oxidation branching fork!
                    if (!p.IsEmber && p.CanFork && p.Age >= p.ForkAt)
                    {
                        p.CanFork = false;
                        SpawnCarbonForkLocked(p.Pos, p.Vel, p.Tint, p.HdrGain, cfg);
                    }

                    // 3D curl-style air turbulence so light hot metal sparks flutter naturally
                    if (turb > 0.1f)
                    {
                        float phase = (float)nowSec * 9.5f + p.Seed * 37.0f;
                        float tx = MathF.Sin(p.Pos.Y * 0.22f + phase) * MathF.Cos(p.Pos.Z * 0.18f - phase * 0.7f);
                        float ty = MathF.Cos(p.Pos.X * 0.19f + phase * 0.8f) * 0.55f;
                        float tz = MathF.Sin(p.Pos.X * 0.21f - phase * 0.9f) * MathF.Cos(p.Pos.Y * 0.17f + phase);
                        float tScale = p.IsEmber ? turb * 1.4f : turb;
                        p.Vel += new Vector3(tx, ty, tz) * (tScale * clampedDt);
                    }

                    p.Vel.Y -= (p.IsEmber ? grav * 0.42f : grav) * clampedDt;
                    p.Vel *= p.IsEmber ? MathF.Exp(-(cfg.AirDrag * 1.35f) * clampedDt) : dragFactor;
                    p.Pos += p.Vel * clampedDt;

                    // Eikonal terrain SDF surface-normal ricochet (handles steep dunes, slopes, and canyon walls)
                    if (bounceOn && p.Bounces < 3)
                    {
                        float gy = groundHeightAt(p.Pos.X, p.Pos.Z);
                        // Coarse tubular guard: zero extra terrain samples while sparks are high in mid-air
                        if (p.Pos.Y <= gy + 0.65f)
                        {
                            float sdf = EvaluateTerrainSdf(p.Pos, gy, groundHeightAt, out Vector3 nSurf);
                            if (sdf <= 0.15f)
                            {
                                float friction = 0.62f + 0.22f * NextFloat();
                                var jitter = new Vector3(Range(-8f, 8f), Range(-4f, 4f), Range(-8f, 8f));
                                if (ReflectFromSdfSurface(ref p.Pos, ref p.Vel, sdf, nSurf, bounceElast, friction, jitter))
                                {
                                    p.Bounces++;
                                    TotalGroundBounces++;
                                }
                            }
                        }
                    }

                    aliveStreaks++;
                }

                int aliveFlashes = 0;
                for (int i = 0; i < MaxFlashes; i++)
                {
                    ref ClashFlash f = ref _flashes[i];
                    if (!f.Alive) continue;
                    f.Age += clampedDt;
                    if (f.Age >= f.Duration) { f.Alive = false; continue; }
                    aliveFlashes++;
                }

                int aliveLights = 0;
                for (int i = 0; i < MaxLights; i++)
                {
                    ref ClashLight l = ref _lights[i];
                    if (!l.Alive) continue;
                    l.Age += clampedDt;
                    if (l.Age >= l.Duration) { l.Alive = false; continue; }
                    aliveLights++;
                }

                ActiveStreaks = aliveStreaks;
                ActiveFlashes = aliveFlashes;
                ActiveLights = aliveLights;
            }
        }

        /// <summary>
        /// Evaluates first-order eikonal signed distance to the terrain surface y = h(x, z)
        /// and its unit outward gradient normal n = (-dh/dx, 1, -dh/dz) / sqrt(1 + |grad h|^2).
        /// </summary>
        internal static float EvaluateTerrainSdf(
            Vector3 pos,
            Func<float, float, float> groundHeightAt,
            out Vector3 unitNormal,
            float eps = 1.25f)
        {
            float gy = groundHeightAt(pos.X, pos.Z);
            return EvaluateTerrainSdf(pos, gy, groundHeightAt, out unitNormal, eps);
        }

        internal static float EvaluateTerrainSdf(
            Vector3 pos,
            float centerGroundY,
            Func<float, float, float> groundHeightAt,
            out Vector3 unitNormal,
            float eps = 1.25f)
        {
            float hxP = groundHeightAt(pos.X + eps, pos.Z);
            float hxM = groundHeightAt(pos.X - eps, pos.Z);
            float hzP = groundHeightAt(pos.X, pos.Z + eps);
            float hzM = groundHeightAt(pos.X, pos.Z - eps);

            float invTwoEps = 0.5f / eps;
            float dhdx = (hxP - hxM) * invTwoEps;
            float dhdz = (hzP - hzM) * invTwoEps;
            float invGradLen = 1.0f / MathF.Sqrt(1.0f + dhdx * dhdx + dhdz * dhdz);

            unitNormal = new Vector3(-dhdx * invGradLen, invGradLen, -dhdz * invGradLen);
            return (pos.Y - centerGroundY) * invGradLen;
        }

        /// <summary>Tangential projector P_T(v) = v - (v . n) n onto the surface tangent plane.</summary>
        internal static Vector3 ProjectTangent(Vector3 v, Vector3 unitNormal)
        {
            return v - unitNormal * Vector3.Dot(v, unitNormal);
        }

        /// <summary>
        /// Normal-ray closest-point pushout and tangent-plane ricochet against an eikonal SDF boundary.
        /// Returns true if the particle was moving into the surface and bounced.
        /// </summary>
        internal static bool ReflectFromSdfSurface(
            ref Vector3 pos,
            ref Vector3 vel,
            float signedDist,
            Vector3 unitNormal,
            float elasticity,
            float tangentFriction,
            Vector3 rawRoughness,
            float clearance = 0.18f)
        {
            float vn = Vector3.Dot(vel, unitNormal);
            if (vn >= 0f)
            {
                if (signedDist < 0f)
                    pos += unitNormal * (clearance - signedDist);
                return false;
            }

            // Closest-point normal-ray projection + level shift outside the surface
            pos += unitNormal * (clearance - signedDist);

            // Split velocity via tangential projector so friction and roughness never drive sparks underground
            Vector3 vNormal = unitNormal * vn;
            Vector3 vTangent = vel - vNormal;
            Vector3 jTangent = ProjectTangent(rawRoughness, unitNormal);

            vel = vTangent * tangentFriction - vNormal * elasticity + jTangent;
            return true;
        }

        private void SpawnCarbonForkLocked(Vector3 pos, Vector3 parentVel, Vector3 tint, float parentHdr, SparkSettingsData cfg)
        {
            TotalCarbonForks++;
            // Tiny sizzling 4-point carbon oxidation star at the fork point
            ref StreakParticle star = ref _streaks[_streakCursor];
            _streakCursor = (_streakCursor + 1) % MaxStreaks;
            star.Alive = true;
            star.IsEmber = true;
            star.CanFork = false;
            star.Pos = pos;
            star.Vel = parentVel * 0.25f;
            star.Tint = tint * 1.35f;
            star.Age = 0f;
            star.MaxLife = 0.085f;
            star.Width = cfg.StreakThickness * 2.4f;
            star.HdrGain = parentHdr * 1.25f;
            star.Seed = NextFloat();
            star.Taper = 1.8f; // signals sharp star-fork in shader!
            star.ForkAt = 99f;
            star.Bounces = 2;

            // 2-3 fine secondary micro-streaks branching outward
            int branches = NextFloat() < 0.45f ? 3 : 2;
            float baseSpeed = MathF.Max(parentVel.Length() * 0.72f, 24f);
            for (int b = 0; b < branches; b++)
            {
                ref StreakParticle child = ref _streaks[_streakCursor];
                _streakCursor = (_streakCursor + 1) % MaxStreaks;
                Vector3 spread = RandomUnitVector();
                Vector3 dir = Vector3.Normalize(parentVel * 0.35f + spread * baseSpeed);
                child.Alive = true;
                child.IsEmber = false;
                child.CanFork = false;
                child.Pos = pos;
                child.Vel = dir * (baseSpeed * Range(0.55f, 1.15f));
                child.Tint = tint * new Vector3(1.1f, 1.05f, 1.15f);
                child.Age = 0f;
                child.MaxLife = Range(0.08f, 0.21f);
                child.Width = cfg.StreakThickness * Range(0.45f, 0.78f);
                child.HdrGain = parentHdr * Range(0.75f, 1.15f);
                child.Seed = NextFloat();
                child.Taper = 1.25f;
                child.ForkAt = 99f;
                child.Bounces = 1;
                TotalSparksSpawned++;
            }
        }

        /// <summary>Pack all live flashes and streaks into GPU instanced vertex structs (camera-relative).</summary>
        public int CollectInstances(Vector3 eye, Span<SparkInstance> dst)
        {
            var cfg = SparkConfig.Current;
            if (!cfg.On) return 0;

            float lenScale = cfg.StreakLength * 0.038f; // motion-blur shutter window (~38ms scaled)
            int count = 0;

            lock (_lock)
            {
                // Streaks & embers first
                for (int i = 0; i < MaxStreaks && count < dst.Length; i++)
                {
                    ref StreakParticle p = ref _streaks[i];
                    if (!p.Alive) continue;

                    float life = Math.Clamp(1f - p.Age / MathF.Max(p.MaxLife, 1e-4f), 0f, 1f);
                    float temp = MathF.Pow(life, 0.75f);
                    Vector3 relPos = p.Pos - eye;

                    if (!p.IsEmber)
                    {
                        Vector3 streakAxis = p.Vel * lenScale;
                        // Cap extreme length so fast sparks look razor-sharp, never screen-spanning
                        float aLen = streakAxis.Length();
                        if (aLen > 9.5f) streakAxis *= (9.5f / aLen);
                        dst[count++] = new SparkInstance
                        {
                            PosKind = new Vector4(relPos, 0f),
                            AxisSize = new Vector4(streakAxis, p.Width),
                            ColorHdr = new Vector4(p.Tint * (p.HdrGain * MathF.Pow(life, 0.65f)), life),
                            Params = new Vector4(temp, p.Seed, p.Taper, 1.15f)
                        };
                    }
                    else
                    {
                        float starFork = p.Taper > 1.5f ? 1.45f : 0.25f;
                        dst[count++] = new SparkInstance
                        {
                            PosKind = new Vector4(relPos, 2f),
                            AxisSize = new Vector4(p.Vel * 0.01f, p.Width),
                            ColorHdr = new Vector4(p.Tint * p.HdrGain, life),
                            Params = new Vector4(temp, p.Seed, starFork, 1.2f)
                        };
                    }
                }

                // Blinding clash flashes on top (additive, so order doesn't matter, kept together for cache coherency)
                for (int i = 0; i < MaxFlashes && count < dst.Length; i++)
                {
                    ref ClashFlash f = ref _flashes[i];
                    if (!f.Alive) continue;

                    float prog = Math.Clamp(f.Age / MathF.Max(f.Duration, 1e-4f), 0f, 1f);
                    float life = 1f - prog;
                    // Flash expands rapidly over first 25% of life then shrinks cleanly
                    float sizeCurve = prog < 0.22f
                        ? (0.55f + 0.45f * (prog / 0.22f))
                        : (1.0f - 0.28f * ((prog - 0.22f) / 0.78f));

                    dst[count++] = new SparkInstance
                    {
                        PosKind = new Vector4(f.Pos - eye, 1f),
                        AxisSize = new Vector4(f.Tangent, f.Radius * sizeCurve),
                        ColorHdr = new Vector4(f.Tint * f.PeakHdr, life),
                        Params = new Vector4(f.Rays, f.Spin + prog * 0.35f, prog, f.Anamorphic)
                    };
                }
            }

            return count;
        }

#if !CHECKS_STANDALONE
        /// <summary>Append active dynamic 3D clash lights directly into WorldLamps.Moving (works day & night!).</summary>
        public void AppendDynamicLights(List<WorldLight> moving)
        {
            if (moving == null) return;
            var cfg = SparkConfig.Current;
            if (!cfg.On || !cfg.DynamicLightOn) return;

            lock (_lock)
            {
                for (int i = 0; i < MaxLights; i++)
                {
                    ref ClashLight l = ref _lights[i];
                    if (!l.Alive) continue;

                    float prog = Math.Clamp(l.Age / MathF.Max(l.Duration, 1e-4f), 0f, 1f);
                    // Exponential photographic strobe decay: blinding instant flash, crisp smooth tail
                    float env = MathF.Exp(-prog * 3.8f) * (1f - prog);
                    float bright = l.PeakBrightness * env;
                    if (bright <= 0.04f) continue;

                    moving.Add(new WorldLight(
                        l.Pos,
                        l.Colour,
                        bright,
                        l.Radius,
                        WorldLightType.Point,
                        Vector3.UnitY,
                        0f,
                        0f,
                        1.15f,
                        WorldLightEffect.None,
                        WorldLightRule.WhenBuildingOn,
                        Interior: false,
                        0,
                        "tl_spark",
                        "",
                        "tl_spark/" + i));
                }
            }
        }
#endif
    }
}
