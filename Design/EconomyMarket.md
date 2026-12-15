# Living economy: the player market (stage 4)

For [Economy plan](EconomyPlan.md) stage 4. **Owner approved building it as proposed (2026-12-09). IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09.** All figures are provisional and must be tuned in stage 7 with the [earnings tracker](Economy.md). Incompatible saves are expected (owner, issue #84).

## What changes
Today each station's market is scripted: orders are rolled from the seed, last 15 to 45 minutes, and refill one unit every 12 seconds. NPC cargo never touches them. In stage 4 a station's orders are read from the living economy:
- What a station **sells** is stock it really has to spare. What it **buys** is what it really needs.
- Buying, selling, theft and procurement deliveries change that stock. Cargo ships (stage 2) then see the change at the next 10-minute step: take a producer's spare and its customers go short; supply a short colony and it stops ordering.
- Nothing is rolled, nothing expires, and nothing refills by itself. Stock comes back only as fast as the economy makes and delivers it.
- A station still never buys and sells the same good at once.

## 1. The market board
**Owner approved 2026-12-10 (posted prices, 70/60, 1 hour). IMPLEMENTED; owner tested and passed 2026-12-10.** This replaces stage 4's live prices, midpoint pricing and separate curves. Those let a station pay more for a good than it charged, and made the price of an order climb while it was being bought.

- Each station posts its orders and prices at the **market tick**, every 10 game minutes with the economy step.
- **The listed price is paid for every unit.** A total is units × price.
- Between ticks trading only lowers the quantity left. A used-up order disappears; it never turns round until a tick.
- No bulk discount and no record of where cargo came from. Bulk deals belong to procurement and delivery jobs.

## 2. What a station sells and buys, and at what price
For each good, a station compares everything it holds of it with what it would be comfortable holding:

| Stock counted | Held | Comfortable | Spare it can sell |
|---|---|---|---|
| A producer's own product | Output stock | 4 cycles of output | Above half a cycle's output |
| An industry's input | Input stock | 6 cycles of need | None |
| A Hub's stock (Commercial Hub, Unity) | Hub stock | Hub target | 90% of it |
| The colony's own use (every station) | Balance + 2 cycles | 2 cycles of use | Balance above 0.25 cycles |

- The **producer** of the good, and a **Hub** (every good): **sells** above **70%** of comfortable (the amount above 70%, limited to the spare stock), **buys** below **60%** (the amount up to 60%). Orders under 10 m³ are not posted.
- A station that **only uses** the good: **sells** above **95%**, **buys** below **85%**, and its buy order may be as small as **5 m³**. (Owner, 2026-12-14: there were not enough buy orders. IMPLEMENTED; owner tested and passed 2026-12-14.)
- Buying a sale order therefore never brings a station down to where it buys, and filling a buy order never lifts it to where it sells.
- **Changing sides takes an hour:** after selling, 6 ticks with no order must pass before it may buy, and the same the other way.
- **Price level** = 1.4 − 0.4 × (held ÷ comfortable), kept between 0.6 and 1.8. A station sells at the level and buys at 90% of it, times the reference price in [EconomyNumbers](EconomyNumbers.md), rounded to whole credits.
- A sale draws on output, then Hub stock, then the colony's surplus. Goods sold to the station fill industry inputs, then Hub stock, then the colony's shortage.
- For jobs, a buy order's purpose is the urgent stock (industry input under 4 cycles, colony shortage of 0.75 cycles, Hub under half its target), otherwise the one lacking most.
- **Black Market Goods and Pirate Havens** are not part of the economy and stay scripted (below).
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
- **Owner (2026-12-10):** with the piracy build, Haven stock follows loot and trade, replacing the fixed Level 3 ([Piracy](Piracy.md)). Authority never prices goods: pirate damage reprices goods only through stock at the market tick.

## 5. Scale
The galaxy moves about 50,000 m³ per cycle; a player's hold is 22 to 550 m³. A player is a small part of it, except at small colonies: a level 1 colony uses 8 to 20 m³ of a good per cycle, so it can absorb only about 40 m³ before its price falls hard. That matches the old scripted sizes (10 to 50 m³ at level 1).

## What the owner would check
- Buy a whole sale order: its price does not move while you buy, the order disappears, and the station does not ask for the goods back for at least an hour.
- Sell to a short colony or industry: every unit fetches the listed price, the order shrinks, and the Economy Report shows its shortage cleared or its input stock raised.
- Steal from a producer, then watch the report.
- Receivers and the exchange show real quantities and prices; Market Leads point at real surpluses and shortages.
- Deliver a procurement cargo: the station's stock rises.
- Quit and Continue in the middle of all this: stock, prices and shortages are as they were.
- Visit a Pirate Haven: its market is as before.
- Hold prices at the same station over an hour of play: they should move with the economy, not jump about.

## Decisions (owner, 2026-12-09)
All four proposals approved as written: the price curves as a starting point (tuned in stage 7); no per-visit cap, with trades priced at their midpoint; Pirate Havens and Black Market Goods keep the scripted market; procurement deliveries join the station's stock until stage 5. The price curves and midpoint pricing were superseded on 2026-12-10 by section 2.

## As built
Code: `EconomyMarket.cs` (`Quote`, `Factor`, `ApplyTrade` and `Deposit` on `EconomySimulation`, no game objects), `CommodityMarket` in `MarketSimulation.cs` (`Bind`, `SyncFromEconomy`, `PriceFor`, `Deposit`), the trade screens in `CommodityMarket.cs`, and the binding in `EconomyPanel.cs`.
- **Which stations:** every station whose colony is in the economy (all but Pirate Havens and Bandit Outposts). Their orders for the seven goods are read from the economy; Black Market Goods orders at those stations stay scripted.
- **Staying current:** the board is posted at each tick and saved with the economy; screens follow it after each tick and each trade. Orders keep their identity while they stay on the same side. An order that is used up, or gone at the next tick, disappears.
- **Quantities:** section 2 (`PostMarket`, `Quote` and `Trade` in `EconomyMarket.cs`).
- **Prices:** section 2. Tests check that filling every order never turns a station round, and that changing sides waits an hour.
- **Saving:** station orders are no longer saved except Black Market Goods and Pirate Haven markets. The trade's effect is saved with the economy.
- **Trial (2026-12-10, made-up 241-colony galaxy, no other player trading):** about 160 sale and 320 buy orders (about 210 and 800 before). After buying out an order, no station offered more within an hour, and 8% did within two hours. The best 550 m³ trade earned about 28,000 (74,000 before); the best 100 m³ trade was nearly unchanged.
- **Trial (2026-12-14, three made-up 241-colony galaxies, no player trading), before and after the shares for stations that only use a good:** buy orders about 310 → 710, stations buying nothing about 86 → 12, sale orders about 147 → 126, average buy price 1.16 → 1.09 times reference, best single trade unchanged.
- **Note for tuning:** Unity Stardock buys up to 8 cycles of its needs, so it takes very large amounts of Fuel (about 3,300 m³ a cycle) and other goods at a price that barely moves.