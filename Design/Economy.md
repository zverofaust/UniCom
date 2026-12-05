# Economy
**IMPLEMENTED:** eight commodities: Raw Materials, Volatiles, Manufactured Goods, Provisions, Fuel, Advanced Components, Black Market Goods, Pharmaceuticals. Currency cedi (₵). Finite station-specific orders, dynamic prices and gradual replenishment; station cannot simultaneously buy and sell same commodity. Cargo capacity by volume. NPC cargo is real but NPC contracted commerce does not consume player market orders. Market and trade lead UI, station-specific prospects, ship purchases/trade-in and excess cargo credit.

**APPROVED:** simple industrial supply chains, regional advertised market orders may be incomplete/stale; docking reveals actual local orders. Galactic Market Receiver extends coverage but not omniscience. Black Market Goods linked to criminal economy and negative Standing. Stolen cargo is flagged only in its acquisition system for five minutes; local sales are restricted, other systems permit normal sales. Illicit Activities unlock at Standing -2.00; Station markets show Black Market Goods buy and sell orders only at Standing -3.00 or lower (implemented; owner playtested). Market Leads for Black Market Goods can be requested only at Pirate Havens (implemented; owner playtested). Whispers can still mention these goods and are not gated by this rule.

Sources: CommodityMarket.cs, ShipMarket.cs, StationContacts.cs, WorldTraffic.cs. See [CrimeAndLaw](CrimeAndLaw.md).

**APPROVED / IMPLEMENTED framework:** universal Dock, conditional Hangar (Shipyards and Unity guaranteed); Market commodities, ships and Market Leads; Hangar maintenance, upgrades and modules. Contacts Rumours, Job Board and Commissions (Commissions remains a placeholder). The Job Board offers freight delivery contracts (#42) and commodity procurement contracts (#44), see [Missions](Missions.md). Their Cargo Shipments use hold space but are not commodities and cannot be sold. Ship sales still require a Hangar. Colony development and archetype gate services; no colony upgrade ceiling. Service discovery and inventory tuning remain future work.

**APPROVED 2026-12-01:** Civilian bounties accumulate monetary liabilities for illicit commerce and piracy; Commercial Hubs provide full settlement without changing Standing or Wanted. Coercion preserves cargo and ammunition; destruction yields less recoverable cargo. Ammunition resupply via Consumables planned. See CrimeAndLaw.md.


**IMPLEMENTED (source, runtime verification pending):** Physical shipboard credits are the existing spendable balance; separate Commonwealth Galactic Bank (CGB) deposits are player-wide across Commercial Hubs. Commercial Hubs provide a Bank page for fee-free deposits and withdrawals. New sessions start with zero shipboard credits and 500 bank credits. Ship destruction removes all onboard credits; bank funds survive either recovery option. Ordinary purchases draw from shipboard funds first, then bank funds for the remainder, including commodities, ships, modules, upgrades, maintenance and consumables. Sale proceeds and trade-in reimbursements are paid into the ship; explicit CGB transfers and contact bribes still use their respective physical balances. Persistent saving and credit loot/recovery remain future work.

**IMPLEMENTED 2026-12-02 (source):** Station robbery awards shipboard credits scaled by Standing, parent colony level and Authority; theft removes actual sell-order stock and transfers it within free cargo capacity. Stolen units have zero acquisition cost and a five-minute source-system flag, subject to local customs and sale restrictions. Separate per-station five-minute cooldowns and detected/undetected outcomes. Whispers exposes genuine black-market order and valuable civilian cargo leads. See CrimeAndLaw.md for tuning and limitations.

## Pharmaceuticals (#49)
**APPROVED / IMPLEMENTED; owner playtested:** the primary export of Research Outposts, reference price 75 ₵/m³ with the usual variation. Other stations get buy orders through the normal market rules. It is added after the existing commodity ids; saves identify commodities by name. NPC haulers leaving a Research Outpost carry it. Markets already saved gain it at their next refresh. It has no artwork yet and uses the Research Outpost icon.

## Pirate Haven economy and services (approved; core rules implemented in source)
Pirate Havens have a fixed Level 3 economy, not derived from a colony: Outlaws have no colonies. Their market can carry any commodity, but Black Market Goods have purchase orders only (always eligible when generating or refreshing orders); other commodities retain wildcard availability. The existing mutual exclusion of buy and sell orders for each commodity remains mandatory. Havens may carry any module or ship type, without conventional station-archetype stock restrictions. No bank, no System Telemetry hacking and no robbery or commodity theft services at a Haven. Neutrality at actual Standing <= -5.00 permits docking; above that threshold Pirates are hostile. Exact inventory composition, pricing and replenishment remain to be designed/balanced; until then Havens use the standard order generation. Bandit Outposts are never dockable by the player and are not conventional market/service stations.

## Earnings tracker
**IMPLEMENTED (2026-12-04, owner request); owner playtested.** A developer tool for tuning income.
- Records credits received and paid by source (freight, procurement, trading, surrenders, station robbery, assistance, ships, modules, upgrades, repairs, consumables, bribes, credits taken, credits lost in destruction) against time played, with time spent travelling (autopilot, R-Drive, transit) shown separately.
- Two running totals, both saved with the pilot: everything recorded, and a measurement the owner can restart. Open it from Devtools, **Earnings Report**.
- Bank transfers and injected funds are not income. Using injected funds, Free Stuff, Teleport or the developer ship list marks the figures as not a fair test.
- Trading counts cargo when bought, so it is negative while cargo is unsold. It includes sales of salvaged, mined and stolen goods, and cargo sold along with a traded-in ship.
- Recording starts when this was added; earlier earnings are not known. Time the game is left idle counts as time played.
- Code: EarningsLedger.cs (figures) and EarningsPanel.cs (timing, saving, window). Every new way of gaining or paying credits must record it.

## Pacing goal and money sinks
- Owner goal (2026-12-04): 50-100 hours of progression before the end game (battleships, interdictor cruisers and other special ships).
- PROPOSED, not decided: freight as the income benchmark; stage-by-stage earnings targets; further money sinks (fuel, tolls or jump bridge fees, hull-specific running costs, ammunition).
