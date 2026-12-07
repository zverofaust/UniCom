# User interface
**DEPRECATED layout (superseded by #65, see Floating HUD below):** unified flight HUD with information/log/starmap/cargo, reactor and integrity, navigation/sensor, compact combat, selected object. **IMPLEMENTED / runtime VERIFY:** Ship Info with nominal effective stats, radar axes speed/durability/FC/cargo. Green/red comparison values, lower spool/cooldown better; purchase dual radar blue current/green candidate on common scale. Mass neutral in purchase. Purchase costs/buttons below shared profile.

Expanded Sensor map north-up, player-relative pan, grid/path anchored to ship; system info and contextual selected object, indented station links. Starmap location, sector/ring/quadrant, colony/station filters, discovery, optional quadrant overlay independent of zoom. Mini quadrant labels italic. Ship Log filters N S C I W C, communications italic, trade/rumour station links select not auto-navigate. Scroll UI should not zoom camera. Verify actual layout and interactions.

**IMPLEMENTED (owner playtested):** compact Sensor and Starmap zoom buttons both run farthest (top) to closest (bottom). (#2)

**IMPLEMENTED (owner playtested):** Developer Tools are grouped under Camera & Viewing, Ship & Cleanup, Economy & Standing and Encounters. (#3)

**IMPLEMENTED (owner playtested):** PACE/ComSec send "Pilot, please submit to contra-scan." to the Communications log once per scan attempt on the player. (#4)

**IMPLEMENTED (owner playtested):** Communications log entries are bold italic. (#5)

**IMPLEMENTED (owner playtested), #42:** a Missions tab beside Log and Starmap lists accepted jobs; the station Contacts Job Board lists offers, each with its own Accept button, with a Deliver Cargo turn-in section below at a destination. Missions has two-click Abandon Job; the cargo hold has selectable rows and two-click Jettison Cargo. See [Missions](Missions.md).

**APPROVED / IMPLEMENTED (source), #52; owner playtested:** the Commerce log entry for a commodity purchase or sale names the docked station (owner: both), and the name is a link that selects it.

**APPROVED / IMPLEMENTED (source), #54; owner playtested:** the owner chose the flight camera's zoom limits and wheel step with temporary Developer Tools sliders, since removed; the values are constants in TacticalCamera.cs. Developer Tools has an **Unrestricted Camera** checkbox with much wider limits and proportional, faster zooming; unticking it brings the zoom back within the gameplay limits.

Sources: UnifiedHud.cs, SensorDisplay.cs, StellarDiscovery.cs, ShipLog.cs, ShipMarket.cs, WindowManager.cs.

**IMPLEMENTED:** weapon group panel adjacent to Sensor; compact selected object at right, ship type in first information row, six square contextual icon positions with empty insets.

**IMPLEMENTED / runtime VERIFY:** selected object width reduced to two-thirds of previous proportional width (150 px minimum); six square actions in two left-aligned rows of three, available actions packed first. Affiliation below classification/status, subsequent information shifted down.

**IMPLEMENTED / runtime VERIFY:** selected object spans full HUD height; two rows of three square actions expand to panel width with 5 px side margins and 3 px gaps, subject to vertical information-space constraint.

**IMPLEMENTED / runtime VERIFY:** three blank full-height Module HUD panels, equal widths with 6 px gaps, drawn using the same empty GUI.Box as the unselected object panel. Layout and rendering isolated in ModuleHud.cs; no module behavior yet.

**IMPLEMENTED / VERIFY:** Module panels show installed equipment in installation order, power and status; self-repair functional in source, other controls disabled pending effects. Reactor rows dynamically include installed module subsystems; Market Consumables includes probes.

Module HUD power requirements use blue filled / dark unfilled cells; targeted modules prioritize out-of-range status over insufficient power. Recoverable contacts support world and sensor selection and a selected-object distance/mass readout. Market receiver icons are grouped immediately beside visible star markers.

Module HUD descriptions removed; power cells moved up. Cargo Scanner displays scan countdown. Cartography retains expanded map after activation (the market receiver has its own map window, #56).

Active probe is always shown on the Starmap and Sensors, at any range (owner, #59). The Starmap button opens the expanded Starmap; the expanded map has an arrow (shrinks to the Starmap window) and an X (closes), and the window has an arrow (back to expanded) and an X. Close buttons are X throughout (#64/#65). Since #64 it is a display-only marker that cannot be selected: it is a half-size dot labelled "Probe" that darkens and brightens once a second; no coverage ring is drawn. Module buttons LAUNCH/ABANDON.

Hangar Modules uses three slot boxes (unavailable slots blank), selected-slot catalogue grouped Exploration/Utility/Security, compatible hulls first then ascending price, station availability retained. Multi-slot modules occupy multiple boxes in installation order; confirmation dialogs show cost, power, usage and blank preview, or irreversible removal warning.

Station UI: narrower slot buttons with per-occupied-slot uninstall; categorized selectable table (name, slots, cost), price then slot count; Undock at bottom of sidebar; Market order Commodities, Consumables, Ships, Market Leads, unavailable Ships disabled with tooltip. Shared ship profile shows hexagonal module sockets and is reused in Maintenance with full repair and consumable refill controls.

Shared hexagonal module sockets now render in Hangar Modules and ship profiles. Multi-slot equipment joins adjacent sockets with a bridge two-thirds of socket width in height, one centered name and (in Hangar) one centered Uninstall control. Clicking a connected group selects its first slot; unavailable shop sockets remain dark and inert.

Market Ships uses the same inset spreadsheet-style selectable rows as Modules, with class/type left-aligned, stock/cost right-aligned, ordered by ship tier then price then class name. Station stock and purchase confirmation rules unchanged.

Sensor Small Objects and Derelicts & Wrecks filters are enabled and independently govern recoverable contact drawing and map hit testing. Both default on; discovery and Starmap visibility are unaffected.

Devtools consolidates Free Stuff (zero transaction costs for ships, commodities, upgrades, modules, probes, repairs and replenishment) and Show All Stellar Objects (stars, wormholes, fleets, simulated NPCs, celestial bodies and recoverables on Starmap; recoverables bypass sensor range in debug mode). No new global population is generated by visibility toggle.

Show All Stellar Objects reveals explored-style stars, wormholes, UCN fleet markers and galaxy-wide grey station-type icons adjacent to stars. No individual NPC or celestial body position overlay. Procedural small objects bypass detection range on the Sensor map only, subject to map viewport and filters.

Selected Object context buttons use cached transparent 128px procedural glyphs matching the approved cyan icon concepts (Approach/Autopilot, Follow, Stop, Hail, Dock, Jump, Traverse, Scan). Scan glyph is available for future contextual scan actions; no module behavior changes.

Supersession: context buttons use the approved imported PNG artwork directly from Resources/UI/ContextIcons as full button surfaces. Procedural glyph generation removed; hover/pressed tint and tooltips retained.

Context hover uses the new Input System. Sensor glyphs have black outlines; stations render and hit-test ahead of overlapping contacts. Compact ship identification scan is a provisional instant standard-sensor action within sensor range, distinct from cargo scanning; scanned ships reveal live operational details until retired.

Identification scans now take two seconds, with one white beam sweep across the target; information unlocks on successful completion. Scans abort on docking, destruction, R-Drive/jump transit or loss of target/range.

Standard identification scan beam is thinner and more translucent than the cargo scanner beam.

Identification scan range is 100 SU.

A locked but deselected ship retains dim red world-view targeting corners; selecting it again restores bright red corners. Unlocking or losing the lock removes the persistent indicator.

**IMPLEMENTED (source):** Starmap filters now include Stations, UCN Standing Fleets, Show Only Colonized Stars, Show Only Stations and Smooth Borders (default on). Raw mode draws cached original sampling edges including central sector; wormhole visibility respects filter even in reveal-all mode. Station icons show explored systems or reveal-all and respect the station toggle, including market receiver markers. Fleet markers remain debug-reveal gated. Unknown star question marks have a faint outline. Runtime verification pending.

**IMPLEMENTED / runtime VERIFY:** Wanted Level centered immediately above the bottom row of HUD panels (#65), with smaller italic pursuit status above it. Engagement status uses assigned authority ships within effective fire range (UCN takes precedence over ComSec and PACE); otherwise pursuing, searching, contact lost or outside jurisdiction. Alert level remains visible until expiry.

**IMPLEMENTED / runtime VERIFY:** jurisdiction-only Wanted HUD with contact-held countdown; Starmap Wanted Level filter, red system ring and translucent sampled sector/quadrant mask, selected affected system alert and timer. Mask uses raw jurisdiction samples, independent of smooth border setting. Current incident model supports one outstanding player alert.

**IMPLEMENTED (source, runtime VERIFY); the full-width bar and its pilot fields are superseded by #65 (Floating HUD below):** Fixed full-width player status bar at the top of the screen. Four-row portrait (76–96 pixels) flush to top left, chosen pilot name, Age (elapsed simulation time DD:HH:MM), Standing, CGB Balance (₵) and Wanted status arranged horizontally. Galaxy Setup includes an editable plain-text Name field (14 characters including spaces) and Random button generating conventional first/last names, monikers and wasteland-style epithets. A random name is prefilled and used as fallback if left blank; the chosen identity appears in the pilot readout. All readouts use inline label/value pairs; the bar is 19–24 pixels high. Central double-height Location block (38–48 pixels) displays system and Authority above sector, rim and quadrant. Devtools remains at top right. Expanded maps, floating windows and flight viewport account for the bar. Cargo HUD displays shipboard credits. CGB Bank page at Commercial Hubs and Unity Stardock supports deposits and withdrawals. The bank page has a two-column account balance table and independent Deposit and Withdrawal panels with amount entry, synchronized slider, Max and right-aligned Complete Transaction controls. For development, Unity Stardock remains a Terminus Station but overrides station-type and colony-level service requirements, including all module availability; player-specific eligibility and Standing requirements are unchanged.

**IMPLEMENTED (source; runtime verification pending):** flight viewport edge chevrons point toward the selected off-screen contact (white), including selected navigation bodies, ships and recoverables, and sensor-range hostile ships (red, using the Sensor hostility classification). A selected hostile shows both colors. Markers follow the actual camera projection, move inward around floating HUD elements, and leave the central status banner clear. LMB selects/replaces contacts; empty LMB clicks preserve selection in flight, Sensor and Starmap, including double-click waypoint assignment. A short RMB tap on the world or a map clears the current selection only. Holding RMB for 0.18 seconds or moving it 8 pixels activates the existing mouse-steering controls in the flight viewport without clearing selection. These thresholds are provisional.

**IMPLEMENTED (source; runtime verification pending):** both compact and expanded Sensor displays are permanently north-up; the heading-up toggle and its click exclusion are removed. The Celestial Bodies filter section includes Gravity Wells, enabled by default and restored by Reset Filters. Translucent amber well discs and boundaries use the same physical radii as R-Drive restrictions (three times celestial body radius; excludes stations, jump bridges and wormholes; active Interdictor well radius 150 SU). Well visibility is independent of celestial icon filters, and drawing is clipped to the Sensor viewport. Navigation, collision and interdiction rules are unchanged.

**IMPLEMENTED (source; runtime verification pending):** Global Developer Tools and its player ship selector draw after the ordinary HUD and all managed windows, preserving existing top-priority pointer routing. Modal recovery and funds dialogs retain their separate rendering paths.

**IMPLEMENTED (source; runtime verification pending):** Compact and expanded Starmap station symbols display a name tooltip after one continuous second of hover (unscaled time). Shared system/archetype symbols list all matching station names. Leaving the icon, changing target, hiding the map/filter, dragging or clicking resets the delay. Existing discovery restrictions remain; market receiver type-only signals do not expose undiscovered names. Developer Tools remains above tooltips.

**IMPLEMENTED (source; runtime verification pending):** Pirate Havens have separate Starmap and Sensor category filters. Starmap skulls remain orange and denote the station archetype; Sensor Havens use the standard station glyph, red above actual Standing -5.00 and orange at or below it, using the same docking relation. Future non-test pirate NPC contacts use the same relation in Sensor classification; combat-test behavior is unchanged. Player ship glyph draws last among all Sensor objects.

**IMPLEMENTED (source; Unity verification pending):** Devtools can trigger live light or heavy Outlaw raids at the nearest eligible station or bridge within 500 SU, the interstellar battle in nearby open space, and transport piracy. These use normal world-event departure and cleanup. Wreck Cleanup removes destroyed ship wrecks across the galaxy. Invincible toggles damage immunity on the player ship. Teleport remains active when the window closes.

**APPROVED / IMPLEMENTED (source), #60, supersedes the Authority default of #24:** a STAR SYSTEM COLOR filter section offers None, Authority and Type, one at a time. None, the default and what Reset Filters restores, draws every system as the same light grey dot; unexplored ones keep their question mark, which has a thin black outline. Each station type in the filter list, and Pirate Havens, shows its map icon. The mode is not saved, like the other Starmap filters. The red Wanted system ring sits just outside the star marker (#24).

**APPROVED / IMPLEMENTED (source), #21:** the legacy Spawn a Battle devtool and its separate two-team combat rules are removed. Trigger Battle (live world event) remains.

**APPROVED / IMPLEMENTED (source), #30:** muzzle flashes, projectiles, beams and engine exhaust draw above ship sprites; contrails and missile smoke are unchanged.

**APPROVED / IMPLEMENTED (source), #34:** with Devtool Teleport on, double-clicking a ship, wreck or body (viewport or Sensor) teleports beside it.

**APPROVED / IMPLEMENTED (source), #33:** ships classed hostile by the Sensor, within sensor range, get the selection square-corner brackets in the flight viewport: dark red when unselected, bright red (instead of white) when selected.

**APPROVED / IMPLEMENTED (source), #39, supersedes "A selected hostile shows both colors":** an off-screen selected hostile shows only its red arrow. Owner revision: hostile arrows use the corner bracket colours, dark red when unselected and bright red when selected (at any range). Clicking a direction arrow selects what it points to and does not click through to the world. Code in DirectionArrows.cs.

**APPROVED / IMPLEMENTED (source), #36, supersedes the procedural commodity and station type icons:** the market, cargo, station contact and Starmap icons use the artwork in Assets/Resources/CommodityIcons. Station types tied to a commodity share its icon; Shipyard, Research Outpost, Commercial Hub and Terminus (UniCom) have their own; Pirate Havens and Bandit Outposts use the pirate icon in orange. Code in CommodityIcons.cs.

**APPROVED / IMPLEMENTED (source), #45; owner playtested:** the Starmap's Stations filter has an indented checkbox for each station type, all ticked by default. With Stations on, only ticked types show (symbols and market-sweep signals); with it off, none show and the list is greyed, keeping its ticks. Reset Filters ticks all. Owner revision: Bandit Outposts are not in the list and never show on the Starmap. Implementation choices, awaiting owner review: Pirate Havens keep their separate checkbox and are not in the list; like the other filters, the ticks are not saved. Code in StellarDiscovery.cs.

## Market receiver map (#56)
**APPROVED / IMPLEMENTED (source); owner playtested and passed 2026-12-05.** The receivers have their own map window, opened with OPEN MAP on the module panel; the Starmap is unchanged. It is a window over flight, the size and place of the map inside the expanded Starmap, filled by the map (owner, 2026-12-05). It closes with X or Escape. The Galactic map frames the whole galaxy; the Regional map shows only its range, centred where the ship was at the last receipt, with tighter wheel zoom and panning. Charted jump links and known stars are drawn: grey dots, with a question mark if known but not visited. Over the map: square commodity icon buttons (name on hover) and the chosen commodity's name top left, close top right, the receipt timers bottom left in italic red. Systems with anything in the snapshot, whichever commodity is chosen, have a faint teal halo. The Regional range is a broken blue circle. One lawful commodity is shown at a time, beside each system's dot, mirroring the market (owner, 2026-12-05, superseding diamond and ring markers): exports on the left, where the player buys, and imports on the right, where the player sells. Each side has a small grey bar filling by the system's total volume, on a fixed scale in proportional steps, and outside it the best price (cheapest export, dearest import). Bars and prices share one red-yellow-green gradient (owner, 2026-12-05): a fuller bar is greener; a price is yellow at the reference price and greener the better it is for the player. Hovering lists station, volume and price. No trade routes are drawn. Code in MarketFeedMap.cs.

**IMPLEMENTED (source), #61:** map lines are drawn as batched strips (one per segment) instead of one draw per pixel, station symbols are grouped once every few seconds instead of on every screen event, and Starmap contents are only worked out when the screen is drawn. The cause was found by reading the code, not by profiling. Code in Starmap.cs and ModuleHud.cs.

**APPROVED / IMPLEMENTED (source), #59:** the Starmap and the Sensor have separate selections. The Starmap selects star systems and wormholes (the probe was removed from selection by #64), shown only in its own Selected Object column, with Autopilot (Traverse for a wormhole) and, for visited systems, station names itemized and indented under the STATIONS line. In the system the ship is in, a listed station can be clicked to select it for the Sensor; remote ones cannot. The column holds only a small Current Location button, which selects the ship's system (nothing in interstellar space) and returns the view to the ship at the same zoom, and the Selected Object section. There is no autopilot button below the map. Going through a jump gate or wormhole clears every selection on both maps. The HUD Selected Object panel belongs to the Sensor and flight view. Collapsing the expanded Starmap by any route clears the Starmap selection only; right-clicking a map clears that map's selection. A station link in the current system selects the station for the Sensor; elsewhere it selects the system and opens the expanded Starmap centred on it, except on Job Board offers. This supersedes selecting remote stations from links. Code in Starmap.cs and TargetPanels.cs.

**APPROVED / IMPLEMENTED (source), #58:** both Starmap sizes draw a faint grey dotted line from the ship to the Starmap selection. The green autopilot route is drawn over it, and grey dots lying on the route are left out.

**APPROVED / IMPLEMENTED (source), owner 2026-12-05 with #59:** Starmap systems are drawn with starmap_dot tinted by the star colour mode, probes with a slightly larger teal one on both maps, and wormholes with the Wormhole art on both maps (copies in Assets/Resources/MapIcons). The expanded Sensor map and expanded Starmap have the space background faintly behind them, at a fixed size that map zoom does not change; the small displays do not.

## Floating HUD (#65)
**APPROVED / IMPLEMENTED (source), #65:** the connected bottom HUD is replaced by independent panels: Log, Reactor, Shields / Hull, Sensor, Selected Object, Weapons and Modules (one panel holding the three module slots, owner 2026-12-05). Their default positions copy the old bottom row. There is no Modify HUD button (owner revision): every panel, the location strip and the launcher can be moved at any time by pressing and dragging any part of them that is not a control, and resizable panels resize from a grip in the bottom-right corner of a reserved border strip; the strip and launcher move but do not resize. The launcher is a 2 x 8 grid of inset slots with S (Starmap), J (Missions), C (Cargo) and I (Ship Info); these are mouse buttons, not hotkeys. Windows opened from it, and Player Info, move by their title bar and resize from the bottom-right corner at any time, and close with an X at the top right. Clicking the pilot portrait opens Player Info (portrait at 150%, name, age, Standing, CGB Balance, Wanted), also while docked or on an expanded map. The top bar is gone: portrait, location strip (Location, Authority, Security Alert, Sector, Rim, Quadrant) and the Devtools button remain. Layout is saved on this computer; which windows are open is not. Holding CTRL in flight gives weapon aiming priority: the cursor ignores every HUD panel and window, so CTRL + left click fires (if eligible) instead of clicking the interface, and edge-of-screen camera panning also works over panels. The expanded Starmap has the X at the far right with the shrink arrow to its left; on the window the arrow sits beside the X in the title row. The player ship is centred on the whole screen; panels float over the view and no longer shift it. Code in FloatingHud.cs and WindowManager.cs.

**#79:** an identification scan's "initiated" log line is replaced by its result (complete or interrupted). **#81:** the Hangar Module page is described in [ShipSystems](ShipSystems.md).
