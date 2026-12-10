# Economy stage 5: work from real shortages

**Owner approved all four decisions as drafted (2026-12-09). IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09 (as changed by [EconomyCharters](EconomyCharters.md)).** Stage 5 of [Economy plan](EconomyPlan.md). It builds on the stage 4 player market ([EconomyMarket](EconomyMarket.md)) and changes the Job Board described in [Missions](Missions.md). All numbers are provisional and are tuned in stage 7.

## What changes
Today a procurement job asks for a random commodity the station is not selling, and pays the best price any station would give, plus 10%. Nothing about it is real. After stage 5 a procurement job is a real shortage, so delivering it fills a real gap, and Charters give Freighters a heavier kind of the same work.

Freight delivery stays as it is: its Cargo Shipment is abstract by owner decision ([Missions](Missions.md)), so it cannot relieve a shortage. Its pay and routes are untouched in this stage.

## 1. Which stations ask, and for how much (decision 1)
A station posts a procurement job only for a good it truly needs, from its real buy order ([EconomyMarket](EconomyMarket.md)). It is **urgent** when any of these holds:
- a colony is in shortage (the Shortage role: at least 0.75 cycles short);
- an industry or shipyard holds under 4 cycles of an input it needs;
- a Hub holds under half its target of a good.

Rules:
- The good is picked at random from the station's urgent goods; the station asks for nothing if it has none (that job becomes freight, as now).
- The amount is the rolled load size (20 to 550 m³, as now), but never more than the station's real order, and a job under 20 m³ is not offered.
- Black Market Goods are never asked for. Pirate Havens and Bandit Outposts post nothing, as now.
- The requirements stay as they are (hold able to take it, none of it aboard), except "station not selling it" is dropped: an urgent station is by definition buying, not selling.
- Each offer shows what the station needs: for example "Short 2.1 cycles of Provisions".

Measured on the stand-in galaxy (241 colonies, 60 hours in): 140 stations (58%) are urgent for something. Urgent orders are mostly small: quartiles 36, 53 and 84 m³ (level 1 colonies absorb little). By good: Provisions 76, Manufactured 55, Fuel 49, Pharmaceuticals 10, Raw 8, Volatiles 3, Advanced 2. So jobs would mostly be food, fuel and manufactured goods, and rarely big. Hubs and Unity Stardock take thousands of m³ but are rarely "urgent", so large loads come mainly from Charters.

## 2. Procurement pay (decision 2)
- Pay = amount × the station's posted buying price ([EconomyMarket](EconomyMarket.md)) × 1.10, so a job always pays more than selling the same load there (owner, 2026-12-10; replaces the 0.65 valuation, see As built). **IMPLEMENTED; owner tested and passed 2026-12-10.** It is fixed when the offer is made, so it does not move while the job is open.
- This replaces the "best price any station would pay" formula.
- On the stand-in galaxy an urgent station's buy price averaged about 2.3 times the cheapest seller's price anywhere. A player who buys cheap and delivers keeps most of that, plus the 10%, which is more than selling the same goods to the same station without a job, as intended.
- Delivering still adds the goods to the station's stock, so the shortage and its price ease at once. If the stock reaches the target before you arrive, the job still pays (the price was fixed).
- Time limit stays 30 minutes. Failing still costs nothing.

## 3. Charters (decision 3) - SUPERSEDED
**This section was replaced by [EconomyCharters](EconomyCharters.md) (2026-12-09, owner): a Charter is now a label on big NPC flows, not a job, and the Hub Charter variant described here, with its deposit and Standing requirement, was built and then removed before it was committed.** The text below is kept only as a record.

A Charter is a large procurement job for Freighters, offered only by a **Commercial Hub** or Unity Stardock, for goods it really needs (buy order of at least 300 m³).
- Load: 300 to 1,000 m³, no more than the real order. The hold must be able to take the whole load, so only a Freighter qualifies.
- Pay: amount × the Hub's buy price (midpoint) × **1.05**, a slimmer premium than ordinary jobs, per [Economy](Economy.md) ("slim, not exponential, margins").
- **Deposit:** 10% of the pay, taken on accepting and returned with the pay on delivery. It is lost if the Charter expires or is abandoned. This is the first job where failing costs something.
- Time limit: 60 minutes (the load is bigger and Hubs are farther).
- Standing: a Charter needs Standing of at least +2 (the same bar as Express offers), so a new pilot does not lose a deposit by accident.
- Frequency: a Hub board shows at most one Charter at a time; it stands in for one of the procurement slots, not an extra job.

## 4. Freighter hold sizes (decision 4) - no longer needed
With Charters no longer a player job, Freighter hold sizes do not matter to them; the options below are kept as a record.
Superseded 2026-12-09: the owner tripled the freighter ships' holds to 930 to 1,650 m³. The question as it stood: carriers in the economy have 1,000 m³ holds, but the freighter ships a player can fly hold 310 to 550 m³ ([EconomyCarriers](EconomyCarriers.md)). With those holds a Charter would be limited to 310 to 550 m³.
- **Option A (recommended):** leave the ships alone in stage 5. Charters are sized to the hold (the cap above becomes the ship's hold, down to the 300 m³ minimum), so a 550 m³ freighter takes charters up to 550. Revisit hold sizes in stage 7 with the progression time goal.
- **Option B:** raise the player freighters' holds to around 1,000 m³ now. This is a ship-balance change that also affects trading profit, so it is better made in stage 7.

## What does not change
- Freight delivery offers, their pay formula, the Cargo Shipment and Jettison.
- Board size and refresh (15 minutes), the share of procurement (about one in four), Standing effects.
- The save format. A saved offer already stores its payout and load, so old and new offers are saved alike.

## Decisions (owner, 2026-12-09)
All four approved as drafted: urgent needs only; pay at the station's buy price plus 10%; Charters as in section 3; Freighter holds left alone with Charters sized to the hold (option A).

## As built
Code: `Urgent` in `EconomyMarket.cs`; `Needs` and `NeedPrice` in `CommodityMarket` (MarketSimulation.cs); `ProcurementRules` and the mission in ProcurementContracts.cs; the board roll in MissionHost.cs.
- A station's urgent needs are read when its board is rolled. Goods the player already carries are left out.
- The `station not selling it` requirement is gone. Offers show the station's need (for example `short 2.1 cycles`).
- Pay is fixed at the offer: the posted unit price × 1.10, rounded to whole credits, times the load. Freight is unchanged.
- **Owner change after the first test (2026-12-09):** the first build paid the full buy price plus the premium. A Fuel Charter cost 9 ₵/m³ to buy and paid 20, and a Volatiles Charter cost about 16 and paid about 29, because a hungry Hub's buy price is up to 1.5 times the reference price. The owner asked for the goods to be valued at 50 to 75% of that price; the build uses 0.65 (`ProcurementRules.ValueShare`) for both ordinary jobs and Charters.
- **Owner change (2026-12-10):** the 0.65 valuation is removed (it made jobs pay about 72% of an ordinary sale). Jobs pay the posted buying price plus 10%; posted prices are lower than the old hungry-Hub prices that caused the 2026-12-09 change.
- (Removed, see EconomyCharters.) A Hub or Unity Stardock station with a buy order of 300 m³ or more made its first procurement slot a Charter (if the ship's hold is 300 m³ or more). Charter size is random between 300 and the least of 1,000, the real order and the hold. Pay premium is 5%, deposit 10% of the pay (rounded), time limit 60 minutes, and it needs Standing +2.00 and enough credits for the deposit (wallet and CGB balance together).
- (Removed, see EconomyCharters.) The deposit is paid on accepting and recorded under a new earnings line, `Deposits`, in the Spending group. It is returned with the pay on delivery. If the Charter fails, expires or is abandoned the deposit is not returned and a warning is logged.
- Procurement now also claims part of the buyer's need once accepted: see [EconomyCharters](EconomyCharters.md).
- Saving: saved jobs gain three fields (need, charter, deposit). Saved offers with no need recorded were priced by the old formula, so such boards are made afresh. Accepted jobs from earlier saves still load. The save version is unchanged.
- Delivering still adds the goods to the station's stock (stage 4).
## What the owner would check
- A starving or low-stock station offers a procurement job for what it lacks, and not for goods it sells.
- Delivering it changes the station's market: the buy order shrinks and the price falls.
- Pay matches the station's buy price plus 10%.
- (Charters are no longer a job; see EconomyCharters.)
- Freight jobs behave as before.
