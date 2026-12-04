using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Sprite weaponGlowSprite;
        private Sprite WeaponGlowSprite()
        {
            if(weaponGlowSprite!=null)return weaponGlowSprite;
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                float r=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f))/31.5f;
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r*r),3)));
            }
            tex.Apply();tex.wrapMode=TextureWrapMode.Clamp;
            weaponGlowSprite=Sprite.Create(tex,new Rect(0,0,64,64),new Vector2(.5f,.5f),64);
            return weaponGlowSprite;
        }
        private SpriteRenderer WeaponGlow(Transform parent,string name,Color color)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=WeaponGlowSprite();sr.color=color;sr.sortingOrder=32;
            return sr;
        }
        private static void PlaceWeaponGlow(SpriteRenderer glow,Vector3 p,Vector3 dir,float width,float length)
        {
            glow.transform.position=p+Vector3.up*.08f;
            glow.transform.rotation=Quaternion.LookRotation(Vector3.down,dir);
            glow.transform.localScale=new Vector3(width,length,1);
        }
        private static bool PlasmaKind(WeaponKind k)=>k==WeaponKind.PlasmaBlaster||k==WeaponKind.PlasmaCannon;
        private static bool GuidedKind(WeaponKind k)=>k==WeaponKind.Missile||k==WeaponKind.Torpedo;
        private void InitializeShotFx(DirectionalShot shot)
        {
            var line=shot.line;var color=line.startColor;
            if(shot.beamDuration>0){
                shot.core=CombatLine("Beam white core");shot.core.transform.SetParent(line.transform,false);
                shot.core.sortingOrder=line.sortingOrder+1;
                shot.core.positionCount=2;shot.core.startWidth=shot.core.endWidth=line.startWidth*.32f;
                shot.core.startColor=shot.core.endColor=Color.Lerp(color,Color.white,.92f);
                line.startColor=line.endColor=new Color(color.r,color.g,color.b,.26f);
                shot.glow=WeaponGlow(line.transform,"Beam muzzle glow",Color.Lerp(color,Color.white,.7f));
                shot.hitGlow=WeaponGlow(line.transform,"Beam contact glow",Color.Lerp(color,Color.white,.8f));
            }else if(PlasmaKind(shot.kind)){
                shot.glow=WeaponGlow(line.transform,"Plasma envelope",new Color(color.r,color.g,color.b,.85f));
                shot.hitGlow=WeaponGlow(line.transform,"Plasma core",Color.Lerp(color,Color.white,.93f));
                line.startColor=new Color(color.r,color.g,color.b,0);line.endColor=new Color(color.r,color.g,color.b,.65f);
            }else if(GuidedKind(shot.kind)){
                bool torpedo=shot.kind==WeaponKind.Torpedo;
                line.positionCount=3;line.startWidth=torpedo?.42f:.19f;line.endWidth=torpedo?.12f:.035f;
                line.startColor=new Color(1,.83f,.55f,1);line.endColor=new Color(.55f,.55f,.55f,0);
                var obj=new GameObject("Guided smoke trail");obj.transform.SetParent(line.transform,false);obj.transform.position=shot.position;
                shot.smoke=obj.AddComponent<TrailRenderer>();shot.smoke.sharedMaterial=combatLineMaterial;shot.smoke.time=torpedo?.65f:.32f;
                shot.smoke.minVertexDistance=.35f;shot.smoke.startWidth=torpedo?1.15f:.32f;shot.smoke.endWidth=torpedo?2.2f:.8f;
                shot.smoke.startColor=new Color(.75f,.73f,.7f,.48f);shot.smoke.endColor=new Color(.45f,.45f,.45f,0);
                shot.smoke.emitting=true;shot.smoke.Clear();
            }
        }
        private void PaintShotFx(DirectionalShot shot,Vector3 end,float distance,bool impact,float dt)
        {
            var line=shot.line;line.enabled=true;
            if(shot.beamDuration>0){
                line.SetPosition(0,shot.position);line.SetPosition(1,end);
                shot.core.SetPosition(0,shot.position);shot.core.SetPosition(1,end);
                float width=line.startWidth;
                PlaceWeaponGlow(shot.glow,shot.position,shot.direction,width*5,width*5);
                shot.hitGlow.enabled=impact;
                if(impact)PlaceWeaponGlow(shot.hitGlow,end,shot.direction,width*4,width*4);
            }else if(PlasmaKind(shot.kind)){
                float w=line.startWidth,l=Mathf.Max(w*2,shot.visualLength);
                line.SetPosition(0,end-shot.direction*l*2.4f);line.SetPosition(1,end);
                PlaceWeaponGlow(shot.glow,end-shot.direction*l*.45f,shot.direction,w*2.2f,l*2.5f);
                PlaceWeaponGlow(shot.hitGlow,end-shot.direction*l*.12f,shot.direction,w*.8f,l*.85f);
            }else if(GuidedKind(shot.kind)){
                PaintGuidedTrail(line,end,shot.direction,shot.speed);
                shot.smoke.transform.position=end;
            }else{
                line.SetPosition(0,end-shot.direction*Mathf.Min(shot.visualLength,distance));line.SetPosition(1,end);
            }
        }
        private void FinishShotFx(DirectionalShot shot)
        {
            if(shot.smoke!=null){
                shot.smoke.emitting=false;shot.smoke.transform.SetParent(transform,true);
                Destroy(shot.smoke.gameObject,shot.smoke.time+.1f);
            }
            Destroy(shot.line.gameObject);
        }
        private void WeaponImpactFx(WeaponKind kind,Vector3 p,Vector3 direction,Color tint)
        {
            bool beam=kind==WeaponKind.Laser||kind==WeaponKind.ParticleLance;
            bool plasma=PlasmaKind(kind);
            bool kinetic=kind==WeaponKind.Gauss||kind==WeaponKind.Railgun||kind==WeaponKind.MassDriver;
            float size=kind==WeaponKind.Flak?.65f:kind==WeaponKind.Gauss?1f:kind==WeaponKind.Railgun?2.4f:kind==WeaponKind.MassDriver?4.5f:kind==WeaponKind.Torpedo?5f:kind==WeaponKind.Missile?1.8f:kind==WeaponKind.PlasmaCannon?3.6f:kind==WeaponKind.ParticleLance?3f:1.4f;
            Color hue=plasma||beam?tint:kinetic?new Color(1,.95f,.78f):new Color(1,.45f,.08f);
            var go=new GameObject("Weapon impact "+kind);go.transform.position=p+Vector3.up*.12f;
            var glow=WeaponGlow(go.transform,"Impact flash",Color.Lerp(hue,Color.white,.65f));
            PlaceWeaponGlow(glow,p,direction,size*2.2f,size*2.2f);Destroy(glow.gameObject,beam?.08f:.12f);
            var ps=go.AddComponent<ParticleSystem>();ConfigureRecoverableParticles(ps);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=false;main.duration=.1f;main.startLifetime=new ParticleSystem.MinMaxCurve(.12f,kinetic?.48f:.32f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(size*3,size*12);main.startSize=new ParticleSystem.MinMaxCurve(size*.08f,size*(kinetic?.16f:.55f));
            main.startColor=new ParticleSystem.MinMaxGradient(Color.Lerp(hue,Color.white,.85f),hue);main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=48;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=size*.08f;
            var emission=ps.emission;emission.rateOverTime=0;emission.SetBursts(new[]{new ParticleSystem.Burst(0f,(short)(kinetic?Mathf.Clamp(Mathf.RoundToInt(size*8),5,36):beam?4:kind==WeaponKind.Flak?3:12))});
            var colors=ps.colorOverLifetime;colors.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(hue,.35f),new GradientColorKey(hue,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});colors.color=gradient;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sortingOrder=31;
            if(kinetic){renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=2.5f;renderer.velocityScale=.12f;}
            ps.Play();Destroy(go,.7f);
        }
    }
}
