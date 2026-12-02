using UnityEngine;

namespace UniCom.Prototype
{
    // Editor-generated references; the original PNGs remain in Assets/Art.
    public sealed class CelestialArtCatalog : ScriptableObject
    {
        public Sprite[] asteroids, comets;
        public Sprite[] classD, classH, classJ, classK, classL, classM, classO, classY;
        public Sprite[] protoplanets;
        public Sprite yellowDwarf, orangeDwarf, redDwarf, redGiant;
        public Sprite whiteDwarf, neutron, protostar, blueGiant;
        public Sprite shadingMask;
        public Sprite[] colonyLevels;
        public Texture2D background, warpBackground;

        public Sprite[] PlanetPool(char classification)
        {
            switch (classification)
            {
                case 'D': return classD;
                case 'H': return classH;
                case 'J': return classJ;
                case 'K': return classK;
                case 'L': return classL;
                case 'M': return classM;
                case 'O': return classO;
                case 'Y': return classY;
                case GalaxyChunkPrototype.ProtoplanetClass: return protoplanets;
                default: return classD;
            }
        }

        public Sprite Star(GalaxyChunkPrototype.StellarType type)
        {
            switch (type)
            {
                case GalaxyChunkPrototype.StellarType.OrangeK: return orangeDwarf;
                case GalaxyChunkPrototype.StellarType.RedM: return redDwarf;
                case GalaxyChunkPrototype.StellarType.RedGiant: return redGiant;
                case GalaxyChunkPrototype.StellarType.WhiteDwarf: return whiteDwarf;
                case GalaxyChunkPrototype.StellarType.Neutron: return neutron;
                case GalaxyChunkPrototype.StellarType.Protostar: return protostar;
                case GalaxyChunkPrototype.StellarType.BlueGiant: return blueGiant;
                default: return yellowDwarf;
            }
        }
    }
}
