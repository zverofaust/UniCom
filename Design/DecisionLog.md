# Significant decisions
Dates approximate where prior discussions were summarized.

- November 2026: Trade Wars-inspired constrained scope; persistent multiplayer, one active ship, finite economy, AI authority.
- November 2026: direct WASD flight supersedes point-and-click-primary navigation.
- November 2026: seven commodity categories, NPC commerce independent of finite player orders.
- November 2026: Standing/Wanted/Warrant/Bounty distinction; warrant durations approved (superseded 2026-12-01). Geographic expansion proposed later, not approved.
- November 2026: specialist Upgrades separated from Improvements; generic stat-boosting equipment model superseded.
- November 27–29: conventional per-mount combat rejected; attack-drone experiment superseded by finite abstract Ordnance and Fire Control, Attack/Balanced/Defend.
- November 29: ordnance prototype integrated into main at 59946934; prior branches retained. Unified HUD, individual ship profiles, dynamic Ship Info and purchase comparisons adopted.
- November 29: visited infrastructure charting, ship-relative sensor pan, four quadrants with shared central Sector 001; quadrant overlay visual only, criminal jurisdiction still proposed.
- November 29: living design directory and root AGENTS.md approved as cross-conversation reference; initial baseline 65d1127739435e371ee511da0a39d9215b6fd2d8. Source-level documentation only, no Unity runtime validation.

- November 29: superseded the Improvement/Upgrade terminology distinction; both now mean stat enhancements. Specialist slotted equipment remains distinct; Modules and Module Slots proposed as its new terminology.

- November 29: stat upgrade scope restricted to five systems (Propulsion, R-Drive, Shields, Sensors, Cargohold); Hull, Ordnance Storage, Fire Control, Reactor and module slots explicitly excluded. Sublight Drive naming proposed. Progression and pricing pending.

- November 29: implemented incremental five-system upgrades with class-specific factory-to-maximum profiles, progressive marginal pricing and partial resale recovery. Initial balance experimental; Unity validation pending.

- Ship-bound modules, variable slot costs, hull compatibility and colony/archetype Hangar service restrictions approved; initial purchase UI and data framework implemented, effects pending.

- Approved individual module mechanics and consumables; first implementation stage adds reactor allocation, installation-order panels, consumables and self-repair. Remaining effects pending Unity validation and implementation.

- Added initial intelligence/navigation and electronic warfare module effects; physical probe, full cloak AI, radiation FX and remaining effects pending.

- Added initial recoverable wrecks and procedural resource contacts, with salvage and mining extraction. Runtime verification pending.

- Initial tractor, interdiction and PACE inspection mechanics and visuals added; runtime verification and remaining refinements pending.

- Corrected market signal icon offsets, tractor range cutoff, recoverable selection and module power/status presentation.

- Removed separate tractor Fire Control requirement; added salvage visual, recoverable context panel and module logs.

- Approved variable tractor power, shield suppression and deterministic propulsion resistance; implemented initial NPC lock integrity and HUD.

- Cargo scanning moved from universal selected-object action to a one-slot, one-power entry-level Equipment Module.

- Cargo Scanner range limited to 120 SU; distance-dependent success and +5 percentage points per extra power, single-cell overcharge indication.

- Polished module panels, timed cargo scanning and expanded-map survey/market overlays.

- Market and cartography discovery synchronized with animated sweeps; cartography range doubled.

- Galactic Market Receiver no longer filters by favourable commodity offers; station presence alone determines detection.

- Module station UI redesigned around slot selection and confirmation; uninstall refund superseded by permanent destruction without refund.

- 2026-11-30: Adopt offset planetary plane instead of FTL traversal through celestial obstacles. Planets/moons non-solid, gravity wells retained, stars remain solid, planetary art below flight/UI effects.

- 2026-11-30: Approved shared NPC/player security incident framework, NPC customs inspections, system/sector/quadrant Wanted jurisdiction (5/20/60 minute alerts), system-aware borders, and quadrant-bound UCN fleets responding to Level 5 contacts. Separate warrant rules subsequently cancelled 2026-12-01. Implementation pending.

- 2026-11-30: Superseded automatic quadrant-wide mobilization of roaming UCN fleets. Quadrant patrol assignments retained; standing forces are opportunistic participants under local recruitment/detection rules. Incident-spawned/despawned responders provide the escalating security response.

- 2026-12-01: Supersedes all earlier separate warrant decisions. Approved Standing/Authority threshold, IFF identity concealment, system Security Alert, delayed civilian reporting with immediate R-Drive escape report, coercion and civilian monetary bounties. See CrimeAndLaw.md. Directional combat supersedes abstract Ordnance.

- 2026-12-01: Standing is gradual reputation progression, not a direct severity meter; negative Standing opens pirate relationships, missions, income opportunities and ships. Hail replaces the six selected-object context buttons, with Back bottom-right and a chance to ask about rumours. Approved top-right Player Status card showing portrait, current location, Standing, Wanted status, ship and credits. Initial source implementation uses integer tenths, Devtools controls, Hail rumour and status UI; range, probability and portrait-selection details provisional; Unity validation pending.

- 2026-12-01: Player Status defaults to top left and is draggable; placeholder player name with smaller Age (DD:HH:MM), Standing, bank credits, Wanted and recessed location/Authority. Split credits into physical shipboard funds and protected Commonwealth Galactic Bank (CGB) balance. Commercial Hubs provide deposits/withdrawals; all shipboard funds are lost on destruction. Initial source implementation uses existing simulation clock for Age, starting funds aboard ship, no transfer fees; runtime verification pending.

- 2026-12-01: Criminal-gameplay branch begins. Starting 500 credits moved into CGB; ordinary purchases use onboard funds first, then bank funds. Sale proceeds remain onboard. Directly witnessed civilian assaults now enter the existing Wanted incident system; a sustained attack on the same victim does not repeatedly register an offence. Runtime verification pending.

- Visual sight baseline set to 250 SU. Civilian communications suppression is localized around the player (500 SU) with a non-resetting maximum of 120 seconds per victim; either ship leaving range permits a report. Direct UniCom witnesses bypass suppression. Sensor Jammer augmentation remains a design proposal.

- Hail hold-ups approved: universal Demand Surrender; compliant ships offer credit/cargo transfer, Power Down, conditional Abandon Ship, Release and Back. No forced Follow or Jettison Cargo. Abandonment only below 15% hull, initially a rare single 12% roll. Retain existing pursuit/module mechanics; defer spool shield vulnerability, use type-specific spool baselines. Initial implementation and balance await Unity validation.

- Wanted response revised: visual confirmation within 250 SU alone refreshes expiry; sensor contact supplies pursuit leads. Offence-based escalation primary, passive escalation after 3/5 minutes of continuous sight. Responders spawn near the sensor boundary where valid, navigate using R-Drive pursuit routes, and mix fast tracker corvettes/frigates with combat ships as Authority/Wanted increases. Initial numerical tuning and runtime verification pending.

- Wanted escalation refinement supersedes the provisional point thresholds and passive 3/5-minute escalation: petty offences L1; civilian assault or 120s in-system failure to comply L2; repeated civilian assault, authority assault or witnessed civilian destruction L3; repeated authority assaults, repeated civilian destruction, civilian destruction plus repeated assaults, or authority destruction L4; further offences escalate to L5. No time-based L2→L3. Distinct offence categories per victim and actual player-attributed destruction hooks implemented; Unity verification pending.

- 2026-12-02: Finalized additive Criminal Severity Points replace all categorical Wanted escalation rules. Thresholds 10/30/100/300/1000; theft, smuggling and hold-up 10; noncompliance and station robbery 20; civilian assault 30, hijacking 50, UniCom assault 100, civilian destruction 150, UniCom destruction 300. Distinct offence types stack; repeated hits do not. Noncompliance is one 20-CSP award at L1 after 120s in-system, not a direct level override. Identified Standing restriction establishes an administrative 10-CSP incident. CSP expires with the incident. Core source and current reporting hooks implemented; station theft/robbery gameplay and Unity validation remain outstanding.

- 2026-12-02: Illicit Activities implemented in source at Standing <= -2.0: Rob Station, Steal Commodities, Hack System Telematics (replaces public System Telemetry), placeholder Job Board, Whispers based on real market and simulated cargo intelligence. Simplified Devtools Adjust Standing +/-1. Initial reward/probability/cooldown tuning provisional; detected robbery/theft award existing 20/10 CSP, successful actions reduce Standing 0.2/0.1. Stolen-property provenance, bounties, pirate haven leads and Unity validation pending.

- 2026-12-02: Station illicit success probabilities depend exclusively on negative Standing (outlaw experience) and system Authority, with colony level retained for robbery rewards only. Hack System Telematics requires a successful 75%-base roll and independent 10%-base detection roll; both modified by experience and Authority. Three failed attempts in a docking session cause a five-minute station lockout; undocking clears the session's access/failures but not an active lockout. Detected hacks are theft (10 CSP). Unity verification pending.

- 2026-12-02: Standing display finalized at -10.00 to +10.00, integer hundredths; Authority minus displayed Standing >= 11 and Illicit Activities threshold -2.00 retained as explicit gameplay rules. Gameplay reputation changes, 2-power IFF concealment and scan exposure, anonymous local alerts, timed missing-vessel discovery, independent 0–5 Security Alerts and alert-dependent PACE/ComSec patrols/checkpoints implemented. Stolen cargo flag is source-system-only for five minutes; local sales and customs restricted, other systems unrestricted. Initial reputation/alert tuning and runtime verification pending; other criminal features deferred.

- 2026-12-02: Approved independent randomized 2–4s NPC reaction and reactor reallocation delays, implemented on criminal-gameplay. New hostile recognition gates behavioral and weapon response; repeated attacks and ongoing engagements do not restart recognition. Immediate damage, reporting, IFF identification, Standing/CSP/Security Alert and physical interdiction retained. Central requested/applied reactor profiles use non-resetting same-request deadlines; normal drive power/spool/clearance remains required. Existing main changes are merged; no shared navigation geometry changes. Unity compilation and regression verification pending.

- 2026-12-02: Corrected interstellar IFF state sentinel and synchronized module/inspection eligibility with traffic ticks; validated scanner state on completion and added explicit IFF/Standing identification diagnostics. Existing concealment, attribution and Wanted rules retained.

- 2026-12-02: Superseded earlier IFF anonymity design. Active uncompromised IFF masks apparent Standing to 0.00 for UniCom enforcement only; civilian reports, witnessing, CSP, Wanted and pursuit unaffected. Detection of active masking establishes 10 administrative CSP (Level 1) if no applicable incident, compromises mask until departure. Sensor Jammer's existing 70/20/10 first-pass and 90/10 repeat probabilities now protect both IFF and illegal cargo with one shared roll (88% overall concealment). No extra administrative CSP to existing local Wanted incident. Source implemented; runtime validation pending.

- 2026-12-02: IFF and Scan Blocker automatically operate at 2 and 3 reactor power respectively; manual toggles removed. Renamed Sensor Jammer to Scan Blocker, Salvage Module to Salvage Rig, preserving IDs. IFF discovery is not itself an offence; exposure reinstates real Standing enforcement only. Grey 500 SU comms suppression circle before Wanted and dark red eligible UniCom 250 SU visual sight circles during Wanted on Sensor. Nonviolent Level 1 ComSec apprehension/fine settlement explicitly deferred. Source verification and Unity regression testing pending.

- 2026-12-02: Red UniCom visual-recognition Sensor rings also shown during active crime suppression, alongside grey 500 SU suppression ring. Attacks on surrendered crewed ships revoke compliance and trigger escape after standard reaction delay; power-down recovery uses existing reactor reallocation delay; abandoned hulls and tractor restraints unchanged.

- 2026-12-02: Station visuals assigned by archetype rather than random ordinary-station artwork. Unity Stardock retains Station_Unicom; Pirate Haven and Bandit Outpost share Station_Outlaw_* variants. Archetype assigned before sprite creation; visual devtool restricted to eligible artwork. Existing generation distribution unchanged; outlaw spawning/services remain deferred. Unity verification pending.

- 2026-12-02: Criminal-gameplay merged into main at 45ee6b0; restored station contact shadow calls and art documentation lost in merge resolution (22a95bb). Approved Outlaws as collective term for Pirates and Bandits, both always hostile to UniCom; Pirate hostility above actual Standing -5.00, neutrality at/below threshold and Haven docking, orange Sensor color and greater persistence (details deferred). Bandits always hostile to player and to anyone outside their Bandit group; Outposts undockable, not conventional stations. Both use Station_Outlaw_* sprites; no Outlaw colonies. Havens fixed Level 3 economy, eligible for any commodity/module/ship, mutually exclusive buy/sell per commodity; no robbery, theft, telemetry hacking or banking. Design recorded only; gameplay implementation deferred.

- 2026-12-02: 100-system Pirate Haven generation restricted strictly to the Rim. Seeded unique pirate-themed station names assigned independently of placement. Havens purchase but never sell Black Market Goods; other commodity trading unchanged. Global Developer Tools rendered above HUD and managed windows. Source implementation; Unity runtime verification pending.

- 2026-12-02: Pirate Havens refuse Hail above actual Standing -5.00 with "Go away." and no session. Neutral players retain normal station Hail. Source implemented; Unity verification pending.

- 2026-12-02: Add one-second delayed station-name tooltips to Starmap symbols, including Pirate Havens; shared type symbols list matching names. Respect station filters and discovery; no selection changes. Source implemented, Unity verification pending.

- 2026-12-02: Separate Pirate Haven filters from ordinary stations on both maps; keep Starmap orange, Sensor red above -5.00/orange at or below it. Draw the player marker after all Sensor contacts. Strengthen player and NPC ship shadows without changing station shadows. Source implemented, Unity verification pending.

- 2026-12-02: Restrict skull station-type glyphs to the Starmap. Sensor Outlaw stations use the standard station glyph with relationship-dependent colours; the Pirate Haven filter legend matches. Source implemented, Unity verification pending.

- 2026-12-02: Introduce three Pirate Outfits (The Jolly Rogers, The Reavers, The Void Angels), shared Pirate faction rules, unique supplied station logos and ownership labels. All galaxy sizes target exactly three Havens, one per outfit; seeded assignment preserves existing placement restrictions. Missing eligible sites are logged. Future outfit-specific ship rosters deferred. Source implemented; Unity verification pending.

- 2026-12-02: Seeded station artwork orientation faces orbital host with ±35° variation except Unity Stardock (zero variation). Ordinary stations retain circle collision; Stardock uses a rotated rectangle and matching approach/departure/path clearance. Unity verification pending.

- 2026-12-02: Introduce system-wide protostar dust and neutron radiation atmosphere filters, two-second boundary transitions and visible rotating gamma beams. Replace radial placeholder neutron damage with 100 hull damage per beam passage, protected by active Radiation Dampener. Initial beam range/width and visual tuning provisional. Source implemented; Unity validation pending.

- 2026-12-02: Protostar tangential scrolling dust, compact/expanded Sensor interference, dense local asteroid spawning, and system-wide R-Drive exclusion for player/NPC navigation. Initial dust density/scroll speed provisional; Unity verification pending.

- 2026-12-02: Neutron haze uses diffuse radially outward travelling waves of cold hues, distinct from protostar dust. Pulsar beam visuals and timing unchanged. Gamma bursts now use normal shield-first damage, with actual shield/hull losses logged; Radiation Dampener still provides full protection. Source implemented; Unity visual and runtime verification pending.

- 2026-12-02: Added Protoplanets as the innermost orbit of protostar systems and restricted neutron-system rocky planets and moons to Class D and Class Y. Neutron-system gas giants remain Class J. See [Galaxy](Galaxy.md) and [Art Direction](ArtDirection.md).

- 2026-12-02: Protostar systems now generate Protoplanets in every planetary orbit. Protostar and neutron systems are ineligible for jump bridges, colonies, stations, Pirate Havens and UniCom Authority. Expanded Sensor dust interference is limited to the map viewport. See [Galaxy](Galaxy.md) and [Art Direction](ArtDirection.md).

- 2026-12-02: Neutron gamma beams rotate five times faster and deal one fifth of the damage per hit. The beam-edge cooldown scales with the pass interval. Visuals and exposure share the same rotation clock.

- 2026-12-02: Begin random world events with two- or three-ship Outlaw station raids. Reuse local security escalation, allow lawful player intervention, and resolve on destruction or withdrawal across the system boundary. Add a Devtools trigger with a 500 SU station proximity check. See [NPCs](NPCs.md) and [Crime and Law](CrimeAndLaw.md).

- 2026-12-02: Expanded ambient world events with heavy station raids, bridge raids, mid-system transport piracy and interstellar fleet battles. Event departures now use FTL before out-of-range despawn. Retained opening demands and distress calls, suppressed event security chatter, and removed generic NPC destruction notices.

- 2026-12-02: Transport piracy now starts encounter timing at close contact and selects an inspection standoff, chase or duel. Transport survivors use the nearest local jump bridge. Interstellar event fleets commit to combat before event-managed withdrawal. See [NPCs](NPCs.md).

- 2026-12-02: Devtools gained live world-event triggers, destroyed-wreck cleanup and player invincibility. Teleport stays active when the window closes. NPC weapon audio now muffles with distance. Interstellar battle timers start when both sides fire.

- 2026-12-02: Saving will resume the pilot where they disconnected (space, station or elsewhere), not at the last docked station. Autosave only, with no manual load; Wanted status and losses persist through closing the game. Stage 1 (pilot, universe, credits, Standing) was then authorized and implemented in source; Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-02: Removed the superseded abstract Ordnance system (attack waves, defence orbits, target lock, Ordnance and efficiency readouts, ordnance replenishment charge, ship ordnance data). DroneCombat.cs split into ShipCombat.cs and ShipDestruction.cs. Ship design radar now has four axes. Fire Control values unchanged. Owner confirmed they playtest every iteration; Devtools remains until production. See [CodeMap](CodeMap.md).

- 2026-12-03: Saving stage 2 (ship, upgrades, modules, defences, cargo, position, docking) authorized and implemented in source. Resume rules for transit, modules, tows, lifepod and destroyed ships were chosen during implementation and await owner review. Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-03: Saving Wanted status, Security Alerts and IFF exposure authorized ahead of world state, and implemented in source. Rules for unsent civilian reports, paused countdowns and renewed responders were chosen during implementation and await owner review. Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-03: Saving stage 3 (discovery, station markets, illicit cooldowns) authorized and implemented in source, completing the four planned saving stages. Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-03: Protection against silently replacing a save authorized ("warn, and keep the original untouched") and implemented in source for damaged saves, newer-format saves and saves with an unavailable ship. Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-03: Detection of galaxy generation changes authorized and implemented in source as an automatic galaxy fingerprint rather than a hand-maintained version number (implementation choice). Unity verification pending. See [Persistence](Persistence.md).

- 2026-12-03: Owner requested a readout of the current galaxy seed, with a copy control, at the top of the developer tools menu. Implemented in source; Unity verification pending.

- 2026-12-03: GitHub Issues adopted as the backlog for owner-requested work. Claude commits, one commit per issue or request, after the owner has playtested; the owner pushes.

- 2026-12-03: Compact Sensor zoom buttons ordered farthest to closest, matching the Starmap (#2). Owner playtested.

- 2026-12-03: Developer Tools grouped by purpose (#3). Owner playtested.

- 2026-12-03: PACE/ComSec announce each scan attempt on the player with a contra-scan transmission (#4). Owner playtested.

- 2026-12-03: Communications log entries are bold italic (#5). Owner playtested.

- 2026-12-03: Station markets show Black Market Goods orders only at Standing -3.0 or lower, superseding the open visibility question (#6). Owner playtested.

- 2026-12-03: Owner addendum to #6: Black Market Goods Market Leads are offered only at Pirate Havens; regular stations keep leads for other commodities, and Whispers are not gated. Owner playtested.

- 2026-12-03: Coast-and-align R-Drive departure (#11) supersedes the shields-at-0 requirement (#7) and the proposed automatic shield drop (#10, rejected). Owner chose a J key for manual R-Drive, straight ahead, and coasting for Follow as well. Playtest clarification: coasting means thrust is cut with normal velocity damping, not undamped drift. Owner playtested.

- 2026-12-03: The player's shield power must be 0 for R-Drive spool and travel, ending the earlier deferral of spool shield vulnerability. Showing the drop-shields request on Follow, with no manual R-Drive control, accepted (#7). Owner playtested.

- 2026-12-03: Planet and celestial pass (#8, #9, #12). Owner decisions: smaller bodies are physically smaller, gravity wells included, with station positions kept; ship shadows fall only on static objects (stations and jump bridges) for now, not on other ships or asteroids, narrowing the #12 text. Unity verification pending.

- 2026-12-03 (#18): R-Drive ignition requires a near stop for the player and NPCs; the spool runs during braking (owner chose this over spooling after the stop, and over NPC-only). Supersedes drift-through ignition (#11) and moving NPC spool.
- 2026-12-03 (#19): owner preferred the dust's slower parallax; the sublight starfield now scrolls at that rate instead of moving with the world, and every cell carries a cloud (was mostly empty).

- 2026-12-03 (#20, #23): site raids last 3 minutes (light) or 5 (heavy), stay within 200 SU of their site, retaliate against an attacking player and become rarer with system Authority.
- 2026-12-03 (#26): the Vanguard moves from Battlecruiser to Battleship.
- 2026-12-03: Dreadnought heavy handling restored by owner decision; a file rename had left it flying on global defaults.
- 2026-12-04 (#31): manual R-Drive moves from J to R.
- 2026-12-04 (#27-#29): distress calls added as their own interstellar event type with three hidden outcomes.
- 2026-12-04 (#32): missile and torpedo lock set to 2.5 seconds.
- 2026-12-04 (#27-#29): owner revision after review - SOS arrives 1,000 SU inside sensor range; the fuel request needs a hail, which springs the trap; surrender demands and attacks have separate responses (ComSec 10-second grace); distress call ships leave by warping out of sensor range.
- 2026-12-04 (#27-#29): second revision - the genuine transport flees while shooting and never warps out; all calls use transports; unanswered calls leave after 5 minutes out of sensor range, 20 minutes once hailed; trap hostiles are Bandits.
- 2026-12-04 (#32): player missile and torpedo lock is automatic on the selected ship while it stays in arc; cursor-hover locking removed.
- 2026-12-04 (#33): hostiles are marked with red square-corner brackets (dark red, bright red when selected), restoring an earlier direction; the red circles are removed.
- 2026-12-04: random events and random encounters are distinct. Events are spectacles needing no player action, which the player may join; encounters are tied to the player and present a specific scenario to engage in. The distress calls (#27-#29) are encounters.
- 2026-12-04 (#27, #28): a helped distress call transport waits 5 seconds before warping off.
- 2026-12-04: dedicated random encounter handler and template approved; the distress calls moved onto it with no intended change in play.
- 2026-12-04 (#29): the trap becomes a voidway robbery - hail gets no response, bandits demand a power-down, rob a compliant player and leave, and fight otherwise.

- 2026-12-04 (#35): player fire passes through unselected neutral ships. Owner playtested.
- 2026-12-04 (#36): supplied commodity and station artwork replaces the procedural icons. Owner playtested.
- 2026-12-04 (#37): muzzles firing together deal 75% of weapon damage each, superseding split damage. Owner playtested.
- 2026-12-04 (#38): 360-degree missile and torpedo launchers launch toward their target. Owner playtested.
- 2026-12-04 (#39): one red arrow per off-screen selected hostile; direction arrows are clickable. Owner playtested.
- 2026-12-04 (#40): ship wrecks keep a slow spin. Owner playtested.
- 2026-12-04 (#41): government transports fly the UniCom Herakles; the standard one leaves random traffic. Owner playtested.
- 2026-12-04 (#42): Job Board mission framework and freight delivery implemented in source. Owner decision: a failed freight job costs nothing for now (no deposit, fine or Standing change). See [Missions](Missions.md).
- 2026-12-04 (#42), owner revision after the first playtest: freight uses an unsellable abstract Cargo Shipment instead of real commodities (superseding the issue's sellable, replaceable cargo, and closing the sell-and-expire exploit); delivery is a Deliver Cargo button in a Job Board turn-in section instead of completing on docking; Abandon Job and a two-click Jettison Cargo button added. See [Missions](Missions.md).
- 2026-12-04 (#42), owner's second revision: freight pay is a shown formula (28 ₵/m³ ±10% base, 0.01 ₵/SU travel, up to 25% hazard pay by destination Authority, rare Express premium behind Standing); colony development governs shipment size; jobs name no commodity. Supersedes the issue's pay by commodity and issuing-Authority size bias. Jettison is blocked while the R-Drive is engaged, allowed while spooling or on autopilot. See [Missions](Missions.md).
- 2026-12-04 (#42), owner tuning: travel rate lowered from 0.01 to 0.002 ₵/SU; full hazard pay moved to Authority 2. The owner playtested the Job Board work and passed it.
- 2026-12-05 (#45): per-type station checkboxes under the Starmap Stations filter. See [UserInterface](UserInterface.md).
- 2026-12-05 (#46): freight mileage pay capped at 2,000 ₵ per job before premiums. See [Missions](Missions.md).
- 2026-12-05 (#47): colony development odds rebalanced by ring on a 1,000-point roll, superseding the 100-point weights. Existing seeds develop differently. See [Galaxy](Galaxy.md).
- 2026-12-05 (#48): the galaxy setup Connections slider is restored (default 90%), superseding the fixed connectivity; it is saved with the pilot (save version 6).
- 2026-12-05 (#51): R-Drive log wording revised and the spool line counts down live. See [Navigation](Navigation.md).
- 2026-12-05 (#51), owner revision: the spool line is replaced by the engaged message instead of staying in the log.
- 2026-12-05 (#45), owner revision: Bandit Outposts are to be temporary spawns and never appear on the Starmap.
- 2026-12-05 (#46), owner revision: travel pay counts only distance beyond 250,000 SU, superseding pay from the first SU.
- 2026-12-05 (#48), owner revision: jump network dead zones are kept but graded, very few in the Core and most in the Rim. See [Galaxy](Galaxy.md).
- 2026-12-05 (#48), owner decision after playtest: the Connections slider is removed again and connectivity stays at 90% with the dead-zone bridging, superseding the issue. The owner playtested and passed #45, #46, #47, #48 and #51.
- 2026-12-05 (#49): Pharmaceuticals added as the Research Outpost export. See [Economy](Economy.md).
- 2026-12-05 (#44): Procurement contracts added to the Job Board. See [Missions](Missions.md).
- 2026-12-05 (#43), owner revision: the player picks CGB Balance or Wallet in the Market or Hangar; it pays first and the other covers any shortfall, superseding a fixed wallet-first order. Pirate Havens use the Wallet only. See [Economy](Economy.md).
- 2026-12-05 (#50): Market Leads become one chance roll per station per system visit, with a Standing-scaled bribe, superseding repeatable requests and the flat 50 credit bribe for leads. See [Economy](Economy.md).
- 2026-12-05: the owner playtested and passed #44, #49 and #50; #43 asked for a payment source selector.
- 2026-12-05: the owner playtested and passed #43.
- 2026-12-05 (#55): station markets refresh on fixed five-minute boundaries, superseding refreshes triggered by whatever queried them. See [Economy](Economy.md).
- 2026-12-05 (#57): station types are rebalanced with a reserved 5% of Shipyards (first 10%, lowered after playtest) and 10% of spread-out Commercial Hubs, and fixed proportions for the rest, superseding the host-weighted draw; existing saves change type. See [Galaxy](Galaxy.md).
- 2026-12-05 (#56): the Regional and Galactic Market Receivers with a timed GMX feed supersede the Galactic Market Receiver's station-detection sweep. See [Economy](Economy.md).
- 2026-12-05 (#56): after playtest, trade-route ribbons are abandoned as unreadable with many visited systems; the receivers' own map shows exports, imports, volumes and prices only. See [UserInterface](UserInterface.md).
- 2026-12-05 (#62): scan-revealed systems follow the selected Starmap colour mode, superseding their fixed star-type colour; they stay grey in Authority mode because a scan cannot reveal authority (owner). See [Exploration](Exploration.md).
- 2026-12-05 (#60): the Starmap's default star colour mode is None (plain grey dots), superseding the Authority default of #24; the Job Board route preview follows the default. See [UserInterface](UserInterface.md).
- 2026-12-05 (#59): Starmap and Sensor selection are separate; station links outside the current system select the system, superseding selecting the remote station. See [UserInterface](UserInterface.md).
- 2026-12-05 (#59), owner revision: the Starmap column drops Current Location and Known Stations sections and the bottom autopilot button; probes show on the Sensor at any range; gate and wormhole travel clears every selection. See [UserInterface](UserInterface.md).
- 2026-12-05 (owner): a launched probe keeps flying while the ship is docked or in transit, superseding it pausing while its lifetime ran. See [Exploration](Exploration.md).
- 2026-12-05 (#66): the UniCom Herakles stops behaving as a ComSec combat ship (pursuit, scans, fighting back) and acts as a government cargo hauler that flees. See [NPCs](NPCs.md).
- 2026-12-05 (#64): probes lose redirect and selection, gain Abandon and a blinking marker, and the cooldown drops from 600 s to 10 s, superseding the redirectable, selectable probe. See [Exploration](Exploration.md).
- 2026-12-05 (#65): floating panels, a window launcher and Player Info supersede the connected bottom HUD and the full-width status bar; the owner chose that HUD panels move only in Modify HUD and that the module slots stay one panel. See [UserInterface](UserInterface.md).
- 2026-12-06 (#63, #64, #65 revision): the Probe Launcher takes one slot and moves from Hammerhead/Dreadnought/Valiant to Swift; probe marker is half size, ringless and labelled; the Starmap button opens the expanded map; close buttons are X. HUD panels are always movable and resizable by dragging, superseding the earlier Modify HUD-only choice; the player ship is centred on the screen. Holding CTRL makes the interface invisible to the cursor so weapons fire and the camera pans through it (owner).

- 2026-12-06 (#67): NPC departure rule made universal. A finished UniCom responder no longer despawns on the spot; it R-Drives away from the player like outlaw raiders. Any departing NPC despawns once out of the player's sensor range after using its drive, or 60 seconds after leaving the system confines, whichever comes first. Departing ships in deep space no longer need braking clearance to enter R-Drive. Implemented in source; not runtime-tested.
- 2026-12-06 (#68): RMB nose-aim steering now limits its turn speed to what the ship can brake from, and slows its turn at the braking rate rather than the acceleration rate, to stop overshoot. Keyboard turning unchanged. Implemented in source; not runtime-tested.

- 2026-12-06 (#69): New main menu is the first screen (MainMenu.cs): Continue (greyed out with no save), New Game, Exit; New Game shows the New Galaxy Options panel (portrait, NAME, SEED with RANDOMIZE, STARS 100/500/1000 as Small/Recommended/Large, SPAWN Sector 001/Random) and a START button beside it. Terminal-style text uses the Handjet font in #afccc4, white with square brackets on mouse-over, and for the selected STARS/SPAWN option. A BACK link returns to the title screen and the portrait has a #afccc4 outline. Footer shows the version (starts 0.0.1, to be raised after each work session: constant GameVersion in MainMenu.cs) and the copyright line. Supersedes the old SAVED PILOT prompt and GALAXY SETUP window. START is always shown (owner did not choose; revisit if wanted). Implemented in source; not runtime-tested.

- 2026-12-06 (#70): Accepting a Cherub while docked after a lifepod no longer leaves the ship invisible after undocking; recovery now always turns the hull renderer back on, and docking and undocking hide and show the hull as before. Implemented in source; not runtime-tested.
- 2026-12-06 (#72): Plain text no longer reacts to the mouse; only links and buttons do. Cause: styles built with a custom text colour kept the default hover colour. `StillText` (UiStyles.cs) makes a style look the same under the mouse. Applied so far to the Ship Log and the Job Board and Missions panels; other windows to follow once the cause is confirmed in play. Implemented in source; not runtime-tested.
- 2026-12-06 (#73, revised): hostile ships are orange while hostile but not targeting the player (raiders on a station, battles, an ambush that has not sprung) and red once they are actively aggressive: targeting the player and free to fire under their combat protocol. Combat and the indicator share one rule (NpcTargetsPlayer, TargetRings.cs), so the colour always matches who may fire on the player. See the NPC stance entry below. Implemented in source; not runtime-tested.
- 2026-12-06 (owner, REVERTED same day): ships parking visibly beside stations was tried and removed. Docking is as before: ships vanish as they enter the station (player hull hidden, NPCs removed from view while Docked). The #70 fix (hull renderer turned back on in recovery) stays.
- 2026-12-06 (#71): job boards rolled per station on docking, 15 minute expiry with a red timer, far fewer jobs, 20 m³ minimum load. See Missions.md. Implemented in source; not runtime-tested.
- 2026-12-06 (owner, APPROVED): every NPC has one of three stances toward the player. **Neutral**: indifferent. **Hostile**: may be fired on openly but is not targeting the player. **Aggressive**: targets the player in line with its combat protocol (a civilian's protocol is still to flee). Firing on any NPC makes it Aggressive. An Aggressive NPC returns to Hostile or Neutral only if it surrenders. Crime and Standing for attacking neutral ships stay separate from the stance. Hostile and Aggressive ships are marked orange and red on the flight view. Implemented as StanceOf (NpcStance.cs), which the indicators, the sensor's hostile test and combat now share; events and encounters still set their own flags underneath. Not runtime-tested.
- 2026-12-06 (owner): the orange/red marker shows the threat a ship poses now, not its stance. An Aggressive ship that flees (Escape) is shown orange, as it is no longer an immediate threat, and returns to red if it turns on the player again. The stance itself does not change. Not runtime-tested.
- 2026-12-06 (owner): the orange/red marker now follows the ship's lasting attitude to the player, not who it is shooting at this second. Once a ship has turned on the player (fired on it, or been fired on) it stays Aggressive and red, even while it picks another target, loses sight or is out of range; it goes orange only while fleeing, or after it surrenders. Implemented as a latch (AggressiveToPlayer) in StanceOf. Not runtime-tested.
- 2026-12-06 (owner): station collision tightened. Ordinary stations collide as a circle of 85% of their 512 px art (GalaxyChunkPrototype.StationHullShare; owner text said a full 512 px circle but the mockup measures about 85%, so one constant to retune). Unity Stardock collides as a rectangle equal to 1600x400 px centred on its 1774x887 px art. NPC route planning and arrival points use the same shapes (CollisionRadius). Not runtime-tested.
- 2026-12-06 (#74): ships can carry built-in modules that cannot be removed or transferred; first the Calliope's TransWarp Drive. See Ships.md.
- 2026-12-06 (#75): the Interdictor ship added (UniCom unique, Battleship role, built-in Interdictor Generator); the Dreadnought loses access to the Interdictor Generator. Stats provisional.
- 2026-12-06 (#76): Cloaking Device reworked: 1 slot, 6 power, ACTIVATE/DEACTIVATE, 50 SU decloak radius (owner revised from 20; was 25), 60 s cooldown after any shutdown. Price 300,000. Owner chose the Shimmer look, subdued and darker (the pixelation and glitch previews were removed). Activation is refused while any ship or space object is within 50 SU. Owner then asked for a nose-to-tail sweep transition that follows the hull detail (implemented in the shader). Weapons are fully disabled while cloaked (red X on the weapon panel).
- 2026-12-06 (#77): module prices revised, Mining Rig to 1 slot, Boarding Pods removed (saves quietly drop them).
- 2026-12-07 (#78): Interdictor Generator implemented as a 400 SU field that follows the ship; owner chose "on until switched off", then 5 minutes cooldown. NPC use by UniCom ships carrying it. Supersedes the 150 SU stationary field. See ShipSystems.md.
- 2026-12-07 (#79): identification scan keeps a single log line.
- 2026-12-07 (#80): modules universal except Cloak (six hulls), TransWarp (unchanged) and Interdictor Generator (built-in only). Supersedes the #63 Probe Launcher list and other class lists.
- 2026-12-07 (#81): Hangar Module page rebuilt; slots fill in order and are selected only to uninstall.
- 2026-12-07 (#82): Bulwark renamed Goshawk.
- 2026-12-07 (owner, APPROVED): ships will be defined by their definition files rather than by their images (see Ships.md); automated tests will be added. Save breakage from galaxy changes and hiding developer tools are left until shortly before release. Separating money from cargo waits for more design work: commodities and money may be abstractions of resources rather than different things.
- 2026-12-07 (#78 follow-up, owner): gravity well warning added to autopilot, cancelled spool and forced drop-out log lines for interdictor fields; the premature-cancel message is cut to its first sentence; field visual reworked.
- 2026-12-07 (owner): multiplayer is dropped as an active goal and may be revisited after release, superseding the November 2026 persistent multiplayer scope. See [Multiplayer](Multiplayer.md).
- 2026-12-07 (owner): the economy is to become a living supply chain with a deliberately imperfect NPC side, real prices and no NPC accounting. Not built. See [Economy](Economy.md).
- 2026-12-07 (#80, owner): module eligibility centralised in ship files (opt-in `specialModules`, only for Cloak and TransWarp); slot counts moved there and hull_slots.json removed; freighter and other hull rules removed, Startrotter has no TransWarp. Cloak opened to all corvettes, frigates and cruisers (Hammerhead kept); Orthos gets one built in. Supersedes the six-hull Cloak list.
- 2026-12-07 (owner, direction): jump network generation should follow colony development; cut-off systems are under-developed, with some level 3 exceptions. Not built in the game. See [Galaxy](Galaxy.md).
- 2026-12-07 (owner, APPROVED, not built): the R-Drive travels at the same speed inside and outside solar systems, around 350 SU/s, superseding the faster interstellar speed. See [Travel plan](TravelPlan.md).
- 2026-12-07 (owner): ships keep their own R-Drive speeds under the single-speed change; the contract time cap is to be raised; settled cut-off systems keep UniCom authority and local ComSec, with generic stations. Unity is to be part of the living economy; a military demand and authority collapse are under discussion. Not built. See [Travel plan](TravelPlan.md), [Galaxy](Galaxy.md) and [Economy](Economy.md).
- 2026-12-07 (owner, APPROVED, not built): Unity Station is a Commercial Hub, Shipyard and Military Station. Generic stations use Station_Generic_1.png at half the size of other stations. See [Economy](Economy.md) and [Galaxy](Galaxy.md).
- 2026-12-07 (owner): no market or job noticeboards for the living economy; NPC merchants know only the system they are in, like the player. Not built. See [Economy](Economy.md).
- 2026-12-07 (IMPLEMENTED, source): each ship is now one definition file holding stats, image name, armament and effects. Assets/Resources/ShipArmaments and ShipSpriteFx are gone, the leftover cutter_osiris files were deleted, and interdictor.json is now interdictor_unicom.json. Supersedes building ship lists from the images.
- 2026-12-07 (owner): NPC merchants remember the markets of the last 3 systems visited, besides the one they are in. Not built. See [Economy](Economy.md).
- 2026-12-08 (owner, #83, IMPLEMENTED; owner playtested and passed): map icons are image files listed in one icon settings file, with priority deciding both draw order and clicks. Hostile-but-not-attacking and fleeing ships are yellow, superseding orange (#73) in brackets and arrows; non-hostile pirates are orange. See [User interface](UserInterface.md).
- 2026-12-08 (owner, #83, IMPLEMENTED; owner playtested and passed): map planets are the default circle tinted by class, superseding the per-class planet images; each star type has its own map art, sized by the star. See [User interface](UserInterface.md).
- 2026-12-08 (owner, IMPLEMENTED; owner playtested and passed): selected objects draw above the player on maps. See [User interface](UserInterface.md).
- 2026-12-08 (owner, IMPLEMENTED; owner playtested and passed): the player's icon stays above selected objects after all, superseding the entry above; class Y planets are darker; the probe icon is larger and directional.
- 2026-12-08 (owner, IMPLEMENTED; owner playtested and passed): a selected ship, wreck, small object or wormhole is deselected when it passes out of sensor range. See [User interface](UserInterface.md).
- 2026-12-08 (IMPLEMENTED; owner tested and passed): [Travel plan](TravelPlan.md) stage 1 built on `living-economy`: one R-Drive speed everywhere, each ship using its former in-system figure; the interstellar figure is removed.
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): New Game galaxy sizes are 100, 250 and 500 with 250 the default, superseding 100, 500 and 1000. The living economy supports these three. See [Galaxy](Galaxy.md).
- 2026-12-08 (IMPLEMENTED; owner tested and passed): living economy stage 0, a developer switch and empty Economy Report. See [Economy plan](EconomyPlan.md).
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): Pirate Havens are placed in the outer half of the galaxy (more than half the radius from the centre), superseding the Rim-only and Rim/Mids rules. See [Galaxy](Galaxy.md).
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): no switch for the living economy, which is the default once built; the stage 0 switch is removed. See [Economy plan](EconomyPlan.md).
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): [Travel plan](TravelPlan.md) stage 4. Some cut-off systems are settled, with Frontier Stations using the ordinary station map icon; settlement chance, levels and market as proposed that day. See [Galaxy](Galaxy.md).
- 2026-12-08 (owner, not decided): the 100-system galaxy size will likely be removed. It stays for now.
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): every colony without a specialized station has a generic one (Colony Station, or Frontier Station when cut off), which never counts toward authority. See [Galaxy](Galaxy.md).
- 2026-12-08 (owner, APPROVED / IMPLEMENTED; owner tested and passed): blue giants are uninhabitable, and the three uninhabitable star types come in set numbers by galaxy size. See [Galaxy](Galaxy.md).
- 2026-12-08 (owner, IMPLEMENTED): jump connectivity is fixed at 70% for now, superseding 90% (#48). The slider used to choose it is removed. See [Galaxy](Galaxy.md).
- 2026-12-08 (owner, APPROVED, not built): inputs and outputs for each specialized station, random colony shortages and surpluses that can compound into procurement missions, Hubs and Unity's roles. Quantities are PROPOSED. See [Economy numbers](EconomyNumbers.md).
- 2026-12-08 (owner, IMPLEMENTED; owner tested and passed): living economy stage 1 with provisional numbers. Provisions, Pharmaceuticals and, more mildly, Fuel run short harder; food depends on planet class, Oceanic worlds most. Black Market Goods, Pirate Havens and Unity's shipyard and military are left out. See [Economy numbers](EconomyNumbers.md).
- 2026-12-08 (owner, IMPLEMENTED; owner tested and passed): commodity quantities and reference prices retuned toward the owner's real-world trade shares. The game is not live, so changes are made whole without protecting current trade or procurement pay. See [Economy numbers](EconomyNumbers.md).
- 2026-12-08 (owner, IMPLEMENTED; owner tested and passed): Shipyards and UniCom, through Unity Stardock, are large commodity sinks with provisional requirements, superseding Unity's yard using nothing in stage 1. See [Economy numbers](EconomyNumbers.md).
- 2026-12-09 (owner, PROPOSED stage 2, not built): the Freighter's hold is 1,000 m³ and its shipbuilding cost about 10,000 m³. See [Economy carriers](EconomyCarriers.md).
- 2026-12-09 (owner approved; IMPLEMENTED; owner tested and passed): economy stage 2 built as in [Economy carriers](EconomyCarriers.md), with the fleet sized at 1.75 times the routes' need (not 1.25), because 1.25 left industries starved in testing.
- 2026-12-09 (Claude, tuning on owner's report; owner tested and passed): ships fuel only from refineries and Hubs; colonies order one cycle ahead; industrial capacity raised from 110% to 130% of demand because a dip in scarce goods starved the chain.
- 2026-12-09 (owner approved; IMPLEMENTED; owner tested and passed): economy stage 3 as in [Economy saving](EconomySaving.md): the economy pauses with the game, is saved exactly inside the pilot save (version 7), and runs with the game clock. Old-save compatibility is not a concern.
- 2026-12-09 (owner approved all four proposals; IMPLEMENTED; owner tested and passed): economy stage 4 as in [Economy market](EconomyMarket.md): station orders for the seven economy goods read from real stock, prices 0.6 to 1.8 times reference, no per-visit cap, trades priced at their midpoint; Pirate Havens and Black Market Goods stay scripted; procurement deliveries join station stock.
- 2026-12-09 (owner approved all four proposals; IMPLEMENTED; owner tested and passed 2026-12-09, as later changed by the Charter decision below): economy stage 5 as in [Economy jobs](EconomyJobs.md): procurement jobs only for urgent real needs, paid at the station's buy price plus 10%; Hub Charters (300 to 1,000 m³, 5% premium, 10% deposit, Standing +2, 60 minutes); Freighter holds unchanged and Charters sized to the hold.
- 2026-12-09 (owner, after first stage 5 test): procurement and Charter goods are valued at 65% of the station's buy price before the premium, since the first build paid about double the cost of the goods.
- 2026-12-09 (owner approved; IMPLEMENTED; owner tested and passed 2026-12-09): Charters are not a player job but a label on big, repeated NPC freighter flows (3 full loads of a good between a pair within 12 cycles), told to players through Whispers, not Rumours, since pirates want them. Freight Delivery carries real goods from a station with spare stock to a nearby station with an urgent need; procurement and delivery jobs claim at most half of a buyer's need once accepted. The stage 5 Hub Charter variant was removed. See [Economy Charters](EconomyCharters.md).
- 2026-12-09 (owner approved; step 6a IMPLEMENTED; owner tested and passed 2026-12-09): economy stage 6 is built in three steps with a separate traffic director that the economy never calls into: 6a the director takes over how many journeys each system has and when they start, with no change in behaviour; 6b ships outside the player's sensor range exist only as data; 6c the economy's freighters and transports become real ships near the player, and losing one loses its goods. See [Traffic director](TrafficDirector.md).
- 2026-12-09 (owner; step 6b IMPLEMENTED; owner tested and passed 2026-12-09): ordinary traffic is drawn inside sensor range, flown but not drawn to 2x sensor range, tracked as straight-line records in systems within 100,000 SU and one bridge from the player, and not simulated beyond. Tracked ships wait a flat 5 seconds before driving. Civilians go through bridges; freighters and transports will follow the economy's shipments (6c). See [Traffic director](TrafficDirector.md).
- 2026-12-09 (owner approved; step 6c-1 IMPLEMENTED; owner tested and passed 2026-12-09): 6c is built as schedules, then real ships, then consequences. Empty returns are shown; direct star-to-star flights are allowed; delaying a ship delays its goods; freighter ship holds are tripled; military supplies to Unity are shown as UniCom Herakles transports, which leave random traffic. See [Traffic director](TrafficDirector.md).
- 2026-12-10 (owner; step 6c-2 IMPLEMENTED; owner tested and passed 2026-12-10): freighters and transports in everyday traffic are the economy's shipments, placed by the clock and following their route through bridges. See [Traffic director](TrafficDirector.md).
- 2026-12-10 (owner; step 6c-3 IMPLEMENTED; owner tested and passed 2026-12-10): cargo is tracked separately from the ship; stolen cargo with the ship kept in service should be more frequent than total loss. A loaded ship flown near the player and running late delivers only when it arrives. See [Traffic director](TrafficDirector.md).
- 2026-12-10 (owner; IMPLEMENTED; owner tested and passed 2026-12-10): background hijackings at 3% per hour; a 250 SU gravity well round every Jump Bridge; no gate waits (tried and removed): the bridge well alone slows ships; the drive safety margin is 300 SU, not added to gravity wells; ships bound for a bridge stay in drive to the edge of its well. See [Traffic director](TrafficDirector.md).
- 2026-12-10 (owner approved; IMPLEMENTED; owner tested and passed 2026-12-10): posted market prices. Prices and sale/buy status change only at the 10-minute market tick and the listed price applies to every unit; stations sell above 70% of comfortable stock and buy below 60%; changing sides takes an hour; one price level per station and good, buying at 90% of it. Rejected: prices moving during a trade, a bulk discount outside jobs, and refusing market price for goods bought there. Replaces stage 4's separate curves and midpoint pricing. The owner also wants procurement jobs to pay more than selling the same goods (figure not yet decided). See [Economy market](EconomyMarket.md).
- 2026-12-10 (owner approved; IMPLEMENTED; owner tested and passed 2026-12-10): procurement jobs pay the station's posted buying price plus 10%. Replaces the 2026-12-09 valuation at 65% of that price. See [Economy jobs](EconomyJobs.md).
- 2026-12-10 (owner, #86; IMPLEMENTED; owner tested and passed 2026-12-10): the Sensor's AUTO label is removed and the expand arrow sits in its title bar. See [User interface](UserInterface.md).
- 2026-12-10 (owner, #89; IMPLEMENTED; owner tested and passed 2026-12-10): Jump Bridges win Sensor clicks without drawing above ships. See [User interface](UserInterface.md).
- 2026-12-10 (owner, #88; IMPLEMENTED; owner tested and passed 2026-12-10): wreck cargo is looted through a Cargo Transfer window (25% of units survive destruction, the player's own wreck included) and salvage yields materials from the hull, replacing salvage-takes-cargo. See [Ship systems](ShipSystems.md).
- 2026-12-10 (owner, #87; IMPLEMENTED; owner tested and passed 2026-12-10): five ship classes renamed, including file names and internal IDs; older saves with these ships are not supported. Older entries use the old names. See [Ships](Ships.md).
- 2026-12-10 (owner, #85; planning intent, no build authorization): piracy planning rulings for the future outlaw activity build: piracy is a deliberate goods sink that manufactures threat; nothing tips a region without the player (design invariant, viewer evidence six galaxies at 400 hours); predation away from the player hooks the economy's loss pipeline, with visible raids and battles drawn from the same ships and strength; zones of influence expand and contract with base economic strength (formula open); Freeports cap at two at once; blockades named as long-term interdiction of a station, bridge or system (mechanics open); the Freeport lifespan clock is open between game time as played and real-calendar life with catch-up. See [Piracy](Piracy.md).
- 2026-12-10 (owner, #85; supersedes the 2026-12-05 Bandit Outpost rules): Bandit Outposts exist only as a mission-objective concept, a scripted destroyable strongpoint for UniCom missions and other scripted instances, with no base behaviour, economy or persistence. See [Galaxy](Galaxy.md).
- 2026-12-10 (owner, #85; supersedes Authority as fixed at generation): Authority changes during play on broad slow ticks, and consumers (hazard pay, illicit odds, Security Alerts) read the ticked value, never a live one; Authority never prices goods, and pirate damage reprices goods only through stock at the 10-minute market tick. See [Piracy](Piracy.md) and [Economy market](EconomyMarket.md).
- 2026-12-10 (owner, #85; scope clarification, not a mechanics change): the rule that Pirate Havens neither offer nor receive jobs was a scope exclusion from implementing ordinary station job boards, not standing policy; pirate jobs come with the future piracy build, and the Haven fixed Level 3 economy gives way to stock driven by loot and trade at the same time. See [Missions](Missions.md) and [Economy market](EconomyMarket.md).
- 2026-12-10 (owner, #85; planning intent, no build authorization): pirate activity manifests physically as procedural outlaw events — Raids, Attacks and, eventually, Blockades — which are the conflicts the player sees; in systems without pirate presence, raids and attacks continue at lower frequency carried out by Bandits, with trigger rates tied directly to system Authority. See [Piracy](Piracy.md).
- 2026-12-11 (owner, #85; build authorized; stage 1 IMPLEMENTED; owner tested and passed 2026-12-11): piracy is built in six playtested stages. A Freeport left alone lasts about 8 to 16 hours of play (supersedes 24 to 48 hours), UniCom strength is one force figure per pirate region, zones are measured by straight-line distance, and the earlier suggestions are agreed. See [Piracy](Piracy.md).
- 2026-12-11 (owner, #85; supersedes the 2026-12-11 rules that a Haven stays at minimum strength, that loot alone never raises a Haven, and the Freeport fade clock and open lifespan clock; planning intent, no build authorization): pirate strength drives a cycle of Incursions. Every base spawns at strength 10 and rises through background piracy; at 25 it launches an Incursion on one system in its zone — hours of widespread battles drawn from its outfit, UniCom against pirate strength shown on screen. An Incursion always ends with UniCom prevailing; the player may draw it out, never turn it. Loss costs the base 25. Havens recoup and relaunch within a day or two, two at once at 50 or more. A Freeport reduced to the minimum ceases to exist (newborns exempt), so lifespan emerges from climb and battles instead of a timer, still aiming at 8 to 16 hours of play. The tipping point sits in the baseline between Incursions, never in their outcome. Authority and its algorithm are unchanged. See [Piracy](Piracy.md).
- 2026-12-11 (owner, #85; planning intent, no build authorization): the build plan gains a seventh stage, Incursions (the strength cycle: climb to 25, launch, a battle lasting hours with strength bars, the cost of 25, Freeport death by reduction, Haven recoup and relaunch); stage 5 now states that events in a zone are drawn from the base's outfit in place of the system's own rolls; the climb, fade and spawn constants retune with that stage. See [Piracy](Piracy.md).
- 2026-12-12 (owner, #85; supersedes UniCom strength as one force figure per pirate region, the tipping point and its recovery lever, and the invariant built on them; planning intent): UniCom strength does not vary dynamically and the piracy work focuses on the pirates. Build stage 4 is withdrawn and the remaining stages keep their numbers. See [Piracy](Piracy.md).
- 2026-12-12 (owner, #85; supersedes the 2026-12-10 rule that Authority changes during play on slow ticks): Authority stays fixed as generated. The proposal that Unity's military shortages could lower it ([Economy](Economy.md)) is not being pursued. See [Piracy](Piracy.md).
- 2026-12-12 (owner, #85; supersedes zone size as a straight-line radius; IMPLEMENTED; owner tested and passed 2026-12-12): a pirate zone is much smaller and is defined by a number of systems, with the map blob drawn only to connect them. Implemented as 3 to 8 systems by strength, a figure open to tuning. See [Piracy](Piracy.md).
- 2026-12-12 (owner; IMPLEMENTED; owner tested and passed 2026-12-12): UniCom ships engage local enemies before chasing fleeing ones and must warp away and despawn properly, and attacking one outlaw turns all outlaws in the area hostile to the player. The 1,000 SU area and 600 SU raid defence ranges are implementation figures open to tuning. See [SecurityResponse](SecurityResponse.md).
- 2026-12-12 (owner; supersedes localized civilian communications suppression and the fixed 20 second first response; IMPLEMENTED; owner tested and passed 2026-12-12): a Security Delay set by Authority and Security Alert level decides how soon UniCom answers player crime and outlaw attacks. Civilian victims report at once. See [CrimeAndLaw](CrimeAndLaw.md).
- 2026-12-12 (owner; supersedes unattributed civilian destruction and delayed discovery; IMPLEMENTED; owner tested and passed 2026-12-12): an attacked civilian calls for help, so killing one is always reported and attributed. See [CrimeAndLaw](CrimeAndLaw.md).
- 2026-12-12 (owner, #85; build stage 5, IMPLEMENTED (source), not yet playtested): outlaw events are pirates inside pirate zones and Bandits elsewhere, with raid chance following base strength in a zone and Authority outside it. The chances are implementation figures open to tuning. See [Piracy](Piracy.md).
- 2026-12-12 (owner; IMPLEMENTED (source), not yet playtested): destroying a Bandit raises Standing as much as destroying a Pirate. See [CrimeAndLaw](CrimeAndLaw.md).
- 2026-12-12 (owner, #85; supersedes the stage 5 raid chances; IMPLEMENTED (source), not yet playtested): outlaw incidents are far rarer and follow Authority, from about one every half hour at Authority 1 to one a week at 8 and none from 9; pirate zones triple the rate, and Incursions (not built) will have one every 3 to 5 minutes regardless. See [Piracy](Piracy.md).
