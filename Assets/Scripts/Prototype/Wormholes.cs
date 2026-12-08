using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float WormholeFrameSeconds = .12f;
        private const float WormholeDiameter = 25f;
        private readonly Dictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body> wormholePairs =
            new Dictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body>();
        private readonly HashSet<GalaxyChunkPrototype.Body> chartedWormholes = new HashSet<GalaxyChunkPrototype.Body>();
        private readonly Dictionary<GalaxyChunkPrototype.Body, SpriteRenderer> wormholeVisuals =
            new Dictionary<GalaxyChunkPrototype.Body, SpriteRenderer>();
        private Sprite[] wormholeIdle;
        private GalaxyChunkPrototype.Body wormholeTransitSource;
        private bool WormholeInSensorRange(GalaxyChunkPrototype.Body body) =>
            ship != null && (body.Position-ship.position).sqrMagnitude <= BaseSensorRange*BaseSensorRange;

        private Sprite[] LoadWormholeFrames(string folder,int count)
        {
            var frames = new Sprite[count];
            for(int i=0;i<count;i++)
            {
                var tex=Resources.Load<Texture2D>("Wormholes/"+folder+"Frame"+i);
                if(tex!=null) frames[i]=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100f);
                else Debug.LogWarning("Missing wormhole frame "+folder+i);
            }
            return frames;
        }
        private bool FindWormholePosition(System.Random rng, Vector3? other, out Vector3 position)
        {
            Rect bounds=galaxy.Bounds;
            float extent=Mathf.Min(bounds.width,bounds.height)*.48f;
            float minPair=Mathf.Min(150000f,extent*.65f);
            for(int i=0;i<30000;i++)
            {
                var p=new Vector3((float)(rng.NextDouble()*2-1)*extent,0,(float)(rng.NextDouble()*2-1)*extent);
                if(p.sqrMagnitude>extent*extent || galaxy.IsInsideSolarSystem(p)) continue;
                if(other.HasValue && (p-other.Value).sqrMagnitude<minPair*minPair) continue;
                bool clear=true;
                foreach(var end in wormholePairs.Keys)
                    if((p-end.Position).sqrMagnitude<40000f*40000f) {clear=false;break;}
                if(!clear) continue;
                position=p;return true;
            }
            position=Vector3.zero;return false;
        }
        private void CreateWormholes()
        {
            wormholeIdle=LoadWormholeFrames("",8);
            var rng=new System.Random(unchecked(galaxy.GalaxySeed ^ 0x574F524D));
            int count=1+galaxy.Stars.Count/100;
            for(int i=0;i<count;i++)
            {
                if(!FindWormholePosition(rng,null,out var a) || !FindWormholePosition(rng,a,out var b))
                { Debug.LogWarning("UniCom: unable to place wormhole pair "+(i+1)); continue; }
                var first=galaxy.AddWormhole(a,"Wormhole "+(i+1)+"-A");
                var second=galaxy.AddWormhole(b,"Wormhole "+(i+1)+"-B");
                wormholePairs.Add(first,second);wormholePairs.Add(second,first);
                CreateWormholeVisual(first);CreateWormholeVisual(second);
            }
            Debug.Log("UniCom: generated "+wormholePairs.Count/2+" wormhole connections.");
        }
        private void CreateWormholeVisual(GalaxyChunkPrototype.Body body)
        {
            var obj=new GameObject(body.Name);
            obj.transform.SetParent(transform);
            obj.transform.position=body.Position+Vector3.up*.05f;
            Vector3 inward=FlatDirection(body.Position-wormholePairs[body].Position);
            Quaternion cameraFacing=Quaternion.Euler(65f,0f,0f)*Quaternion.Euler(0f,180f,0f);
            Vector3 spriteUpAtZero=cameraFacing*Vector3.up;
            float baseAngle=Mathf.Atan2(spriteUpAtZero.x,spriteUpAtZero.z)*Mathf.Rad2Deg;
            float targetAngle=Mathf.Atan2(inward.x,inward.z)*Mathf.Rad2Deg;
            obj.transform.rotation=Quaternion.Euler(0f,targetAngle-baseAngle,0f)*cameraFacing;
            var renderer=obj.AddComponent<SpriteRenderer>();
            renderer.sortingOrder=1;
            wormholeVisuals.Add(body,renderer);
            body.ArtworkVisual=obj.transform;
            SetWormholeFrame(body,renderer,wormholeIdle[0]);
            obj.SetActive(false);
        }
        private void SetWormholeFrame(GalaxyChunkPrototype.Body body,SpriteRenderer renderer,Sprite frame)
        {
            if(frame==null)return;
            renderer.sprite=frame;body.ArtworkSprite=frame;
            renderer.transform.localScale=Vector3.one*(WormholeDiameter/Mathf.Max(frame.bounds.size.x,frame.bounds.size.y));
        }
        private void UpdateWormholeVisuals()
        {
            foreach(var pair in wormholeVisuals)
            {
                bool visible=WormholeInSensorRange(pair.Key);
                pair.Value.gameObject.SetActive(visible);
                if(!visible)continue;
                int frame=(int)(Time.time/WormholeFrameSeconds)%wormholeIdle.Length;
                SetWormholeFrame(pair.Key,pair.Value,wormholeIdle[frame]);
            }
        }
        private void ActivateWormhole(GalaxyChunkPrototype.Body source)
        {
            if(jumpTransitActive || IsDocked || !wormholePairs.TryGetValue(source,out var destination) ||
                Vector3.Distance(ship.position,source.Position)>JumpBridgeActivationRange)return;
            Vector3 entry = source.Position - ship.position;
            if (entry.sqrMagnitude < .01f) entry = ship.forward;
            galacticAutopilot = false;
            wormholeTransitSource = source;
            BeginPortalTransit(source, destination, entry, destination.Position-source.Position, true);
        }
        private void UpdateWormholeTransit(float dt) => UpdatePortalTransit(dt);
        private Vector2 WormholeMapPoint(GalaxyChunkPrototype.Body end,Rect map,Rect bounds) =>
            new Vector2((end.Position.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-end.Position.z)/bounds.height*map.height);
        private IEnumerable<GalaxyChunkPrototype.Body> VisibleStarmapWormholes()
        {
            foreach (var end in wormholePairs.Keys)
                if (showChartedWormholes && (showAllStellarObjects || chartedWormholes.Contains(end))) yield return end;
        }
        private void DrawChartedWormholes(Rect map,Rect bounds)
        {
            foreach(var end in VisibleStarmapWormholes())
            {
                var a=WormholeMapPoint(end,map,bounds);
                var other=wormholePairs[end];
                if(string.CompareOrdinal(end.Name,other.Name)<0)
                {
                    var b=WormholeMapPoint(other,map,bounds);
                    float length=Vector2.Distance(a,b);
                    if(length>.01f)
                    {
                        int steps=Mathf.Max(1,Mathf.CeilToInt(length/9f));
                        for(int i=0;i<steps;i++)
                        {
                            var p=Vector2.Lerp(a,b,(float)i/steps);
                            var q=Vector2.Lerp(a,b,Mathf.Min(1f,(i+.55f)/steps));
                            DrawStarmapConnection(p,q,end.Tint);
                        }
                    }
                }
                if(a.x<0||a.y<0||a.x>map.width||a.y>map.height)continue;
                // The selected one is drawn last, by DrawStarmapSelectionOnTop.
                if(end!=starmapSelection)MapIconLibrary.Draw("starmap_wormhole",a.x,a.y);
            }
        }
    }
}
