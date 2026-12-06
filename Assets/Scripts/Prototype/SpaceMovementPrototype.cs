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
        private const int PilotNameMaxLength=14;
        private string pilotName="";
        // Independent of the galaxy seed and simulation RNG.
        private readonly System.Random pilotNameRandom=new System.Random();
        private static readonly string[] PilotFirstNames={
            "Ada","Anya","Arlen","Asa","Avery","Bren","Cass","Cora","Dax","Eden","Eli","Ember",
            "Ezra","Finn","Gideon","Hana","Ilya","Iris","Jace","Juno","Kai","Kira","Leif","Lena",
            "Mara","Mika","Nadia","Niko","Noa","Orin","Rafe","Rhea","Rian","Rook","Sana","Soren",
            "Tala","Tess","Vera","Yara","Zane","Zoya"
        };
        private static readonly string[] PilotLastNames={
            "Arden","Ash","Baird","Black","Cross","Dane","Drake","Dunn","Falk","Fenn","Flint","Frost",
            "Hale","Hart","Hayes","Holt","Kade","Kerr","Khan","Kross","Lane","Lin","Locke","Marek",
            "Morrow","Nash","Quill","Reed","Reyes","Roth","Shaw","Singh","Sloane","Soto","Stone",
            "Sykes","Vale","Vance","Vega","Ward","Wren","Yu"
        };
        private static readonly string[] PilotMonikers={
            "Afterburn","Anvil","Ashfall","Banshee","Blackout","Bolt","Brimstone","Cipher","Cinder",
            "Crow","Deadeye","Drifter","Echo","Fable","Ghost","Graves","Havoc","Hex","Hush","Jackal",
            "Jinx","Kestrel","Knuckles","Latch","Mantis","Moth","Null","Onyx","Patch","Pike","Ransom",
            "Razor","Rivet","Rook","Rust","Saint","Scorch","Scrap","Shade","Shiver","Sparks","Suture",
            "Switch","Throttle","Vex","Viper","Wraith","Wrench","Zero"
        };
        private static readonly string[] PilotEpithets={
            "Ash Widow","Bad Penny","Black Lung","Blind Jack","Bone Doctor","Brake Rat","Burnt Halo",
            "Chrome Saint","Cold Iron","Crater Kid","Dead Signal","Dust Devil","Dust Mother","Gas Mask",
            "Gravel King","Grim Sally","Half Pint","Hot Wire","Iron Moth","Junk Prophet","Last Rites",
            "Mad Mercy","Milk Teeth","Old Static","Oil Witch","Pale Rider","Rat King","Red Knuckle",
            "Road Rash","Rust Baron","Rust Queen","Sable Hex","Salt Jack","Scrap Angel","Shrapnel Sue",
            "Six Nails","Skull Driver","Slag Jack","Smoke Eater","Soot Sister","Spare Parts","Tin King",
            "Torque Witch","Waste Walker","White Noise","Wreck Queen","Zero Mercy"
        };
        private string PickPilotNamePart(string[] pool)=>pool[pilotNameRandom.Next(pool.Length)];
        private void RandomizePilotName()
        {
            string candidate;
            do{
                switch(pilotNameRandom.Next(3)){
                    case 0: candidate=PickPilotNamePart(PilotFirstNames)+" "+PickPilotNamePart(PilotLastNames);break;
                    case 1: candidate=PickPilotNamePart(PilotMonikers);break;
                    default: candidate=PickPilotNamePart(PilotEpithets);break;
                }
            }while(candidate.Length>PilotNameMaxLength||candidate==pilotName);
            pilotName=candidate;
        }
        private string NormalizePilotName(string value)
        {
            if(string.IsNullOrEmpty(value))return "";
            // Keep a single plain-text line, allowing letters, numbers, spaces and punctuation.
            var clean=new System.Text.StringBuilder(PilotNameMaxLength);
            foreach(char c in value){
                if(char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format||
                    char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.LineSeparator||
                    char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.ParagraphSeparator)continue;
                if(clean.Length>=PilotNameMaxLength)break;
                clean.Append(c);
            }
            return clean.ToString();
        }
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
            pilotName=NormalizePilotName(pilotName).Trim();
            if(string.IsNullOrEmpty(pilotName))RandomizePilotName();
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
                if(station.Kind!=GalaxyChunkPrototype.BodyKind.Station || GalaxyChunkPrototype.IsOutlawStation(station.StationType))continue;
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
            const float margin=12f;
            float width=Mathf.Min(480f,Screen.width-2*margin);
            float side=Mathf.Max(48f,Mathf.Min(128f,Mathf.Min(width-36f,Screen.height-456f)));
            float portraitSection=side+64f;
            float height=366f+portraitSection;
            var outer=new Rect((Screen.width-width)*.5f,Mathf.Max(margin,(Screen.height-height)*.5f),width,height);
            GUI.Box(outer,"UNICOM | GALAXY SETUP");
            DrawPortraitSetup(new Rect(outer.x,outer.y+26f,width,portraitSection),side);
            // Preserve the original setup controls and their spacing below the portrait.
            var panel=new Rect(outer.x,outer.y+portraitSection,width,366f);
            GUI.Label(new Rect(panel.x+18f,panel.y+32f,100f,22f),"Name:");
            GUI.SetNextControlName("PilotName");
            var nameStyle=new GUIStyle(GUI.skin.textField){fontStyle=FontStyle.Normal,richText=false};
            pilotName=NormalizePilotName(GUI.TextField(new Rect(panel.x+125f,panel.y+30f,width-245f,26f),
                pilotName??"",PilotNameMaxLength,nameStyle));
            if(GUI.Button(new Rect(panel.x+width-114f,panel.y+30f,96f,26f),"Random")){
                GUI.FocusControl(null);
                RandomizePilotName();
            }
            GUI.Label(new Rect(panel.x + 18f, panel.y + 68f, width - 36f, 22f),
                "Enter a seed to reproduce a galaxy, or generate a new one.");
            GUI.Label(new Rect(panel.x + 18f, panel.y + 101f, 100f, 22f), "Seed");
            GUI.SetNextControlName("GalaxySeed");
            galaxySeedText = GUI.TextField(new Rect(panel.x + 125f, panel.y + 99f,
                width - 245f, 26f), galaxySeedText ?? "");
            if (GUI.Button(new Rect(panel.x + width - 114f, panel.y + 99f, 96f, 26f), "Random Seed"))
            {
                GUI.FocusControl(null);
                RandomizeGalaxySeed();
            }
            GUI.Label(new Rect(panel.x + 18f, panel.y + 137f, width - 36f, 22f), "Star systems");
            float presetWidth = (width - 48f) / 3f;
            string[] labels = { "100\nSmall", "500\nNormal", "1000\nLarge" };
            var presetStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
            for (int i = 0; i < GalaxyStarPresets.Length; i++)
            {
                int preset = GalaxyStarPresets[i];
                if (GUI.Toggle(new Rect(panel.x + 18f + i * (presetWidth + 6f),
                    panel.y + 163f, presetWidth, 48f), galaxyStarCount == preset, labels[i], presetStyle))
                    galaxyStarCount = preset;
            }
            var recommended = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            GUI.Label(new Rect(panel.x + 24f + presetWidth, panel.y + 211f, presetWidth, 20f), "(Recommended)", recommended);
            GUI.Label(new Rect(panel.x+18f,panel.y + 237f,width-36f,22f),"Starting location");
            float spawnWidth=(width-42f)*.5f;
            if(GUI.Toggle(new Rect(panel.x+18f,panel.y + 261f,spawnWidth,30f),!randomSystemSpawn,"Spawn at Sector 001","Button"))randomSystemSpawn=false;
            if(GUI.Toggle(new Rect(panel.x+24f+spawnWidth,panel.y + 261f,spawnWidth,30f),randomSystemSpawn,"Spawn in Random System","Button"))randomSystemSpawn=true;
            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 301f, width - 36f, 34f), "START"))
                StartGalaxy();
            GUI.Label(new Rect(panel.x + 18f, panel.y + 338f, width - 36f, 24f),
                !string.IsNullOrEmpty(galaxySeedError) ? galaxySeedError :
                "Save seed and galaxy size to reproduce this galaxy.");
        }
        private void DrawPortraitSetup(Rect panel,float side)
        {
            EnsurePlayerPortraits();
            GUI.Label(new Rect(panel.x,panel.y,panel.width,20f),"Player Portrait",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter});
            var portrait=new Rect(panel.center.x-side*.5f,panel.y+22f,side,side);
            DrawPlayerPortrait(portrait);
            float controlsY=portrait.yMax+4f;
            float controlWidth=Mathf.Min(160f,panel.width-36f);
            float controlX=panel.center.x-controlWidth*.5f;
            float buttonWidth=Mathf.Min(36f,controlWidth*.25f);
            bool previousEnabled=GUI.enabled;
            GUI.enabled=previousEnabled&&playerPortraits.Length>1;
            if(GUI.Button(new Rect(controlX,controlsY,buttonWidth,26f),"<"))CyclePlayerPortrait(-1);
            if(GUI.Button(new Rect(controlX+controlWidth-buttonWidth,controlsY,buttonWidth,26f),">"))CyclePlayerPortrait(1);
            GUI.enabled=previousEnabled;
            var labelStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=16};
            string identifier=playerPortraits.Length>0?(playerPortraitIndex+1).ToString("00")+" / "+playerPortraits.Length.ToString("00"):"0 / 0";
            GUI.Label(new Rect(controlX+buttonWidth,controlsY,Mathf.Max(1f,controlWidth-2*buttonWidth),26f),identifier,labelStyle);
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
            RandomizePilotName();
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
            UpdateAutosave();
            UpdateSelectionRightClick();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if(freecamActive){freecamActive=false;if(viewCamera!=null){viewCamera.orthographicSize=freecamOriginalOrthoSize;viewCamera.fieldOfView=freecamOriginalFov;}PositionCamera(true);return;}
                sensorExpanded = false;
                starmapExpanded = false;
                receiverMapOpen = false;
            }
            UpdateStarmapSelection();
            if(galaxyStarted&&!playerWrecked)UpdateProbeFlight();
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
                // The ship coasts while spooling; manual input aborts in ReadControls.
                // Gravity wells still prevent RD engagement.
                if (galaxy.IsInGravityWell(ship.position)||systemPower[3]<2||(autoDriveSpool&&!autopilotActive)||(autoDriveSpool&&autopilotActive&&!AutopilotDriveLegSafe()))
                    DisengageRelativisticDrive();
                else
                {
                    relativisticCountdown -= Time.deltaTime;
                    if (relativisticCountdown <= 0f && AwaitingDepartureStop())
                    {
                        // Spool complete; ignition holds until the ship has stopped.
                        relativisticCountdown = 0f;
                    }
                    else if (relativisticCountdown <= 0f)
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
                            EndSpoolMessage();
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
            UpdateStellarAtmosphere();
            // Read thrust outputs after FixedUpdate: autopilot writes these inputs in
            // the physics step, not during Update.
            if(!playerWrecked)UpdateMovementVisuals();
            UpdateCombat();
            UpdateTargetRings();
        }

        private void FixedUpdate()
        {
            if (!galaxyStarted) return;
            marketTime+=Time.fixedDeltaTime;
            TickEarnings(Time.fixedDeltaTime);
            UpdateMissions();
            UpdateStellarDiscovery();
            UpdateLeadVisits();
            TickMarketFeed(Time.fixedDeltaTime);
            if(worldTraffic!=null){
                worldTraffic.PlayerStandingTenths=FederationStandingTenths;
                SyncModuleStates();
                worldTraffic.PlayerIffActive=ModuleActive("iff");
                // Inspection eligibility must also be current while UpdateModuleEffects is suspended.
                worldTraffic.PlayerCloaked=ModuleActive("cloak");
                worldTraffic.PlayerInspectable=!IsDocked&&!jumpTransitActive&&!stationManeuverActive&&!relativisticDriveEngaged&&!playerWrecked&&!lifepodActive&&!worldTraffic.PlayerCloaked;
                worldTraffic.PlayerSensorRange=BaseSensorRange;
                worldTraffic.EncounterPlayer=this;
                worldTraffic.PlayerRelativistic=relativisticDriveEngaged;
                worldTraffic.PlayerSecurityAvailable=!IsDocked&&!jumpTransitActive&&!playerWrecked&&!lifepodActive;
            }
            worldTraffic?.Tick(Time.fixedDeltaTime, ship.position);
            TickRecoverables(Time.fixedDeltaTime);
            UpdateTow(Time.fixedDeltaTime);
            EndShipInteractions();
            UpdateGammaRadiation();
            if(playerWrecked){manualDeparturePending=false;return;}
            if (IsDocked)
            {
                manualDeparturePending=false;
                MaintainDockedShip();
                return;
            }
            float dt = Time.fixedDeltaTime;
            // Re-decided every physics step by Follow or the autopilot.
            bool wasAligning=departureAligning;
            departureAligning=false;
            UpdateNpcTracking();
            UpdateManualDeparture();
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
            // Autopilot cuts thrust and coasts while turning to its next route leg,
            // then spools. Manual departure (R) is handled in RDriveDeparture.cs.
            if (autopilotActive && DestinationOutsideInnerRing() && autoSpeedDeparturePending &&
                navigationRoute.Count > 0 && !relativisticDriveEngaged &&
                !relativisticDriveCharging && DriveEligible() &&
                Time.time>=autoDriveRetryAfter && AutopilotDriveLegSafe(true))
            {
                if (AutopilotAlignedForFtl())
                {
                    ToggleRelativisticDrive();
                    autoDriveSpool=relativisticDriveCharging;
                }
                else departureAligning=true;
            }
            // Coasting carried the ship out of a safe departure; fly normally before retrying.
            else if (wasAligning && autopilotActive && !relativisticDriveEngaged && !relativisticDriveCharging)
                autoDriveRetryAfter=Time.time+3f;
            if (relativisticDriveEngaged) autoSpeedDeparturePending = false;
            if (relativisticDriveEngaged && galaxy.IsInGravityWell(ship.position))
            {
                DisengageRelativisticDrive(true);
                if(autopilotActive)autoSpeedDeparturePending=DestinationOutsideInnerRing();
            }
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
                {
                    DisengageRelativisticDrive(wellEntry);
                    if(autopilotActive)autoSpeedDeparturePending=DestinationOutsideInnerRing();
                }
                else
                {
                    ship.position = next;
                    velocity = driveVelocity;
                }
                UpdateRotation(dt);
                return;
            }

            if (autopilotActive) UpdateAutopilotInputs(dt);
            // R-Drive departure cuts thrust; normal velocity damping still applies.
            if (departureAligning || relativisticDriveCharging) { forwardInput=lateralInput=0f; brakeInput=false; }
            // Snapshot the actual physics-step commands before Update reads the
            // keyboard again. Visuals must reflect autopilot thrust, not input polling.
            appliedForwardThrust = forwardInput;
            appliedLateralThrust = lateralInput;
            appliedConventionalThrust = !brakeInput;
            // Translation and assisted braking always use the hull axes, even
            // while RMB turns the ship toward the mouse.
            Vector3 moveRight=ship.right,moveForward=ship.forward;
            Vector3 thrust=moveForward*(forwardInput>=0f?forwardInput*forwardAcceleration:forwardInput*reverseAcceleration);
            thrust+=moveRight*lateralInput*lateralAcceleration;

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

        // Turn command for RMB nose-aiming (#68). Asks only for the turn speed the
        // ship can still brake from before reaching the aim point, so it stops on
        // target instead of overshooting and teetering.
        private float MouseAimTurnInput(float errorDegrees)
        {
            float fullSpeed = maxAngularSpeed * 1.5f * (relativisticDriveEngaged ? relativisticTurnMultiplier : 1f);
            float brake = angularBraking * 1.5f;
            float safeSpeed = Mathf.Sqrt(2f * brake * Mathf.Abs(errorDegrees) * 0.7f);
            return Mathf.Sign(errorDegrees) * Mathf.Clamp01(safeSpeed / Mathf.Max(1f, fullSpeed));
        }

        private void UpdateRotation(float dt)
        {
            float mouseTurnScale = RightMouseSteering&&DirectionalMousePoint(out _) ? 1.5f : 1f;
            float turnScale = (relativisticDriveEngaged ? relativisticTurnMultiplier : 1f)*mouseTurnScale;
            if (Mathf.Abs(rotationInput) > 0.01f)
            {
                float targetSpeed = rotationInput * maxAngularSpeed * turnScale;
                // While RMB-aiming, slowing the turn (or reversing it) uses the
                // ship's braking rate rather than its weaker acceleration rate (#68).
                bool slowing = mouseTurnScale > 1f &&
                    (targetSpeed * angularVelocity < 0f || Mathf.Abs(targetSpeed) < Mathf.Abs(angularVelocity));
                float rate = slowing ? angularBraking * mouseTurnScale : angularAcceleration * turnScale;
                angularVelocity = Mathf.MoveTowards(angularVelocity, targetSpeed, rate * dt);
            }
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
            if(galaxy.ContainingProtostar(ship.position)!=null)
            {Log(ShipLog.Category.Warning,"R-Drive unavailable: protoplanetary dust interference.");return;}
            if (systemPower[3]<2 || galaxy.IsInGravityWell(ship.position) || relativisticDecelerating || (autopilotActive&&!AutopilotDriveLegSafe(true))) return;
            // The spool runs while the ship slows; ignition waits for it to stop.
            relativisticDriveCharging = true;
            departureStallReported = false;
            relativisticCountdown = (activeShipDefinition != null ? activeShipDefinition.rdSpoolTime : 3.75f)*SpoolFactor();
            BeginSpoolMessage();
        }

        private void DisengageRelativisticDrive(bool gravityWell=false)
        {
            bool wasEngaged = relativisticDriveEngaged;
            if(wasEngaged||relativisticDriveCharging)autoDriveRetryAfter=Time.time+3f;
            autoDriveSpool=false;
            manualDeparturePending=false;
            if(wasEngaged)Log(ShipLog.Category.Systems,gravityWell?"R-Drive cancelled prematurely due to nearby gravity well. Approaching destination at sublight speed.":"Relativistic Drive disengaged.");
            else if(relativisticDriveCharging){EndSpoolMessage();Log(ShipLog.Category.Systems,"RDrive spool cancelled.");}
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
            if(RightMouseSteering&&DirectionalMousePoint(out var aim)){
                lateralInput=(keyboard.dKey.isPressed?1f:0f)-(keyboard.aKey.isPressed?1f:0f);
                float error=DirectionalBearing(ship,aim-ship.position);
                rotationInput=MouseAimTurnInput(error);
                float trim=(keyboard.eKey.isPressed?1f:0f)-(keyboard.qKey.isPressed?1f:0f);
                if(Mathf.Abs(trim)>.01f)rotationInput=trim;
            }
            brakeInput = keyboard.spaceKey.isPressed;
            ApplyHeldThrustExemption(keyboard);
            if((departureAligning||relativisticDriveCharging||manualDeparturePending)&&(HasManualMovementInput()||RightMouseSteering))
                AbortDeparture("manual control");
            if(keyboard.rKey.wasPressedThisFrame)ToggleManualDrive();
            if(trackingNpc!=null&&HasManualMovementInput())
            {
                // An engaged R-Drive stays on and passes to the pilot (#25).
                if(relativisticDriveEngaged)followDrive=false;
                StopShipTracking();
            }
            if (autopilotActive && HasManualMovementInput())
            {
                Log(ShipLog.Category.Navigation,"Autopilot disengaged: manual control.");
                autopilotActive = false;
                galacticAutopilot = false;
                autoSpeedDeparturePending = false;
                heldThrustExempt = false;
            }
            if (brakeInput && relativisticDriveEngaged)
                DisengageRelativisticDrive();
        }



    }
}
