# Galaxy
**IMPLEMENTED (source-supported):** seeded procedural galaxy, central Sector 001, Core/Mids/Rim rings. Sector 001 is a shared central circle; Core has 12 sectors, Mids 24, Rim 36. Quadrants Alpha NW, Beta NE, Gamma SE, Delta SW each contain 18 noncentral sectors. North is +Z. Quadrant boundaries follow sector boundaries. Sector 001 reports Central.

Star types: YellowG, OrangeK, RedM, RedGiant, WhiteDwarf, Neutron, Protostar, BlueGiant. Planet classes D/H/J/K/L/M/O/Y. Colony development levels 0 (none) to 5. Stars summarize planets, colonies, stations and authority (0–10).

**APPROVED:** seed reproducibility, variable noncentral content, editable/random seed and 1–999 stars; spawn at Sector 001 or near a station in random Mids/Rim system. Isolated systems preferentially Rim/Mids/Core 70/25/5, with dangerous stars prioritized; exact generator distribution VERIFY. Isolated systems should lack regular UniCom presence. UCN roaming fleets use gates only.

Sources: GalaxyChunkPrototype.cs, StellarDiscovery.cs, SensorDisplay.cs. See [Navigation](Navigation.md), [Exploration](Exploration.md).

**APPROVED (pending):** system sector/ring/quadrant determined by central star. Adjust solid visible boundaries around entire system envelopes including gates, with consistent logical jurisdiction in interstellar space. Preserve central Sector 001 special classification; its fleet assignment requires resolution. UCN roaming fleets bound to quadrants, not rings.

**IMPLEMENTED (initial source):** jurisdiction queries anchor to the nearest containing finalized system envelope; envelopes include stations and jump gates. Starmap sector/quadrant edges use a cached 256×256 sampled classification grid (approximate visual boundary). Overlapping envelopes use nearest star; runtime verification pending.

**IMPLEMENTED (source):** sampled map boundaries receive quadratic corner rounding at two-edge same-jurisdiction vertices; multi-sector junctions remain fixed. Visual-only smoothing; logical jurisdiction unchanged. Runtime verification pending.

**IMPLEMENTED (source):** supersede individual grid-corner rounding with shared contour tracing, adaptive Ramer-Douglas-Peucker simplification and bend rounding. Render Sector 001 as an exact circular contour approximation (180 segments), with adjoining borders snapped to it. Visual-only; central circle may differ from protected logical envelopes. Runtime verification pending.

**Station visuals (implemented in source):** station archetype determines its sprite before instantiation. Pirate Haven and Bandit Outpost are appended to the archetype catalogue for future development and share a deterministic outlaw artwork pool; the existing ordinary station-generation weights and colony requirements are unchanged. Unity Stardock keeps its dedicated artwork.

**IMPLEMENTED (source), 2026-12-02:** Pirate Haven placement follows ordinary colony/station and authority generation. All galaxy sizes target three Havens, one per Pirate Outfit and one per system; isolated Authority-0 systems without colonies or ordinary stations only. Eligible hosts are non-Y rocky planets or moons (including moons of gas giants), excluding neutron-star systems; protostars eligible. 100-system galaxies are Rim-only (no Mids fallback). Larger galaxies use independent seeded placement preferring Rim 80% / Mids 20% per placement, with at most one Mids Haven and fallback to the other eligible region. Each Haven receives a distinct seeded pirate-themed name from a curated pool, independent of orbital placement. Subsequent placements maximize nearest distance to existing Havens. A shortage logs actual versus target rather than violating placement rules. Havens count as stations, not colonies; station map filters and discovery rules apply, including the Show All Stellar Objects override. Orange jawless skull on Starmap; standard station glyph on Sensor, coloured by Standing. Normal civilian ports, authority sites and neutral random start exclude Outlaw stations. Unity runtime validation pending.

**IMPLEMENTED (source):** Starmap Pirate Havens have an independent symbol toggle and Show Only Pirate Havens filter; ordinary Show Only Stations excludes Haven-only systems. Both infrastructure-only toggles together include either type. Discovery and Show All Stellar Objects behavior retained; station totals include Havens.

**IMPLEMENTED (source):** Each generated Pirate Haven belongs to The Jolly Rogers, The Reavers or The Void Angels. A separately seeded shuffled outfit roster is assigned once per successful placement. All galaxy sizes target one Haven per outfit; existing isolation, host, clearance, separation and regional rules remain. If the seed cannot accommodate all three, warn with the missing outfit names rather than violate those rules.

**IMPLEMENTED (source):** Station artwork local +Y faces its orbital host with a seeded yaw variation of ±35 degrees. Unity Stardock has zero variation. Ordinary station physical collision remains a swept circle with the existing radius; Stardock uses the oriented projected rectangular artwork footprint, including after rotation. Stations lie on the XZ flight plane so exact zero-variation alignment is preserved in the camera projection.

**IMPLEMENTED (source):** Hazardous stellar environments use the nearest containing finalized system boundary. Protostar dust is visual only. Neutron systems have low-opacity blue haze and a rotating pair of opposing gamma cones extending to their system boundary. Fixed-step exposure deals 100 damage per crossing, absorbed by shields first with overflow to hull unless the Radiation Dampener is active; existing 10s stationary-bearing cadence retained. No NPC damage introduced.

**IMPLEMENTED (source):** Protostar haze disables Sensor map contacts/interaction and R-Drive throughout finalized system boundaries; asteroids are substantially denser. Normal Starmap discovery and direct viewport interaction retained.
