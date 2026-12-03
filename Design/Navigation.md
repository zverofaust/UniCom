# Navigation
**APPROVED / VERIFY current tuning:** direct WASD flight (W/S thrust, A/D rotation), Q/E lateral thrust. Holding RMB turns the hull toward the mouse cursor and switches A/D to ship-relative lateral thrust and Q/E to rotation trim; W/S remain ship-relative forward/reverse thrust. Short RMB taps clear selection instead. Stellar Units (SU) for distances and speeds. Autopilot secondary to manual control, supports free points and selected destinations, Approach/Follow, docking and gate traversal. Manual movement cancels autopilot or RD spool where applicable.

Relativistic Drive (R-Drive): nominal 5-second spool, gravity-well restrictions, automatic speed transitions between in-system and interstellar travel; actual speed, cooldown and spool depend on ship definition and reactor allocation. Do not assume historical fixed 3x/10x or 5x/25x values are universal. Gate and wormhole traversal have approach and activation effects. Players may travel freely between systems; UCN fleets gate-only.

**IMPLEMENTED (owner playtested), supersedes the shield-power prerequisite:** R-Drive departure cuts thrust while the player ship aligns and spools; normal velocity damping still applies, so it drifts and slows. Autopilot and Follow turn to the departure heading first, then spool once aligned and eligible; inside a gravity well the autopilot flies out under power first. Follow keeps its countdown synchronized with the leader. The J key starts a manual R-Drive on the current heading, and drops out of an active drive. Any flight key, Space or mouse steering aborts alignment or spool-up and returns manual control. Shield power is left to the player. NPCs are unaffected. Source: RDriveDeparture.cs.

**IMPLEMENTED:** ship-relative sensor pan offset; Center on Ship control intended; selected navigation and galactic route systems. Verify UI and runtime. Sources: SensorDisplay.cs, NavigationWindow.cs, ShipDefinition.cs, UnifiedHud.cs.

NPC conventional steering uses independent heading and velocity with directional thrust and angular acceleration/braking; see NPCs.md for remaining simplified cases.

**IMPLEMENTED (source):** shared FlightRoute bounded visibility graph for NPC routes and player autopilot; intervening gravity wells expanded to avoidance discs on drive routes, endpoint wells permit local approach/departure. Physical-only fallback, persistent player detours, predictive drive-leg clearance and lateral drift correction. Galactic gate selection and ETA remain approximate. Runtime verification pending.

**APPROVED / IMPLEMENTED (source):** offset planetary plane. Rocky planets, gas giants and moons are non-solid to flight and no longer repel ships; stars and stations remain solid. Planetary gravity wells retain their existing size and R-Drive restrictions. Planet artwork/shading/lights use lower sprite sorting order; planetary approach targets projected center. Shared route planner distinguishes solid bodies from wells.

NPC traffic avoidance predicts three seconds ahead; conventional corner speed is reduced according to heading change. Fleet formation reference follows shared gravity-aware routes with individual conventional station keeping.

**IMPLEMENTED (source):** shared R-Drive charging visuals use actual player, individual NPC and fleet spool progress. Blue-white converging particles and hull underglow intensify during charging and disappear at cancellation or ignition. Fleet charging now requires aligned, nearly stationary members and respects cooldown; existing ignition flash retained. Runtime verification pending.

**IMPLEMENTED (source):** player automatic R-Drive initiation requires route clearance before charging, including spool travel and braking reserve. Continuation and ignition revalidate the route; unsafe or misaligned ignition cancels. Automatic retries have a three-second minimum delay and require renewed clearance. Final approach remains sublight. Swept celestial well checks prevent skipping across a well in one physics step. Runtime verification pending.

Player navigation logs report gravity-well-delayed automatic departure once per retarget, and premature active R-Drive cancellation on actual or swept gravity-well entry. Ordinary planned exits retain the standard disengagement message.

**IMPLEMENTED (source; supersedes stationary NPC spool):** routine NPCs, fleeing ships and naval fleets continue conventional forward travel while charging the R-Drive. Alignment, full power-adjusted spool duration, cooldown and gravity clearance remain required; predictive clearance includes remaining spool travel. Runtime verification pending.

**IMPLEMENTED (initial source):** player Follow uses randomized trailing cone slot, lead heading and velocity, synchronized drive countdown and lead speed tracking; gravity and power restrictions remain. Docking and portal transit clear active ship interactions. Runtime verification pending.

**IMPLEMENTED (source):** Shared route planning, direct NPC segment checks, player approach and player/NPC undocking use the rotated Unity Stardock footprint. Ordinary stations retain circular collision and standard route margins. Route waypoint generation uses a conservative enclosing radius for Stardock only; segment checks use the oriented rectangle. Stardock interaction range increases only where its footprint requires extra approach clearance; ordinary station range is unchanged.

**IMPLEMENTED (source):** Stardock collision resolution preserves the exact requested world position when a movement step misses its footprint, preventing accumulated rounding drift at a standstill.

**IMPLEMENTED (source):** Protostar finalized system envelope is an R-Drive exclusion well for players and NPCs, distinct from physical gravity. Shared route clearance and NPC segment/interval checks include it; exit routing prioritizes the nearest radial edge at sublight before proceeding toward an external goal. Route planning uses ordinary fallback if radial exit is obstructed. Galactic travel ETA accounts for slower dust traversal. No change to gate/wormhole transit or physical repulsion. External galactic commands initiated inside protostar dust use the direct departure leg. Once outside, the onward leg skirts the source dust even with R-Drive powered down. The galaxy generator excludes protostar and neutron systems from the jump network.
