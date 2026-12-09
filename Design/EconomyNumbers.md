# Living economy: production and use

For [Economy plan](EconomyPlan.md) stage 1. **IMPLEMENTED; owner tested and passed 2026-12-08, `living-economy` branch** (`EconomySimulation.cs`). The owner approved building with these provisional numbers (2026-12-08); they are tuning values, not agreed balance, and the code is now the reference.

## Owner's rules (APPROVED, 2026-12-08)
- Colonies have base needs by size in all commodities. Only the mismatch with local production is traded outside.
- Stations can run short or have a surplus at random, updated at regular intervals. Shortages of one commodity over several cycles may compound into a critical shortage, which brings procurement missions as well as market orders, or may level out.
- Specialized stations produce at industrial scale. Their needs add to the colony's own random shortage and surplus. The large earnings are here.
- Commercial Hubs have their colony's base needs and distribute goods through the network.
- Shipyard output is ships for the merchant fleet; its rate decides how fast the fleet replenishes.
- Unity Stardock acts as a Commercial Hub and a Shipyard. Its yard will set how fast UniCom ships replenish (future).

| Station | Produces | Requires, most first |
|---|---|---|
| Mining Station | Raw Materials | Fuel, Manufactured Goods, Volatiles |
| Volatile Extraction Plant | Volatiles | Manufactured Goods, Fuel, Advanced Components |
| Manufacturing Facility | Manufactured Goods | Raw Materials, Volatiles, Fuel |
| High-Tech Manufacturing Facility | Advanced Components | Manufactured Goods, Raw Materials, Volatiles |
| Fuel Refinery | Fuel | Volatiles, Manufactured Goods |
| Agricultural Station | Provisions | Raw Materials, Volatiles |
| Shipyard | Merchant ships | Advanced Components, Manufactured Goods, Raw Materials, Fuel |
| Research Outpost | Pharmaceuticals | Raw Materials, Volatiles |

## Provisional numbers
**Cycle:** 10 minutes. Quantities are m³ per cycle.

**Size points** by colony level 1 to 5: 1, 2, 3.5, 6, 10.

**Colony base use**

| Commodity | L1 | L2 | L3 | L4 | L5 |
|---|---|---|---|---|---|
| Provisions | 20 | 40 | 70 | 120 | 200 |
| Manufactured Goods | 14 | 28 | 49 | 84 | 140 |
| Fuel | 20 | 40 | 70 | 120 | 200 |
| Raw Materials | 8 | 16 | 28 | 48 | 80 |
| Volatiles | 6 | 12 | 21 | 36 | 60 |
| Pharmaceuticals | 3 | 6 | 11 | 18 | 30 |
| Advanced Components | 2 | 4 | 7 | 12 | 20 |

**Local production** covers all base use on average, except: Fuel, 70%; Manufactured Goods, 60%; and Provisions, which depend on the host world (owner's idea, 2026-12-08). The gap or excess is traded steadily and does not build into a critical shortage.

| Host class | Provisions made, as % of base use |
|---|---|
| O Oceanic | 160 |
| M Temperate | 130 |
| L Ice | 70 |
| K Barren | 50 |
| H Desert | 40 |
| D Airless | 20 |

Oceanic worlds are the farming powerhouses (owner, 2026-12-08): temperate, with vast hydroponics. Temperate worlds have droughts and seasons, so their Provisions swings move by 45-100% rather than 35-90%.

**Random shortage and surplus**, per colony and commodity. Essentials suffer harsher shortages (owner's idea, 2026-12-08).
- Each cycle the condition repeats half the time; otherwise it is redrawn.
- A short or surplus cycle moves a running balance by part of one cycle's use. The balance first loses a quarter, so it levels out by itself.
- Balance at or below −0.75 cycles: buy orders. At or above +0.75: sell orders. At or below −1.75: critical, procurement missions.

| Goods | Redrawn short / surplus | Moves by | Time short | Time surplus | Time critical |
|---|---|---|---|---|---|
| Provisions, Pharmaceuticals | 30% / 12% | 35–90% | about 34% | about 8% | about 8% |
| Fuel | 24% / 16% | 30–85% | about 23% | about 12% | about 3.5% |
| All others | 20% / 20% | 25–75% | about 14% | about 14% | about 1% |

Times are from a rough simulation of the random part only, without the host-class gap.

**Industrial inputs** per 100 m³ produced

| Station | Inputs |
|---|---|
| Mining | Fuel 20, Manufactured Goods 6, Volatiles 1 |
| Volatile Extraction | Manufactured Goods 12, Fuel 10, Advanced Components 1 |
| Manufacturing | Raw Materials 90, Volatiles 8, Fuel 6 |
| High-Tech Manufacturing | Manufactured Goods 90, Raw Materials 60, Volatiles 30 |
| Fuel Refinery | Volatiles 15, Manufactured Goods 5 |
| Agricultural | Raw Materials 30, Volatiles 4 |
| Research | Raw Materials 50, Volatiles 30 |

**Shipbuilding and UniCom** (owner, 2026-12-08): both are large sinks that produce no commodity. Shipyards replace merchant and hauler losses; Unity Stardock replaces UniCom losses and drives its fight against outlaws, using shipbuilding supplies, much Fuel and some of everything.

| Good | Shipyard, per size point | UniCom, per size point of all colonies |
|---|---|---|
| Raw Materials | 130 | 3 |
| Manufactured Goods | 80 | 2.5 |
| Fuel | 45 | 5 |
| Advanced Components | 10 | 0.4 |
| Volatiles | 6 | 0.5 |
| Provisions | 0 | 1.2 |
| Pharmaceuticals | 0 | 0.08 |

About 12% (shipyards) and 16% (UniCom) of all volume on a mock galaxy. UniCom's use grows with the galaxy. The shipyard order follows the owner's later listing (Raw Materials, Manufactured Goods, Fuel, Advanced Components, Volatiles), superseding Advanced Components first. Both run at full rate; whether they slow when fleets are at strength, and what a ship costs, are stage 2 decisions.

**Output** is a station's size points times a rate for its type. The rate is worked out for each galaxy so that total capacity is 130% of total demand (110% at first; changed 2026-12-09, see EconomyCarriers), because station numbers vary by seed and size. A station short of an input produces in proportion to its scarcest one.

**Industrial storage:** up to 12 cycles of each input and of output; a new galaxy starts at 6.

## Viewer trial of these rules (2026-12-08, PROPOSED changes)
The economy viewer ran these numbers and rules with its own NPC carriers, three 100-system galaxies. It is a rough model: world classes dealt evenly, colony surpluses not sold, not the game's code. Relevant before stage 2 adds carriers.
- **As built (capacity 110%, output in proportion to the scarcest input):** output fell to zero and never returned, even with no player pressure. Industries need each other's goods, so once enough stop, nothing can restart them.
- **Capacity 150%, same output rule:** stable untouched, but player pressure still caused permanent collapse.
- **At least 25% output when short of inputs:** every stress test but one recovered at 110% capacity, though about a quarter of stations stayed nearly out. At 125% every test recovered within about a day and under a tenth stayed nearly out.
- **Suggested, not agreed:** a minimum output of 25% and 125% capacity.

## Left out of stage 1
- Black Market Goods: leave out of stage 1.
- Pirate Havens: leave out of stage 1.
- Effects of UniCom shortages on authority (Economy, 2026-12-07): later.

## Real-world reference (owner, 2026-12-08; followed loosely)
Figures the owner obtained from Gemini; not checked.

| Good | Share of trade value | Share of tonnage |
|---|---|---|
| Manufactured Goods | 47% | 18-22% |
| Advanced Components | 21% | under 2% |
| Fuel | 10% | 33-36% |
| Provisions | 9% | 8-10% |
| Volatiles | 7% | 7-9% |
| Pharmaceuticals | 4% | under 0.5% |
| Raw Materials | 1.5-3% | 28-32% |

The saved Economy Report compares the current figures with these.

**Applied (owner, 2026-12-08); tested and passed.** Volume aims: Fuel 28%, Raw Materials 28%, Manufactured Goods 22%, Provisions 12%, Volatiles 8%, Advanced Components 1.5%, Pharmaceuticals 0.5%. Reference prices per m³, used by the current market and procurement pay too: Raw Materials 5, Fuel 15, Volatiles 20, Provisions 20, Manufactured Goods 60, Pharmaceuticals 200, Advanced Components 300; Black Market Goods stay 200.
