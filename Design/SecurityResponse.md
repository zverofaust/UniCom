# Security Response Audit

**Status: AUDIT ONLY (2026-12-11). No game code was changed.** This records how UniCom ships, outlaw groups and
their combat behaviour work today, so we can decide whether the security response system needs a restructure
before the reported problems are fixed. Everything below comes from reading the source. **Nothing was run in
Unity, so every "likely cause" is a hypothesis until it is reproduced.** Related: [CrimeAndLaw](./CrimeAndLaw.md),
[NPCs](./NPCs.md), [Piracy](./Piracy.md), [Encounters](./Encounters.md).

**2026-12-12 (owner):** the restructure options below are not being pursued for now, and UniCom strength will not
vary dynamically ([Piracy](Piracy.md)). The findings still describe the four combat problems.

## Fixes (2026-12-12)

IMPLEMENTED; owner tested and passed 2026-12-12. The findings below describe the code before these.

- **Ships that never leave:** a ship on its way out can no longer be recruited to a new incident, and releasing it
  from one no longer stops it. A departing ship that is stopped anyway resumes its escape.
- **Local threats first:** a UniCom ship whose suspect has fled (drive, escape or departure) or is more than
  1,000 SU away turns to a suspect still fighting within that range, also when its incident ends. Raiders now
  answer UniCom ships attacking the raid from up to 600 SU, not only inside the 200 SU raid site.
- **Group hostility:** the player's hit on an outlaw turns every outlaw within 1,000 SU of it, and the rest of
  its event, hostile to the player.

The wider review of how UniCom responses spawn is still open.

## The reported problems

1. Pirates ignore UniCom ships and fly to, then sit beside, their target.
2. UniCom ships fixate on one target (including following it into FTL) while other hostiles stay on the field.
3. UniCom ships spawned in response to threats sometimes do not despawn, leaving dozens in a system.
4. Attacking one outlaw in a raid or attack does not turn the rest of its group on the player.

## Where UniCom ships come from (five separate paths)

| # | Path | Code | Lives until |
|---|------|------|-------------|
| 1 | Standing patrols and guards (PACE, ComSec, Navy) | `WorldTraffic.cs` `SpawnAuthority`, `SpawnAuthorityShip` | The system goes inactive and normal traffic culling drops them |
| 2 | Alert patrols (extra PACE/ComSec when a system's Security Alert is raised) | `WorldSecurity.cs` `UpdateLocalSecurityAlerts`, flag `AlertPatrol` | Retired when the alert falls, but only if not on an incident, not restrained, more than 250 SU from the player, and the system is active |
| 3 | Dedicated responders for a Wanted incident | `WorldSecurity.cs` `SpawnResponder`, flag `DedicatedResponder` | Released when the incident ends or leaves jurisdiction, then sent away (`BeginResponderDeparture`) |
| 4 | Fleet-battle UniCom side and battleship reinforcements | `WorldEvents.cs` `PlaceFleetBattle`, `TryAddFleetReinforcements` | The event's own departure rule |
| 5 | Encounter ships | `Encounters.cs`, `EncounterShips.cs`, `AssistanceEvents.cs` | The encounter ends or the ship warps out |

Each path has its own end condition. There is no single record of "this ship is here for this reason".
A ship's purpose is spread over flags on the `Npc` class: `Authority`, `Affiliation`, `Duty`, `AlertPatrol`,
`DedicatedResponder`, `SecurityTracker`, `Incident`, `EventParticipant`, `EventOutlaw`, `EventDeparting`,
`FleetSupport`, `ModuleHostile`, `CombatAlert`, `RaidRetaliates`, `AggressiveToPlayer`, `TestEnemy`.

## How a UniCom ship picks what to fight

There is **no target selection function for UniCom ships**. A UniCom ship fights whatever it was told to:

- `AssignIncident` (WorldSecurity.cs) sets `Incident` and `CombatOpponent = incident.Suspect`. For a player
  incident the suspect is null, so the "target" is the incident's last known position.
- `NoticeNpcThreat` (NpcCombat.cs) sets `CombatOpponent` to whoever shot it last.
- `AssessCombat` (NpcCombat.cs) then reads one position: the incident's last position, else the opponent, else a
  raid station. It never compares other hostile ships nearby.

Every outlaw raider gets its own incident when a raid starts (`TryStartSiteRaid` calls `ReportIncident(raider...)`
for each). While a UniCom ship has no incident, `UpdateSecurity` assigns it to the first incident that recruits it
(`n.Incident==null||n.Incident==incident`). After that it never changes.

**Likely cause of problem 2:** every responder in range attaches to the first raider's incident and keeps
`CombatOpponent` on that one raider. When that raider drives away, `SecurityTravel` is set whenever the suspect is
`Relativistic` and `AdvanceSecurityPursuit` follows it by drive, while other raiders in the same event stay
unengaged because the responders already belong to a different incident.

## How outlaws pick what to fight

Event outlaws (`EventOutlaw`) pick a target in `SelectEventOpponent` (WorldEvents.cs), once per tick, only while
their event is the active one:

- Site raids only consider targets within 200 SU of the raided station or bridge (`RaidSiteRadius`).
- Priority is UniCom first, then civilians, then the player, and the player ranks with UniCom only if `RaidRetaliates`.
- `RaidStationTarget` returns the station whenever `CombatOpponent==null && !RaidRetaliates`, and the station then
  overrides the observer position in `AssessCombat`, `AdvanceTestEnemy` (`HoldRaidPosition`) and the weapon code
  (`DirectionalCombat.cs`).
- `RaidRetaliates` is also cleared each tick if the player is out of range, in another system or beyond 200 SU of
  the site.

**Likely cause of problem 1:** an outlaw only abandons its station post when it already has an opponent. A UniCom
ship shooting it from outside the 200 SU circle never becomes its opponent, because `SelectEventOpponent` filters
by distance from the station before it compares threats. `NoticeNpcThreat` does set `CombatOpponent` when hit by
an NPC, so ships that are actually hit do respond, which matches "ignored until fired upon".

## How the player's attack turns an outlaw hostile

- `ProvokeNpc` (NpcStance.cs) and `NoticeNpcThreat` (NpcCombat.cs) set `RaidRetaliates`, `AggressiveToPlayer` and
  `CombatOpponent` on **only the ship that was hit**.
- Nothing spreads this to the rest of the event's ships (`WorldEvent.Ships`). `CombatAllies` already treats all
  `EventOutlaw` ships as allies of each other, but only to stop them fighting each other.

**Cause of problem 4 (high confidence):** group hostility was never implemented. It needs one rule applied in one
place (the point where the player's shot lands) rather than another flag.

## Why UniCom ships may not despawn

Hypotheses, in the order I would test them. None is confirmed.

1. **Departure that stops short.** `BeginResponderDeparture` calls `BeginEventDeparture`, which starts an escape
   route and adds the ship to `departingEventShips`. That list only retires a ship if it used its drive and is out
   of sensor range, or 60 seconds after it left the system. If the route ends inside the system
   (`EscapeCompleted`, which also resets `Intent` to Routine) or the drive never engages (reactor profile gives
   `DrivePower<2`, a gravity well, or cooldown), neither condition is met. `AssessCombat` returns early for
   `EventDeparting` ships, so it is neither fighting nor leaving; normal movement then treats it as a guard.
2. **Release that never departs.** `ReleaseIncident` for a ship with `HailEscapePending` or `HailForcedEscape`
   clears `DedicatedResponder` and returns without departing, so it is no longer tracked as a responder.
3. **Alert patrols only shrink while the system is active and the player is far enough away.** Patrols that fall
   outside those conditions can pile up across repeated alerts.
4. **Response capacity counts only live dedicated responders on that incident.** Released ships do not count, so
   a new wave can spawn while the previous one is still leaving. `ResponseCapacity` caps at 12 per incident, but
   there can be several incidents (one per raider).
5. **Reinforcements** added by `TryAddFleetReinforcements` are put into the event's ship list, and depend on the
   event ending normally.

A single count of UniCom ships per system, per path, would show which hypothesis is right.

## Observations about the structure

- Five spawn paths, each with its own end condition, and no owner record. This fits problem 3.
- No target selection for UniCom ships, and one-incident-per-suspect with first-come assignment. This fits problem 2.
- Hostility to the player is a mix of flags that different systems set and clear (`RaidRetaliates` is cleared by
  the event code, `AggressiveToPlayer` latches, `ModuleHostile` is cleared on incident release). This fits problem 4.
- Outlaw target choice is tied to one station or bridge and to the active event. This fits problem 1.
- The combat decision code (`AssessCombat`, `AdvanceTestEnemy`) uses single positions as targets rather than a
  target object, so adding a "choose the best hostile" step means changing what these functions read.
- Files involved are modest in size (WorldSecurity 557 lines, WorldEvents 579, NpcCombat 350), apart from
  `WorldTraffic.cs` (1,410) which holds the `Npc` class and spawning.

## Options (for the owner to decide)

1. **Targeted fixes only.** Smallest change; likely adds more special cases to the flags above.
2. **Light restructure, then fixes.** One owner and end condition per spawned UniCom ship; one shared hostility
   rule; one target-priority function used by UniCom and outlaws alike. Behaviour must not change in the
   restructure step.
3. **Per-system fleet roster** (the owner's initial idea). Stores and saves every ship's state. The audit finds
   nothing that needs it to fix the four problems. A simpler version (a budget that refills over time) could be
   added later without it.

## What this audit does not cover

- Whether `ships` or `departingEventShips` actually grow in play. Needs a count shown in-game.
- The pirate-base and economy code from #85. It does not spawn ships yet.
- Civilian flight and hauler behaviour, except where it uses the same flags.
