# Traffic director (economy stage 6)

**Owner approved the design (2026-12-09), with two requirements: the director is separate from the economy files, and ships out of sensor range exist only as data. Step 6a IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09. 6b and 6c are not started.** Stage 6 of [Economy plan](EconomyPlan.md). It builds on [EconomyCarriers](EconomyCarriers.md) (cargo ships as records) and [EconomyCharters](EconomyCharters.md). All numbers are provisional.

## Three parts
1. **Economy** (the `Economy*.cs` files). Knows what is shipped, where, in which ship type and when it arrives. It offers a read-only list of current shipments and accepts two reports back: arrived, and destroyed. It never spawns, steers or draws anything.
2. **Traffic director** (`TrafficDirector.cs`, plain C#, no Unity types). Decides what traffic exists, how much of it, and each journey's plan. It reads the economy's list (from 6c) and reports arrivals and losses back.
3. **Flying and docking** (`WorldTraffic.cs`, `NpcMovement.cs`, `StationDocking.cs`, gate code). Carries out the director's plan: steering, jumping through bridges, docking. Unchanged.

Patrols, fleets, security, world events and distress calls stay in WorldTraffic and can move into the director later, as their own steps that do not change behaviour.

## Steps (owner approved)
- **6a, no gameplay change (built).** The director takes over the decisions that used to be inside WorldTraffic: how many journeys each system should have (`TargetFor`), how many each system lacks when it becomes active, the timers that start the next journey (`Replenish`), and the roll for each journey (`Plan`: commercial or other hull, the pick, the starting port). The random numbers are drawn in the same order as before, so a seeded galaxy gets the same traffic. WorldTraffic still builds and flies the ships, and still chooses their cargo.
- **6b, data and physical forms (not started).** Every traffic ship is either **data** (a small record: type, position, heading, state, progress along its plan; nothing drawn or simulated, position worked out from the plan and the clock) or **physical** (today's ship). A ship becomes physical when it comes inside the player's current sensor range and goes back to data only about 20% beyond it. It is never made data while it is in an incident, hailed or compliant, towed, in combat or in a world event (the existing persistent rule). Outside sensor range a ship is never shown in any way, including on the sensor display. Economy shipments need no per-ship work as data: their position comes from their departure and arrival times.
- **6c, economy connected (not started).** Freighters and transports are the economy's shipments, created by the director when one is due to leave or arrive in the player's system. Merchants (100 m³) stay as records. A destroyed ship loses its shipment: the goods are gone and the destination's expected delivery is cancelled, so its need stays open; shipyards replace the ship. Charter freighters are included.

## Decisions for 6c (owner approved 2026-12-09)
1. Real ships are the economy's shipments, created by the director; only ships in the player's own system exist physically.
2. A destroyed cargo ship loses its shipment; cargo dropped from the wreck follows the existing jettison and salvage rules, and anything the player picks up is marked stolen.
3. Piracy has a limited effect: a player cannot starve the galaxy alone. Player kills count for at most a few percent beside the 1% per hour background losses; emergency shipbuilding recovers the rest.
4. Attacking a cargo ship is a crime like any other attack on a civilian under the existing rules. No new responders and no escorts; Charter escorts can be considered after the balance stage.
5. NPC pirates do not hunt Charters (pirate bases come later).
6. Ships are not saved. On Continue, shipments resume as records and ships appear when the player is next in their system.

## As built in 6a
- `TrafficDirector.cs`: `TargetFor`, `Track`, `Missing`, `Added`/`Removed`/`Moved` (population counts), `Plan`, `Replenish`. It takes the game's existing seeded random generator.
- WorldTraffic keeps the ports, hulls and ship creation. `SpawnJourney` asks the director for the journey, then builds the ship as before. `NpcMovement.cs` tells the director when a journey changes system.
- Tests: `TrafficDirectorTests.cs` (targets, counts, order of random draws, timers).
