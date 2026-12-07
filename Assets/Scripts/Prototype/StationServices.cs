using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        // Unity Stardock retains its Terminus archetype but provides every
        // station-type/colony-gated service during development. Standing and
        // other player-specific restrictions are independent of this override.
        private static bool IsUniversalServiceStation(Body b)=>b!=null&&
            b.Kind==GalaxyChunkPrototype.BodyKind.Station&&IsUnityMarket(b);
        private static int Colony(Body b)=>b==null?0:b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven?3:b.Parent==null?0:b.Parent.ColonyLevel;
        private static bool HasHangar(Body b)
        {
            if(b==null||b.StationType==GalaxyChunkPrototype.StationArchetype.BanditOutpost)return false;
            if(b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven)return true;
            if(IsUniversalServiceStation(b)||b.StationType==GalaxyChunkPrototype.StationArchetype.Shipyard)return true;
            int level=Mathf.Clamp(Colony(b),0,5);
            int[] chance={0,10,25,45,70,90};
            uint hash=2166136261u;
            unchecked { foreach(char c in b.Name)hash=(hash^c)*16777619u;hash=(hash^(uint)b.SystemIndex)*16777619u; }
            return hash%100<chance[level];
        }
        private static bool StationOffersUpgrade(Body b,int category)
        {
            if(!HasHangar(b))return false;
            if(IsUniversalServiceStation(b)||b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven)return true;
            switch(b.StationType.ToString())
            {
                case "Shipyard":return true;
                case "MiningStation":case "VolatileExtractionPlant":case "CommercialHub":return category==4;
                case "ManufacturingFacility":return category==0||category==4;
                case "HighTechManufacturingFacility":return category==2||category==3;
                case "FuelRefinery":return category==0||category==1;
                case "ResearchOutpost":return category==1||category==3;
                default:return false;
            }
        }
        private static bool StationSellsHull(Body b,int tier)
        {
            if(!HasHangar(b))return false;
            if(IsUniversalServiceStation(b)||b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven)return true;
            int l=Colony(b);
            if(b.StationType.ToString()=="Shipyard")return tier<= (l>=4?7:l==3?5:l==2?3:1);
            if(b.StationType.ToString()=="CommercialHub")return tier==0||l>=2&&(tier==1||tier==2)||l>=3&&tier==3;
            return tier==0&&l>=2;
        }
        private static bool StationOffersModule(Body b,ModuleDefinition m)
        {
            if(m.builtInOnly||!HasHangar(b))return false;
            if(IsUniversalServiceStation(b)||b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven)return true;
            return Colony(b)>=m.minColony&&(b.StationType.ToString()==m.stationType||b.StationType.ToString()=="Shipyard"&&m.minColony<=3);
        }
    }
}
