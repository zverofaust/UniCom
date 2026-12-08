using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Commodity and station type icons, from the artwork in Resources/CommodityIcons.
    public sealed partial class SpaceMovementPrototype
    {
        // In Commodity order.
        private static readonly string[] CommodityIconNames=
        {
            "commodity_rawmaterials","commodity_volatiles","commodity_manufacturedgoods",
            "commodity_provisions","commodity_fuel","commodity_advancecomponents",
            // Pharmaceuticals have no artwork of their own yet, so they share their exporter's.
            "commodity_blackmarketgoods","station_research"
        };
        private readonly Dictionary<string,Texture2D> typeIcons=new Dictionary<string,Texture2D>();

        private void DrawCommodityIcon(Rect rect,int index)
        {
            if(index<0||index>=CommodityIconNames.Length)return;
            DrawTypeIcon(rect,CommodityIconNames[index]);
        }

        // Station types tied to a commodity share its icon.
        private void DrawStationTypeIcon(Rect rect,int type)
        {
            switch((GalaxyChunkPrototype.StationArchetype)type)
            {
                case GalaxyChunkPrototype.StationArchetype.MiningStation:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.RawMaterials);break;
                case GalaxyChunkPrototype.StationArchetype.VolatileExtractionPlant:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.Volatiles);break;
                case GalaxyChunkPrototype.StationArchetype.ManufacturingFacility:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.ManufacturedGoods);break;
                case GalaxyChunkPrototype.StationArchetype.HighTechManufacturingFacility:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.AdvancedComponents);break;
                case GalaxyChunkPrototype.StationArchetype.FuelRefinery:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.Fuel);break;
                case GalaxyChunkPrototype.StationArchetype.AgriculturalStation:
                    DrawCommodityIcon(rect,(int)WorldTraffic.Commodity.Provisions);break;
                case GalaxyChunkPrototype.StationArchetype.Shipyard:
                    DrawTypeIcon(rect,"station_shipyard");break;
                case GalaxyChunkPrototype.StationArchetype.ResearchOutpost:
                    DrawTypeIcon(rect,"station_research");break;
                case GalaxyChunkPrototype.StationArchetype.CommercialHub:
                    DrawTypeIcon(rect,"station_commerce");break;
                case GalaxyChunkPrototype.StationArchetype.TerminusStation:
                    DrawTypeIcon(rect,"station_unicom");break;
                case GalaxyChunkPrototype.StationArchetype.FrontierStation:
                    // The same icon as stations on the maps.
                    DrawIconTexture(rect,MapIconLibrary.Folder+MapIconLibrary.Get("station").image);break;
                default:
                    // Outlaw stations keep their orange.
                    var old=GUI.color;
                    GUI.color=new Color32(255,153,60,255);
                    DrawTypeIcon(rect,"station_pirate");
                    GUI.color=old;
                    break;
            }
        }

        private void DrawTypeIcon(Rect rect,string name)=>DrawIconTexture(rect,"CommodityIcons/"+name);

        private void DrawIconTexture(Rect rect,string path)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(!typeIcons.TryGetValue(path,out var texture))
            {
                texture=Resources.Load<Texture2D>(path);
                if(texture==null)Debug.LogWarning("UniCom: missing icon "+path);
                typeIcons[path]=texture;
            }
            if(texture!=null)GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit);
        }
    }
}
