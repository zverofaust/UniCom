# Piracy and banditry

**Status: APPROVED for staged building (owner, 2026-12-11, issue #85); simplified 2026-12-12 (owner): UniCom strength does not vary dynamically, and the focus is on the pirates. See [Build plan](#build-plan). Stages 1 and 2 are IMPLEMENTED; owner tested and passed 2026-12-11. Stage 3, with the smaller system-count zones, is IMPLEMENTED; owner tested and passed 2026-12-12. Rules not covered by a built stage are intent, not behaviour.** It depends on the living economy ([EconomyPlan](EconomyPlan.md)). "Owner" points are the owner's stated intent.

## Build plan
One stage at a time; the owner playtests each before the next starts. Stage numbers are kept from the 2026-12-11 plan.

| Stage | What gets built | What the owner checks |
|---|---|---|
| 1. Bases | Haven strength, temporary Freeports and zone sizes, saved. Developer report | Freeports appear, fade and vanish; Continue keeps them |
| 2. Map | Zone blobs and Freeports on the map | Zones look right and follow strength |
| 3. Predation | Cargo losses concentrate in zones; loot becomes strength | Loot reaches the bases without the economy getting harsher |
| 4. ~~UniCom's side~~ | Withdrawn 2026-12-12 | |
| 5. What you see | Pirate raids, attacks and hijackings in zones, drawn from the base's outfit in place of the system's own events; Bandits elsewhere | The right enemies in the right places |
| 6. Your part | Supplying bases, Freeport docking, pirate jobs, hunting | A base can be grown or destroyed |
| 7. Incursions | The strength cycle: climb to 25, launch, a battle lasting hours with strength bars, the cost of 25, Freeport death by reduction, Haven recoup and relaunch | Untouched Havens cycle; a Freeport lives roughly 8 to 16 hours this way |

Blockades and Bandit Outpost missions come later; their rules are not designed.

Stage 7 was built before stage 6 (owner, 2026-12-12).

Agreed choices:
- A Freeport left alone lasts about 8 to 16 hours of play. The clock stands still while the game is closed (2026-12-11).
- Authority stays as generated and UniCom strength does not vary (2026-12-12). This replaces the single force figure per pirate region, the tipping point and the Authority-driven response of the 2026-12-11 plan.
- A zone is a number of systems: the base's own and those nearest to it in a straight line, from 8 at the weakest to 12 at the strongest (owner asked for much smaller zones sized by systems, 2026-12-12; it replaces the radius rule). The figures are open to tuning.
- Pirate success gives shrinking returns.
- A zone shows once the player has learned of its base. Rumours reveal new Freeports.
- Jobs of a vanished Freeport end without penalty.

## Pirate bases (owner)
- **Pirate Havens:** the three existing permanent bases in cut-off systems ([Galaxy](Galaxy.md)). Never destroyed.
- **Pirate Freeports:** temporary bases. A Freeport reduced to the minimum ceases to exist.
- Each base has a **zone of influence** around it with more pirate events and encounters, which wear down trade (goods seized, ships destroyed).
- The zone is shown as an uneven translucent red blob with an opaque border, covering the base and surrounding systems. The base is near, not necessarily at, its centre.

## Strength (owner)
- Each base has a simple strength figure. It rises with stolen goods and with trade and help from the player, and falls with Incursion losses and with pirates destroyed by the player.
- Strength sets how active the base is: how often it raids, attacks and hijacks, and with what ships. **Blockades** are a fourth activity type (name approved 2026-12-10; mechanics PROPOSED): long-term interdiction of a station, a Jump Bridge or an entire system.
- Each base has its own small pirate economy, isolated from the others and from the wider economy. Loot becomes ship production, which, less losses, gives strength.
- At the start, pirate activity is moderate but manageable.
- The zone of influence grows and shrinks with the base's economic strength; it is a gameplay quantity, not only a map overlay.
- The player can strengthen a base by selling it supplies and doing its missions. Destroying UniCom ships outside an Incursion adds no strength of itself (owner, 2026-12-14): during a raid or attack it helps only indirectly, by removing the pirates' opposition.

## Freeports (owner)
- Appear at random, with nothing causing them or changing their rate, and try to be far from Havens so zones do not overlap. At most two exist at once.
- Belong to none of the three outfits: generic pirates, with the same Standing rules toward the player as other pirates (unlike Bandits).
- Work like a Haven: dock, buy, sell and take missions.
- Never disappear in front of or near the player.
- Can always be destroyed, however strong they once were.

## Incursions (owner, 2026-12-11; figures revised 2026-12-12)
- Every base, Haven and Freeport alike, starts at strength 10 to 25. Background piracy and loot make it climb.
- At strength 25 a base launches an **Incursion** on one system inside its zone: frequent raids, attacks and battles drawn from that base's outfit, replacing the events a system would otherwise roll, with conflict across the system for a few hours. A bar at the top of the screen shows UniCom strength against the base's.
- During an Incursion, incidents come every 3 to 5 minutes whatever the Authority.
- An Incursion always ends with UniCom prevailing. The player can fight for the pirates and draw it out, never turn it. When the player withdraws, UniCom steadily prevails again.
- At its loss the base pays 25, keeping anything gained during the fighting. Havens are never destroyed.
- A base left alone launches every 24 to 48 hours of play. At 50 or more it can sustain two at once, more if the player funds it (funding is stage 6).
- A Freeport reduced to the minimum ceases to exist. It lasts about 8 to 16 hours of play.

## Stage 7 as built
IMPLEMENTED (source), not yet playtested. Code: `PirateEconomy.cs` (rules), `WorldEvents.cs` (incidents), `PiracyPanel.cs` (bar, broadcasts, report), `PiracyMap.cs` (ring). Every figure here is open to tuning.
- Bases no longer fade. A Haven climbs 0.2 to 0.3 an hour before loot; a new Freeport's climb brings it to 25 after 6 to 12 hours before loot. Loot adds at most half what it did.
- An Incursion's pirate force starts at 25 and drains to nothing over 2 to 4 hours. Each UniCom ship the player destroys in it adds 1, never past 25; each pirate takes 1 away.
- **PROPOSED reading:** UniCom's side of the bar is 25 plus twice the system's Authority.
- The target is a system of the zone with Authority and an ordinary station, or failing that the nearest such system. One Incursion to a system.
- In the target system, while the player is there: station, bridge and transport raids and in-system fleet battles, 3 to 5 minutes apart from start to start and never less than 30 seconds after the last has ended.
- Start and end are broadcast by ComSec, and the Starmap rings a charted target system while Pirate Zones are shown.
- Devtool **Incursion Here** starts one on the current system.
- Stand-in galaxy run (not the game): a Haven launched about every 35 hours, Freeports lasted 6 to 19 hours, averaging 10, with one Incursion each.
## Stage 1 as built
Code: `PirateEconomy.cs` (rules and figures), `PiracyPanel.cs` (galaxy, saving, report); tests `Assets/Editor/Tests/PirateEconomyTests.cs`.
- The three Havens and up to two Freeports each have a strength up to 100. The zone follows it.
- **Zone size (owner, 2026-12-12; enlarged about half again):** 8 systems at strength 10 up to 12 at strength 100, the base's own included.
- **Where Freeports appear (owner, 2026-12-12):** only in uninhabited systems of the Mids or the Rim, never the Core or First Sector. Uninhabited means no colony or station, no jump bridge and no UniCom Authority (owner, 2026-12-13). A saved Freeport elsewhere is dropped on loading. The Rim is chosen 85% of the time when both have room; the 85% is an implementation figure.
- Freeports appear at random in systems with no colony or station, far from other bases. None exist at the start. Owner (2026-12-11): left alone, there should be no Freeport about a quarter of the time, one half the time and two a quarter of the time.
- As built at stage 1 there was no income, so strength only fell. Stage 3 adds loot.
- "Never disappear near the player" applies once Freeports exist in space (stage 6, docking).

## Stage 2 as built
IMPLEMENTED; owner tested and passed 2026-12-11. Code: `PiracyMap.cs`; zone shape in `PirateEconomy.cs`.
- The Starmap shows each known base: an uneven translucent red zone with a solid border, plus an icon (and the name on the expanded map). A "Pirate Zones" filter hides them.
- **Partial discovery (owner, 2026-12-12; IMPLEMENTED; owner tested and passed 2026-12-12):** while a base is unknown, each system of its zone where the player has found its pirates has its own small blob. A Haven's count once explored or scanned; a Freeport's only once the player has been in that system while the zone covered it. Learning the base replaces them with the whole zone, as does Show All Stellar Objects.
- The zones replace the separate Haven symbol and the two Haven filters on the Starmap (owner, 2026-12-12).
- **Changed 2026-12-12 (owner tested and passed):** the zone is its list of systems (8 to 12 since later that day), and the blob is drawn only to join them (the shortest set of lines between them, widened, with a rippled edge). Later stages should use the list.
- A Haven becomes known when its system is explored or scanned. A Freeport becomes known only when the player is in its system while it exists; rumours (stage 6) will add another way.
- Knowledge is saved. The Economy Report has a developer button that reveals all bases for the session.

## Stage 3 as built
IMPLEMENTED; owner tested and passed 2026-12-12. Code: raid hooks in `EconomyLogistics.cs`, loot and strength in `PirateEconomy.cs`.
- The economy robs and loses as many cargo ships as before, but sailings whose straight line from seller to buyer passes through a zone's blob are much likelier to be picked. The line stands in for the real route.
- Goods taken in a zone become that base's loot, turned into strength over about six hours with shrinking returns. The player's own robbery and destruction of cargo ships gives pirates nothing.
- Stage 7 replaced the fade with a climb and halved what loot adds.
- Freeports faded a little faster to make up for loot until stage 7 removed the fade.
- Measured on a stand-in galaxy (not the game): total goods lost rose about 2%, but shortages inside zones were barely worse than elsewhere (5.6% of colonies against 5.4%). With the smaller zones of 2026-12-12 the same stand-in gives no measurable difference (5.5% and 5.5%) and about half the loot; Freeports still average about 12 hours. Stage 3 therefore feeds the bases; it is not what makes a zone felt. Visible pirate activity comes from stages 5 and 7.
- The saved report file reruns the economy without pirates; the on-screen report shows their effect.

## Stage 5 as built
IMPLEMENTED; owner tested and passed 2026-12-12. Code: `PirateEconomy.cs` (cover and chances), `WorldEvents.cs`, `PiracyPanel.cs`.
- In a system inside a zone, outlaw raids and piracy are pirates only; everywhere else they are Bandits only. A deep-space battle uses the drawn zone.
- A Haven's zone sends its outfit's ships; a Freeport's sends plain pirates. Where zones overlap, the stronger base counts.
- **Frequency (owner, 2026-12-12):** one incident (raid or transport piracy) in the player's system on average every so much play, rolled once a minute. A day is 24 hours of play. The figures are open to tuning.

| Authority | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9-10 |
|---|---|---|---|---|---|---|---|---|---|
| Elsewhere | 30 min | 38 min | 45 min | 53 min | 1 hour | 5 hours | 1 day | 1 week | never |
| Chance per 10 minutes | 33% | 27% | 22% | 19% | 17% | 3.3% | 0.7% | 0.1% | 0% |
| In a pirate zone (3x) | 10 min | 13 min | 15 min | 18 min | 20 min | 100 min | 8 hours | 56 hours | never |

- The owner gave Authority 1, 5, 7, 8 and 9; 2 to 4 are even steps and 6 is in between. Deep-space battles use the Authority 5 figure, tripled inside a zone. Base strength does not change the frequency. An Incursion overrides these rates.
- Unchanged: there are no raids or piracy in systems without Authority. Strength does not yet change what ships are sent.
- Encounters (distress calls and the like) do not follow zones yet.
## Local loot (owner, 2026-12-12)
IMPLEMENTED; owner tested and passed 2026-12-12. Code: `LocalLoot.cs`.
- When an outlaw destroys a ship near the player, the ship's whole cargo goes at once to the raider's base as loot, or is simply lost if the raider is a Bandit. None is left in the wreck to salvage.
- A Haven's ships pay their Haven; plain pirates pay the base covering the place, or failing that the nearest.
- Excludes: the player's own ship (its cargo is left in the wreck as before), ships destroyed by the player or UniCom, and robbery without destruction.
- The devtool **Local Loot Tracker** lists the current system's takings and can copy the whole session's. The log is not saved.
## Shrinkage (owner, 2026-12-12)
IMPLEMENTED; owner tested and passed 2026-12-12. Code: `EconomyLogistics.cs` (delivery hooks), `PirateEconomy.cs`.
- Besides raids, 5% of every ship delivery to a colony inside a zone goes missing and becomes that base's loot; where zones overlap, the stronger base gets it. The 5% is an implementation figure open to tuning. The player's own deliveries are not skimmed.
- A stand-in galaxy run (not the game): skimming about equals a quarter of all goods lost to raids galaxy-wide, roughly doubles what bases take, and left critical shortages and Freeport lifetimes essentially unchanged.
- The Local Loot Tracker shows this session's skim for the current system.
## Pirate jobs (owner, 2026-12-12)
The owner's brief; built in stage 6 part 3 (see the as-built sections below). Offered at Pirate Havens and Freeports.
- **Shipment Hijack:** a Mule-class transport carrying something the pirates want leaves a station within 100,000 SU (or the closest) for another within 500,000 SU. Its journey is really simulated. The player tracks it down, hijacks it (it always surrenders), takes the cargo and returns to the base. Its cargo is a dummy commodity called only "Shipment", not real goods, and the job pays a fixed rate of 10,000 CR (owner, 2026-12-12; figure approved 2026-12-13). The Shipment takes 50 m³ and delivering it adds 50 m³ to the base's loot. This will almost always bring a Wanted Level where it is intercepted.
- **Smuggling Run:** carry a Contraband Package of 25 to 125 m³ to a station within 1,000,000 SU. A ComSec scan that finds it brings a Wanted Level, as with Black Market Goods. It is handed in on the destination station's Illicit Job Board.
- **Requisition:** as Procurement: buy a random amount of a random commodity with the player's own money, for the cost of the goods plus 25%.
## Stage 6 decisions (approved 2026-12-13)
Built in three parts, each tested before the next: Freeports as real stations; supplying and hunting; jobs and rumours.
- Goods sold at a base count as its loot. Credits buy it nothing.
- Each of its pirates destroyed outside an Incursion costs a base 0.5 strength.
- A Freeport is destroyed by being worn down to 10. Its station stays until the player leaves the system and cannot itself be attacked.
- Station contacts occasionally reveal a new Freeport.
- Smuggling pays three times a freight job of the same distance. A Requisition pays the commodity's standard price plus 25%, shown on the offer. Job distances are measured from the offering base.
- A Hijack fails if the hauler reaches its destination. Hijacked and requisitioned goods count as the base's loot; smuggled packages do not strengthen it.

## Stage 6 part 1 as built: Freeport stations (owner tested and passed 2026-12-13)
- Each Freeport is a station in its system, orbiting its first planet or the star. It and its zone carry a pirate name from the same list as the Havens' (owner, 2026-12-13), never one already in use, followed by "Freeport" (as in "Riftwatch Freeport"); a trailing "Station" is dropped first. It docks and services like a Haven, with the same rule (Standing -5 or lower) and the same refusal above it. Missions are not offered yet.
- **A Freeport only buys (owner, 2026-12-13):** its market has no goods for sale. Havens trade as before.
- Freeports and Havens have an Illicit Activities page with the Job Board and Whispers only; robbery, theft and hacking stay unavailable there (owner asked for the page at Freeports, 2026-12-13; Havens matched).
- An unfound Freeport is left off the starmap, station lists, radar and job route previews. Show All Stellar Objects reveals it.
- A destroyed Freeport's station goes once the player is no longer in its system or docked at it.
- The stations are rebuilt from the saved pirate state on loading and are not part of the saved galaxy's identity, so earlier saves still load. A destroyed ship never comes back at a Freeport.

## Stage 6 part 2 as built: supplying and hunting (owner tested and passed 2026-12-13)
- Each m³ of goods the player sells at a Haven or Freeport, stolen or contraband included, joins that base's loot and turns into strength like any other loot (at most +0.4 an hour).
- Each Pirate ship the player destroys outside an Incursion costs its base 0.5 strength: a Haven's colours name it, otherwise the base covering the place, or the nearest. Kills by UniCom or other ships do not count, and Bandits belong to no base.
- A Haven stops at 10. A Freeport worn to 10 is destroyed, and the ship log says so.
## Stage 6 part 3a as built: Smuggling, Requisition and rumours (owner playtested and passed)
The Shipment Hijack follows. Figures not set by the owner are implementation choices.
- The Illicit Job Board of a Haven or Freeport posts one to three jobs, rolled again every 15 minutes. Deliveries are handed in on the Illicit Job Board of the destination.
- **Smuggling Run:** 25 to 125 m³ to any dockable, known station within 1,000,000 SU (straight line). Pays three times an average freight job of that size, distance and destination Authority. Time allowed: the estimated trip plus half again, at least 3 minutes, with no upper limit. A customs scan finds the package like Black Market Goods; the Scan Blocker works on it. It does not strengthen any base.
- **Requisition:** any trade good except Black Market Goods, sized like a freight load, handed in at the offering base within 30 minutes. Pays the standard price plus 25%. The goods become that base's loot.
- A job from or to a Freeport whose station has gone ends as failed, with no penalty.
- **Rumours:** for each Freeport not yet found, about one station in four within 500,000 SU of it has heard of it. Its Rumours contact names it first, which makes it known on the map.
## Stage 6 part 3b as built: Shipment Hijack (owner playtested and passed)
Owner's design; figures the owner did not set are implementation choices.
- Offered on the Illicit Job Board of a Haven or Freeport, at most one per board. A Mule transport leaves a station within 100,000 SU of the base (else the closest) on acceptance, for a station within 500,000 SU of the base. Outlaw stations are not used. The pay is 10,000 CR.
- The two stations are in different systems linked by the jump bridge network, and the Mule always travels by bridge (owner). It keeps 2 power in every subsystem, so it cannot be told to power down (owner).
- The Mule is really flown and follows a timetable (350 SU/s with half again to spare, a minute for each flight, at least 10 minutes). Like the economy's cargo ships it is only present in space within simulation range.
- The mission card gives the system the Mule is in. On the Sensor Display it is marked TARGET.
- It always surrenders to a demand. It cannot be hailed while its drive is engaged; an Interdictor Generator or a gravity well stops that. The demand is a hold-up under the usual law rules.
- Transfer cargo moves the 50 m³ Shipment (not a trade commodity, and not found by scans) to the player's hold. The player then has 60 minutes to hand it in at the offering base, which adds 50 m³ to that base's loot.
- The job fails if the Mule reaches its destination first or is destroyed. A surrendered Mule's time does not run.
- Economy Report has a Post a Hijack test button for use while docked at a base.

## Bandits (owner)
- **Bandits** are unaffiliated, procedural enemies representing local breakdown of law and order. They behave much like Pirates toward UniCom and the economy, but have no base, faction organization or use for loot.
- Raids and attacks continue in systems with no pirate base, carried out by Bandits at lower frequency, with trigger rates tied to the system's Authority level. A system inside a zone has only Pirates and no Bandits.
- Authority stays as generated (owner, 2026-12-12), so each system's Bandit rate is fixed.

## Withdrawn (owner, 2026-12-12)
Kept as history; do not build.
- The local UniCom force per pirate region and everything that wore it down or restored it.
- The tipping point, its tuning lever for UniCom recovery, the warning when a region nears it, and the invariant that nothing tips with no player.
- The viewer trials of 2026-12-08 tested that tipping model. Their base, zone and Freeport behaviour in `Tools/EconomyViewer` remains a rough reference only.

## Earlier decisions still in force (owner, 2026-12-10)
- **Goods sink:** piracy is a goods sink that manufactures threat, on purpose. Bases only buy and convert stolen goods into pirate ships, so depressed goods prices near a zone become the raid fleet. This is the property the design protects.
- **Abstraction:** predation away from the player hooks into the living economy's loss pipeline, weighted by zone coverage and base strength. Raids, hijackings and battles the player sees are the visible face of pirate activity.
- **Bandit Outposts:** a mission-objective concept only, a destroyable scripted strongpoint with no concrete plans. Bandits have no base ([Galaxy](Galaxy.md)).
- **Haven economy:** fixed Level 3 ([Economy](Economy.md)) stays until the piracy build, when stock follows loot and trade.
- **Haven jobs:** the [Missions](Missions.md) rule that Havens neither offer nor receive jobs was a scope exclusion, not policy. Pirate jobs arrive with the piracy build.

## Before building stages 5 and 7
- **PROPOSED:** fix the combat behaviour that long battles would expose: pirates ignoring UniCom, UniCom fixating on one target, a pirate group not turning hostile together, and UniCom ships not leaving. See [SecurityResponse](SecurityResponse.md) (audit only; no restructure approved).
