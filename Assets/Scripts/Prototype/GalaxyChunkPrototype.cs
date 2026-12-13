using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Deterministic, single-chunk galaxy data and simple circular collision.</summary>
    public sealed partial class GalaxyChunkPrototype
    {
        public enum BodyKind { Star, RockyPlanet, GasGiant, Moon, Station, JumpBridge, Wormhole }
        // Organizational identity within the Pirate faction, never a separate
        // Standing, allegiance or hostility category.
        public enum PirateOutfit { None, JollyRogers, Reavers, VoidAngels }
        public static string PirateOutfitName(PirateOutfit outfit)
        {
            switch(outfit)
            {
                case PirateOutfit.JollyRogers:return "The Jolly Rogers";
                case PirateOutfit.Reavers:return "The Reavers";
                case PirateOutfit.VoidAngels:return "The Void Angels";
                default:return "Pirates";
            }
        }
        public static string PirateOutfitLogoName(PirateOutfit outfit)
        {
            switch(outfit)
            {
                case PirateOutfit.JollyRogers:return "Logo_Pirate_JollyRogers";
                case PirateOutfit.Reavers:return "Logo_Pirate_Reavers";
                case PirateOutfit.VoidAngels:return "Logo_Pirate_VoidAngels";
                default:return "Logo_Outlaw";
            }
        }
        public enum StationArchetype
        {
            MiningStation, VolatileExtractionPlant, ManufacturingFacility,
            HighTechManufacturingFacility, FuelRefinery, AgriculturalStation,
            Shipyard, ResearchOutpost, CommercialHub, TerminusStation,
            PirateHaven, BanditOutpost, FrontierStation
        }

        public static readonly string[] StationArchetypeNames =
        {
            "Mining Station", "Volatile Extraction Plant", "Manufacturing Facility",
            "High-Tech Manufacturing Facility", "Fuel Refinery", "Agricultural Station",
            "Shipyard", "Research Outpost", "Commercial Hub", "Terminus Station",
            "Pirate Haven", "Bandit Outpost", "Frontier Station"
        };

        public enum StellarType { YellowG, OrangeK, RedM, RedGiant, WhiteDwarf, Neutron, Protostar, BlueGiant }
        public const char ProtoplanetClass = 'P';
        public static bool IsNaturallyIsolated(StellarType type) =>
            type == StellarType.Neutron || type == StellarType.Protostar || type == StellarType.BlueGiant;
        private static Material protoplanetMaterial;
        public static string StellarTypeName(StellarType type)
        {
            switch (type)
            {
                case StellarType.YellowG: return "G-TYPE YELLOW STAR";
                case StellarType.BlueGiant: return "BLUE GIANT";
                case StellarType.OrangeK: return "K-TYPE ORANGE DWARF";
                case StellarType.RedM: return "M-TYPE RED DWARF";
                case StellarType.RedGiant: return "RED GIANT";
                case StellarType.WhiteDwarf: return "WHITE DWARF";
                case StellarType.Neutron: return "NEUTRON STAR";
                case StellarType.Protostar: return "PROTOSTAR";
                default: return "UNKNOWN STAR";
            }
        }
        public static string PlanetClassName(char type)
        {
            switch (type)
            {
                case 'D': return "CLASS-D AIRLESS PLANET";
                case 'H': return "CLASS-H DESERT PLANET";
                case 'J': return "CLASS-J GAS GIANT";
                case 'K': return "CLASS-K BARREN PLANET";
                case 'L': return "CLASS-L ICE PLANET";
                case 'M': return "CLASS-M TEMPERATE PLANET";
                case 'O': return "CLASS-O OCEANIC PLANET";
                case 'Y': return "CLASS-Y EXTREME PLANET";
                case ProtoplanetClass: return "PROTOPLANET";
                default: return "UNCLASSIFIED PLANET";
            }
        }
        private static float StellarRadius(StellarType type)
        {
            switch (type)
            {
                case StellarType.BlueGiant: return 1064f;
                case StellarType.OrangeK: return 399f;
                case StellarType.RedM: return 266f;
                case StellarType.RedGiant: return 798f;
                case StellarType.WhiteDwarf: return 28f;
                case StellarType.Neutron: return 28f;
                case StellarType.Protostar: return 266f;
                default: return 532f;
            }
        }
        private static Color StellarColor(StellarType type)
        {
            switch (type)
            {
                case StellarType.BlueGiant: return new Color(0.55f, 0.72f, 1f);
                case StellarType.OrangeK: return new Color(1f, 0.52f, 0.19f);
                case StellarType.RedM: return new Color(0.91f, 0.20f, 0.12f);
                case StellarType.RedGiant: return new Color(1f, 0.29f, 0.16f);
                case StellarType.WhiteDwarf: return new Color(0.78f, 0.89f, 1f);
                case StellarType.Neutron: return new Color(0.42f, 0.76f, 1f);
                case StellarType.Protostar: return new Color(0.86f, 0.40f, 0.66f);
                default: return new Color(1f, 0.86f, 0.40f);
            }
        }
        private Body AddStar(Vector3 position, int system, string name, StellarType type)
        {
            Body star = Add(BodyKind.Star, position, StellarRadius(type), system,
                name, null, StellarColor(type), type);
            star.StarType = type;
            return star;
        }
        public enum GalacticRegion { FirstSector, Core, Mids, Rim }
        public const int SectorsPerRing = 12;
        // The circular star-placement disc is centered on Unity Prime.
        // Sector 001 fits within the minimum interstellar separation.
        public float SectorOuterRadius { get; }
        public float FirstSectorRadius => 30000f;
        public float CoreOuterRadius => RingBoundary(1);
        public float MidsOuterRadius => RingBoundary(2);
        public float RingBoundary(int ring)
        {
            // Equal radial thickness for Core, Mids, and Rim (not equal area).
            return Mathf.Lerp(FirstSectorRadius, SectorOuterRadius,
                Mathf.Clamp(ring, 0, 3) / 3f);
        }
        public GalacticRegion GetRegion(Vector3 position) => RawRegion(JurisdictionAnchor(position));
        private GalacticRegion RawRegion(Vector3 position)
        {
            float radius = new Vector2(position.x, position.z).magnitude;
            if (radius <= FirstSectorRadius) return GalacticRegion.FirstSector;
            if (radius <= CoreOuterRadius) return GalacticRegion.Core;
            if (radius <= MidsOuterRadius) return GalacticRegion.Mids;
            return GalacticRegion.Rim;
        }
        public int GetSector(Vector3 position)
        {
            position=JurisdictionAnchor(position);
            GalacticRegion region = RawRegion(position);
            if (region == GalacticRegion.FirstSector) return 1;

            // Angular subdivisions, clockwise from galactic north (+Z).
            // Core: 12 wedges; Mids: 24 wedges; Rim: 36 wedges.
            int wedges = SectorsPerRing * (int)region;
            float angle = Mathf.Atan2(position.x, position.z);
            if (angle < 0f) angle += Mathf.PI * 2f;
            int wedge = Mathf.Min(wedges - 1,
                Mathf.FloorToInt(angle / (Mathf.PI * 2f / wedges)));
            int offset = region == GalacticRegion.Core ? 2 :
                region == GalacticRegion.Mids ? 14 : 38;
            return offset + wedge;
        }
        public string QuadrantName(Vector3 position)
        {
            position=JurisdictionAnchor(position);
            if(RawRegion(position)==GalacticRegion.FirstSector)return "Central";
            return position.z>=0?(position.x<0?"Alpha":"Beta"):(position.x<0?"Delta":"Gamma");
        }
        public static string RegionName(GalacticRegion region)
        {
            switch (region)
            {
                case GalacticRegion.FirstSector: return "FIRST SECTOR";
                case GalacticRegion.Core: return "THE CORE";
                case GalacticRegion.Mids: return "THE MIDS";
                default: return "THE RIM";
            }
        }
        public sealed class Body
        {
            public BodyKind Kind;
            public StellarType StarType;
            public char PlanetClass;
            public int StationVisualType;
            public StationArchetype StationType;
            public PirateOutfit Outfit;
            // A Freeport's station, added and removed during play (FreeportStations.cs).
            public bool Freeport;
            // 0 = uncolonized; 1-5 = development level. Station.Parent references this body.
            public int ColonyLevel;
            // System summary, populated on the star after procedural station placement.
            public int PlanetCount, ColonyCount, StationCount, UniComAuthority;
            public int OrdinaryStationCount, PirateHavenCount;
            public Transform ArtworkVisual;
            public Sprite ArtworkSprite;
            public SpriteRenderer ShadowRenderer;
            public SpriteRenderer ColonyLightsRenderer;
            public Material SurfaceMaterial;
            public Material ColonyLightsMaterial;
            public Vector3 Position;
            public float Radius;
            // Size used to lay out the galaxy; planets and moons end up smaller.
            public float LayoutRadius;
            public int SystemIndex;
            public string Name;
            public Body Parent;
            public float OrbitRadius;
            public Color Tint;
        }

        public Body AddJumpBridge(Vector3 position, int system, string name)
        {
            // A navigational structure, not a celestial obstacle.
            return Add(BodyKind.JumpBridge, position, 8f, system, name, null,
                new Color(0.25f, 0.90f, 1f));
        }

        public Body AddWormhole(Vector3 position, string name)
        {
            var body = new Body { Kind = BodyKind.Wormhole, Position = position, Radius = 12.5f,
                SystemIndex = -1, Name = name, Tint = new Color(.72f,.55f,1f) };
            Bodies.Add(body);
            return body;
        }

        public readonly List<Body> Bodies = new List<Body>();
        public readonly List<Body> Stars = new List<Body>();
        private readonly List<Body> protostarSystems=new List<Body>();
        private readonly List<float> systemRadii = new List<float>();
        // Use the same protected system envelope for map and jurisdiction.
        public Vector3 JurisdictionAnchor(Vector3 position)
        {
            int best=-1;float nearest=float.PositiveInfinity;
            for(int i=0;i<systemRadii.Count;i++){
                float d=(Stars[i].Position-position).sqrMagnitude;
                if(d<=systemRadii[i]*systemRadii[i]&&d<nearest){best=i;nearest=d;}
            }
            return best>=0?Stars[best].Position:position;
        }
        public float SystemRadius(int index) =>
            index >= 0 && index < systemRadii.Count ? systemRadii[index] : 23000f;
        public void FinalizeSystemBoundaries()
        {
            systemRadii.Clear();
            for (int i = 0; i < Stars.Count; i++) systemRadii.Add(0f);
            foreach (var body in Bodies)
            {
                if (body.Kind == BodyKind.Wormhole || body.Kind == BodyKind.Star) continue;
                // Include the full orbital envelope of moons, not just their current position.
                float extent = body.LayoutRadius;
                Body current = body;
                while (current.Parent != null)
                {
                    extent += current.OrbitRadius;
                    current = current.Parent;
                }
                extent=Mathf.Max(extent,Vector3.Distance(body.Position,Stars[body.SystemIndex].Position)+body.LayoutRadius);
                systemRadii[body.SystemIndex] = Mathf.Max(systemRadii[body.SystemIndex], extent);
            }
            for (int i = 0; i < systemRadii.Count; i++)
                systemRadii[i] = Mathf.Max(Stars[i].Radius, systemRadii[i]) + 5000f;
        }
        public Vector3 PlayerStart { get; private set; }
        public Rect Bounds { get; }
        public int RequestedStarCount { get; }
        private const float MinimumStarSeparation = 69000f;
        private readonly Transform parent;
        private CelestialArtCatalog artCatalog;
        // A fresh seed for every new galaxy. Persist GalaxySeed with the
        // eventual multiplayer world save to reconstruct that same galaxy.
        public int GalaxySeed { get; }
        private readonly System.Random rng;
        private readonly HashSet<string> usedStarNames = new HashSet<string>();
        private static readonly string[] StarPrefixes = { "Al", "Bel", "Can", "Den", "Eri", "Hyd", "Ith", "Kal", "Lyr", "Mer", "Nor", "Ori", "Pha", "Rhe", "Ser", "Tal", "Vel", "Xan", "Zer", "Ald", "Cor", "Dra", "Fen", "Hel", "Pra" };
        private static readonly string[] StarSuffixes = { "ara", "ion", "is", "os", "eth", "ora", "en", "ius", "ax", "eon", "aris", "eron", "ila", "or", "yra" };
        private static string Roman(int n)
        {
            string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
            return n >= 1 && n <= numerals.Length ? numerals[n - 1] : n.ToString();
        }
        private string GenerateStarName()
        {
            for (int attempt = 0; attempt < 200; attempt++)
            {
                string name = StarPrefixes[rng.Next(StarPrefixes.Length)] +
                    StarSuffixes[rng.Next(StarSuffixes.Length)];
                if (usedStarNames.Add(name)) return name;
            }
            string fallback = "Uncharted-" + usedStarNames.Count;
            usedStarNames.Add(fallback);
            return fallback;
        }
        private readonly Dictionary<BodyKind, Color> palette = new Dictionary<BodyKind, Color>();

        public GalaxyChunkPrototype(Transform parent, int? seed = null, int starCount = 21)
        {
            this.parent = parent;
            RequestedStarCount = Mathf.Clamp(starCount, 1, 1000);
            // Preserve the original square's placement area as a circular disc,
            // scaling with star count while maintaining comparable system density.
            SectorOuterRadius = 202500f * Mathf.Sqrt(4f / Mathf.PI) *
                Mathf.Sqrt(Mathf.Max(1f, RequestedStarCount / 21f));
            float extent = SectorOuterRadius * 1.12f;
            Bounds = new Rect(-extent, -extent, extent * 2f, extent * 2f);
            GalaxySeed = seed ?? System.Security.Cryptography.RandomNumberGenerator.GetInt32(
                int.MinValue, int.MaxValue);
            rng = new System.Random(GalaxySeed);
        }
        private float RandomRange(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        public void Generate()
        {
            Debug.Log("UniCom galaxy seed: " + GalaxySeed);
            palette[BodyKind.Star] = new Color(1f, 0.75f, 0.18f);
            palette[BodyKind.RockyPlanet] = new Color(0.52f, 0.43f, 0.35f);
            palette[BodyKind.GasGiant] = new Color(0.74f, 0.48f, 0.29f);
            palette[BodyKind.Moon] = new Color(0.60f, 0.62f, 0.66f);
            palette[BodyKind.Station] = new Color(0.53f, 0.55f, 0.58f);

            artCatalog = Resources.Load<CelestialArtCatalog>("UniComCelestialArt");
            if (artCatalog == null)
                Debug.LogWarning("UniCom: celestial artwork catalog unavailable; using colored discs.");
            // Sector 001 is deliberately authored and fixed at the galactic origin.
            var home = AddStar(Vector3.zero, 0, "Unity", StellarType.YellowG);
            Body secondRocky = null;
            Body firstGiant = null;
            for (int p = 0; p < 5; p++)
            {
                bool giant = p >= 3;
                float orbit = (1100f + p * 800f) * 5f;
                float angle = (25f + p * 67f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * orbit, 0f, Mathf.Sin(angle) * orbit);
                Color? tint = p == 1 ? new Color(0.20f, 0.48f, 0.90f) : (Color?)null;
                var planet = Add(giant ? BodyKind.GasGiant : BodyKind.RockyPlanet, pos,
                    giant ? 266f : 133f, 0, p == 1 ? "Unity Prime" : "Unity " + Roman(p + 1), home, tint);
                if (p == 1)
                {
                    secondRocky = planet;
                    // The capital is always Class M, with matching artwork.
                    SetPlanetBiome(planet, 'M');
                }
                if (p == 3) firstGiant = planet;
            }
            var homeMoon = Add(BodyKind.Moon, firstGiant.Position + new Vector3(1200f, 0f, 0f),
                133f, 0, "Unity IV-b", firstGiant);

            // Generate the requested number of systems, including the authored capital.
            // Keep the minimum spacing while expanding the galactic bounds.
            // Star types use their own seeded stream, apart from the layout RNG.
            // The fixed home star is deliberately G-type.
            var stellarRng = new System.Random(unchecked(GalaxySeed ^ 0x51A7E11));
            StellarType[] stellarTypes = ChooseStellarTypes(stellarRng);
            for (int i = 1; i < RequestedStarCount; i++)
            {
                Vector3 center = Vector3.zero;
                bool found = false;
                for (int attempt = 0; attempt < 20000; attempt++)
                {
                    // Uniform sampling by area (sqrt of radial random value).
                    float angle = RandomRange(0f, Mathf.PI * 2f);
                    float radius = SectorOuterRadius * Mathf.Sqrt(RandomRange(0f, 1f));
                    center = new Vector3(Mathf.Cos(angle) * radius, 0f,
                        Mathf.Sin(angle) * radius);
                    bool clear = true;
                    foreach (var existing in Stars)
                    {
                        if ((existing.Position - center).sqrMagnitude < MinimumStarSeparation * MinimumStarSeparation)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (!clear) continue;
                    found = true;
                    break;
                }
                if (!found)
                {
                    Debug.LogError("Unable to place all generated star systems without overlap.");
                    break;
                }
                StellarType type = stellarTypes[i];
                var star = AddStar(center, i, GenerateStarName(), type);
                int planetCount = rng.Next(2, 6);
                // Most blue giants have no planets; one in four has gas giants only, on inner orbits.
                bool blueGiant = type == StellarType.BlueGiant;
                if (blueGiant) planetCount = stellarRng.Next(4) == 0 ? stellarRng.Next(1, 3) : 0;
                for (int p = 0; p < planetCount; p++)
                {
                    bool giant = blueGiant || (type != StellarType.Protostar && p >= Mathf.Max(1, planetCount - 2));
                    float orbit = (1100f + p * 750f) * 5f;
                    float theta = RandomRange(0f, Mathf.PI * 2f);
                    var pos = center + new Vector3(Mathf.Cos(theta) * orbit, 0f, Mathf.Sin(theta) * orbit);
                    var planet = Add(giant ? BodyKind.GasGiant : BodyKind.RockyPlanet,
                        pos, giant ? 266f : 133f, i, star.Name + " " + Roman(p + 1), star);
                    if (!giant) continue;
                    int moons = rng.Next(0, 3);
                    for (int m = 0; m < moons; m++)
                    {
                        float moonOrbit = (480f + m * 350f) * 2.5f;
                        for (int attempt = 0; attempt < 16; attempt++)
                        {
                            float thetaMoon = RandomRange(0f, Mathf.PI * 2f);
                            var moonPos = pos + new Vector3(Mathf.Cos(thetaMoon) * moonOrbit, 0f,
                                Mathf.Sin(thetaMoon) * moonOrbit);
                            if (!Clearance(moonPos, 133f, 20f)) continue;
                            Add(BodyKind.Moon, moonPos, 133f, i, planet.Name + "-" + (char)('b' + m), planet);
                            break;
                        }
                    }
                }
            }

        }

        // Blue giants, neutron stars and protostars come in set numbers for the galaxy's size.
        // Every other system is main sequence (M, K, G), a red giant or a white dwarf.
        private StellarType[] ChooseStellarTypes(System.Random random)
        {
            var types = new StellarType[RequestedStarCount];
            var open = new List<int>();
            for (int i = 1; i < types.Length; i++)
            {
                double roll = random.NextDouble() * 0.95;
                types[i] = roll < 0.55 ? StellarType.RedM
                    : roll < 0.80 ? StellarType.OrangeK
                    : roll < 0.90 ? StellarType.YellowG
                    : roll < 0.925 ? StellarType.RedGiant
                    : StellarType.WhiteDwarf;
                open.Add(i);
            }
            int fewest = RequestedStarCount > 250 ? 2 : 1;
            int most = RequestedStarCount > 250 ? 4 : RequestedStarCount > 100 ? 2 : 1;
            foreach (var rare in new[] { StellarType.BlueGiant, StellarType.Neutron, StellarType.Protostar })
                for (int count = random.Next(fewest, most + 1); count > 0 && open.Count > 0; count--)
                {
                    int pick = random.Next(open.Count);
                    types[open[pick]] = rare;
                    open.RemoveAt(pick);
                }
            return types;
        }

        private JumpNetworkPrototype colonyNetwork;
        private bool AllowsColonies(int system) =>
            system==0 || (colonyNetwork!=null && system>=0 &&
                system<colonyNetwork.Degree.Length &&
                (colonyNetwork.Degree[system]>0 || settledCutOffSystems.Contains(system)) &&
                !IsNaturallyIsolated(Stars[system].StarType));

        private static bool IsSettlementBiome(char planetClass) =>
            planetClass != 'Y' && planetClass != ProtoplanetClass;

        private void AssignNetworkStarNames(JumpNetworkPrototype network)
        {
            // Separate RNG preserves the seeded physical galaxy layout.
            var names=new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "Unity" };
            var namingRandom=new System.Random(unchecked(GalaxySeed ^ 0x4E414D45));
            for(int i=1;i<Stars.Count;i++)
            {
                string old=Stars[i].Name;
                string name;
                if(network.Degree[i]==0)name="Uncharted-"+i.ToString("D3");
                else if(!old.StartsWith("Uncharted-") && names.Add(old))name=old;
                else
                {
                    do name=ThreePartStarName(namingRandom);
                    while(!names.Add(name));
                }
                RenameSystem(i,name);
            }
        }

        private static string ThreePartStarName(System.Random random) =>
            StarPrefixes[random.Next(StarPrefixes.Length)] +
            StarSuffixes[random.Next(StarSuffixes.Length)] +
            StarSuffixes[random.Next(StarSuffixes.Length)];

        // Renames the star and everything named after it.
        private void RenameSystem(int system,string name)
        {
            var star=Stars[system];
            string old=star.Name;
            if(old==name)return;
            foreach(var body in Bodies)
            {
                if(body.SystemIndex!=system)continue;
                string previous=body.Name;
                body.Name=body==star?name:name+previous.Substring(old.Length);
                if(body.ArtworkVisual!=null)body.ArtworkVisual.name=body.Name+" Artwork";
            }
        }

        private void GenerateSystemAuthority(JumpNetworkPrototype network)
        {
            var development=new int[Stars.Count];
            // A generic station is part of its colony and adds nothing to authority.
            var genericStations=new int[Stars.Count];
            foreach(var star in Stars)
                star.PlanetCount=star.ColonyCount=star.StationCount=star.OrdinaryStationCount=star.PirateHavenCount=0;
            foreach(var body in Bodies)
            {
                if(body.SystemIndex<0 || body.SystemIndex>=Stars.Count)continue;
                var star=Stars[body.SystemIndex];
                if(body.Kind==BodyKind.RockyPlanet || body.Kind==BodyKind.GasGiant)star.PlanetCount++;
                if(body.Kind==BodyKind.Station)
                {
                    star.StationCount++;
                    if(IsGenericStation(body.StationType))genericStations[body.SystemIndex]++;
                    if(body.StationType==StationArchetype.PirateHaven)star.PirateHavenCount++;
                    else if(!IsOutlawStation(body.StationType))star.OrdinaryStationCount++;
                }
                if((body.Kind==BodyKind.RockyPlanet || body.Kind==BodyKind.Moon) && body.ColonyLevel>0)
                {star.ColonyCount++;development[body.SystemIndex]+=body.ColonyLevel;}
            }
            for(int i=0;i<Stars.Count;i++)
            {
                var star=Stars[i];
                if(i==0){star.UniComAuthority=10;continue;}
                // Cut-off systems have UniCom authority only if they are settled.
                if((network.Degree[i]==0 && star.ColonyCount==0) || IsNaturallyIsolated(star.StarType)){star.UniComAuthority=0;continue;}
                var region=GetRegion(star.Position);
                int low=region==GalacticRegion.Rim?1:region==GalacticRegion.Mids?4:8;
                int high=region==GalacticRegion.Rim?4:region==GalacticRegion.Mids?8:10;
                float infrastructure=Mathf.Clamp01((Mathf.Max(0,network.Degree[i]-1)*1.5f+
                    star.ColonyCount+development[i]*.5f+(star.StationCount-genericStations[i])*1.5f)/14f);
                star.UniComAuthority=Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(low,high,infrastructure)),low,high);
            }
        }

        private static string TripTime(float seconds)
        {
            int total = Mathf.RoundToInt(seconds);
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        // Runs after placement, which does not depend on type, and before Pirate Havens exist.
        private StationAllocation.Result AssignStationArchetypes(JumpNetworkPrototype network)
        {
            var stations = new List<Body>();
            var sites = new List<StationAllocation.Site>();
            foreach (var body in Bodies)
            {
                if (body.Kind != BodyKind.Station || IsUnityStation(body)) continue;
                Body host = body.Parent;
                stations.Add(body);
                sites.Add(new StationAllocation.Site
                {
                    System = body.SystemIndex, Position = body.Position, PlanetClass = host.PlanetClass,
                    GasGiantMoon = OrbitsGasGiant(host.Kind, host.Parent),
                    ShipyardKey = (uint)StableArtHash(host.SystemIndex, host.Name, 103),
                    TypeKey = (uint)StableArtHash(host.SystemIndex, host.Name, 97)
                });
            }
            var positions = new List<Vector3>();
            foreach (var star in Stars) positions.Add(star.Position);
            var bridges = new List<Vector2Int>();
            foreach (var link in network.Connections) bridges.Add(new Vector2Int(link.From, link.To));
            StationAllocation.Result result = StationAllocation.Allocate(positions, bridges, sites);
            for (int i = 0; i < stations.Count; i++)
            {
                stations[i].StationType = result.Types[i];
                SetStationVisualType(stations[i], 0);
            }
            return result;
        }

        public void GenerateColoniesAndStations(JumpNetworkPrototype network)
        {
            colonyNetwork=network;
            AssignNetworkStarNames(network);
            Body secondRocky=Bodies.Find(body=>body.SystemIndex==0 && body.Name=="Unity Prime");
            foreach(var body in Bodies)
            {
                if(body.Kind!=BodyKind.RockyPlanet && body.Kind!=BodyKind.Moon)continue;
                bool establishesColony=((uint)StableArtHash(body.SystemIndex,body.Name,101)%100u)<50u;
                body.ColonyLevel=!AllowsColonies(body.SystemIndex) || !IsSettlementBiome(body.PlanetClass) ? 0 :
                    body==secondRocky ? 5 : establishesColony ? RollColonyLevel(body) : 0;
                CreateColonyOverlays(body);
            }

            // Every colony rolls its own station chance. Multiple stations in a
            // system are valid; the station's Parent is the economic colony.
            var colonies = new List<Body>();
            foreach (var body in Bodies)
                if (body.ColonyLevel > 0) colonies.Add(body);
            foreach (var colony in colonies)
                PlaceColonyStation(colony);

            StationAllocation.Result stationChoice=AssignStationArchetypes(network);
            // Added after types are assigned, so the specialized stations are unaffected.
            AddGenericStations(colonies);
            GenerateSystemAuthority(network);
            GeneratePirateHavens(network);
            SettleCutOffSystems(network);
            // Again, to count the new colonies and stations and give them authority.
            GenerateSystemAuthority(network);
            // Summarize actual generated bodies after station placement, not
            // probabilistic targets. Level 0 is uncolonized and excluded.
            int rockyPlanets = 0;
            int gasGiants = 0;
            int generatedMoonCount = 0;
            foreach (var body in Bodies)
            {
                if (body.Kind == BodyKind.RockyPlanet) rockyPlanets++;
                else if (body.Kind == BodyKind.GasGiant) gasGiants++;
                else if (body.Kind == BodyKind.Moon) generatedMoonCount++;
            }
            Debug.Log(string.Format(
                "UniCom celestial bodies | Planets: {0} (Rocky: {1}, Gas giants: {2}) | Moons: {3}",
                rockyPlanets + gasGiants, rockyPlanets, gasGiants, generatedMoonCount));

            int[] colonyCounts = new int[6];
            int stationCount = 0;
            foreach (var body in Bodies)
            {
                if (body.Kind == BodyKind.Station)
                    stationCount++;
                else if ((body.Kind == BodyKind.RockyPlanet ||
                          body.Kind == BodyKind.Moon) &&
                         body.ColonyLevel >= 1 && body.ColonyLevel <= 5)
                    colonyCounts[body.ColonyLevel]++;
            }
            int totalColonies = 0;
            for (int level = 1; level <= 5; level++)
                totalColonies += colonyCounts[level];
            Debug.Log(string.Format(
                "UniCom generation summary | Stations: {0} | Colonies: {1} " +
                "(L1: {2}, L2: {3}, L3: {4}, L4: {5}, L5: {6})",
                stationCount, totalColonies, colonyCounts[1], colonyCounts[2],
                colonyCounts[3], colonyCounts[4], colonyCounts[5]));

            int[] stationTypes = new int[StationArchetypeNames.Length];
            foreach (var body in Bodies)
                if (body.Kind == BodyKind.Station)
                    stationTypes[(int)body.StationType]++;
            var stationReport = new System.Text.StringBuilder("UniCom station archetypes:");
            for (int i = 0; i < stationTypes.Length; i++)
                stationReport.Append(" | ").Append(IsGenericStation((StationArchetype)i) ?
                        "Colony / Frontier Station" : StationArchetypeNames[i])
                    .Append(": ").Append(stationTypes[i]);
            Debug.Log(stationReport.ToString());
            Debug.Log(string.Format(
                "UniCom Commercial Hub access (estimated trip from ordinary stations) | Typical: {0} | Worst: {1}",
                TripTime(stationChoice.TypicalHubSeconds), TripTime(stationChoice.WorstHubSeconds)));

            Debug.Log("UniCom generated " + Stars.Count + " / " +
                RequestedStarCount + " requested star systems.");
            // Begin near Unity Prime rather than on the system outskirts.
            // Try positions around its orbit until one clears nearby bodies/stations.
            const float spawnRadius = 420f;
            bool spawnFound = false;
            for (int attempt = 0; attempt < 72 && !spawnFound; attempt++)
            {
                float angle = (45f + attempt * 137.50776f) * Mathf.Deg2Rad;
                Vector3 candidate = secondRocky.Position +
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnRadius;
                if (!Clearance(candidate, 5f, 20f)) continue;
                PlayerStart = candidate;
                spawnFound = true;
            }
            if (!spawnFound)
            {
                Debug.LogWarning("No clear spawn near Unity Prime; using safe Sector 001 fallback.");
                PlayerStart = new Vector3(21500f, 0f, 0f);
                if (!Clearance(PlayerStart, 5f, 10f))
                    PlayerStart = new Vector3(0f, 0f, -21500f);
            }
            ApplyBodySizes();
        }

        // A colony's own chance of a specialized station. Its type is given later.
        private void PlaceColonyStation(Body colony)
        {
            int chance = colony.ColonyLevel >= 3 ? 100 :
                colony.ColonyLevel == 2 ? 50 : 25;
            int roll = (int)((uint)StableArtHash(colony.SystemIndex, colony.Name, 73) % 100u);
            if (roll >= chance) return;
            AddColonyStation(colony);
        }

        // Every colony without a specialized station has a generic one.
        private void AddGenericStations(List<Body> colonies)
        {
            var served = new HashSet<Body>();
            foreach (var body in Bodies)
                if (body.Kind == BodyKind.Station) served.Add(body.Parent);
            foreach (var colony in colonies)
                if (!served.Contains(colony))
                    AddColonyStation(colony, StationArchetype.FrontierStation);
        }

        // FrontierStation is the generic type; it goes by "Colony Station" in connected systems.
        public static bool IsGenericStation(StationArchetype type)
            => type == StationArchetype.FrontierStation;

        public string StationTypeName(Body station)
            => IsGenericStation(station.StationType) && !settledCutOffSystems.Contains(station.SystemIndex)
                ? "Colony Station" : StationArchetypeNames[(int)station.StationType];

        private void AddColonyStation(Body colony, StationArchetype? archetype = null)
        {
            // Sample different orbital bearings to avoid nearby moons/planets.
            float initialAngle = (uint)StableArtHash(colony.SystemIndex, colony.Name, 79) % 360u;
            bool placed = false;
            for (int attempt = 0; attempt < 72 && !placed; attempt++)
                placed = AddStation(colony, colony.SystemIndex, colony.Name + " Station",
                    initialAngle + attempt * 137.50776f, (attempt / 24) * 110f, archetype);
            if (!placed)
                Debug.LogWarning("Could not place station around " + colony.Name);
        }

        // Independent placement stream: ordinary stars, colonies and stations keep
        // their original seeded generation. An outlaw station is not a colony.
        private static readonly string[] PirateHavenNames =
        {
            "Blackwake Station", "Deadfall Station", "Widow's Watch Station", "Redoubt Station",
            "Grimhook Station", "Razorwind Station", "Blackglass Station", "Duskspire Station",
            "Raven's Rest Station", "Ashen Crown Station", "Iron Wraith Station", "Last Light Station",
            "Port Malice", "Port Cutlass", "Port Revenant", "Port Scourge", "Port Vengeance",
            "Port Blackthorn", "Port Ransom", "Port Gallows", "Port Corsair", "Port Nightfall",
            "Port Dagger", "Port Ruin",
            "Blackwater", "Gravesend", "Bloodwake", "Freehold", "Hellmouth", "Wraithhold",
            "Gallowsreach", "Deadlock", "Nevermore", "Riftwatch", "Dreadmoor", "Roguehaven",
            "The Noose", "The Sunder", "The Hollow", "The Devil's Anchorage",
            "Fort Misfortune", "Smuggler's Rest", "The Broken Crown", "Traitor's Reach",
            "Widow's Run", "Dead Man's Reach", "The Last Refuge", "The Gilded Skull"
        };

        private void GeneratePirateHavens(JumpNetworkPrototype network)
        {
            // Every galaxy size has one Haven per Pirate Outfit.
            const int target=3;
            var random=new System.Random(unchecked(GalaxySeed ^ 0x50495241));
            // Keep names independent of the orbital and system-selection rolls.
            var nameRandom=new System.Random(unchecked(GalaxySeed ^ 0x48415645));
            // Shuffle a separate outfit roster; assignment cannot perturb placement
            // or name rolls, and successful placements cannot duplicate outfits.
            var outfitRandom=new System.Random(unchecked(GalaxySeed ^ 0x4F555446));
            var outfits=new[]{PirateOutfit.JollyRogers,PirateOutfit.Reavers,PirateOutfit.VoidAngels};
            for(int i=outfits.Length-1;i>0;i--)
            {
                int j=outfitRandom.Next(i+1);
                var swap=outfits[i];outfits[i]=outfits[j];outfits[j]=swap;
            }
            var availableNames=new List<string>(PirateHavenNames);
            var usedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var body in Bodies)usedNames.Add(body.Name);
            availableNames.RemoveAll(name=>usedNames.Contains(name));
            // Havens sit in the outer half: more than half the galaxy's radius from the centre.
            float innerLimit=SectorOuterRadius*.5f;
            var hosts=new Dictionary<int,List<Body>>();
            foreach(var body in Bodies)
            {
                int system=body.SystemIndex;
                if(system<=0 || system>=Stars.Count || network.Degree[system]!=0 ||
                    Stars[system].UniComAuthority!=0 || Stars[system].ColonyCount!=0 ||
                    Stars[system].StationCount!=0 || IsNaturallyIsolated(Stars[system].StarType) ||
                    body.ColonyLevel!=0 || !IsSettlementBiome(body.PlanetClass) ||
                    (body.Kind!=BodyKind.RockyPlanet && body.Kind!=BodyKind.Moon))continue;
                if(new Vector2(Stars[system].Position.x,Stars[system].Position.z).magnitude<=innerLimit)continue;
                if(!hosts.TryGetValue(system,out var list))
                    hosts.Add(system,list=new List<Body>());
                list.Add(body);
            }

            var candidates=new List<int>(hosts.Keys);
            candidates.Sort();
            // Seeded shuffle also supplies deterministic tie breaks and initial
            // placement. Subsequent stations maximize nearest-system distance.
            for(int i=candidates.Count-1;i>0;i--)
            {
                int j=random.Next(i+1);
                int swap=candidates[i];candidates[i]=candidates[j];candidates[j]=swap;
            }
            var placed=new List<int>();
            while(placed.Count<target && candidates.Count>0)
            {
                int best=-1;
                float bestDistance=-1f;
                foreach(int system in candidates)
                {
                    float distance=float.PositiveInfinity;
                    foreach(int other in placed)
                        distance=Mathf.Min(distance,(Stars[system].Position-Stars[other].Position).sqrMagnitude);
                    if(best<0 || distance>bestDistance){best=system;bestDistance=distance;}
                }
                candidates.Remove(best);
                var options=hosts[best];
                int nameIndex=nameRandom.Next(availableNames.Count);
                string havenName=availableNames[nameIndex];
                PirateOutfit outfit=outfits[placed.Count];
                int start=random.Next(options.Count);
                bool success=false;
                for(int h=0;h<options.Count && !success;h++)
                {
                    var host=options[(start+h)%options.Count];
                    float angle=(float)(random.NextDouble()*360);
                    for(int attempt=0;attempt<72 && !success;attempt++)
                        success=AddStation(host,best,havenName,angle+attempt*137.50776f,
                            (attempt/24)*110f,StationArchetype.PirateHaven,outfit);
                }
                if(!success)continue;
                availableNames.RemoveAt(nameIndex);
                placed.Add(best);
                // Count in the normal map/filter summary without adding authority
                // or development to the host system.
                Stars[best].StationCount++;
                Stars[best].PirateHavenCount++;
                Debug.Log("UniCom Pirate Haven: "+havenName+" | "+PirateOutfitName(outfit)+" | "+Stars[best].Name+" | "+RegionName(RawRegion(Stars[best].Position)));
            }
            if(placed.Count!=target)
            {
                var missing=new List<string>();
                for(int i=placed.Count;i<outfits.Length;i++)missing.Add(PirateOutfitName(outfits[i]));
                Debug.LogWarning("UniCom Pirate Haven generation: "+placed.Count+"/"+target+
                    "; not enough eligible isolated systems or clear orbits. Missing outfits: "+string.Join(", ",missing));
            }
            else Debug.Log("UniCom Pirate Haven generation: "+placed.Count+"/"+target);
        }

        // Runtime-only development controls. These deliberately do not regenerate
        // stations, change the galaxy seed, or affect future economic simulation.
        public static bool IsUnityStation(Body body)
        {
            return body != null && body.Kind == BodyKind.Station &&
                body.Name == "Unity Stardock" && body.SystemIndex == 0;
        }

        public static bool IsOutlawStation(StationArchetype type)
            => type == StationArchetype.PirateHaven || type == StationArchetype.BanditOutpost;

        // Explicit mapping prevents ordinary stations from choosing outlaw artwork.
        private static string StationSpriteName(StationArchetype type)
        {
            switch(type)
            {
                case StationArchetype.MiningStation: return "Station_Mining";
                case StationArchetype.VolatileExtractionPlant: return "Station_Volatile";
                case StationArchetype.ManufacturingFacility: return "Station_Manufacturing";
                case StationArchetype.HighTechManufacturingFacility: return "Station_Hightech";
                case StationArchetype.FuelRefinery: return "Station_Fuel";
                case StationArchetype.AgriculturalStation: return "Station_Agriculture";
                case StationArchetype.Shipyard: return "Station_Shipyard";
                case StationArchetype.ResearchOutpost: return "Station_Research";
                case StationArchetype.CommercialHub: return "Station_Commercial";
                case StationArchetype.TerminusStation: return "Station_Unicom";
                case StationArchetype.FrontierStation: return "Station_Generic_1";
                default: return null;
            }
        }

        private static readonly Dictionary<StationArchetype,Sprite[]> stationArtPools =
            new Dictionary<StationArchetype,Sprite[]>();

        private static Sprite[] StationSprites(Body body)
        {
            if(body==null||body.Kind!=BodyKind.Station)return Array.Empty<Sprite>();
            StationArchetype type=IsUnityStation(body)?StationArchetype.TerminusStation:body.StationType;
            if(stationArtPools.TryGetValue(type,out var cached))return cached;
            var sprites=new List<Sprite>();
            if(IsOutlawStation(type))
            {
                foreach(var sprite in Resources.LoadAll<Sprite>("Stations"))
                    if(sprite!=null&&sprite.name.StartsWith("Station_Outlaw_",StringComparison.Ordinal))
                        sprites.Add(sprite);
                sprites.Sort((x,y)=>string.CompareOrdinal(x.name,y.name));
            }
            else
            {
                string name=StationSpriteName(type);
                if(name!=null)
                {
                    var sprite=Resources.Load<Sprite>("Stations/"+name);
                    if(sprite!=null)sprites.Add(sprite);
                }
            }
            if(sprites.Count==0)Debug.LogWarning("No station sprite found for "+type+".");
            return stationArtPools[type]=sprites.ToArray();
        }

        public string[] StationVisualNames(Body body)
        {
            Sprite[] sprites=StationSprites(body);
            var names=new string[sprites.Length];
            for(int i=0;i<sprites.Length;i++)names[i]=sprites[i].name.Replace('_',' ');
            return names;
        }

        public void SetStationVisualType(Body body,int index)
        {
            if(body==null||body.Kind!=BodyKind.Station||IsUnityStation(body))return;
            Sprite[] sprites=StationSprites(body);
            if(index<0||index>=sprites.Length||body.ArtworkVisual==null)return;
            var renderer=body.ArtworkVisual.GetComponent<SpriteRenderer>();
            if(renderer==null)return;
            body.StationVisualType=index;
            body.ArtworkSprite=sprites[index];
            renderer.sprite=sprites[index];
            float size=Mathf.Max(0.01f,Mathf.Max(sprites[index].bounds.size.x,sprites[index].bounds.size.y));
            body.ArtworkVisual.localScale=Vector3.one*(2f*body.Radius/size);
            DiffuseSpriteShadow.RefreshStation(renderer);
        }

        public void SetPlanetBiome(Body body, char planetClass)
        {
            if (body == null || (body.Kind != BodyKind.RockyPlanet &&
                body.Kind != BodyKind.Moon) || artCatalog == null) return;
            if (body.PlanetClass == ProtoplanetClass || planetClass == ProtoplanetClass) return;
            Sprite[] pool = artCatalog.PlanetPool(planetClass);
            if (pool == null || pool.Length == 0) return;
            body.PlanetClass = planetClass;
            Sprite sprite = pool[(int)((uint)StableArtHash(body.SystemIndex, body.Name, 31) %
                (uint)pool.Length)];
            if (body.ArtworkVisual == null) return;
            var renderer = body.ArtworkVisual.GetComponent<SpriteRenderer>();
            if (renderer == null) return;
            body.ArtworkSprite = sprite;
            renderer.sprite = FullRect(sprite);
            float size = Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            body.ArtworkVisual.localScale = Vector3.one * (2f * body.Radius / size);
            if (body.ShadowRenderer != null && artCatalog.shadingMask != null)
            {
                float maskSize = Mathf.Max(0.01f, Mathf.Max(
                    artCatalog.shadingMask.bounds.size.x, artCatalog.shadingMask.bounds.size.y));
                body.ShadowRenderer.transform.localScale = Vector3.one * (size / maskSize);
            }
            if (body.ColonyLightsRenderer != null)
                body.ColonyLightsRenderer.sprite = FullRect(sprite);
        }

        public void SetColonyLevel(Body body, int level)
        {
            if (body == null || (body.Kind != BodyKind.RockyPlanet &&
                body.Kind != BodyKind.Moon)) return;
            body.ColonyLevel = !AllowsColonies(body.SystemIndex) || !IsSettlementBiome(body.PlanetClass) ? 0 : Mathf.Clamp(level, 0, 5);
            CreateColonyOverlays(body);
        }

        public void SetNightShadows(bool enabled)
        {
            foreach (var body in Bodies)
                if (body.ShadowRenderer != null)
                    body.ShadowRenderer.enabled = enabled;
        }

        private float colonyOverlayStrength = 0.80f;
        private float colonyEmissionStrength = 0.30f;
        public float ColonyOverlayStrength => colonyOverlayStrength;
        public float ColonyEmissionStrength => colonyEmissionStrength;

        public void SetColonyBlendSettings(float overlayStrength, float emissionStrength)
        {
            colonyOverlayStrength = Mathf.Clamp01(overlayStrength);
            colonyEmissionStrength = Mathf.Clamp01(emissionStrength);
            foreach (var body in Bodies)
            {
                if (body.SurfaceMaterial != null)
                    body.SurfaceMaterial.SetFloat("_OverlayStrength", colonyOverlayStrength);
                if (body.ColonyLightsMaterial != null)
                    body.ColonyLightsMaterial.SetFloat("_LightStrength", colonyEmissionStrength);
                if (body.ColonyLightsRenderer != null)
                    body.ColonyLightsRenderer.enabled =
                        body.ColonyLevel > 0 && colonyEmissionStrength > 0f;
            }
        }

        private void CreateColonyOverlays(Body body)
        {
            // Protoplanets use their own surface shader and cannot host colonies.
            if (body.PlanetClass == ProtoplanetClass) return;
            if (body.ArtworkVisual == null || body.ArtworkSprite == null ||
                artCatalog == null || artCatalog.colonyLevels == null) return;
            var planetRenderer = body.ArtworkVisual.GetComponent<SpriteRenderer>();
            if (planetRenderer == null || body.SurfaceMaterial == null) return;
            body.SurfaceMaterial.SetFloat("_ColonyCount", body.ColonyLevel);
            body.SurfaceMaterial.SetFloat("_OverlayStrength", colonyOverlayStrength);
            for (int level = 1; level <= 5; level++)
            {
                Sprite overlay = level <= artCatalog.colonyLevels.Length
                    ? artCatalog.colonyLevels[level - 1] : null;
                if (overlay != null)
                    body.SurfaceMaterial.SetTexture("_Colony" + level, overlay.texture);
            }

            if (body.ColonyLightsMaterial == null)
            {
                Shader shader = Shader.Find("UniCom/Colony Night Lights");
                if (shader == null)
                {
                    Debug.LogWarning("Missing UniCom/Colony Night Lights shader.");
                    return;
                }
                body.ColonyLightsMaterial = new Material(shader);
            }
            body.ColonyLightsMaterial.SetFloat("_ColonyCount", body.ColonyLevel);
            body.ColonyLightsMaterial.SetFloat("_LightStrength", colonyEmissionStrength);
            for (int level = 1; level <= 5; level++)
            {
                Sprite overlay = level <= artCatalog.colonyLevels.Length
                    ? artCatalog.colonyLevels[level - 1] : null;
                if (overlay != null)
                    body.ColonyLightsMaterial.SetTexture("_Colony" + level, overlay.texture);
            }
            if (body.ColonyLightsRenderer == null)
            {
                var lights = new GameObject("Colony Night Lights");
                lights.transform.SetParent(body.ArtworkVisual, false);
                lights.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                body.ColonyLightsRenderer = lights.AddComponent<SpriteRenderer>();
                body.ColonyLightsRenderer.sortingOrder = planetRenderer.sortingOrder + 2;
            }
            body.ColonyLightsRenderer.sprite = FullRect(body.ArtworkSprite);
            body.ColonyLightsRenderer.sharedMaterial = body.ColonyLightsMaterial;
            body.ColonyLightsRenderer.enabled = body.ColonyLevel > 0 && colonyEmissionStrength > 0f;
            RefreshDefocus(body);
        }

        private int RollColonyLevel(Body body)
        {
            GalacticRegion region = GetRegion(Stars[body.SystemIndex].Position);
            // Weights out of 1,000: Uncolonized, L1, L2, L3, L4, L5.
            // First Sector uses the developed Core distribution.
            int[] weights = region == GalacticRegion.Rim
                ? new[] { 450, 250, 180, 85, 30, 5 }
                : region == GalacticRegion.Mids
                    ? new[] { 200, 240, 240, 200, 90, 30 }
                    : new[] { 50, 170, 230, 300, 200, 50 };
            int roll = (int)((uint)StableArtHash(body.SystemIndex, body.Name, 67) % 1000u);
            int cumulative = 0;
            for (int level = 0; level < weights.Length; level++)
            {
                cumulative += weights[level];
                if (roll < cumulative) return level;
            }
            return 0;
        }

        private bool AddStation(Body host, int system, string name, float angleDegrees,
            float extraOrbit = 0f, StationArchetype? archetype = null, PirateOutfit outfit = PirateOutfit.None)
        {
            if (IsNaturallyIsolated(Stars[system].StarType)) return false;
            // Outlaw stations have no colonial host requirement; the separate
            // generator validates isolation, authority and host eligibility.
            if(!AllowsColonies(system) && (!archetype.HasValue || !IsOutlawStation(archetype.Value)))return false;
            float angle = angleDegrees * Mathf.Deg2Rad;
            float orbit = host.Radius + 115f + extraOrbit;
            var pos = host.Position + new Vector3(Mathf.Cos(angle) * orbit, 0f, Mathf.Sin(angle) * orbit);
            if (!Clearance(pos, 28f, 20f)) return false;
            bool capital = host.Name == "Unity Prime" && host.SystemIndex == 0;
            // Ordinary stations get their real type once all are placed (AssignStationArchetypes).
            StationArchetype type=capital?StationArchetype.TerminusStation:
                archetype??StationArchetype.MiningStation;
            // Frontier Stations are half the size of other stations.
            float radius=type==StationArchetype.FrontierStation?14f:28f;
            Body station=Add(BodyKind.Station,pos,radius,system,capital?"Unity Stardock":name,host,stationType:type);
            if(type==StationArchetype.PirateHaven)station.Outfit=outfit;
            return true;
        }

        private int StableArtHash(int system, string name, int salt)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = (hash ^ (uint)GalaxySeed) * 16777619u;
                hash = (hash ^ (uint)system) * 16777619u;
                hash = (hash ^ (uint)salt) * 16777619u;
                foreach (char c in name) hash = (hash ^ c) * 16777619u;
                return (int)hash;
            }
        }

        private Body Add(BodyKind kind, Vector3 position, float radius, int system, string name,
            Body parentBody, Color? customTint = null, StellarType stellarType = StellarType.YellowG,
            StationArchetype stationType = StationArchetype.MiningStation)
        {
            Color tint = customTint ?? palette[kind];
            var body = new Body
            {
                Kind = kind, StarType = stellarType, Position = position, Radius = radius, SystemIndex = system,
                LayoutRadius = radius,
                Name = name, Parent = parentBody, Tint = tint, StationType=stationType,
                OrbitRadius = parentBody == null ? 0f : Vector3.Distance(position, parentBody.Position)
            };
            Bodies.Add(body);
            if (kind == BodyKind.Star)
            {
                Stars.Add(body);
                if(stellarType==StellarType.Protostar)protostarSystems.Add(body);
            }
            // Deterministic classification and sprite choice do not consume the
            // galaxy-layout RNG; art changes cannot alter orbital generation.
            if (kind == BodyKind.RockyPlanet || kind == BodyKind.GasGiant ||
                kind == BodyKind.Moon)
            {
                StellarType hostType = Stars[system].StarType;
                string classes = hostType == StellarType.Neutron ? "DY" : "DHKLMOY";
                int classHash = StableArtHash(system, name, 17);
                body.PlanetClass = hostType == StellarType.Protostar ? ProtoplanetClass : kind == BodyKind.GasGiant ? 'J' :
                    classes[(int)((uint)classHash % (uint)classes.Length)];
                if(OrbitsGasGiant(kind,parentBody))
                    body.PlanetClass=GasGiantMoonClass(body.PlanetClass,system,name);
            }
            Sprite artwork = null;
            if(kind==BodyKind.Station)
            {
                Sprite[] sprites=StationSprites(body);
                if(sprites.Length>0)
                {
                    body.StationVisualType=IsOutlawStation(body.StationType)?
                        (int)((uint)StableArtHash(system,name,53)%(uint)sprites.Length):0;
                    artwork=sprites[body.StationVisualType];
                }
            }
            if (artCatalog != null)
            {
                if (kind == BodyKind.Star) artwork = artCatalog.Star(body.StarType);
                else if (kind == BodyKind.RockyPlanet || kind == BodyKind.GasGiant ||
                    kind == BodyKind.Moon)
                {
                    Sprite[] pool = artCatalog.PlanetPool(body.PlanetClass);
                    if (pool != null && pool.Length > 0)
                        artwork = pool[(int)((uint)StableArtHash(system, name, 31) %
                            (uint)pool.Length)];
                }
            }
            if (artwork != null)
            {
                var visual = new GameObject(name + " Artwork");
                visual.transform.SetParent(parent);
                visual.transform.position = position + Vector3.up * 0.03f;
                // SpriteRenderer faces the angled overhead camera; local up
                // points toward the top of the screen and galactic +Z.
                visual.transform.rotation = Quaternion.Euler(65f, 0f, 0f) *
                    Quaternion.Euler(0f, 180f, 0f);
                if(kind==BodyKind.Station && parentBody!=null)
                {
                    // Put stations on the flight plane so the artwork's +Y
                    // points at the projected host even at oblique camera angles.
                    Quaternion flat=Quaternion.Euler(90f,0f,0f)*Quaternion.Euler(0f,180f,0f);
                    Vector3 inward=parentBody.Position-position;
                    float yaw=Mathf.Atan2(inward.x,inward.z)*Mathf.Rad2Deg;
                    // Independent stable hash: no changes to the galaxy RNG stream.
                    float variation=IsUnityStation(body)?0f:
                        ((uint)StableArtHash(system,name,79)/(float)uint.MaxValue*2f-1f)*35f;
                    visual.transform.rotation=Quaternion.AngleAxis(yaw+variation,Vector3.up)*flat;
                }
                float scale = 2f * radius / Mathf.Max(0.01f,
                    Mathf.Max(artwork.bounds.size.x, artwork.bounds.size.y));
                visual.transform.localScale = Vector3.one * (IsUnityStation(body) ? scale * 1.5f : scale);
                body.ArtworkVisual = visual.transform;
                body.ArtworkSprite = artwork;
                var renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = artwork;
                renderer.color = Color.white;
                if (body.PlanetClass == ProtoplanetClass)
                {
                    if (protoplanetMaterial == null)
                    {
                        Shader shader = Resources.Load<Shader>("FX/Protoplanet");
                        if (shader != null) protoplanetMaterial = new Material(shader);
                    }
                    if (protoplanetMaterial != null) renderer.sharedMaterial = protoplanetMaterial;
                }
                if(IsOffsetPlanet(kind))
                {
                    renderer.sortingOrder=-100;
                    ApplyPlanetSurface(body,renderer);
                }
                if(kind==BodyKind.Station)DiffuseSpriteShadow.RefreshStation(renderer);
                if (kind != BodyKind.Star && kind != BodyKind.Station && body.PlanetClass != ProtoplanetClass &&
                    artCatalog != null && artCatalog.shadingMask != null)
                {
                    var shade = new GameObject("Stellar Shading");
                    shade.transform.SetParent(visual.transform, false);
                    shade.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                    var shadeRenderer = shade.AddComponent<SpriteRenderer>();
                    body.ShadowRenderer = shadeRenderer;
                    shadeRenderer.sprite = artCatalog.shadingMask;
                    Shader multiplyShader = Shader.Find("UniCom/Planet Shading Multiply");
                    if (multiplyShader != null)
                        shadeRenderer.sharedMaterial = new Material(multiplyShader);
                    else
                        Debug.LogError("Missing UniCom/Planet Shading Multiply shader; planetary lighting disabled.");
                    shadeRenderer.enabled = multiplyShader != null;
                    shadeRenderer.sortingOrder = renderer.sortingOrder + 1;
                    float maskSize = Mathf.Max(0.01f,
                        Mathf.Max(artCatalog.shadingMask.bounds.size.x,
                            artCatalog.shadingMask.bounds.size.y));
                    shade.transform.localScale = Vector3.one *
                        (Mathf.Max(artwork.bounds.size.x, artwork.bounds.size.y) / maskSize);
                    Vector3 towardStar = Stars[system].Position - position;
                    // Convert the world-space light vector to the artwork plane.
                    // This accounts for the artwork's X tilt and 180-degree Y flip.
                    Vector3 localLight = visual.transform.InverseTransformDirection(towardStar);
                    float lightAngle = Mathf.Atan2(localLight.x, localLight.y) * Mathf.Rad2Deg;
                    // The mask's bright hemisphere points up (+Y) at zero rotation.
                    shade.transform.localRotation = Quaternion.Euler(0f, 0f, -lightAngle);
                }
            }
            else if (kind != BodyKind.JumpBridge)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = name;
                disc.transform.SetParent(parent);
                disc.transform.position = position + Vector3.down * (IsOffsetPlanet(kind)?2f:.12f);
                disc.transform.localScale = new Vector3(radius * 2f, 0.12f, radius * 2f);
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                var material = new Material(shader);
                material.color = tint;
                disc.GetComponent<Renderer>().sharedMaterial = material;
                UnityEngine.Object.Destroy(disc.GetComponent<Collider>());
            }
            return body;
        }

        public bool IsInsideSolarSystem(Vector3 position)
        {
            for (int i = 0; i < Stars.Count; i++)
                if ((Stars[i].Position - position).sqrMagnitude <=
                    SystemRadius(i) * SystemRadius(i))
                    return true;
            return false;
        }

        // Experimental physical gravity well: 2.5 times the body's diameter from its center.
        // FlightRoute intentionally retains its existing 3x planning/clearance radius.
        // The Sensor overlay uses this same physical boundary.
        public static float GravityWellRadius(Body body)
        {
            // A Jump Bridge's stabilised wormhole stops R-Drives spooling over a wide area.
            if(body.Kind==BodyKind.JumpBridge)return JumpBridgeWellRadius;
            if(body.Kind==BodyKind.Station||body.Kind==BodyKind.Wormhole)return 0f;
            return body.Radius*5f;
        }
        public const float JumpBridgeWellRadius=250f;
        // Interdictor fields, rewritten each frame with the position of the ships projecting them (#78).
        public const float ModuleGravityWellRadius=400f;
        public readonly List<Vector3> InterdictionFields=new List<Vector3>();
        public bool IsInterdicted(Vector3 position)
        {
            foreach(var centre in InterdictionFields)
                if((position-centre).sqrMagnitude<=ModuleGravityWellRadius*ModuleGravityWellRadius)return true;
            return false;
        }
        public Body ContainingProtostar(Vector3 position)
        {
            Body best=null;float nearest=float.PositiveInfinity;
            foreach(var star in protostarSystems)
            {
                float d=(position-star.Position).sqrMagnitude;
                float radius=SystemRadius(star.SystemIndex);
                if(d<=radius*radius&&d<nearest){best=star;nearest=d;}
            }
            return best;
        }
        // Environmental drive exclusion, not a physical gravitational force.
        public float DrivePlanningWellRadius(Body body)
        {
            if(body.Kind==BodyKind.Star&&body.StarType==StellarType.Protostar)
                return SystemRadius(body.SystemIndex);
            if(body.Kind==BodyKind.JumpBridge)return JumpBridgeWellRadius;
            return body.Radius*3f+10f;
        }
        public bool IsInGravityWell(Vector3 position)=>ContainingProtostar(position)!=null||IsInPhysicalGravityWell(position);
        public bool IsInPhysicalGravityWell(Vector3 position)
        {
            if(IsInterdicted(position))return true;
            foreach (var body in Bodies)
            {
                float radius=GravityWellRadius(body);
                if(radius<=0f)continue;
                if ((body.Position - position).sqrMagnitude <= radius * radius)
                    return true;
            }
            return false;
        }

        public static bool IsOffsetPlanet(BodyKind kind)=>kind==BodyKind.RockyPlanet||kind==BodyKind.GasGiant||kind==BodyKind.Moon;
        public static bool IsFlightObstacle(BodyKind kind)=>kind==BodyKind.Star||kind==BodyKind.Station;
        public void ApplyProximityRepulsion(Vector3 position, ref Vector3 velocity, float dt)
        {
            foreach (var body in Bodies)
            {
                if(body.Kind!=BodyKind.Star)continue;
                Vector3 away = position - body.Position;
                away.y = 0f;
                float distance = away.magnitude;
                // Stars begin pushing ships away before their surface is readily visible.
                float range = body.Radius + (body.Kind == BodyKind.Star ? 325f : 47.5f);
                if (distance >= range || distance < 0.01f) continue;
                float strength = Mathf.Clamp01((range - distance) / (range - body.Radius));
                Vector3 outward = away / distance;
                float inward = Vector3.Dot(velocity, outward);
                if (inward < 0f)
                    velocity -= outward * inward * Mathf.Min(1f, (1.5f + strength * 4f) * dt);
                velocity += outward * (body.Kind == BodyKind.Star ? 35f : 12f) * strength * dt;
            }
        }

        private bool Clearance(Vector3 position, float radius, float padding)
        {
            foreach (var body in Bodies)
                if ((body.Position - position).sqrMagnitude < Mathf.Pow(body.Radius + radius + padding, 2f))
                    return false;
            return true;
        }

        public void GetContacts(Vector3 position, float range, List<Body> output)
        {
            output.Clear();
            foreach (var body in Bodies)
                if ((body.Position - position).sqrMagnitude <= (range + body.Radius) * (range + body.Radius))
                    output.Add(body);
        }

        // The artwork defines an oriented rectangle on the XZ plane.
        // Ordinary stations and stars retain their circular physical footprints.
        // Physical size of a station, as a share of its 512px artwork (owner mockup, 2026-12-06):
        // the visible disc fills about 85% of the canvas. Change this one number to retune.
        public const float StationHullShare=.85f;
        // Stardock collides as a 1600x400 px rectangle centred on its 1774x887 px artwork.
        private const float StardockCollisionWidthPx=1600f,StardockCollisionHeightPx=400f;

        // Radius used for every circular collision and clearance test.
        public static float CollisionRadius(Body body)=>
            body.Kind==BodyKind.Station&&!IsUnityStation(body)?body.Radius*StationHullShare:body.Radius;

        private static bool StardockFootprint(Body body,out Vector3 center,out Vector3 right,out Vector3 forward,out Vector2 half)
        {
            center=body.Position;right=Vector3.right;forward=Vector3.forward;half=Vector2.one*CollisionRadius(body);
            if(!IsUnityStation(body)||body.ArtworkVisual==null||body.ArtworkSprite==null)return false;
            Transform visual=body.ArtworkVisual;
            Bounds bounds=body.ArtworkSprite.bounds;
            Rect rect=body.ArtworkSprite.rect;
            Vector3 extents=bounds.extents;
            extents.x*=Mathf.Min(1f,StardockCollisionWidthPx/Mathf.Max(1f,rect.width));
            extents.y*=Mathf.Min(1f,StardockCollisionHeightPx/Mathf.Max(1f,rect.height));
            center=visual.TransformPoint(bounds.center);center.y=0f;
            Vector3 x=visual.TransformVector(Vector3.right*extents.x);
            Vector3 z=visual.TransformVector(Vector3.up*extents.y);
            x.y=z.y=0f;
            half=new Vector2(x.magnitude,z.magnitude);
            if(half.x<.001f||half.y<.001f)return false;
            right=x/half.x;forward=z/half.y;
            return true;
        }
        private static Vector2 FootprintLocal(Vector3 p,Vector3 center,Vector3 right,Vector3 forward)
        {
            Vector3 delta=p-center;
            return new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward));
        }
        // Conservative radius for route waypoint generation only; actual tests use
        // the oriented rectangle, not its bounding circle.
        public static float ObstacleEnvelopeRadius(Body body)
        {
            if(!StardockFootprint(body,out var center,out _,out _,out var half))return CollisionRadius(body);
            return Vector3.Distance(center,body.Position)+half.magnitude;
        }
        public static float ObstacleSurfaceDistance(Body body,Vector3 direction,float padding=0f)
        {
            if(!StardockFootprint(body,out var center,out var right,out var forward,out var half))return CollisionRadius(body)+padding;
            direction.y=0f;
            if(direction.sqrMagnitude<.0001f)direction=Vector3.forward;
            direction.Normalize();
            half+=Vector2.one*padding;
            Vector2 origin=FootprintLocal(body.Position,center,right,forward);
            Vector2 ray=new Vector2(Vector3.Dot(direction,right),Vector3.Dot(direction,forward));
            float x=Mathf.Abs(ray.x)<.00001f?float.PositiveInfinity:
                ((ray.x>0?half.x:-half.x)-origin.x)/ray.x;
            float y=Mathf.Abs(ray.y)<.00001f?float.PositiveInfinity:
                ((ray.y>0?half.y:-half.y)-origin.y)/ray.y;
            return Mathf.Max(0f,Mathf.Min(x,y));
        }
        private static bool InsideFootprint(Vector2 p,Vector2 half)=>Mathf.Abs(p.x)<half.x&&Mathf.Abs(p.y)<half.y;
        private static bool SweepFootprint(Vector2 origin,Vector2 delta,Vector2 half,out float enter,out Vector2 normal)
        {
            enter=0f;float exit=1f;normal=Vector2.zero;
            for(int axis=0;axis<2;axis++)
            {
                if(Mathf.Abs(delta[axis])<.000001f)
                {if(Mathf.Abs(origin[axis])>=half[axis])return false;continue;}
                float a=(-half[axis]-origin[axis])/delta[axis];
                float b=(half[axis]-origin[axis])/delta[axis];
                float near=Mathf.Min(a,b),far=Mathf.Max(a,b);
                if(near>=enter){enter=near;normal=Vector2.zero;normal[axis]=delta[axis]>0?-1:1;}
                exit=Mathf.Min(exit,far);
                if(enter>exit)return false;
            }
            return normal!=Vector2.zero&&exit>=0f&&enter<=1f;
        }
        // Returns true only for Stardock when its rectangular shape is available.
        public static bool TryStardockSegmentClear(Body body,Vector3 a,Vector3 b,float padding,out bool clear)
        {
            clear=true;
            if(!StardockFootprint(body,out var center,out var right,out var forward,out var half))return false;
            half+=Vector2.one*padding;
            Vector2 origin=FootprintLocal(a,center,right,forward);
            Vector2 end=FootprintLocal(b,center,right,forward);
            if(InsideFootprint(origin,half))
            {
                // Preserve outward departure from an overlapping clearance margin.
                clear=!InsideFootprint(end,half)&&Vector2.Dot(end-origin,origin)>=0f;
                return true;
            }
            clear=!SweepFootprint(origin,end-origin,half,out _,out _);
            return true;
        }
        private static Vector3 ResolveStardock(Body body,Vector3 from,Vector3 to,float shipRadius,ref Vector3 velocity)
        {
            if(!StardockFootprint(body,out var center,out var right,out var forward,out var half))return to;
            half+=Vector2.one*shipRadius;
            Vector2 origin=FootprintLocal(from,center,right,forward);
            Vector2 delta=FootprintLocal(to,center,right,forward)-origin;
            bool startedInside=InsideFootprint(origin,half);
            if(startedInside)
            {
                Vector2 outward;
                if(half.x-Mathf.Abs(origin.x)<half.y-Mathf.Abs(origin.y))
                {outward=new Vector2(origin.x>=0f?1f:-1f,0f);origin.x=outward.x*(half.x+.001f);}
                else
                {outward=new Vector2(0f,origin.y>=0f?1f:-1f);origin.y=outward.y*(half.y+.001f);}
                float inward=Vector2.Dot(delta,outward);
                if(inward<0f)delta-=outward*inward;
                Vector3 n=right*outward.x+forward*outward.y;
                float v=Vector3.Dot(velocity,n);if(v<0f)velocity-=n*v;
            }
            if(SweepFootprint(origin,delta,half,out float enter,out var normal))
            {
                delta*=Mathf.Max(0f,enter-.0001f);
                Vector3 n=right*normal.x+forward*normal.y;
                float v=Vector3.Dot(velocity,n);if(v<0f)velocity-=n*v;
            }
            else if(!startedInside)
            {
                // Preserve the exact world position on a miss. Round trips through
                // Stardock's rotated axes can accumulate drift far from the station.
                return to;
            }
            Vector2 point=origin+delta;
            Vector3 result=center+right*point.x+forward*point.y;result.y=to.y;
            return result;
        }

        public Vector3 ResolveMovement(Vector3 from, Vector3 to, float shipRadius, ref Vector3 velocity)
        {
            // Swept circle against each stationary celestial body; prevents tunneling.
            Vector3 displacement = to - from;
            foreach (var body in Bodies)
            {
                if(!IsFlightObstacle(body.Kind))continue;
                if (IsUnityStation(body) && body.ArtworkVisual != null && body.ArtworkSprite != null)
                {
                    to = ResolveStardock(body, from, to, shipRadius, ref velocity);
                    displacement = to - from;
                    continue;
                }
                float radius = CollisionRadius(body) + shipRadius;
                Vector2 origin = new Vector2(from.x - body.Position.x, from.z - body.Position.z);
                Vector2 motion = new Vector2(displacement.x, displacement.z);
                float distanceSquared = origin.sqrMagnitude;
                if (distanceSquared < radius * radius)
                {
                    Vector2 outward = origin.sqrMagnitude > 0.0001f ? origin.normalized : Vector2.right;
                    from = body.Position + new Vector3(outward.x * radius, 0f, outward.y * radius);
                    displacement = to - from;
                    origin = new Vector2(from.x - body.Position.x, from.z - body.Position.z);
                    motion = new Vector2(displacement.x, displacement.z);
                }
                float a = motion.sqrMagnitude;
                if (a < 0.0000001f) continue;
                float b = 2f * Vector2.Dot(origin, motion);
                float c = origin.sqrMagnitude - radius * radius;
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f) continue;
                float t = (-b - Mathf.Sqrt(discriminant)) / (2f * a);
                if (t < 0f || t > 1f) continue;
                Vector3 hit = from + displacement * Mathf.Max(0f, t - 0.0001f);
                Vector3 normal = hit - body.Position;
                normal.y = 0f;
                normal.Normalize();
                float inward = Vector3.Dot(velocity, normal);
                if (inward < 0f) velocity -= normal * inward;
                to = hit;
                displacement = to - from;
            }
            return to;
        }
    }
}
