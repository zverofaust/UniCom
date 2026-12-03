# Persistence (saving)

**Status: PROPOSED, except where marked APPROVED. Not authorized for implementation.** Saving is an agreed upcoming priority. See [Multiplayer](Multiplayer.md).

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

## What resuming in place requires (PROPOSED)
- Position cannot wait for stage 3 or 4: it is part of stage 2.
- Save on quitting and also every so often, so a crash loses little. After a crash the pilot resumes at the last autosave.
- Ambient NPCs are not saved, so closing the game during a fight would remove the attackers. This needs a rule.
- Rules are needed for closing mid-action: R-Drive, bridge or wormhole transit, towing, lifepod. Suggested: same position and heading, at rest, drive disengaged; a transit in progress completes on resume.

## Still open
- Whether quitting should be able to remove attackers (for example, save nearby hostile ships or have them return on resume).
- Rules for towing and lifepod on resume.
- Because Wanted status must persist from the first playable save, the Wanted part of stage 4 cannot be left until last.
