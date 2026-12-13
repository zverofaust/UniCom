using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // Cargo from ships outlaws destroy near the player: pirates' goes to their base, Bandits'
    // is gone. The devtool log of it lasts for the session. See Design/Piracy.md.
    public sealed partial class SpaceMovementPrototype
    {
        private struct LootEntry
        {
            public int System,Volume;
            public string Line;
        }
        private readonly List<LootEntry> localLoot=new List<LootEntry>();
        // What the bases have skimmed from deliveries, by system.
        private readonly Dictionary<int,double> localShrinkage=new Dictionary<int,double>();
        private bool localLootVisible;
        private Vector2 localLootScroll;
        private float localLootCopiedUntil;

        private void SeizeOutlawLoot(WorldTraffic.Npc victim,WorldTraffic.Npc attacker)
        {
            if(attacker==null||victim.Retired||!WorldTraffic.IsOutlaw(attacker))return;
            var held=new StringBuilder();
            foreach(Commodity commodity in Enum.GetValues(typeof(Commodity)))
            {
                int units=victim.Cargo.Quantity(commodity);
                if(units>0)held.Append(held.Length>0?", ":"").Append(units).Append(' ').Append(commodity);
            }
            int volume=victim.Cargo.Total;
            string taker="Bandits: lost";
            if(attacker.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)
            {
                PirateBase one=RaiderBase(attacker.Outfit,victim.Position);
                if(one==null)taker="Pirates: no base";
                else{pirates.Seize(one,volume);taker=PirateBaseName(one);}
            }
            int system=worldTraffic==null?-1:worldTraffic.SystemAt(victim.Position);
            localLoot.Add(new LootEntry{System=system,Volume=volume,
                Line=DateTime.Now.ToString("HH:mm:ss")+" | "+(system<0?"Deep space":galaxy.Stars[system].Name)+" | "+
                    victim.Definition.displayName+" | "+(volume>0?volume+" m3 ("+held+")":"no cargo")+" | "+taker});
            // Taken: the wreck is left empty.
            victim.Cargo.Clear();
        }

        // A Haven's ships wear its colours. Plain pirates belong to the base covering the place,
        // or failing that to the nearest.
        private PirateBase RaiderBase(GalaxyChunkPrototype.PirateOutfit outfit,Vector3 position)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null)return null;
            if(outfit!=GalaxyChunkPrototype.PirateOutfit.None)
                foreach(var body in galaxy.Bodies)
                    if(body.StationType==Archetype.PirateHaven&&body.Outfit==outfit)
                        foreach(var one in current.Bases)
                            if(one.Haven&&one.System==body.SystemIndex)return one;
            int system=worldTraffic==null?-1:worldTraffic.SystemAt(position);
            Incursion incursion=system>=0?current.IncursionAt(system):null;
            if(incursion!=null)return incursion.Base;
            PirateBase best=system>=0?current.CoverOf(system):current.CoverAt(position.x,position.z);
            if(best!=null)return best;
            float nearest=float.MaxValue;
            foreach(var one in current.Bases)
            {
                float distance=(galaxy.Stars[one.System].Position-position).sqrMagnitude;
                if(distance<nearest){nearest=distance;best=one;}
            }
            return best;
        }

        // Centred like the other devtool reports, which share that space with it.
        private Rect LocalLootRect()
        {
            float width=Mathf.Min(560f,Screen.width-20f),height=Mathf.Min(340f,Screen.height-20f);
            return new Rect((Screen.width-width)*.5f,(Screen.height-height)*.5f,width,height);
        }

        private void DrawLocalLootTracker()
        {
            if(!localLootVisible||galaxy==null||ship==null)return;
            Rect panel=LocalLootRect();
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,"LOCAL LOOT TRACKER");
            int system=worldTraffic==null?-1:worldTraffic.SystemAt(ship.position);
            int kills=0,volume=0;
            var text=new StringBuilder();
            for(int i=localLoot.Count-1;i>=0;i--)
            {
                if(localLoot[i].System!=system)continue;
                kills++;volume+=localLoot[i].Volume;
                text.AppendLine(localLoot[i].Line);
            }
            GUI.Label(new Rect(panel.x+10,panel.y+32,panel.width-20,20),
                (system<0?"Deep space":galaxy.Stars[system].Name)+": "+kills+" ships destroyed by outlaws, "+volume+" m3 taken");
            localShrinkage.TryGetValue(system,out double skimmed);
            GUI.Label(new Rect(panel.x+10,panel.y+52,panel.width-20,20),
                "Skimmed from deliveries here this session: "+skimmed.ToString("0")+" m3");
            var view=new Rect(panel.x+10,panel.y+74,panel.width-20,panel.height-114);
            var style=new GUIStyle(GUI.skin.label){fontSize=11,wordWrap=true};
            string shown=kills>0?text.ToString():"Nothing taken in this system yet.";
            float height=style.CalcHeight(new GUIContent(shown),view.width-20f);
            localLootScroll=GUI.BeginScrollView(view,localLootScroll,new Rect(0,0,view.width-20f,height));
            GUI.Label(new Rect(0,0,view.width-20f,height),shown,style);
            GUI.EndScrollView();
            // The copy holds every system visited this session, oldest first.
            if(GUI.Button(new Rect(panel.x+10,panel.yMax-34f,panel.width*.5f-15f,26f),
                Time.unscaledTime<localLootCopiedUntil?"Copied":"Copy all systems ("+localLoot.Count+")"))
            {
                var all=new StringBuilder();
                foreach(var entry in localLoot)all.AppendLine(entry.Line);
                foreach(var entry in localShrinkage)
                    all.AppendLine("Skimmed from deliveries | "+galaxy.Stars[entry.Key].Name+" | "+entry.Value.ToString("0")+" m3");
                GUIUtility.systemCopyBuffer=all.ToString();
                localLootCopiedUntil=Time.unscaledTime+2f;
            }
            if(GUI.Button(new Rect(panel.center.x+5f,panel.yMax-34f,panel.width*.5f-15f,26f),"Close"))localLootVisible=false;
            if(Event.current.isMouse&&panel.Contains(Event.current.mousePosition))Event.current.Use();
        }
    }
}