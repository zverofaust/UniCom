# Persistence (saving)

**Status: stages 1 to 4 IMPLEMENTED in source (stage 1 2026-12-02, the rest 2026-12-03), awaiting Unity playtest.** Unmarked items below are PROPOSED. See [Multiplayer](Multiplayer.md).

## Stage 1 as built
- Code: `PilotSave.cs` (data and file storage, no Unity dependencies) and `Saving.cs` (autosave, resume, prompt).
- Saved: galaxy seed and size, starting-location choice, pilot name and portrait, simulation clock, shipboard and CGB credits, Standing.
- Saves when a new pilot starts, every 15 seconds and on quitting (including stopping Play in the editor).
- File: `pilot.json` in Unity's persistent data folder, normally `%USERPROFILE%\AppData\LocalLow\DefaultCompany\UniCom`. `pilot.backup.json` is the copy before the last write.
- When a saved pilot exists, a screen offers **Continue** or **New Pilot**. Starting a new pilot keeps one copy of the old one as `pilot.previous.json`. This screen was chosen during implementation and awaits owner review.
- Discovery, markets and cooldowns were added by stage 3.

## Stage 2 as built
- Code: `SavingShip.cs` (capture and restore), `SavedShip` and related classes in `PilotSave.cs`.
- Saved: ship class (or lifepod), upgrades, modules, hull and shields, reactor power allocation, module power, probe charges and remaining cooldowns, cargo with average cost and stolen flags, position and heading, docked station, destroyed-awaiting-recovery state.
- Save format version 2. A stage 1 save still loads, with the starting ship at the starting location.
- Not saved: magazine contents (ammunition is not consumed at present), weapon group modes, drive cooldowns, deployed probes, interdictor fields and tows.
- If resuming fails part way, autosave is switched off for that session so the saved file is kept.
- Unreadable saves and missing ships are covered under Protecting unreadable saves below.

Resume rules chosen during implementation, **awaiting owner review**:
- The ship resumes at the saved position and heading, at rest, with drive and autopilot off.
- A bridge or wormhole transit in progress resumes as completed at the destination.
- Modules resume switched off. Cooldowns pause while the game is closed. A deployed probe is lost and starts its 10-second cooldown.
- A tow is released.
- A pilot in a lifepod resumes in the lifepod. A destroyed ship resumes at the recovery choice.

## Stage 3 as built (world)
- Code: `SavingWorld.cs` (capture and restore), `SavedWorld` and related classes in `PilotSave.cs`.
- Saved: visited sectors, explored, known and scanned systems, charted wormholes, commodity orders for markets with stock still short from the player's trading (see below), ships already bought from a shipyard's current stock, robbery, theft and hacking cooldowns, and the docked hacking session (failed attempts and access).
- Save format version 4. Older saves still load without world data.
- Not saved: station contact conversations and bribes, hail rumours already given, identified ships, map pings and surveys in progress. Since #55 market refreshes are reproduced exactly after resuming (see Markets since #55).

## Stage 4 as built (law)
- Code: `SavingLaw.cs` (capture and restore, part of `WorldTraffic`), `SavedLaw` and related classes in `PilotSave.cs`.
- Saved: the player's Wanted incident (CSP, jurisdiction, countdown, last known position, failure-to-comply progress), local Security Alerts, undiscovered missing vessels, civilian reports not yet sent, and the system where the IFF mask is compromised.
- Save format version 3. Older saves still load without Wanted data.
- Not saved: responder ships, incidents against NPC suspects, and which victims an incident already counted (the victims themselves are not saved).

Resume rules chosen during implementation, **awaiting owner review**:
- Countdowns pause while the game is closed.
- A civilian who had not yet reported does so immediately on resume, as when the attacker is no longer available.
- If security had sensor contact within the last 60 seconds, new responders are sent 5 to 20 seconds after resume.

## Missions as built
**IMPLEMENTED (#42, 2026-12-04); owner playtested.**
- Code: `SavingMissions.cs`, `SavedMissions` and related classes in `PilotSave.cs`.
- Saved: accepted jobs (active and recently finished) with status, deadline and payout, Cargo Shipments aboard, and the current 15-minute period's job board offers. Accepted jobs keep the payout agreed. Offers priced by an earlier playtest build's formula are discarded and the board is made afresh.
- Save format version 5. Older saves still load, with no jobs. Earlier versions of the game cannot open a version 5 save.
- Deadlines are simulation clock times, so they pause while the game is closed and reloading does not reset them.
- See [Missions](Missions.md).

## Station markets and the economy (stage 4)
Station orders for the seven economy goods come from the saved economy and are not saved. Black Market Goods orders and Pirate Haven markets are saved as before; the save format version is unchanged (see [EconomyMarket](EconomyMarket.md)).

Saved procurement jobs also store the need text and purpose; saved freight jobs store the good and purpose (stage 5, [EconomyCharters](EconomyCharters.md)). The economy's saved state is version 2: it adds jobs' claims and the recent full-load flows behind Charters.

## Save version 7
Version 7 added the living economy (`economyState`, one text block; see [EconomySaving](EconomySaving.md)). Older saves load and their economy starts afresh and runs on to the saved clock.

## Save version 6
Saves are written as version 6, which marks those made while a Connections slider was tried (#48). It holds no extra data. The number was kept so those saves still load. Older saves load too; earlier versions of the game cannot open a version 6 save.

## Market Leads attempts and Procurement jobs
**IMPLEMENTED #44 and #50, owner playtested.** Used Market Leads attempts, including unpaid offers, are saved with the world. Procurement jobs and offers are saved with missions. The save format version is unchanged: older saves load without them, and an earlier build ignores them.

## Payment source
**IMPLEMENTED #43; owner playtested.** The CGB Balance or Wallet choice is saved with the pilot (`payFromBank` in `PilotSave.cs`). The save format version is unchanged: older saves load as Wallet, and an earlier build ignores it.

## Earnings figures
**IMPLEMENTED (2026-12-04); owner playtested.** The earnings tracker's totals are saved with the pilot (`SavedEarnings` in `PilotSave.cs`). The save format version is unchanged: older saves load with empty figures, and an earlier build ignores them and drops them on its next save. See [Economy](Economy.md).

## Reporting save failures
**IMPLEMENTED (source); owner playtested and passed 2026-12-08.** The new failure cases were forced in a test copy, not by hand.
- Any fault while gathering or writing a save, not only a file error, adds "Autosave failed" to the ship log. It appears once until a save succeeds again, with the full details once in the Unity Console. Autosave keeps retrying.
- If restoring a saved pilot stops part way, the ship log says so and that autosave is off for the session.

## Protecting unreadable saves
**IMPLEMENTED in source (2026-12-03), awaiting Unity playtest.** The screen wording is awaiting owner review.
- A save that is damaged or from a newer format is reported on the saved pilot screen. If an earlier copy can be read, it can be continued.
- A pilot whose ship is not available cannot be continued. Choosing New Pilot keeps a copy first.
- Before a file that cannot be read is replaced or deleted, it is copied to `pilot.kept-<date>-<time>.json`. Kept copies are never overwritten or deleted by the game.
- Looking at the screen and then closing the game changes no save file.
- To return to a kept copy, close the game and rename it to `pilot.json`.

## Noticing galaxy changes
**IMPLEMENTED in source (2026-12-03), awaiting Unity playtest.**
- Each save records a fingerprint of the generated galaxy: every body's list position, kind, name, system and rounded position (`FingerprintGalaxy` in `SavingWorld.cs`).
- On Continue, a different fingerprint means a copy of the old save is kept, a warning is written to the ship log and the Unity Console, and the pilot still resumes. If the copy cannot be made, autosave is off for that session.
- Saves made before this have no fingerprint and are not checked.
- This detects a change; it does not repair or convert the save. How to handle deliberate generation changes is still open.

## Approved
- **APPROVED (2026-12-02): the pilot resumes where they disconnected**, whether in open space, docked at a station or elsewhere.
- **APPROVED (2026-12-02): autosave only.** No manual save and load.
- **APPROVED (2026-12-02): consequences persist.** Closing the game during combat or while Wanted keeps Wanted status and losses.

## Goal
Close the game and resume the same pilot in the same universe, in a form a persistent server could later own.

## Proposed approach
- One versioned data model, separate from the game objects and from the screen code, written as a local JSON file in Unity's persistent data folder.
- Save the galaxy seed plus changes, not the whole galaxy. Generation changes can then alter an existing universe, so the save records a galaxy fingerprint (see Noticing galaxy changes).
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
- Owner review of the stage 2 and stage 4 resume rules above.
- Ambient NPCs are not saved, so closing the game during a fight removes the attackers. Whether that should be possible (for example, save nearby hostile ships or have them return on resume).

## Markets since #55
**IMPLEMENTED (source); owner playtested and passed 2026-12-05.** An untraded market, or one whose traded stock has refilled, is rebuilt from the seed and clock and not saved. Markets from older saves are carried over with their orders and stay saved (`schedule` and `fromEarlierSave` in `SavedMarket`). The save format version is unchanged.

## Market receiver feed (#56)
**IMPLEMENTED (source); owner playtested and passed 2026-12-05.** The last snapshot, its time and place of receipt, and the progress towards the next are saved with the pilot (`marketFeed` in `SavedWorld`), so reloading shows the same data and does not bring the next snapshot forward. The save format version is unchanged.
