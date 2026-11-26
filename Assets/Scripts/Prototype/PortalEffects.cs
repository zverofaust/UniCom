using System.Collections;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float PortalPulseSeconds=.24f;
        private const float PortalFlashSeconds=.07f;
        private static Sprite portalFlashSprite,portalPulseSprite;
        private static Sprite MakePortalSprite(bool flash)
        {
            const int size=512;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size*2f-1f,v=(y+.5f)/size*2f-1f;
                float r=Mathf.Sqrt(u*u+v*v),a=0f;
                if(flash)
                {
                    a=.8f*Mathf.Exp(-r*r*38f)+.25f*Mathf.Exp(-r*r*7f);
                    for(int i=0;i<8;i++)
                    {
                        float angle=i*Mathf.PI/4f;
                        float along=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                        float across=-u*Mathf.Sin(angle)+v*Mathf.Cos(angle);
                        if(along>0f)
                            a+=Mathf.Exp(-across*across*2200f)*Mathf.Pow(Mathf.Max(0f,1f-along),2f)*(i%2==0?.95f:.45f);
                    }
                    a*=Mathf.Clamp01((1f-r)*8f);
                }
                else
                {
                    // Aperture-anchored fan: no detached head or travelling projectile.
                    float forward=Mathf.Max(0f,u);
                    a=.28f*Mathf.Exp(-u*u*12f-v*v*32f);
                    if(u>0f)
                    {
                        float taper=Mathf.Pow(Mathf.Clamp01(1f-forward),1.7f);
                        a+=.15f*Mathf.Exp(-v*v/(.025f+.16f*forward*forward))*taper;
                        for(int i=0;i<17;i++)
                        {
                            float slope=Mathf.Sin(i*12.9898f)*.72f;
                            float length=.35f+.6f*Mathf.Abs(Mathf.Sin(i*4.73f+1f));
                            float ray=v-slope*forward-Mathf.Sin(forward*8f+i)*.018f*forward;
                            float fade=Mathf.Pow(Mathf.Clamp01(1f-forward/length),1.3f);
                            a+=.17f*Mathf.Exp(-ray*ray*1800f)*fade;
                        }
                    }
                    a*=Mathf.Clamp01((1f-Mathf.Abs(u))*12f)*Mathf.Clamp01((1f-Mathf.Abs(v))*12f);
                }
                float core=Mathf.Clamp01(a);
                pixels[y*size+x]=new Color(.32f+.68f*core,.68f+.32f*core,1f,core);
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),size,0,SpriteMeshType.FullRect);
        }
        private void PlayPortalEffect(GalaxyChunkPrototype.Body body,bool arrival)
        {
            if(body==null || ship==null || (body.Position-ship.position).sqrMagnitude>BaseSensorRange*BaseSensorRange)return;
            GalaxyChunkPrototype.Body other;
            if(!jumpBridgePairs.TryGetValue(body,out other) && !wormholePairs.TryGetValue(body,out other))return;
            Vector3 direction=FlatDirection(other.Position-body.Position);
            if(portalFlashSprite==null)portalFlashSprite=MakePortalSprite(true);
            if(portalPulseSprite==null)portalPulseSprite=MakePortalSprite(false);
            StartCoroutine(AnimatePortalEffect(body.Position,direction,arrival,
                body.Kind==GalaxyChunkPrototype.BodyKind.Wormhole?50f:56f));
        }
        private SpriteRenderer PortalRenderer(string name,Sprite sprite,Vector3 position,Vector3 direction)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(transform);
            obj.transform.position=position+Vector3.up*1.5f;
            // Sprite local X is the energy travel axis.
            obj.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.Cross(Vector3.up,direction));
            var renderer=obj.AddComponent<SpriteRenderer>();
            renderer.sprite=sprite;renderer.sortingOrder=35;
            return renderer;
        }
        private IEnumerator AnimatePortalEffect(Vector3 center,Vector3 outward,bool arrival,float diameter)
        {
            var flash=PortalRenderer("Portal starburst",portalFlashSprite,center,outward);
            var pulse=PortalRenderer("Portal directional burst",portalPulseSprite,center,outward);
            float duration=PortalPulseSeconds+PortalFlashSeconds;
            float elapsed=0f;
            while(elapsed<duration)
            {
                float flashTime=arrival?elapsed-PortalPulseSeconds:elapsed;
                float pulseTime=arrival?elapsed:elapsed-PortalFlashSeconds*.35f;
                float p=Mathf.Clamp01(pulseTime/PortalPulseSeconds);
                float q=arrival?1f-p:p;
                flash.enabled=flashTime>=0f && flashTime<PortalFlashSeconds;
                if(flash.enabled)
                {
                    float t=flashTime/PortalFlashSeconds;
                    flash.transform.localScale=Vector3.one*diameter*Mathf.Lerp(1.4f,2.1f,t);
                    flash.color=new Color(1f,1f,1f, .65f*Mathf.Pow(1f-t,2f));
                }
                pulse.enabled=pulseTime>=0f && pulseTime<PortalPulseSeconds;
                if(pulse.enabled)
                {
                    pulse.transform.localScale=new Vector3(diameter*Mathf.Lerp(.45f,2.8f,q),diameter*Mathf.Lerp(.35f,1.4f,q),1f);
                    float opacity=.65f*(arrival?Mathf.Clamp01(p*5f):Mathf.Pow(1f-p,1.1f));
                    pulse.color=new Color(1f,1f,1f,opacity);
                }
                yield return null;
                elapsed+=Time.deltaTime;
            }
            Destroy(flash.gameObject);Destroy(pulse.gameObject);
        }
    }
}
