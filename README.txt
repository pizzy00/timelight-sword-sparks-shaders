TimeLight Sword Sparks Shaders 1.0.0
=====================================

Native Vulkan HDR analytic sword-clash sparks, realistic forged-steel and
electric flashes, carbon-steel mid-air micro-forks, ground ricochets,
dynamic 3D clash lights, and an optional live WebGUI for MeitouClient.

Requires MeitouClient 0.24.x, 0.25.x, or 0.26.x (tested on 0.25.0 and 0.26.2).
Does NOT run on stock Kenshi or RE_Kenshi.

INSTALL
-------
1. Copy the TimeLightSwordSparksShaders folder into your Kenshi mods folder.
2. Tick TimeLightSwordSparksShaders in the MeitouClient launcher.
3. Optional quick off switch: create an empty file named "off" inside the mod
   folder to disable all patches without removing the mod.

TUNING OPTIONS
--------------
1. In-Game Settings:
   Open Settings > Mods > TimeLight Sword Sparks Shaders.

2. Console Commands:
   sparks                        print live JSON status and telemetry
   sparks on | off               enable or disable live
   sparks preset <name>          combat_balanced | tactical_crisp | forged_steel |
                                 electric_katana | arc_plasma_blue |
                                 meitou_overdrive | vanilla_compare
   sparks test [robot]           fire a live 3D clash right at your camera target
   sparks duel                   fire a 5-hit sword duel sequence at your camera
   sparks set <key> <value>      live-tune any parameter (scale, flash, flashsize,
                                 count, hdr, length, thickness, cooldown, light, etc.)
   sparks clear                  clear active particles
   sparks save                   save current settings to timelight-sparks.json

3. Optional Live WebGUI (zero dependencies, Python 3):
   From inside the TimeLightSwordSparksShaders folder, run:
     python webgui/sparks_webgui.py
   Then open http://127.0.0.1:9201/ in your browser while Kenshi is running.
   Changes hot-reload into the live game in under 150 ms with no restart.
   Includes a 60 FPS interactive preview, quick intensity nudge buttons
   (-25%, -12%, +15%, +30%), all 7 presets, hex color pickers, crowd-limit
   sliders, and one-click in-game test buttons.

NOTES
-----
- The compiled DLL is named Meitou.Tests.dll on purpose: MeitouClient grants
  internal renderer access (InternalsVisibleTo) to that assembly name. Each
  code mod runs in its own AssemblyLoadContext. Full source is GPL-3.0-or-later.
- Default preset is Natural Steel (combat_balanced), tuned so sparks look crisp
  and realistic without distracting from group combat. Switch to Subtle Steel
  (tactical_crisp) for even lighter brawls, or Electric Katana / Arc Plasma Blue
  for bright electric blue-white clashes.

LICENSE
-------
Copyright (C) 2026 TimeLight contributors.
GPL-3.0-or-later. See LICENSE. Uses Harmony (MIT), shipped with MeitouClient.
