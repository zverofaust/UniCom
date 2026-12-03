> **Historical (early flight prototype).** Current design and code layout: [Design/README.md](Design/README.md).

# UniCom — Prototype 02A: Assisted Inertial Flight

The prototype starts automatically in `Assets/Scenes/SampleScene.unity`. No scene editing is required.

## Testing

1. Pull `main` in GitHub Desktop and open the Unity project.
2. Open `Assets/Scenes/SampleScene.unity` and press Play.
3. Use **W/S** for forward/reverse thrust, **Q/E** for left/right strafing, **A/D** for counterclockwise/clockwise rotation, and **Space** for emergency braking.
4. Build speed with W, release it, and observe assisted deceleration. Rotate while moving to see velocity and ship heading diverge. Strafe while rotating to test local-space thrust.
5. Three-tone tapered engine flames indicate active thrust rather than velocity: one large rear main engine, smaller port/starboard strafing jets, and one forward reverse jet. Grey wingtip contrails still record actual movement and fade after approximately 1.8 seconds. The HUD displays speed and rotational speed.

## Current behavior

- Acceleration-based movement, with persistent world-space velocity and a maximum speed.
- Assisted flight automatically brakes local movement axes when thrust is released **or** when applied thrust opposes motion on that axis. Opposing thrust and assisted braking combine; once motion reverses, braking disengages on that axis so the ship accelerates normally.
- Space applies stronger braking.
- Rotational acceleration, angular velocity and angular braking are simulated.
- All movement remains in the horizontal XZ plane; the camera follows the ship.
- Movement is kinematic, not Rigidbody-based. There is no collision response, multiplayer synchronization, or station interaction yet.

## Tuning

The `SpaceMovementPrototype` component exposes serialized acceleration, speed, braking and rotation fields. The component is created at runtime, so select **UniCom Prototype** in the Hierarchy while playing to experiment with values. Changes made during Play mode do not persist.

## Known design tradeoff

Assisted deceleration intentionally reduces momentum, unlike fully inertial flight. The system brakes a local movement axis when input is released or counter-thrust opposes existing velocity; braking disengages once thrust aligns with motion. If you rotate while coasting, the assisted braking axes rotate with the ship. This is an initial playtest behavior rather than a finalized flight-assistance model.

## Visual reference dots

A deterministic sparse starfield of 420 small dots is scattered across the 2000 x 2000 black groundplate, in addition to the original larger navigation markers. The dots are static world-space movement references, not distant astronomical stars. They are combined into one mesh for efficient rendering.

## Movement visualization test

Use W to test the rear main flame, S to test the nose reverse flame, and Q/E to test the port/starboard jets. Flames indicate active thrust only, while the two smoky contrails trace the actual wingtip paths and dissipate near rest. In Play mode, adjust main flame length, auxiliary flame length, and contrail lifetime in the Inspector.

## Thrust visual palette

Each thrust emitter uses a single layered flame mesh with orange outer silhouette, yellow inner layer, and off-white core. The rear main engine is larger than the side and nose maneuvering jets. Forward acceleration is 22 units/s²; reverse and lateral acceleration are each 11 units/s² (50%). Rotational acceleration remains 260 degrees/s² and is independent of translational thrust. The shared translational speed cap remains 45 units/s.

## Counter-thrust verification

Accelerate with W, then compare stopping distance when releasing W versus pressing S. Reversing thrust should stop the ship noticeably faster (initially about 21 versus 10 units/s²). Once the ship starts moving backward, S should accelerate it normally. Repeat with Q/E strafing. Space remains a separate emergency brake.

## Camera, fire arcs, and sensors

Mouse wheel adjusts the orthographic camera between sizes 25 and 75 (default 45, five units per scroll step). Four ship-relative, 90-degree fire sectors (front, right, rear, left) are marked by faint diagonal lines and three concentric rings. By default the sectors have no fill, leaving only the diagonal boundaries and concentric rings. Moving the cursor over a sector adds a very faint 2.5%-opacity fill; these are visual targeting guides only, with no weapons implemented. The bottom-right local sensor window is north-up and centered on the player, displaying a 200-world-unit nominal range, a radar grid, and zero contacts. Navigation markers and background stars are not sensor targets; object detection and contact rendering remain future work.

Test by scrolling to both zoom limits, rotating with A/D while hovering in different firing arcs, and confirming that the sensor display remains anchored to the lower-right screen corner.

## Prototype 03 — deterministic galactic chunk

The former monolithic flight prototype is separated into partial-class source files: SpaceMovementPrototype.cs (bootstrap and assisted-flight physics), ShipVisuals.cs (ship and exhaust), TacticalCamera.cs (zoom and fire arcs), and SensorDisplay.cs (navigation HUD). GalaxyChunkPrototype.cs independently owns deterministic world generation, celestial body metadata, and simplified 2D swept-circle collision. The partial files currently share one MonoBehaviour instance; converting them into independent components is a later architectural step.

Ten fixed star systems are generated from a seeded RNG, with 2–5 planets per system (rocky bodies inside, gas giants outside), 0–2 moons per gas giant, and a station attempted in each of three systems (30%). Stars have diameter 1,064 world units, gas giants 532, rocky planets and moons 266, and stations 56. The largest viewport at 16:9 and orthographic size 75 is approximately 267 units wide. All bodies are flat-colored circular meshes with circle-based movement collision; orbits are static and not simulated. The world plate is 36,000 units across. Generation currently uses deterministic locations rather than persistent save data.

The navigation panel has Sensors and Starmap tabs. Sensors is player-centered, north-up, and shows actual nearby generated contacts within 1,500 units. Starmap is fixed to the 30,000-unit chunk and displays only the ten stars and the player's position. There is no fast travel, warp, docking, or clickable starmap navigation yet.

**Test:** Pull main, enter Play, switch between Sensors and Starmap, verify ten star markers and moving player marker, fly toward a large nearby body to test the collision boundary, and inspect the Console for errors. At 45 units/s, interstellar travel is deliberately impractical without a future long-range travel system.

## Prototype 03B — home system, sensor scale, and relativistic drive

Sector 001 is a fixed UniCom home system at (0,0), with three rocky planets and two outer gas giants. The second rocky planet is blue and has a nearby station; the first gas giant has a moon with a station. The player spawns at the outskirts of Sector 001. Ten additional seeded systems occupy an outer ring; exactly 4–6 of those ten are selected to receive one station each, subject to finding a collision-free position. Total: 11 stars, including the home star. Each generated star has 2–5 planets, with 0–2 moons per gas giant. Orbital paths are static reference rings, not simulated orbital motion.

Sensors now draws discs with radii scaled from each body's world radius and uses the body's actual color. It draws parent-child orbital rings for planets and moons. Three small squares in the sensor viewport select ranges 750 / 1,500 / 3,000 units (middle is the default). The Starmap shows all eleven stars and the player's position, with a fixed galaxy-wide frame.

The Relativistic Drive button appears beneath the flight HUD. Click to begin a 3-second countdown, then travel along the ship's nose at 3x conventional max speed inside a 4,600-unit radius of any star, or 10x outside. Drive speed ramps up and changes tier as the ship crosses the system boundary. Click again or press Space to abort. Collision with a celestial body automatically disengages the drive; conventional velocity is reset on exit. The drive is a gameplay placeholder, not a physical relativistic simulation. While active, normal translational controls are overridden, but A/D can steer. The 3x and 10x multipliers are provisional.

**Test:** Verify Sector 001's blue planet and both stations, switch all three sensor ranges, compare the edge of a large body on sensors with its visible boundary, inspect orbital rings, confirm eleven stars on the Starmap, and test the 3-2-1 drive countdown, system/deep-space speed change, manual abort and collision abort. Unity compilation and playtesting have not been performed by the assistant.

## Prototype 03C — expanded spatial scale

Sector 001 remains fixed at (0,0), but all planetary and moon orbital radii are now five times their previous values; celestial body diameters are unchanged. The home spawn has moved to approximately (21,500,0). The solar-system drive boundary is 23,000 world units from each star. The procedural galaxy now has 20 additional stars (21 total), seeded and sampled from a broad square rather than a ring, with minimum star-center separation of 46,000 units to keep orbital bands apart. The chunk bounds and background have expanded to 330,000 world units across. Exactly 8–12 of the 20 generated systems are selected for stations, subject to valid placement. Relativistic steering uses 8% of normal angular acceleration and maximum turn speed; ordinary flight steering is unchanged.

Test the new Starmap distribution and 21-star count, verify large separations between orbit bands, and compare steering in conventional and engaged drive modes. The sensor zoom tiers remain 750/1500/3000 world units; at the new scale most stellar orbit rings will be outside the local sensor viewport until a future system-map zoom is introduced.

## Prototype 03D — charted contacts and map navigation

Stars, rocky planets, gas giants and moons are always charted on the local Sensors view when their geometry intersects its viewport, regardless of contact range; stations still require sensor-range detection. Stations are flat grey. Relativistic Drive maximum speed is 5x conventional within solar systems and 25x in deep space.

Single-click a body on Sensors or a star on Starmap to select it (cyan perimeter ring). Double-click the same map marker to engage autopilot. Autopilot steers toward the selected body's position, respecting the existing angular acceleration and turning limits. In conventional flight it applies forward thrust and reverse/braking based on estimated stopping distance, aiming to stop outside the body's collision perimeter. When Relativistic Drive is active it only steers, and never automatically engages/disengages the drive; a manual drive toggle remains necessary. Any manual W/A/S/D/Q/E/Space input cancels autopilot. The navigation system is an early flight-control test, not pathfinding around intervening bodies or an optimized docking approach.

Test: select/double-click a planet on Sensors, a star on Starmap, watch the cyan selection ring and autopilot HUD; verify manual overrides and drive steering. For long-range autopilot, manually engage Relativistic Drive and disengage it near the destination. Collision can still abort the drive. Unity Editor compilation and playtesting are pending.

## Prototype 03E — star naming and navigation UI

The 20 generated star centers are scattered over a square 1.5x wider in each dimension, with minimum star-to-star spacing increased from 46,000 to 69,000 units. Sector 001 remains at the origin, and the orbital radii of planets and moons are unchanged. The chunk and starfield now span 495,000 units. The deterministic seed generates unique fictional star names; planet names append Roman numerals in orbital order (e.g. UniCom III), and moons append lowercase letters starting at -b (e.g. UniCom IV-b). Sector IDs remain encoded by SystemIndex; star names are separate display labels. This is a custom in-game convention, not an official IAU designation.

On Starmap, double-clicking empty map space clears selection and disengages autopilot. The Relativistic Drive button sits above NAVIGATION, with autopilot state and destination underneath. A wider OBJECT INFORMATION panel to the left of NAVIGATION shows the selected object's complete name and coarse classification. Test on the Unity Editor's target 1760x990 viewport, including longer generated names and the home-system labels.

## Prototype 03F — drive spool, gravity wells and routed autopilot

Relativistic Drive now requires near-zero linear and angular velocity before it can spool. Spool time is five seconds; any W/A/S/D/Q/E/Space input cancels it, as does moving or entering a gravity well. Autopilot thrust is held during spool so the ship remains stationary. Every star, planet and moon has a gravity-well exclusion radius equal to three times its physical radius (1.5 diameters measured from center). The drive cannot start inside this zone and disengages when entering one. Conventional flight receives a mild inward-velocity damping and outward push near planets/moons (radius + 95 units) and a wider push near stars (radius + 650 units).

Selected object and autopilot destination are independent: single click updates selection only; double click sets or changes autopilot destination. The selected-object panel is now bottom aligned, left of NAVIGATION. A rudimentary visibility-graph route planner samples waypoints around nearby celestial discs and finds a short collision-avoiding path; the Sensors and Starmap show this route as faint green dashed marks. Routes are refreshed every two seconds and stop if no safe path is found. This is preliminary 2D obstacle routing, not optimal orbital navigation, and does not model moving objects, other ships, or relativistic braking.

Test drive spool at rest, during active thrust, while rotating, and within gravity wells; test single-click selection without redirecting autopilot; test multi-body route planning, map route visibility, and arrival behavior. Unity compilation and in-game validation remain pending.

## Prototype 03G — automatic drive departure and free-coordinate navigation

Engaging Relativistic Drive now starts a five-second spool request even if the ship is moving. During preparation the ship brakes under emergency-braking acceleration; the countdown runs only when speed is below 0.25 units/s, angular speed below 1 degree/s, and (if autopilot is active) the ship is aligned with its current route. Rotation input does not cancel preparation; manual forward/reverse/strafe or Space does. Gravity wells still prohibit drive engagement. Autopilot may turn the ship during spool, and when already at relativistic speed it course-corrects under the reduced drive turn rate.

Double-clicking empty Sensors or Starmap space now sets a coordinate waypoint and engages autopilot. Single-clicking a celestial object selects it without changing the current route; double-clicking a body navigates to it. The new AUTOPILOT button toggles route following, and Auto-Speed optionally requests Relativistic Drive when the destination is farther away than one third of the selected sensor range. Auto-Speed never bypasses gravity wells or spool requirements. The route planner remains rudimentary and must be playtested, especially at relativistic speed.
