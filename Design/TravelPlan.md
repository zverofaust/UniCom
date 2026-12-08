# Plan: one R-Drive speed, and colonies in cut-off systems

**Status: PROPOSED plan (2026-12-07). Nothing here is built.**

The code audit hold of 2026-12-07 was lifted on 2026-12-08. Stage 1 has not been started; check the file names below again before starting it. Its place in the economy work is in [EconomyPlan](EconomyPlan.md).

## Owner decisions this plan serves
- **APPROVED (owner, 2026-12-07):** the R-Drive travels at the same speed inside and outside solar systems (around 350 SU/s). Bridge travel becomes the norm; flying between systems stays possible as an infrequent route.
- **APPROVED direction (owner, 2026-12-07):** level 3 and higher colonies would normally have a Jump Bridge; cut-off systems are under-developed, with some level 3 exceptions. See [Galaxy](Galaxy.md).
- **APPROVED (owner, 2026-12-07):** ships keep their own speeds; the fastest ships losing much of their advantage is accepted.
- **APPROVED (owner, 2026-12-07):** raise the contract time cap (about 60 minutes was suggested).
- **APPROVED (owner, 2026-12-07):** settled cut-off systems keep UniCom authority, belong to the United Commonwealth and have local ComSec. Their stations are generic, not specialized: a specialized economy would have produced a bridge.

## What the estimates show
Rough model of star spacing, bridges and autopilot figures; not flown in Unity.

| | 100 stars, now | 100 stars, new | 500 stars, now | 500 stars, new |
|---|---|---|---|---|
| Average station-to-station trip | 11 min | 16 min | 23 min | 35 min |
| Destinations a freight job can reach (30 min limit) | 97% | 72% | 41% | 21% |

## Stage 1: one drive speed
Each ship uses its current in-system speed everywhere (298 to 480 SU/s).
- Player drive and autopilot: `SpaceMovementPrototype.cs`, `NavigationAutopilot.cs`.
- NPC departures from deep space: `NpcCombat.cs`. Other NPC travel already uses in-system speed.
- Trip estimates: `FlightEta` in `GalacticAutopilot.cs`, `JobRoutes.cs`, and the Commercial Hub placement figures in `StationAllocation.cs` (station types can shift).
- Remove the separate interstellar figure: `ShipDefinition.cs`, ship definition files, `ShipUpgrades.cs`, ship statistics screens, `ShipWeaponEditor.cs`.
- Update [Navigation](Navigation.md), [Ships](Ships.md) (#22) and [Missions](Missions.md).

**Test:** drive speed does not change when leaving a system; estimated and actual trip times roughly agree; an upgraded drive is still faster; NPCs still leave events normally.

## Stage 2: job time limits and pay
Contracts are capped at 30 minutes including a 50% allowance (3 minute minimum), so only trips of about 20 minutes are offered. Travel pay depends on distance (above 250,000 SU, capped at 2,000 credits), so slower flight lowers earnings per hour. Raise the cap (approved; about 60 minutes proposed) and judge travel pay in play. Check whether anything rolled by time, such as encounters, now happens more often in deep space.

**Test:** Job Boards still offer a spread of destinations in 100 and 500 star galaxies; deadlines are achievable.

## Stage 3: autopilot routing
The autopilot only uses a bridge in the system the ship is in, or reached through another bridge. From a cut-off system it cannot fly to a neighbouring system's bridge, so it flies the whole way. `JobRoutes.cs` has the same limit. Allow a first flight to a nearby bridge, and have both use one route finder. The owner's other routing problems need examples to reproduce.

**Test:** plot routes from and to cut-off systems; compare the estimate with a hand-flown alternative.

## Stage 4: colonies in cut-off systems
Recommended method: leave the bridge network as it is, and let cut-off systems roll their own, poorer development table. This keeps connected colonies unchanged and the approved Rim/Mids/Core spread of cut-off systems.
- Level 1 or 2 mostly, level 3 rarely, never 4 or 5. Settlement chance lower than elsewhere. Numbers to be set.
- `AllowsColonies` and `RollColonyLevel` in `GalaxyChunkPrototype.cs`. Neutron and protostar systems stay empty.
- Keep enough empty cut-off systems for Pirate Havens (they need a system with no colony).
- Settled cut-off systems get UniCom authority and local ComSec; empty ones stay at authority 0. Roaming UCN fleets use bridges only, so they would not visit.
- Their stations are a new generic type: no specialized exports, never a Commercial Hub or Shipyard. Artwork is supplied (`Station_Generic_1.png`, 256x256 by intent), shown at half the size of other stations. Still needs a name, map icon and market rules.
- Settled systems need real names instead of "Uncharted-###".

Existing saves will see a changed galaxy; the owner has left that until near release.

**Test:** Unity console counts; some cut-off systems have colonies and stations, none above level 3; all three Pirate Havens still appear.

## Open questions for the owner
1. How many cut-off systems should be settled? Some must stay empty for Pirate Havens.
2. What should the generic station buy and sell?
