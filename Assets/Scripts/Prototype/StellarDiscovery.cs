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
        private bool showJumpConnections=true,showChartedWormholes=true,showAuthorityColors;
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
                style.normal.textColor=new Color(.86f,.88f,.9f);
                GUI.Label(new Rect(x-6f,y-6f,12f,12f),"?",style);
            }
        }
        private void DrawChartedStar(int index,float x,float y)
        {
            if(showAllStellarObjects || exploredSystems.Contains(index))DrawRadarDisc(x,y,3f,showAuthorityColors?AuthorityColor(galaxy.Stars[index].UniComAuthority):galaxy.Stars[index].Tint);
            else if(scannedSystems.Contains(index))DrawRadarDisc(x,y,3f,galaxy.Stars[index].Tint);
            else DrawUnknownStar(x,y,true);
        }
        private Color AuthorityColor(int authority)
        {
            float t=Mathf.Clamp01(authority/10f);
            return t<.5f?Color.Lerp(new Color(.95f,.15f,.15f),new Color(1f,.85f,.15f),t*2f):
                Color.Lerp(new Color(1f,.85f,.15f),new Color(.2f,.95f,.3f),(t-.5f)*2f);
        }
        private bool showQuadrants=true;
        private bool showColonizedSystems=true,showUncolonizedSystems=true,stationsOnly;
        private bool StarmapSystemVisible(GalaxyChunkPrototype.Body star)
        {
            // Do not reveal undiscovered colony or station counts through filters.
            if(IsUnexploredStar(star))return !stationsOnly&&showColonizedSystems&&showUncolonizedSystems;
            return (star.ColonyCount>0?showColonizedSystems:showUncolonizedSystems)&&(!stationsOnly||star.StationCount>0);
        }
        private void DrawStarmapLegend(Rect panel,Rect map)
        {
            var rect=new Rect(panel.x+12f,panel.y+39f,map.x-panel.x-24f,panel.height-101f);
            GUI.Box(rect,GUIContent.none);
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=12};
            float y=rect.y+8f;
            GUI.Label(new Rect(rect.x+8f,y,rect.width-16f,22f),"FILTERS",heading);y+=24f;
            showJumpConnections=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showJumpConnections,"Jump Connections");y+=24f;
            showQuadrants=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showQuadrants,"Quadrants");y+=24f;
            showSectorGrid=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showSectorGrid,"Sector Lines");y+=24f;
            showChartedWormholes=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showChartedWormholes,"Wormholes");y+=32f;
            showColonizedSystems=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showColonizedSystems,"Colonized");y+=24;
            showUncolonizedSystems=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),showUncolonizedSystems,"Uncolonized");y+=24;
            stationsOnly=GUI.Toggle(new Rect(rect.x+8f,y,rect.width-16f,22f),stationsOnly,"Systems with Stations");y+=28;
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
            {showJumpConnections=showSectorGrid=showChartedWormholes=showQuadrants=true;showAuthorityColors=false;showColonizedSystems=showUncolonizedSystems=true;stationsOnly=false;}
        }
    }
}
