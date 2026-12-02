using UnityEngine;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private enum MapGlyph { Light, Medium, Large, DerelictLight, DerelictMedium, DerelictLarge, Station, Bridge, Outpost, Wreck, Asteroid, Comet, Anomaly, Unknown, Player, Transport, Freighter, OutlawStation }
        private static readonly Color NeutralMapColor = new Color32(197,203,209,255);
        private static readonly Color UniComMapColor = new Color32(87,158,255,255);
        private static readonly Color OutlawMapColor = new Color32(255,153,60,255);
        private static readonly Color HostileMapColor = new Color32(240,92,96,255);
        private readonly Dictionary<MapGlyph, Texture2D> mapGlyphs = new Dictionary<MapGlyph, Texture2D>();
        private readonly Dictionary<string, Texture2D> celestialMapIcons = new Dictionary<string, Texture2D>();
        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b-a;
            return (p-a-d*Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.0001f,d.sqrMagnitude))).magnitude;
        }
        private static float PolygonDistance(Vector2 p, params Vector2[] vertices)
        {
            float distance = 10f;
            bool inside = false;
            for(int i=0,j=vertices.Length-1;i<vertices.Length;j=i++)
            {
                Vector2 a=vertices[i], b=vertices[j];
                distance=Mathf.Min(distance,SegmentDistance(p,a,b));
                if ((a.y>p.y)!=(b.y>p.y) && p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x) inside=!inside;
            }
            return inside ? -distance : distance;
        }
        private static float GlyphDistance(MapGlyph glyph, Vector2 p)
        {
            float r=p.magnitude;
            switch(glyph)
            {
                case MapGlyph.Light: return PolygonDistance(p,new Vector2(0,.72f),new Vector2(-.72f,-.55f),new Vector2(.72f,-.55f));
                case MapGlyph.DerelictLight: return Mathf.Abs(r-.62f)-.13f;
                case MapGlyph.Medium:
                case MapGlyph.DerelictMedium:
                    float triangle=PolygonDistance(p,new Vector2(0,.9f),new Vector2(-.62f,-.78f),new Vector2(0,-.43f),new Vector2(.62f,-.78f));
                    return glyph==MapGlyph.Medium ? triangle : Mathf.Abs(triangle)-.11f;
                case MapGlyph.Large: return PolygonDistance(p,new Vector2(0,.95f),new Vector2(-.55f,-.45f),new Vector2(-.23f,-.88f),new Vector2(.23f,-.88f),new Vector2(.55f,-.45f));
                case MapGlyph.Transport: return PolygonDistance(p,new Vector2(0,.9f),new Vector2(-.58f,0),new Vector2(0,-.9f),new Vector2(.58f,0));
                case MapGlyph.Freighter: return PolygonDistance(p,new Vector2(0,.9f),new Vector2(-.78f,.45f),new Vector2(-.78f,-.45f),new Vector2(0,-.9f),new Vector2(.78f,-.45f),new Vector2(.78f,.45f));
                case MapGlyph.DerelictLarge: return Mathf.Abs(Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y))-.65f)-.12f;
                case MapGlyph.Station:
                    return Mathf.Min(r-.19f,Mathf.Abs(PolygonDistance(p,new Vector2(0,.84f),new Vector2(.73f,.42f),new Vector2(.73f,-.42f),new Vector2(0,-.84f),new Vector2(-.73f,-.42f),new Vector2(-.73f,.42f)))-.10f);
                case MapGlyph.OutlawStation:
                    // Jawless skull: cranium, cheekbones and upper teeth, with
                    // transparent eye sockets and nasal cavity.
                    float skull=PolygonDistance(p,new Vector2(-.76f,.30f),new Vector2(-.62f,.68f),
                        new Vector2(-.28f,.86f),new Vector2(.28f,.86f),new Vector2(.62f,.68f),
                        new Vector2(.76f,.30f),new Vector2(.70f,-.12f),new Vector2(.40f,-.32f),
                        new Vector2(.35f,-.62f),new Vector2(-.35f,-.62f),new Vector2(-.40f,-.32f),
                        new Vector2(-.70f,-.12f));
                    float eye=Mathf.Min((p-new Vector2(-.32f,.12f)).magnitude,(p-new Vector2(.32f,.12f)).magnitude)-.22f;
                    float nose=PolygonDistance(p,new Vector2(0,-.12f),new Vector2(-.13f,-.37f),new Vector2(.13f,-.37f));
                    float teeth=Mathf.Min(Mathf.Abs(p.x-.12f),Mathf.Abs(p.x+.12f))-.042f;
                    teeth=Mathf.Max(teeth,p.y+.44f);
                    return Mathf.Max(skull,-Mathf.Min(Mathf.Min(eye,nose),teeth));
                case MapGlyph.Bridge: return Mathf.Min(Mathf.Abs(r-.78f),Mathf.Abs(r-.43f))-.095f;
                case MapGlyph.Outpost: return Mathf.Abs(Mathf.Abs(p.x)+Mathf.Abs(p.y)-.85f)-.13f;
                case MapGlyph.Wreck: return Mathf.Min(SegmentDistance(p,new Vector2(-.65f,-.65f),new Vector2(.65f,.65f)),SegmentDistance(p,new Vector2(-.65f,.65f),new Vector2(.65f,-.65f)))-.12f;
                case MapGlyph.Asteroid: return PolygonDistance(p,new Vector2(-.7f,.2f),new Vector2(-.2f,.75f),new Vector2(.6f,.55f),new Vector2(.8f,-.2f),new Vector2(.1f,-.75f),new Vector2(-.65f,-.5f));
                case MapGlyph.Comet: return Mathf.Min((p-new Vector2(.35f,.35f)).magnitude-.33f,PolygonDistance(p,new Vector2(-.85f,-.85f),new Vector2(.15f,.55f),new Vector2(.55f,.15f)));
                case MapGlyph.Anomaly: return Mathf.Min(r-.12f,Mathf.Max(Mathf.Abs(r-.72f)-.10f,-Mathf.Cos(Mathf.Atan2(p.y,p.x)*4f)*.2f));
                case MapGlyph.Player: return PolygonDistance(p,new Vector2(0,.9f),new Vector2(-.65f,-.75f),new Vector2(0,-.35f),new Vector2(.65f,-.75f));
                default:
                    float arc=Mathf.Abs((p-new Vector2(0,.38f)).magnitude-.35f)-.12f;
                    arc=Mathf.Max(arc,p.y<.38f && p.x<0f ? .1f : -1f);
                    return Mathf.Min(Mathf.Min(arc,SegmentDistance(p,new Vector2(.24f,.12f),new Vector2(0,-.25f))-.12f),(p-new Vector2(0,-.65f)).magnitude-.13f);
            }
        }
        private Texture2D MapGlyphTexture(MapGlyph glyph)
        {
            if(mapGlyphs.TryGetValue(glyph,out var texture)) return texture;
            const int size=64;
            texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                Vector2 p=new Vector2((x+.5f)*2f/size-1f,(y+.5f)*2f/size-1f);
                pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(.5f-GlyphDistance(glyph,p)*size*.5f));
            }
            texture.SetPixels(pixels); texture.Apply(false,true);
            mapGlyphs[glyph]=texture; return texture;
        }
        private void DrawMapGlyph(MapGlyph glyph,float x,float y,float size,Color color,float angle=0f)
        {
            var old=GUI.color; var matrix=GUI.matrix;
            GUI.color=color;
            if(angle!=0f) GUIUtility.RotateAroundPivot(angle,new Vector2(x,y));
            GUI.color=Color.black;
            for(int ox=-1;ox<=1;ox++)for(int oy=-1;oy<=1;oy++)if(ox!=0||oy!=0)GUI.DrawTexture(new Rect(x-size*.5f+ox,y-size*.5f+oy,size,size),MapGlyphTexture(glyph));
            GUI.color=color;
            GUI.DrawTexture(new Rect(x-size*.5f,y-size*.5f,size,size),MapGlyphTexture(glyph));
            GUI.matrix=matrix; GUI.color=old;
        }
        private Texture2D CelestialMapIcon(string key)
        {
            if(!celestialMapIcons.TryGetValue(key,out var texture))
            {
                texture=Resources.Load<Texture2D>("MapIcons/"+key);
                celestialMapIcons[key]=texture;
            }
            return texture;
        }
        private void DrawCelestialMapIcon(string key,float x,float y,float size,Color fallback)
        {
            var texture=CelestialMapIcon(key);
            if(texture==null) { DrawRadarDisc(x,y,size*.5f,fallback); return; }
            var old=GUI.color; GUI.color=Color.white;
            GUI.DrawTexture(new Rect(x-size*.5f,y-size*.5f,size,size),texture,ScaleMode.ScaleToFit);
            GUI.color=old;
        }
        private float MapBodySize(GalaxyChunkPrototype.Body body,float scale)
        {
            switch(body.Kind)
            {
                case GalaxyChunkPrototype.BodyKind.Star: return Mathf.Max(14f,body.Radius*scale*2f);
                case GalaxyChunkPrototype.BodyKind.Moon: return Mathf.Max(7f,body.Radius*scale*2f);
                case GalaxyChunkPrototype.BodyKind.Station:
                case GalaxyChunkPrototype.BodyKind.JumpBridge:
                case GalaxyChunkPrototype.BodyKind.Wormhole: return 14f;
                default: return Mathf.Max(10f,body.Radius*scale*2f);
            }
        }
        private bool SensorStationHostile(GalaxyChunkPrototype.Body body)=>
            body.Kind==GalaxyChunkPrototype.BodyKind.Station&&GalaxyChunkPrototype.IsOutlawStation(body.StationType)&&!StationDockPermitted(body);
        private Color SensorOutlawStationColor(GalaxyChunkPrototype.Body body)=>SensorStationHostile(body)?HostileMapColor:OutlawMapColor;
        private void DrawMapBody(GalaxyChunkPrototype.Body body,float x,float y,float size)
        {
            switch(body.Kind)
            {
                case GalaxyChunkPrototype.BodyKind.Wormhole: DrawMapGlyph(MapGlyph.Anomaly,x,y,size,body.Tint); break;
                case GalaxyChunkPrototype.BodyKind.Station:
                    bool outlaw=GalaxyChunkPrototype.IsOutlawStation(body.StationType);
                    DrawMapGlyph(outlaw?MapGlyph.OutlawStation:MapGlyph.Station,x,y,size,outlaw?SensorOutlawStationColor(body):NeutralMapColor); break;
                case GalaxyChunkPrototype.BodyKind.JumpBridge: DrawMapGlyph(MapGlyph.Bridge,x,y,size,NeutralMapColor); break;
                case GalaxyChunkPrototype.BodyKind.Star: DrawCelestialMapIcon("star",x,y,size,body.Tint); break;
                default: DrawCelestialMapIcon("planet_"+char.ToLowerInvariant(body.PlanetClass),x,y,size,body.Tint); break;
            }
        }
        private MapGlyph ShipMapGlyph(string type)
        {
            if(type=="shuttle"||type=="cutter") return MapGlyph.Light;
            if(type=="transport") return MapGlyph.Transport;
            if(type=="freighter") return MapGlyph.Freighter;
            if(type=="cruiser"||type=="battlecruiser"||type=="battleship"||type=="dreadnought"||type=="freighter") return MapGlyph.Large;
            return MapGlyph.Medium;
        }
        private void DrawLegendGlyph(int index,float x,float y,float size)
        {
            switch(index)
            {
                case 0: DrawMapGlyph(MapGlyph.Light,x,y,size,NeutralMapColor); break;
                case 1: DrawMapGlyph(MapGlyph.Medium,x,y,size,NeutralMapColor); break;
                case 2: DrawMapGlyph(MapGlyph.Large,x,y,size,NeutralMapColor); break;
                case 3: DrawMapGlyph(MapGlyph.Station,x,y,size,NeutralMapColor); break;
                case 4: DrawMapGlyph(MapGlyph.Bridge,x,y,size,NeutralMapColor); break;
                case 5: DrawMapGlyph(MapGlyph.Outpost,x,y,size,NeutralMapColor); break;
                case 6: DrawMapGlyph(MapGlyph.DerelictMedium,x,y,size,NeutralMapColor); break;
                case 7: DrawMapGlyph(MapGlyph.Light,x,y,size,UniComMapColor); break;
                case 8: case 10: DrawMapGlyph(MapGlyph.Light,x,y,size,NeutralMapColor); break;
                case 9: DrawMapGlyph(MapGlyph.Light,x,y,size,HostileMapColor); break;
                case 11: DrawCelestialMapIcon("planet_m",x,y,size,NeutralMapColor); break;
                case 12: DrawCelestialMapIcon("planet_d",x,y,size*.7f,NeutralMapColor); break;
                case 13: DrawCelestialMapIcon("star",x,y,size,NeutralMapColor); break;
                case 14: DrawMapGlyph(MapGlyph.Asteroid,x,y,size,NeutralMapColor); break;
                case 20: DrawMapGlyph(MapGlyph.Unknown,x,y,size,NeutralMapColor); break;
                case 21: DrawMapGlyph(MapGlyph.Anomaly,x,y,size,NeutralMapColor); break;
                case 22: DrawMapGlyph(MapGlyph.Transport,x,y,size,NeutralMapColor); break;
                case 23: DrawMapGlyph(MapGlyph.Freighter,x,y,size,NeutralMapColor); break;
                case (int)RadarFilter.GravityWells: DrawGravityWellCircle(x,y,size*.43f); break;
                case (int)RadarFilter.PirateHavens: DrawMapGlyph(MapGlyph.OutlawStation,x,y,size,FederationStanding>-5f?HostileMapColor:OutlawMapColor); break;
            }
        }
    }
}
