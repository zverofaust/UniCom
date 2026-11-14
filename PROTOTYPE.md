# UniCom — Prototype 02A: Assisted Inertial Flight

The prototype starts automatically in `Assets/Scenes/SampleScene.unity`. No scene editing is required.

## Testing

1. Pull `main` in GitHub Desktop and open the Unity project.
2. Open `Assets/Scenes/SampleScene.unity` and press Play.
3. Use **W/S** for forward/reverse thrust, **Q/E** for left/right strafing, **A/D** for counterclockwise/clockwise rotation, and **Space** for emergency braking.
4. Build speed with W, release it, and observe assisted deceleration. Rotate while moving to see velocity and ship heading diverge. Strafe while rotating to test local-space thrust.
5. Three warm-colored velocity dots extend from each wingtip opposite actual velocity, not ship heading. Dot size and spacing scale with speed. Separate grey, semi-transparent wingtip contrails record the actual path traveled and fade after approximately 1.8 seconds. The HUD displays speed and rotational speed.

## Current behavior

- Acceleration-based movement, with persistent world-space velocity and a maximum speed.
- Assisted flight automatically brakes local movement axes when their thrust keys are released.
- Space applies stronger braking.
- Rotational acceleration, angular velocity and angular braking are simulated.
- All movement remains in the horizontal XZ plane; the camera follows the ship.
- Movement is kinematic, not Rigidbody-based. There is no collision response, multiplayer synchronization, or station interaction yet.

## Tuning

The `SpaceMovementPrototype` component exposes serialized acceleration, speed, braking and rotation fields. The component is created at runtime, so select **UniCom Prototype** in the Hierarchy while playing to experiment with values. Changes made during Play mode do not persist.

## Known design tradeoff

Assisted deceleration intentionally reduces momentum, unlike fully inertial flight. The system currently brakes only the local movement axis whose input is released; if you rotate while coasting, the assisted braking axes rotate with the ship. This is an initial playtest behavior rather than a finalized flight-assistance model.

## Visual reference dots

A deterministic sparse starfield of 420 small dots is scattered across the 2000 x 2000 black groundplate, in addition to the original larger navigation markers. The dots are static world-space movement references, not distant astronomical stars. They are combined into one mesh for efficient rendering.

## Movement visualization test

Accelerate, strafe, and rotate to compare the six instantaneous warm-colored velocity dots with the two historical contrails. The dots should remain aligned opposite actual travel while the contrails curve along the path taken by each wingtip. The contrails stop emitting near rest and existing segments dissipate. During Play mode, adjust the prototype component's contrail lifetime, full-speed dot spacing, and full-speed dot diameter to tune the effect.

## Thrust visual palette

Each wing has three velocity dots, from nearest to farthest: off-white/white-hot yellow, bright yellow, and fiery orange. Historical wingtip contrails are smoky grey, semi-transparent, and fade over their existing lifetime.
