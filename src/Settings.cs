// TimeLight Real Sword Sparks: in-game Settings > Mods UI registration.
// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Meitou.Modding;

namespace TimeLightSparks
{
    public sealed class SparkModSettings
    {
        [Setting("Real sword sparks", Hint = "Enable TimeLight Vulkan HDR sword clash sparks & electric blue-white flash")]
        public bool On { get; set; } = true;

        [Setting("Preset", Hint = "Curated sword spark styles (full live tuning + preview available in WebGUI on port 9201)",
            Options = new[] { "combat_balanced", "tactical_crisp", "electric_katana", "forged_steel", "arc_plasma_blue", "meitou_overdrive", "vanilla_compare", "custom" })]
        public string Preset { get; set; } = "combat_balanced";

        [Setting("Overall intensity scale", Hint = "Master multiplier for flash brightness, size, spark count, and 3D light", Min = 0.25, Max = 1.75, Step = 0.05)]
        public float GlobalScale { get; set; } = 1.0f;

        [Setting("Brawl flash cooldown (ms)", Hint = "Prevents overlapping flash strobing in big group fights while keeping 1v1 duels crisp", Min = 0, Max = 250, Step = 5)]
        public float ClashCooldownMs { get; set; } = 65f;

        [Setting("Replace vanilla 8-bit sparks", Hint = "Suppresses Kenshi's blocky 5x5 vanilla kenshi_sparks sprites")]
        public bool ReplaceVanilla { get; set; } = true;

        [Setting("Flash HDR intensity", Hint = "Peak HDR brightness of the clash flash (drives real Bloom)", Min = 0, Max = 50, Step = 1)]
        public float FlashIntensity { get; set; } = 22f;

        [Setting("Flash size", Hint = "Radius of the electric clash flash in world units", Min = 1, Max = 25, Step = 0.5)]
        public float FlashSize { get; set; } = 7.5f;

        [Setting("Anamorphic blade streak", Hint = "Cinema lens flare stretch aligned with the sword clash", Min = 0, Max = 3.5, Step = 0.1)]
        public float AnamorphicStreak { get; set; } = 1.45f;

        [Setting("Sparks per clash", Hint = "Number of high-detail ballistic spark streaks per parry", Min = 10, Max = 240, Step = 6)]
        public float SparkCount { get; set; } = 96f;

        [Setting("Spark HDR glow", Hint = "HDR brightness of hot velocity-stretched metal sparks", Min = 1, Max = 35, Step = 1)]
        public float SparkHdrGain { get; set; } = 14f;

        [Setting("Streak length", Hint = "Motion-blur velocity stretch multiplier", Min = 0.3, Max = 3.0, Step = 0.05)]
        public float StreakLength { get; set; } = 1.35f;

        [Setting("Carbon micro-forks", Hint = "Probability of sparks splitting mid-flight like real high-carbon steel", Min = 0, Max = 0.85, Step = 0.05)]
        public float CarbonForks { get; set; } = 0.38f;

        [Setting("Ground ricochet bounce", Hint = "Sparks bounce and skitter off real terrain height", Min = 0, Max = 1, Step = 1)]
        public bool GroundBounce { get; set; } = true;

        [Setting("Dynamic 3D flash light", Hint = "Casts real 3D flash point light onto fighters, armor, and ground")]
        public bool DynamicLight { get; set; } = true;

        [Setting("Flash light brightness", Hint = "Intensity of the real 3D clash point light", Min = 0, Max = 20, Step = 0.5)]
        public float LightBrightness { get; set; } = 1.9f;

        [Setting("No animal / bonedog sparks", Hint = "Organic animals (bonedogs, beak things, etc.) do not cause sparks with teeth/claws; robotic spiders still spark")]
        public bool NoAnimalSparks { get; set; } = true;
    }

    internal static class SparkOptions
    {
        private static SparkModSettings _settings;
        private static ModSettingsGroup _group;
        private static bool _syncing;

        public static void Start(ModContext context)
        {
            SparkConfig.Initialize(context.Folder);
            var cfg = SparkConfig.Current;

            _settings = new SparkModSettings
            {
                On = cfg.On,
                Preset = cfg.Preset,
                GlobalScale = cfg.GlobalScale,
                ClashCooldownMs = cfg.ClashCooldownMs,
                ReplaceVanilla = cfg.ReplaceVanillaSparks,
                FlashIntensity = cfg.FlashIntensity,
                FlashSize = cfg.FlashSize,
                AnamorphicStreak = cfg.AnamorphicStreak,
                SparkCount = cfg.SparkCount,
                SparkHdrGain = cfg.SparkHdrGain,
                StreakLength = cfg.StreakLength,
                CarbonForks = cfg.CarbonForkChance,
                GroundBounce = cfg.GroundBounce,
                DynamicLight = cfg.DynamicLightOn,
                LightBrightness = cfg.LightBrightness,
                NoAnimalSparks = cfg.NoAnimalSparks,
            };

            _group = context.AddSettings(_settings);
            _group.Changed += s => OnSettingChanged(s.Key);
        }

        private static void OnSettingChanged(string key)
        {
            if (_syncing || _settings == null) return;
            var cfg = SparkConfig.Snapshot();

            switch (key)
            {
                case nameof(SparkModSettings.On): cfg.On = _settings.On; break;
                case nameof(SparkModSettings.Preset):
                    if (_settings.Preset != "custom")
                    {
                        SparkConfig.ApplyPreset(_settings.Preset);
                        SyncBack();
                        SparkConfig.SaveAll();
                        return;
                    }
                    break;
                case nameof(SparkModSettings.ReplaceVanilla): cfg.ReplaceVanillaSparks = _settings.ReplaceVanilla; break;
                case nameof(SparkModSettings.GlobalScale): cfg.GlobalScale = _settings.GlobalScale; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.ClashCooldownMs): cfg.ClashCooldownMs = _settings.ClashCooldownMs; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.FlashIntensity): cfg.FlashIntensity = _settings.FlashIntensity; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.FlashSize): cfg.FlashSize = _settings.FlashSize; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.AnamorphicStreak): cfg.AnamorphicStreak = _settings.AnamorphicStreak; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.SparkCount): cfg.SparkCount = (int)MathF.Round(_settings.SparkCount); cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.SparkHdrGain): cfg.SparkHdrGain = _settings.SparkHdrGain; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.StreakLength): cfg.StreakLength = _settings.StreakLength; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.CarbonForks): cfg.CarbonForkChance = _settings.CarbonForks; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.GroundBounce): cfg.GroundBounce = _settings.GroundBounce; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.DynamicLight): cfg.DynamicLightOn = _settings.DynamicLight; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.LightBrightness): cfg.LightBrightness = _settings.LightBrightness; cfg.Preset = "custom"; break;
                case nameof(SparkModSettings.NoAnimalSparks): cfg.NoAnimalSparks = _settings.NoAnimalSparks; cfg.Preset = "custom"; break;
            }

            SparkConfig.Replace(cfg, "settings");
            SparkConfig.SaveAll();
        }

        private static void SyncBack()
        {
            if (_settings == null) return;
            _syncing = true;
            try
            {
                var cfg = SparkConfig.Current;
                _settings.On = cfg.On;
                _settings.GlobalScale = cfg.GlobalScale;
                _settings.ClashCooldownMs = cfg.ClashCooldownMs;
                _settings.ReplaceVanilla = cfg.ReplaceVanillaSparks;
                _settings.FlashIntensity = cfg.FlashIntensity;
                _settings.FlashSize = cfg.FlashSize;
                _settings.AnamorphicStreak = cfg.AnamorphicStreak;
                _settings.SparkCount = cfg.SparkCount;
                _settings.SparkHdrGain = cfg.SparkHdrGain;
                _settings.StreakLength = cfg.StreakLength;
                _settings.CarbonForks = cfg.CarbonForkChance;
                _settings.GroundBounce = cfg.GroundBounce;
                _settings.DynamicLight = cfg.DynamicLightOn;
                _settings.LightBrightness = cfg.LightBrightness;
                _settings.NoAnimalSparks = cfg.NoAnimalSparks;
            }
            finally
            {
                _syncing = false;
            }
        }
    }
}
