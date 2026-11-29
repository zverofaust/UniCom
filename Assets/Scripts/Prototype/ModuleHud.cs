using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const int ModulePanelCount=3;
        private const float ModulePanelGap=6f;
        private Rect ModulePanelRect(int index)
        {
            Rect area=ModuleHudRect();
            float width=Mathf.Max(0f,(area.width-ModulePanelGap*(ModulePanelCount-1))/ModulePanelCount);
            return new Rect(area.x+index*(width+ModulePanelGap),area.y,width,area.height);
        }
        private void DrawModuleHud()
        {
            for(int i=0;i<ModulePanelCount;i++)
            {
                Rect panel=ModulePanelRect(i);
                if(panel.width>0f)GUI.Box(panel,GUIContent.none);
            }
        }
    }
}
