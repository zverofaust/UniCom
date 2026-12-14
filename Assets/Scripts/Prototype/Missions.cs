using System.Collections.Generic;

namespace UniCom.Prototype
{
    // The mission framework: offers, requirements, triggers, completion and failure.
    // It holds no screen or Unity code; see Design/Missions.md.
    internal enum MissionStatus { Offered, Active, Completed, Failed }

    // A station a mission refers to: its place in the galaxy's body list and its name.
    internal sealed class MissionSite
    {
        internal readonly int Body;
        internal readonly string Name;
        internal MissionSite(int body,string name)
        {
            Body=body;
            Name=name;
        }
    }

    // Who the player hailed. Station is null for a ship.
    internal sealed class MissionContact
    {
        internal readonly string Name;
        internal readonly MissionSite Station;
        internal MissionContact(string name,MissionSite station)
        {
            Name=name;
            Station=station;
        }
    }

    // A sealed consignment a mission puts in the player's hold. It is not a commodity, so it
    // cannot be sold or replaced; it leaves the hold only by delivery, jettison or loss.
    internal sealed class Shipment
    {
        // The id of the mission it belongs to.
        internal readonly string Id;
        internal readonly int Volume;
        internal readonly string Destination;
        // Found by a customs scan, like Black Market Goods.
        internal readonly bool Contraband;
        // Null for the usual label.
        internal readonly string Name;
        internal string Label=>!string.IsNullOrEmpty(Name)?Name:Contraband?"Contraband Package":"Cargo Shipment";
        internal Shipment(string id,int volume,string destination,bool contraband=false,string name=null)
        {
            Name=name;
            Contraband=contraband;
            Id=id;
            Volume=volume;
            Destination=destination;
        }
    }

    // The shipments aboard the player's ship.
    internal sealed class ShipmentHold
    {
        private readonly List<Shipment> shipments=new List<Shipment>();
        internal IReadOnlyList<Shipment> Shipments=>shipments;
        internal int Volume
        {
            get
            {
                int total=0;
                foreach(Shipment shipment in shipments)total+=shipment.Volume;
                return total;
            }
        }
        internal bool HasContraband=>shipments.Exists(s=>s.Contraband);
        internal bool Has(string id)=>shipments.Exists(s=>s.Id==id);
        internal void Load(Shipment shipment)
        {
            if(shipment!=null&&shipment.Volume>0&&!Has(shipment.Id))shipments.Add(shipment);
        }
        internal bool Remove(string id)=>shipments.RemoveAll(s=>s.Id==id)>0;
        internal void Clear()=>shipments.Clear();
    }

    // What a mission may see of, take from or give to the player.
    internal interface IMissionPlayer
    {
        double Clock{get;}
        int FreeCargoSpace{get;}
        bool HasShipment(string id);
        void LoadShipment(Shipment shipment);
        void UnloadShipment(string id);
        bool HasModule(string id);
        int CargoCapacity{get;}
        // All of a commodity aboard, and the part of it that may be handed over here.
        int CargoHeld(WorldTraffic.Commodity commodity);
        int DeliverableCargo(WorldTraffic.Commodity commodity);
        bool TakeCargo(WorldTraffic.Commodity commodity,int quantity);
        // Real goods in a station's stock: what it has spare, taking them for a job, and the part of its need
        // a job may claim, claim, release and deliver into (purpose: 0 industry input, 1 colony, 2 Hub stock).
        int SpareStock(MissionSite station,WorldTraffic.Commodity commodity);
        bool TakeGoods(MissionSite station,WorldTraffic.Commodity commodity,int units);
        int ClaimableNeed(MissionSite station,WorldTraffic.Commodity commodity,int purpose);
        void ClaimNeed(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose);
        void ReleaseNeed(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose);
        void DeliverGoods(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose);
        void Pay(long amount,string payer,EarningsKind kind);
        void Transmit(string speaker,string message);
        void Report(string message,bool warning);
    }

    // The result of checking one requirement. Shortfall explains an unmet one.
    internal struct RequirementCheck
    {
        internal readonly bool Met;
        internal readonly string Description;
        internal readonly string Shortfall;
        internal RequirementCheck(bool met,string description,string shortfall)
        {
            Met=met;
            Description=description;
            Shortfall=met?"":shortfall;
        }
    }

    internal abstract class MissionRequirement
    {
        internal abstract RequirementCheck Check(IMissionPlayer player);
    }

    internal sealed class CargoSpaceRequirement:MissionRequirement
    {
        private readonly int volume;
        internal CargoSpaceRequirement(int volume)
        {
            this.volume=volume;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            int free=player.FreeCargoSpace;
            return new RequirementCheck(free>=volume,volume.ToString("N0")+" m³ free cargo space","need "+(volume-free).ToString("N0")+" m³ more space");
        }
    }

    // For future jobs, such as a Mining Rig for mining or a Salvage Rig for salvage.
    internal sealed class ModuleRequirement:MissionRequirement
    {
        private readonly string id;
        private readonly string name;
        internal ModuleRequirement(string id,string name)
        {
            this.id=id;
            this.name=name;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            return new RequirementCheck(player.HasModule(id),name+" installed",name+" not installed");
        }
    }

    // The template a mission type fills in. Override only the moments it cares about.
    // Triggers and timers reach a mission only while it is active.
    internal abstract class Mission
    {
        internal string Id;
        internal MissionStatus Status=MissionStatus.Offered;
        internal MissionSite Issuer;
        internal MissionSite Destination;
        // Seconds allowed from acceptance; the deadline is fixed on the simulation clock then.
        internal double TimeLimit;
        internal double Deadline;
        internal double FinishedAt;
        internal long Payout;
        // Conditional branches: a mission moves between stages and acts on the current one.
        internal int Stage;
        internal double StageStarted;
        internal string Outcome="";
        internal readonly List<MissionRequirement> Requirements=new List<MissionRequirement>();

        internal abstract string TypeName{get;}
        internal abstract string Objective{get;}
        // A pirate job: listed and turned in on the Illicit Job Board.
        internal virtual bool Illicit=>false;
        internal virtual string Progress(IMissionPlayer player)=>"";
        // The line the earnings tracker records the payout under.
        internal virtual EarningsKind PayKind=>EarningsKind.Freight;
        internal double TimeRemaining(double clock)=>System.Math.Max(0,Deadline-clock);

        internal virtual void OnAccepted(IMissionPlayer player){}
        internal virtual void OnUpdate(IMissionPlayer player){}
        internal virtual void OnDocked(IMissionPlayer player,MissionSite station){}
        internal virtual void OnHail(IMissionPlayer player,MissionContact contact){}
        internal virtual void OnFailed(IMissionPlayer player){}
        // What the log says when the clock runs out.
        internal virtual string ExpiryReason=>"Time limit expired.";

        // Turning in: the player completes a mission from the Job Board of the station it names.
        internal virtual bool TurnsInAt(MissionSite station)=>false;
        internal virtual bool ReadyToTurnIn(IMissionPlayer player)=>false;
        // Shown beside the turn-in button, whether or not the mission is ready.
        internal virtual string TurnInStatus(IMissionPlayer player)=>"";
        internal virtual void OnTurnIn(IMissionPlayer player){}

        protected double StageElapsed(double clock)=>clock-StageStarted;
        protected void EnterStage(int stage,double clock)
        {
            Stage=stage;
            StageStarted=clock;
        }

        // The status changes before the reward, so a mission can only ever pay once.
        protected void Complete(IMissionPlayer player)
        {
            if(Status!=MissionStatus.Active)return;
            Status=MissionStatus.Completed;
            FinishedAt=player.Clock;
            Outcome="Completed. Paid "+Payout.ToString("N0")+" ₵.";
            player.Pay(Payout,Destination.Name,PayKind);
            player.Report(TypeName+" completed: "+Objective+".",false);
        }

        internal void Fail(IMissionPlayer player,string reason)
        {
            if(Status!=MissionStatus.Active)return;
            Status=MissionStatus.Failed;
            FinishedAt=player.Clock;
            Outcome="Failed. "+reason;
            player.Report(TypeName+" failed: "+Objective+". "+reason,true);
            OnFailed(player);
        }
    }

    // The missions the player has accepted, and the delivery of triggers to them.
    internal sealed class MissionLog
    {
        // Finished missions stay listed until this many newer ones have finished.
        private const int FinishedKept=10;
        private readonly List<Mission> missions=new List<Mission>();
        internal IReadOnlyList<Mission> Missions=>missions;

        internal void Clear()=>missions.Clear();

        private bool Has(string id)=>missions.Exists(m=>m.Id==id);

        internal bool CanAccept(Mission offer,IMissionPlayer player)
        {
            if(offer==null||offer.Status!=MissionStatus.Offered||Has(offer.Id))return false;
            foreach(MissionRequirement requirement in offer.Requirements)
                if(!requirement.Check(player).Met)return false;
            return true;
        }

        // Requirements are checked again here, before anything is given to the player.
        internal bool Accept(Mission offer,IMissionPlayer player)
        {
            if(!CanAccept(offer,player))return false;
            offer.Status=MissionStatus.Active;
            offer.Deadline=player.Clock+offer.TimeLimit;
            offer.StageStarted=player.Clock;
            missions.Add(offer);
            offer.OnAccepted(player);
            return true;
        }

        internal void Restore(Mission mission)
        {
            if(mission!=null&&!Has(mission.Id))missions.Add(mission);
        }

        // Expiry and mission timers.
        internal void Update(IMissionPlayer player)
        {
            bool finished=false;
            for(int i=0;i<missions.Count;i++)
            {
                Mission mission=missions[i];
                if(mission.Status!=MissionStatus.Active)continue;
                if(player.Clock>=mission.Deadline)mission.Fail(player,mission.ExpiryReason);
                else mission.OnUpdate(player);
                finished|=mission.Status!=MissionStatus.Active;
            }
            if(finished)Trim();
        }

        internal void Docked(IMissionPlayer player,MissionSite station)
        {
            Update(player);
            foreach(Mission mission in missions.ToArray())
                if(mission.Status==MissionStatus.Active)mission.OnDocked(player,station);
            Trim();
        }

        // Active missions that are turned in at this station, most urgent first.
        internal List<Mission> TurnInsAt(MissionSite station)
        {
            var result=missions.FindAll(m=>m.Status==MissionStatus.Active&&m.TurnsInAt(station));
            result.Sort((a,b)=>a.Deadline.CompareTo(b.Deadline));
            return result;
        }

        // Expiry is applied first, so a late delivery is refused. Completing pays once.
        internal bool TurnIn(Mission mission,IMissionPlayer player,MissionSite station)
        {
            Update(player);
            if(!missions.Contains(mission)||mission.Status!=MissionStatus.Active)return false;
            if(!mission.TurnsInAt(station)||!mission.ReadyToTurnIn(player))return false;
            mission.OnTurnIn(player);
            Trim();
            return true;
        }

        internal void Abandon(Mission mission,IMissionPlayer player)
        {
            Update(player);
            if(!missions.Contains(mission))return;
            mission.Fail(player,"Abandoned.");
            Trim();
        }

        internal void Hailed(IMissionPlayer player,MissionContact contact)
        {
            Update(player);
            foreach(Mission mission in missions.ToArray())
                if(mission.Status==MissionStatus.Active)mission.OnHail(player,contact);
            Trim();
        }

        private void Trim()
        {
            var finished=missions.FindAll(m=>m.Status!=MissionStatus.Active);
            if(finished.Count<=FinishedKept)return;
            finished.Sort((a,b)=>a.FinishedAt.CompareTo(b.FinishedAt));
            for(int i=0;i<finished.Count-FinishedKept;i++)missions.Remove(finished[i]);
        }
    }
}
