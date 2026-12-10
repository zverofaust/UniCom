# Piracy, banditry and UniCom strength

**Status: PROPOSED (2026-12-08). Nothing here is built, and no part is authorized for implementation.** It depends on the living economy ([EconomyPlan](EconomyPlan.md)). "Owner" points are the owner's stated intent in this proposal; "Suggestion" points are not agreed.

## Pirate bases (owner)
- **Pirate Havens:** the three existing permanent bases in cut-off systems ([Galaxy](Galaxy.md)). Never destroyed.
- **Pirate Freeports:** temporary bases. A Freeport whose strength falls to the minimum is destroyed.
- Each base has a **zone of influence** around it with more pirate events and encounters, which wear down trade (goods seized, ships destroyed) and UniCom forces.
- The zone is shown as an uneven translucent red blob with an opaque border, covering the base and surrounding systems. The base is near, not necessarily at, its centre.

## Strength (owner)
- Each base has a simple strength figure. It rises with stolen goods and with trade and help from the player, and falls with pirates destroyed by UniCom or the player.
- Strength sets how active the base is: how often it raids, attacks and hijacks, and with what ships.
- Each base has its own small pirate economy, isolated from the others and from the wider economy. Loot becomes ship production, which, less losses, gives strength.
- At the start, pirate activity is moderate but manageable.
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

## Authority and Bandits (owner)
- System Authority is UniCom's counterpart to pirate strength: it reflects outlaw activity and sets security effectiveness and other living-economy effects (prices, supply and so on).
- Low Authority produces **Bandits**: unaffiliated, procedural enemies representing local breakdown of law and order. They behave much like Pirates toward UniCom and the economy, but have no base, faction organization or use for loot.
- A system away from pirates has only Bandit raids, attacks and battles. A system inside a zone has only Pirates and no Bandits. 
- Bandits and Pirates therefore are mutually exclusive, with Bandits acting as a source of antagonist outlaw NPCs wherever there is no pirate coverage.

## Differences from current rules, to resolve before building
- Bandit Outposts were approved as temporary bases ([Galaxy](Galaxy.md)); this proposal gives Bandits no base.
- Havens have a fixed Level 3 economy ([Economy](Economy.md)); here stock would follow loot and trade.
- Havens neither offer nor receive jobs ([Missions](Missions.md)); here they offer missions.
- Authority is currently fixed at generation; here it changes during play.

## Suggestions, not agreed
- Without the player, nothing (random raids, shortages, Bandits, ordinary dips in Unity's supplies) should be able to tip a region.
- Pirate success should give shrinking returns, so bases cannot snowball.
- A cap of one or two Freeports at once; whether self-sustaining ones count.
- Count the 24 to 48 hours as time with the game running (assumed in discussion, not confirmed).
- Measure zones by distance, not bridge links; show a zone once the player has learned of the base.
- Warn the player when a region nears or passes the tipping point, and show whether a base is growing or shrinking.
- Reveal new Freeports through rumours and UniCom warnings; end jobs without penalty when one disappears.
- Battles seen by the player and those simulated elsewhere draw on the same ships and strength.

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
Needs NPC carriers (EconomyPlan stage 2). Try it in the economy viewer first: untouched galaxies should never tip, Freeports should last about the intended time, and tipping near Unity should be much harder than in the Rim.
