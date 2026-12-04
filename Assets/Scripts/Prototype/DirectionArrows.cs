using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Clicking the off-screen arrows at the edge of the flight viewport (#39).
    // The arrows themselves are drawn by DrawWorldDirectionIndicators.
    public sealed partial class SpaceMovementPrototype
    {
        private struct DirectionArrow
        {
            public Vector2 center;
            // Null for arrows pointing at the probe, a wreck or resource, or a body.
            public WorldTraffic.Npc npc;
        }
        private const float DirectionArrowClickRadius=14f;
        private readonly List<DirectionArrow> directionArrows=new List<DirectionArrow>();
        private int directionArrowFrame=-10;

        private void BeginDirectionArrows()
        {
            directionArrows.Clear();
            directionArrowFrame=Time.frameCount;
        }

        private void RecordDirectionArrow(Vector2 center,WorldTraffic.Npc npc)
        {
            directionArrows.Add(new DirectionArrow{center=center,npc=npc});
        }

        // True when the click landed on an arrow, so it does not also reach the world behind it.
        private bool TrySelectDirectionArrow(Vector2 gui)
        {
            // Arrows from an earlier frame are no longer on screen.
            if(Time.frameCount-directionArrowFrame>1)return false;
            int nearest=-1;
            float best=DirectionArrowClickRadius;
            for(int i=0;i<directionArrows.Count;i++)
            {
                float distance=Vector2.Distance(gui,directionArrows[i].center);
                if(distance>best)continue;
                nearest=i;
                best=distance;
            }
            if(nearest<0)return false;
            var npc=directionArrows[nearest].npc;
            // The other arrows only ever point at what is already selected.
            if(ShipContactAvailable(npc))
            {
                selectedRecoverable=null;
                selectedProbe=false;
                selectionFromSensors=false;
                SelectNpc(npc);
            }
            return true;
        }
    }
}
