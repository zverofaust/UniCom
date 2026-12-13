# Economy
**IMPLEMENTED:** eight commodities: Raw Materials, Volatiles, Manufactured Goods, Provisions, Fuel, Advanced Components, Black Market Goods, Pharmaceuticals. Currency cedi (₵). Finite station-specific orders, dynamic prices and gradual replenishment; station cannot simultaneously buy and sell same commodity. Cargo capacity by volume. NPC cargo is real but NPC contracted commerce does not consume player market orders. Market and trade lead UI, station-specific prospects, ship purchases/trade-in and excess cargo credit.

**APPROVED:** simple industrial supply chains, regional advertised market orders may be incomplete/stale; docking reveals actual local orders. Galactic Market Receiver extends coverage but not omniscience. Black Market Goods linked to criminal economy and negative Standing. Stolen cargo is flagged only in its acquisition system for five minutes; local sales are restricted, other systems permit normal sales. Illicit Activities unlock at Standing -2.00; Station markets show Black Market Goods buy and sell orders only at Standing -3.00 or lower (implemented; owner playtested). Market Leads for Black Market Goods can be requested only at Pirate Havens (implemented; owner playtested). Whispers can still mention these goods and are not gated by this rule.

Sources: CommodityMarket.cs, ShipMarket.cs, StationContacts.cs, WorldTraffic.cs. See [CrimeAndLaw](CrimeAndLaw.md).

**APPROVED / IMPLEMENTED framework:** universal Dock, conditional Hangar (Shipyards and Unity guaranteed); Market commodities, ships and Market Leads; Hangar maintenance, upgrades and modules. Contacts Rumours, Job Board and Commissions (Commissions remains a placeholder). The Job Board offers freight delivery contracts (#42) and commodity procurement contracts (#44), see [Missions](Missions.md). Their Cargo Shipments use hold space but are not commodities and cannot be sold. Ship sales still require a Hangar. Colony development and archetype gate services; no colony upgrade ceiling. Service discovery and inventory tuning remain future work.

**APPROVED 2026-12-01:** Civilian bounties accumulate monetary liabilities for illicit commerce and piracy; Commercial Hubs provide full settlement without changing Standing or Wanted. Coercion preserves cargo and ammunition; destruction yields less recoverable cargo. Ammunition resupply via Consumables planned. See CrimeAndLaw.md.


**IMPLEMENTED (source, runtime verification pending):** Physical shipboard credits are the existing spendable balance; separate Commonwealth Galactic Bank (CGB) deposits are player-wide across Commercial Hubs. Commercial Hubs provide a Bank page for fee-free deposits and withdrawals. New sessions start with zero shipboard credits and 500 bank credits. Ship destruction removes all onboard credits; bank funds survive either recovery option. Since #43 the player chooses which one pays for purchases (below). Sale proceeds and trade-in reimbursements are paid into the ship; explicit CGB transfers and contact bribes still use their respective physical balances. Persistent saving and credit loot/recovery remain future work.

**IMPLEMENTED 2026-12-02 (source):** Station robbery awards shipboard credits scaled by Standing, parent colony level and Authority; theft removes actual sell-order stock and transfers it within free cargo capacity. Stolen units have zero acquisition cost and a five-minute source-system flag, subject to local customs and sale restrictions. Separate per-station five-minute cooldowns and detected/undetected outcomes. Whispers exposes genuine black-market order and valuable civilian cargo leads. See CrimeAndLaw.md for tuning and limitations.

## Pharmaceuticals (#49)
**APPROVED / IMPLEMENTED; owner playtested:** the primary export of Research Outposts, reference price 200 ₵/m³ (75 before 2026-12-08; all prices in [EconomyNumbers](EconomyNumbers.md)) with the usual variation. Other stations get buy orders through the normal market rules. It is added after the existing commodity ids; saves identify commodities by name. NPC haulers leaving a Research Outpost carry it. Markets already saved gain it at their next refresh. It has no artwork yet and uses the Research Outpost icon.

## Payment source (#43)
**APPROVED / IMPLEMENTED (source), owner playtested:** deposits and withdrawals stay at Commercial Hubs, and all earnings are paid into the ship. The player chooses a **Payment Source**, **CGB Balance** or **Wallet** (shipboard credits), with a selector on the Market page (Commodities, Consumables and Ships tabs) and in the Hangar (Maintenance, Upgrades and Modules). They are one setting, saved with the pilot, and apply to every station purchase. The chosen source pays first and the other automatically covers any shortfall (owner). Available Credits shows what can be spent, both together at lawful stations, and purchase screens show how much comes from each. Pirate Havens use the Wallet only. Owner revision after playtest (2026-12-05), superseding a fixed order of shipboard funds first. Contact bribes always use the Wallet (owner). Implementation choice, awaiting owner review: new games, and saves made before this, start on Wallet.

## Market Leads (#50)
**APPROVED / IMPLEMENTED (source), owner playtested:** the first request at a station during a solar-system visit rolls once: 80% no lead, 10% free, 10% for a bribe. The roll uses up that station's attempt whatever follows; leaving the system starts a new visit. Redocking and save/resume do not. The bribe is 100 − 90 × S below Standing 0 and 100 − 10 × S from 0 up (S clamped to ±10), so nothing at +10. A paid lead is shown only after payment, from shipboard credits. Eligibility rules are unchanged (Black Market Goods only at Pirate Havens). Rumours and Whispers are unaffected. Code in StationContacts.cs.
Implementation choices, awaiting owner review: a winning roll with no qualifying lead says "I don't know anything." and still uses the attempt; an unpaid offer stays open for the rest of the visit at its quoted price, for the commodity first asked about; if the lead has vanished by payment time nothing is charged.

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

## Living economy direction (not built)
Staged build plan (PROPOSED): [EconomyPlan](EconomyPlan.md). Production and use, with the owner's station inputs and outputs and proposed numbers: [EconomyNumbers](EconomyNumbers.md). Proposed carriers and shipbuilding: [EconomyCarriers](EconomyCarriers.md). Proposed saving: [EconomySaving](EconomySaving.md). Proposed player market: [EconomyMarket](EconomyMarket.md).

**APPROVED (owner, 2026-12-07).** Everything above describes the current scripted market, which this direction will replace once designed and built.
- Goal: real supply chains, in which goods are produced, consumed and carried.
- The NPC economy is deliberately imperfect. There is always some shortfall, never enough to starve a colony, so there is always room for a merchant player to make money. Shortages and even crashes are also openings for piracy and smuggling.
- Prices are real; NPCs have no accounting.
- Existing numbers and settings, cargo holds and class differences included, may be changed as far as the model needs.
- Once built, this supersedes the rule that NPC trade never consumes the player economy ([NPCs](NPCs.md)).
- Two kinds of work are distinct: open-market goods the merchant must find a buyer for, and delivery or procurement contracts between producers and consumers, where the player is the middleman.
- Freighters give access to Charters, with larger payouts and deposits but slim, not exponential, margins. They suit players who enjoy slow, set-route hauling, and are not the natural end point of chasing profit.

**PROPOSED, under discussion:** every colony needs all goods by level, with local coverage set by specialization; direct, Commercial Hub and spot-market channels; NPC freighters, transports and small craft, with mixed loads for Hub deliveries; the player progressing from spot trader to freight runner.

**APPROVED (owner, 2026-12-07), not built in the game: Unity.** Unity belongs in the living economy as a level 5 colony whose station is a Commercial Hub, a Shipyard and a Military Station. The military consumes goods without producing any. PROPOSED, under discussion: military shortages lowering UniCom authority, possibly as far as a total collapse into galaxy-wide lawlessness (not being pursued: Authority stays fixed, owner 2026-12-12). The economy viewer (Tools/EconomyViewer) models Unity with trial quantities and no authority effect.

**APPROVED (owner, 2026-12-07), not built: what NPC merchants know.** No noticeboards. NPC merchants know the current market information of the system they are in, like the player, and remember what they saw in the last 3 systems they visited (owner, 2026-12-07; chosen over a time limit). Sector-limited Hub boards were considered and not preferred.

**PROPOSED (2026-12-08), not built in the game: emergency shipbuilding at Unity.** So that heavy ship losses cannot leave the economy unable to recover, Unity builds replacement civilian ships without needing deliveries, only while a fleet is below an emergency level and only up to it. Meant to replace an invisible safety net with something that exists in the world.
- Viewer trial values, not agreed: emergency level 80% of full strength, 2% of full strength per hour, and ordinary shipyards four times more productive than in the earlier model.
- Viewer results (stress tests on three galaxies, rough model): every test recovered, in about 1 to 4 days after the pressure stopped. Without it, galaxy-wide piracy by 50 players had not recovered after two weeks. The emergency level mattered more than the rate: rebuilding only to 30% did not recover in two weeks, and 50% mostly did not. With no player pressure it ran between 0% and 9% of the time.
- Not modelled, still open: replacement ships flying out from Unity (they appear at once), and any material or money cost.

## Pacing goal and money sinks
- Owner goal (2026-12-04): 50-100 hours of progression before the end game (battleships, interdictor cruisers and other special ships).
- PROPOSED, not decided: freight as the income benchmark; stage-by-stage earnings targets; further money sinks (fuel, tolls or jump bridge fees, hull-specific running costs, ammunition).

## Market schedule (#55)
**Replaced for the seven economy goods by [EconomyMarket](EconomyMarket.md) (stage 4, 2026-12-09; owner tested and passed).** Black Market Goods and Pirate Haven markets still follow the schedule below.
**APPROVED / IMPLEMENTED (source); owner playtested and passed 2026-12-05.** Each station market runs on its own schedule on the simulation clock: expired orders are removed and missing ones replaced only at fixed five-minute boundaries, caught up in order when the market is next read. What a market holds depends on the seed, the time and the player's transactions, not on who asked or how often. Stock still changes immediately on purchase, sale and theft, and recovers one unit every 12 seconds. Eligibility, prices, sizing and expiry rules are unchanged. `Snapshot` gives a read-only copy for the GMX feed (#56). The change alters the rolls future orders get. Code in MarketSimulation.cs.

## Market receivers (#56)
**APPROVED / IMPLEMENTED (source); owner playtested and passed 2026-12-05.** Two modules, one slot, any hull, only one per ship, sold where the Galactic Market Receiver was: the Regional Market Receiver (RMR) and the Galactic Market Receiver (GMR). They replace the station-detection sweep; a receiver already owned becomes the new GMR at no cost (owner, 2026-12-05). Both work while powered and receive timed snapshots from the Galactic Market Exchange: lawful buy and sell orders with price and remaining volume, from stations in visited systems (probe visits count). Pirate Haven orders and Black Market Goods are excluded. The RMR covers stations within its radius of the ship at receipt; the GMR covers the whole visited galaxy.

The wait between snapshots shortens with power (10 minutes at 1, 5 at 3, 2 at 6, interpolated). Only powered time counts towards the next one, so cycling power or briefly raising it brings nothing forward. A receiver's first snapshot arrives as soon as it is powered, as does the first after changing receiver type. Receiving never changes a market. Prices, radius and rates are starting balance values; they live in the module definitions and MarketReceiver.cs. Market Leads are unchanged and can still point beyond visited systems.

**IMPLEMENTED (source), 2026-12-12 (owner):** deliveries to colonies inside pirate zones lose a small share to the pirates. See [Piracy](Piracy.md#shrinkage-owner-2026-12-12).
