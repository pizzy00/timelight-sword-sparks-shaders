// TimeLight Real Sword Sparks: configuration, curated presets, and live JSON hot-reload.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace TimeLightSparks
{
    public sealed class SparkSettingsData
    {
        // Master controls
        public bool On { get; set; } = true;
        public string Preset { get; set; } = "combat_balanced";
        public bool ReplaceVanillaSparks { get; set; } = true;
        public float GlobalScale { get; set; } = 1.0f;           // Master intensity multiplier (0.25..2.0)

        // Blinding Arc Flash & Diffraction Shader (natural forged-steel clash, subtle & crisp)
        public float FlashIntensity { get; set; } = 6.2f;        // Crisp pinpoint optical flash (no bloom wash)
        public float FlashSize { get; set; } = 2.8f;             // World units radius (10 = 1m)
        public float FlashDurationMs { get; set; } = 52.0f;      // Fast shutter-snap clash flash
        public float StarRays { get; set; } = 4.0f;              // Subtle diffraction glint rays
        public float StarSharpness { get; set; } = 1.75f;        // Fine, crisp glint needles
        public float AnamorphicStreak { get; set; } = 0.28f;     // Subtle blade-aligned glint
        public float ShockRingStrength { get; set; } = 0.06f;    // Whisper-subtle realistic air pop
        public float ChromaticFringe { get; set; } = 0.10f;      // Minimal optical lens fringe
        public float CoronaFilaments { get; set; } = 0.30f;      // Fine radial micro-sparks at core

        // Ballistic Spark Streaks & Physics
        public int SparkCount { get; set; } = 28;                // Clean, crisp spray of real sparks
        public float SparkHdrGain { get; set; } = 6.8f;          // Natural hot steel HDR radiance
        public float StreakLength { get; set; } = 0.88f;         // Crisp velocity motion-blur stretch
        public float StreakThickness { get; set; } = 0.085f;     // Razor-thin steel spark needles
        public float MinPixelWidth { get; set; } = 1.10f;        // Sub-pixel AA floor so distant sparks stay crisp
        public float SparkSpeed { get; set; } = 76.0f;           // Launch speed (world units/sec)
        public float Gravity { get; set; } = 165.0f;             // Realistic heavier metal spark arc
        public float AirDrag { get; set; } = 3.1f;               // Aerodynamic drag coefficient
        public float Turbulence { get; set; } = 15.0f;           // Subtle 3D curl-noise air flutter
        public float LifetimeMs { get; set; } = 255.0f;          // Crisp burn-and-cool spark lifetime
        public float Scintillation { get; set; } = 0.60f;        // Natural carbon-steel oxidation crackle
        public float CarbonForkChance { get; set; } = 0.30f;     // Authentic high-carbon steel branching forks
        public bool GroundBounce { get; set; } = true;           // Real terrain height ricochet
        public float BounceElasticity { get; set; } = 0.44f;     // Energy retained on ground bounce
        public float EmberRatio { get; set; } = 0.20f;           // Glowing hot metal flecks

        // Colors: true forged steel blackbody ramp (white-hot -> bright gold -> amber-orange -> forge red)
        public string FlashCoreHex { get; set; } = "#FFFDF5";    // Incandescent white-hot contact flash
        public string FlashHaloHex { get; set; } = "#FFD17A";    // Warm golden steel corona
        public string StreakHeadHex { get; set; } = "#FFF8DF";   // Blazing white-yellow streak tip
        public string StreakMidHex { get; set; } = "#FFBE42";    // Bright forged steel gold-yellow
        public string StreakTailHex { get; set; } = "#FF6E14";   // Molten amber-orange tail
        public string EmberHex { get; set; } = "#E03208";        // Cooling forge cinder red-orange

        // Real-Time 3D Dynamic Point Light (WorldLamps.Moving)
        public bool DynamicLightOn { get; set; } = true;
        public float LightBrightness { get; set; } = 1.9f;       // Subtle warm flash glint on fighters/armor
        public float LightRadius { get; set; } = 48.0f;          // World radius (~4.8m, right around duelists)
        public float LightDecayMs { get; set; } = 68.0f;         // Fast realistic flash decay
        public string LightColorHex { get; set; } = "#FFDCA0";   // Natural warm incandescent white-gold light

        // Combat Triggers, Brawl Crowd Limiting & Context Scaling
        public bool TriggerOnBlock { get; set; } = true;         // Parry / block clashes (kenshi_sparks)
        public bool TriggerOnArmorHit { get; set; } = true;      // Heavy absorbed / metal armor hits
        public bool TriggerOnRobotHit { get; set; } = true;      // Electric blue-white arc on skeletons/robots
        public bool NoAnimalSparks { get; set; } = true;         // Organic animals (bonedogs, beak things, etc.) do not cause sparks (teeth/claws); robotic spiders still spark
        public float ArmorMinAbsorb { get; set; } = 28.0f;       // Only heavy armor clangs spark
        public float HeavyScale { get; set; } = 1.20f;           // Moderate boost on heavy/crit blows
        public float NightBoost { get; set; } = 1.10f;           // Gentle extra pop at night
        public float ClashCooldownMs { get; set; } = 85.0f;      // Per-area brawl throttle so group fights stay clean
        public int MaxActiveFlashes { get; set; } = 4;           // Cap overlapping clash flashes in big raids

        public SparkSettingsData Clone() => (SparkSettingsData)MemberwiseClone();

        public void Clamp()
        {
            GlobalScale = Math.Clamp(GlobalScale, 0.2f, 2.0f);
            FlashIntensity = Math.Clamp(FlashIntensity, 0f, 60f);
            FlashSize = Math.Clamp(FlashSize, 0.5f, 35f);
            FlashDurationMs = Math.Clamp(FlashDurationMs, 20f, 500f);
            StarRays = Math.Clamp(StarRays, 0f, 16f);
            StarSharpness = Math.Clamp(StarSharpness, 0.25f, 4.0f);
            AnamorphicStreak = Math.Clamp(AnamorphicStreak, 0f, 4.0f);
            ShockRingStrength = Math.Clamp(ShockRingStrength, 0f, 2.5f);
            ChromaticFringe = Math.Clamp(ChromaticFringe, 0f, 2.0f);
            CoronaFilaments = Math.Clamp(CoronaFilaments, 0f, 2.0f);

            SparkCount = Math.Clamp(SparkCount, 0, 260);
            SparkHdrGain = Math.Clamp(SparkHdrGain, 0.5f, 45f);
            StreakLength = Math.Clamp(StreakLength, 0.2f, 4.0f);
            StreakThickness = Math.Clamp(StreakThickness, 0.03f, 1.2f);
            MinPixelWidth = Math.Clamp(MinPixelWidth, 0.5f, 4.0f);
            SparkSpeed = Math.Clamp(SparkSpeed, 10f, 280f);
            Gravity = Math.Clamp(Gravity, 0f, 400f);
            AirDrag = Math.Clamp(AirDrag, 0f, 10f);
            Turbulence = Math.Clamp(Turbulence, 0f, 120f);
            LifetimeMs = Math.Clamp(LifetimeMs, 80f, 2000f);
            Scintillation = Math.Clamp(Scintillation, 0f, 1.5f);
            CarbonForkChance = Math.Clamp(CarbonForkChance, 0f, 0.9f);
            BounceElasticity = Math.Clamp(BounceElasticity, 0.05f, 0.9f);
            EmberRatio = Math.Clamp(EmberRatio, 0f, 0.8f);

            LightBrightness = Math.Clamp(LightBrightness, 0f, 25f);
            LightRadius = Math.Clamp(LightRadius, 15f, 350f);
            LightDecayMs = Math.Clamp(LightDecayMs, 30f, 600f);

            ArmorMinAbsorb = Math.Clamp(ArmorMinAbsorb, 1f, 100f);
            HeavyScale = Math.Clamp(HeavyScale, 0.5f, 3.0f);
            NightBoost = Math.Clamp(NightBoost, 0.5f, 2.5f);
            ClashCooldownMs = Math.Clamp(ClashCooldownMs, 0f, 400f);
            MaxActiveFlashes = Math.Clamp(MaxActiveFlashes, 1, 32);
        }
    }

    internal static class SparkConfig
    {
        public const string Version = "1.0.2";
        public const string FileName = "timelight-sparks.json";
        public const string StatusFileName = "timelight_sparks_status.json";
        public const string CmdFileName = "timelight_sparks_cmd.json";
        private const string LinuxCtlDir = "/tmp/meitou-ctl";
        public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        public static string LiveConfigPath => ResolveLivePath("timelight_sparks.json", FileName);
        public static string LiveStatusPath => ResolveLivePath(StatusFileName, StatusFileName);
        public static string LiveCmdPath => ResolveLivePath(CmdFileName, CmdFileName);

        private static string ResolveLivePath(string ctlName, string modName)
        {
            try
            {
                if (Directory.Exists(LinuxCtlDir))
                    return Path.Combine(LinuxCtlDir, ctlName);
            }
            catch { }
            return string.IsNullOrEmpty(ModFolder) ? modName : Path.Combine(ModFolder, modName);
        }

        private static readonly object Sync = new object();
        public static SparkSettingsData Current { get; private set; } = BuildPreset("combat_balanced");
        public static string ModFolder { get; set; } = "";
        public static string LoadedFrom { get; private set; } = "default";
        public static long Revision { get; private set; }

        private static DateTime _lastLiveMtime = DateTime.MinValue;
        private static DateTime _lastModMtime = DateTime.MinValue;
        private static DateTime _lastCmdMtime = DateTime.MinValue;
        private static long _lastPollTicks;

        public static readonly string[] PresetNames =
        {
            "combat_balanced",
            "tactical_crisp",
            "electric_katana",
            "forged_steel",
            "arc_plasma_blue",
            "meitou_overdrive",
            "vanilla_compare"
        };

        public static SparkSettingsData BuildPreset(string name)
        {
            string key = (name ?? "combat_balanced").Trim().ToLowerInvariant();
            if (key == "subtle_realistic") key = "tactical_crisp";
            var d = new SparkSettingsData { Preset = key };
            switch (key)
            {
                case "combat_balanced":
                    // Default: dialed-back natural forged steel sparks (white-hot -> gold -> amber -> ember)
                    break;

                case "tactical_crisp":
                    d.FlashIntensity = 4.2f;
                    d.FlashSize = 2.1f;
                    d.FlashDurationMs = 42.0f;
                    d.StarRays = 4.0f;
                    d.StarSharpness = 1.95f;
                    d.AnamorphicStreak = 0.14f;
                    d.ShockRingStrength = 0.0f;
                    d.ChromaticFringe = 0.05f;
                    d.CoronaFilaments = 0.20f;
                    d.SparkCount = 18;
                    d.SparkHdrGain = 5.2f;
                    d.StreakLength = 0.76f;
                    d.StreakThickness = 0.075f;
                    d.MinPixelWidth = 1.00f;
                    d.SparkSpeed = 68.0f;
                    d.Gravity = 175.0f;
                    d.LifetimeMs = 215.0f;
                    d.CarbonForkChance = 0.22f;
                    d.EmberRatio = 0.16f;
                    d.FlashCoreHex = "#FFFDF5";
                    d.FlashHaloHex = "#FFCF78";
                    d.StreakHeadHex = "#FFF8DF";
                    d.StreakMidHex = "#FFB83D";
                    d.StreakTailHex = "#FF6810";
                    d.EmberHex = "#D92E06";
                    d.LightBrightness = 1.2f;
                    d.LightRadius = 38.0f;
                    d.LightDecayMs = 55.0f;
                    d.LightColorHex = "#FFDCA0";
                    d.ArmorMinAbsorb = 34.0f;
                    d.ClashCooldownMs = 110.0f;
                    d.MaxActiveFlashes = 3;
                    break;

                case "electric_katana":
                    d.FlashIntensity = 12.5f;
                    d.FlashSize = 4.8f;
                    d.FlashDurationMs = 76.0f;
                    d.StarRays = 6.0f;
                    d.StarSharpness = 1.50f;
                    d.AnamorphicStreak = 0.85f;
                    d.ShockRingStrength = 0.35f;
                    d.ChromaticFringe = 0.30f;
                    d.CoronaFilaments = 0.58f;
                    d.SparkCount = 54;
                    d.SparkHdrGain = 10.0f;
                    d.StreakLength = 1.12f;
                    d.StreakThickness = 0.11f;
                    d.SparkSpeed = 86.0f;
                    d.LifetimeMs = 340.0f;
                    d.CarbonForkChance = 0.30f;
                    d.EmberRatio = 0.20f;
                    d.FlashCoreHex = "#F4FBFF";
                    d.FlashHaloHex = "#3A98FF";
                    d.StreakHeadHex = "#EDF7FF";
                    d.StreakMidHex = "#74C2FF";
                    d.StreakTailHex = "#FFB44C";
                    d.EmberHex = "#FF5A18";
                    d.LightBrightness = 3.8f;
                    d.LightRadius = 74.0f;
                    d.LightDecayMs = 92.0f;
                    d.LightColorHex = "#8AC8FF";
                    d.ArmorMinAbsorb = 18.0f;
                    d.ClashCooldownMs = 65.0f;
                    d.MaxActiveFlashes = 6;
                    break;

                case "arc_plasma_blue":
                    d.FlashIntensity = 24.0f;
                    d.FlashSize = 8.0f;
                    d.FlashDurationMs = 110.0f;
                    d.StarRays = 8.0f;
                    d.StarSharpness = 1.65f;
                    d.AnamorphicStreak = 1.65f;
                    d.ShockRingStrength = 0.95f;
                    d.ChromaticFringe = 0.55f;
                    d.CoronaFilaments = 0.95f;
                    d.SparkCount = 105;
                    d.SparkHdrGain = 16.0f;
                    d.StreakLength = 1.45f;
                    d.StreakThickness = 0.13f;
                    d.SparkSpeed = 108.0f;
                    d.LifetimeMs = 420.0f;
                    d.CarbonForkChance = 0.44f;
                    d.EmberRatio = 0.18f;
                    d.FlashCoreHex = "#FFFFFF";
                    d.FlashHaloHex = "#1A75FF";
                    d.StreakHeadHex = "#F2FAFF";
                    d.StreakMidHex = "#38A8FF";
                    d.StreakTailHex = "#5A7CFF";
                    d.EmberHex = "#74D4FF";
                    d.LightBrightness = 8.5f;
                    d.LightRadius = 125.0f;
                    d.LightColorHex = "#58B2FF";
                    d.ClashCooldownMs = 40.0f;
                    d.MaxActiveFlashes = 12;
                    break;

                case "forged_steel":
                    d.FlashIntensity = 9.5f;
                    d.FlashSize = 3.8f;
                    d.FlashDurationMs = 64.0f;
                    d.StarRays = 6.0f;
                    d.StarSharpness = 1.50f;
                    d.AnamorphicStreak = 0.45f;
                    d.ShockRingStrength = 0.12f;
                    d.ChromaticFringe = 0.14f;
                    d.CoronaFilaments = 0.42f;
                    d.SparkCount = 52;
                    d.SparkHdrGain = 9.0f;
                    d.StreakLength = 1.08f;
                    d.StreakThickness = 0.095f;
                    d.SparkSpeed = 88.0f;
                    d.Gravity = 165.0f;
                    d.LifetimeMs = 330.0f;
                    d.CarbonForkChance = 0.48f;
                    d.EmberRatio = 0.26f;
                    d.FlashCoreHex = "#FFFDF6";
                    d.FlashHaloHex = "#FFC96E";
                    d.StreakHeadHex = "#FFFBE6";
                    d.StreakMidHex = "#FFC44A";
                    d.StreakTailHex = "#FF6D14";
                    d.EmberHex = "#E63508";
                    d.LightBrightness = 3.0f;
                    d.LightRadius = 64.0f;
                    d.LightDecayMs = 82.0f;
                    d.LightColorHex = "#FFE0A8";
                    d.ArmorMinAbsorb = 20.0f;
                    d.ClashCooldownMs = 65.0f;
                    d.MaxActiveFlashes = 6;
                    break;

                case "meitou_overdrive":
                    d.FlashIntensity = 34.0f;
                    d.FlashSize = 10.5f;
                    d.FlashDurationMs = 135.0f;
                    d.StarRays = 10.0f;
                    d.StarSharpness = 1.50f;
                    d.AnamorphicStreak = 2.20f;
                    d.ShockRingStrength = 1.30f;
                    d.ChromaticFringe = 0.70f;
                    d.CoronaFilaments = 1.15f;
                    d.SparkCount = 160;
                    d.SparkHdrGain = 20.0f;
                    d.StreakLength = 1.65f;
                    d.StreakThickness = 0.15f;
                    d.SparkSpeed = 122.0f;
                    d.LifetimeMs = 540.0f;
                    d.CarbonForkChance = 0.52f;
                    d.EmberRatio = 0.26f;
                    d.FlashCoreHex = "#FFFFFF";
                    d.FlashHaloHex = "#2EA2FF";
                    d.StreakHeadHex = "#F5FCFF";
                    d.StreakMidHex = "#62C2FF";
                    d.StreakTailHex = "#FFA83C";
                    d.EmberHex = "#FF4E14";
                    d.LightBrightness = 11.5f;
                    d.LightRadius = 155.0f;
                    d.LightDecayMs = 150.0f;
                    d.LightColorHex = "#80CCFF";
                    d.ClashCooldownMs = 20.0f;
                    d.MaxActiveFlashes = 16;
                    break;

                case "vanilla_compare":
                    d.On = false;
                    d.ReplaceVanillaSparks = false;
                    break;

                default:
                    d.Preset = "combat_balanced";
                    break;
            }
            d.Clamp();
            return d;
        }

        public static void ApplyPreset(string name)
        {
            lock (Sync)
            {
                Current = BuildPreset(name);
                Revision++;
            }
        }

        public static void Replace(SparkSettingsData data, string source)
        {
            if (data == null) return;
            data.Clamp();
            lock (Sync)
            {
                Current = data;
                LoadedFrom = source;
                Revision++;
            }
        }

        public static SparkSettingsData Snapshot()
        {
            lock (Sync)
            {
                return Current.Clone();
            }
        }

        public static void Initialize(string modFolder)
        {
            ModFolder = modFolder ?? "";
            string modCfg = string.IsNullOrEmpty(ModFolder) ? "" : Path.Combine(ModFolder, FileName);
            if (!TryLoadFile(LiveConfigPath, "live"))
            {
                if (!string.IsNullOrEmpty(modCfg))
                    TryLoadFile(modCfg, "mod");
            }
            try
            {
                string liveDir = Path.GetDirectoryName(LiveConfigPath);
                if (!string.IsNullOrEmpty(liveDir) && Directory.Exists(liveDir) && !File.Exists(LiveConfigPath))
                {
                    SaveFile(LiveConfigPath);
                }
            }
            catch { }
        }

        public static bool TryLoadFile(string path, string tag)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw)) return false;
                var opts = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    ReadCommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                };
                var parsed = JsonSerializer.Deserialize<SparkSettingsData>(raw, opts);
                if (parsed == null) return false;
                parsed.Clamp();
                lock (Sync)
                {
                    Current = parsed;
                    LoadedFrom = tag;
                    Revision++;
                }
                DateTime mt = File.GetLastWriteTimeUtc(path);
                if (path == LiveConfigPath) _lastLiveMtime = mt;
                else _lastModMtime = mt;
                return true;
            }
            catch (Exception e)
            {
                Log.Error("config load failed (" + path + "): " + e.Message);
                return false;
            }
        }

        public static bool SaveFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var snap = Snapshot();
                string json = JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true });
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json, Utf8NoBom);
                File.Move(tmp, path, overwrite: true);
                DateTime mt = File.GetLastWriteTimeUtc(path);
                if (path == LiveConfigPath) _lastLiveMtime = mt;
                else _lastModMtime = mt;
                return true;
            }
            catch (Exception e)
            {
                Log.Error("config save failed (" + path + "): " + e.Message);
                return false;
            }
        }

        public static void SaveAll()
        {
            if (!string.IsNullOrEmpty(ModFolder))
                SaveFile(Path.Combine(ModFolder, FileName));
            try
            {
                string liveDir = Path.GetDirectoryName(LiveConfigPath);
                if (!string.IsNullOrEmpty(liveDir) && Directory.Exists(liveDir))
                    SaveFile(LiveConfigPath);
            }
            catch { }
        }

        /// <summary>Fast non-blocking mtime check (~8 Hz) for live WebGUI edits and remote test triggers.</summary>
        public static string PollLiveUpdates()
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (now - _lastPollTicks < System.Diagnostics.Stopwatch.Frequency / 8)
                return null;
            _lastPollTicks = now;

            try
            {
                if (File.Exists(LiveConfigPath))
                {
                    DateTime mt = File.GetLastWriteTimeUtc(LiveConfigPath);
                    if (mt > _lastLiveMtime)
                    {
                        _lastLiveMtime = mt;
                        TryLoadFile(LiveConfigPath, "webgui");
                    }
                }
                else if (!string.IsNullOrEmpty(ModFolder))
                {
                    string modCfg = Path.Combine(ModFolder, FileName);
                    if (File.Exists(modCfg))
                    {
                        DateTime mt = File.GetLastWriteTimeUtc(modCfg);
                        if (mt > _lastModMtime)
                        {
                            _lastModMtime = mt;
                            TryLoadFile(modCfg, "mod");
                        }
                    }
                }
            }
            catch { }

            try
            {
                if (File.Exists(LiveCmdPath))
                {
                    DateTime mt = File.GetLastWriteTimeUtc(LiveCmdPath);
                    if (mt > _lastCmdMtime)
                    {
                        _lastCmdMtime = mt;
                        string raw = File.ReadAllText(LiveCmdPath, Encoding.UTF8).Trim();
                        try { File.Delete(LiveCmdPath); } catch { }
                        return raw;
                    }
                }
            }
            catch { }

            return null;
        }

        public static Vector3 HexToLinearRgb(string hex, Vector3 fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string s = hex.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length != 6) return fallback;
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
                return fallback;
            float r = ((rgb >> 16) & 0xFFu) / 255f;
            float g = ((rgb >> 8) & 0xFFu) / 255f;
            float b = (rgb & 0xFFu) / 255f;
            return new Vector3(MathF.Pow(r, 2.2f), MathF.Pow(g, 2.2f), MathF.Pow(b, 2.2f));
        }

        public static bool ApplyKeyValue(string key, string val)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            string k = key.Trim().ToLowerInvariant();
            string v = (val ?? "").Trim();
            var inv = CultureInfo.InvariantCulture;
            var cfg = Snapshot();

            bool ParseBool(out bool b)
            {
                string lv = v.ToLowerInvariant();
                if (lv == "1" || lv == "on" || lv == "true" || lv == "yes") { b = true; return true; }
                if (lv == "0" || lv == "off" || lv == "false" || lv == "no") { b = false; return true; }
                b = false;
                return false;
            }

            bool ok = true;
            switch (k)
            {
                case "on": if (ParseBool(out bool b0)) cfg.On = b0; else ok = false; break;
                case "replace":
                case "replacevanilla": if (ParseBool(out bool b1)) cfg.ReplaceVanillaSparks = b1; else ok = false; break;
                case "preset":
                    ApplyPreset(v);
                    return true;
                case "scale":
                case "globalscale": if (float.TryParse(v, NumberStyles.Float, inv, out float gs)) cfg.GlobalScale = gs; else ok = false; break;
                case "cooldown":
                case "cooldownms": if (float.TryParse(v, NumberStyles.Float, inv, out float cd)) cfg.ClashCooldownMs = cd; else ok = false; break;
                case "maxflashes": if (int.TryParse(v, NumberStyles.Integer, inv, out int mf)) cfg.MaxActiveFlashes = mf; else ok = false; break;
                case "flash":
                case "flashintensity": if (float.TryParse(v, NumberStyles.Float, inv, out float f0)) cfg.FlashIntensity = f0; else ok = false; break;
                case "flashsize": if (float.TryParse(v, NumberStyles.Float, inv, out float f1)) cfg.FlashSize = f1; else ok = false; break;
                case "flashms": if (float.TryParse(v, NumberStyles.Float, inv, out float f2)) cfg.FlashDurationMs = f2; else ok = false; break;
                case "rays":
                case "starrays": if (float.TryParse(v, NumberStyles.Float, inv, out float f3)) cfg.StarRays = f3; else ok = false; break;
                case "anamorphic": if (float.TryParse(v, NumberStyles.Float, inv, out float f4)) cfg.AnamorphicStreak = f4; else ok = false; break;
                case "shockring": if (float.TryParse(v, NumberStyles.Float, inv, out float f5)) cfg.ShockRingStrength = f5; else ok = false; break;
                case "count":
                case "sparkcount": if (int.TryParse(v, NumberStyles.Integer, inv, out int i0)) cfg.SparkCount = i0; else ok = false; break;
                case "hdr":
                case "sparkhdr": if (float.TryParse(v, NumberStyles.Float, inv, out float f6)) cfg.SparkHdrGain = f6; else ok = false; break;
                case "length":
                case "streaklength": if (float.TryParse(v, NumberStyles.Float, inv, out float f7)) cfg.StreakLength = f7; else ok = false; break;
                case "thickness": if (float.TryParse(v, NumberStyles.Float, inv, out float f8)) cfg.StreakThickness = f8; else ok = false; break;
                case "speed": if (float.TryParse(v, NumberStyles.Float, inv, out float f9)) cfg.SparkSpeed = f9; else ok = false; break;
                case "gravity": if (float.TryParse(v, NumberStyles.Float, inv, out float f10)) cfg.Gravity = f10; else ok = false; break;
                case "forks": if (float.TryParse(v, NumberStyles.Float, inv, out float f11)) cfg.CarbonForkChance = f11; else ok = false; break;
                case "bounce": if (ParseBool(out bool b2)) cfg.GroundBounce = b2; else ok = false; break;
                case "noanimal":
                case "noanimalsparks":
                case "nobonedogs": if (ParseBool(out bool b4)) cfg.NoAnimalSparks = b4; else ok = false; break;
                case "light":
                case "dynamiclight": if (ParseBool(out bool b3)) cfg.DynamicLightOn = b3; else ok = false; break;
                case "lightbrightness": if (float.TryParse(v, NumberStyles.Float, inv, out float f12)) cfg.LightBrightness = f12; else ok = false; break;
                case "lightradius": if (float.TryParse(v, NumberStyles.Float, inv, out float f13)) cfg.LightRadius = f13; else ok = false; break;
                case "flashcore": cfg.FlashCoreHex = v; break;
                case "flashhalo": cfg.FlashHaloHex = v; break;
                case "lightcolor": cfg.LightColorHex = v; break;
                default: ok = false; break;
            }
            if (ok)
            {
                cfg.Preset = "custom";
                Replace(cfg, "console");
            }
            return ok;
        }
    }
}
