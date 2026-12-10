# Exploration and intelligence
**IMPLEMENTED:** distinct known, scanned and explored system sets; entering system radius marks explored and reveals connected star names. Unknown stars use neutral symbols. Sector discovery separate. Stations and jump gates intended hidden until system visit, then charted without range limit; verify rendering and hit testing. Current discovery sets are in memory, not durable saves. Trade lead station links select destination and make system known without exploring it. Wormholes have independent discovery.

**APPROVED:** hidden interstellar wormholes, chart both ends after traversal; persistent pirate havens and hidden installations, temporary POIs (roughly 24h proposed tuning), rogue bodies, wrecks, derelicts and salvage. Spawn proximity instances; avoid simulating everything everywhere. Market information partial and potentially stale. Galactic Market Receiver and Stellar Cartography Bay are specialist equipment.

**VERIFY:** exact POI implementation, wormhole counts and save behavior. Sources: StellarDiscovery.cs, SensorDisplay.cs, StationContacts.cs. See [Economy](Economy.md).

**IMPLEMENTED / VERIFY:** NPC destruction creates recoverable sprite wrecks with dark tint, particle fires and 15-second momentum decay. Local procedural asteroid/comet contacts use supplied Bodies sprites, 10–40 SU/s drift and spin, larger bodies biased away from inner systems. Initial local cap eight, spawn attempt every eight seconds, expiry after 180 seconds outside sensor range; selection/extraction refreshes expiry. Mass bands 20/100/500 with ±25% variation. Global background population and durable persistence remain pending.

Selected known systems always show sector, ring and quadrant; scanned systems reveal stellar classification and planet count without revealing colonies, station counts or authority.

**IMPLEMENTED (source), #62:** on the Starmap, systems revealed by a scan (Cartography Bay or probe) are coloured by the selected colour mode, the same as explored systems. Owner decision: a scan cannot reveal authority, so in Authority mode they stay grey, without a question mark, until visited.

**APPROVED / IMPLEMENTED (source), owner 2026-12-05:** Cartography and probes are a choice between broad, position-only detection and focused, full exploration along a path. A probe passing inside a system's boundary explores it exactly as a visit does: all information including authority, charted stations and jump links, and coverage by market receivers. A system only within the probe's sensor range, or swept by Cartography, is scanned. A launched probe keeps flying and exploring while the ship is docked, in jump transit or in a docking manoeuvre.

Probe travels at 1500 SU/s (previously 1000), with a 6000 SU sensor radius while the probe is active (#64; the maps show only a small blinking dot labelled "Probe", no range ring). Probe generates local resource contacts on the same eight-second cadence/cap as player and charts detected resources; player-detected and surveyed resources appear on both starmap sizes while extant. Cartography detects existing resources in its sweep, not a global pre-generated resource population.

Resource spawning fix: all 17 asteroid/comet assets were imported as default textures, not sprites. Runtime creates a sprite from the texture when necessary and warns if the asset is absent.

Resource visuals halved (6/14/32.5 SU nominal size), mass unchanged. Recoverables display world selection corners. Tractor accepts asteroids/comets as well as wrecks with existing mass limits; mining uses a red sweeping extraction beam, salvage remains yellow.

Resource art now loads arbitrary sprites from Resources/Asteroids and Resources/Comets, with legacy Bodies art fallback when empty. All three size bands use Frankfurt, Pilum and Vector visual lengths with ±15% variation; both resource types can be large. Comets emit a pale blue-white particle tail opposite travel. Mass and extraction unchanged.

Canonical resource art folders are Assets/Art/CelestialBodies/Asteroids and Comets. CelestialArtCatalogBuilder discovers PNG sprites and serializes references into UniComCelestialArt for runtime/build use; legacy Resources/Bodies fallback superseded. Initial catalog includes nine asteroid and three comet sprites.

Comet and wreck particles explicitly use a shared transparent particle material and soft radial texture to avoid default magenta shader rendering. Comet emission radius scales with artwork bounds; off-white blue particles and yellow-orange-red wreck fire fade over lifetime.

Procedural resources: 80-second spawn attempts, 25,000 SU player radius (area-uniform), eight local encounters maximum, 1,000 SU or three body radii clearance from nonstellar bodies. Probe retains local sensor-radius spawning at same cadence. Unencountered procedural objects despawn outside active coverage; directly viewed/selected/interacted or probe-discovered objects retain five minutes outside coverage. Mining yield multiplied by ten; salvage unchanged. Five percent of eligible attempts produce a derelict from radial ship-type pools; derelicts reuse wreck salvage and towing. Comet emission 135 particles/s.

Supersession: probes neither spawn nor detect asteroids, comets or derelicts and do not extend their lifetime. Procedural encounter spawning and retention are player-centered only; stellar cartography remains unchanged.

Supersession: procedural small objects are sensor-only; neither probes nor Stellar Cartography detect them and they never appear on the Starmap.

Mining and salvage beams emit short-lived, warm impact sparks at the moving beam endpoint; these are cosmetic and do not affect extraction yield.

**IMPLEMENTED (source):** Protostar systems add asteroid-only spawning (up to four attempts every two seconds, 24 additional nearby asteroids within 3,500 SU, global additional cap 64). Tangential drift, existing mining and encounter persistence; no extra comets or derelicts. Physical gravity-well and body clearance still apply. Standard resource spawning remains independent. Sensor contacts and selection disabled in haze; viewport selection and Starmap unchanged.

**APPROVED / IMPLEMENTED (source), #40:** ship wrecks and derelicts keep a slow idle spin once their tumble dies down. Each wreck's idle speed varies randomly by 50% either way of the average (owner revision). Visual only; position, collision and salvage are unchanged. Rate in ModuleHud.cs.

**APPROVED / IMPLEMENTED (source), #64:** a probe cannot be redirected. The Probe Launcher button reads ABANDON while a probe is out; abandoning ends the deployment and its coverage at once. One probe at a time; the charge is spent at launch. A 10 s cooldown starts only when no probe is active (after abandoning, arriving, or losing module power), superseding the 600 s cooldown. The probe has no timer: it is spent on reaching the destination it was sent to, and the Starmap (not the Sensor) draws a faint dotted teal line from the probe to that destination while it flies. Probes are display-only blinking markers that cannot be selected on either map.
