# Changelog

All notable changes to TimeLight Sword Sparks Shaders. The player manual is [README.txt](README.txt).

## 1.0.2 (2026-12-07)

- **Eikonal terrain SDF slope ricochets (`SparkSimulation.cs`):** Ground bounces now evaluate the first-order eikonal signed distance and exact unit outward terrain gradient normal (central finite differences only inside the coarse tubular contact zone, zero extra cost in mid-air). Sparks flying horizontally or at shallow angles into Kenshi dunes, rocky slopes, and hillsides now deflect naturally off the real slope normal via closest-point pushout and tangent-plane projection (`P_T = I - n n^T`) instead of flat vertical bounce.
- **Analytical tapered-capsule tubular-boundary SDF (`SparkShaders.cs`):** Upgraded ballistic spark streaks to exact 2D segment closest-point distance with a smoothly tapered tubular radius, giving an isotropic rounded molten pinhead and clean razor tail taper with zero end-cap pinching.
- **Expanded test & perf verification (`checks/Program.cs`):** Added SDF slope-normal, tangent-projector, horizontal-hillside bounce, and noise-floored log-gap frame-time stability checks.

## 1.0.1 (2026-12-04)

- **No Animal / Bonedog Sparks (`NoAnimalSparks`, ON by default):** Organic animals (Bonedogs, Beak Things, Bulls, Garru, Goats, Crabs, Skin Spiders, River Raptors, etc.) no longer cause sparks when biting/attacking a blocking fighter or getting struck, while leaving block sound effects completely untouched. Mechanical creatures (Iron Spiders, Security Spiders, Cleanser Units) and Skeletons still spark as metal. Toggleable in **Settings > Mods > TimeLight Sword Sparks Shaders**, the live WebGUI (**Combat & Crowd Limits** tab), or DevConsole (`sparks set noanimal on|off`).

## 1.0.0 (2026-12-04)

First public release, built against MeitouClient 0.26.2 and compatible with 0.24.x, 0.25.x, and 0.26.x (`>=0.24.0 <0.27.0`).

### Features
- **Infinite-resolution analytical Vulkan HDR shaders (`SparkShaders.cs`, `SparkRenderer.cs`):** Replaces Kenshi's 4x4 / 5x5 blocky `kenshi_sparks` sprites with velocity-stretched razor spark needles, Lorentzian optical core flash, diffraction starburst glint, blade-aligned anamorphic streak, angular plasma filaments, and subtle optical dispersion rendered directly into `PostProcess.SceneTargets` (`RGBA16F` HDR + reversed-Z depth) before Bloom and tonemapping.
- **Natural forged-steel default palette (`combat_balanced`):** Incandescent white-hot core, warm golden corona, white-gold tips, bright steel-gold mid-streaks, molten amber-orange cooling tails, and forge-red embers. Skeleton and robot hits automatically spark electric blue-white.
- **3D ballistic physics & steel oxidation (`SparkSimulation.cs`):** Blade-impact deflection fan, gravity, aerodynamic drag, 3D curl-noise air turbulence, high-carbon steel mid-air branching forks, oxidation scintillation, and true terrain-height ground ricochets.
- **Real-time 3D dynamic point lights (`WorldLamps.Moving`):** Fast-decaying clash lights illuminate nearby fighters, weapons, and armor day and night.
- **Brawl readability controls:** Overall intensity scale, spatial per-area clash cooldown, max overlapping flashes cap, and configurable armor-absorb threshold.
- **In-game Settings > Mods, DevConsole (`sparks ...`), and live WebGUI (`webgui/sparks_webgui.py`):** 7 presets, quick intensity nudge buttons, 30+ sliders, hex color pickers, interactive 60 FPS browser preview, live telemetry, and one-click in-game test bursts with instant hot-reload.
