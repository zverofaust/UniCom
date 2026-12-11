# Code map

Where things live in `Assets/Scripts/Prototype/`. Most files are parts of one class, `SpaceMovementPrototype` (a C# partial class), so they share state.

## By topic
| Topic | Files |
|---|---|
| Startup, flight, main loop | SpaceMovementPrototype.cs |
| Main menu (Continue, New Game, Exit, New Galaxy Options, version text) | MainMenu.cs; art and font copies in Assets/Resources/MainMenu and Assets/Resources/Fonts; texture import settings in Assets/Editor/MainMenuImportSettings.cs |
| Combat | DirectionalCombat.cs (mounts, aiming, shots), ShipCombat.cs (shared state, per-frame update, NPC damage), ShipDestruction.cs (destruction, recovery, explosions), ShipDurability.cs, WeaponDefinition.cs, WeaponMagazine.cs, ShipArmament.cs, WeaponEffects.cs, WeaponAudio.cs |
| NPC ship data, UniCom fleets, scans, hail surrender, test spawns, visuals | WorldTraffic.cs |
| Ordinary traffic decisions (how many journeys per system, when the next starts, the roll for each journey, traffic ranges and straight-line flight of far ships) | TrafficDirector.cs (no Unity types; see [TrafficDirector](TrafficDirector.md)); NpcDataForm.cs (ships held as data) and CargoTraffic.cs (freighters and transports made from economy sailings), both part of the WorldTraffic class |
| NPC combat (threat reactions, escape, security pursuit, attack flying) | NpcCombat.cs, NpcStrafing.cs (combat positioning) (part of the WorldTraffic class) |
| NPC movement (routes, steering, drive, undocking, travel, bridge jumps) | NpcMovement.cs (part of the WorldTraffic class) |
| Security and crime (offences, Wanted incidents, witnesses, alerts, responders, Standing checks) | WorldSecurity.cs (part of the WorldTraffic class); responder flight is in NpcCombat.cs |
| World events (outlaw raids, piracy, fleet battles) | WorldEvents.cs (part of the WorldTraffic class); the per-tick call is in WorldTraffic.cs |
| Flight background | ScrollingSpaceBackground.cs, StarfieldDetail.cs (faint dust and nebulae), Assets/Resources/FX/WarpStarfield.shader |
| Economy and stations | MarketSimulation.cs (station orders, refresh schedule, saving them), CommodityMarket.cs (player money, trading, market screen), ShipMarket.cs, StationServices.cs, StationContacts.cs, StationDocking.cs (docking, station window, standing), MarketReceiver.cs (market receiver snapshots and saving them), MarketFeedMap.cs (their map window), Bank.cs (deposits, withdrawals, bank page), IllicitActivities.cs (robbery, theft, hacking, traffic readout) |
| Docking and transit requests | JumpBridges.cs, Wormholes.cs |
| Navigation | NavigationAutopilot.cs, GalacticAutopilot.cs, InteractionManeuvers.cs, RDriveDeparture.cs (coasting departure, manual R key) |
| Starmap (window, zoom, pan, drawing, borders, Wanted shading, map clicks) | Starmap.cs; helpers it shares with the Sensor display are in SensorDisplay.cs |
| Sensor display (window, filters, map drawing, interference, pan, map clicks) | Sensor.cs; NPC contacts on it are drawn by WorldTraffic.cs |
| Target panels (selected ship, station, body, wreck; action buttons; info column of the expanded maps) | TargetPanels.cs; wreck and probe actions are also in ModuleHud.cs |
| Ship follow, cargo window, portrait and location strip, world clicks and markers, docking window dragging, shared map drawing helpers | SensorDisplay.cs (the name is historical) |
| Hail (surrender, takings, rumours) | Hail.cs; the buttons that open it and the check that closes it are in TargetPanels.cs |
| Random encounters (handler, template, hail options) | Encounters.cs, EncounterShips.cs (shared ship behaviour); see [Encounters](Encounters.md) |
| Distress calls (stranded hauler, UniCom sting, bandit trap) | AssistanceEvents.cs (encounters, part of the WorldTraffic class) |
| Missions and Job Board (framework, freight rules, trip estimates, game hook-up, screens, route preview) | Missions.cs, FreightContracts.cs, JobRoutes.cs, MissionHost.cs, MissionPanels.cs, JobRoutePreview.cs; see [Missions](Missions.md) |
| Earnings tracker (money in and out against time played, developer report) | EarningsLedger.cs, EarningsPanel.cs; see [Economy](Economy.md) |
| Living economy | EconomySimulation.cs (rules and tuning figures, no screen code), EconomyLogistics.cs (cargo ships, Hubs, shipbuilding; part of the same class), EconomySaveState.cs (saving and restoring it), EconomyMarket.cs (station quotes, prices, trades, urgent needs and claims; the market screens and jobs read it through CommodityMarket), EconomyCharters.cs (Charters), EconomyPanel.cs (built from the galaxy, Economy Report window), EconomyExport.cs (report saved to Logs/EconomyReport.txt), tests in Assets/Editor/Tests/EconomyTests.cs; see [EconomyPlan](EconomyPlan.md) |
| Piracy | PirateEconomy.cs (base strength, Freeports, zones; rules and tuning figures, no screen code), PiracyPanel.cs (built from the galaxy, saving, its part of the Economy Report), PiracyMap.cs (zones and bases on the Starmap, learning of them), tests in Assets/Editor/Tests/PirateEconomyTests.cs; see [Piracy](Piracy.md) |
| Cargo Transfer window, wreck cargo, hull salvage yields | CargoTransfer.cs |
| Cargo hold jettison, Cargo Shipment rows, two-click confirm button | CargoJettison.cs; the hold panel itself is in SensorDisplay.cs |
| Job board rolls (how many jobs, expiry) | MissionRolls.cs; board handling in MissionHost.cs |
| NPC stance toward the player (Neutral, Hostile, Aggressive) | NpcStance.cs |
| Hostile brackets (red or yellow), player missile lock and its ring | TargetRings.cs |
| Map icons | MapIconLibrary.cs (loads and draws them), MapIcons.cs (which icon each thing uses, and its tint); settings and art in Assets/Resources/MapIcons (icons.json); import settings in Assets/Editor/MapIconImportSettings.cs |
| Shared IMGUI style helpers (text that ignores the mouse) | UiStyles.cs |
| Clicking off-screen direction arrows | DirectionArrows.cs; drawing is in SensorDisplay.cs |
| Commodity and station type icons | CommodityIcons.cs, Assets/Resources/CommodityIcons |
| Developer tools (remove for production) | Devtools.cs; freecam is still in SpaceMovementPrototype.cs. TeleportTo stays in SensorDisplay.cs because TransWarp uses it |
| Saving (autosave, resume prompt, save file) | Saving.cs (game hook-up), SavingShip.cs (ship, cargo, position), SavingLaw.cs (Wanted, alerts, IFF), SavingWorld.cs (discovery, markets, cooldowns), SavingMissions.cs (jobs and job board offers), PilotSave.cs (saved data and file storage); see [Persistence](Persistence.md) |
| HUD and windows | FloatingHud.cs (floating panels, launcher, Player Info), UnifiedHud.cs (reactor, integrity bars, ship profile; the name is historical), ModuleHud.cs, WindowManager.cs |
| Galaxy generation | GalaxyChunkPrototype.cs, StationAllocation.cs (station types and Hub spread), JumpNetworkPrototype.cs, BodySizing.cs (gas giant moon classes, planet and moon sizes) |
| Colonies and Frontier Stations in cut-off systems | FrontierSettlement.cs (part of GalaxyChunkPrototype); see [Galaxy](Galaxy.md) |
| Planet artwork | PlanetSurface.cs (materials), Assets/Shaders/PlanetSurface.cginc (spin and defocus), DiffuseSpriteShadow.cs (contact shadows and where ship shadows may fall) |
| Ships and equipment | ShipCatalogue.cs (which ships exist, from Assets/Resources/ShipDefs/classes), ShipDefinition.cs, ShipArmament.cs, ShipSpriteFx.cs, ShipFileText.cs (saving one block of a ship file), ShipUpgrades.cs, ShipModules.cs, ModuleDefinition.cs; weapon and effects editor in Assets/Editor/ShipWeaponEditor.cs |
| Automated tests (Unity: Window, General, Test Runner, EditMode) | Assets/Editor/Tests/CargoTests.cs (cargo hold and stolen goods), ShipDefinitionTests.cs (ship files: images, spelling, armament, saving), JobPayTests.cs (freight and procurement pay, delivery rules), EarningsTests.cs (earnings tracker sums), SaveTests.cs (save file protection, saved pilot, job and earnings records; not a whole-game Continue); TestAccess.cs lets tests use internal code |

## Rules for new code
- Put new features in a file named for the feature; do not grow WorldTraffic.cs or SensorDisplay.cs.
- One statement per line in new or touched code.
- Remove superseded code in the same change that replaces it.

## PROPOSED split order
Each step only moves code, changes no behaviour, and is playtested before the next.
1. SensorDisplay.cs: ~~Devtools~~ (moved 2026-12-02); ~~Hail~~ (moved 2026-12-02); ~~Starmap~~ (moved 2026-12-02); ~~Sensor~~ (moved 2026-12-02); ~~target panels~~ (moved 2026-12-02). This completes the planned SensorDisplay.cs split.
2. WorldTraffic.cs: ~~world events~~ (moved 2026-12-02); ~~security and crime~~ (moved 2026-12-02); ~~NPC combat and movement~~ (moved 2026-12-02). This completes the planned WorldTraffic.cs split.
3. StationDocking.cs: ~~bank~~ (moved 2026-12-02); ~~illicit activities~~ (moved 2026-12-02). This completes the planned StationDocking.cs split.
4. Later: turn self-contained areas (market, bank, Standing) into their own classes. This also prepares for [Persistence](Persistence.md).

A field may move with its code if it has no initializer or only a self-contained one (a literal value). Leave any initializer that reads another field: C# does not guarantee the order in which initializers in different partial files run.
