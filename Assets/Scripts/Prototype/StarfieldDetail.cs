using UnityEngine;

namespace UniCom.Prototype
{
    // Faint, sparse dust and rare nebulae behind the normal flight starfield (#19).
    // Four soft grayscale masks are baked once; Resources/FX/WarpStarfield.shader places
    // them in coarse world cells from the galaxy seed, so revisited areas look the same.
    public sealed partial class SpaceMovementPrototype
    {
        private const int DetailMaskSize=256;
        // Layer units per placement cell.
        private const float DetailCellSize=220f;
        private Texture2D detailMasks;
        private float detailSeed;

        private void CreateStarfieldDetail()
        {
            int.TryParse(galaxySeedText,out int seed);
            detailSeed=Mathf.Abs(seed%997);
            if(detailMasks==null)detailMasks=BakeDetailMasks();
            spaceBackgroundMaterial.SetTexture("_DetailMasks",detailMasks);
        }

        private void UpdateStarfieldDetail(Vector3 position,float zoom,float aspect)
        {
            // Fades into the R-Drive streaks and gives way to protostar and neutron effects.
            float strength=
                (1f-Mathf.Clamp01(warpBackgroundBlend/.55f))*(1f-Mathf.Max(protostarHaze,neutronHaze));
            // Beyond the normal zoom limit (150) so many clouds show at once that they read as a pattern.
            strength*=1f-Mathf.InverseLerp(150f,300f,zoom);
            double x=(double)position.x*backgroundScrollSpeed/DetailCellSize;
            double z=(double)position.z*backgroundScrollSpeed/DetailCellSize;
            double cellX=System.Math.Floor(x),cellZ=System.Math.Floor(z);
            float height=2f*zoom/DetailCellSize;
            spaceBackgroundMaterial.SetVector("_DetailCell",new Vector4((float)cellX,(float)cellZ,detailSeed,strength));
            spaceBackgroundMaterial.SetVector("_DetailView",new Vector4((float)(x-cellX),(float)(z-cellZ),height*aspect,height));
        }

        // One mask per colour channel. A fixed bake seed: only placement varies by galaxy.
        private static Texture2D BakeDetailMasks()
        {
            var random=new System.Random(19);
            var density=new float[4][];
            for(int mask=0;mask<4;mask++)
            {
                var shift=new Vector2((float)random.NextDouble()*200f,(float)random.NextDouble()*200f);
                float stretch=Mathf.Lerp(1.2f,2f,(float)random.NextDouble());
                density[mask]=new float[DetailMaskSize*DetailMaskSize];
                float peak=.001f;
                for(int y=0;y<DetailMaskSize;y++)
                for(int x=0;x<DetailMaskSize;x++)
                {
                    var p=new Vector2(x,y)/(DetailMaskSize-1)*2f-Vector2.one;
                    var warp=new Vector2(DetailNoise(p*1.7f+shift),DetailNoise(p*1.7f+shift+new Vector2(31f,17f)));
                    var q=p+(warp-Vector2.one*.5f)*.9f;
                    q.y*=stretch;
                    float body=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,.1f,q.magnitude));
                    float texture=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.3f,.75f,DetailNoise(q*2.6f+shift)));
                    // Always zero at the border, so a placed mask never shows an edge.
                    float edge=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,.55f,p.magnitude));
                    float value=body*texture*edge;
                    density[mask][y*DetailMaskSize+x]=value;
                    peak=Mathf.Max(peak,value);
                }
                for(int i=0;i<density[mask].Length;i++)density[mask][i]/=peak;
            }
            var pixels=new Color[DetailMaskSize*DetailMaskSize];
            for(int i=0;i<pixels.Length;i++)
                pixels[i]=new Color(density[0][i],density[1][i],density[2][i],density[3][i]);
            var texture2D=new Texture2D(DetailMaskSize,DetailMaskSize,TextureFormat.RGBA32,false,true)
            {name="Starfield detail masks",wrapMode=TextureWrapMode.Clamp};
            texture2D.SetPixels(pixels);
            texture2D.Apply(false,true);
            return texture2D;
        }

        private static float DetailNoise(Vector2 p)
        {
            float sum=0f,amplitude=.5f;
            for(int octave=0;octave<4;octave++)
            {
                sum+=Mathf.PerlinNoise(p.x,p.y)*amplitude;
                p*=2.03f;
                amplitude*=.5f;
            }
            return sum/.9375f;
        }
    }
}
