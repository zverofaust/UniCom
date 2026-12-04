using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Transform ship;
        private Transform[] exhaustFlames = new Transform[0];
        private EngineExhaust[] exhaustSpecs = new EngineExhaust[0];
        private string movementFxShipId;
        private Material movementFxMaterial;
        private readonly System.Collections.Generic.List<Mesh> movementFxMeshes = new System.Collections.Generic.List<Mesh>();
        private TrailRenderer[] contrails = new TrailRenderer[0];
        private ShipWarpEffects playerWarpEffects;
        [Header("Movement visualization")]
        [SerializeField, Min(0.1f)] private float contrailLifetime = 1.8f;
        private void CreateShip()
        {
            var root = new GameObject("Player Ship");
            root.transform.SetParent(transform);
            ship = root.transform;
            ship.position = Vector3.zero;

            // 2D sprites are drawn on the XZ flight plane. Original PNG +Y points to local +Z.
            var visual = new GameObject("Ship Sprite");
            visual.transform.SetParent(ship, false);
            visual.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            visual.transform.localRotation = Quaternion.Euler(-90f, 0f, 180f);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 20;
            var controller = root.AddComponent<ShipSpriteRuntime>();
            controller.Initialize(this, renderer);

        }

        private static Mesh CreateFlameMesh(Color hue)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var triangles = new System.Collections.Generic.List<int>();
            Color[] palette =
            {
                hue,
                Color.Lerp(hue,Color.white,.45f),
                Color.Lerp(hue,Color.white,.85f)
            };
            float[] widths = { 0.52f, 0.34f, 0.17f };
            float[] lengths = { 1f, 0.82f, 0.59f };

            for (int layer = 0; layer < 3; layer++)
            {
                int start = vertices.Count;
                float w = widths[layer];
                float length = lengths[layer];
                float height = layer * 0.008f;
                // Local +Z is the exhaust direction. A pointed oval/teardrop silhouette.
                vertices.Add(new Vector3(-w * 0.55f, height, 0f));
                vertices.Add(new Vector3(w * 0.55f, height, 0f));
                vertices.Add(new Vector3(w, height, length * 0.30f));
                vertices.Add(new Vector3(0f, height, length));
                vertices.Add(new Vector3(-w, height, length * 0.30f));
                for (int j = 0; j < 5; j++) colors.Add(palette[layer]);
                for (int j = 1; j < 4; j++)
                {
                    triangles.Add(start);
                    triangles.Add(start + j + 1);
                    triangles.Add(start + j);
                }
            }

            var mesh = new Mesh { name = "Three-tone exhaust flame" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateMovementVisuals()
        {
            if(playerWarpEffects==null)playerWarpEffects=new ShipWarpEffects(ship,transform,this);
            RebuildMovementFx();
        }
        private void RebuildMovementFx()
        {
            if(ship==null||activeShipDefinition==null)return;
            foreach(var flame in exhaustFlames)if(flame!=null){flame.gameObject.SetActive(false);Destroy(flame.gameObject);}
            foreach(var trail in contrails)if(trail!=null){trail.gameObject.SetActive(false);Destroy(trail.gameObject);}
            foreach(var mesh in movementFxMeshes)Destroy(mesh);
            movementFxMeshes.Clear();
            if(movementFxMaterial==null){
                Shader shader=Shader.Find("Sprites/Default");
                if(shader==null)shader=Shader.Find("Universal Render Pipeline/Unlit");
                movementFxMaterial=new Material(shader);
            }
            movementFxShipId=activeShipDefinition.id;
            var profile=ShipSpriteFx.Load(movementFxShipId);
            exhaustSpecs=profile.exhausts;
            exhaustFlames=new Transform[exhaustSpecs.Length];
            for(int i=0;i<exhaustSpecs.Length;i++){
                var spec=exhaustSpecs[i];var flame=new GameObject("Main exhaust "+(i+1));
                flame.transform.SetParent(ship,false);flame.transform.localPosition=spec.position;
                flame.transform.localRotation=Quaternion.Euler(0,180,0);
                var mesh=CreateFlameMesh(spec.color);movementFxMeshes.Add(mesh);
                flame.AddComponent<MeshFilter>().sharedMesh=mesh;
                var flameRenderer=flame.AddComponent<MeshRenderer>();
                flameRenderer.sharedMaterial=movementFxMaterial;
                // Above ship sprites (20) wherever the two overlap.
                flameRenderer.sortingOrder=23;
                exhaustFlames[i]=flame.transform;flame.SetActive(false);
            }
            contrails=new TrailRenderer[profile.contrails.Length];
            var trailMaterial=movementFxMaterial;
            for(int wing=0;wing<contrails.Length;wing++){
                var emitter=new GameObject("Contrail "+(wing+1));
                emitter.transform.SetParent(ship,false);
                emitter.transform.localPosition=profile.contrails[wing];
                var trail = emitter.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMaterial;
                trail.time = contrailLifetime;
                trail.minVertexDistance = 0.12f;
                trail.startWidth = 0.42f;
                trail.endWidth = 0.02f;
                trail.alignment = LineAlignment.View;
                trail.emitting = false;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] {
                        new GradientColorKey(new Color(0.54f, 0.54f, 0.53f), 0f),
                        new GradientColorKey(new Color(0.27f, 0.28f, 0.29f), 1f)
                    },
                    new[] {
                        new GradientAlphaKey(0.45f, 0f),
                        new GradientAlphaKey(0.27f, 0.35f),
                        new GradientAlphaKey(0f, 1f)
                    });
                trail.colorGradient = gradient;
                contrails[wing] = trail;
            }

        }

        private void UpdateMovementVisuals()
        {
            if(activeShipDefinition!=null&&movementFxShipId!=activeShipDefinition.id)RebuildMovementFx();
            bool active=appliedForwardThrust>0f&&appliedConventionalThrust&&!relativisticDriveEngaged;
            for(int i=0;i<exhaustFlames.Length;i++){
                var flame=exhaustFlames[i];flame.gameObject.SetActive(active);
                flame.localScale=new Vector3(exhaustSpecs[i].width,1f,exhaustSpecs[i].length);
            }

            bool moving = velocity.sqrMagnitude > 0.0625f && !relativisticDriveEngaged;
            foreach (var trail in contrails)
            {
                trail.time = contrailLifetime;
                if (relativisticDriveEngaged) trail.Clear();
                trail.emitting = moving;
            }
            playerWarpEffects?.Render(relativisticDriveEngaged, Time.deltaTime, false, relativisticDriveCharging?Mathf.Max(.01f,1f-relativisticCountdown/Mathf.Max(.01f,(activeShipDefinition!=null?activeShipDefinition.rdSpoolTime:3.75f)*SpoolFactor())):0f);
        }

    }
}
