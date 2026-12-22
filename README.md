# TimeLight Sword Sparks Shaders

Replaces Kenshi's blocky 5x5 vanilla `kenshi_sparks` sprites with infinite-resolution analytical Vulkan HDR shader sword-clash sparks, natural forged-steel and electric clash flashes, carbon-steel mid-air micro-forks, true terrain ground ricochets, real-time 3D dynamic point lights, and an optional live WebGUI tuning deck for **MeitouClient**.

- **Needs:** [MeitouClient](https://github.com/VlcekM/MeitouClient) 0.28.x through 0.43.x (tested on official stable 0.43.3, `>=0.28.0 <0.44.0`). Does not run on stock Kenshi or RE_Kenshi.
- **Install, presets, settings, WebGUI, console commands:** [README.txt](README.txt) · **Changes:** [CHANGELOG.md](CHANGELOG.md)
- **Building from source:** [BUILDING.txt](BUILDING.txt)
- **License:** GPL-3.0-or-later ([LICENSE](LICENSE)). Uses Harmony (MIT), shipped with MeitouClient.

## Features

- **Analytical Vulkan HDR Shaders:** Zero low-res spark textures. Draws velocity-stretched razor spark needles and optical clash flares directly into MeitouClient's full-resolution `RGBA16F` HDR scene color buffer and reversed-Z depth buffer before HDR Bloom and tonemapping, so sparks occlude cleanly behind characters, blades, and walls.
- **Natural Multi-Tone Forged Steel Default:** White-hot impact core (`#FFFDF5`) with a warm golden steel corona, white-gold leading tips, forged-steel yellow mid-streaks, molten amber-orange cooling tails, and forge-red embers. Striking skeletons and robots automatically sparks electric sapphire-cyan.
- **Real 3D Ballistic Physics & Oxidation:** Impact-plane blade deflection fan, gravity, aerodynamic drag, 3D curl-noise air turbulence, high-carbon steel mid-air branching micro-forks, oxidation scintillation flicker, and true terrain-height ground ricochets via `TerrainRenderer.HeightAt`.
- **Real-Time 3D Dynamic Point Lights:** Injects fast-decaying `WorldLight` flashes into `WorldLamps.Moving` so clashes briefly glint off fighters' faces, swords, and metal armor day and night.
- **Combat Readability & Brawl Throttle:** Tuned out of the box so sparks accent sword fights without distracting from combat, with a spatial brawl flash cooldown and max-overlapping-flashes cap for large squad raids.
- **In-Game Settings, Console, and Optional Live WebGUI:** Tune presets and sliders in **Settings > Mods > TimeLight Sword Sparks Shaders**, live in the console (`sparks ...`), or run the zero-dependency Python WebGUI (`webgui/sparks_webgui.py`) for an interactive 60 FPS preview, quick intensity nudges, hex color pickers, and one-click in-game test clashes with instant hot-reload.

## Curated Presets

1. **Natural Steel (`combat_balanced`, default):** Dialed-back realistic forged-steel sparks and tight flash that keep group fights crisp and readable.
2. **Subtle Steel (`tactical_crisp`):** Ultra-light steel glints and 18 fine sparks for huge squad brawls.
3. **Hot Forge Steel (`forged_steel`):** Richer gold-and-orange carbon-steel shower with heavier mid-air branching forks.
4. **Electric Katana (`electric_katana`):** Electric blue-white corona with warm golden-orange cooling tails.
5. **Arc Plasma Blue (`arc_plasma_blue`):** High-voltage sapphire/cyan clash flash, sharper starburst rays, and blue 3D lighting.
6. **Meitou Overdrive (`meitou_overdrive`):** Maximum cinema HDR bloom, 160 streaks, and wide blade-aligned anamorphic flare.
7. **Vanilla Compare (`vanilla_compare`):** Temporarily disables the mod so you can A/B compare against vanilla sprites.

## Quick Install

1. Download **TimeLightSwordSparksShaders-1.5.3.zip** (or the latest release) from [Releases](../../releases), or subscribe on [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3853244936).
2. Extract the `TimeLightSwordSparksShaders` folder into your Kenshi `mods` folder.
3. Enable `TimeLightSwordSparksShaders` in the MeitouClient launcher.
4. Optional live WebGUI: run `python webgui/sparks_webgui.py` inside the mod folder and open `http://127.0.0.1:9201/` while the game is running.

Built by the Kenshi Live Show team (beta / work in progress, AI-assisted coding and tooling). Bug reports and feedback: [MeitouClient Modding Discord](https://discord.gg/uz6HxCxSWx) or open an issue on GitHub.

Kenshi Live Show: a brutal Kenshi crew with dark anime vibes, live 24/7 on [Twitch](https://twitch.tv/beepistoostrong) · [YouTube](https://www.youtube.com/@BeepIsTooStrong) · [Kick](https://kick.com/beepistoostrong) · [Rumble](https://rumble.com/user/BeepIsTooStrong) | @BeepIsTooStrong
