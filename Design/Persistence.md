# Persistence (saving)

**Status: PROPOSED. Not authorized for implementation.** Saving is an agreed upcoming priority; the choices below are not yet approved. See [Multiplayer](Multiplayer.md).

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
| 2. Ship | ship class, upgrades, modules, hull and shields, cargo with average cost and stolen flags, consumables, magazines, location or docked station |
| 3. World | discovery and charting, station market orders, illicit cooldowns |
| 4. Law | Wanted incidents, Security Alert, IFF compromise |

Not saved: individual ambient NPCs, projectiles, effects. HUD layout already uses PlayerPrefs.

## Decisions needed from the owner
1. Autosave only (consequences stick), or also manual save and load? Recommended: autosave only.
2. Where does the pilot resume: last docked station, or the exact position in space? Recommended: last docked station.
3. If the game closes during combat or while Wanted, what happens? Recommended: Wanted and losses persist.
