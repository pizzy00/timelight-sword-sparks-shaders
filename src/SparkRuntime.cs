// TimeLight Real Sword Sparks: Harmony runtime hooks, combat context enrichment,
// live WebGUI hot-reload watcher, remote test triggers, and telemetry JSON exporter.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Particles;
using Meitou.Data.World;
using Meitou.Game;
using Meitou.Game.Rendering.Objects;
using Meitou.Game.Rendering.Particles;
using Meitou.Game.Rendering.Post;
using Meitou.Game.Rendering.Terrain;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace TimeLightSparks
{
    internal static class SparkRuntime
    {
        public static readonly SparkSimulation Sim = new SparkSimulation();
        public static readonly SparkRenderer Renderer = new SparkRenderer();

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static double _lastStepWall;
        private static long _lastStatusTicks;
        private static long _frameCount;
        private static double _fpsSmooth = 60.0;

        // Latest main-camera state captured from ParticleRenderer.Prepare
        private static Matrix4x4 _frameVp = Matrix4x4.Identity;
        private static Vector3 _frameEye = Vector3.Zero;
        private static Vector3 _frameRight = Vector3.UnitX;
        private static Vector3 _frameUp = Vector3.UnitY;
        private static Vector3 _frameForward = -Vector3.UnitZ;
        private static float _framePixelsPerUnit = 900f;
        private static bool _framePrepared;
        private static bool _isNight;

        private static GameHost _lastHost;
        private static TerrainRenderer _lastTerrain;

        // Ring buffer of recent melee hits to give BlockSparks exact blade-slash tangent & weapon power
        private struct RecentHitInfo
        {
            public Vector3 Pos;
            public Vector3 Tangent;
            public float Power;
            public double WallSec;
        }
        private static readonly RecentHitInfo[] _recentHits = new RecentHitInfo[16];
        private static int _recentHitIdx;
        private static readonly object _hitLock = new object();

        // Ring buffer of recent blocked blows by organic animals (bonedogs, beak things, etc.)
        // so ParticleBurstPrefix suppresses sparks while keeping the block sound untouched.
        private struct SuppressedBlock
        {
            public Vector3 Pos;
            public double WallSec;
        }
        private static readonly SuppressedBlock[] _suppressedBlocks = new SuppressedBlock[24];
        private static int _suppressedIdx;

        public static long VanillaBurstsIntercepted { get; private set; }
        public static long CombatHitsTriggered { get; private set; }
        public static long AnimalSparksSuppressed { get; private set; }
        public static string LastError { get; private set; }

        public static void ApplyPatches(Harmony harmony, Action<string, Action> tryPatch)
        {
            // 1. Intercept ParticleRenderer.Burst (canonical 10-param overload) for kenshi_sparks
            tryPatch("ParticleRenderer.Burst", () =>
            {
                MethodInfo target = null;
                foreach (var m in typeof(ParticleRenderer).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == nameof(ParticleRenderer.Burst) && m.GetParameters().Length == 10)
                    {
                        target = m;
                        break;
                    }
                }
                if (target == null) throw new MissingMethodException("ParticleRenderer.Burst(10)");
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(SparkRuntime), nameof(ParticleBurstPrefix)));
            });

            // 2. Capture exact camera-relative ViewProjection + Eye + Up/Right + step physics on main frame
            tryPatch("ParticleRenderer.Prepare", () =>
            {
                var m = AccessTools.Method(typeof(ParticleRenderer), nameof(ParticleRenderer.Prepare))
                        ?? throw new MissingMethodException("ParticleRenderer.Prepare");
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(SparkRuntime), nameof(ParticlePreparePostfix)));
            });

            // 3. Render our HDR 3D Vulkan sparks directly into SceneColour + SceneDepth BEFORE Bloom & Tonemapping
            tryPatch("PostProcess.MarkParticles", () =>
            {
                var m = AccessTools.Method(typeof(PostProcess), nameof(PostProcess.MarkParticles))
                        ?? throw new MissingMethodException("PostProcess.MarkParticles");
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(SparkRuntime), nameof(PostMarkParticlesPrefix)));
            });

            // 4. Inject real-time 3D dynamic point light flashes into WorldLamps.Moving
            tryPatch("WorldLamps.Update", () =>
            {
                var m = AccessTools.Method(typeof(WorldLamps), nameof(WorldLamps.Update))
                        ?? throw new MissingMethodException("WorldLamps.Update");
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(SparkRuntime), nameof(WorldLampsUpdatePrefix)));
            });

            // 5. Capture TerrainRenderer for real 3D ground height ricochet bounces
            tryPatch("TerrainRenderer.Draw", () =>
            {
                var m = AccessTools.Method(typeof(TerrainRenderer), nameof(TerrainRenderer.Draw))
                        ?? throw new MissingMethodException("TerrainRenderer.Draw");
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(SparkRuntime), nameof(TerrainDrawPrefix)));
            });

            // 6. Capture GameHost + poll live WebGUI config/triggers + export live telemetry JSON
            tryPatch("GameHost.DrawFrame", () =>
            {
                var m = AccessTools.Method(typeof(GameHost), "DrawFrame", new[] { typeof(int), typeof(int) })
                        ?? throw new MissingMethodException("GameHost.DrawFrame(int,int)");
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(SparkRuntime), nameof(DrawFramePostfix)));
            });

            // 7. Observe CombatSystem.Sound(Blocked) to detect organic animals (bonedogs, etc.) without touching audio
            tryPatch("CombatSystem.Sound (animal block detector)", () =>
            {
                var m = AccessTools.Method(typeof(CombatSystem), "Sound")
                        ?? throw new MissingMethodException("CombatSystem.Sound");
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(SparkRuntime), nameof(CombatSoundPostfix)));
            });
        }

        private static bool IsRobotRace(RaceData race)
        {
            if (race == null) return false;
            if (race.HealStat == StatsEnumerated.Robotics) return true;
            string n = (race.Name ?? "") + " " + (race.StringId ?? "");
            return n.IndexOf("skeleton", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("robot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("iron spider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("security spider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("cleanser", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsOrganicAnimal(CharacterCold cold)
        {
            if (cold == null) return false;
            if (cold.Animal == null) return false;
            return !IsRobotRace(cold.Race);
        }

        public static void CombatSoundPostfix(World world, SoundKind kind, int subject, int other, Vector3 at)
        {
            if (kind != SoundKind.Blocked || world == null) return;
            var cfg = SparkConfig.Current;
            if (!cfg.On || !cfg.NoAnimalSparks) return;

            try
            {
                if (other < 0) return;
                CharacterCold attacker = world.Characters.Cold(other);
                if (!IsOrganicAnimal(attacker)) return;

                double now = Clock.Elapsed.TotalSeconds;
                lock (_hitLock)
                {
                    _suppressedBlocks[_suppressedIdx] = new SuppressedBlock
                    {
                        Pos = at,
                        WallSec = now
                    };
                    _suppressedIdx = (_suppressedIdx + 1) % _suppressedBlocks.Length;
                }
            }
            catch { }
        }

        // ---- Harmony Hooks ----

        public static bool ParticleBurstPrefix(
            string system,
            Vector3 position,
            Quaternion orientation,
            float seconds,
            float size,
            float lifeScale,
            ref EffectUnit __result)
        {
            if (string.IsNullOrEmpty(system)) return true;
            if (!system.Equals("kenshi_sparks", StringComparison.OrdinalIgnoreCase)) return true;

            var cfg = SparkConfig.Current;
            if (!cfg.On) return true;

            try
            {
                double now = Clock.Elapsed.TotalSeconds;

                // If NoAnimalSparks is ON and this block was caused by an organic animal (bonedog, beak thing, etc.),
                // suppress both shader sparks and vanilla 8-bit sparks while keeping the block sound intact!
                if (cfg.NoAnimalSparks)
                {
                    bool suppressed = false;
                    lock (_hitLock)
                    {
                        const float maxD2 = 34f * 34f;
                        for (int i = 0; i < _suppressedBlocks.Length; i++)
                        {
                            var sb = _suppressedBlocks[i];
                            if (sb.WallSec <= 0.0 || now - sb.WallSec > 0.30) continue;
                            float dx = sb.Pos.X - position.X;
                            float dz = sb.Pos.Z - position.Z;
                            if (dx * dx + dz * dz <= maxD2)
                            {
                                suppressed = true;
                                _suppressedBlocks[i].WallSec = 0.0; // consume once
                                break;
                            }
                        }
                    }
                    if (suppressed)
                    {
                        AnimalSparksSuppressed++;
                        __result = null;
                        return false;
                    }
                }

                if (cfg.TriggerOnBlock)
                {
                    VanillaBurstsIntercepted++;
                    // Look for a matching recent melee hit to get real blade-clash tangent & power
                    Vector3 tangent = Vector3.Zero;
                    float power = Math.Clamp(size, 0.75f, 1.85f);
                    lock (_hitLock)
                    {
                        float bestD2 = 38f * 38f;
                        for (int i = 0; i < _recentHits.Length; i++)
                        {
                            var h = _recentHits[i];
                            if (now - h.WallSec > 0.25) continue;
                            float d2 = Vector3.DistanceSquared(h.Pos, position);
                            if (d2 < bestD2)
                            {
                                bestD2 = d2;
                                tangent = h.Tangent;
                                power = MathF.Max(power, h.Power);
                            }
                        }
                    }

                    ClashStyle style = power >= 1.35f ? ClashStyle.HeavyClash : ClashStyle.SwordParry;
                    Sim.SpawnClash(position, Vector3.UnitY, tangent, power, style, _isNight);
                }

                if (cfg.ReplaceVanillaSparks)
                {
                    __result = null;
                    return false; // Suppress ugly 8-bit 5x5 vanilla blocks!
                }
            }
            catch (Exception e)
            {
                LastError = "ParticleBurstPrefix: " + e.Message;
            }
            return true;
        }

        public static void ParticlePreparePostfix(
            Matrix4x4 viewProjectionMatrix,
            Matrix4x4 view,
            Vector3 eye,
            Vector3 sunDirection,
            float pixelsPerUnit,
            float screenPixels)
        {
            // Ignore tiny secondary / minimap / PiP renders
            if (screenPixels < 400000f) return;

            _frameVp = viewProjectionMatrix;
            _frameEye = eye;
            _frameRight = new Vector3(view.M11, view.M21, view.M31);
            _frameUp = new Vector3(view.M12, view.M22, view.M32);
            _frameForward = new Vector3(-view.M13, -view.M23, -view.M33);
            if (_frameRight.LengthSquared() > 1e-4f) _frameRight = Vector3.Normalize(_frameRight);
            if (_frameUp.LengthSquared() > 1e-4f) _frameUp = Vector3.Normalize(_frameUp);
            if (_frameForward.LengthSquared() > 1e-4f) _frameForward = Vector3.Normalize(_frameForward);
            _framePixelsPerUnit = pixelsPerUnit > 50f ? pixelsPerUnit : 900f;
            _isNight = sunDirection.Y < 0.08f;
            _framePrepared = true;

            double now = Clock.Elapsed.TotalSeconds;
            float dt = _lastStepWall > 0.0 ? (float)(now - _lastStepWall) : 0.016f;
            _lastStepWall = now;

            if (dt > 0.0005f && dt < 0.25f)
            {
                double instFps = 1.0 / dt;
                _fpsSmooth = _fpsSmooth * 0.92 + instFps * 0.08;
            }

            var terrain = _lastTerrain;
            Func<float, float, float> groundFn = terrain != null
                ? (x, z) => terrain.HeightAt(x, z)
                : null;

            Sim.Step(dt, now, _isNight, groundFn);
        }

        public static void PostMarkParticlesPrefix(PostProcess __instance)
        {
            if (!_framePrepared || __instance == null) return;
            // Ensure this is the main high-res scene target, not a small secondary PiP pass
            if (__instance.RenderWidth < 640 || __instance.RenderHeight < 360) return;

            _framePrepared = false;
            _frameCount++;

            Renderer.RenderHdr(
                __instance,
                Sim,
                in _frameVp,
                _frameEye,
                _frameRight,
                _frameUp,
                _framePixelsPerUnit,
                (float)Clock.Elapsed.TotalSeconds);
        }

        public static void WorldLampsUpdatePrefix(WorldLamps __instance)
        {
            if (__instance == null) return;
            try
            {
                Sim.AppendDynamicLights(__instance.Moving);
            }
            catch (Exception e)
            {
                LastError = "WorldLampsUpdatePrefix: " + e.Message;
            }
        }

        public static void TerrainDrawPrefix(TerrainRenderer __instance, bool secondary)
        {
            if (!secondary && __instance != null)
            {
                _lastTerrain = __instance;
            }
        }

        public static void DrawFramePostfix(GameHost __instance)
        {
            if (__instance != null) _lastHost = __instance;

            // Poll live WebGUI config & remote trigger commands (~8 Hz)
            string cmd = SparkConfig.PollLiveUpdates();
            if (!string.IsNullOrEmpty(cmd))
            {
                HandleRemoteCommand(cmd);
            }

            // Export live telemetry JSON (~4 Hz) so WebGUI always shows live stats
            long nowTicks = Stopwatch.GetTimestamp();
            if (nowTicks - _lastStatusTicks >= Stopwatch.Frequency / 4)
            {
                _lastStatusTicks = nowTicks;
                WriteLiveStatusFile();
            }
        }

        /// <summary>Official ModContext combat hit feed: enriches blade tangents & triggers armor/robot sparks.</summary>
        public static void OnCombatHits(IReadOnlyList<CombatHit> hits)
        {
            if (hits == null || hits.Count == 0) return;
            var cfg = SparkConfig.Current;
            if (!cfg.On) return;

            double now = Clock.Elapsed.TotalSeconds;
            var host = _lastHost;
            var chars = host?.Gpu?.Characters;

            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (hit.Source != CombatHitSource.Melee) continue;

                float scale = MathF.Max(0f, hit.Damage.Scale);
                float dmg = (hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce) * scale;
                float absorbed = (hit.Absorbed.Cut + hit.Absorbed.Blunt + hit.Absorbed.Pierce);

                // Compute impact position (prefer weapon/hand bone when available)
                Vector3 at = hit.VictimPosition + new Vector3(0f, 12.2f, 0f);
                if (host != null && chars != null)
                {
                    Vector3? prop = chars.BonePosition(host.DrawKey(hit.Victim), "Bip01 Prop2");
                    Vector3? hand = chars.BonePosition(host.DrawKey(hit.Attacker), "Bip01 R Hand");
                    if (prop.HasValue && hand.HasValue) at = Vector3.Lerp(prop.Value, hand.Value, 0.45f);
                    else if (hand.HasValue) at = Vector3.Lerp(at, hand.Value, 0.55f);
                }

                // Derive realistic blade tangent from Travel vector & CutDirection
                Vector3 travel = hit.Travel;
                Vector3 tangent = travel.LengthSquared() > 1e-4f
                    ? Vector3.Normalize(Vector3.Cross(travel, Vector3.UnitY) + new Vector3(0f, hit.LowStrike ? -0.35f : 0.42f, 0f))
                    : new Vector3(MathF.Cos(hit.VictimYaw), 0.3f, -MathF.Sin(hit.VictimYaw));
                if (tangent.LengthSquared() < 1e-4f) tangent = Vector3.UnitX;
                else tangent = Vector3.Normalize(tangent);

                float power = Math.Clamp(0.75f + (dmg + absorbed) / 48f, 0.70f, 2.2f);

                // Record recent hit so ParticleBurstPrefix("kenshi_sparks") gets exact slash tangent + power
                lock (_hitLock)
                {
                    _recentHits[_recentHitIdx] = new RecentHitInfo
                    {
                        Pos = at,
                        Tangent = tangent,
                        Power = power,
                        WallSec = now
                    };
                    _recentHitIdx = (_recentHitIdx + 1) % _recentHits.Length;
                }

                // Check if attacker or victim is an organic animal (bonedog, beak thing, etc.) or a skeleton/robot
                bool isRobot = false;
                bool attackerOrganicAnimal = false;
                bool victimOrganicAnimal = false;
                try
                {
                    var snap = host?.Session?.CurrentSnapshot;
                    if (snap?.Characters != null)
                    {
                        for (int c = 0; c < snap.Characters.Count; c++)
                        {
                            var ch = snap.Characters[c];
                            if (ch == null) continue;
                            bool matchVictim = ch.Id.Equals(hit.Victim);
                            bool matchAttacker = ch.Id.Equals(hit.Attacker);
                            if (!matchVictim && !matchAttacker) continue;

                            bool chRobot = false;
                            if (ch.Body is { NeedsRobotAid: true } || ch.Body is { NeedsRepairs: true })
                            {
                                chRobot = true;
                            }
                            else
                            {
                                string rName = (ch.RecordId ?? "") + " " + (ch.Name ?? "");
                                if (rName.IndexOf("skeleton", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rName.IndexOf("robot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rName.IndexOf("iron spider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rName.IndexOf("security spider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rName.IndexOf("cleanser", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    chRobot = true;
                                }
                            }

                            if (matchVictim)
                            {
                                isRobot = chRobot;
                                if (ch.Animal && !chRobot) victimOrganicAnimal = true;
                            }
                            if (matchAttacker)
                            {
                                if (ch.Animal && !chRobot) attackerOrganicAnimal = true;
                            }
                        }
                    }
                }
                catch { }

                if (cfg.NoAnimalSparks && (attackerOrganicAnimal || victimOrganicAnimal))
                {
                    AnimalSparksSuppressed++;
                    continue;
                }

                if (isRobot && cfg.TriggerOnRobotHit && (dmg + absorbed) >= 6f)
                {
                    CombatHitsTriggered++;
                    Sim.SpawnClash(at, travel.LengthSquared() > 1e-4f ? -Vector3.Normalize(travel) : Vector3.UnitY, tangent, power * 1.15f, ClashStyle.RobotArc, _isNight);
                }
                else if (cfg.TriggerOnArmorHit && absorbed >= cfg.ArmorMinAbsorb)
                {
                    CombatHitsTriggered++;
                    float armorPwr = Math.Clamp(0.65f + absorbed / 38f, 0.65f, 1.75f);
                    Sim.SpawnClash(at, travel.LengthSquared() > 1e-4f ? -Vector3.Normalize(travel) : Vector3.UnitY, tangent, armorPwr, ClashStyle.ArmorGlint, _isNight);
                }
            }
        }

        // ---- Live Test Triggers ----

        public static Vector3 ComputeTestPosition()
        {
            var cam = _lastHost?.Camera;
            if (cam != null)
            {
                // Place clash right at camera target at sword-fighting chest height (~13 units above ground)
                Vector3 tgt = cam.Target;
                if (_lastTerrain != null)
                {
                    float gy = _lastTerrain.HeightAt(tgt.X, tgt.Z);
                    if (MathF.Abs(tgt.Y - gy) > 40f || tgt.Y < gy + 4f)
                        tgt.Y = gy + 13.5f;
                    else
                        tgt.Y = MathF.Max(tgt.Y, gy + 12.5f);
                }
                else
                {
                    tgt.Y += 12.0f;
                }
                return tgt;
            }
            return _frameEye + _frameForward * 45f;
        }

        public static string TriggerTestClash(ClashStyle style = ClashStyle.HeavyClash)
        {
            Vector3 pos = ComputeTestPosition();
            Sim.ScheduleTestClash(Clock.Elapsed.TotalSeconds, pos, _frameRight, style);
            return string.Format(CultureInfo.InvariantCulture, "test clash fired at ({0:0.0}, {1:0.0}, {2:0.0})", pos.X, pos.Y, pos.Z);
        }

        public static string TriggerTestDuel()
        {
            Vector3 pos = ComputeTestPosition();
            Sim.ScheduleTestDuel(Clock.Elapsed.TotalSeconds, pos, _frameRight, _frameForward);
            return string.Format(CultureInfo.InvariantCulture, "5-hit sword duel sequence fired at ({0:0.0}, {1:0.0}, {2:0.0})", pos.X, pos.Y, pos.Z);
        }

        private static void HandleRemoteCommand(string raw)
        {
            try
            {
                string lower = raw.ToLowerInvariant();
                if (lower.Contains("\"duel\"") || lower == "duel")
                {
                    TriggerTestDuel();
                }
                else if (lower.Contains("\"robot\"") || lower == "robot")
                {
                    TriggerTestClash(ClashStyle.RobotArc);
                }
                else if (lower.Contains("\"test\"") || lower == "test")
                {
                    TriggerTestClash(ClashStyle.HeavyClash);
                }
                else if (lower.Contains("\"clear\"") || lower == "clear")
                {
                    Sim.Clear();
                }
                else if (lower.Contains("\"save\"") || lower == "save")
                {
                    SparkConfig.SaveAll();
                }
            }
            catch (Exception e)
            {
                LastError = "HandleRemoteCommand: " + e.Message;
            }
        }

        // ---- Telemetry ----

        public static string StatusJson()
        {
            var inv = CultureInfo.InvariantCulture;
            var cfg = SparkConfig.Current;
            var sb = new StringBuilder(512);
            sb.Append('{');
            sb.Append("\"version\":\"").Append(SparkConfig.Version).Append("\",");
            sb.Append("\"on\":").Append(cfg.On ? "true" : "false").Append(',');
            sb.Append("\"preset\":\"").Append(Escape(cfg.Preset)).Append("\",");
            sb.Append("\"replaceVanilla\":").Append(cfg.ReplaceVanillaSparks ? "true" : "false").Append(',');
            sb.Append("\"loadedFrom\":\"").Append(Escape(SparkConfig.LoadedFrom)).Append("\",");
            sb.Append("\"revision\":").Append(SparkConfig.Revision).Append(',');
            sb.Append("\"frames\":").Append(_frameCount).Append(',');
            sb.Append("\"fps\":").Append(_fpsSmooth.ToString("0.0", inv)).Append(',');
            sb.Append("\"isNight\":").Append(_isNight ? "true" : "false").Append(',');
            sb.Append("\"activeStreaks\":").Append(Sim.ActiveStreaks).Append(',');
            sb.Append("\"activeFlashes\":").Append(Sim.ActiveFlashes).Append(',');
            sb.Append("\"activeLights\":").Append(Sim.ActiveLights).Append(',');
            sb.Append("\"lastDrawnInstances\":").Append(Renderer.LastDrawnInstances).Append(',');
            sb.Append("\"lastRenderMs\":").Append(Renderer.LastRenderMs.ToString("0.000", inv)).Append(',');
            sb.Append("\"totalClashes\":").Append(Sim.TotalClashesFired).Append(',');
            sb.Append("\"totalSparks\":").Append(Sim.TotalSparksSpawned).Append(',');
            sb.Append("\"totalForks\":").Append(Sim.TotalCarbonForks).Append(',');
            sb.Append("\"totalBounces\":").Append(Sim.TotalGroundBounces).Append(',');
            sb.Append("\"vanillaIntercepted\":").Append(VanillaBurstsIntercepted).Append(',');
            sb.Append("\"combatHitsTriggered\":").Append(CombatHitsTriggered).Append(',');
            sb.Append("\"animalSparksSuppressed\":").Append(AnimalSparksSuppressed).Append(',');
            sb.Append("\"rendererError\":").Append(Renderer.LastError == null ? "null" : "\"" + Escape(Renderer.LastError) + "\"").Append(',');
            sb.Append("\"error\":").Append(LastError == null ? "null" : "\"" + Escape(LastError) + "\"");
            sb.Append('}');
            return sb.ToString();
        }

        private static void WriteLiveStatusFile()
        {
            try
            {
                string dir = Path.GetDirectoryName(SparkConfig.LiveStatusPath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                string tmp = SparkConfig.LiveStatusPath + ".tmp";
                File.WriteAllText(tmp, StatusJson(), SparkConfig.Utf8NoBom);
                File.Move(tmp, SparkConfig.LiveStatusPath, overwrite: true);
            }
            catch { }
        }

        private static string Escape(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
    }
}
