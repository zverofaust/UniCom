using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float GateFrameSeconds = .12f;
        private sealed class GateAnimation
        {
            public GalaxyChunkPrototype.Body Body;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public int Phase;
        }
        private List<Sprite[]> gateDesigns;
        private readonly List<GateAnimation> gateAnimations = new List<GateAnimation>();
        private static int FrameNumber(string name)
        {
            int end=name.Length,start=end;
            while(start>0 && char.IsDigit(name[start-1])) start--;
            return start<end && int.TryParse(name.Substring(start),out int n) ? n : -1;
        }
        private void LoadGateDesigns()
        {
            gateDesigns = new List<Sprite[]>();
            string[] folders;
#if UNITY_EDITOR
            folders = UnityEditor.AssetDatabase.GetSubFolders("Assets/Resources/Gates");
            for(int i=0;i<folders.Length;i++) folders[i]=folders[i].Substring("Assets/Resources/".Length);
#else
            var catalogue=Resources.Load<TextAsset>("GateFolderCatalogue");
            folders=catalogue==null ? new string[0] : catalogue.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
#endif
            Array.Sort(folders,StringComparer.Ordinal);
            foreach(string folder in folders)
            {
                var textures=Resources.LoadAll<Texture2D>(folder);
                if(textures.Length==0) continue;
                Array.Sort(textures,(a,b)=>{
                    int order=FrameNumber(a.name).CompareTo(FrameNumber(b.name));
                    return order!=0 ? order : string.CompareOrdinal(a.name,b.name);
                });
                var frames=new Sprite[textures.Length];
                for(int i=0;i<textures.Length;i++)
                {
                    var t=textures[i];
                    frames[i]=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
                }
                gateDesigns.Add(frames);
            }
            if(gateDesigns.Count==0)
            {
                var legacy=Resources.Load<Sprite>("Gates/gate_1");
                if(legacy!=null) gateDesigns.Add(new[]{legacy});
            }
            Debug.Log("UniCom: loaded "+gateDesigns.Count+" Jump Bridge designs.");
        }
        private void UpdateGateAnimations()
        {
            int tick=Mathf.FloorToInt(Time.time/GateFrameSeconds);
            foreach(var gate in gateAnimations)
            {
                if(gate.Renderer==null || gate.Frames.Length<2 || !gate.Renderer.isVisible) continue;
                var frame=gate.Frames[(tick+gate.Phase)%gate.Frames.Length];
                if(gate.Renderer.sprite==frame) continue;
                gate.Renderer.sprite=frame;
                gate.Body.ArtworkSprite=frame;
            }
        }
    }
}
