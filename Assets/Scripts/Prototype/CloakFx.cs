using UnityEngine;

namespace UniCom.Prototype
{
    // The cloaked look (#76): the player's ship swaps to a dark, rippling material while the cloak is active.
    // The cloak sweeps over the hull from nose to tail when it engages, and back again when it drops.
    public sealed partial class SpaceMovementPrototype
    {
        private const float CloakSweepSeconds=1.8f;
        private Material cloakFxMaterial;
        private Material cloakFxRestore;
        private SpriteRenderer cloakFxRenderer;
        private float cloakFxProgress;
        private void UpdateCloakFx()
        {
            bool wanted=ModuleActive("cloak");
            if(cloakFxRenderer==null&&ship!=null){var visual=ship.Find("Ship Sprite");if(visual!=null)cloakFxRenderer=visual.GetComponent<SpriteRenderer>();}
            if(cloakFxRenderer==null)return;
            cloakFxProgress=Mathf.Clamp01(cloakFxProgress+(wanted?1f:-1f)*Time.deltaTime/CloakSweepSeconds);
            if(!wanted&&cloakFxProgress<=0f)
            {
                if(cloakFxRestore!=null&&cloakFxRenderer.sharedMaterial==cloakFxMaterial)cloakFxRenderer.sharedMaterial=cloakFxRestore;
                cloakFxRestore=null;
                return;
            }
            if(cloakFxMaterial==null)
            {
                Shader shader=Resources.Load<Shader>("FX/CloakFx");
                if(shader==null)shader=Shader.Find("UniCom/CloakFx");
                if(shader==null){Debug.LogWarning("UniCom: cloak FX shader not found.");return;}
                cloakFxMaterial=new Material(shader);
            }
            if(cloakFxRenderer.sharedMaterial!=cloakFxMaterial){cloakFxRestore=cloakFxRenderer.sharedMaterial;cloakFxRenderer.sharedMaterial=cloakFxMaterial;}
            cloakFxMaterial.SetFloat("_Progress",cloakFxProgress);
        }
    }
}
