# IBRA TRAINER — إبرا تراينر
Creator: إبراهيم الخزرجي / Ibrahim Al-Khazraji · IBRA PROGRAM
An independent single-player trainer included in IBRA Launcher under Mods > IBRA TRAINER. Uses the original IBRA logo and an original bilingual keyboard-driven overlay, with the familiar order of top-level categories. F4 opens/closes; arrows navigate; Enter selects; Backspace returns.
 
## Review build, not a finished ViceX replacement
This is the first implementation, not a complete parity release. Tested using the Lua 5.4 fake runtime; actual rendering, input and native behavior in Darner and other runners require testing on a backup save. Use ViceHook 0.31.0. Do not run two F4 trainers at the same time. Preserve existing ViceX binaries and configuration. A tester must explicitly deactivate ViceX before invoking the new F4 menu, and retain F12 for ViceMenu. No changes to antivirus, saves, controls, RPFs, runtime caches, runner configuration or game installation are needed for the package.

Supported in the review implementation:
- Player: damage immunity, clearing wanted level, health, cleaning, basic movement and defense.
- Appearance: dynamic per-character body controls from the public documented SDK; left/right adjust by 0.1 and read back acknowledged writes; reset to the original values for the same character. Unknown control IDs are shown as IDs, not guessed labels. No body presets or complete outfit catalog yet. Current outfit pieces can be read/re-equipped and a saved look restored, subject to game support.
- Vehicles: repair, wash, engine, example model spawning.
- Weapons: pistol and unlimited magazine.
- World: clock and slow motion; teleport: ten saved location slots and undo.
- Display: FPS, coordinates and speed overlay. Settings: Arabic/English and reset. New F4 entry opens the original Nightlife business menu when the updated Nightlife script is installed.
- Missions: state read only. Partner, mission skips/restarts, full wardrobe catalog, criminal profile, banking, radio, vehicle customization, weather/traffic, search of every action and many other features remain unimplemented. Unavailable entries are explicitly labelled; do not advertise full parity.

## Installation for review only
From IBRA Launcher 1.0.4 or later, open Mods > IBRA TRAINER and choose Install IBRA TRAINER. Select the actual mods folder, confirm, and restart only after you have closed any competing trainer. The launcher embeds the three verified original files and backs up the old trainer folder outside scripts. It never edits another trainer. F12 remains ViceMenu/Nightlife.
Place scripts/ibra-trainer in mods/scripts/ibra-trainer beside the existing Nightlife folder. Do not overwrite that folder's store.json. Existing live Nightlife customizations must be merged before applying its optional event-handler change. Test in a backup save after exiting the running game. Do not overwrite the current runner or ViceX.

Source API: https://github.com/0x000NULL/vicehook/blob/v0.31.0/docs/lua-api.md
No ViceX source code, artwork or binary is used, and no game assets are shipped.
