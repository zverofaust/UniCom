# Living economy: carriers (stage 2)

For [Economy plan](EconomyPlan.md) stage 2. **Owner approved building it (2026-12-09). IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09.** All figures are provisional.

Basis: the owner's 250-system report (about 44,000 m³ to move per 10-minute cycle) and the game's trip estimates (typical 3 to 4.5 minutes to a Hub, worst 7 to 10).

Carriers are records, not flying ships. Visible NPC traffic and the player's market are unchanged.

## 1. Carriers and routes
| Carrier | Hold, m³ | Work | Fuel per minute of travel, m³ |
|---|---|---|---|
| Freighter | 1,000 | Producer to Hub, Hub to Hub, and full loads straight to a large industry | 6 |
| Transport | 250 | Hub to the stations it serves, with mixed loads | 1.5 |
| Merchant | 100 | Own account: buys surplus, sells into shortage, including cut-off systems | 0.8 |

- Transport and Merchant holds match the game's generic ship classes. The owner raised the Freighter hold to 1,000 (2026-12-09), above the current freighter ships (310 to 550), whose holds will need raising.
- Each station is served by its nearest Hub. Unity is a Hub.
- A producer within reach of a large order ships directly; otherwise surplus goes to its Hub.
- A Hub holds up to 6 cycles of its area's demand and knows the orders of the stations it serves. Freighters and transports go where Hubs send them.
- Merchants know the system they are in and remember the last 3 (APPROVED, Economy).
- Cargo goes to critical shortages first, then ordinary ones.
- A carrier that cannot get fuel travels at half speed; it is never stranded.
- **Fleet size** is set per galaxy: what the routes need, times 1.25. Expected for 250 systems: very roughly 70 freighters, 80 transports and 50 merchants.

## 2. Shipbuilding
Materials, in the shipyard mix (Raw 48%, Manufactured 30%, Fuel 17%, Advanced 4%, Volatiles 2%):

| Ship | Total, m³ | Time at a level 3 yard |
|---|---|---|
| Merchant | 1,000 | about 11 minutes |
| Transport | 2,500 | about 26 minutes |
| Freighter | 10,000 (owner, 2026-12-09) | about 105 minutes |

- A yard works on one ship at a time and builds whichever type is furthest below strength.
- Yards run at full rate while any type is below 95% of strength, otherwise at 25% (repairs and spares).
- Background losses of 1% of the fleet per hour, from piracy and accidents away from the player.
- UniCom stays at full rate: its fleet is not tracked until later.
- A developer button destroys a quarter of the cargo fleet, to test recovery.

## 3. Emergency shipbuilding
- When a carrier type is below 80% of strength, Unity builds that type without materials, 2% of full strength per hour, and stops at 80%.
- Replacements start at Unity and fly to their work.
- Values come from the economy viewer's stress tests ([Economy](Economy.md)), a rougher model, so they must be retested.

## Effects on the stage 1 figures
- Carrier fuel adds about 5,000 m³ per cycle, lifting Fuel from about 26% of volume to about 33%. Refinery output is scaled to match.
- In peacetime shipyards average somewhat over a third of their stage 1 amount; after heavy losses, all of it. In the owner's galaxy (6 yards), background losses use roughly 35% of yard capacity.

## What the owner would check
- Fast-forward many hours: industries keep running, shortfalls stay mild, no galaxy-wide collapse.
- Destroy a quarter of the fleet: shortages rise, then recover.
- Frame rate and fast-forward time at 100, 250 and 500 systems.

## As built (2026-12-09)
Code: `EconomyLogistics.cs` (part of `EconomySimulation`), with the game's side in `EconomyPanel.cs`. Trip times use the same estimate as station placement (`StationAllocation.TripEstimator`).
- **Hubs** are the colonies with a Commercial Hub station, and Unity. Each Hub holds up to 3 cycles of the galaxy's demand split between Hubs, and restocks from producers.
- **Orders:** every cycle, industries ask for goods to keep 6 cycles of stock, colonies ask to cover their shortage plus the next cycle's usual gap (what they cannot supply themselves), and Hubs ask to restock. Critical shortages and industries about to stop are served first. Needs are filled from the nearest supplier with spare: producers (output beyond half a cycle's worth), Hubs, and colonies in surplus.
- **Loads:** a single good of 500 m³ or more goes by freighter; the rest is mixed, using merchants for 100 m³ or less, then transports, and freighters if those are all out.
- **Trips:** a ship that comes free part-way through a cycle leaves then. Round trip time is twice the trip plus 2 minutes loading.
- **Fuel:** a ship takes its round trip's fuel from a refinery or Hub (the loading one, else any in turn), never from an ordinary colony's own supply. If none has any, it flies at half speed. Testing showed 63% of the fuel was first being taken from ordinary colonies, which made them short.
- **Losses:** each cycle, 1/6 of 1% of every fleet is lost (1% an hour). A ship lost mid-trip loses its cargo, and the destination is short again. The developer button destroys a quarter of every fleet.
- **Shipyards** put their materials into the ship type furthest below strength, and run at full rate below 95% of strength, otherwise 25% (the plan's 40% of stage 1 amount is counted when sizing fuel and demand).
- **Free ships:** below 80% of strength Unity adds 2% of full strength an hour, up to 80%. They are not yet sent from Unity; they appear free to work at once.
- **Fleet size:** the plan's times 1.25 was too small in testing: industries starved with the fleet fully busy. It is now **times 1.75**, with holds shared 65% freighters, 25% transports and 10% merchants. A 250-system galaxy gets about 50 freighters, 80 transports and 80 merchants (the proposal's 70/80/50 was a rough estimate).

Measured on a stand-in galaxy of the owner's size (241 colonies, trips of 3 to 5 minutes), 100 hours of play: industries average about 78% of full output (none stopped for good), critical shortages 1% to 4% of colonies per good (the owner's first report, before the fuel and ordering change, showed 20% for fuel and food), fleets steady near full strength. After destroying a quarter, critical shortages roughly triple for an hour or two, and the fleet is back within about 5 to 20 hours. 100 hours took half a second at 250 systems and under two seconds at 500.

**Capacity raised from 110% to 130% of demand** after the first tests of the fuel and ordering change: with ships carrying goods, a dip in scarce goods (Volatiles, Advanced Components) starved the chain, and industry fell to 45% in the owner's report and 29% in the small test galaxy. At 130%, critical shortages in the test galaxy fell to 0% to 3% per good with no dip, at the cost of a larger fleet (about 59 freighters, 90 transports and 90 merchants for 250 systems). Merchants are not yet independent traders with their own 3-system memory: they carry the small loads of the same orders. Not done, and left for later stages: the player's market and the Job Board do not use any of this yet; carriers are not visible in space; UniCom's fleet is not tracked.
