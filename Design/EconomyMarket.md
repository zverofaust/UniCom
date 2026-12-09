# Living economy: the player market (stage 4)

For [Economy plan](EconomyPlan.md) stage 4. **Owner approved building it as proposed (2026-12-09). IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09.** All figures are provisional and must be tuned in stage 7 with the [earnings tracker](Economy.md). Incompatible saves are expected (owner, issue #84).

## What changes
Today each station's market is scripted: orders are rolled from the seed, last 15 to 45 minutes, and refill one unit every 12 seconds. NPC cargo never touches them. In stage 4 a station's orders are read from the living economy:
- What a station **sells** is stock it really has to spare. What it **buys** is what it really needs.
- Buying, selling, theft and procurement deliveries change that stock. Cargo ships (stage 2) then see the change at the next 10-minute step: take a producer's spare and its customers go short; supply a short colony and it stops ordering.
- Nothing is rolled, nothing expires, and nothing refills by itself. Stock comes back only as fast as the economy makes and delivers it.
- A station still never buys and sells the same good at once.

## 1. Where each station's orders come from
Each colony's station is one economy colony (the colony and its station are interchangeable, as decided for generic stations). For each of the seven economy goods:

| Station | Sells (what it has to spare) | Buys (what it needs) |
|---|---|---|
| Producer (Mining, Volatile Extraction, Manufacturing, High-Tech, Fuel Refinery, Agricultural, Research) | Its product: stock above half a cycle's output | Its inputs, up to 8 cycles of cover (carriers aim for 4 to 6; storage holds 12) |
| Shipyard, Unity Stardock | Nothing | Its inputs, up to 8 cycles |
| Commercial Hub, Unity | Anything it holds, 90% of it | Any good up to its target stock |
| Any colony's own needs (every station) | A surplus above 0.75 cycles of use (class O and M food, random surpluses) | A shortage below 0.75 cycles, up to 1 cycle over |

- Quantities are the real stock: nothing is rounded up to a roll or a capacity. A trade stops at the limit above (a producer is never emptied below its half-cycle reserve; a buyer never takes more than its limit).
- Orders smaller than 10 m³ are not shown.
- A good that qualifies to be both sold and bought is shown on whichever side is larger.

## 2. How price follows stock
Reference prices stay as in [EconomyNumbers](EconomyNumbers.md). A price is the reference price times a factor that depends on how much stock there is against how much the station would like. Measured on the owner's galaxy after 60 hours, producer stock is lopsided: about a quarter of producers are down to their half-cycle reserve and about a third are full (12 cycles). That gives real gluts and real shortages for the player to find.

| Case | Factor | Examples |
|---|---|---|
| Producer sells | 1.45 − 0.07 × cycles of its own output in stock, kept between 0.6 and 1.45 | 0.5 cycles: 1.41; 6 cycles: 1.03; 12 cycles: 0.61 |
| Hub sells | 1.3 − 0.5 × (stock ÷ target), between 0.7 and 1.4 | Empty: 1.3; at target: 0.8 |
| Colony sells a surplus | 0.9 − 0.1 × cycles of surplus, between 0.6 and 0.9 | |
| Industry buys inputs | 1.7 − 0.12 × cycles of cover, between 0.8 and 1.8 | 1 cycle: 1.58; 4: 1.22; 8: 0.8 |
| Colony buys a shortage | 1.1 + 0.3 × cycles short, between 1.1 and 1.8 | Short 0.75: 1.33; critical (1.75): 1.63 |
| Hub buys | 1.1 + 0.4 × (1 − stock ÷ target), between 0.8 and 1.5 | |

- **A trade is priced at its midpoint:** the price quoted for the whole trade is the price when half of it has been done, so a big trade at a small colony is not charged or paid as if nothing moved. The quote changes after every trade, as now.
- **Black Market Goods and Pirate Havens** are not part of the economy and stay scripted (below).
- Typical cross-station margins come out near the current scripted market (selling at 0.45 to 1.35 of reference, buying at 0.55 to 1.65). The wide spread between a glut and a critical shortage is the opening for the merchant player.

## 3. Everything that reads the market
- **Receivers and the Galactic Market Exchange:** snapshots are taken from the same real orders, so they go stale in the same way. Pirate Haven orders and Black Market Goods remain excluded.
- **Market Leads:** pointed at real orders: a good that one station has to spare and another needs. The 80/10/10 roll and bribe rules are unchanged.
- **Theft:** takes real stock from a sell order, as now. Station robbery pays credits only and does not change stock.
- **Procurement contracts** (until stage 5): the contract list stays as it is, but a delivered cargo is put into the station's stock like a sale. Freight shipments are not commodities and change nothing.
- **NPC cargo and contracts:** stop being a separate scripted layer; the carriers are the only NPC trade. [NPCs](NPCs.md) says NPC trade never consumes the player's market; this replaces that.
- **Saving:** station orders are no longer saved, since they come from the saved economy. Markets of Pirate Havens, and Black Market Goods orders, are saved as now.

## 4. Pirate Havens and Black Market Goods
Not in the economy (Havens have a fixed level 3 and no colony; Black Market Goods are not one of the seven goods). **Proposal:** they keep the current scripted market, unchanged, with no effect on the living economy.
- Consequence: a Haven can buy any good at a rolled price with no limit, so goods could be dumped there. A Haven is open only at Standing −5 or lower, and the later piracy work is the place to give Havens real stock. If you prefer, Havens could instead buy only Black Market Goods and stolen cargo from this stage.

## 5. Scale
The galaxy moves about 50,000 m³ per cycle; a player's hold is 22 to 550 m³. A player is a small part of it, except at small colonies: a level 1 colony uses 8 to 20 m³ of a good per cycle, so it can absorb only about 40 m³ before its price falls hard. That matches the old scripted sizes (10 to 50 m³ at level 1).

## What the owner would check
- Buy a producer's whole spare stock: its price climbs as you buy, its quantity drops to the half-cycle reserve, it recovers only at its own output rate, and customers that relied on it show shortages in the Economy Report after the next step.
- Sell to a short colony or industry: the price falls as it fills, it stops buying at its limit, and the Economy Report shows its shortage cleared or its input stock raised.
- Steal from a producer, then watch the report.
- Receivers and the exchange show real quantities and prices; Market Leads point at real surpluses and shortages.
- Deliver a procurement cargo: the station's stock rises.
- Quit and Continue in the middle of all this: stock, prices and shortages are as they were.
- Visit a Pirate Haven: its market is as before.
- Hold prices at the same station over an hour of play: they should move with the economy, not jump about.

## Decisions (owner, 2026-12-09)
All four proposals approved as written: the price curves as a starting point (tuned in stage 7); no per-visit cap, with trades priced at their midpoint; Pirate Havens and Black Market Goods keep the scripted market; procurement deliveries join the station's stock until stage 5.

## As built
Code: `EconomyMarket.cs` (`Quote`, `Factor`, `ApplyTrade` and `Deposit` on `EconomySimulation`, no game objects), `CommodityMarket` in `MarketSimulation.cs` (`Bind`, `SyncFromEconomy`, `PriceFor`, `Deposit`), the trade screens in `CommodityMarket.cs`, and the binding in `EconomyPanel.cs`.
- **Which stations:** every station whose colony is in the economy (all but Pirate Havens and Bandit Outposts). Their orders for the seven goods are read from the economy; Black Market Goods orders at those stations stay scripted.
- **Staying current:** orders are brought up to date each time the economy steps (every 10 game minutes) and after every trade, theft or delivery at that station. Orders keep their identity while they stay on the same side, so a selection or an open trade is not lost. An order that flips sides, or falls under 10 m³, disappears.
- **Quantities:** a producer sells stock above half a cycle's output; a Hub sells 90% of what it holds; a colony sells a surplus above 0.75 cycles. An industry buys up to 8 cycles of its needs; a Hub up to its target; a colony a shortage plus 1 cycle. The first of these that reaches 10 m³ sets the order; a good that qualifies on both sides is shown on the larger.
- **Prices:** the curves in section 2, clamped to 0.6 to 1.8 times the reference price. The price shown is for the first unit; the total for a trade is priced at its midpoint, and the buy limit allows for that.
- **Saving:** station orders are no longer saved except Black Market Goods and Pirate Haven markets. The trade's effect is saved with the economy.
- **Measured on the stand-in galaxy (241 colonies, after 60 hours):** about 20 to 35 stations sell each good (Provisions and Pharmaceuticals fewer) and 60 to 120 buy it. Median seller prices are 0.8 to 0.96 of reference and median buyer prices 1.2 to 1.4, so typical gaps between a seller and a buyer are larger than the old scripted market's. Buying a miner's whole 5,900 m³ spare cost an average of 1.01 times reference (0.61 for the first unit, 1.41 for the last); an hour later its stock had recovered by about 3,000 m³, six cycles of its output.
- **Note for tuning:** Unity Stardock buys up to 8 cycles of its needs, so it takes very large amounts of Fuel (about 3,300 m³ a cycle) and other goods at a price that barely moves.