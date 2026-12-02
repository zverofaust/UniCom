using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly Dictionary<GalaxyChunkPrototype.Body,SpriteRenderer> stellarCoronae =
            new Dictionary<GalaxyChunkPrototype.Body,SpriteRenderer>();
        private Material stellarCoronaMaterial;
        private void UpdateStellarCoronae()
        {
            if(galaxy==null || ship==null)return;
            if(stellarCoronaMaterial==null)
            {
                Shader shader=Resources.Load<Shader>("FX/StellarCorona");
                if(shader==null)return;
                stellarCoronaMaterial=new Material(shader);
            }
            foreach(var star in galaxy.Stars)
            {
                float range=BaseSensorRange+star.Radius*3.5f;
                bool nearby=(star.Position-ship.position).sqrMagnitude<=range*range;
                if(!stellarCoronae.TryGetValue(star,out var renderer))
                {
                    if(!nearby)continue;
                    var obj=new GameObject(star.Name+" Corona");
                    obj.transform.SetParent(transform);
                    obj.transform.position=star.Position+Vector3.up*.15f;
                    obj.transform.rotation=Quaternion.Euler(65f,0f,0f)*Quaternion.Euler(0f,180f,0f);
                    obj.transform.localScale=Vector3.one*star.Radius*7f;
                    renderer=obj.AddComponent<SpriteRenderer>();
                    renderer.sprite=StellarCoronaSprite();
                    renderer.sharedMaterial=stellarCoronaMaterial;
                    renderer.sortingOrder=2;
                    var props=new MaterialPropertyBlock();
                    props.SetColor("_StarTint",star.Tint);
                    props.SetFloat("_Phase",star.SystemIndex*2.399963f);
                    renderer.SetPropertyBlock(props);
                    stellarCoronae.Add(star,renderer);
                }
                renderer.enabled=nearby;
            }
        }
        // System-wide environmental atmosphere, composited over the world camera
        // but behind IMGUI. The hazard and visual share the same deterministic beam.
        private const float GammaPassInterval=2f;
        private const float GammaRecontactInterval=GammaPassInterval*.15f;
        private const float GammaHalfAngle=5f;
        private const float GammaDamage=20f;
        private MeshRenderer stellarAtmosphereRenderer;
        private Material stellarAtmosphereMaterial;
        private Mesh stellarAtmosphereMesh;
        private float protostarHaze,neutronHaze;
        private Vector2 protostarDustScroll;
        private float protostarDustTwist;
        private GalaxyChunkPrototype.Body protostarAtmosphereSource;
        private GalaxyChunkPrototype.Body radiationStar,neutronAtmosphereSource;
        private bool gammaContact;
        private float lastGammaContact=float.NegativeInfinity;

        private GalaxyChunkPrototype.Body AtmosphereSystem(Vector3 position)
        {
            if(galaxy==null)return null;
            GalaxyChunkPrototype.Body closest=null;
            float nearest=float.PositiveInfinity;
            foreach(var star in galaxy.Stars)
            {
                float d=(star.Position-position).sqrMagnitude;
                float radius=galaxy.SystemRadius(star.SystemIndex);
                if(d<=radius*radius&&d<nearest){closest=star;nearest=d;}
            }
            return closest;
        }
        private Vector3 GammaBeamDirection(GalaxyChunkPrototype.Body star)
        {
            // Opposed beams sweep a stationary bearing twice per revolution.
            uint phase=unchecked((uint)galaxy.GalaxySeed*2654435761u+(uint)star.SystemIndex*2246822519u);
            float angle=(phase%36000u)*.01f+(float)(marketTime%(GammaPassInterval*2f))*180f/GammaPassInterval;
            return Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward;
        }
        private void UpdateGammaRadiation()
        {
            if(ship==null||galaxy==null||playerWrecked||lifepodActive||IsDocked||jumpTransitActive)
            {radiationStar=null;gammaContact=false;return;}
            var star=AtmosphereSystem(ship.position);
            if(star==null||star.StarType!=GalaxyChunkPrototype.StellarType.Neutron)
            {radiationStar=null;gammaContact=false;return;}
            if(radiationStar!=star){radiationStar=star;gammaContact=false;}
            Vector3 delta=ship.position-star.Position;delta.y=0f;
            bool exposed=delta.sqrMagnitude<.0001f||
                Mathf.Abs(Vector3.Dot(delta.normalized,GammaBeamDirection(star)))>=Mathf.Cos(GammaHalfAngle*Mathf.Deg2Rad);
            if(!exposed){gammaContact=false;return;}
            if(gammaContact)return;
            gammaContact=true;
            // Avoid repeat hits from tiny movements across a beam edge.
            if(marketTime-lastGammaContact<GammaRecontactInterval)return;
            lastGammaContact=(float)marketTime;
            if(ModuleActive("radiation"))
            {
                Log(ShipLog.Category.Systems,"Radiation Dampener absorbed a gamma radiation burst.");
                return;
            }
            var durability=ship.GetComponent<ShipDurability>();
            if(durability==null||durability.IsDestroyed)return;
            float shieldsBefore=durability.Shields,hullBefore=durability.Hull;
            // Incoming direction points back toward the source, matching
            // projectile shield flashes; normal damage consumes shields first.
            Vector3 incoming=delta.sqrMagnitude>.0001f?-delta.normalized:ship.forward;
            durability.ApplyDamage(GammaDamage,incoming);
            float shieldLoss=Mathf.Max(0f,shieldsBefore-durability.Shields);
            float hullLoss=Mathf.Max(0f,hullBefore-durability.Hull);
            Log(ShipLog.Category.Warning,"Gamma radiation burst: "+shieldLoss.ToString("0.#")+" shield damage, "+hullLoss.ToString("0.#")+" hull damage.");
        }
        private void CreateStellarAtmosphere()
        {
            Shader shader=Resources.Load<Shader>("FX/StellarAtmosphere");
            if(shader==null){Debug.LogWarning("UniCom: StellarAtmosphere shader missing.");return;}
            var obj=new GameObject("Stellar system atmosphere");
            obj.transform.SetParent(viewCamera.transform,false);
            obj.transform.localPosition=new Vector3(0f,0f,2f);
            stellarAtmosphereMesh=new Mesh{name="Atmosphere viewport quad"};
            stellarAtmosphereMesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            stellarAtmosphereMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            stellarAtmosphereMesh.triangles=new[]{0,2,1,0,3,2};
            stellarAtmosphereMesh.RecalculateBounds();
            obj.AddComponent<MeshFilter>().sharedMesh=stellarAtmosphereMesh;
            stellarAtmosphereRenderer=obj.AddComponent<MeshRenderer>();
            stellarAtmosphereMaterial=new Material(shader);
            stellarAtmosphereRenderer.sharedMaterial=stellarAtmosphereMaterial;
            stellarAtmosphereRenderer.sortingOrder=30000;
            stellarAtmosphereRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            stellarAtmosphereRenderer.receiveShadows=false;
        }
        private Vector3 AtmospherePlanePoint(float u,float v)
        {
            Ray ray=viewCamera.ViewportPointToRay(new Vector3(u,v,0f));
            if(Mathf.Abs(ray.direction.y)<.00001f)return ship.position;
            return ray.GetPoint(-ray.origin.y/ray.direction.y);
        }
        private void UpdateStellarAtmosphere()
        {
            if(ship==null||galaxy==null||viewCamera==null)return;
            var star=AtmosphereSystem(ship.position);
            bool dust=star!=null&&star.StarType==GalaxyChunkPrototype.StellarType.Protostar;
            bool neutron=star!=null&&star.StarType==GalaxyChunkPrototype.StellarType.Neutron;
            // Two seconds at full strength; no discontinuous jump at a boundary.
            float step=Time.unscaledDeltaTime*.5f;
            protostarHaze=Mathf.MoveTowards(protostarHaze,dust?1f:0f,step);
            neutronHaze=Mathf.MoveTowards(neutronHaze,neutron?1f:0f,step);
            if(dust)protostarAtmosphereSource=star;
            if(protostarHaze<=0f)protostarAtmosphereSource=null;
            bool visible=protostarHaze>0f||neutronHaze>0f;
            if(stellarAtmosphereRenderer==null&&visible)CreateStellarAtmosphere();
            if(stellarAtmosphereRenderer==null)return;
            stellarAtmosphereRenderer.enabled=visible;
            if(!visible)return;
            float height=viewCamera.orthographic?viewCamera.orthographicSize:2f*Mathf.Tan(viewCamera.fieldOfView*.5f*Mathf.Deg2Rad);
            stellarAtmosphereRenderer.transform.localScale=new Vector3(height*viewCamera.aspect,height,1f);
            // Keep the disk flow running until the exit fade reaches zero.
            if(protostarAtmosphereSource!=null)
            {
                var source=protostarAtmosphereSource;
                Vector3 radial=ship.position-source.Position;radial.y=0f;
                float distance=radial.magnitude;
                // Tangential disk flow in the current camera plane. Soften near
                // the core; a slight local twist replaces singular angular flow.
                Vector3 tangent=distance>.01f?Vector3.Cross(Vector3.up,radial/distance):Vector3.zero;
                Vector2 projected=new Vector2(Vector3.Dot(tangent,viewCamera.transform.right),Vector3.Dot(tangent,viewCamera.transform.up));
                float blend=distance/(distance+source.Radius*2f);
                protostarDustScroll-=projected*.07f*blend*Time.unscaledDeltaTime;
                protostarDustTwist=Mathf.Repeat(protostarDustTwist+.035f*(1f-blend)*Time.unscaledDeltaTime,Mathf.PI*2f);
            }
            stellarAtmosphereMaterial.SetVector("_DustScroll",new Vector4(protostarDustScroll.x,protostarDustScroll.y,0f,0f));
            stellarAtmosphereMaterial.SetFloat("_DustTwist",protostarDustTwist);
            stellarAtmosphereMaterial.SetFloat("_Dust",protostarHaze);
            stellarAtmosphereMaterial.SetFloat("_Radiation",neutronHaze);
            stellarAtmosphereMaterial.SetFloat("_Aspect",viewCamera.aspect);
            stellarAtmosphereMaterial.SetFloat("_Clock",Time.unscaledTime);
            stellarAtmosphereMaterial.SetFloat("_BeamEnabled",neutron?1f:0f);
            if(neutron)neutronAtmosphereSource=star;
            if(neutronHaze<=0f)neutronAtmosphereSource=null;
            // Keep the radial field moving during the exit fade. Beam activation
            // is still governed by actual system membership, exactly as before.
            if(neutronAtmosphereSource!=null)
            {
                var source=neutronAtmosphereSource;
                float radius=galaxy.SystemRadius(source.SystemIndex);
                Vector3 a=AtmospherePlanePoint(0,0),b=AtmospherePlanePoint(1,0),c=AtmospherePlanePoint(0,1);
                Vector3 o=(a-source.Position)/radius,u=(b-a)/radius,v=(c-a)/radius;
                Vector3 dir=GammaBeamDirection(source);
                stellarAtmosphereMaterial.SetFloat("_RadiationRadius",radius);
                stellarAtmosphereMaterial.SetVector("_PlaneOrigin",new Vector4(o.x,o.z,0,0));
                stellarAtmosphereMaterial.SetVector("_PlaneU",new Vector4(u.x,u.z,0,0));
                stellarAtmosphereMaterial.SetVector("_PlaneV",new Vector4(v.x,v.z,0,0));
                stellarAtmosphereMaterial.SetVector("_BeamAxis",new Vector4(dir.x,dir.z,0,0));
                stellarAtmosphereMaterial.SetFloat("_BeamCos",Mathf.Cos(GammaHalfAngle*Mathf.Deg2Rad));
            }
        }
        private static Sprite stellarCoronaSprite;
        private static Sprite StellarCoronaSprite()
        {
            if(stellarCoronaSprite!=null)return stellarCoronaSprite;
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            tex.SetPixels(new[]{Color.white,Color.white,Color.white,Color.white});
            tex.Apply(false,true);
            stellarCoronaSprite=Sprite.Create(tex,new Rect(0,0,2,2),new Vector2(.5f,.5f),2f,0,SpriteMeshType.FullRect);
            return stellarCoronaSprite;
        }
    }
}
