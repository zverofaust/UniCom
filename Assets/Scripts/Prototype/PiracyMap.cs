using System.Collections.Generic;
using UnityEngine;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // Pirate zones and bases on the Starmap, and learning where they are. See Design/Piracy.md.
    public sealed partial class SpaceMovementPrototype
    {
        private bool showPirateZones=true;
        // Developer test, for this session only.
        private bool revealPirateBases;
        // Screen size of the squares a zone is drawn from.
        private const float ZoneCell=3f;
        // A single system's blob is never drawn smaller than this, so it can always be seen.
        private const float ZoneLeastPixels=5f;
        private readonly HashSet<int> zoneSingles=new HashSet<int>();
        private float[] zoneField=new float[0];
        private readonly List<Vector2> zoneShape=new List<Vector2>();
        private readonly List<bool> zoneOnEdge=new List<bool>();
        private readonly List<Vector2> zoneBorder=new List<Vector2>();
        private bool KnownPirateBase(PirateBase one)=>one.Known||revealPirateBases||showAllStellarObjects;

        // A Haven is learned of by exploring or scanning its system, then or since. A Freeport
        // only by being in its system while it is there. Until then the same goes, system by
        // system, for finding its pirates elsewhere in its zone.
        private void UpdatePirateDiscovery()
        {
            if(pirates==null||piratesGalaxy!=galaxy||ship==null)return;
            foreach(var one in pirates.Bases)
            {
                if(one.Known)continue;
                if(FoundPirates(one,one.System)){one.Known=true;continue;}
                foreach(int system in pirates.ZoneSystems(one))
                    if(!one.Seen.Contains(system)&&FoundPirates(one,system))one.Seen.Add(system);
            }
        }

        private bool FoundPirates(PirateBase one,int system)
        {
            if(one.Haven&&(exploredSystems.Contains(system)||scannedSystems.Contains(system)))return true;
            float radius=galaxy.SystemRadius(system);
            return (ship.position-galaxy.Stars[system].Position).sqrMagnitude<=radius*radius;
        }

        // Under the stars and jump links.
        private void DrawStarmapPirateZones(Rect map,Rect bounds)
        {
            if(!showPirateZones||pirates==null||piratesGalaxy!=galaxy||Event.current.type!=EventType.Repaint)return;
            foreach(var one in pirates.Bases)
            {
                if(!KnownPirateBase(one))continue;
                pirates.ZoneBounds(one,out double minX,out double minZ,out double maxX,out double maxZ);
                DrawPirateBlob(map,bounds,minX,minZ,maxX,maxZ,(x,z)=>pirates.ZoneField(one,x,z));
            }
            // Single systems of bases not yet known. A known base's blob replaces them.
            zoneSingles.Clear();
            double least=ZoneLeastPixels*bounds.width/map.width;
            foreach(var one in pirates.Bases)
            {
                if(KnownPirateBase(one))continue;
                foreach(int system in pirates.ZoneSystems(one))
                {
                    if(!one.Seen.Contains(system)||InKnownPirateZone(system)||!zoneSingles.Add(system))continue;
                    Vector3 centre=galaxy.Stars[system].Position;
                    double reach=pirates.SystemReach(one,least);
                    DrawPirateBlob(map,bounds,centre.x-reach,centre.z-reach,centre.x+reach,centre.z+reach,
                        (x,z)=>pirates.SystemField(one,system,x,z,least));
                }
            }
        }

        private bool InKnownPirateZone(int system)
        {
            foreach(var one in pirates.Bases)
                if(KnownPirateBase(one)&&pirates.InZone(one,system))return true;
            return false;
        }

        private void DrawPirateBlob(Rect map,Rect bounds,double minX,double minZ,double maxX,double maxZ,System.Func<double,double,double> field)
        {
            FillPirateBlob(map,bounds,minX,minZ,maxX,maxZ,field);
            BeginStarmapLines();
            for(int i=0;i<zoneBorder.Count;i+=2)
                DrawStarmapConnection(zoneBorder[i],zoneBorder[i+1],new Color(.9f,.15f,.12f,1f));
            EndStarmapLines();
        }
        // Over the stars: the base itself.
        private void DrawStarmapPirateBases(Rect map,Rect bounds)
        {
            if(!showPirateZones||pirates==null||piratesGalaxy!=galaxy)return;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.UpperCenter,fontSize=10,normal={textColor=new Color(1f,.55f,.5f)}};
            // A ring round each system under Incursion, once the system is charted.
            foreach(var incursion in pirates.Incursions)
            {
                if(!KnownStar(incursion.System))continue;
                Vector3 struck=galaxy.Stars[incursion.System].Position;
                float ringX=(struck.x-bounds.xMin)/bounds.width*map.width,ringY=(bounds.yMax-struck.z)/bounds.height*map.height;
                if(ringX>=0f&&ringX<=map.width&&ringY>=0f&&ringY<=map.height)
                    DrawRadarCircle(ringX-.75f,ringY-.75f,8f,new Color(1f,.25f,.15f,1f));
            }
            foreach(var one in pirates.Bases)
            {
                if(!KnownPirateBase(one))continue;
                Vector3 position=galaxy.Stars[one.System].Position;
                float x=(position.x-bounds.xMin)/bounds.width*map.width;
                float y=(bounds.yMax-position.z)/bounds.height*map.height;
                if(x<0f||x>map.width||y<0f||y>map.height)continue;
                DrawStationTypeIcon(new Rect(x-6f,y-14f,12f,12f),(int)Archetype.PirateHaven);
                if(starmapExpanded)GUI.Label(new Rect(x-90f,y+3f,180f,18f),PirateBaseName(one),style);
            }
        }

        // Fills a blob square by square, only within the map, and collects its border: inside
        // where the field is negative. The drawing calls used here ignore the map's own clipping.
        private void FillPirateBlob(Rect map,Rect bounds,double minX,double minZ,double maxX,double maxZ,System.Func<double,double,double> field)
        {
            zoneBorder.Clear();
            float left=Mathf.Max(0f,(float)((minX-bounds.xMin)/bounds.width*map.width));
            float right=Mathf.Min(map.width,(float)((maxX-bounds.xMin)/bounds.width*map.width));
            float top=Mathf.Max(0f,(float)((bounds.yMax-maxZ)/bounds.height*map.height));
            float bottom=Mathf.Min(map.height,(float)((bounds.yMax-minZ)/bounds.height*map.height));
            if(right<=left||bottom<=top)return;
            int columns=Mathf.CeilToInt((right-left)/ZoneCell),rows=Mathf.CeilToInt((bottom-top)/ZoneCell);
            Vector2 Corner(int column,int row)=>new Vector2(Mathf.Min(right,left+column*ZoneCell),Mathf.Min(bottom,top+row*ZoneCell));
            if(zoneField.Length<(columns+1)*(rows+1))zoneField=new float[(columns+1)*(rows+1)];
            for(int row=0;row<=rows;row++)
                for(int column=0;column<=columns;column++)
                {
                    Vector2 point=Corner(column,row);
                    zoneField[row*(columns+1)+column]=(float)field(
                        bounds.xMin+point.x/map.width*bounds.width,bounds.yMax-point.y/map.height*bounds.height);
                }

            // Sets up the line material, which suits filled shapes too.
            BeginStarmapLines();
            EndStarmapLines();
            if(starmapLineMaterial==null)return;
            starmapLineMaterial.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            GL.Color(new Color(.9f,.1f,.1f,.2f));
            for(int row=0;row<rows;row++)
                for(int column=0;column<columns;column++)
                {
                    zoneShape.Clear();
                    zoneOnEdge.Clear();
                    for(int side=0;side<4;side++)
                    {
                        int next=(side+1)%4;
                        int ax=column+(side==1||side==2?1:0),ay=row+(side>=2?1:0);
                        int bx=column+(next==1||next==2?1:0),by=row+(next>=2?1:0);
                        float a=zoneField[ay*(columns+1)+ax],b=zoneField[by*(columns+1)+bx];
                        if(a<=0f){zoneShape.Add(Corner(ax,ay));zoneOnEdge.Add(false);}
                        if(a<=0f!=b<=0f){zoneShape.Add(Vector2.Lerp(Corner(ax,ay),Corner(bx,by),a/(a-b)));zoneOnEdge.Add(true);}
                    }
                    for(int n=2;n<zoneShape.Count;n++)
                    {
                        GL.Vertex3(zoneShape[0].x,zoneShape[0].y,0f);
                        GL.Vertex3(zoneShape[n-1].x,zoneShape[n-1].y,0f);
                        GL.Vertex3(zoneShape[n].x,zoneShape[n].y,0f);
                    }
                    for(int n=0;n<zoneShape.Count;n++)
                    {
                        int next=(n+1)%zoneShape.Count;
                        if(!zoneOnEdge[n]||!zoneOnEdge[next])continue;
                        zoneBorder.Add(zoneShape[n]);
                        zoneBorder.Add(zoneShape[next]);
                    }
                }
            GL.End();
        }
    }
}
