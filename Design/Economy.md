# Economy
**IMPLEMENTED:** seven commodities: Raw Materials, Volatiles, Manufactured Goods, Provisions, Fuel, Advanced Components, Black Market Goods. Currency cedi (₵). Finite station-specific orders, dynamic prices and gradual replenishment; station cannot simultaneously buy and sell same commodity. Cargo capacity by volume. NPC cargo is real but NPC contracted commerce does not consume player market orders. Market and trade lead UI, station-specific prospects, ship purchases/trade-in and excess cargo credit.

**APPROVED:** simple industrial supply chains, regional advertised market orders may be incomplete/stale; docking reveals actual local orders. Galactic Market Receiver extends coverage but not omniscience. Black Market Goods linked to criminal economy and negative Standing. Stolen cargo retains flags; prevent immediate resale/rebuy laundering. Exact standing thresholds and illicit services not finalized.

Sources: CommodityMarket.cs, ShipMarket.cs, StationContacts.cs, WorldTraffic.cs. See [CrimeAndLaw](CrimeAndLaw.md).

**APPROVED / IMPLEMENTED framework:** universal Dock, conditional Hangar (Shipyards and Unity guaranteed); Market commodities, ships and Market Leads; Hangar maintenance, upgrades and modules. Contacts Rumours, Job Board and Commissions (contract tabs remain placeholders). Ship sales still require a Hangar. Colony development and archetype gate services; no colony upgrade ceiling. Service discovery and inventory tuning remain future work.

**APPROVED 2026-12-01:** Civilian bounties accumulate monetary liabilities for illicit commerce and piracy; Commercial Hubs provide full settlement without changing Standing or Wanted. Coercion preserves cargo and ammunition; destruction yields less recoverable cargo. Ammunition resupply via Consumables planned. See CrimeAndLaw.md.


**IMPLEMENTED (source, runtime verification pending):** Physical shipboard credits are the existing spendable balance; separate Commonwealth Galactic Bank (CGB) deposits are player-wide across Commercial Hubs. Commercial Hubs provide a Bank page for fee-free deposits and withdrawals. New sessions start with 500 shipboard credits and zero bank credits. Ship destruction removes all onboard credits; bank funds survive either recovery option. Markets and services continue to use shipboard funds. Persistent saving and credit loot/recovery remain future work.
