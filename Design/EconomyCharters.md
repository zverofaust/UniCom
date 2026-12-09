# Charters, Freight Delivery and Procurement in the living economy

**Owner approved all four decisions (2026-12-09), with one change: Charters are conveyed to the player through Whispers, not Rumours, because it is pirates who would want to know where they run. IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09.** This replaces the two earlier Charter drafts (a player Charter job, and a Charter with a claim ledger on both boards). It changes what stage 5 ([EconomyJobs](EconomyJobs.md)) built for Charters and freight delivery ([Missions](Missions.md)). It builds on the player market ([EconomyMarket](EconomyMarket.md)) and the cargo ships ([EconomyCarriers](EconomyCarriers.md)). All numbers are provisional and are tuned in stage 7.

## Aim
The player is a travelling merchant. The economy decides what every station has and needs, and its cargo ships move goods in bulk. The player works alongside it: spot trading first, small jobs as a bonus, and risk from pirates. Nothing here asks the player to be the captain of a chartered freighter, and nothing adds NPCs that bid for jobs.

## Three things, three roles
| | What it is | Who does it | Where the player meets it |
|---|---|---|---|
| **Charter** | A long-standing, one-way supply relationship between a big producer and a big consumer, for one good. | NPC freighters, automatically. | As information, and (stage 6) as freighters to find and attack. Not a job. |
| **Freight Delivery** | A small job moving real goods from a station with spare stock to a nearby station that needs them. | The player (or the cargo ships, if the player does not). | The Job Board. |
| **Procurement** | A job to find goods a station needs and cannot get from a nearby supplier. | The player. | The Job Board. |

Range separates them. Delivery and Procurement stay within the job time limit (30 minutes at most), as now. Charters are the big, repeated flows, which can be much farther.

## 1. Charters are labelled NPC flows (decision 1)
The cargo ships already carry the large loads. A Charter is a name given to a flow that has become regular, so the player can see it and the world can be built around it.
- The economy counts the goods shipped between each supplier and consumer pair, for each good.
- A pair becomes a **Charter** when it has had at least **3 full-load shipments** (500 m³ or more, the size freighters already take directly) of the same good within the last **12 cycles** (2 hours of game time).
- It ends when 12 cycles pass with no such shipment. So it is semi-permanent: it lasts while the flow does, and it follows the economy rather than being fixed when the galaxy is made.
- A Charter has **no special rules** for the cargo ships. It does not change how they carry the goods or give the lane priority. It is a record of what the economy is doing.
- It is saved with the economy state so it does not change when you quit and continue.
- Not yet measured: how many pairs this would label on a real galaxy. It is measured when it is built, and the numbers (3 loads in 12 cycles) are adjusted so that a galaxy has some Charters but not hundreds.

**Where the player sees them**
- Station **Illicit Activities, Whispers tab** (visible only to low-Standing players; owner change: not Rumours, since it is pirates who want to know where the valuable freighters run): for example "Fuel for Corvane Yards arrives under a Charter from Kestrel Depot". Only for stations the player docks at or knows.
- **Economy Report** (developer): the list of Charters, goods and loads per hour.
- **Stage 6 (ships in space)**: the Charter's freighters become real ships near the player, on their route, which pirates can find and attack. A freighter lost on a Charter loses its goods, as now, and both stations feel it. Planned in three steps in [TrafficDirector](TrafficDirector.md); step 6a is built, the Charter ships are step 6c.

## 2. Freight Delivery, with real goods (decision 2)
Freight Delivery keeps its name, its board size and refresh, its share of jobs, its pay formula and its Cargo Shipment rules (sealed, cannot be sold). What changes is that the goods are real and the job is a real need.
- The **origin** is the issuing station. It must have a real sell order of at least 20 m³ for the good ([EconomyMarket](EconomyMarket.md)).
- The **destination** is a station near enough to fit the time limit, with an urgent need for the same good (the stage 5 definition) and enough open need left to take the load.
- The **load** is the rolled size band (20 to 550 m³, as now), but never more than the origin's spare stock or half of the destination's open need.
- **Accepting** loads the shipment and takes the goods from the origin's stock then. If the origin no longer has the stock, Accept is disabled and says so.
- **Delivering** adds the goods to the destination's stock.
- **Failing** (destroyed, robbed, jettisoned or out of time) loses the goods. They do not return to the origin. No deposit and no Standing requirement. No Standing penalty, as now.
- A station with no matching pair simply posts no delivery jobs from that roll.
- Pay: the existing freight formula, unchanged (base volume × about 28 ₵/m³ ±10%, travel pay beyond 250,000 SU, hazard up to 25%, Express). It is a transport fee that does not follow the goods' price. Stage 7 may scale it for cheap goods; changing it now would break the reliable-earner balance you set in December.

## 3. Procurement, and not doubling the need (decision 3)
Procurement stays as stage 5 built it: a station's urgent need, up to its real order, paid at 65% of its buy price plus 10%, fixed when offered, delivered goods added to its stock. It gains one rule, which Freight Delivery shares:
- **A job claims part of a buyer's need once it is accepted.** The claimed goods count as already on their way, so the buyer does not order, and no cargo ship is sent, for goods a player has taken a job to bring.
- **Jobs may claim at most half of a buyer's open need**, so a player who takes a job and wanders off cannot hold a shortage open for long.
- The claim is **released** if the job fails, expires or is abandoned. The need is then open to the cargo ships again.
- **Offers on a board claim nothing.** Only an accepted job does. At acceptance the claimable need must still be big enough, or Accept is disabled.
- This is the only link between the jobs and the cargo ships. There is no hold on cargo ships and no shared claim ledger across boards.

The **Charter variant of procurement built in stage 5 is removed**: the Hub Charter offers, the 5% premium, the deposit, the Standing requirement and the Deposits line in the earnings tracker. Nothing else of stage 5 changes.

## What does not change
Board size and refresh (15 minutes), about one job in four being procurement, Standing effects on load size, Jettison, the Missions tab, Pirate Havens and Bandit Outposts posting nothing, Freighter hold sizes. The save format version is unchanged. Saved jobs keep the fields stage 5 added (need text), drop the deposit and Charter fields, and gain the good and origin for a delivery job; older freight jobs that already exist stay as they are, and older boards are made afresh.

## Cost
The economy gains one small table (recent shipments per pair, for Charters) and a per-station claimed amount. Both are tiny next to the step's present work (about 2.5 ms per 10 game minutes at 250 stars and 11 ms at 500). Boards are made only when a station is docked, as now.

## Decisions (owner, 2026-12-09)
All four approved as drafted, with Whispers instead of Rumours for the Charter information.

## As built
Code: `EconomyCharters.cs` (flows, Charters), claims in `EconomyMarket.cs` and `EconomySimulation.cs`, `CommodityMarket` (MarketSimulation.cs), the job rules in FreightContracts.cs and ProcurementContracts.cs, the board roll in MissionHost.cs, and Whispers in StationContacts.cs.
- **Charters:** the economy records each full freighter load (500 m³ or more) by supplier, consumer and good. Three loads within 12 cycles make a Charter; 12 cycles with no full load end it. Saved with the economy (state version 2). On the stand-in galaxy (241 colonies) about 100 Charters stand at any time, about 40% as many as colonies, made up of Hub restocks of Raw Materials and Fuel for industries and Manufactured Goods flows; it is steady from 12 hours to 100 hours. Stricter settings would give about 70 (3 in 6 cycles), 74 (5 in 12) or 47 (4 in 6). The approved setting was kept; this is a tuning choice for stage 7.
- **Whispers** (the Illicit Activities tab, not Contacts; its code is shared with the Contacts topics in StationContacts.cs): a Charter within 150,000 SU of the station you are docked at (either end) can come up as a Whisper lead, in the same way as Black Market Goods and valuable cargo: its good, both stations and systems, and the latest load size. A lead is given once per station.
- **Economy Report:** lists the Charters (up to 40) with the latest load.
- **Freight Delivery:** real goods. A station's board looks at the goods it has to spare (its sell orders, 20 m³ or more) and at the nearby stations whose need for them is urgent. Each offer carries the good and purpose, and is capped by the spare stock and by what the destination lets a job claim. Accepting takes the goods from the issuer's stock and claims the destination's need; delivery adds them to the destination's stock; a failed, expired or abandoned job releases the claim, and the goods are lost. The Accept button is disabled if the stock or the open need has gone ("still holding" and "still needing" lines under Requires). No deposit, no Standing requirement. Pay unchanged. Offers carry their goods in the Job Board line 'Cargo Shipment: N m³ of Fuel (taken from Origin on acceptance)'.
- **Procurement:** accepting claims the amount too. Needs an open need of at least the load (also checked at acceptance).
- **Claims:** the part of a buyer's need that accepted jobs claim counts as on its way when the cargo ships work out what the buyer needs, so no ship is sent for it. At most half of a buyer's order (its buy order, as shown on its Market) can be claimed. Claims are saved with the economy.
- **Removed from stage 5:** the Hub Charter variant of procurement, its deposit, the Standing requirement and the Deposits line in the earnings tracker.
- **Saving:** saved freight and procurement jobs store the good (freight) or need text (procurement) and the purpose; freight offers saved without goods, from before this change, are made afresh. Economy state version raised to 2, so an economy saved earlier is started again, running on to the saved clock.
- **Kept:** the code names (`FreightMission` and so on) and the name Freight Delivery.
## What the owner would check
- A delivery job names a good the origin really has spare and a nearby station that really needs it; its stock drops when you accept, the destination's rises when you deliver.
- Accepting a job leaves the destination's order smaller (no cargo ship fetches the claimed part); abandoning or failing it brings the order back.
- A buyer never has more than half its need claimed by jobs.
- The Economy Report lists Charters, and Whispers mention one at a station that gets a regular large supply; a Charter disappears after its flow stops.
- Procurement jobs no longer have a Charter variant, a deposit or a Standing requirement.
