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
