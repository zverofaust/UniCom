using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly HashSet<int> visitedSectors=new HashSet<int>();
        private bool KnownSector(int sector)=>showAllStellarObjects || visitedSectors.Contains(sector);
        private readonly HashSet<int> exploredSystems=new HashSet<int>();
        private readonly HashSet<int> knownSystems=new HashSet<int>();
        private readonly HashSet<int> scannedSystems=new HashSet<int>();
        private bool showJumpConnections=true,showChartedWormholes=true,showAuthorityColors=true;
        private static readonly Color UnexploredStarColor=new Color(.56f,.58f,.61f,1f);
        private bool KnownStar(int index)=>showAllStellarObjects || knownSystems.Contains(index);
        private bool KnownJumpConnection(int a,int b)=>showAllStellarObjects || exploredSystems.Contains(a)||exploredSystems.Contains(b);
        private bool IsUnexploredStar(GalaxyChunkPrototype.Body body)=>
            body!=null && body.Kind==GalaxyChunkPrototype.BodyKind.Star && !showAllStellarObjects && !exploredSystems.Contains(body.SystemIndex);
        private string ChartedObjectName(GalaxyChunkPrototype.Body body)=>
            body.Name;
        // Future cartography equipment can call this without marking a system visited.
        public void RecordStellarScan(int system)
        {
            if(galaxy==null || system<0 || system>=galaxy.Stars.Count)return;
            knownSystems.Add(system);scannedSystems.Add(system);
        }
        private void UpdateStellarDiscovery()
        {
            if(galaxy==null || ship==null)return;
            if(ship.position.x*ship.position.x+ship.position.z*ship.position.z<=galaxy.SectorOuterRadius*galaxy.SectorOuterRadius)
                visitedSectors.Add(galaxy.GetSector(ship.position));
            int system=ClosestStarIndex(ship.position);
            float radius=galaxy.SystemRadius(system);
            if((ship.position-galaxy.Stars[system].Position).sqrMagnitude>radius*radius)return;
            if(!exploredSystems.Add(system))return;
            knownSystems.Add(system);
            if(jumpNetwork==null)return;
            foreach(var link in jumpNetwork.Connections)
            {
                if(link.From==system)knownSystems.Add(link.To);
                if(link.To==system)knownSystems.Add(link.From);
            }
        }
        private void DrawUnknownStar(float x,float y,bool question)
        {
            DrawRadarDisc(x,y,3f,UnexploredStarColor);
            if(question)
            {
                var style=new GUIStyle(GUI.skin.label){fontSize=10,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
                style.normal.textColor=new Color(.05f,.06f,.08f,.55f);
                foreach(var offset in new[]{Vector2.left,Vector2.right,Vector2.up,Vector2.down})
                    GUI.Label(new Rect(x-6f+offset.x,y-6f+offset.y,12f,12f),"?",style);
                style.normal.textColor=new Color(.86f,.88f,.9f);
                GUI.Label(new Rect(x-6f,y-6f,12f,12f),"?",style);
            }
        }
        private void DrawChartedStar(int index,float x,float y)
        {
            // Systems revealed by a scan follow the colour mode like explored ones, except that a
            // scan cannot tell a system's authority: they stay grey in that mode.
            bool explored=showAllStellarObjects || exploredSystems.Contains(index);
            if(!explored && scannedSystems.Contains(index) && showAuthorityColors)DrawUnknownStar(x,y,false);
            else if(explored || scannedSystems.Contains(index))
                DrawRadarDisc(x,y,3f,showAuthorityColors?AuthorityColor(galaxy.Stars[index].UniComAuthority):galaxy.Stars[index].Tint);
            else DrawUnknownStar(x,y,true);
        }
        private Color AuthorityColor(int authority)
        {
            float t=Mathf.Clamp01(authority/10f);
            return t<.5f?Color.Lerp(new Color(.95f,.15f,.15f),new Color(1f,.85f,.15f),t*2f):
                Color.Lerp(new Color(1f,.85f,.15f),new Color(.2f,.95f,.3f),(t-.5f)*2f);
        }
        private bool showQuadrants=true;
        private Vector2 starmapFilterScroll;
        private bool colonizedOnly,stationsOnly,havensOnly;
        private bool showWantedMap=true;
        private bool showStarmapStations=true,showStarmapHavens=true,showStandingFleets=true,smoothBorders=true;
        // Station types unticked under the Stations filter. Kept while Stations is off.
        private readonly HashSet<int> hiddenStarmapStationTypes=new HashSet<int>();
        private bool StarmapStationTypeVisible(int type)
        {
            var archetype=(GalaxyChunkPrototype.StationArchetype)type;
            // Bandit Outposts are to be temporary spawns, so the Starmap never shows them.
            if(archetype==GalaxyChunkPrototype.StationArchetype.BanditOutpost)return false;
            if(archetype==GalaxyChunkPrototype.StationArchetype.PirateHaven)return showStarmapHavens;
            return showStarmapStations&&!hiddenStarmapStationTypes.Contains(type);
        }
        private bool StarmapSystemVisible(GalaxyChunkPrototype.Body star)
        {
            // Do not reveal undiscovered colony or station counts through filters.
            if(IsUnexploredStar(star))return !stationsOnly&&!havensOnly&&!colonizedOnly;
            // The two infrastructure-only filters form a union when both are on.
            bool infrastructureMatch=(!stationsOnly&&!havensOnly)||(stationsOnly&&star.OrdinaryStationCount>0)||(havensOnly&&star.PirateHavenCount>0);
            return (!colonizedOnly||star.ColonyCount>0)&&infrastructureMatch;
        }
        private void DrawStarmapLegend(Rect panel,Rect map)
        {
            var rect=new Rect(panel.x+12f,panel.y+39f,map.x-panel.x-24f,panel.height-101f);
            GUI.Box(rect,GUIContent.none);
            var viewport=new Rect(rect.x+2,rect.y+2,Mathf.Max(1,rect.width-4),Mathf.Max(1,rect.height-4));
            const float typeRow=18f;
            // Pirate Havens have their own checkbox and Bandit Outposts are never charted,
            // so neither is in the list of types.
            float typeListHeight=(GalaxyChunkPrototype.StationArchetypeNames.Length-2)*typeRow;
            float contentHeight=(showAuthorityColors?550f:516f)+typeListHeight;
            starmapFilterScroll=GUI.BeginScrollView(viewport,starmapFilterScroll,new Rect(0,0,Mathf.Max(1,viewport.width-18),contentHeight));
            rect=new Rect(0,0,Mathf.Max(1,viewport.width-18),contentHeight);
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=12};
            float y=rect.y+8f;
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"FILTERS",heading);y+=24f;
            float row=20f;
            bool Filter(bool value,string label){
                bool result=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,20f),value,label);y+=row;return result;
            }
            showJumpConnections=Filter(showJumpConnections,"Jump Connections");
            showQuadrants=Filter(showQuadrants,"Quadrants");
            showSectorGrid=Filter(showSectorGrid,"Sectors");
            showChartedWormholes=Filter(showChartedWormholes,"Wormholes");
            showStarmapStations=Filter(showStarmapStations,"Stations");
            var typeStyle=new GUIStyle(GUI.skin.toggle){fontSize=10};
            bool typesEnabled=GUI.enabled;
            GUI.enabled=typesEnabled&&showStarmapStations;
            for(int type=0;type<GalaxyChunkPrototype.StationArchetypeNames.Length;type++)
            {
                if(GalaxyChunkPrototype.IsOutlawStation((GalaxyChunkPrototype.StationArchetype)type))continue;
                string name=GalaxyChunkPrototype.StationArchetypeNames[type];
                if(GUI.Toggle(new Rect(rect.x+24f,y,rect.width-28f,typeRow),!hiddenStarmapStationTypes.Contains(type),
                    name,typeStyle))hiddenStarmapStationTypes.Remove(type);
                else hiddenStarmapStationTypes.Add(type);
                y+=typeRow;
            }
            GUI.enabled=typesEnabled;
            showStarmapHavens=Filter(showStarmapHavens,"Pirate Havens");
            showStandingFleets=Filter(showStandingFleets,"UCN Standing Fleets");
            showWantedMap=Filter(showWantedMap,"Wanted Level");
            y+=6f;
            colonizedOnly=Filter(colonizedOnly,"Show Only Colonized Stars");
            stationsOnly=Filter(stationsOnly,"Show Only Stations");
            havensOnly=Filter(havensOnly,"Show Only Pirate Havens");
            smoothBorders=Filter(smoothBorders,"Smooth Borders");y+=8f;
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"COLOUR MODE",heading);y+=24f;
            if(GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),!showAuthorityColors,"Star Type Colour"))showAuthorityColors=false;y+=24f;
            if(GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showAuthorityColors,"UniCom Authority"))showAuthorityColors=true;y+=24f;
            if(showAuthorityColors)
            {
                float width=(rect.width-16f)/11f;
                for(int i=0;i<=10;i++)DrawRadarLine(new Rect(rect.x+8f+i*width,y,width,10f),AuthorityColor(i));
                y+=10f;
                GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,20f),"0                 10");y+=24f;
            }
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"DISCOVERY",heading);y+=28f;
            DrawRadarDisc(rect.x+17f,y+10f,3f,new Color(1f,.8f,.35f));
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Explored");y+=26f;
            DrawUnknownStar(rect.x+17f,y+10f,false);
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Scanned");y+=26f;
            DrawUnknownStar(rect.x+17f,y+13f,true);
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Unexplored");y+=30f;
            if(GUI.Button(new Rect(rect.x+8f,y,rect.width-16f,24f),"Reset Filters"))
            {showJumpConnections=showSectorGrid=showChartedWormholes=showQuadrants=true;showAuthorityColors=true;showWantedMap=showStarmapStations=showStarmapHavens=showStandingFleets=smoothBorders=true;colonizedOnly=stationsOnly=havensOnly=false;hiddenStarmapStationTypes.Clear();}
            GUI.EndScrollView();
        }
    }
}
