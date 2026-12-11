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
        private bool showJumpConnections=true,showChartedWormholes=true;
        private enum StarColorMode { None, Authority, Type }
        private StarColorMode starColorMode=StarColorMode.None;
        private static readonly Color UnexploredStarColor=new Color(.62f,.64f,.68f,1f);
        // Every system in the None colour mode.
        private static readonly Color PlainStarColor=Color.white; // the dot art is itself light grey
        private GUIStyle unknownStarStyle,unknownStarOutlineStyle;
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
            UpdatePirateDiscovery();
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
        private void DrawUnknownStar(float x,float y,bool question)=>DrawUnknownStar(x,y,question,UnexploredStarColor);
        private void DrawUnknownStar(float x,float y,bool question,Color disc)
        {
            DrawMapDot(x,y,disc);
            if(!question||Event.current.type!=EventType.Repaint)return;
            if(unknownStarStyle==null)
            {
                unknownStarStyle=new GUIStyle(GUI.skin.label){fontSize=10,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
                unknownStarOutlineStyle=new GUIStyle(unknownStarStyle);
                unknownStarStyle.normal.textColor=new Color(.86f,.88f,.9f);
                unknownStarOutlineStyle.normal.textColor=Color.black;
            }
            // A thin black outline: the mark drawn one pixel out in every direction first.
            for(int ox=-1;ox<=1;ox++)for(int oy=-1;oy<=1;oy++)
                if(ox!=0||oy!=0)GUI.Label(new Rect(x-6f+ox,y-6f+oy,12f,12f),"?",unknownStarOutlineStyle);
            GUI.Label(new Rect(x-6f,y-6f,12f,12f),"?",unknownStarStyle);
        }
        private Color ChartedStarColor(int index)=>
            starColorMode==StarColorMode.Authority?AuthorityColor(galaxy.Stars[index].UniComAuthority):
            starColorMode==StarColorMode.Type?galaxy.Stars[index].Tint:PlainStarColor;
        private void DrawChartedStar(int index,float x,float y)
        {
            // Systems revealed by a scan follow the colour mode like explored ones, except that a
            // scan cannot tell a system's authority: they stay grey in that mode.
            bool explored=showAllStellarObjects || exploredSystems.Contains(index);
            if(!explored && scannedSystems.Contains(index) && starColorMode==StarColorMode.Authority)DrawUnknownStar(x,y,false);
            else if(explored || scannedSystems.Contains(index))
                DrawMapDot(x,y,ChartedStarColor(index));
            else DrawUnknownStar(x,y,true,starColorMode==StarColorMode.None?PlainStarColor:UnexploredStarColor);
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
        private void DrawFilterIcon(float x,float y,int type)
        {
            Color old=GUI.color;
            GUI.color=new Color(1f,1f,1f,GUI.enabled?.85f:.4f);
            DrawStationTypeIcon(new Rect(x,y+3f,12f,12f),type);
            GUI.color=old;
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
            float contentHeight=(starColorMode==StarColorMode.Authority?594f:560f)+typeListHeight;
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
            var typeNameStyle=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=false};
            bool typesEnabled=GUI.enabled;
            GUI.enabled=typesEnabled&&showStarmapStations;
            for(int type=0;type<GalaxyChunkPrototype.StationArchetypeNames.Length;type++)
            {
                if(GalaxyChunkPrototype.IsOutlawStation((GalaxyChunkPrototype.StationArchetype)type))continue;
                string name=GalaxyChunkPrototype.IsGenericStation((GalaxyChunkPrototype.StationArchetype)type)?
                    "Colony / Frontier Station":GalaxyChunkPrototype.StationArchetypeNames[type];
                var typeRect=new Rect(rect.x+24f,y,rect.width-28f,typeRow);
                // The name is drawn separately, to leave room for the type's icon.
                bool ticked=GUI.Toggle(typeRect,!hiddenStarmapStationTypes.Contains(type),GUIContent.none,typeStyle);
                DrawFilterIcon(typeRect.x+18f,y,type);
                GUI.Label(new Rect(typeRect.x+32f,y,typeRect.width-32f,typeRow),name,typeNameStyle);
                if(ticked)hiddenStarmapStationTypes.Remove(type);
                else hiddenStarmapStationTypes.Add(type);
                y+=typeRow;
            }
            GUI.enabled=typesEnabled;
            float havenRow=y;
            showStarmapHavens=Filter(showStarmapHavens,"");
            DrawFilterIcon(rect.x+26f,havenRow,(int)GalaxyChunkPrototype.StationArchetype.PirateHaven);
            GUI.Label(new Rect(rect.x+40f,havenRow-1f,rect.width-48f,22f),"Pirate Havens");
            showPirateZones=Filter(showPirateZones,"Pirate Zones");
            showStandingFleets=Filter(showStandingFleets,"UCN Standing Fleets");
            showWantedMap=Filter(showWantedMap,"Wanted Level");
            y+=6f;
            colonizedOnly=Filter(colonizedOnly,"Show Only Colonized Stars");
            stationsOnly=Filter(stationsOnly,"Show Only Stations");
            havensOnly=Filter(havensOnly,"Show Only Pirate Havens");
            smoothBorders=Filter(smoothBorders,"Smooth Borders");y+=8f;
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"STAR SYSTEM COLOR",heading);y+=24f;
            void Mode(StarColorMode mode,string label)
            {
                if(GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),starColorMode==mode,label))starColorMode=mode;
                y+=24f;
            }
            Mode(StarColorMode.None,"None");
            Mode(StarColorMode.Authority,"Authority");
            Mode(StarColorMode.Type,"Type");
            if(starColorMode==StarColorMode.Authority)
            {
                float width=(rect.width-16f)/11f;
                for(int i=0;i<=10;i++)DrawRadarLine(new Rect(rect.x+8f+i*width,y,width,10f),AuthorityColor(i));
                y+=10f;
                GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,20f),"0                 10");y+=24f;
            }
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"DISCOVERY",heading);y+=28f;
            DrawMapDot(rect.x+17f,y+10f,new Color(1f,.8f,.35f));
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Explored");y+=26f;
            DrawUnknownStar(rect.x+17f,y+10f,false);
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Scanned");y+=26f;
            DrawUnknownStar(rect.x+17f,y+13f,true);
            GUI.Label(new Rect(rect.x+30f,y,rect.width-36f,22f),"Unexplored");y+=30f;
            if(GUI.Button(new Rect(rect.x+8f,y,rect.width-16f,24f),"Reset Filters"))
            {showJumpConnections=showSectorGrid=showChartedWormholes=showQuadrants=true;starColorMode=StarColorMode.None;showWantedMap=showStarmapStations=showStarmapHavens=showStandingFleets=smoothBorders=showPirateZones=true;colonizedOnly=stationsOnly=havensOnly=false;hiddenStarmapStationTypes.Clear();}
            GUI.EndScrollView();
        }
    }
}
