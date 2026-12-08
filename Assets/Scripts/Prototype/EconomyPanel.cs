using UnityEngine;

namespace UniCom.Prototype
{
    // The game's side of the living economy: the developer report window.
    // Economy rules belong in separate files with no screen code. See Design/EconomyPlan.md.
    public sealed partial class SpaceMovementPrototype
    {
        private bool economyReportVisible;

        private Rect EconomyReportRect()
        {
            const float width=460f;
            const float height=200f;
            return new Rect(Mathf.Max(4f,(Screen.width-width)*.5f),Mathf.Max(4f,(Screen.height-height)*.5f),width,height);
        }

        private void DrawEconomyReport()
        {
            if(!economyReportVisible)return;
            Rect panel=EconomyReportRect();
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,"ECONOMY REPORT");
            float x=panel.x+10f;
            float width=panel.width-20f;
            GUI.Label(new Rect(x,panel.y+32f,width,20f),galaxy==null?"Galaxy: none yet":"Galaxy: "+galaxy.Stars.Count+" systems");
            GUI.Label(new Rect(x,panel.y+68f,width,20f),"Nothing is simulated yet. The current market is in use.");
            if(GUI.Button(new Rect(x,panel.yMax-34f,width,26f),"Close"))economyReportVisible=false;
            if(Event.current.isMouse&&panel.Contains(Event.current.mousePosition))Event.current.Use();
        }
    }
}
