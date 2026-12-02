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
