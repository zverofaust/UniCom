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
        private const int ZoneSteps=72;
        private readonly List<Vector2> zoneOutline=new List<Vector2>();
        private readonly List<Vector2> zoneSlice=new List<Vector2>();
        private readonly List<Vector2> zoneClipped=new List<Vector2>();

        private bool KnownPirateBase(PirateBase one)=>one.Known||revealPirateBases||showAllStellarObjects;

        // A Haven is learned of by exploring or scanning its system, then or since. A Freeport
        // only by being in its system while it is there.
        private void UpdatePirateDiscovery()
        {
            if(pirates==null||piratesGalaxy!=galaxy||ship==null)return;
            foreach(var one in pirates.Bases)
            {
                if(one.Known)continue;
                float radius=galaxy.SystemRadius(one.System);
                if(one.Haven&&(exploredSystems.Contains(one.System)||scannedSystems.Contains(one.System))||
                    (ship.position-galaxy.Stars[one.System].Position).sqrMagnitude<=radius*radius)one.Known=true;
            }
        }

        // Under the stars and jump links.
        private void DrawStarmapPirateZones(Rect map,Rect bounds)
        {
            if(!showPirateZones||pirates==null||piratesGalaxy!=galaxy)return;
            foreach(var one in pirates.Bases)
            {
                if(!KnownPirateBase(one))continue;
                pirates.ZoneCentre(one,out double centreX,out double centreZ);
                Vector2 Point(double x,double z)=>new Vector2((float)((x-bounds.xMin)/bounds.width*map.width),(float)((bounds.yMax-z)/bounds.height*map.height));
                zoneOutline.Clear();
                for(int i=0;i<ZoneSteps;i++)
                {
                    double angle=i*2d*System.Math.PI/ZoneSteps,edge=pirates.ZoneEdge(one,angle);
                    zoneOutline.Add(Point(centreX+edge*System.Math.Cos(angle),centreZ+edge*System.Math.Sin(angle)));
                }
                FillMapShape(Point(centreX,centreZ),zoneOutline,map.size,new Color(.9f,.1f,.1f,.2f));
                BeginStarmapLines();
                for(int i=0;i<ZoneSteps;i++)
                    DrawStarmapConnection(zoneOutline[i],zoneOutline[(i+1)%ZoneSteps],new Color(.9f,.15f,.12f,1f));
                EndStarmapLines();
            }
        }

        // Over the stars: the base itself.
        private void DrawStarmapPirateBases(Rect map,Rect bounds)
        {
            if(!showPirateZones||pirates==null||piratesGalaxy!=galaxy)return;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.UpperCenter,fontSize=10,normal={textColor=new Color(1f,.55f,.5f)}};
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

        // Fills a shape that can be seen whole from its centre, cut off at the map's edges. The
        // drawing calls used here ignore the map's own clipping.
        private void FillMapShape(Vector2 centre,List<Vector2> outline,Vector2 size,Color color)
        {
            // Sets up the line material, which suits filled shapes too.
            BeginStarmapLines();
            EndStarmapLines();
            if(starmapLineMaterial==null)return;
            starmapLineMaterial.SetPass(0);
            GL.Begin(GL.TRIANGLES);
            GL.Color(color);
            for(int i=0;i<outline.Count;i++)
            {
                zoneSlice.Clear();
                zoneSlice.Add(centre);
                zoneSlice.Add(outline[i]);
                zoneSlice.Add(outline[(i+1)%outline.Count]);
                ClipSide(zoneSlice,0,0f,1f);
                ClipSide(zoneSlice,0,size.x,-1f);
                ClipSide(zoneSlice,1,0f,1f);
                ClipSide(zoneSlice,1,size.y,-1f);
                for(int n=2;n<zoneSlice.Count;n++)
                {
                    GL.Vertex3(zoneSlice[0].x,zoneSlice[0].y,0f);
                    GL.Vertex3(zoneSlice[n-1].x,zoneSlice[n-1].y,0f);
                    GL.Vertex3(zoneSlice[n].x,zoneSlice[n].y,0f);
                }
            }
            GL.End();
        }

        // Keeps the part of a shape on the inner side of one straight edge.
        private void ClipSide(List<Vector2> shape,int axis,float limit,float inward)
        {
            zoneClipped.Clear();
            for(int i=0;i<shape.Count;i++)
            {
                Vector2 a=shape[i],b=shape[(i+1)%shape.Count];
                float da=(a[axis]-limit)*inward,db=(b[axis]-limit)*inward;
                if(da>=0f)zoneClipped.Add(a);
                if(da>=0f!=db>=0f)zoneClipped.Add(Vector2.Lerp(a,b,da/(da-db)));
            }
            shape.Clear();
            shape.AddRange(zoneClipped);
        }
    }
}
