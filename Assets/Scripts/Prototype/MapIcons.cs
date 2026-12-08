using UnityEngine;

namespace UniCom.Prototype
{
    // Which icon each thing in the game uses, and when the game changes its colour.
    // How an icon looks is in MapIconLibrary and its settings file.
    public sealed partial class SpaceMovementPrototype
    {
        private static string BodyIconId(GalaxyChunkPrototype.Body body)
        {
            switch(body.Kind)
            {
                case GalaxyChunkPrototype.BodyKind.Wormhole: return "wormhole";
                case GalaxyChunkPrototype.BodyKind.Station: return "station";
                case GalaxyChunkPrototype.BodyKind.JumpBridge: return "gate";
                case GalaxyChunkPrototype.BodyKind.Star: return StarIconId(body.StarType);
                default: return "planet_"+char.ToLowerInvariant(body.PlanetClass);
            }
        }
        private static string StarIconId(GalaxyChunkPrototype.StellarType type)
        {
            switch(type)
            {
                case GalaxyChunkPrototype.StellarType.BlueGiant: return "star_bluegiant";
                case GalaxyChunkPrototype.StellarType.RedGiant: return "star_redgiant";
                case GalaxyChunkPrototype.StellarType.OrangeK: return "star_orangedwarf";
                case GalaxyChunkPrototype.StellarType.RedM: return "star_reddwarf";
                case GalaxyChunkPrototype.StellarType.Protostar: return "star_protostar";
                case GalaxyChunkPrototype.StellarType.WhiteDwarf: return "star_whitedwarf";
                case GalaxyChunkPrototype.StellarType.Neutron: return "star_neutron";
                default: return "star_yellowdwarf";
            }
        }
        private float MapBodySize(GalaxyChunkPrototype.Body body,float scale)
        {
            var icon=MapIconLibrary.Get(BodyIconId(body));
            if(!icon.scalesWithBody)return icon.size;
            float smallest=body.Kind==GalaxyChunkPrototype.BodyKind.Moon&&icon.moonSize>0f?icon.moonSize:icon.size;
            return Mathf.Max(smallest,body.Radius*scale*2f);
        }
        private bool SensorStationHostile(GalaxyChunkPrototype.Body body)=>
            body.Kind==GalaxyChunkPrototype.BodyKind.Station&&GalaxyChunkPrototype.IsOutlawStation(body.StationType)&&!StationDockPermitted(body);
        private Color SensorOutlawStationColor(GalaxyChunkPrototype.Body body)=>
            MapIconLibrary.Colour(SensorStationHostile(body)?"dockRefused":"pirate");
        private void DrawMapBody(GalaxyChunkPrototype.Body body,float x,float y,float size)
        {
            Color? tint=null;
            if(body.Kind==GalaxyChunkPrototype.BodyKind.Station&&GalaxyChunkPrototype.IsOutlawStation(body.StationType))
                tint=SensorOutlawStationColor(body);
            // Protoplanets have no listed colour, so they keep their own tint.
            if(body.PlanetClass==GalaxyChunkPrototype.ProtoplanetClass)tint=body.Tint;
            MapIconLibrary.Draw(BodyIconId(body),x,y,tint,0f,size);
        }

        // Sensor colour of an NPC: the threat it poses comes before its allegiance.
        // Red while attacking the player; yellow while hostile but not attacking, or fleeing.
        private Color SensorShipColor(WorldTraffic.Npc npc)
        {
            if(SensorAggressive(npc))return MapIconLibrary.Colour("attacking");
            if(SensorHostile(npc))return MapIconLibrary.Colour("hostile");
            if(npc.Affiliation==WorldTraffic.Npc.Allegiance.UniCom)return MapIconLibrary.Colour("unicom");
            if(!npc.TestEnemy&&npc.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)return MapIconLibrary.Colour("pirate");
            return MapIconLibrary.Colour("neutral");
        }
        private void DrawPlayerMapIcon(float x,float y,float heading)
        {
            MapIconLibrary.Draw(activeShipDefinition?.mapIcon,x,y,MapIconLibrary.Colour("player"),heading);
        }
        // A star system on the Starmap: the shaded dot, tinted.
        private void DrawMapDot(float x,float y,Color tint)
        {
            MapIconLibrary.Draw("starmap_system",x,y,tint);
        }
        private void DrawLegendGlyph(int index,float x,float y,float size)
        {
            switch(index)
            {
                case 0: DrawLegendIcon("shuttle",x,y,size); break;
                case 1: DrawLegendIcon("frigate",x,y,size); break;
                case 2: DrawLegendIcon("battleship",x,y,size); break;
                case 3: DrawLegendIcon("station",x,y,size); break;
                case 4: DrawLegendIcon("gate",x,y,size); break;
                case 5: DrawLegendIcon("station",x,y,size); break;
                case 6: DrawLegendIcon("wreck",x,y,size); break;
                case 7: DrawLegendIcon("shuttle",x,y,size,"unicom"); break;
                case 8: DrawLegendIcon("shuttle",x,y,size); break;
                case 9: DrawLegendIcon("shuttle",x,y,size,"attacking"); break;
                case 10: DrawLegendIcon("default",x,y,size); break;
                case 11: DrawLegendIcon("planet_m",x,y,size*.75f); break;
                case 12: DrawLegendIcon("planet_d",x,y,size*.5f); break;
                case 13: DrawLegendIcon("star_yellowdwarf",x,y,size); break;
                case 14: DrawLegendIcon("asteroid",x,y,size); break;
                case 20: DrawLegendIcon("default",x,y,size); break;
                case 21: DrawLegendIcon("wormhole",x,y,size); break;
                case 22: DrawLegendIcon("transport",x,y,size); break;
                case 23: DrawLegendIcon("freighter",x,y,size); break;
                case (int)RadarFilter.GravityWells: DrawGravityWellCircle(x,y,size*.43f); break;
                case (int)RadarFilter.PirateHavens:
                    DrawLegendIcon("station",x,y,size,FederationStanding>-5f?"dockRefused":"pirate"); break;
            }
        }
        // Legend icons are fitted to the row rather than drawn at their map size.
        private static void DrawLegendIcon(string id,float x,float y,float size,string colour=null)
        {
            Color? tint=null;
            if(colour!=null)tint=MapIconLibrary.Colour(colour);
            MapIconLibrary.Draw(id,x,y,tint,0f,size);
        }
    }
}
