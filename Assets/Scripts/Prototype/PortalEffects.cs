using System.Collections;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float PortalPulseSeconds=.42f;
        private const float PortalFlashSeconds=.09f;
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
                    // Narrow luminous leading head, turbulent tapered trailing rays.
                    float head=(u-.48f)/.28f;
                    a=Mathf.Exp(-head*head*4f-v*v*12f)*.95f;
                    float tail=Mathf.Clamp01((u+1f)/1.48f);
                    float width=.12f+.68f*tail;
                    a+=.45f*Mathf.Exp(-v*v/(width*width)*5f)*tail;
                    for(int i=0;i<23;i++)
                    {
                        float slope=Mathf.Sin(i*12.9898f)*.68f;
                        float bend=Mathf.Sin(u*9f+i*2.1f)*.035f;
                        float ray=v-slope*(.48f-u)-bend;
                        a+=.20f*Mathf.Exp(-ray*ray*1800f)*tail*Mathf.Clamp01((.75f-u)*5f);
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
            obj.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.Cross(direction,Vector3.up));
            var renderer=obj.AddComponent<SpriteRenderer>();
            renderer.sprite=sprite;renderer.sortingOrder=35;
            return renderer;
        }
        private IEnumerator AnimatePortalEffect(Vector3 center,Vector3 outward,bool arrival,float diameter)
        {
            var flash=PortalRenderer("Portal starburst",portalFlashSprite,center,outward);
            var pulse=PortalRenderer("Portal energy pulse",portalPulseSprite,center,arrival?-outward:outward);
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
                    flash.transform.localScale=Vector3.one*diameter*Mathf.Lerp(4f,6f,t);
                    flash.color=new Color(1f,1f,1f,Mathf.Pow(1f-t,2f));
                }
                pulse.enabled=pulseTime>=0f && pulseTime<PortalPulseSeconds;
                if(pulse.enabled)
                {
                    pulse.transform.position=center+outward*(diameter*5f*q)+Vector3.up*1.5f;
                    pulse.transform.localScale=new Vector3(diameter*Mathf.Lerp(.35f,3.5f,q),diameter*Mathf.Lerp(.2f,1.8f,q),1f);
                    float opacity=arrival?Mathf.Clamp01(p*8f):Mathf.Pow(1f-p,.7f);
                    pulse.color=new Color(1f,1f,1f,opacity);
                }
                yield return null;
                elapsed+=Time.deltaTime;
            }
            Destroy(flash.gameObject);Destroy(pulse.gameObject);
        }
    }
}
