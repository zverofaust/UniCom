using System.Collections;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float PortalFlashSeconds=.12f;
        private static Sprite portalFlashSprite;
        private static Sprite MakePortalFlashSprite()
        {
            const int size=512;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size*2f-1f,v=(y+.5f)/size*2f-1f;
                float r=Mathf.Sqrt(u*u+v*v);
                float a=.62f*Mathf.Exp(-r*r*24f)+.34f*Mathf.Exp(-r*r*4.5f);
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI/4f;
                    float along=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                    float across=-u*Mathf.Sin(angle)+v*Mathf.Cos(angle);
                    if(along>0f)
                        a+=Mathf.Exp(-across*across*95f)*Mathf.Pow(Mathf.Max(0f,1f-along),2.2f)*.18f;
                }
                a*=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((1f-r)*2.5f));
                float core=Mathf.Clamp01(a);
                pixels[y*size+x]=new Color(.55f+.45f*core,.8f+.2f*core,1f,core);
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),size,0,SpriteMeshType.FullRect);
        }
        private void PlayPortalEffect(GalaxyChunkPrototype.Body body,bool arrival)
        {
            if(body==null || ship==null || (body.Position-ship.position).sqrMagnitude>BaseSensorRange*BaseSensorRange)return;
            if(portalFlashSprite==null)portalFlashSprite=MakePortalFlashSprite();
            // Keep the natural wormhole flash substantial despite its smaller aperture.
            float diameter=body.Kind==GalaxyChunkPrototype.BodyKind.Wormhole?125f:168f;
            StartCoroutine(AnimatePortalFlash(body.Position,diameter));
        }
        private IEnumerator AnimatePortalFlash(Vector3 center,float diameter)
        {
            var obj=new GameObject("Portal diffuse starburst");
            obj.transform.SetParent(transform);
            obj.transform.position=center+Vector3.up*1.5f;
            obj.transform.rotation=Quaternion.Euler(90f,0f,0f);
            var renderer=obj.AddComponent<SpriteRenderer>();
            renderer.sprite=portalFlashSprite;renderer.sortingOrder=35;
            float elapsed=0f;
            while(elapsed<PortalFlashSeconds)
            {
                float t=Mathf.Clamp01(elapsed/PortalFlashSeconds);
                obj.transform.localScale=Vector3.one*diameter*Mathf.Lerp(.85f,1.2f,t);
                renderer.color=new Color(1f,1f,1f,.65f*Mathf.Pow(1f-t,1.5f));
                yield return null;
                elapsed+=Time.deltaTime;
            }
            Destroy(obj);
        }
    }
}
