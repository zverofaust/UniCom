using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private MeshRenderer spaceBackgroundRenderer;
        private Material spaceBackgroundMaterial;
        private Mesh spaceBackgroundMesh;
        private float warpBackgroundBlend;
        private Texture2D normalA, normalB, warpA, warpB;
        private float lastBackgroundZoom = -1f;
        private float lastBackgroundAspect = -1f;

        private void CreateScrollingBackground()
        {
            var catalog = Resources.Load<CelestialArtCatalog>("UniComCelestialArt");
            normalA = PickBackground(catalog != null ? catalog.backgrounds : null, 0, null);
            normalB = PickBackground(catalog != null ? catalog.backgrounds : null, 1, normalA);
            normalA = normalA != null ? normalA : normalB;
            normalB = normalB != null ? normalB : normalA;
            warpA = PickBackground(catalog != null ? catalog.warpBackgrounds : null, 0, normalA);
            warpB = PickBackground(catalog != null ? catalog.warpBackgrounds : null, 1, warpA);
            Texture2D texture = normalA;
            if (texture == null)
            {
                Debug.LogWarning("UniCom: No conventional starfield textures found in artwork catalog.");
                return;
            }

            // A camera-relative quad stays visible at any world position, including
            // outside the galaxy. UVs tile and scroll against world-space movement.
            var background = new GameObject("Infinite Scrolling Star Background");
            background.transform.SetParent(viewCamera.transform, false);
            // The camera now sits 1200 units behind the ship. The opaque
            // background must be farther away than all gameplay sprites,
            // otherwise it occludes the entire scene.
            background.transform.localPosition = new Vector3(0f, 0f, 4800f);
            background.transform.localRotation = Quaternion.identity;
            var filter = background.AddComponent<MeshFilter>();
            spaceBackgroundMesh = new Mesh { name = "Background Tiling Quad" };
            spaceBackgroundMesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
                new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f)
            };
            spaceBackgroundMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            spaceBackgroundMesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            spaceBackgroundMesh.RecalculateBounds();
            filter.sharedMesh = spaceBackgroundMesh;
            spaceBackgroundRenderer = background.AddComponent<MeshRenderer>();
            Shader shader = Resources.Load<Shader>("FX/WarpStarfield");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            spaceBackgroundMaterial = new Material(shader);
            spaceBackgroundMaterial.mainTexture = texture;
            spaceBackgroundMaterial.SetColor("_BaseColor", Color.white);
            spaceBackgroundRenderer.sharedMaterial = spaceBackgroundMaterial;
            UpdateScrollingBackground();
        }

        private static Texture2D PickBackground(Texture2D[] pool, int index, Texture2D fallback)
        {
            return pool != null && index < pool.Length && pool[index] != null ? pool[index] : fallback;
        }

        private void UpdateScrollingBackground()
        {
            if (spaceBackgroundRenderer == null || viewCamera == null) return;
            float zoom = viewCamera.orthographicSize;
            float aspect = viewCamera.aspect;
            if (!Mathf.Approximately(zoom, lastBackgroundZoom) ||
                !Mathf.Approximately(aspect, lastBackgroundAspect))
            {
                lastBackgroundZoom = zoom;
                lastBackgroundAspect = aspect;
                // Quad is in camera coordinates, covering the full orthographic viewport.
                spaceBackgroundRenderer.transform.localScale =
                    new Vector3(zoom * aspect, zoom, 1f);
            }
            // One full 1920x1440 texture spans 240 world units vertically
            // at 100% UV scale; repeat UVs for arbitrarily large travel.
            const float worldTileHeight = 240f;
            float tileV = (2f * zoom) / worldTileHeight;
            float tileU = tileV * aspect * 1440f / 1920f;
            Vector3 p = ship.position;
            spaceBackgroundMaterial.mainTexture = relativisticDriveEngaged ? warpA : normalA;
            if (spaceBackgroundMaterial.HasProperty("_SecondTex"))
                spaceBackgroundMaterial.SetTexture("_SecondTex", relativisticDriveEngaged ? warpB : normalB);
            float targetWarp = relativisticDriveEngaged
                ? (galaxy.IsInsideSolarSystem(p) ? 0.55f : 1f) : 0f;
            warpBackgroundBlend = Mathf.MoveTowards(warpBackgroundBlend, targetWarp, Time.deltaTime * 2f);
            if (spaceBackgroundMaterial.HasProperty("_WarpStrength"))
            {
                Vector3 forward = ship.forward;
                Vector2 direction = new Vector2(Vector3.Dot(forward, viewCamera.transform.right),
                    Vector3.Dot(forward, viewCamera.transform.up)).normalized;
                Vector3 center = viewCamera.WorldToViewportPoint(p);
                spaceBackgroundMaterial.SetFloat("_WarpStrength", warpBackgroundBlend);
                spaceBackgroundMaterial.SetVector("_WarpDirection", new Vector4(direction.x,direction.y,0f,0f));
                spaceBackgroundMaterial.SetVector("_WarpCenter", new Vector4(center.x,center.y,0f,0f));
                spaceBackgroundMaterial.SetFloat("_ViewportAspect", aspect);
            }
            spaceBackgroundMaterial.mainTextureScale = new Vector2(tileU, tileV);
            // UV scale changes around the mesh's lower-left UV origin by default.
            // Subtract half the visible UV span so the ship/camera centre remains
            // fixed when zooming, while world-position scrolling stays unchanged.
            spaceBackgroundMaterial.mainTextureOffset =
                new Vector2(p.x / (worldTileHeight * 1920f / 1440f) - tileU * 0.5f,
                    p.z / worldTileHeight - tileV * 0.5f);
        }
    }
}
