# Ships
**APPROVED:** Ship Type is broad role; Ship Class is individual named design (Frankfurt-class). Types: Shuttle, Cutter, Merchant, Transport, Freighter, Corvette, Frigate, Cruiser, Battlecruiser, Battleship. Legacy dreadnought asset prefix maps to Battleship. Shuttle versatile, Cutter system defense, Merchant balanced commerce, Transport/Freighter cargo specialists, remaining types progressively heavier military roles.

**IMPLEMENTED:** definitions resolved from global, type, ship and variant JSON files and variant rules; distinct class profiles. Frankfurt baseline, Eidelon upgrade, Valkyrie fast offensive, Takara durable slow, Argo cargo shuttle. Vanguard fast long-range battleship (#26); Valiant faster offensive battleship versus durable Dreadnought. Exact stats and roster authoritative in Assets/Resources/ShipDefs; do not infer roster from older sprite lists.

UniCom variants have enhanced characteristics; source rules authoritative. Ship Info compares effective definition to factory design; purchase compares candidate against effective current ship. Mass shown as dry/default; no planned cargo-mass gameplay. Cargo measured by volume. **APPROVED:** Improvements and Upgrades are interchangeable stat enhancements, separate from slotted specialist equipment (proposed name: Modules); future effective stat modifiers must propagate into all relevant gameplay and UI.

Sources: ShipDefinition.cs, UnifiedHud.cs, ShipMarket.cs.

**APPROVED:** permanent stat upgrades restricted to Propulsion, R-Drive, Shields, Sensors and Cargohold. Hull, Fire Control, reactor and specialist slot capacity remain inherent to class for upgrade purposes. See [ShipSystems](ShipSystems.md).

**APPROVED:** class-specific module compatibility and fixed 0–3 Module Slots; modules ship-bound, not transferable. Slot counts (`auxiliarySlots`) and special module eligibility (`specialModules`) are set in each ship's file under ShipDefs/classes. Integrated capabilities remain future work.

**APPROVED / IMPLEMENTED (source), #15:** the Odyssey is the dedicated explorer and has the fastest factory R-Drive across the roster, including UniCom variants (Orthos and Odyssey R-Drive speeds swapped). It can mount the Probe Launcher alongside the Stellar Cartography Bay; by owner decision it is also listed for the Mining Rig and Self-Repair, not TransWarp. Sensor range unchanged. Its spool time follows the fleet-wide #16 reduction, which supersedes the 5 s suggestion on #15. Values live in Assets/Resources/ShipDefs and ModuleDefs.

**APPROVED / IMPLEMENTED (source), #63:** the Probe Launcher also mounts on the Pilum, Myrmidon and Hawkmoth (and their UniCom variants), and takes a single slot (owner revision: the Hammerhead, Dreadnought and Valiant were removed, the Hawkmoth added). Compatibility list: Assets/Resources/ModuleDefs/Modules/probe.json.

**APPROVED / IMPLEMENTED (source):** module compatibility IDs corrected by owner decision: Osiris (corvette_osiris) can mount Cloak and Probe Launcher but not TransWarp; Viceroy (frigate_viceroy) can mount Cloak (Boarding Pods were removed in #77).

**APPROVED / IMPLEMENTED (source), #22:** the Hanuman matches the Providence R-Drive: freighter-baseline spool, same R-Drive speed. Values in Assets/Resources/ShipDefs.

**APPROVED / IMPLEMENTED (source), #26:** the Vanguard is a Battleship with the owner-authored heavy Railgun armament, built to complement the Dreadnought: much faster in a straight line, slightly slower turning, lower durability. 3 auxiliary slots (owner decision); it keeps the former Battlecruiser Vanguard's module compatibility and upgrade profile. Hull and shields are owner-set; other figures are initial tuning. The UniCom variant uses a copy of the armament and effects plus the standard variant buffs. The Battlecruiser Vanguard is removed; saves naming it load the Battleship.

**IMPLEMENTED (source), owner decision 2026-12-03:** the Dreadnought's authored handling, cargo, R-Drive and Fire Control values now apply (they had been left under the old `dreadnought_dreadnought` name and were not loaded); hull and shields unchanged. Module, slot and upgrade entries use `battleship_dreadnought`. The old class file is deleted (owner approved).

**APPROVED / IMPLEMENTED (source), #74:** a hull can come with built-in modules (`builtInModules` in its class JSON). They fill the first slots, work like any module, but cannot be uninstalled, sold or scrapped, add nothing to trade-in value, and do not move to another ship (a new ship always starts from its own factory list). First use: the Nebula's TransWarp Drive. TransWarp behaviour is unchanged. Saves re-add built-in modules and drop modules that no longer exist or no longer fit (ShipDefinition.NormalizeInstalledModules).

**APPROVED / IMPLEMENTED (source), #75:** the Interdictor is a unique UniCom ship (art `ship_interdictor_unicom`, ship file `interdictor_unicom`, Battleship role), built with an Interdictor Generator (3 slots, so it has no free slot). Slow and methodical, handles like a freighter; hull between Battlecruiser and Battleship averages, shields about twice the Battleship average. Armament: two twin Torpedo launchers and eight twin Gauss mounts. Armament and exact stats: Assets/Resources/ShipDefs/classes/interdictor_unicom.json (stats provisional, owner to tune). The Dreadnought can no longer mount the Interdictor Generator. The generator's behaviour is unchanged for now.

**#82:** the Bulwark is renamed Goshawk (`frigate_goshawk`); old saves are mapped across in ShipDefinition.Resolve.

**APPROVED / IMPLEMENTED (source), 2026-12-07:** a ship exists because it has a definition file, not because an image is in a folder. Each ship has one file, Assets/Resources/ShipDefs/classes/<id>.json, holding its role (`shipType`), image name (`sprite`), stats, armament (`armament`) and engine effects and contrails (`spriteFx`). A UniCom variant file names its `baseShip` and holds only what differs; the UniCom stat bonuses are still applied by code. A file whose image is missing is left out with a console warning, and so is an image with no file. Hull size still comes from the image's height. The lifepod's stats are still set in code, as are a few per-ship rules (upgrade table, Odyssey price, the government hauler, ships kept out of traffic and the shipyard).

**APPROVED / IMPLEMENTED (source), playtested and passed 2026-12-10, #87:** class renames: Imperium to Castellan, Swift to Hawkmoth, Havoc frigate to Vector, Nebula cruiser to Havoc, Calliope to Nebula. File names, sprite names and internal IDs are renamed to match. `cruiser_nebula` now means the former Calliope. No save conversion: saves holding the old IDs are not supported.
