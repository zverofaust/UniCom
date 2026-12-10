# Plan: building the living economy

**Status: PROPOSED plan (2026-12-08). Stage 0 is implemented on `living-economy`, owner tested and passed 2026-12-08; stage 1 is implemented there, owner tested and passed 2026-12-08; stage 2 is implemented there, owner tested and passed 2026-12-09; stage 3 is implemented there, owner tested and passed 2026-12-09; stage 4 is implemented there, owner tested and passed 2026-12-09; stage 5 is implemented there, owner tested and passed 2026-12-09.** It does not approve any PROPOSED rule. Direction and decisions are in [Economy](Economy.md); the rough model is `Tools/EconomyViewer/economy_viewer.html`, whose numbers are trial values.

## Where the game is today
- Station markets are scripted (`MarketSimulation.cs`): orders appear and expire on a five-minute schedule from the galaxy seed. Nothing is produced, consumed or carried.
- Only markets the player has traded in are saved. A living economy must save every station, colony and shipment.
- NPC cargo is separate from station orders ([NPCs](NPCs.md)). NPC ships are not a galaxy-wide fleet.
- Market screens, receivers, Market Leads, procurement jobs and station theft all read or change these orders.

## Working on a separate branch
- Owner decision (2026-12-08): this work, travel changes included, is developed and tested on its own GitHub branch, `living-economy` (suggested name), and kept off main until it passes. The owner creates, switches, pushes and merges branches in GitHub Desktop.
- Carry any uncommitted design notes and the viewer over to the branch.
- Incompatible save files are expected and acceptable (owner, 2026-12-08). No separate save file or conversion is needed.
- Bring fixes from main into the branch regularly, so the final merge stays small.

## Rules for every stage
- One stage at a time; the owner playtests it before the next starts.
- No developer switch: once built, the living economy is the default (owner, 2026-12-08, superseding a switch back to the current market). Stages 1 to 3 run unseen beside the current market; from stage 4 the new market is the one in use. `main` keeps the current market.
- The economy rules go in new files with no screen code, so they can be checked by automated tests ([CodeMap](CodeMap.md)).
- Tuning numbers live in code or data files, not in these notes.

## Before the economy: travel
[TravelPlan](TravelPlan.md) stage 1 (one drive speed) should come first: trip times set how fast goods move, and so every production figure. Its stages 2 and 3 can follow at any point. Its stage 4 (colonies and generic stations in cut-off systems) is needed before stage 1 below.

## Stages
Stage 0 as built: Devtools has an **Economy Report** window showing the galaxy size. Code in EconomyPanel.cs. The switch first built with it was removed at the owner's request. Stage 5 as built (owner tested and passed): [EconomyJobs](EconomyJobs.md) and [EconomyCharters](EconomyCharters.md); procurement and freight delivery jobs come from real needs and spare stock, accepted jobs claim part of the need, and Charters are a label on big NPC flows shown through Whispers. Stage 4 as built (owner tested and passed 2026-12-09): [EconomyMarket](EconomyMarket.md); station orders read from the economy and trades change real stock. Stage 3 as built (owner tested and passed 2026-12-09): [EconomySaving](EconomySaving.md); the economy now runs with the game clock and is saved with the pilot (save version 7). Stage 2 as built (owner tested and passed 2026-12-09): [EconomyCarriers](EconomyCarriers.md); the report lists cargo ships and has a button that destroys a quarter of them. Stage 1 as built: [EconomyNumbers](EconomyNumbers.md); the report has fast-forward buttons that move only the economy, and nothing of it is saved yet.

| Stage | What gets built | What the owner checks in Unity | Decide first |
|---|---|---|---|
| 0. Groundwork | Empty Economy Report window | Game plays as before | Galaxy sizes to support (decided: 100, 250 and 500; default 250) |
| 1. Production and use | Each colony produces, stores and needs goods, running unseen beside the current market. A developer fast-forward | Report matches colony types and levels; shortages appear, since nothing is carried yet | Needs of every colony by level; what each type, generic stations and Unity make and use; whether Black Market Goods are included |
| 2. Carriers | NPC freighters, transports and merchants as records, not flying ships; Hubs; shipyards replacing losses | Fast-forward many hours: mild shortfall, no galaxy-wide collapse. Frame rate at 100, 250 and 500 systems | Carrier channels and sizes; emergency shipbuilding |
| 3. Saving | The whole economy is saved and resumed | Quit and Continue: the report is unchanged. Save time and file size | Whether the economy pauses while the game is closed (cooldowns and deadlines do); proposals in [EconomySaving](EconomySaving.md) |
| 4. Player market | Station orders and prices come from real stock; buying, selling and theft change it | Trade a station dry and watch it recover; receivers, Market Leads, procurement and theft still work | How price follows stock; how much a station sells or buys at once; proposals in [EconomyMarket](EconomyMarket.md) |
| 5. Work from real shortages | Job Board delivery and procurement jobs come from actual needs; then Charters | Jobs point at real shortages; delivering relieves them | Contract pay; Charter deposits and requirements; proposals in [EconomyJobs](EconomyJobs.md); Charters, delivery and claims in [EconomyCharters](EconomyCharters.md) |
| 6. Ships in space | Owner approved three steps ([TrafficDirector](TrafficDirector.md)): 6a a traffic director with today's behaviour (built; owner tested and passed 2026-12-09); 6b ships are drawn, flown or only tracked by distance from the player (built; owner tested and passed 2026-12-09); 6c ships met near the player stand for real shipments, and losing one loses its goods | 6a: traffic looks the same. 6c: destroy haulers and see the destination go short | Decided: response by UniCom; how much piracy can matter |
| 7. Balance | Earnings and money sinks tuned with the [earnings tracker](Economy.md) | Hours of play per ship tier against the 50 to 100 hour goal | Targets per stage of progression |
| Later | Unity military shortages affecting authority, possibly collapse; pirate bases and Bandits ([Piracy](Piracy.md)) | | All of it |

The branch is ready to merge after stage 7 passes.

## Main risks
- **Speed.** The viewer was run at 100 and 250 systems and outside Unity. 500, the largest size offered, is untested. Stage 2 is where to find out, before anything depends on it.
- **Stability.** The viewer is a simplification; its results must be repeated by the game's own code in stage 2.
- **Reach.** Stage 4 touches every feature that reads markets.
- **Existing saves** will not carry a living economy; the owner has left save compatibility until near release.

## Open questions
- Whether emergency replacement ships fly out from Unity and what they cost.
