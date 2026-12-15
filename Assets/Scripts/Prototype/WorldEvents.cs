using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // World events: outlaw raids, piracy against transports and interstellar fleet battles.
    public sealed partial class WorldTraffic
    {
        private enum WorldEventKind { StationRaid, HeavyRaid, BridgeRaid, TransportPiracy, FleetBattle }
        private enum PiracyVariant { Scan, Chase, Duel }
        // Site raiders only pick fights this close to their station or bridge (#23).
        private const float RaidSiteRadius=200f;
        // A raider still answers a UniCom ship attacking the raid from this far off.
        private const float RaidDefenceRange=600f;
        private const float LightRaidSeconds=180f,HeavyRaidSeconds=300f;
        private sealed class WorldEvent
        {
            internal WorldEventKind Kind;
            internal GalaxyChunkPrototype.Body Site;
            internal Npc Transport,Pirate;
            internal PiracyVariant Piracy;
            internal float ContactAt=-1f,PirateClearAt=-1f,BattleOpenedAt=-1f;
            internal int System, ResponseTier;
            internal float Started;
            internal Vector3 Anchor;
            internal bool ReinforcementTried;
            internal GalaxyChunkPrototype.PirateOutfit Outfit;
            internal readonly List<Npc> Ships = new List<Npc>();
        }

        // Which pirate base, if any, holds a system, or a point in deep space (system -1).
        internal struct PirateCover
        {
            public bool Covered;
            public GalaxyChunkPrototype.PirateOutfit Outfit;
            // An Incursion is being fought in the system.
            public bool Incursion;
        }
        internal Func<int,Vector3,PirateCover> PirateCoverAt;
        // During an Incursion an incident follows the last by 3 to 5 minutes.
        private float worldEventStarted;
        // Pirates in a zone, Bandits everywhere else; never both.
        private PirateCover Cover(int system,Vector3 position)=>PirateCoverAt==null?default:PirateCoverAt(system,position);
        private Npc.Allegiance OutlawsAt(WorldEvent current)=>
            Cover(current.System,current.Anchor).Covered?Npc.Allegiance.Pirate:Npc.Allegiance.Bandit;

        private readonly System.Random eventRandom;
        private readonly List<Npc> departingEventShips = new List<Npc>();
        private WorldEvent activeWorldEvent;
        private float nextWorldEvent;

        internal static GalaxyChunkPrototype.Body RaidStationTarget(Npc npc) =>
            npc.EventOutlaw && !npc.EventDeparting && npc.CombatOpponent==null && !npc.RaidRetaliates ? npc.RaidStation : null;

        private bool CanRaidStation(GalaxyChunkPrototype.Body station) =>
            station.Kind==GalaxyChunkPrototype.BodyKind.Station && !GalaxyChunkPrototype.IsOutlawStation(station.StationType) &&
            galaxy.Stars[station.SystemIndex].UniComAuthority>0;

        private bool CanRaidBridge(GalaxyChunkPrototype.Body bridge) =>
            bridge.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge&&galaxy.Stars[bridge.SystemIndex].UniComAuthority>0;

        private void UpdateWorldEvents(Vector3 observer)
        {
            for(int i=departingEventShips.Count-1;i>=0;i--)
            {
                var departing=departingEventShips[i];
                float trackingRange=Mathf.Max(PlayerSensorRange,activationRange);
                // Universal departure rule (#67): vanish once out of the player's sensor range,
                // or 60 seconds after leaving the system, whichever comes first.
                if(departing.DepartureLeftSystemAt<0&&SystemAt(departing.Position)<0)departing.DepartureLeftSystemAt=simulationTime;
                bool outOfRange=departing.EventUsedDrive&&(departing.Position-observer).sqrMagnitude>trackingRange*trackingRange;
                bool timedOut=departing.DepartureLeftSystemAt>=0&&simulationTime-departing.DepartureLeftSystemAt>=60.0;
                if(outOfRange||timedOut)departing.Retired=true;
                // Whatever else stopped it, a ship that is leaving resumes its escape.
                else if(!departing.Retired&&!departing.HailRestrained&&departing.Intent!=CombatIntent.Escape)BeginEscape(departing);
                if(departing.Retired)departingEventShips.RemoveAt(i);
            }
            if(activeWorldEvent==null)
            {
                if(simulationTime<nextWorldEvent)return;
                nextWorldEvent=simulationTime+OutlawCheckSeconds;
                TryStartWorldEvent(observer);
                return;
            }

            var current=activeWorldEvent;
            if(current.Kind==WorldEventKind.TransportPiracy)UpdateTransportPiracy(current);
            else UpdateWorldCombat(current,observer);

            if(current.Ships.Exists(n=>!n.Retired&&!n.EventDeparting))return;
            activeWorldEvent=null;
            nextWorldEvent=Cover(SystemAt(observer),observer).Incursion?
                Mathf.Max(simulationTime+30f,worldEventStarted+eventRandom.Next(180,301)):simulationTime+OutlawCheckSeconds;
        }

        private void UpdateWorldCombat(WorldEvent current,Vector3 observer)
        {
            float elapsed=simulationTime-current.Started;
            bool fleetBattle=current.Kind==WorldEventKind.FleetBattle;
            bool activeOutlaws=current.Ships.Exists(n=>n.EventOutlaw&&FightingWorldEvent(n));
            bool activeUniCom=current.Ships.Exists(n=>n.Authority!=Organization.None&&FightingWorldEvent(n));
            if(fleetBattle)
            {
                if(current.BattleOpenedAt<0f&&current.Ships.Exists(n=>n.EventOutlaw&&n.BattleShotFired)&&
                    current.Ships.Exists(n=>n.Authority!=Organization.None&&n.BattleShotFired))current.BattleOpenedAt=simulationTime;
                elapsed=current.BattleOpenedAt<0f?0f:simulationTime-current.BattleOpenedAt;
            }
            if(fleetBattle && elapsed>=50f && activeOutlaws && activeUniCom && !current.ReinforcementTried)
            {
                current.ReinforcementTried=true;
                if(eventRandom.Next(3)==0)TryAddFleetReinforcements(current,observer);
            }

            if(current.Site!=null && activeOutlaws)EscalateWorldEventResponse(current,elapsed);
            foreach(var n in current.Ships)
            {
                if(n.Retired||n.EventDeparting)continue;

                bool lowHull=n.CombatShields>=0f && n.CombatHull<n.Definition.hull*.55f;
                float raidSeconds=current.Kind==WorldEventKind.HeavyRaid?HeavyRaidSeconds:LightRaidSeconds;
                bool finished=fleetBattle ? elapsed>=180f || !activeUniCom || !activeOutlaws : elapsed>=raidSeconds;
                bool woundedWithdrawal=lowHull&&(fleetBattle?elapsed>=20f:n.EventOutlaw);
                if(n.Intent==CombatIntent.Escape || finished || woundedWithdrawal)
                {
                    BeginEventDeparture(n);
                    continue;
                }
                if(n.EventOutlaw || fleetBattle)SelectEventOpponent(current,n,observer);
            }
        }

        private static bool FightingWorldEvent(Npc n) => !n.Retired&&!n.EventDeparting&&n.Intent!=CombatIntent.Escape;

        private void BeginEventDeparture(Npc n)
        {
            if(n.Retired||n.EventDeparting)return;
            n.EventDeparting=true;
            n.CombatOpponent=null;
            n.PiracyShadowTarget=null;
            n.PiracyScanning=n.PiracyHolding=n.RaidRetaliates=false;
            BeginEscape(n);
            n.ReactionReadyAt=-1f;n.CombatRecognized=true;
            if(n.EventExitBridge==null)departingEventShips.Add(n);
        }

        // Sends a finished UniCom responder away from the player by R-Drive; it despawns
        // under the same rule as outlaw raiders instead of vanishing on the spot (#67).
        private void BeginResponderDeparture(Npc n)
        {
            if(n.Retired||n.EventDeparting)return;
            n.EventSystem=-1;
            n.EventAnchor=trafficObserver;
            BeginEventDeparture(n);
        }

        // Outlaw incidents are rolled for once a minute, so the odds set how often they happen.
        private const float OutlawCheckSeconds=60f;
        // Deep space has no Authority: battles there come as often as in an Authority 5 system.
        private const int DeepSpaceAuthority=5;

        private void TryStartWorldEvent(Vector3 observer)
        {
            int system=SystemAt(observer);
            var cover=Cover(system,observer);
            int authority=system<0?DeepSpaceAuthority:galaxy.Stars[system].UniComAuthority;
            // An Incursion brings an incident whatever the Authority.
            if(!cover.Incursion&&eventRandom.NextDouble()>=PirateEconomy.OutlawChance(authority,cover.Covered))return;
            if(system<0)
            {
                TryStartFleetBattle(observer);
                return;
            }
            var options=new List<WorldEventKind>();
            var stations=new List<GalaxyChunkPrototype.Body>();
            var bridges=new List<GalaxyChunkPrototype.Body>();
            if(galaxy.Stars[system].UniComAuthority>0 && ports.TryGetValue(system,out var local))
            {
                foreach(var port in local)
                {
                    if((port.Position-observer).sqrMagnitude>5000f*5000f)continue;
                    if(CanRaidStation(port))stations.Add(port);
                    if(port.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge)bridges.Add(port);
                }
            }
            if(stations.Count>0){options.Add(WorldEventKind.StationRaid);options.Add(WorldEventKind.HeavyRaid);}
            if(bridges.Count>0)options.Add(WorldEventKind.BridgeRaid);
            if(galaxy.Stars[system].UniComAuthority>0)options.Add(WorldEventKind.TransportPiracy);
            // An Incursion also brings fleets to blows inside the system.
            if(cover.Incursion)options.Add(WorldEventKind.FleetBattle);
            while(options.Count>0)
            {
                int index=eventRandom.Next(options.Count);
                var kind=options[index];
                options.RemoveAt(index);
                if(kind==WorldEventKind.TransportPiracy)
                {
                    if(TryStartTransportPiracy(system,observer))return;
                    continue;
                }
                if(kind==WorldEventKind.FleetBattle)
                {
                    if(TryStartFleetBattle(observer,system))return;
                    continue;
                }
                var sites=kind==WorldEventKind.BridgeRaid?bridges:stations;
                if(TryStartSiteRaid(kind,sites[eventRandom.Next(sites.Count)],observer))return;
            }
        }

        private void EscalateWorldEventResponse(WorldEvent current,float elapsed)
        {
            int tier=elapsed>=90f?2:elapsed>=40f?1:0;
            if(tier<=current.ResponseTier)return;
            current.ResponseTier=tier;
            foreach(var incident in incidents)
            {
                if(incident.Suspect==null||!current.Ships.Contains(incident.Suspect)||!FightingWorldEvent(incident.Suspect))continue;
                incident.CriminalSeverityPoints=Mathf.Max(incident.CriminalSeverityPoints,tier==1?100:300);
                incident.NextResponse=Mathf.Min(incident.NextResponse,simulationTime);
            }
        }

        public bool TriggerOutlawRaid(Vector3 observer,out string message,bool heavy=false)
        {
            GalaxyChunkPrototype.Body site=null;
            float nearest=500f*500f;
            foreach(var body in galaxy.Bodies)
            {
                if(!CanRaidStation(body)&&!CanRaidBridge(body))continue;
                float distance=(body.Position-observer).sqrMagnitude;
                if(distance>nearest)continue;
                site=body;nearest=distance;
            }
            if(site==null)
            {
                message="Move within 500 SU of a UniCom station or jump bridge to trigger an Outlaw raid.";
                return false;
            }
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            var kind=heavy?WorldEventKind.HeavyRaid:site.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge?WorldEventKind.BridgeRaid:WorldEventKind.StationRaid;
            if(!TryStartSiteRaid(kind,site,observer))
            {message="Outlaw raid could not start. No clear approach or suitable raider hulls were available.";return false;}
            message="Outlaw raid triggered at "+site.Name+".";
            return true;
        }

        public bool TriggerPiracy(Vector3 observer,out string message)
        {
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            int system=SystemAt(observer);
            if(system>=0&&galaxy.Stars[system].UniComAuthority>0&&TryStartTransportPiracy(system,observer,forced:true))
            {message=EventLocationMessage("Piracy event triggered",observer);return true;}
            var nearby=galaxy.Stars.FindAll(star=>star.SystemIndex!=system&&star.UniComAuthority>0&&ports.ContainsKey(star.SystemIndex));
            nearby.Sort((a,b)=>(a.Position-observer).sqrMagnitude.CompareTo((b.Position-observer).sqrMagnitude));
            foreach(var star in nearby)
            {
                if(!TryStartTransportPiracy(star.SystemIndex,observer,forced:true))continue;
                message=EventLocationMessage("Piracy event triggered in "+star.Name,observer);
                return true;
            }
            message="Could not place a piracy event in open space in a UniCom system with a jump bridge.";
            return false;
        }

        private string EventLocationMessage(string label,Vector3 observer)
        {
            Vector3 offset=activeWorldEvent.Anchor-observer;
            float bearing=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg,360f);
            return label+". "+offset.magnitude.ToString("N0")+" SU, bearing "+bearing.ToString("000")+"°.";
        }

        private WorldEvent CreateWorldEvent(WorldEventKind kind,int system,Vector3 anchor) =>
            new WorldEvent{Kind=kind,System=system,Anchor=anchor,Started=simulationTime,
                Outfit=Cover(system,anchor).Outfit};

        private void ActivateWorldEvent(WorldEvent current)
        {
            activeWorldEvent=current;
            worldEventStarted=simulationTime;
            foreach(var n in current.Ships){n.Id=++nextId;ships.Add(n);}
        }

        private bool TryStartSiteRaid(WorldEventKind kind,GalaxyChunkPrototype.Body site,Vector3 observer)
        {
            var current=CreateWorldEvent(kind,site.SystemIndex,site.Position);
            current.Site=site;
            bool heavy=kind==WorldEventKind.HeavyRaid;
            bool pirates=OutlawsAt(current)==Npc.Allegiance.Pirate;
            int lightCount=heavy?eventRandom.Next(4,7):eventRandom.Next(2,4);
            if(!TryPlaceEventGroup(current,site.Position,observer,pirates?Npc.Allegiance.Pirate:Npc.Allegiance.Bandit,
                lightCount,heavy?"cruiser":null,0))return false;
            ActivateWorldEvent(current);

            if(SystemAt(observer)==current.System)
            {
                string band=pirates?"Pirate":"Bandit";
                CivilianCrimeMessage?.Invoke(band+" lead: This is a raid! Power down and you won't get hurt!");
                CivilianCrimeMessage?.Invoke(site.Name+": Mayday! "+band+" ships inbound. Requesting immediate assistance.");
            }
            foreach(var raider in current.Ships)
            {
                ReportIncident(raider,null,raider.Position,CrimeOffence.CivilianAssault,raiseAlert:false);
            }
            RaiseSecurityAlert(site.SystemIndex,CrimeOffence.CivilianAssault,quiet:true);
            return true;
        }

        private bool TryStartTransportPiracy(int system,Vector3 observer,bool forced=false)
        {
            if(!TryFindEventAnchor(system,observer,out var anchor)&&(!forced||!TryFindPiracyTestAnchor(system,observer,out anchor)))return false;
            var bridge=FindPiracyExit(system,anchor);
            if(bridge==null)return false;
            var current=CreateWorldEvent(WorldEventKind.TransportPiracy,system,anchor);
            current.Piracy=(PiracyVariant)eventRandom.Next(3);
            var transport=PickEventHull(catalog,"transport");
            if(transport==null)return false;
            var victim=CreateEventShip(current,transport,Npc.Allegiance.Civilian,Organization.None);
            victim.Role=Role.Hauler;
            victim.EventExitBridge=bridge;
            Vector3 course=Vector3.Cross(Vector3.up,anchor-galaxy.Stars[system].Position).normalized;
            if(!PlaceEventShip(current,victim,anchor,anchor+course*1800f,observer))return false;
            current.Transport=victim;
            if(!TryPlaceEventGroup(current,anchor,observer,OutlawsAt(current),1,null,0))return false;
            ActivateWorldEvent(current);
            victim.Cargo.Add(Commodity.ManufacturedGoods,Mathf.FloorToInt(victim.Definition.cargoCapacity*.5f));
            current.Pirate=current.Ships.Find(n=>n.EventOutlaw);
            current.Pirate.PiracyShadowTarget=victim;
            return true;
        }

        private GalaxyChunkPrototype.Body FindPiracyExit(int system,Vector3 position)
        {
            GalaxyChunkPrototype.Body nearest=null;
            float best=float.PositiveInfinity;
            if(!ports.TryGetValue(system,out var local))return null;
            foreach(var port in local)
            {
                if(port.Kind!=GalaxyChunkPrototype.BodyKind.JumpBridge||!bridgePairs.ContainsKey(port))continue;
                float distance=(port.Position-position).sqrMagnitude;
                if(distance<best){nearest=port;best=distance;}
            }
            return nearest;
        }

        private void SendPiracyTransportToBridge(Npc transport)
        {
            if(transport.Retired||transport.EventDeparting)return;
            transport.EventExitBridge=FindPiracyExit(transport.EventSystem,transport.Position)??transport.EventExitBridge;
            BeginEventDeparture(transport);
            transport.Duty=Assignment.Commercial;
            transport.State=State.Transit;
            transport.Destination=transport.EventExitBridge;
            transport.A=transport.Position;
            transport.B=transport.EventExitBridge.Position;
            transport.GravityIntervals.Clear();BuildGravityIntervals(transport);
        }

        private void UpdateTransportPiracy(WorldEvent current)
        {
            var pirate=current.Pirate;
            var transport=current.Transport;
            if(transport.Retired){BeginEventDeparture(pirate);return;}
            if(pirate.Retired){SendPiracyTransportToBridge(transport);return;}
            float distance=(pirate.Position-transport.Position).sqrMagnitude;
            if(current.ContactAt<0f)
            {
                if(distance>90f*90f)return;
                current.ContactAt=simulationTime;
                if(SystemAt(trafficObserver)==current.System)
                {
                    CivilianCrimeMessage?.Invoke(pirate.Affiliation+": Cut your drive and hand over your cargo.");
                    CivilianCrimeMessage?.Invoke(transport.Definition.displayName+" transport: Mayday! We're being intercepted.");
                }
                if(current.Piracy==PiracyVariant.Scan)
                {
                    pirate.PiracyScanning=eventRandom.Next(4)!=0;
                    transport.PiracyHolding=true;
                }
                else
                {
                    pirate.PiracyShadowTarget=null;
                    SetEventOpponent(pirate,transport);
                    if(current.Piracy==PiracyVariant.Chase)SendPiracyTransportToBridge(transport);
                    else SetEventOpponent(transport,pirate);
                    ReportIncident(pirate,null,pirate.Position,CrimeOffence.CivilianAssault,raiseAlert:false);
                    RaiseSecurityAlert(current.System,CrimeOffence.CivilianAssault,quiet:true);
                }
            }

            float elapsed=simulationTime-current.ContactAt;
            if(current.Piracy==PiracyVariant.Scan)
            {
                if(elapsed>=30f)BeginEventDeparture(pirate);
                if(!pirate.EventDeparting||distance<120f*120f)return;
                if(current.PirateClearAt<0f)current.PirateClearAt=simulationTime;
                if(simulationTime-current.PirateClearAt>=4f)SendPiracyTransportToBridge(transport);
            }
            else if(current.Piracy==PiracyVariant.Chase)
            {
                if(transport.Relativistic||elapsed>=30f)BeginEventDeparture(pirate);
            }
            else if(elapsed>=60f)
            {
                BeginEventDeparture(pirate);
                SendPiracyTransportToBridge(transport);
            }
        }

        public bool TriggerBattle(Vector3 observer,out string message)
        {
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            Vector3 anchor=FindNearestBattleAnchor(observer);
            if(PlaceFleetBattle(anchor,observer)) { message=EventLocationMessage("Interstellar battle triggered",observer);return true; }
            message="Could not place an interstellar battle. No clear space or suitable hulls were available.";
            return false;
        }

        private Vector3 FindNearestBattleAnchor(Vector3 observer)
        {
            int system=SystemAt(observer);
            Vector3 outward=system<0?Vector3.forward:observer-galaxy.Stars[system].Position;
            outward.y=0f;
            if(outward.sqrMagnitude<.001f)outward=Vector3.forward;
            Vector3 best=observer;
            float bestDistance=float.PositiveInfinity;
            for(int sample=0;sample<72;sample++)
            {
                Vector3 ray=Quaternion.AngleAxis(sample*5f,Vector3.up)*outward.normalized;
                float distance=900f;
                float previous;
                do
                {
                    previous=distance;
                    foreach(var star in galaxy.Stars)
                    {
                        Vector3 relative=star.Position-observer;
                        float projection=Vector3.Dot(relative,ray);
                        float radius=galaxy.SystemRadius(star.SystemIndex)+800f;
                        float halfChordSquared=radius*radius-(relative-ray*projection).sqrMagnitude;
                        if(halfChordSquared<=0f)continue;
                        float halfChord=Mathf.Sqrt(halfChordSquared);
                        if(distance>=projection-halfChord&&distance<=projection+halfChord)distance=projection+halfChord+2f;
                    }
                    // Continue through any overlapping system envelopes.
                }while(distance>previous&&distance<bestDistance);
                if(distance>=bestDistance)continue;
                best=observer+ray*distance;bestDistance=distance;
            }
            return best;
        }

        private bool TryStartFleetBattle(Vector3 observer,int system=-1) =>
            TryFindEventAnchor(system,observer,out var anchor)&&PlaceFleetBattle(anchor,observer,system);

        private bool PlaceFleetBattle(Vector3 anchor,Vector3 observer,int system=-1)
        {
            var current=CreateWorldEvent(WorldEventKind.FleetBattle,system,anchor);
            var side=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.right;
            string heavy=eventRandom.Next(16)==0?"battlecruiser":eventRandom.Next(2)==0?"cruiser":null;
            if(!TryPlaceEventGroup(current,anchor+side*330f,observer,OutlawsAt(current),eventRandom.Next(2,6),heavy,0)||
                !TryPlaceEventGroup(current,anchor-side*330f,observer,Npc.Allegiance.UniCom,eventRandom.Next(2,5),
                    eventRandom.Next(3)==0?"cruiser":null,0))return false;
            ActivateWorldEvent(current);
            return true;
        }

        private void TryAddFleetReinforcements(WorldEvent current,Vector3 observer)
        {
            int first=current.Ships.Count;
            var side=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.right;
            if(!TryPlaceEventGroup(current,current.Anchor+side*900f,observer,Npc.Allegiance.UniCom,0,"battleship",3))return;
            for(int i=first;i<current.Ships.Count;i++){var n=current.Ships[i];n.Id=++nextId;ships.Add(n);}
        }

        private bool TryFindEventAnchor(int system,Vector3 observer,out Vector3 anchor)
        {
            for(int i=0;i<24;i++)
            {
                var direction=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
                anchor=observer+direction*eventRandom.Next(900,2200);
                if(SystemAt(anchor)!=system||galaxy.IsInGravityWell(anchor))continue;
                if(system<0||IsMidSystemPiracyAnchor(system,anchor))return true;
            }
            anchor=default;
            return false;
        }

        private bool IsMidSystemPiracyAnchor(int system,Vector3 anchor)
        {
            float radius=galaxy.SystemRadius(system);
            float fraction=(anchor-galaxy.Stars[system].Position).sqrMagnitude/(radius*radius);
            return fraction>=.25f*.25f&&fraction<=.85f*.85f&&ports.TryGetValue(system,out var local)&&
                !local.Exists(p=>(p.Position-anchor).sqrMagnitude<2500f*2500f);
        }

        private bool TryFindPiracyTestAnchor(int system,Vector3 observer,out Vector3 anchor)
        {
            anchor=default;
            var star=galaxy.Stars[system];
            float radius=galaxy.SystemRadius(system);
            Vector3 outward=(observer-star.Position).normalized;
            if(outward.sqrMagnitude<.001f)outward=Vector3.forward;
            float nearest=float.PositiveInfinity;
            for(int ring=0;ring<6;ring++)
            for(int step=0;step<24;step++)
            {
                Vector3 p=star.Position+Quaternion.AngleAxis(step*15f,Vector3.up)*outward*(radius*(.3f+ring*.1f));
                float distance=(p-observer).sqrMagnitude;
                if(distance<900f*900f||distance>=nearest||!IsMidSystemPiracyAnchor(system,p)||
                    SystemAt(p)!=system||galaxy.IsInGravityWell(p))continue;
                anchor=p;nearest=distance;
            }
            return nearest<float.PositiveInfinity;
        }

        private Sprite PickEventHull(List<Sprite> pool,string type)
        {
            var choices=pool.FindAll(s=>type==null?
                ShipCatalogue.IsType(s,"corvette")||ShipCatalogue.IsType(s,"frigate"):
                ShipCatalogue.IsType(s,type));
            return choices.Count>0?choices[eventRandom.Next(choices.Count)]:null;
        }

        // Pirates and bandits: the ordinary civilian hulls plus the hulls sold only at Pirate Havens and
        // Freeports (#91). Those are matched by their definition's role, so a heavy battlecruiser pick
        // can also be a battleship such as the Valiant or the Bahamut.
        private Sprite PickOutlawHull(string type)
        {
            var choices=new List<Sprite>();
            foreach(var s in catalog)
                if(type==null?ShipCatalogue.IsType(s,"corvette")||ShipCatalogue.IsType(s,"frigate"):ShipCatalogue.IsType(s,type))choices.Add(s);
            foreach(var s in pirateCatalog)
            {
                string role=ShipDefinition.Resolve(ShipCatalogue.IdOf(s)).shipType;
                if(type==null?role=="corvette"||role=="frigate":role==type||type=="battlecruiser"&&role=="battleship")choices.Add(s);
            }
            return choices.Count>0?choices[eventRandom.Next(choices.Count)]:null;
        }

        private bool TryPlaceEventGroup(WorldEvent current,Vector3 center,Vector3 observer,Npc.Allegiance faction,
            int lightCount,string heavyClass,int heavyCount)
        {
            bool authority=faction==Npc.Allegiance.UniCom;
            bool outlaw=faction==Npc.Allegiance.Pirate||faction==Npc.Allegiance.Bandit;
            if(heavyClass!=null&&heavyCount==0)heavyCount=1;
            float bearing=(float)eventRandom.NextDouble()*360f;
            int first=current.Ships.Count;
            for(int i=0;i<lightCount+heavyCount;i++)
            {
                // Outlaws fly ordinary hulls and the outlaw hulls only they can buy (#91).
                var sprite=!authority&&outlaw?PickOutlawHull(i<heavyCount?heavyClass:null):
                    PickEventHull(authority?authorityCatalog:catalog,i<heavyCount?heavyClass:null);
                if(sprite==null){current.Ships.RemoveRange(first,current.Ships.Count-first);return false;}
                var organization=!authority?Organization.None:heavyClass=="battleship"?Organization.Navy:Organization.ComSec;
                var n=CreateEventShip(current,sprite,faction,organization);
                bool placed=false;
                for(int attempt=0;attempt<48;attempt++)
                {
                    Vector3 outward=Quaternion.AngleAxis(bearing+i*21f+attempt*15f,Vector3.up)*Vector3.forward;
                    float radius=current.Site!=null?400f+attempt/24*150f:current.Transport!=null?260f:160f+attempt/24*120f;
                    if(PlaceEventShip(current,n,center+outward*radius,current.Anchor,observer)){placed=true;break;}
                }
                if(!placed){current.Ships.RemoveRange(first,current.Ships.Count-first);return false;}
            }
            return true;
        }

        private Npc CreateEventShip(WorldEvent current,Sprite sprite,Npc.Allegiance faction,Organization organization)
        {
            var home=current.System>=0?galaxy.Stars[current.System]:galaxy.Stars[0];
            var n=new Npc{Home=home,Sprite=sprite,Definition=ShipDefinition.Resolve(ShipCatalogue.IdOf(sprite)),
                Affiliation=faction,Authority=organization,RaidStation=current.Site,EventParticipant=true,
                EventScriptedCombat=current.Kind==WorldEventKind.FleetBattle||current.Kind==WorldEventKind.TransportPiracy,
                Outfit=faction==Npc.Allegiance.Pirate?current.Outfit:GalaxyChunkPrototype.PirateOutfit.None,
                EventOutlaw=faction==Npc.Allegiance.Pirate||faction==Npc.Allegiance.Bandit,EventSystem=current.System,
                EventAnchor=current.Anchor,Duty=Assignment.Guard,State=State.Holding};
            n.InitializeProfile(faction==Npc.Allegiance.Civilian?ReactorProfile.CivilianIdle:ReactorProfile.MilitaryIdle);
            return n;
        }

        private bool PlaceEventShip(WorldEvent current,Npc n,Vector3 p,Vector3 target,Vector3 observer)
        {
            if(SystemAt(p)!=current.System||!Clear(p,p,n)||(p-observer).sqrMagnitude<300f*300f||
                ships.Exists(other=>!other.Retired&&(other.Position-p).sqrMagnitude<80f*80f)||
                current.Ships.Exists(other=>(other.Position-p).sqrMagnitude<80f*80f))return false;
            n.Position=n.PreviousPosition=n.A=p;n.B=target;n.FlightHeading=(target-p).normalized;
            current.Ships.Add(n);
            return true;
        }

        private static bool NearRaidSite(WorldEvent current,Vector3 position)=>
            (position-current.Site.Position).sqrMagnitude<=RaidSiteRadius*RaidSiteRadius;

        private void SelectEventOpponent(WorldEvent current,Npc n,Vector3 observer)
        {
            float rangeSquared=n.Definition.sensorRange*n.Definition.sensorRange;
            float playerDistance=(n.Position-observer).sqrMagnitude;
            if(!CombatTargetAvailable||playerDistance>rangeSquared||SystemAt(observer)!=current.System||
                PlayerCloaked&&playerDistance>CloakDecloakRadius*CloakDecloakRadius||
                current.Site!=null&&!n.ProvokedByPlayer&&!NearRaidSite(current,observer))n.RaidRetaliates=false;
            else if(n.ProvokedByPlayer)n.RaidRetaliates=true;
            Npc target=null;
            int bestPriority=int.MaxValue;
            float bestDistance=rangeSquared;
            var candidates=current.Kind==WorldEventKind.FleetBattle?current.Ships:ships;
            foreach(var other in candidates)
            {
                if(other==n||other.TestEnemy||other.Relativistic||other.HailRestrained||!ContactAvailable(other))continue;
                int priority;
                if(current.Kind==WorldEventKind.FleetBattle)
                {
                    if(other.EventOutlaw==n.EventOutlaw||!FightingWorldEvent(other))continue;
                    priority=0;
                }
                else
                {
                    if(other.EventOutlaw)continue;
                    priority=other.Authority!=Organization.None?0:other.Affiliation==Npc.Allegiance.Civilian?1:2;
                }
                float distance=(other.Position-n.Position).sqrMagnitude;
                bool fleetBattle=current.Kind==WorldEventKind.FleetBattle;
                if(priority==2||priority>bestPriority||priority==bestPriority&&distance>=bestDistance||
                    !fleetBattle&&(distance>rangeSquared||SystemAt(other.Position)!=current.System||
                    current.Site!=null&&!NearRaidSite(current,other.Position)&&!AttackingRaid(current,n,other)))continue;
                target=other;bestPriority=priority;bestDistance=distance;
            }
            // A player who attacked ranks with UniCom: ahead of civilians, nearest first.
            // No NPC opponent means the raider fights the player.
            if(current.Site!=null&&n.RaidRetaliates&&(bestPriority>0||playerDistance<bestDistance))target=null;
            if(n.ProvokedByPlayer&&n.RaidRetaliates&&playerDistance<bestDistance)target=null;
            SetEventOpponent(n,target);
        }

        private static bool AttackingRaid(WorldEvent current,Npc raider,Npc other)=>
            other.Authority!=Organization.None&&other.CombatOpponent!=null&&current.Ships.Contains(other.CombatOpponent)&&
            (other.Position-raider.Position).sqrMagnitude<=RaidDefenceRange*RaidDefenceRange;

        // With nobody to fight, a raider holds its own bearing around the site.
        private void HoldRaidPosition(Npc n,float dt,GalaxyChunkPrototype.Body site)
        {
            Vector3 bearing=Quaternion.AngleAxis(n.Id*137.5f,Vector3.up)*Vector3.forward;
            float padding=Mathf.Max(5f,n.Definition.visualLength*.5f);
            float closest=GalaxyChunkPrototype.ObstacleSurfaceDistance(site,bearing,padding)+30f;
            float radius=Mathf.Max(closest,Mathf.Min(PreferredCombatDistance(n),RaidSiteRadius*.8f));
            Vector3 post=site.Position+bearing*radius;
            post.y=n.Position.y;
            Vector3 offset=post-n.Position;
            float distance=offset.magnitude;
            if(distance>8f)
            {
                if(!Clear(n.Position,post,n))offset=CombatDetour(n,post)-n.Position;
                offset.y=0f;
                Vector3 course=offset.normalized;
                float cruise=n.Definition.maxSpeed*n.PropulsionFactor;
                float brake=Mathf.Max(1f,n.Definition.brakingThrust/n.Definition.CurrentMass*n.PropulsionFactor);
                float speed=Mathf.Min(cruise,Mathf.Sqrt(2f*brake*distance));
                n.CombatHeading=course;
                CombatMove(n,course*speed*Mathf.Clamp01(Vector3.Dot(n.FlightHeading,course)),dt);
                return;
            }
            Vector3 toSite=site.Position-n.Position;
            toSite.y=0f;
            n.CombatHeading=ChooseCombatHeading(n,toSite.normalized,toSite.magnitude);
            CombatMove(n,Vector3.zero,dt);
        }

        private static void SetEventOpponent(Npc n,Npc target)
        {
            if(n.CombatOpponent!=target)n.DecisionAt=0;
            n.CombatOpponent=target;
        }
    }
}
