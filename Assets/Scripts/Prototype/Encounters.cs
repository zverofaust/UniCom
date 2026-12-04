using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Random encounters: scenarios tied to the player, unlike the spectacle world events in
    // WorldEvents.cs. This file holds the handler and the template an encounter fills in;
    // shared ship behaviour is in EncounterShips.cs. See Design/Encounters.md.

    // A button an encounter adds to the hail panel. Choose returns true to close the hail.
    internal sealed class HailOption
    {
        internal readonly string Label;
        internal readonly Func<IEncounterPlayer,bool> Choose;
        internal HailOption(string label,Func<IEncounterPlayer,bool> choose)
        {
            Label=label;
            Choose=choose;
        }
    }

    // What an encounter may take from or give to the player.
    internal interface IEncounterPlayer
    {
        int CargoHeld(WorldTraffic.Commodity commodity);
        void HandOverCargo(WorldTraffic.Commodity commodity,int amount,string recipient);
        void ReceiveCredits(long amount,string payer);
        void ChangeStanding(int hundredths,string reason);
    }

    public sealed partial class WorldTraffic
    {
        private const float EncounterCheckSeconds=120f;
        private const float EncounterChance=.33f;

        // One kind of encounter the handler can start.
        private sealed class EncounterType
        {
            private readonly Func<Vector3,bool> canOccur;
            private readonly Func<Encounter> create;
            internal EncounterType(Func<Vector3,bool> canOccur,Func<Encounter> create)
            {
                this.canOccur=canOccur;
                this.create=create;
            }
            internal bool CanOccur(Vector3 observer)=>canOccur(observer);
            internal Encounter Create()=>create();
        }

        // The template. Override only the moments an encounter cares about.
        private abstract partial class Encounter
        {
            protected readonly WorldTraffic World;
            // Every ship this encounter brought into the world. It ends when all are gone.
            protected readonly List<Npc> Members=new List<Npc>();
            protected Encounter(WorldTraffic world){World=world;}

            internal bool Finished=>!Members.Exists(n=>!n.Retired);

            // Place the opening ships. allowFarther lets devtools use more distant space.
            internal abstract bool TryStart(Vector3 observer,bool allowFarther);
            // Triggers and timers; elapsed is the time since the previous call.
            internal virtual void Update(Vector3 observer,float elapsed){}
            internal void Abandon()
            {
                foreach(var n in Members)n.Retired=true;
            }

            // The player hailed a ship. Return true if the encounter has answered for it.
            internal virtual bool OnHail(Npc n)=>false;
            internal virtual void AddHailOptions(Npc n,List<HailOption> options){}
            // Return true to replace the usual response to a surrender demand.
            internal virtual bool OnSurrenderDemand(Npc n)=>false;
            internal virtual ReactorProfile ReactorProfileFor(Npc n,ReactorProfile usual)=>usual;
            // Return true to fly this ship in place of normal NPC movement.
            protected virtual bool Steer(Npc n,float dt,Vector3 observer)=>false;
            // A ship sent in on its drive has reached its post.
            protected virtual void OnArrived(Npc n){}
        }

        // Every kind that may occur by chance, equally weighted.
        private EncounterType[] encounterTypes;
        private EncounterType[] EncounterTypes=>encounterTypes??(encounterTypes=DistressCallTypes());

        // One encounter runs at a time, independently of world events.
        private Encounter encounter;
        private float nextEncounter=EncounterCheckSeconds;
        private float lastEncounterUpdate;

        private void UpdateEncounters(Vector3 observer)
        {
            if(encounter==null)
            {
                if(simulationTime<nextEncounter)return;
                nextEncounter=simulationTime+EncounterCheckSeconds;
                var eligible=Array.FindAll(EncounterTypes,t=>t.CanOccur(observer));
                if(eligible.Length==0||eventRandom.NextDouble()>=EncounterChance)return;
                TryStartEncounter(eligible[eventRandom.Next(eligible.Length)],observer,allowFarther:false);
                return;
            }

            float elapsed=simulationTime-lastEncounterUpdate;
            lastEncounterUpdate=simulationTime;
            encounter.Update(observer,elapsed);
            if(!encounter.Finished)return;
            encounter=null;
            nextEncounter=simulationTime+EncounterCheckSeconds;
        }

        private bool TryStartEncounter(EncounterType type,Vector3 observer,bool allowFarther)
        {
            var candidate=type.Create();
            if(!candidate.TryStart(observer,allowFarther))return false;
            encounter=candidate;
            lastEncounterUpdate=simulationTime;
            return true;
        }

        // Devtools: replaces any encounter already running.
        private bool ForceEncounter(EncounterType type,Vector3 observer)
        {
            encounter?.Abandon();
            encounter=null;
            return TryStartEncounter(type,observer,allowFarther:true);
        }

        internal bool NoticeEncounterHail(Npc n)=>encounter!=null&&encounter.OnHail(n);
        internal void AddEncounterHailOptions(Npc n,List<HailOption> options)=>encounter?.AddHailOptions(n,options);
        internal bool EncounterAnswersSurrender(Npc n)=>encounter!=null&&encounter.OnSurrenderDemand(n);
        private bool AdvanceEncounterShip(Npc n,float dt,Vector3 observer)=>
            encounter!=null&&encounter.AdvanceShip(n,dt,observer);
        private ReactorProfile EncounterReactorProfile(Npc n,ReactorProfile usual)=>
            encounter==null?usual:encounter.ReactorProfileFor(n,usual);
    }

    // The player's side of encounters: hail buttons, cargo, credits and Standing.
    public sealed partial class SpaceMovementPrototype : IEncounterPlayer
    {
        private readonly List<HailOption> encounterHailOptions=new List<HailOption>();

        // Fills hail cells 3 to 5; returns the first cell still free, or firstFree if none were used.
        private int DrawEncounterHailOptions(Rect p,WorldTraffic.Npc n,int firstFree)
        {
            if(n==null||worldTraffic==null)return firstFree;
            encounterHailOptions.Clear();
            worldTraffic.AddEncounterHailOptions(n,encounterHailOptions);
            int count=Mathf.Min(3,encounterHailOptions.Count);
            for(int i=0;i<count;i++)
            {
                var option=encounterHailOptions[i];
                if(!HailAction(p,2+i,option.Label))continue;
                if(CanHailNpc(n)&&option.Choose(this))CloseHail();
                break;
            }
            return count>0?2+count:firstFree;
        }

        int IEncounterPlayer.CargoHeld(WorldTraffic.Commodity commodity)=>playerCargo.Quantity(commodity);

        void IEncounterPlayer.HandOverCargo(WorldTraffic.Commodity commodity,int amount,string recipient)
        {
            playerCargo.Remove(commodity,amount);
            if(playerCargo.Quantity(commodity)==0)playerAverageCosts[(int)commodity]=0;
            Log(ShipLog.Category.Commerce,"Transferred "+amount+" "+CommodityMarket.Names[(int)commodity]+" to "+recipient+".");
        }

        void IEncounterPlayer.ReceiveCredits(long amount,string payer)
        {
            long received=Math.Min(amount,long.MaxValue-playerCredits);
            playerCredits+=received;
            Log(ShipLog.Category.Commerce,"Received "+received.ToString("N0")+" ₵ from "+payer+".");
        }

        void IEncounterPlayer.ChangeStanding(int hundredths,string reason)=>AdjustStandingFromGameplay(hundredths,reason);
    }
}
