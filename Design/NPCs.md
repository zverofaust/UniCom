# NPCs
**IMPLEMENTED:** civilian, merchant, hauler roles; commercial, patrol, guard, orbit, fleet assignments; PACE/ComSec/Navy organizations; transit/docked/holding/jumping states. Routine transit propulsion power 2 (70% nominal). Local traffic simulation and persistence reasons CargoScan, Attack, Tracking, Contract. Combat test enemies passive/hostile, distinct from normal world traffic.

**APPROVED:** Core densest traffic, Mids intermediate, Rim sparse. PACE customs at stations/gates, cutters and small craft; ComSec mid-tier security; UCN capital fleets and escorts, roaming via gates only. Fleet types Cruiser Squadron, Battle Group, Battle Fleet; typically 3–5 escorts. Interacted NPCs persist longer; special missions may roam long routes. Criminal traffic, pursuit, bounty hunters and full security responses pending. Avoid NPC trade consuming player economy.

Sources: WorldTraffic.cs, DroneCombat.cs.

**IMPLEMENTED (source):** centralized NPC reactor profiles (12-point budget, four systems, 0–6), shared player power factors, activity-based idle/transit/patrol/docking/interception/combat allocation. NPC acceleration, cruise, drive speed/spool, shield regeneration/resistance/visuals and fire capacity/range respond to allocations. Offensive/defensive/escape profiles defined but advanced threat-driven switching and escape navigation remain pending. Fleet and docking motion retain simplified kinematics.

**IMPLEMENTED (source):** NPC conventional route and combat steering now maintain logical heading/angular velocity independent of rendered orientation, with player-derived angular inertia and Axiom-reference directional thrust scaled by propulsion power. Route movement checks swept body clearance and replans on blockage. Fleet, orbit, docking, inspection, RD and final waypoint capture retain simplified motion; full parity and avoidance remain pending.

Shared FlightRoute planning, predictive local NPC traffic avoidance, slower waypoint capture and directional thrust for inspection/undocking added. Fleet and orbital movement remain simplified; dynamic traffic avoidance is heuristic, not a collision guarantee.

Offset planetary plane simplifies physical clearance for NPCs. Fleet drive eligibility checks projected well clearance and fleet speed ramps rather than jumping immediately; undocking checks swept solid clearance; nearly straight intermediate waypoints may be skipped without stopping. Formation steering and orbital motion remain simplified.

**IMPLEMENTED (source):** three-second predictive traffic avoidance with speed reduction, lateral correction and solid-obstacle checks; player position included as a stationary avoidance contact. Conventional intermediate waypoint speeds depend on turn angle. Naval fleets use shared routes, a gradually turning formation reference, individually steered escorts and coordinated R-Drive eligibility; formation snap retained for spawning and gate arrival. Runtime validation pending.

**IMPLEMENTED (source):** player-facing combat intent assessment every two seconds, role-dependent retreat thresholds, estimated opponent class strength, local authority support, reactor profile switching, range control, withdrawal, gravity-aware escape routes and drive spool, naval assistance and collective retreat. Fleet nominal nearest-neighbour spacing 50 SU, increased for large hulls. NPC-versus-NPC combat, explicit escort target assignment and persistent safe-haven selection remain pending. Thresholds provisional; runtime validation pending.

Flight correction: combat and formation steering apply drive-exit braking to residual super-cruise velocity; routine and escape drive spools require low speed and alignment; drive acceleration ramps; escape routes terminate instead of repeatedly generating new destinations; cooldown advances in all activities. Runtime verification pending.

**IMPLEMENTED (source; supersedes stationary NPC spool):** routine NPCs, fleeing ships and naval fleets continue conventional forward travel while charging the R-Drive. Alignment, full power-adjusted spool duration, cooldown and gravity clearance remain required; predictive clearance includes remaining spool travel. Runtime verification pending.

**APPROVED (pending):** occasional PACE civilian NPC cargo inspections; contraband distribution initially 95% none, 4.9% 1–20 BMG, 0.1% 50–500 BMG, constrained by cargo capacity. Positive scans trigger shared security incidents and civilian fight/escape decisions. Wandering UCN fleets are assigned to quadrants rather than rings, but do not automatically reroute to Level 5 threats elsewhere in their quadrant. They join incidents under the same applicable local recruitment and sensor-range engagement rules as other standing UCN forces; ordinary patrol resumes when incident response ends. Strategic patrols remain gate-based; authorized APB pursuit may use interstellar R-Drive. See CrimeAndLaw.md.

**IMPLEMENTED (initial source):** quadrant-bound roaming fleet destinations and gate routes; civilian contract cargo includes capacity-limited rare contraband. NPC inspections, autonomous combat and incident responders remain pending.

**IMPLEMENTED (initial source):** PACE can select nearby civilian NPCs, approach and scan for three seconds, then establish reciprocal combat opponents on contraband detection. NPC-vs-NPC cycles use existing ordnance/interception rules with immediate logical resolution; no projectile presentation yet. Civilian retreat choice provisional. Shared incidents, dedicated responders and Wanted levels pending.

**IMPLEMENTED (source):** UniCom PACE, ComSec and Navy do not choose outright Escape. Tactical withdrawal maintains a standoff beyond opponent effective fire range, with role-dependent hull and strength thresholds and shield recovery hysteresis. Civilian and pirate escape remains available. Naval fleet members no longer collectively enter Escape. Reinforcement requests and persistent contact tracking remain pending.
