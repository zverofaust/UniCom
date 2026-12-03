using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Material and mesh setup for the spinning, defocused planet and moon artwork.
    // The spin and blur themselves are in Assets/Shaders/PlanetSurface.cginc.
    public sealed partial class GalaxyChunkPrototype
    {
        private static readonly Dictionary<Sprite,Sprite> fullRectSprites =
            new Dictionary<Sprite,Sprite>();

        // The imported planet sprites are trimmed tightly to the globe, which would
        // clip a blurred edge. This is the same picture on a plain rectangle.
        private static Sprite FullRect(Sprite source)
        {
            if(source==null)return null;
            if(fullRectSprites.TryGetValue(source,out var cached) && cached!=null)return cached;
            var pivot=new Vector2(source.pivot.x/source.rect.width,source.pivot.y/source.rect.height);
            var sprite=Sprite.Create(source.texture,source.rect,pivot,source.pixelsPerUnit,
                0,SpriteMeshType.FullRect);
            sprite.name=source.name;
            fullRectSprites[source]=sprite;
            return sprite;
        }

        // Every planet and moon uses the colony surface shader, with or without a colony.
        private void ApplyPlanetSurface(Body body,SpriteRenderer renderer)
        {
            renderer.sprite=FullRect(body.ArtworkSprite);
            // Protoplanets keep their own shader.
            if(body.PlanetClass==ProtoplanetClass)return;
            Shader shader=Shader.Find("UniCom/Planet Colony Overlay");
            if(shader==null)
            {
                Debug.LogError("Missing UniCom/Planet Colony Overlay shader.");
                return;
            }
            body.SurfaceMaterial=new Material(shader);
            renderer.sharedMaterial=body.SurfaceMaterial;
            RefreshDefocus(body);
        }

        // Small moons are blurred about half as much as planets so they stay readable.
        private static void RefreshDefocus(Body body)
        {
            float strength=Mathf.Lerp(.45f,1f,Mathf.InverseLerp(50f,133f,body.Radius));
            if(body.SurfaceMaterial!=null)body.SurfaceMaterial.SetFloat("_Defocus",strength);
            if(body.ColonyLightsMaterial!=null)body.ColonyLightsMaterial.SetFloat("_Defocus",strength);
        }
    }
}
