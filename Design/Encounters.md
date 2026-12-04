# Random events and random encounters

**APPROVED (owner, 2026-12-04):** two kinds of random scenario.

- **Random event:** a spectacle that needs nothing from the player, who may watch or join in. Raids, piracy and fleet battles. Code: WorldEvents.cs.
- **Random encounter:** tied directly to the player, presenting a specific scenario to engage with. Usually built on triggers, timers and Hail. Code: Encounters.cs.

## Encounter framework
**IMPLEMENTED (source; playtest pending).** The distress calls (#27-#29, see [NPCs](NPCs.md)) are the first encounters on it.

**Handler** (Encounters.cs): every 120 seconds, if no encounter is running, takes the kinds whose conditions suit the player's position and, 1 time in 3, starts one at random with equal weight. One encounter runs at a time, alongside any world event. It ends when all its ships are gone. Encounters are not saved.

**Template** (the `Encounter` class). An encounter overrides only what it needs:

| Moment | Method |
|---|---|
| Place its ships | TryStart |
| Triggers and timers, every traffic tick | Update |
| Player hails a ship (leave it, answer for it, or refuse) | OnHail |
| Extra hail buttons (up to three) | AddHailOptions |
| Player demands surrender | OnSurrenderDemand |
| Fly a ship itself | Steer |
| A ship sent in by drive arrives | OnArrived |
| Hold a ship at a set reactor profile | ReactorProfileFor |

**Shared behaviour** (EncounterShips.cs): create and add ships, find an interstellar point inside sensor range, send a ship in by drive, flee the player, attack at once or after normal recognition, warp out of sensor range, vanish when left behind, and speak. Encounters see the player's power state and touch cargo, credits and Standing only through `IEncounterPlayer`.

## Adding an encounter
1. Write a class deriving from `Encounter` in its own file, nested in `WorldTraffic`.
2. Put every ship it creates into the world with `Add`, so the handler can tell when it is over and clear it away.
3. Give each ship a way to leave: warp out, or vanish once out of sensor range.
4. Register it in `EncounterTypes` with the condition under which it may occur.
5. Add a devtool button that calls `ForceEncounter`.

AssistanceEvents.cs is the worked example.
