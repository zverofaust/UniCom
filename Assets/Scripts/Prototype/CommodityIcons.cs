using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Texture2D[] commodityIcons;
        private void DrawCommodityIcon(Rect rect,int index)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(commodityIcons==null)BuildCommodityIcons();
            if(index>=0&&index<commodityIcons.Length)GUI.DrawTexture(rect,commodityIcons[index],ScaleMode.ScaleToFit);
        }
        private void BuildCommodityIcons()
        {
            commodityIcons=new Texture2D[7];
            for(int i=0;i<7;i++)
            {
                const int size=64;
                var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
                tex.name="CommodityIcon"+i;tex.hideFlags=HideFlags.HideAndDontSave;tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    int coverage=0;
                    for(int sy=0;sy<2;sy++)for(int sx=0;sx<2;sx++)
                        if(CommodityGlyph(i,(x+(sx+.5f)/2)*24/size,24-(y+(sy+.5f)/2)*24/size))coverage++;
                    pixels[y*size+x]=new Color32(166,194,214,(byte)(coverage*255/4));
                }
                tex.SetPixels32(pixels);tex.Apply(false,true);commodityIcons[i]=tex;
            }
        }
        private static bool CommodityGlyph(int i,float x,float y)
        {
            Vector2 p=new Vector2(x,y);
            bool Box(float a,float b,float c,float d)=>x>=a&&x<=c&&y>=b&&y<=d;
            bool Disc(float a,float b,float r)=>(p-new Vector2(a,b)).sqrMagnitude<=r*r;
            bool Line(float a,float b,float c,float d,float r)
            {Vector2 v=new Vector2(c-a,d-b),q=p-new Vector2(a,b);return (q-v*Mathf.Clamp01(Vector2.Dot(q,v)/Mathf.Max(.001f,v.sqrMagnitude))).sqrMagnitude<=r*r;}
            bool Poly(params float[] points)
            {
                bool inside=false;
                for(int a=0,b=points.Length-2;a<points.Length;b=a,a+=2)
                    if((points[a+1]>y)!=(points[b+1]>y)&&x<(points[b]-points[a])*(y-points[a+1])/(points[b+1]-points[a+1])+points[a])inside=!inside;
                return inside;
            }
            switch(i)
            {
                case 0:return Poly(6,5,13,2,19,6,20,12,12,15,5,11)||Poly(2,16,6,12,11,16,9,21,2,21,1,19)||Poly(13,17,17,14,22,15,23,19,20,21,15,21)||Poly(10,21,13,18,16,20,17,23,10,23);
                case 1:return Disc(12,13,3.2f)||Disc(15,4,3.1f)||Disc(4,17,3.1f)||Disc(20,20,3.1f)||Line(12,13,15,4,1)||Line(12,13,4,17,1)||Line(12,13,20,20,1);
                case 2:return Poly(2,11,14,2,23,2,12,11)||Poly(13,12,23,4,23,6,13,14)||Poly(2,12,12,12,12,14,8,14,8,19,12,19,12,22,2,22,2,19,5,19,5,14,2,14)||Poly(13,19,23,11,23,14,13,22)||Poly(9,17,18,10,18,13,9,19);
                case 3:case 6:
                    bool front=Box(2,9,17,22);
                    bool top=Poly(2,8,8,3,23,3,17,8);
                    bool side=Poly(18,9,23,4,23,17,18,22);
                    if(i==3)front=front&&!(Line(6,12,13,19,1)||Line(13,12,6,19,.8f)||Line(11,12,13,10,.45f)||Line(13,13,15,11,.45f)||Box(5,11,7,13));
                    else front=front&&!(Box(4,13,15,14.5f)||Disc(7,14.8f,2.5f)||Disc(12.5f,14.8f,2.5f));
                    return front||top||side;
                case 4:return Disc(12,15.5f,6.5f)||Poly(12,2,6.2f,12,5.5f,15,18.5f,15,17.8f,12);
                case 5:
                    if(Box(5,5,19,19)&&!Box(7,7,17,17))return true;
                    if(Box(8,8,16,16))return true;
                    for(int j=0;j<4;j++){float a=6+j*3.5f;if(Box(a,1,a+1.5f,5)||Box(a,19,a+1.5f,23)||Box(1,a,5,a+1.5f)||Box(19,a,23,a+1.5f))return true;}return false;
                default:return false;
            }
        }
    }
}
