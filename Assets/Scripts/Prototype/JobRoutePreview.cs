using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
    // A small, display-only Starmap showing where a Job Board offer would send the player (#53).
    // It uses the Starmap's default display settings, whatever the player has chosen there.
    public sealed partial class SpaceMovementPrototype
    {
        private Body routePreviewOrigin,routePreviewDestination;
        private Rect routePreviewRect;
        private const float RoutePreviewPadding=28f;
        // Keeps nearby systems from filling the preview: a share of the whole galaxy's width.
        private const float RoutePreviewLeastSpan=.1f;
        private bool RoutePreviewOpen=>routePreviewDestination!=null&&IsDocked&&
            dockedStation==routePreviewOrigin&&!dockingWindowMinimized;

        private void OpenRoutePreview(Body destination)
        {
            var mouse=Mouse.current;
            if(!IsDocked||destination==null||mouse==null)return;
            routePreviewOrigin=dockedStation;
            routePreviewDestination=destination;
            // The size of the minimized Starmap, beside the click and kept on screen.
            float width=Mathf.Max(220f,Screen.width*HudRowWeights[0]),height=Mathf.Max(200f,HudHeight-23f);
            Vector2 pointer=mouse.position.ReadValue();
            float x=pointer.x+24f,y=Screen.height-pointer.y-height*.5f;
            if(x+width>Screen.width-4f)x=pointer.x-24f-width;
            routePreviewRect=new Rect(Mathf.Clamp(x,4f,Mathf.Max(4f,Screen.width-width-4f)),
                Mathf.Clamp(y,PlayerStatusFullInset+4f,Mathf.Max(PlayerStatusFullInset+4f,Screen.height-height-4f)),width,height);
        }

        private void CloseRoutePreview()
        {
            routePreviewOrigin=routePreviewDestination=null;
        }

        private bool OverRoutePreview(Vector2 point)=>RoutePreviewOpen&&routePreviewRect.Contains(point);

        // Runs before any window. Nothing inside the preview reaches what is underneath, and the
        // click that dismisses it does nothing else.
        private void HandleRoutePreviewInput()
        {
            if(!RoutePreviewOpen){CloseRoutePreview();return;}
            Event e=Event.current;
            bool inside=routePreviewRect.Contains(e.mousePosition);
            if(e.type==EventType.MouseDown)
            {
                if(!inside)CloseRoutePreview();
                e.Use();
            }
            else if(inside&&(e.type==EventType.MouseUp||e.type==EventType.MouseDrag||
                e.type==EventType.ScrollWheel||e.type==EventType.ContextClick))e.Use();
        }

        // Runs after every window, so that the preview is on top.
        private void DrawRoutePreview()
        {
            if(!RoutePreviewOpen||Event.current.type!=EventType.Repaint)return;
            DrawOpaqueDockingBackground(routePreviewRect);
            GUI.Box(routePreviewRect,GUIContent.none);
            var map=new Rect(routePreviewRect.x+3,routePreviewRect.y+3,routePreviewRect.width-6,routePreviewRect.height-6);
            GUI.Box(map,GUIContent.none);

            // The shared map drawing reads these, so they hold their defaults while it runs.
            StarColorMode colorMode=starColorMode;
            bool wanted=showWantedMap,smooth=smoothBorders,wormholes=showChartedWormholes;
            Vector2 clip=starmapClipSize;
            starColorMode=StarColorMode.None;showWantedMap=smoothBorders=showChartedWormholes=true;
            starmapClipSize=map.size;
            GUI.BeginGroup(map);
            DrawRoutePreviewContents(map,RoutePreviewBounds(map));
            GUI.EndGroup();
            starColorMode=colorMode;showWantedMap=wanted;smoothBorders=smooth;showChartedWormholes=wormholes;
            starmapClipSize=clip;
        }

        // Both ends of the route in view, with the same world units per pixel on both axes.
        private Rect RoutePreviewBounds(Rect map)
        {
            Vector3 from=RoutePreviewEnd(routePreviewOrigin),to=RoutePreviewEnd(routePreviewDestination);
            Rect full=galaxy.Bounds;
            float perPixel=Mathf.Max(
                Mathf.Abs(to.x-from.x)/Mathf.Max(1f,map.width-RoutePreviewPadding*2f),
                Mathf.Abs(to.z-from.z)/Mathf.Max(1f,map.height-RoutePreviewPadding*2f),
                Mathf.Max(full.width,full.height)*RoutePreviewLeastSpan/Mathf.Max(1f,Mathf.Min(map.width,map.height)));
            float width=perPixel*map.width,height=perPixel*map.height;
            return new Rect((from.x+to.x-width)*.5f,(from.z+to.z-height)*.5f,width,height);
        }

        // A system is drawn at its star. Within one system the stations themselves are the ends.
        private Vector3 RoutePreviewEnd(Body station)=>
            routePreviewOrigin.SystemIndex==routePreviewDestination.SystemIndex
                ?station.Position:galaxy.Stars[station.SystemIndex].Position;

        private void DrawRoutePreviewContents(Rect map,Rect bounds)
        {
            Vector2 Point(Vector3 p)=>new Vector2((p.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-p.z)/bounds.height*map.height);
            bool Shown(Vector2 p)=>p.x>=0&&p.x<=map.width&&p.y>=0&&p.y<=map.height;
            DrawWantedMapFill(map,bounds);
            DrawStarmapJumpLinks(map,bounds);
            foreach(var star in galaxy.Stars)
            {
                if(!KnownStar(star.SystemIndex))continue;
                Vector2 p=Point(star.Position);
                if(!Shown(p))continue;
                DrawChartedStar(star.SystemIndex,p.x,p.y);
                if(worldTraffic!=null&&worldTraffic.PlayerAlertLevel>0&&worldTraffic.PlayerAlertLevel<=3&&worldTraffic.PlayerAlertSystem==star.SystemIndex)
                    DrawRadarCircle(p.x-.75f,p.y-.75f,5.5f,new Color(1f,.18f,.15f,.95f));
            }
            // Station symbols, laid out as on the Starmap. Bandit Outposts are never charted.
            var stations=galaxy.Bodies.Where(body=>body.Kind==GalaxyChunkPrototype.BodyKind.Station&&
                body.StationType!=GalaxyChunkPrototype.StationArchetype.BanditOutpost&&!UnfoundFreeport(body)).GroupBy(body=>body.SystemIndex);
            foreach(var group in stations)
            {
                var star=galaxy.Stars[group.Key];
                if(IsUnexploredStar(star)||!KnownStar(star.SystemIndex))continue;
                Vector2 p=Point(star.Position);
                if(!Shown(p))continue;
                int index=0;
                Color old=GUI.color;GUI.color=new Color(.65f,.65f,.65f);
                foreach(int type in group.Select(body=>(int)body.StationType).Distinct().OrderBy(type=>type))
                {
                    DrawStationTypeIcon(new Rect(p.x+5+(index%3)*12,p.y-15-(index/3)*12,11,11),type);
                    index++;
                }
                GUI.color=old;
            }
            DrawChartedWormholes(map,bounds);
            DrawSectorGrid(map,bounds);
            DrawQuadrants(map,bounds);
            DrawDashedRoute(Point(RoutePreviewEnd(routePreviewOrigin)),Point(RoutePreviewEnd(routePreviewDestination)),
                new Color(.30f,.95f,.40f,.95f));
            Vector2 player=Point(ship.position);
            DrawRadarLine(new Rect(player.x-2f,player.y-2f,4f,4f),new Color(0.25f,1f,0.92f));
        }
    }
}
