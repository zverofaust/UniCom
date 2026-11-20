# UniCom — 2D ship sprite prototype

Branch: `feature/ship-sprites-2d` (based on `main`; does not merge the 3D Axiom experiments).

## Install the 38 original PNGs

Copy the PNGs from `Ships Final(2).zip` to **`Assets/Resources/Ships/`**. The importer `Assets/Editor/ShipSpriteImportSettings.cs` configures Sprite (Single), 16 pixels/unit, Point filtering, no mipmaps, no compression, transparency and centred pivot. Preserve the original PNG bytes and filenames.

The project deliberately does not include the PNG binaries until they are imported and committed from a local Unity checkout. Do not use `Assets/Content/Sprites/Ships` for this implementation: the runtime uses `Resources.LoadAll<Sprite>("Ships")`.

## In game

Start a galaxy. The ship is a flat SpriteRenderer on the existing XZ plane, facing local +Z with the source image's nose-up orientation. The top-left SHIP TESTING panel switches between all installed sprites. SPEED MODE is above the bottom-right NAVIGATION panel and changes between Hard Limit and Soft Limit at runtime. No scene edits are necessary.

The game still uses the existing flight, autopilot, sensors, galaxy, RD, and visual effects. Thruster emitters are prototype offsets and have not yet been customized per hull. There is no Unity runtime test/CI verification yet.

## ShipDef inheritance

`Assets/Resources/ShipDefs/defaults.json` supplies universal defaults. `types/<type>.json` overrides only specified fields. `classes/<type>_<class>.json` overrides those again. `ShipDefinition.Resolve` uses `JsonUtility.FromJsonOverwrite` so missing properties inherit; explicit zero overrides. 38 class definitions currently supply only names and inherit type/global numbers.

Numbers are **provisional test values**, not finalized balancing. The type-level masses and display lengths are initial placeholders.

### Mass and speed

Current mass = empty mass + cargo mass (the `SetCargoMass` integration point is provided; no cargo inventory is wired yet). Linear acceleration = thrust/current mass, and braking also uses thrust/current mass. Turning uses a simplified mass-and-length rotational inertia approximation.

Hard Limit clamps normal velocity to maxSpeed. Soft Limit scales thrust by `clamp01(1 - currentSpeed/maxSpeed)` and does not clamp velocity, so external forces can exceed the nominal speed. Braking and existing assisted damping remain active in both modes. RD remains a separate flight state, with optional class-specific in-system and interstellar speeds and spool times.

## Validation checklist

1. Verify all 38 sprites appear with nose pointing forward.
2. Check no sprite smoothing at close zoom.
3. Compare light Shuttle and heavy Dreadnought acceleration, braking and turning.
4. Switch Speed Mode while thrusting and while coasting.
5. Test RD engagement/disengagement, autopilot, sensor selection, jump transit.
6. Test changing ship while moving; sprite and effective mass/thrust should update.
7. Adjust type/class ShipDefs for balance; test explicit zero overrides.

No prior experimental branches were deleted.
