# Persistence (saving)

**Status: stages 1 and 2 IMPLEMENTED in source (stage 1 2026-12-02, stage 2 2026-12-03), awaiting Unity playtest. Stages 3 and 4 are not yet authorized.** Unmarked items below are PROPOSED. See [Multiplayer](Multiplayer.md).

## Stage 1 as built
- Code: `PilotSave.cs` (data and file storage, no Unity dependencies) and `Saving.cs` (autosave, resume, prompt).
- Saved: galaxy seed and size, starting-location choice, pilot name and portrait, simulation clock, shipboard and CGB credits, Standing.
- Saves when a new pilot starts, every 15 seconds and on quitting (including stopping Play in the editor).
- File: `pilot.json` in Unity's persistent data folder, normally `%USERPROFILE%\AppData\LocalLow\DefaultCompany\UniCom`. `pilot.backup.json` is the copy before the last write.
- When a saved pilot exists, a screen offers **Continue** or **New Pilot**. Starting a new pilot keeps one copy of the old one as `pilot.previous.json`. This screen was chosen during implementation and awaits owner review.
- Limits until later stages: discovery, market stock, illicit cooldowns and Wanted status reset. Credits spent on any of these stay spent.

## Stage 2 as built
- Code: `SavingShip.cs` (capture and restore), `SavedShip` and related classes in `PilotSave.cs`.
- Saved: ship class (or lifepod), upgrades, modules, hull and shields, reactor power allocation, module power, probe charges and remaining cooldowns, cargo with average cost and stolen flags, position and heading, docked station, destroyed-awaiting-recovery state.
- Save format version 2. A stage 1 save still loads, with the starting ship at the starting location.
- Not saved: magazine contents (ammunition is not consumed at present), weapon group modes, drive cooldowns, deployed probes, interdictor fields and tows.
- If resuming fails part way, autosave is switched off for that session so the saved file is kept.

Resume rules chosen during implementation, **awaiting owner review**:
- The ship resumes at the saved position and heading, at rest, with drive and autopilot off.
- A bridge or wormhole transit in progress resumes as completed at the destination.
- Modules resume switched off. Cooldowns pause while the game is closed. A deployed probe is lost and starts its 600-second cooldown.
- A tow is released.
- A pilot in a lifepod resumes in the lifepod. A destroyed ship resumes at the recovery choice.

## Approved
- **APPROVED (2026-12-02): the pilot resumes where they disconnected**, whether in open space, docked at a station or elsewhere.
- **APPROVED (2026-12-02): autosave only.** No manual save and load.
- **APPROVED (2026-12-02): consequences persist.** Closing the game during combat or while Wanted keeps Wanted status and losses.

## Goal
Close the game and resume the same pilot in the same universe, in a form a persistent server could later own.

## Proposed approach
- One versioned data model, separate from the game objects and from the screen code, written as a local JSON file in Unity's persistent data folder.
- Save the galaxy seed plus changes, not the whole galaxy. Generation changes can then alter an existing universe, so the save records a version number.
- All reading and writing goes through one storage interface so a server can replace the local file later.
- Write to a temporary file and then swap it in, keeping one previous copy.

## What would be saved
| Stage | State |
|---|---|
| 1. Pilot and universe | seed, simulation clock, pilot name, shipboard and bank credits, Standing |
| 2. Ship | ship class, upgrades, modules, hull and shields, cargo with average cost and stolen flags, consumables, magazines, exact position and heading, docked station if any |
| 3. World | discovery and charting, station market orders, illicit cooldowns |
| 4. Law | Wanted incidents, Security Alert, IFF compromise |

Not saved: individual ambient NPCs, projectiles, effects. HUD layout already uses PlayerPrefs.

## Still open
- Owner review of the stage 2 resume rules above.
- Ambient NPCs are not saved, so closing the game during a fight removes the attackers. Whether that should be possible (for example, save nearby hostile ships or have them return on resume).
- Because Wanted status must persist from the first playable save, the Wanted part of stage 4 cannot be left until last.
