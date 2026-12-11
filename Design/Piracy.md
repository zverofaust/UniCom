# Piracy, banditry and UniCom strength

**Status: APPROVED for staged building (owner, 2026-12-11, issue #85); see [Build plan](#build-plan-approved-2026-12-11). Stages 1 and 2 are IMPLEMENTED; owner tested and passed 2026-12-11. Rules not covered by a built stage are intent, not behaviour.** It depends on the living economy ([EconomyPlan](EconomyPlan.md)). "Owner" points are the owner's stated intent; the former suggestions marked agreed below were approved with the build plan.

## Build plan (approved 2026-12-11)
One stage at a time; the owner playtests each before the next starts.

| Stage | What gets built | What the owner checks |
|---|---|---|
| 1. Bases | Haven strength, temporary Freeports and zone sizes, saved. Developer report | Freeports appear, fade and vanish; Continue keeps them |
| 2. Map | Zone blobs and Freeports on the map | Zones look right and follow strength |
| 3. Predation | Cargo losses concentrate in zones; loot becomes strength | Goods run short near bases without galaxy-wide collapse |
| 4. UniCom's side | A local UniCom force, moving Authority, the tipping point | Left alone, nothing tips |
| 5. What you see | Pirate raids, attacks and hijackings in zones; Bandits elsewhere where Authority is low | The right enemies in the right places |
| 6. Your part | Supplying bases, Freeport docking, pirate jobs, hunting | A base can be grown or destroyed |

Blockades and Bandit Outpost missions come later; their rules are not designed.

Agreed choices (2026-12-11):
- A Freeport left alone lasts about 8 to 16 hours of play. The clock stands still while the game is closed. This replaces the 24 to 48 hours below.
- UniCom strength is one force figure per pirate region, not individually tracked ships.
- Zone size is measured by straight-line distance; the strongest zone is about twice as wide as the weakest.
- Pirate success gives shrinking returns.
- A zone shows once the player has learned of its base. Players are warned when a region nears tipping, and rumours reveal new Freeports.
- Jobs of a vanished Freeport end without penalty.

## Stage 1 as built
Code: `PirateEconomy.cs` (rules and figures), `PiracyPanel.cs` (galaxy, saving, report); tests `Assets/Editor/Tests/PirateEconomyTests.cs`.
- The three Havens and up to two Freeports each have a strength from 10 to 100. Zone radius follows it.
- Freeports appear at random in systems with no colony or station, far from other bases. None exist at the start. Owner (2026-12-11): left alone, there should be no Freeport about a quarter of the time, one half the time and two a quarter of the time.
- Until predation (stage 3) there is no income, so strength only falls: Havens settle at the minimum, Freeports are destroyed when they reach it.
- Nothing is visible outside the Economy Report window (Devtools), and pirates have no effect on anything yet.
- "Never disappear near the player" applies once Freeports exist in space (stage 6, docking).

## Pirate bases (owner)
- **Pirate Havens:** the three existing permanent bases in cut-off systems ([Galaxy](Galaxy.md)). Never destroyed.
- **Pirate Freeports:** temporary bases. A Freeport whose strength falls to the minimum is destroyed.
- Each base has a **zone of influence** around it with more pirate events and encounters, which wear down trade (goods seized, ships destroyed) and UniCom forces.
- The zone is shown as an uneven translucent red blob with an opaque border, covering the base and surrounding systems. The base is near, not necessarily at, its centre.

## Strength (owner)
- Each base has a simple strength figure. It rises with stolen goods and with trade and help from the player, and falls with pirates destroyed by UniCom or the player.
- Strength sets how active the base is: how often it raids, attacks and hijacks, and with what ships. **Blockades** are a fourth activity type (name approved 2026-12-10; mechanics PROPOSED): long-term interdiction of a station, a Jump Bridge or an entire system.
- Each base has its own small pirate economy, isolated from the others and from the wider economy. Loot becomes ship production, which, less losses, gives strength.
- At the start, pirate activity is moderate but manageable.
- The zone of influence grows and shrinks with the base's economic strength (owner, 2026-12-10); it is a gameplay quantity, not only a map overlay. The strength-to-size formula remains open.
- Havens and Freeports are equally ineffective against UniCom. Without the player, a Haven stays at minimum strength and activity.
- The player can strengthen a base by selling it supplies, doing its missions and attacking nearby UniCom forces.

## Freeports (owner)
- Appear at random, with nothing causing them or changing their rate, and try to be far from Havens so zones do not overlap.
- Belong to none of the three outfits: generic pirates, with the same Standing rules toward the player as other pirates (unlike Bandits).
- Work like a Haven: dock, buy, sell and take missions.
- Left alone, last about 24 to 48 hours of real time, so players can find them and help or oppose them.
- Never disappear in front of or near the player.
- Can always be destroyed, however strong they once were.

## Tipping point (owner)
- With great effort and difficulty, a mid-to-late game player can keep a Freeport from reaching its minimum until UniCom can no longer defeat it. Other tactics include blockading critical regional economies and actions that lower UniCom Authority across several systems in the zone.
- Once local UniCom forces are depleted past a tipping point, UniCom cannot recover on its own, indefinitely.
- Where the tipping point lies depends on geography, distance from Unity and Unity's own strength.
- "Permanent" is not a special status: it lasts only while UniCom cannot wear the base down. Actions that restore UniCom, destroy pirate ships or keep pirates from their victims can make it destructible again.
- **Tuning requirement:** the rule must be easy to change. Changing one number in the formula should be enough to let UniCom eventually recover on its own even after total collapse, if the player walks away. Initially that recovery is none.

## Stage 2 as built
IMPLEMENTED; owner tested and passed 2026-12-11. Code: `PiracyMap.cs`; zone shape in `PirateEconomy.cs`.
- The Starmap shows each known base: an uneven translucent red zone with a solid border, its centre near the base, plus an icon (and the name on the expanded map). A "Pirate Zones" filter hides them.
- The zone's shape is part of the rules: the report counts the systems inside the drawn edge, and later stages should too.
- A Haven becomes known when its system is explored or scanned. A Freeport becomes known only when the player is in its system while it exists; rumours (stage 6) will add another way.
- Knowledge is saved. The Economy Report has a developer button that reveals all bases for the session.

## Authority and Bandits (owner)
- System Authority is UniCom's counterpart to pirate strength: it reflects outlaw activity and sets security effectiveness and other living-economy effects (prices, supply and so on).
- Low Authority produces **Bandits**: unaffiliated, procedural enemies representing local breakdown of law and order. They behave much like Pirates toward UniCom and the economy, but have no base, faction organization or use for loot.
- Raids and attacks continue in systems with no pirate base, carried out by **Bandits** at lower frequency; Bandit trigger rates are directly tied to the system's Authority level (owner, 2026-12-10). A system inside a zone has only Pirates and no Bandits. 
- Bandits and Pirates therefore are mutually exclusive, with Bandits acting as a source of antagonist outlaw NPCs wherever there is no pirate coverage.

## Differences from current rules, resolved (owner, 2026-12-10)
- Bandit Outposts: the 2026-12-05 temporary-base approval is superseded. Outposts are a mission-objective concept only — a destroyable scripted strongpoint for UniCom missions and other scripted instances, with no concrete plans. Bandits have no base ([Galaxy](Galaxy.md)).
- Haven economy: fixed Level 3 ([Economy](Economy.md)) stays until the piracy build, when stock follows loot and trade.
- Haven jobs: the [Missions](Missions.md) rule that Havens neither offer nor receive jobs was a scope exclusion when ordinary station job boards were implemented, not policy. Pirate jobs arrive with the piracy build.
- Authority: fixed-at-generation is superseded; it moves on broad slow ticks (see Decisions).

## Suggestions (agreed 2026-12-11 with the build plan)
- Pirate success should give shrinking returns, so bases cannot snowball.
- Measure zones by distance, not bridge links; show a zone once the player has learned of the base. (Zone size itself now follows economic strength — that part is decided.)
- Warn the player when a region nears or passes the tipping point, and show whether a base is growing or shrinking.
- Reveal new Freeports through rumours and UniCom warnings; end jobs without penalty when one disappears.

## Decisions (owner, 2026-12-10)
From the issue #85 discussion. Planning intent; no build authorized.
- **Goods sink:** piracy is a goods sink that manufactures threat, on purpose. Bases only buy and convert stolen goods into pirate ships, so depressed goods prices near a zone become the raid fleet. This is the property the design protects.
- **Invariant:** with no player, nothing tips a region — not random raids, shortages, Bandits, or ordinary dips in Unity's supplies. Viewer evidence: six galaxies of 400 hours, nothing tipped. Counter-target stands: one nonstop player tips a remote Freeport in about two days.
- **Abstraction:** predation away from the player hooks into the living economy's loss pipeline — background losses weighted by zone coverage and base strength in place of the flat 1% an hour. Raids, hijackings and battles the player sees are the visible face of the same draws (same ships, same strength). The physical manifestation of pirate activity is procedural outlaw events — Raids, Attacks and, eventually, Blockades (owner, 2026-12-10); these are the conflicts the player sees.
- **Zones:** influence expands and contracts with base economic strength; the formula is open.
- **Authority:** moves on broad slow ticks; consumers (hazard pay, illicit odds, Security Alerts) read the ticked value, never a live one. Authority never prices goods: pirate damage reprices goods only through stock at the 10-minute market tick ([EconomyMarket](EconomyMarket.md)).
- **Freeport cap:** at most two exist at once (0, 1 or 2). A tipped, enduring Freeport occupies a slot.
- **Blockades:** named as an activity type (above); mechanics PROPOSED.
- **Open — the lifespan clock:** the proposal says 24 to 48 hours and the owner expects roughly 8 to 16 hours of active play, which needs simulation catch-up the game does not have (there is a developer economy fast-forward only; no global time scaling). To choose: lifespans in game time as played, or real-calendar lifespans with catch-up on load.

## Viewer trial (2026-12-08)
`Tools/EconomyViewer` now models bases, zones, local UniCom force, a tipping point and Bandits where Authority is low. Numbers are trial values, 100 systems, rough model, not the game.
- Untouched (six galaxies, 400 hours each): nothing tipped; Freeports lasted a median of 34 hours (19 to 53); Havens stayed at minimum.
- One player working nonstop could tip some remote Freeports in 40 to 50 hours; three could tip all those tried in about 10 to 25 hours.
- A tipped Freeport could be undone by hunting its pirates, or by enough players reinforcing UniCom (one was not enough).
- The recovery setting (never, slowly, quickly) works as the tuning lever.
- Rerun later that day on the [EconomyNumbers](EconomyNumbers.md) figures (pirate decline retuned slightly): nothing tipped untouched; Freeports lasted a median of 34 hours (21 to 62); one nonstop player tipped some remote bases in about 40 to 110 hours.
- Owner (2026-12-08): this tipping difficulty feels right (one nonstop player needing about two days for a remote Freeport). A target for later balancing, not a build authorization.
- Not modelled: blockades, pirate missions, a player's position, loot becoming particular ships. The emergency shipbuilding stress tests were not repeated with pirate bases, and 250 systems was not tested with them.

## Before building
The NPC carriers dependency is met: stage 2 is IMPLEMENTED, owner tested and passed 2026-12-09 ([EconomyCarriers](EconomyCarriers.md)). The attrition war also requires the UniCom fleet tracking stage 2 deferred. Try it in the economy viewer first: untouched galaxies should never tip, Freeports should last about the intended time, and tipping near Unity should be much harder than in the Rim.
