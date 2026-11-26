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
