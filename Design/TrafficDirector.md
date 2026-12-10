# Traffic director (economy stage 6)

**Owner approved the design (2026-12-09), with two requirements: the director is separate from the economy files, and ships out of sight are not drawn. Step 6a IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09. 6b IMPLEMENTED; owner tested and passed 2026-12-09. 6c-1 tested and passed; 6c-2 tested and passed.** Stage 6 of [Economy plan](EconomyPlan.md). It builds on [EconomyCarriers](EconomyCarriers.md) (cargo ships as records) and [EconomyCharters](EconomyCharters.md). All numbers are provisional.

## Three parts
1. **Economy** (the `Economy*.cs` files). Knows what is shipped, where, in which ship type and when it arrives. It offers a read-only list of current shipments and accepts two reports back: arrived, and destroyed. It never spawns, steers or draws anything.
2. **Traffic director** (`TrafficDirector.cs`, plain C#, no Unity types). Decides what traffic exists, how much of it, and each journey's plan. It reads the economy's list (from 6c) and reports arrivals and losses back.
3. **Flying and docking** (`WorldTraffic.cs`, `NpcMovement.cs`, `StationDocking.cs`, gate code). Carries out the director's plan: steering, jumping through bridges, docking. Unchanged.

Patrols, fleets, security, world events and distress calls stay in WorldTraffic and can move into the director later, as their own steps that do not change behaviour.

## Steps (owner approved)
- **6a, no gameplay change (built).** The director takes over the decisions that used to be inside WorldTraffic: how many journeys each system should have (`TargetFor`), how many each system lacks when it becomes active, the timers that start the next journey (`Replenish`), and the roll for each journey (`Plan`: commercial or other hull, the pick, the starting port). The random numbers are drawn in the same order as before, so a seeded galaxy gets the same traffic. WorldTraffic still builds and flies the ships, and still chooses their cargo.
- **6b, traffic tiers (built).** Where an ordinary ship exists depends on its distance from the player; see the table below. Redesigned by the owner after testing the first build.
- **6c, economy connected (not started).** Freighters and transports are the economy's shipments, created by the director when one is due to leave or arrive in the player's system. Merchants (100 m³) stay as records. A destroyed ship loses its shipment: the goods are gone and the destination's expected delivery is cancelled, so its need stays open; shipyards replace the ship. Charter freighters are included.

## Decisions for 6c (owner approved 2026-12-09)
1. Real ships are the economy's shipments, created by the director; only ships in the player's own system exist physically.
2. A destroyed cargo ship loses its shipment; cargo left in the wreck follows the wreck looting rules ([Ship systems](ShipSystems.md)), and anything the player picks up is marked stolen.
3. Piracy has a limited effect: a player cannot starve the galaxy alone. Player kills count for at most a few percent beside the 1% per hour background losses; emergency shipbuilding recovers the rest.
4. Attacking a cargo ship is a crime like any other attack on a civilian under the existing rules. No new responders and no escorts; Charter escorts can be considered after the balance stage.
5. NPC pirates do not hunt Charters (pirate bases come later).
6. Ships are not saved. On Continue, shipments resume as records and ships appear when the player is next in their system.

## As built in 6b
Owner decisions (2026-12-09), replacing the first 6b build (data beyond sensor range):

| Distance from the player | What an ordinary ship is |
|---|---|
| Inside sensor range | Flown and drawn |
| Out to 2x sensor range (and 20% more before it drops back) | Flown by the usual flying code, not drawn |
| Systems within 100,000 SU, and systems one bridge from the player's own | Tracked: a record flying in a straight line |
| Anywhere else | Not simulated |

- A tracked ship does not path round obstacles or turn: it points where it is going. When it wants to drive it waits a flat 5 seconds, whatever its class (`TrafficDirector.WarpDelay`), then drives, and drops out for gravity wells and the approach as a flown ship does (`TrafficDirector.Fly`). It keeps its waits, cargo and turn-round. Leaving a station is instant.
- A ship passes between tracked and flown with its speed and drive state. On becoming flown it plans a path round obstacles from where it is; if it is inside a planet it is moved to the surface, and if there is no path it is removed. Both happen out of sight.
- Civilians (not freighters or transports) that reach a bridge go through to the other side if that system is tracked. Since 6c-2, freighters and transports are the economy's shipments and follow their route through bridges.
- Tracked ships are not in the ships list, so the sensor display, scans, combat, security and events do not see them. The hacked system telemetry reads both lists.
- Patrols, fleets, UniCom ships (except the government freight hauler), event ships and anything in combat, hailed, towed or in an incident are always flown. Patrols still appear only when the player is near.
- No ship is drawn outside sensor range.
- The Economy Report shows a live line: ships drawn, flown, tracked, and systems tracked.
- Developer check: Devtools, Traffic Map shows civilians (grey) and cargo ships (yellow) within 100,000 SU, light for the full flight model and dark for the simple one (`TrafficMapPanel.cs`).
- Code: `NpcDataForm.cs` (part of the WorldTraffic class); ranges and straight-line flight in `TrafficDirector.cs`; the arrival step in `NpcMovement.cs` is `FinishPath`. All figures are provisional.
## 6c plan (APPROVED by the owner 2026-12-09)

**What exists.** A shipment records origin, destination, arrival time, goods and its carrier. Trip time comes from `StationAllocation`'s estimate: 350 SU/s within a system; between systems the quicker of a direct flight and a chain of bridges. It records no departure time and no route, and a carrier's return trip is empty time with nothing moving.

Status: 6c-1 IMPLEMENTED; owner tested and passed 2026-12-09. 6c-2 IMPLEMENTED; owner tested and passed 2026-12-10. 6c-3 IMPLEMENTED; owner tested and passed 2026-12-10.

**6c-3 as built** (owner, 2026-12-10)
- **Cargo and ship are separate.** Goods taken from a surrendered ship leave the shipment (the destination goes short) and the carrier stays in service. Only destroying a ship loses the carrier, with everything it was to carry.
- A destroyed cargo ship's wreck holds what survives of its cargo (25% per unit, #88). It is taken through Cargo Transfer, marked stolen (unless from a Pirate); salvaging the hull is separate.
- Interdicted, stunned, towed, surrendered and abandoned ships' goods wait for them.
- **Late ships (owner chose, replacing the "schedule is final" part of decision 3):** a loaded ship flown near the player that is behind schedule is not delivered until it arrives.
- Crime rules are the ordinary ones; nothing new was added. NPC pirates do not hunt cargo ships.
- **Background hijackings (owner, 2026-12-10):** 3% of each carrier type per hour lose a load on the way and stay in service, beside the 1% per hour lost outright. Applied as the load arrives, so the destination goes short. Counted in the Economy Report.
- **No gate waits (owner, 2026-12-10):** waits at bridges were tried and removed. Flown and data ships alike are slowed by the bridge's gravity well, which is the only delay besides the 2.5 s crossing.
- **Jump Bridge gravity well (owner, 2026-12-10):** 250 SU round every bridge, for the player and all ships, the same restriction as a planet's well: no R-Drive spooling or travel inside it. The autopilot and NPC ships stay in drive until the well's edge when bound for a bridge.
- **Drive safety margin (owner, 2026-12-10):** ships leave the R-Drive 300 SU short of their goal (was 500), for the player's autopilot and NPCs. Gravity wells are not added to it: a well is entered no farther than its edge. In the setting, the bridge's stabilised wormhole causes it.

**6c-2 as built** (`CargoTraffic.cs`)
- A ship is made for a freighter or transport sailing that is under way and passes through a tracked system or within 100,000 SU. Merchants stay records.
- It is placed where the clock puts it, follows the estimate's bridges, and leaves the world after docking. Out of reach it is dropped, and made again if the sailing comes back in reach.
- Flown ships move on the ordinary flight model, so they can arrive somewhat before or after the schedule. Ships held as data drive at the speed that keeps the schedule. The economy delivers by the schedule either way until 6c-3.
- Hull by carrier: always the same one for the same carrier. Military supplies to Unity (goods for UniCom's own use) and their return are a UniCom Herakles.
- Everyday random traffic no longer uses freighter or transport hulls; events still do.
- A new game has no sailings until the economy's first 10-minute cycle, so no cargo ships appear for about 11 minutes.
- Saves from before this step start a new economy.

**Steps**
- **6c-1, schedules (nothing visible changes).** Each shipment gets an identity, a departure time and a route: the flights and bridge crossings the estimate chose, with the time of each. The return trip is recorded the same way. Identities and times are saved; the route is worked out again from the galaxy when needed (`StationAllocation.TripRouter`). Older saves are not converted. Tested without Unity.
- **6c-2, real ships.** The director makes freighters and transports from shipments passing through tracked systems, positioned by the clock. Random freighters and transports stop spawning. Each carrier keeps the same hull and carries its real goods.
- **6c-3, consequences.** Destroying a ship loses its shipment and carrier; salvage is stolen; the normal crime rules apply (decisions below).

**Decided (owner, 2026-12-09)**
1. Empty return trips are shown as ships.
2. Direct flights between stars are allowed, so cargo ships can be in interstellar space.
3. Goods on a delayed ship (interdicted, stunned, towed) wait for it. Otherwise the schedule is final unless it is destroyed.
4. Freighter holds are tripled: Hanuman 930, Startrotter 1,440, Providence 1,650 (class default 1,500). The Hanuman stays: a 1,000 m3 load shown on it only limits what its wreck can hold to 930.
5. A shipment carrying military supplies to Unity, and its empty return, is shown as a UniCom Herakles. Every other shipment uses a civilian hull, including ordinary Hub restocking at Unity. The Herakles leaves random traffic. It is an appearance only: no separate government fleet is counted. Attacking one is an offence against the authorities.
**Risk.** There will be far fewer cargo ships than now: roughly 150 freighters and transports serve a 250-system galaxy, so only a few are near the player at once. Check the numbers with the Traffic Map after 6c-2; if too empty, fleet size or merchants as ships can be revisited.

**Traffic Map (owner, 2026-12-10):** linked Jump Bridges are joined by dashed cyan lines, stations show as larger cyan squares, and the player's square is always drawn on top. UniCom ships of every kind (patrols, fleets, government haulers) are shown in a darker shade of their Sensor Map blue wherever they currently exist; this changes the map only.

## Later: arriving from far away (raised by the owner 2026-12-09, PROPOSED, not designed)
TransWarp jumps and wormholes move the player instantly beyond the simulated area. Idea: an animated transition that hides a loading step, in which the arrival area is tracked, ships are promoted from data to flown to drawn, and only then is the view revealed. Bridge jumps could use the same step.

## As built in 6a
- `TrafficDirector.cs`: `TargetFor`, `Track`, `Missing`, `Added`/`Removed`/`Moved` (population counts), `Plan`, `Replenish`. It takes the game's existing seeded random generator.
- WorldTraffic keeps the ports, hulls and ship creation. `SpawnJourney` asks the director for the journey, then builds the ship as before. `NpcMovement.cs` tells the director when a journey changes system.
- Tests: `TrafficDirectorTests.cs` (targets, counts, order of random draws, timers).
