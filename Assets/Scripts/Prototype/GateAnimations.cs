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
            public Sprite[] Activation;
            public float ActivatedAt = float.NegativeInfinity;
        }
        private List<Sprite[]> gateDesigns;
        private readonly List<Sprite[]> gateActivationDesigns = new List<Sprite[]>();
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
                var frames = LoadGateFrames(folder, false);
                if (frames.Length == 0) continue;
                gateDesigns.Add(frames);
                gateActivationDesigns.Add(LoadGateFrames(folder+"/Activation", true));
            }
            if(gateDesigns.Count==0)
            {
                var legacy=Resources.Load<Sprite>("Gates/gate_1");
                if(legacy!=null) { gateDesigns.Add(new[]{legacy}); gateActivationDesigns.Add(new Sprite[0]); }
            }
            Debug.Log("UniCom: loaded "+gateDesigns.Count+" Jump Bridge designs.");
        }
        private static Sprite[] LoadGateFrames(string folder, bool activation)
        {
            // Resources.LoadAll includes descendants. Exclude activation textures
            // from the idle sequence by object identity, not filename.
            var textures = Resources.LoadAll<Texture2D>(folder);
            var excluded = activation ? new HashSet<Texture2D>() :
                new HashSet<Texture2D>(Resources.LoadAll<Texture2D>(folder+"/Activation"));
            var ordered = new List<Texture2D>();
            foreach (var t in textures)
                if (!excluded.Contains(t)) ordered.Add(t);
            ordered.Sort((a,b) => {
                int order = FrameNumber(a.name).CompareTo(FrameNumber(b.name));
                return order != 0 ? order : string.CompareOrdinal(a.name,b.name);
            });
            var frames = new Sprite[ordered.Count];
            for (int i=0;i<frames.Length;i++)
            {
                var t=ordered[i];
                frames[i]=Sprite.Create(t,new Rect(0,0,t.width,t.height),
                    new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            }
            return frames;
        }
        private void TriggerGateActivation(GalaxyChunkPrototype.Body body)
        {
            foreach (var gate in gateAnimations)
            {
                if (gate.Body != body) continue;
                if (gate.Activation != null && gate.Activation.Length > 0)
                    gate.ActivatedAt = Time.time;
                return;
            }
        }
        private void UpdateGateAnimations()
        {
            int tick=Mathf.FloorToInt(Time.time/GateFrameSeconds);
            foreach(var gate in gateAnimations)
            {
                if(gate.Renderer==null || !gate.Renderer.isVisible) continue;
                float elapsed = Time.time - gate.ActivatedAt;
                bool activating = gate.Activation != null && elapsed >= 0f &&
                    elapsed < gate.Activation.Length * GateFrameSeconds;
                var frame = activating ? gate.Activation[Mathf.Min(gate.Activation.Length-1,
                    Mathf.FloorToInt(elapsed/GateFrameSeconds))] :
                    gate.Frames[(tick+gate.Phase)%gate.Frames.Length];
                if(gate.Renderer.sprite==frame) continue;
                gate.Renderer.sprite=frame;
                gate.Body.ArtworkSprite=frame;
                float size = Mathf.Max(.01f, Mathf.Max(frame.bounds.size.x,frame.bounds.size.y));
                gate.Renderer.transform.localScale = Vector3.one * (56f/size);
            }
        }
    }
}
