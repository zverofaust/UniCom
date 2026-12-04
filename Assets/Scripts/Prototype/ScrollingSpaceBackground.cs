using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private MeshRenderer spaceBackgroundRenderer;
        private Material spaceBackgroundMaterial;
        private Mesh spaceBackgroundMesh;
        private float warpBackgroundBlend;
        private Texture2D normalBackground, warpBackground;
        private float lastBackgroundZoom = -1f;
        private float lastBackgroundAspect = -1f;
        // How fast the sublight background moves compared with the world (1 = with it).
        // Chosen by the owner in play.
        private const float backgroundScrollSpeed = .6f;
        private double backgroundScrollX, backgroundScrollZ;
        private Vector3 lastBackgroundPosition;

        private void CreateScrollingBackground()
        {
            var catalog = Resources.Load<CelestialArtCatalog>("UniComCelestialArt");
            normalBackground = catalog != null ? catalog.background : null;
            warpBackground = catalog != null && catalog.warpBackground != null ? catalog.warpBackground : normalBackground;
            Texture2D texture = normalBackground;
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
            CreateStarfieldDetail();
            lastBackgroundPosition = ship.position;
            backgroundScrollX = ship.position.x * backgroundScrollSpeed;
            backgroundScrollZ = ship.position.z * backgroundScrollSpeed;
            UpdateScrollingBackground();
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
            spaceBackgroundMaterial.mainTexture = relativisticDriveEngaged ? warpBackground : normalBackground;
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
            UpdateStarfieldDetail(p, zoom, aspect);
            spaceBackgroundMaterial.mainTextureScale = new Vector2(tileU, tileV);
            // UV scale changes around the mesh's lower-left UV origin by default.
            // Subtract half the visible UV span so the ship/camera centre remains
            // fixed when zooming, while world-position scrolling stays unchanged.
            // Movement is accumulated so the rate can change for the R-Drive without a jump.
            // The R-Drive keeps the full rate; sublight uses the slower one, as the dust does.
            float rate = Mathf.Lerp(backgroundScrollSpeed, 1f, Mathf.Clamp01(warpBackgroundBlend / .55f));
            const float worldTileWidth = worldTileHeight * 1920f / 1440f;
            backgroundScrollX = (backgroundScrollX + (p.x - lastBackgroundPosition.x) * rate) % worldTileWidth;
            backgroundScrollZ = (backgroundScrollZ + (p.z - lastBackgroundPosition.z) * rate) % worldTileHeight;
            lastBackgroundPosition = p;
            spaceBackgroundMaterial.mainTextureOffset =
                new Vector2((float)backgroundScrollX / worldTileWidth - tileU * 0.5f,
                    (float)backgroundScrollZ / worldTileHeight - tileV * 0.5f);
        }
    }
}
