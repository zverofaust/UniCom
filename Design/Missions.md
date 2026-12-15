# Missions and the Job Board

**IMPLEMENTED (#42, 2026-12-04); owner playtested.** Tuning values are provisional and live in `FreightRules` (FreightContracts.cs) and JobRoutes.cs. See [Economy](Economy.md), [Persistence](Persistence.md), [CodeMap](CodeMap.md).

## Framework
Code: `Missions.cs`. It holds no screen or Unity code, and is separate from random encounters ([Encounters](Encounters.md)): accepted missions do not depend on the encounter handler.

A mission is a class deriving from `Mission`. It overrides only what it needs:

| Moment | Method |
|---|---|
| Just accepted | OnAccepted |
| Timers, every physics step | OnUpdate (with `Stage`, `EnterStage` and `StageElapsed` for branches) |
| Player docks at any station | OnDocked |
| Where and whether it can be turned in | TurnsInAt, ReadyToTurnIn, TurnInStatus |
| Player presses the turn-in button | OnTurnIn |
| Player hails a station or ship | OnHail |
| Failed | OnFailed |

- Statuses: Offered, Active, Completed, Failed. `Complete` and `Fail` act only on an active mission, so a reward is paid once.
- `MissionLog` accepts offers, delivers triggers and fails missions whose deadline has passed.
- Requirements report whether they are met and why not: `CargoSpaceRequirement`, and `ModuleRequirement` for future jobs such as Mining Rig or Salvage Rig (not used yet). They are checked again at acceptance, before anything is given.
- Missions see and change the player only through `IMissionPlayer`; dialogue is sent to the Communications log.
- `Shipment` and `ShipmentHold` are the sealed consignments missions put in the player's hold.
- A hail of a ship gives only its class name. Missions about a particular ship will need more.

### Adding a mission type
1. Derive from `Mission` in a file named for the type.
2. Make its offers and add them to a board (`CurrentJobBoard`, MissionHost.cs). Boards hold freight and procurement offers.
3. Give it a saved form (SavingMissions.cs, `SavedMission`).

## Freight delivery
**Changed 2026-12-09 (owner approved; implemented; owner tested and passed): freight is now real goods** between a station with spare stock and a nearby station with an urgent need, see [EconomyCharters](EconomyCharters.md). The Cargo Shipment is still sealed and cannot be sold. Where this note says a job names no commodity or the issuer loads an abstract shipment, read it as the change above; pay, time limits and the board are unchanged. A Charter is no longer a job (see that note).
**APPROVED (#42):**
- Offered under station **Contacts → Job Board**. This is separate from the Illicit Activities placeholder.
- Offers that do not fit the hold stay visible, with Accept disabled and the shortfall shown.
- Time limit = estimated trip + allowance (50% of the trip, at least 3 minutes), never above 30 minutes. A destination that does not fit with its full allowance is not offered.
- The deadline is fixed at acceptance on the saved simulation clock, so it pauses while the game is closed.
- Higher Standing and a more developed issuing colony make large hauls more common; small ones remain.

**APPROVED (owner, 2026-12-04, after the first playtest), superseding the issue's real-commodity cargo and delivery on docking:**
- The issuer loads a **Cargo Shipment**: an abstract hold item, not a commodity. It cannot be sold or replaced, so accepting a job with no intention of finishing it earns nothing.
- Docking does not deliver. At the destination, the Job Board shows a turn-in section under the offers, with a **Deliver Cargo** button for each job due there; it scrolls if there are several and is absent when there are none.
- Accepted jobs can be abandoned.
- The cargo hold has a **Jettison Cargo** button that needs two clicks (it reads CONFIRM in red after the first).
- Failing costs nothing for now: no deposit, fine or Standing change.

**APPROVED (owner, 2026-12-04, second revision): pay and offers.** Supersedes the issue's pay by commodity and the issuing system's Authority increasing large hauls.
- Jobs name no commodity; they are only ever a Cargo Shipment.
- Pay is a formula, shown in full on each Job Board entry (the Missions tab shows only the payout):
  - Base: volume × 28 ₵/m³, the rate varied by up to 10% either way per offer.
  - Travel (#46, owner revision 2026-12-05): only distance beyond 250,000 SU is paid, at 0.002 ₵/SU, at most 2,000 ₵ per job before hazard and express; the Job Board marks a capped amount. Shorter jobs show "Travel Pay: N/A" and pay 0, and each offer says under its requirement whether Travel Pay applies. Distance affects pay only; the time limit still comes from the estimated trip.
  - Hazard: a bonus from the **destination** system's Authority, up to 25% in the most dangerous.
  - Express Delivery Premium: roughly 10% of the total, rare, shown only at higher Standing.
- The issuing colony's development governs shipment size. Standing governs which higher-paying jobs are seen.
- Jettison does not work at all while the R-Drive is engaged. It works while spooling and on autopilot, cancelling neither.

**APPROVED (owner, 2026-12-04, third revision):**
- Full hazard pay applies at Authority 2, the lowest a system with a station can have.
- 0.01 ₵/SU paid far too much. The travel rate is 0.002 ₵/SU, to be judged in playtest.
- Goal: hauling is the reliable, direct earner, worth doing beside market trading without outshining it; trading is less consistent with higher potential.

**Deferred (owner, 2026-12-04):** a base rate that depends on the issuing station's archetype was proposed and skipped for now; the base rate stays a flat 28 ₵/m³ mean.

**Implementation choices, awaiting owner review:**
- Distance is the straight line between the two stations, whatever route is flown.
- Hazard percentages are whole numbers falling evenly from 25% at Authority 2 to 0% at Authority 10 (25, 22, 19, 16, 13, 9, 6, 3, 0), applied to base plus travel pay.
- Express premium = 10% of base, travel and hazard together; about one offer in ten from Standing +2. It does not shorten the time limit.
- Standing does not change rates; it makes large loads more common and unlocks Express offers. Standing and colony development count equally for size.
- Each pay part is rounded to a whole credit and the total is their exact sum. The rate varies in steps of 0.1 ₵.
- Jettison is also blocked during Jump Bridge and wormhole transit. It is allowed while slowing after the R-Drive disengages. A first click made before FTL does not carry over.
- Each job has its own shipment, shown as its own "Cargo Shipment" row; one job's shipment does not satisfy another.
- A failed, expired or abandoned job leaves its shipment aboard until jettisoned. A shipment lost to destruction, robbery or jettison leaves the job active until it expires or is abandoned.
- A ship whose hold cannot take the shipments aboard cannot be bought.
- Jettison acts on the selected row, all of it, for any cargo. Jettisoned cargo is destroyed. An unconfirmed button resets after 5 seconds.
- Abandon Job is on the Missions tab and also needs two clicks.
- No limit on active jobs beyond cargo space.
- Delivery pays shipboard credits and gives no Standing.
- Pirate Havens and Bandit Outposts neither offer nor receive jobs. Scope note (owner, 2026-12-10): this excluded outlaw stations when ordinary station job boards were implemented; it is not permanent policy. Pirate jobs arrive with the piracy build ([Piracy](Piracy.md)).
- Volumes run from 20 to 550 m³, about the largest hold before upgrades (#71: 20 m³ is the minimum for freight and procurement).
- **APPROVED (owner, 2026-12-06, #71), supersedes the fixed board of 8 freight and 2 procurement offers on a shared clock:** a station's board is rolled the first time the player docks, its offers last 15 minutes, and it is rolled again after that (live if the player is docked, otherwise at the next docking). An empty roll is not rerolled early. At Standing 0 or below there is about a 50% chance of any job, then roughly 35% one, 12% two and 3% three; extra jobs are added as Standing rises (about ten at +10.00), and Standing below 0 never lowers the baseline. About one job in four is procurement. Each offer shows a small red expiry timer. A job leaves the board when accepted and takes no further part in the roll; accepted jobs keep their own time limits. Code in MissionRolls.cs; values are provisional.
- Hailing the destination station gets a reply saying whether the shipment is aboard.
- Accepting a job makes the destination system known, so a route can be plotted.
- The Missions tab keeps the last 10 finished jobs.

## Procurement
**APPROVED / IMPLEMENTED #44; owner playtested.** A separate mission type on the same Job Board, Missions tab, deadlines and save. Code in ProcurementContracts.cs; tuning in `ProcurementRules`.

- A station asks for a quantity of a real commodity (never Black Market Goods) that it is not selling. The player buys it with their own credits and turns it in at that station. Accepting supplies nothing; delivery takes the quantity and pays once.
- Accept needs: the ship's total hold able to take the quantity (occupied space ignored), none of that commodity aboard, and the station still not selling it. Offers are not made for commodities already aboard. Unmet conditions are shown on the offer. After acceptance the goods can be traded for as usual.
- **Superseded by [EconomyJobs](EconomyJobs.md) (stage 5, 2026-12-09, owner tested and passed):** a station asks only for goods it really needs, up to its real order, and pays its own posted buying price × 1.10 (owner, 2026-12-10), fixed when offered. The `station not selling it` condition is dropped. Hubs also offer Charters (large loads, 5% premium, 10% deposit, Standing +2).

Implementation choices, awaiting owner review: procurement is listed above freight; load sizes follow the freight range; 30-minute time limit; locally stolen goods cannot be turned in; no penalty for failure; the earnings tracker records the pay as Procurement and the goods under Trading.

## Commonwealth Sanction
**APPROVED (owner, #91) / IMPLEMENTED (source), not yet playtested.** A one-off special Commission, shown at the top of Unity Stardock's Job Board only when the player's Standing is 8 or higher and they do not yet hold it; before then it is not visible. It has a description and a **PURCHASE SANCTION** button (with the usual Wallet / CGB Balance choice) and costs 100,000 ₵. Buying it is permanent, takes the card off the board, and unlocks the warships whose ship files set `saleSanction` (Spartan, Vanguard, Dreadnought, Cerberus; see [Ships](Ships.md)). It is saved with the missions (`SavedMissions.sanction`) and reset by a new game. The cost is recorded under Ships in the earnings tracker. Code: MissionHost.cs (state), MissionPanels.cs (card).

## Trip estimate
Code: `JobRoutes.cs`, built on `FlightEta` (the galactic autopilot's figure).
- Uses direct flight or the Jump Bridges the player's autopilot would use at the time the offers are made, including bridge transit.
- Adds sublight time out of and into gravity wells at 45 SU/s, short hops entirely at sublight, and 20 seconds for undocking and approach.
- R-Drive speed (350 SU/s everywhere) and spool are the standard figures inside `FlightEta`, not the current ship's.
- Since the single drive speed ([Travel plan](TravelPlan.md) stage 1) long trips estimate longer, so fewer distant destinations fit the unchanged 30-minute cap. Raising it is stage 2.
- It does not model detours around obstacles, drive cooldown or reactor allocation; the allowance covers those.

## Screens
Code: `MissionPanels.cs`, and `CargoJettison.cs` for the shipment rows and jettison. The Job Board lists offers, each with its pay formula and total, and any turn-ins; the **Missions** tab beside Log and Starmap lists accepted jobs (active first). Station names in both select the station if it is in the current system; otherwise they select its system on the Starmap (#59), from where autopilot applies. Remote Job Board offers select the system without opening the Starmap, so that the route preview stays visible. The Missions tab is part of the flight HUD, so it is not shown while docked or with a map expanded.

**Route preview. APPROVED / IMPLEMENTED (source), #53; owner playtested.** On a Job Board offer, clicking **Destination** or **Deliver to** selects the station as before and also opens a small Starmap, about the size of the minimized one, framing origin and destination with a straight green dotted line between them (owner: straight, not along jump bridges). It uses the Starmap's default display settings and filters (so stars are plain grey since #60), with normal discovery rules. It is display-only: no selection, panning or zooming, and nothing under it receives clicks. A click outside dismisses it; there is no close button. The dismissing click does nothing else. Only offers have the preview, not turn-ins or the Missions tab. Code in JobRoutePreview.cs.
