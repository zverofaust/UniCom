using UnityEngine;
namespace UniCom.Prototype
{
    public sealed class ShieldFieldVisual : MonoBehaviour
    {
        private const int Segments=64;
        private static Material material;
        private Mesh mesh;
        private MeshRenderer meshRenderer;
        private readonly Vector3[] vertices=new Vector3[(Segments+1)*3];
        private readonly Color[] colors=new Color[(Segments+1)*3];
        private float length,width,flashTime=-100f,flashAngle;
        private string definitionId;
        public static ShieldFieldVisual Ensure(Transform root,ShipDefinition def)
        {
            var field=root.GetComponent<ShieldFieldVisual>();
            if(field==null)field=root.gameObject.AddComponent<ShieldFieldVisual>();
            if(field.definitionId!=def.id)field.Configure(def);
            return field;
        }
        private void Configure(ShipDefinition def)
        {
            definitionId=def.id;length=Mathf.Max(1f,def.visualLength)*.67f;
            var sprite=Resources.Load<Sprite>("Ships/"+def.sprite);
            width=length*(sprite!=null?Mathf.Max(.25f,sprite.rect.width/sprite.rect.height):.65f)+.5f;
            length+=.5f;flashTime=-100f;
            if(mesh!=null)return;
            if(material==null)material=new Material(Shader.Find("Sprites/Default"));
            var obj=new GameObject("Shield field");obj.transform.SetParent(transform,false);
            mesh=new Mesh{name="Shield ellipse"};mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            meshRenderer=obj.AddComponent<MeshRenderer>();meshRenderer.sharedMaterial=material;meshRenderer.sortingOrder=25;
            var triangles=new int[Segments*12];
            for(int i=0;i<Segments;i++)for(int j=0;j<2;j++)
            {
                int a=i*3+j,b=a+3,k=i*12+j*6;
                triangles[k]=a;triangles[k+1]=b;triangles[k+2]=a+1;
                triangles[k+3]=a+1;triangles[k+4]=b;triangles[k+5]=b+1;
            }
            mesh.vertices=vertices;mesh.triangles=triangles;
        }
        public void Flash(Vector3 incomingDirection)
        {
            var local=transform.InverseTransformDirection(incomingDirection);
            flashAngle=Mathf.Atan2(local.x,local.z);flashTime=Time.time;
        }
        public void Draw(float shields,float maximum,bool visible,int power=3)
        {
            if(meshRenderer==null)return;
            meshRenderer.enabled=power>0&&visible&&shields>0&&maximum>0;
            if(!meshRenderer.enabled)return;
            float strength=Mathf.Clamp01(shields/maximum);
            float flash=Mathf.Clamp01(1-(Time.time-flashTime)/.65f);
            for(int i=0;i<=Segments;i++)
            {
                float a=i*Mathf.PI*2/Segments;
                float shimmer=.7f+.3f*Mathf.Sin(a*5-Time.time*2.5f);
                float localFlash=Mathf.Pow(Mathf.Max(0,Mathf.Cos(a-flashAngle)),5)*flash;
                float alpha=(.075f*shimmer*(power/3f)+.78f*localFlash)*Mathf.Lerp(.45f,1,strength);
                for(int j=0;j<3;j++)
                {
                    float r=1+(j-1)*(.045f+.035f*localFlash);
                    int k=i*3+j;
                    vertices[k]=new Vector3(Mathf.Sin(a)*width*r,.95f,Mathf.Cos(a)*length*r);
                    colors[k]=new Color(.25f+.55f*localFlash,.65f+.3f*localFlash,1,j==1?alpha:0);
                }
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.RecalculateBounds();
        }
        private void OnDestroy(){if(mesh!=null)Destroy(mesh);}
    }
}