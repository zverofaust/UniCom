using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    /// <summary>Self-contained first playable movement test. Loads into the template scene without manual setup.</summary>
    public sealed partial class SpaceMovementPrototype : MonoBehaviour
    {
        [Header("Translation (thrust / current mass)")]
        [SerializeField, Min(0.1f)] private float currentShipMass = 50f;
        private ShipDefinition activeShipDefinition;
        public void ConfigureShip(ShipDefinition definition)
        {
            activeShipDefinition = definition;
            ApplyShipDefinition(definition);
        }
        public void SetCargoMass(float mass)
        {
            if (activeShipDefinition == null) return;
            activeShipDefinition.cargoMass = Mathf.Max(0f, mass);
            ApplyShipDefinition(activeShipDefinition);
        }
        public float ShipSpeed => velocity.magnitude;
        public float ShipMass => currentShipMass;
        private void ApplyShipDefinition(ShipDefinition definition)
        {
            if (definition == null) return;
            currentShipMass = definition.CurrentMass;
            // Shared linear handling: use the Axiom's baseline acceleration and braking
            // for every class. Keep each ship's own mass, rotation, speed and other stats.
            // The Axiom is resolved through ShipDefs so later Axiom tuning applies to all.
            ShipDefinition axiom = ShipDefinition.Resolve("shuttle_cherub");
            float referenceMass = axiom.CurrentMass;
            forwardAcceleration = axiom.forwardThrust / referenceMass;
            reverseAcceleration = axiom.reverseThrust / referenceMass;
            lateralAcceleration = axiom.lateralThrust / referenceMass;
            // Stronger damping removes excess drift, with a deliberately gentle
            // mass penalty: large ships still stop a little more slowly.
            // Unlike thrust, these values do not alter acceleration.
            float stoppingScale = Mathf.Clamp(
                Mathf.Pow(referenceMass / currentShipMass, 0.12f), 0.75f, 1.15f);
            assistedBraking = axiom.assistedBrakingThrust / referenceMass *
                naturalBrakingMultiplier * stoppingScale;
            emergencyBraking = axiom.brakingThrust / referenceMass *
                controlledBrakingMultiplier * stoppingScale;
            float power=PowerFactor(0);
            power*=definition.sublightUpgradeFactor;
            forwardAcceleration*=power;reverseAcceleration*=power;lateralAcceleration*=power;assistedBraking*=power;emergencyBraking*=power;
            maxSpeed = Mathf.Max(0.1f, definition.maxSpeed*PowerFactor(0));
            // Approximate rotational inertia without a full rigid-body mass distribution.
            // Larger/heavier hulls take longer to start and stop turning.
            float turnFactor = Mathf.Sqrt(50f / currentShipMass) *
                (5f / Mathf.Max(0.1f, definition.visualLength));
            angularAcceleration = definition.angularAcceleration * turnFactor;
            maxAngularSpeed = definition.maxTurnRate *
                Mathf.Sqrt(5f / Mathf.Max(0.1f, definition.visualLength));
            // Braking is deliberately less mass-sensitive than turn acceleration.
            // Heavy ships still turn slowly but shed angular momentum promptly.
            angularBraking = definition.angularBraking * Mathf.Max(0.85f, turnFactor) * 1.8f;
        }
        
        [SerializeField, Min(0f)] private float forwardAcceleration = 22f;
        [SerializeField, Min(0f)] private float reverseAcceleration = 11f;
        [SerializeField, Min(0f)] private float lateralAcceleration = 11f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 45f;
        [Header("Stopping response (shared, mildly mass-scaled)")]
        [SerializeField, Min(0f)] private float naturalBrakingMultiplier = 2f;
        [SerializeField, Min(0f)] private float controlledBrakingMultiplier = 1.6f;
        [SerializeField, Min(0f)] private float assistedBraking = 10f;
        [SerializeField, Min(0f)] private float emergencyBraking = 35f;

        [Header("Rotation")]
        [SerializeField, Min(0f)] private float angularAcceleration = 260f;
        [SerializeField, Min(1f)] private float maxAngularSpeed = 135f;
        [SerializeField, Min(0f)] private float angularBraking = 360f;





        private readonly System.Collections.Generic.List<GalaxyChunkPrototype.Body> nearbyContacts = new System.Collections.Generic.List<GalaxyChunkPrototype.Body>();
        private GalaxyChunkPrototype galaxy;
        private JumpNetworkPrototype jumpNetwork;
        private const int JumpConnectionDensity = 90;
        private bool galaxyStarted;
        private bool randomSystemSpawn;
        private string galaxySeedText;
        private int galaxyStarCount = 500;
        private static readonly int[] GalaxyStarPresets = { 100, 500, 1000 };
        private string galaxySeedError = "";
        private void RandomizeGalaxySeed()
        {
            galaxySeedText = System.Security.Cryptography.RandomNumberGenerator.GetInt32(
                int.MinValue, int.MaxValue).ToString(System.Globalization.CultureInfo.InvariantCulture);
            galaxySeedError = "";
        }
        private void StartGalaxy()
        {
            if (galaxyStarted) return;
            if (!int.TryParse(galaxySeedText, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int seed))
            {
                galaxySeedError = "Enter a whole-number seed between -2147483648 and 2147483647.";
                return;
            }
            galaxySeedError = "";
            galaxy = new GalaxyChunkPrototype(transform, seed, galaxyStarCount);
            CreateArena();
            galaxy.Generate();
            jumpNetwork = new JumpNetworkPrototype(galaxy, seed,
                JumpConnectionDensity);
            galaxy.GenerateColoniesAndStations(jumpNetwork);
            InitializeCommodityMarkets(seed);
            galaxy.FinalizeSystemBoundaries();
            Debug.Log("UniCom jump network: " + jumpNetwork.Connections.Count +
                " links, " + jumpNetwork.ConnectedSystems + " connected systems, " +
                jumpNetwork.IsolatedSystems + " isolated systems.");
            CreateJumpBridges();
            CreateWormholes();
            // The camera-attached repeating background replaces the finite world starfield.
            CreateShip();
            ship.position = randomSystemSpawn ? RandomStationSpawn(seed) : galaxy.PlayerStart;
            CreateCamera();
            CreateScrollingBackground();
            CreateMovementVisuals();
            CreateFireArcOverlay();
            InitializeWorldTraffic();
            galaxyStarted = true;
            UpdateStellarDiscovery();
        }
        private Vector3 RandomStationSpawn(int seed)
        {
            var candidates=new System.Collections.Generic.SortedDictionary<int,System.Collections.Generic.List<Vector3>>();
            var rng=new System.Random(unchecked(seed^0x53504157));
            foreach(var station in galaxy.Bodies)
            {
                if(station.Kind!=GalaxyChunkPrototype.BodyKind.Station)continue;
                var region=galaxy.GetRegion(galaxy.Stars[station.SystemIndex].Position);
                if(region!=GalaxyChunkPrototype.GalacticRegion.Mids&&region!=GalaxyChunkPrototype.GalacticRegion.Rim)continue;
                // Find a clear point near the station, outside all solid bodies.
                Vector3 point=Vector3.zero;bool found=false;
                float angle=(float)(rng.NextDouble()*Mathf.PI*2);
                for(int ring=0;ring<4&&!found;ring++)
                    for(int step=0;step<24&&!found;step++)
                    {
                        float a=angle+step*Mathf.PI/12;
                        Vector3 p=station.Position+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(station.Radius+80+ring*60);
                        if((p-galaxy.Stars[station.SystemIndex].Position).sqrMagnitude>Mathf.Pow(galaxy.SystemRadius(station.SystemIndex),2))continue;
                        bool clear=true;
                        foreach(var body in galaxy.Bodies)
                            if((p-body.Position).sqrMagnitude<Mathf.Pow(body.Radius+20,2)){clear=false;break;}
                        if(clear){point=p;found=true;}
                    }
                if(!found)continue;
                if(!candidates.TryGetValue(station.SystemIndex,out var points))
                {points=new System.Collections.Generic.List<Vector3>();candidates.Add(station.SystemIndex,points);}
                points.Add(point);
            }
            if(candidates.Count==0)
            {
                Debug.LogWarning("No suitable Mids or Rim station for random spawn; using Sector 001.");
                Log(ShipLog.Category.Warning,"No eligible random starting system; spawned in Sector 001.");
                return galaxy.PlayerStart;
            }
            var systems=new System.Collections.Generic.List<int>(candidates.Keys);
            var choices=candidates[systems[rng.Next(systems.Count)]];
            return choices[rng.Next(choices.Count)];
        }
        private void DrawGalaxySetup()
        {
            const float margin=12f,gap=12f,portraitFrame=20f,portraitChrome=82f;
            float width=Mathf.Min(480f,Screen.width-2*margin);
            const float height=330f;
            bool sideBySide=Screen.width>=700f;
            float availableSide=sideBySide?
                Mathf.Min(Screen.width-2*margin-width-gap-portraitFrame,Screen.height-2*margin-portraitChrome):
                Mathf.Min(Screen.width-2*margin-portraitFrame,Screen.height-2*margin-height-gap-portraitChrome);
            float side=Mathf.Max(48f,Mathf.Min(512f,availableSide));
            float portraitWidth=side+portraitFrame,portraitHeight=side+portraitChrome;
            float totalWidth=sideBySide?width+gap+portraitWidth:Mathf.Max(width,portraitWidth);
            float totalHeight=sideBySide?Mathf.Max(height,portraitHeight):height+gap+portraitHeight;
            float left=(Screen.width-totalWidth)*.5f,top=Mathf.Max(margin,(Screen.height-totalHeight)*.5f);
            var panel=new Rect(sideBySide?left:left+(totalWidth-width)*.5f,
                sideBySide?top+(totalHeight-height)*.5f:top,width,height);
            var portraitPanel=new Rect(sideBySide?left+width+gap:left+(totalWidth-portraitWidth)*.5f,
                sideBySide?top+(totalHeight-portraitHeight)*.5f:top+height+gap,portraitWidth,portraitHeight);
            DrawPortraitSetup(portraitPanel,side);
            GUI.Box(panel, "UNICOM | GALAXY SETUP");
            GUI.Label(new Rect(panel.x + 18f, panel.y + 32f, width - 36f, 22f),
                "Enter a seed to reproduce a galaxy, or generate a new one.");
            GUI.Label(new Rect(panel.x + 18f, panel.y + 65f, 100f, 22f), "Seed");
            GUI.SetNextControlName("GalaxySeed");
            galaxySeedText = GUI.TextField(new Rect(panel.x + 125f, panel.y + 63f,
                width - 245f, 26f), galaxySeedText ?? "");
            if (GUI.Button(new Rect(panel.x + width - 114f, panel.y + 63f, 96f, 26f), "Random Seed"))
            {
                GUI.FocusControl(null);
                RandomizeGalaxySeed();
            }
            GUI.Label(new Rect(panel.x + 18f, panel.y + 101f, width - 36f, 22f), "Star systems");
            float presetWidth = (width - 48f) / 3f;
            string[] labels = { "100\nSmall", "500\nNormal", "1000\nLarge" };
            var presetStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
            for (int i = 0; i < GalaxyStarPresets.Length; i++)
            {
                int preset = GalaxyStarPresets[i];
                if (GUI.Toggle(new Rect(panel.x + 18f + i * (presetWidth + 6f),
                    panel.y + 127f, presetWidth, 48f), galaxyStarCount == preset, labels[i], presetStyle))
                    galaxyStarCount = preset;
            }
            var recommended = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            GUI.Label(new Rect(panel.x + 24f + presetWidth, panel.y + 175f, presetWidth, 20f), "(Recommended)", recommended);
            GUI.Label(new Rect(panel.x+18f,panel.y+201f,width-36f,22f),"Starting location");
            float spawnWidth=(width-42f)*.5f;
            if(GUI.Toggle(new Rect(panel.x+18f,panel.y+225f,spawnWidth,30f),!randomSystemSpawn,"Spawn at Sector 001","Button"))randomSystemSpawn=false;
            if(GUI.Toggle(new Rect(panel.x+24f+spawnWidth,panel.y+225f,spawnWidth,30f),randomSystemSpawn,"Spawn in Random System","Button"))randomSystemSpawn=true;
            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 265f, width - 36f, 34f), "START"))
                StartGalaxy();
            GUI.Label(new Rect(panel.x + 18f, panel.y + 302f, width - 36f, 24f),
                !string.IsNullOrEmpty(galaxySeedError) ? galaxySeedError :
                "Save seed and galaxy size to reproduce this galaxy.");
        }
        private void DrawPortraitSetup(Rect panel,float side)
        {
            EnsurePlayerPortraits();
            GUI.Box(panel,"PLAYER PORTRAIT");
            var portrait=new Rect(panel.x+10f,panel.y+28f,side,side);
            DrawPlayerPortrait(portrait);
            float controlsY=portrait.yMax+10f;
            float buttonWidth=Mathf.Min(72f,side*.24f);
            bool previousEnabled=GUI.enabled;
            GUI.enabled=previousEnabled&&playerPortraits.Length>1;
            if(GUI.Button(new Rect(portrait.x,controlsY,buttonWidth,32f),"<"))CyclePlayerPortrait(-1);
            if(GUI.Button(new Rect(portrait.xMax-buttonWidth,controlsY,buttonWidth,32f),">"))CyclePlayerPortrait(1);
            GUI.enabled=previousEnabled;
            var labelStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=16};
            string identifier=playerPortraits.Length>0?(playerPortraitIndex+1).ToString("00")+" / "+playerPortraits.Length.ToString("00"):"0 / 0";
            GUI.Label(new Rect(portrait.x+buttonWidth,controlsY,Mathf.Max(1f,side-2*buttonWidth),32f),identifier,labelStyle);
        }
        private Vector3 velocity;
        private float angularVelocity;
        private float forwardInput;
        private float lateralInput;
        private float rotationInput;
        private bool brakeInput;
        private float appliedForwardThrust;
        private float appliedLateralThrust;
        private bool appliedConventionalThrust;
        private bool relativisticDriveEngaged;
        private bool relativisticDriveCharging;
        private float relativisticCountdown;
        private float relativisticSpeed;
        private bool relativisticDecelerating;
        private const float RelativisticExitDeceleration = 700f;
        [SerializeField, Range(0.01f, 0.5f)] private float relativisticTurnMultiplier = 0.08f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (FindFirstObjectByType<SpaceMovementPrototype>() != null) return;
            var root = new GameObject("UniCom Prototype");
            root.AddComponent<SpaceMovementPrototype>();
        }

        private void Awake()
        {
            RandomizeGalaxySeed();
        }

        private static Material MakeMaterial(Color color, bool unlit = false)
        {
            Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader);
            material.color = color;
            return material;
        }

        private void CreateArena()
        {
            // No opaque groundplate: it would hide the camera's background
            // and clip billboard sprites where they cross the ground plane.
            // Sparse reference markers make motion and scale readable against the black field.
            var markerMaterial = MakeMaterial(new Color(0.12f, 0.20f, 0.26f), true);
            for (int x = -4; x <= 4; x++)
            {
                for (int z = -4; z <= 4; z++)
                {
                    if (x == 0 && z == 0) continue;
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    marker.name = "Navigation marker";
                    marker.transform.SetParent(transform);
                    marker.transform.position = new Vector3(x * 80f, -0.025f, z * 80f);
                    marker.transform.localScale = new Vector3(1.2f, 0.05f, 1.2f);
                    marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                    Destroy(marker.GetComponent<Collider>());
                }
            }
        }

        private void CreateStarfield()
        {
            // A fixed, deterministic scattering of small ground-plane dots provides
            // visual parallax as the camera follows the ship. One mesh, one material.
            const int dotCount = 12000;
            float fieldHalfExtent = galaxy.Bounds.width * 0.485f;
            var random = new System.Random(20261114);
            var vertices = new Vector3[dotCount * 4];
            var triangles = new int[dotCount * 6];
            var colors = new Color[dotCount * 4];

            for (int i = 0; i < dotCount; i++)
            {
                float x = (float)(random.NextDouble() * 2.0 - 1.0) * fieldHalfExtent;
                float z = (float)(random.NextDouble() * 2.0 - 1.0) * fieldHalfExtent;
                float halfSize = Mathf.Lerp(0.12f, 0.38f, (float)random.NextDouble());
                float brightness = Mathf.Lerp(0.20f, 0.48f, (float)random.NextDouble());
                var color = new Color(brightness * 0.78f, brightness * 0.90f, brightness, 1f);
                int v = i * 4;
                int t = i * 6;
                vertices[v] = new Vector3(x - halfSize, 0.005f, z - halfSize);
                vertices[v + 1] = new Vector3(x - halfSize, 0.005f, z + halfSize);
                vertices[v + 2] = new Vector3(x + halfSize, 0.005f, z + halfSize);
                vertices[v + 3] = new Vector3(x + halfSize, 0.005f, z - halfSize);
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                for (int j = 0; j < 4; j++) colors[v + j] = color;
            }

            var mesh = new Mesh { name = "Sparse starfield dots" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.RecalculateBounds();

            var starfield = new GameObject("Sparse starfield");
            starfield.transform.SetParent(transform);
            starfield.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = starfield.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            material.EnableKeyword("_VERTEX_COLOR");
            renderer.sharedMaterial = material;
        }



        private bool freecamActive;
        private Vector3 freecamPosition;
        private float freecamOriginalOrthoSize,freecamOriginalFov;
        private void BeginFreecam()
        {
            if(viewCamera==null||ship==null)return;
            freecamPosition=viewCamera.transform.position;
            freecamOriginalOrthoSize=viewCamera.orthographicSize;freecamOriginalFov=viewCamera.fieldOfView;
            freecamActive=true;
            forwardInput=lateralInput=rotationInput=0f;brakeInput=false;
        }
        private void UpdateFreecam()
        {
            var keyboard=Keyboard.current;
            if(keyboard==null||viewCamera==null)return;
            Vector3 right=Vector3.ProjectOnPlane(viewCamera.transform.right,Vector3.up).normalized;
            Vector3 up=Vector3.ProjectOnPlane(viewCamera.transform.up,Vector3.up).normalized;
            float x=(keyboard.dKey.isPressed?1f:0f)-(keyboard.aKey.isPressed?1f:0f);
            float z=(keyboard.wKey.isPressed?1f:0f)-(keyboard.sKey.isPressed?1f:0f);
            float scroll=Mouse.current!=null?Mouse.current.scroll.ReadValue().y:0f;
            if(Mathf.Abs(scroll)>.01f){
                float factor=Mathf.Pow(.65f,Mathf.Clamp(Mathf.Abs(scroll)>=120f?scroll/120f:scroll,-4f,4f));
                if(viewCamera.orthographic)viewCamera.orthographicSize=Mathf.Clamp(viewCamera.orthographicSize*factor,2f,5000f);
                else viewCamera.fieldOfView=Mathf.Clamp(viewCamera.fieldOfView*factor,5f,100f);
            }
            float span=viewCamera.orthographic?viewCamera.orthographicSize:Mathf.Abs(freecamPosition.y)*Mathf.Tan(viewCamera.fieldOfView*.5f*Mathf.Deg2Rad);
            float speed=Mathf.Max(7f,span*.45f);
            freecamPosition+=Vector3.ClampMagnitude(right*x+up*z,1f)*speed*Time.unscaledDeltaTime;
        }
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if(freecamActive){freecamActive=false;if(viewCamera!=null){viewCamera.orthographicSize=freecamOriginalOrthoSize;viewCamera.fieldOfView=freecamOriginalFov;}PositionCamera(true);return;}
                sensorExpanded = false;
                starmapExpanded = false;
            }
            if(freecamActive){UpdateFreecam();if(galaxyStarted&&!playerWrecked&&!IsDocked&&!jumpTransitActive&&!stationManeuverActive)UpdateModuleEffects();return;}
            if (!galaxyStarted || playerWrecked) return;
            if (jumpTransitActive || stationManeuverActive) return;
            if (IsDocked)
            {
                if (dockingWindowMinimized) HandleWorldNavigationInput();
                return;
            }
            UpdateModuleEffects();
            ReadControls();
            HandleWorldNavigationInput();
            UpdateGalacticAutopilot();
            if (relativisticDriveCharging)
            {
                // Spool runs while sublight flight remains fully controllable.
                // Gravity wells still prevent RD engagement.
                if (galaxy.IsInGravityWell(ship.position)||systemPower[3]<2||(autoDriveSpool&&autopilotActive&&!AutopilotDriveLegSafe()))
                    DisengageRelativisticDrive();
                else
                {
                    relativisticCountdown -= Time.deltaTime;
                    if (relativisticCountdown <= 0f)
                    {
                        // A manual spool is unrestricted. Autopilot-initiated
                        // spools must still be aligned when the countdown ends.
                        if (autopilotActive && (!AutopilotAlignedForFtl() || !AutopilotDriveLegSafe()))
                        {
                            DisengageRelativisticDrive();
                            autoSpeedDeparturePending = DestinationOutsideInnerRing();
                        }
                        else
                        {
                            relativisticDriveCharging = false;
                            relativisticDriveEngaged = true;
                            autoDriveSpool=false;
                            Log(ShipLog.Category.Systems,"Relativistic Drive engaged.");
                            relativisticSpeed = velocity.magnitude;
                        }
                    }
                }
            }
            ReadZoomAndArcHover();
        }






        private void LateUpdate()
        {
            if (!galaxyStarted) return;
            UpdateWormholeVisuals();
            UpdateGateAnimations();
            worldTraffic?.Render(Time.deltaTime, Mathf.Max(0f, Time.time - Time.fixedTime));
            // Follow after the physics step and all frame movement updates.
            if(freecamActive&&viewCamera!=null)viewCamera.transform.position=freecamPosition;else PositionCamera(true);
            UpdateStellarCoronae();
            UpdateScrollingBackground();
            // Read thrust outputs after FixedUpdate: autopilot writes these inputs in
            // the physics step, not during Update.
            if(!playerWrecked)UpdateMovementVisuals();
            UpdateDroneCombat();
        }

        private void FixedUpdate()
        {
            if (!galaxyStarted) return;
            marketTime+=Time.fixedDeltaTime;
            UpdateStellarDiscovery();
            if(worldTraffic!=null){
                worldTraffic.PlayerStandingTenths=FederationStandingTenths;
                worldTraffic.PlayerSecurityAvailable=!IsDocked&&!jumpTransitActive&&!playerWrecked&&!lifepodActive;
            }
            worldTraffic?.Tick(Time.fixedDeltaTime, ship.position);
            TickRecoverables(Time.fixedDeltaTime);
            UpdateTow(Time.fixedDeltaTime);
            EndShipInteractions();
            if(playerWrecked)return;
            if (IsDocked)
            {
                MaintainDockedShip();
                return;
            }
            float dt = Time.fixedDeltaTime;
            UpdateNpcTracking();
            UpdatePendingObjectInteraction();
            if (IsDocked) return;
            if (stationManeuverActive) { UpdateStationManeuver(dt); return; }
            if (jumpTransitActive)
            {
                if (wormholeTransitSource != null) UpdateWormholeTransit(dt);
                else UpdateJumpTransit(dt);
                return;
            }
            // Preserve momentum while transitioning from relativistic to normal
            // flight. A separate coast phase prevents the normal-speed clamp
            // from producing an instantaneous stop.
            if (relativisticDecelerating)
            {
                appliedConventionalThrust = false;
                float speed = Mathf.MoveTowards(velocity.magnitude, maxSpeed,
                    RelativisticExitDeceleration * dt);
                velocity = velocity.sqrMagnitude > 0.0001f
                    ? velocity.normalized * speed : Vector3.zero;
                Vector3 nextVelocity = velocity;
                ship.position = galaxy.ResolveMovement(ship.position,
                    ship.position + velocity * dt, 1.8f, ref nextVelocity);
                velocity = nextVelocity;
                if (velocity.magnitude <= maxSpeed + 0.01f)
                {
                    velocity = Vector3.ClampMagnitude(velocity, maxSpeed);
                    relativisticDecelerating = false;
                }
                if (autopilotActive) UpdateAutopilotInputs(dt);
                UpdateRotation(dt);
                return;
            }
            // Automatically request FTL when the remaining destination is over 500 units.
            // Gravity wells delay engagement; final approach cancels the request.
            if (autopilotActive && DestinationOutsideInnerRing())
                autoSpeedDeparturePending = true;
            // Autopilot must face its next route leg before starting FTL.
            // Manual drive activation deliberately remains unrestricted.
            if (autopilotActive && DestinationOutsideInnerRing() && autoSpeedDeparturePending &&
                navigationRoute.Count > 0 && !relativisticDriveEngaged &&
                !relativisticDriveCharging && !galaxy.IsInGravityWell(ship.position) &&
                AutopilotAlignedForFtl() && Time.time>=autoDriveRetryAfter && AutopilotDriveLegSafe(true))
            {
                autopilotFtlRealignment = false;
                ToggleRelativisticDrive();
                autoDriveSpool=relativisticDriveCharging;
            }
            if (relativisticDriveEngaged) autoSpeedDeparturePending = false;
            if (relativisticDriveEngaged && galaxy.IsInGravityWell(ship.position))
                DisengageRelativisticDrive(true);
            if (relativisticDriveEngaged)
            {
                appliedConventionalThrust = false;
                if (autopilotActive) UpdateAutopilotInputs(dt);
                if (!relativisticDriveEngaged) return;
                float multiplier = galaxy.IsInsideSolarSystem(ship.position)
                    ? ((activeShipDefinition != null ? activeShipDefinition.rdInSystemSpeed : 350f) / maxSpeed)
                    : (activeShipDefinition != null ? activeShipDefinition.rdInterstellarMultiplier : 25f);
                relativisticSpeed = Mathf.MoveTowards(relativisticSpeed, followDrive&&continuousFollow&&ShipContactAvailable(trackingNpc)&&trackingNpc.Relativistic?Mathf.Max(0,trackingNpc.Velocity.magnitude+Mathf.Clamp(Vector3.Dot(trackingNpc.Position-ship.position,ship.forward)-followDistance,-100f,100f)):(galaxy.IsInsideSolarSystem(ship.position)?(activeShipDefinition!=null?activeShipDefinition.rdInSystemSpeed:350f):(activeShipDefinition!=null?activeShipDefinition.maxSpeed:45f)*multiplier)*PowerFactor(3)*TowSpeedFactor, 220f * dt);
                Vector3 driveVelocity = ship.forward * relativisticSpeed;
                Vector3 next = galaxy.ResolveMovement(ship.position,
                    ship.position + driveVelocity * dt, 1.8f, ref driveVelocity);
                bool wellEntry=galaxy.IsInGravityWell(next) || FlightRoute.WellClearance(galaxy,ship.position,next)<Vector3.Distance(ship.position,next)-.01f;
                if (wellEntry || (next - ship.position).sqrMagnitude < Mathf.Pow(relativisticSpeed * dt * 0.5f, 2f))
                    DisengageRelativisticDrive(wellEntry);
                else
                {
                    ship.position = next;
                    velocity = driveVelocity;
                }
                UpdateRotation(dt);
                return;
            }

            if (autopilotActive) UpdateAutopilotInputs(dt);
            // Snapshot the actual physics-step commands before Update reads the
            // keyboard again. Visuals must reflect autopilot thrust, not input polling.
            appliedForwardThrust = forwardInput;
            appliedLateralThrust = lateralInput;
            appliedConventionalThrust = !brakeInput;
            // Mouse alignment uses camera-relative translation while retaining hull-specific thrust limits.
            bool screenFlight=!freecamActive&&!autopilotActive&&Mouse.current!=null&&Mouse.current.rightButton.isPressed&&DirectionalMousePoint(out _);
            Vector3 moveRight=ship.right,moveForward=ship.forward;
            if(screenFlight&&Camera.main!=null){
                var cam=Camera.main.transform;
                Vector3 right=Vector3.ProjectOnPlane(cam.right,Vector3.up);
                if(right.sqrMagnitude>.001f){
                    moveRight=right.normalized;
                    moveForward=Vector3.Cross(moveRight,Vector3.up).normalized;
                    if(Vector3.Dot(moveForward,cam.up)<0f)moveForward=-moveForward;
                }
            }
            Vector3 thrust;
            if(screenFlight){
                Vector3 desired=moveForward*forwardInput+moveRight*lateralInput;
                float f=Vector3.Dot(desired,ship.forward),l=Vector3.Dot(desired,ship.right);
                float forwardLimit=f>=0?forwardAcceleration:reverseAcceleration;
                float magnitude=desired.magnitude;
                float limit=magnitude>.001f?Mathf.Min(Mathf.Abs(f)>.001f?forwardLimit*magnitude/Mathf.Abs(f):float.PositiveInfinity,Mathf.Abs(l)>.001f?lateralAcceleration*magnitude/Mathf.Abs(l):float.PositiveInfinity):0f;
                thrust=desired*limit;
                appliedForwardThrust=f;appliedLateralThrust=l;
            }else{
                thrust=ship.forward*(forwardInput>=0f?forwardInput*forwardAcceleration:forwardInput*reverseAcceleration);
                thrust+=ship.right*lateralInput*lateralAcceleration;
            }

            if (brakeInput)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, emergencyBraking * dt);
            }
            else
            {
                // Assisted braking remains active when a thruster opposes existing motion.
                // Brake first so counter-thrust and assistance add together; once the
                // axis stops, the same thruster accelerates freely in its new direction.
                Vector3 localVelocity = new Vector3(Vector3.Dot(velocity,moveRight),0f,Vector3.Dot(velocity,moveForward));
                if (Mathf.Abs(localVelocity.x) > 0f &&
                    (Mathf.Abs(lateralInput) < 0.01f || localVelocity.x * lateralInput < 0f))
                    localVelocity.x = Mathf.MoveTowards(localVelocity.x, 0f, assistedBraking * dt);
                if (Mathf.Abs(localVelocity.z) > 0f &&
                    (Mathf.Abs(forwardInput) < 0.01f || localVelocity.z * forwardInput < 0f))
                    localVelocity.z = Mathf.MoveTowards(localVelocity.z, 0f, assistedBraking * dt);
                velocity = moveRight*localVelocity.x+moveForward*localVelocity.z;
                velocity += thrust * dt;
            }

            velocity.y = 0f;
            galaxy.ApplyProximityRepulsion(ship.position, ref velocity, dt);
            if(systemPower[0]>0)velocity = Vector3.ClampMagnitude(velocity, Mathf.Max(maxSpeed*TowSpeedFactor,velocity.magnitude-emergencyBraking*dt));
            ship.position = galaxy.ResolveMovement(ship.position, ship.position + velocity * dt, 1.8f, ref velocity);

            UpdateRotation(dt);
        }

        private void UpdateRotation(float dt)
        {
            float mouseTurnScale = Mouse.current!=null&&Mouse.current.rightButton.isPressed&&DirectionalMousePoint(out _) ? 1.5f : 1f;
            float turnScale = (relativisticDriveEngaged ? relativisticTurnMultiplier : 1f)*mouseTurnScale;
            if (Mathf.Abs(rotationInput) > 0.01f)
                angularVelocity = Mathf.MoveTowards(angularVelocity,
                    rotationInput * maxAngularSpeed * turnScale, angularAcceleration * turnScale * dt);
            else
                angularVelocity = Mathf.MoveTowards(angularVelocity, 0f, angularBraking * mouseTurnScale * dt);
            ship.Rotate(Vector3.up, angularVelocity * dt, Space.World);
        }

        private void ToggleRelativisticDrive()
        {
            if (relativisticDriveEngaged || relativisticDriveCharging)
            {
                DisengageRelativisticDrive();
                return;
            }
            if (systemPower[3]<2 || galaxy.IsInGravityWell(ship.position) || relativisticDecelerating || (autopilotActive&&!AutopilotDriveLegSafe(true))) return;
            // Spool immediately without requiring a stop; normal flight continues.
            relativisticDriveCharging = true;
            Log(ShipLog.Category.Systems,"RDrive spool initiated.");
            relativisticCountdown = (activeShipDefinition != null ? activeShipDefinition.rdSpoolTime : 5f)*SpoolFactor();
        }

        private void DisengageRelativisticDrive(bool gravityWell=false)
        {
            bool wasEngaged = relativisticDriveEngaged;
            if(wasEngaged||relativisticDriveCharging)autoDriveRetryAfter=Time.time+3f;
            autoDriveSpool=false;
            if(wasEngaged)Log(ShipLog.Category.Systems,gravityWell?"R-Drive cancelled prematurely due to nearby gravity well. Approaching destination at sublight speed.":"Relativistic Drive disengaged.");
            else if(relativisticDriveCharging)Log(ShipLog.Category.Systems,"RDrive spool cancelled.");
            relativisticDriveCharging = false;
            relativisticDriveEngaged = false;
            relativisticSpeed = 0f;
            // A cancelled spool never creates momentum. An active drive hands
            // off its existing velocity to a controlled sublight deceleration.
            relativisticDecelerating = (wasEngaged||relativisticDecelerating) && velocity.magnitude > maxSpeed;
            // Cancelling a spool retains the current conventional-flight velocity.
        }

        private bool HasManualTranslationInput()
        {
            return Mathf.Abs(forwardInput) > 0.01f || Mathf.Abs(lateralInput) > 0.01f ||
                brakeInput;
        }

        private bool HasManualMovementInput()
        {
            return Mathf.Abs(forwardInput) > 0.01f || Mathf.Abs(lateralInput) > 0.01f ||
                Mathf.Abs(rotationInput) > 0.01f || brakeInput;
        }

        private void ReadControls()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = false;
                return;
            }

            forwardInput = (keyboard.wKey.isPressed ? 1f : 0f) -
                           (keyboard.sKey.isPressed ? 1f : 0f);
            lateralInput = (keyboard.eKey.isPressed ? 1f : 0f) -
                           (keyboard.qKey.isPressed ? 1f : 0f);
            rotationInput = (keyboard.dKey.isPressed ? 1f : 0f) -
                            (keyboard.aKey.isPressed ? 1f : 0f);
            if(Mouse.current!=null&&Mouse.current.rightButton.isPressed&&DirectionalMousePoint(out var aim)){
                lateralInput=(keyboard.dKey.isPressed?1f:0f)-(keyboard.aKey.isPressed?1f:0f);
                float error=DirectionalBearing(ship,aim-ship.position);
                rotationInput=Mathf.Clamp(error/25f,-1f,1f);
                float trim=(keyboard.eKey.isPressed?1f:0f)-(keyboard.qKey.isPressed?1f:0f);
                if(Mathf.Abs(trim)>.01f)rotationInput=trim;
            }
            brakeInput = keyboard.spaceKey.isPressed;
            if(trackingNpc!=null&&HasManualMovementInput())StopShipTracking();
            if (autopilotActive && HasManualMovementInput())
            {
                Log(ShipLog.Category.Navigation,"Autopilot disengaged: manual control.");
                autopilotActive = false;
                galacticAutopilot = false;
                autoSpeedDeparturePending = false;
            }
            if (brakeInput && relativisticDriveEngaged)
                DisengageRelativisticDrive();
        }



    }
}
