using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Hailing ships and stations: surrender demands, takings and rumours.
    public sealed partial class SpaceMovementPrototype
    {
        // Hail changes only the selected object's six action cells.
        private const float HailRange=500f;
        private WorldTraffic.Npc hailNpc;
        private GalaxyChunkPrototype.Body hailStation;
        private readonly HashSet<WorldTraffic.Npc> hailedRumourShips=new HashSet<WorldTraffic.Npc>();
        private readonly HashSet<GalaxyChunkPrototype.Body> hailedRumourStations=new HashSet<GalaxyChunkPrototype.Body>();
        private readonly HashSet<string> hailedRumourKeys=new HashSet<string>();
        private bool CanHailNpc(WorldTraffic.Npc n)=>ship!=null&&!IsDocked&&!playerWrecked&&!jumpTransitActive&&!relativisticDriveEngaged&&WorldTraffic.ContactAvailable(n)&&!n.HailAbandoned&&!n.Relativistic&&Vector3.Distance(ship.position,NpcPosition(n))<=HailRange;
        private bool CanHailStation(GalaxyChunkPrototype.Body b)=>b!=null&&b.Kind==GalaxyChunkPrototype.BodyKind.Station&&ship!=null&&!IsDocked&&!playerWrecked&&!jumpTransitActive&&!relativisticDriveEngaged&&Vector3.Distance(ship.position,b.Position)<=HailRange;
        private void OpenHail(WorldTraffic.Npc n,GalaxyChunkPrototype.Body b)
        {
            if(b!=null && b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven && !StationDockPermitted(b))
            {
                CloseHail();
                Log(ShipLog.Category.Communications,b.Name+": Go away.");
                return;
            }
            hailNpc=n;hailStation=b;
            string name=n!=null?n.Definition.displayName:b.Name;
            // An encounter may answer for the ship, or refuse the hail altogether.
            if(n!=null&&worldTraffic!=null)
            {
                var reply=worldTraffic.NoticeEncounterHail(n);
                if(reply==HailReply.Refused)
                {
                    CloseHail();
                    return;
                }
                if(reply==HailReply.Answered)
                {
                    NotifyMissionsHailed(n,b);
                    return;
                }
            }
            Log(ShipLog.Category.Communications,name+": We read you. Go ahead.");
            NotifyMissionsHailed(n,b);
        }
        private void CloseHail(){hailNpc=null;hailStation=null;}
        private bool HailAction(Rect p,int slot,string label)
        {
            Rect r=TargetActionRect(p,slot);
            DrawReadoutInset(r);
            var style=new GUIStyle(GUI.skin.button){fontSize=10,wordWrap=true,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(2,2,2,2)};
            bool clicked=GUI.Button(r,label,style);
            QueueHudTooltip(r,label.Replace("\n"," "));
            return clicked;
        }
        private bool DrawHailActions(Rect p)
        {
            if(hailNpc==null&&hailStation==null)return false;
            if(hailNpc!=null&&hailNpc.HailCompliant)
            {
                var n=hailNpc;
                if(HailAction(p,0,"Transfer\ncredits"))TakeHailCredits(n);
                if(HailAction(p,1,"Transfer\ncargo"))TakeHailCargo(n);
                if(n.HailPoweredDown||HijackOf(n)!=null)DrawReadoutInset(TargetActionRect(p,2));
                else if(HailAction(p,2,"Power\ndown")){if(worldTraffic.PowerDownSurrendered(n))Log(ShipLog.Category.Communications,n.Definition.displayName+": Systems powered down.");}
                if(n.CombatHull<n.Definition.hull*.15f&&!n.HailAbandonAttempted&&HijackOf(n)==null)
                {
                    if(HailAction(p,3,"Abandon\nship"))
                    {
                        bool accepted=worldTraffic.TryAbandonSurrendered(n);
                        Log(ShipLog.Category.Communications,n.Definition.displayName+(accepted?": We are abandoning ship.":": We will not abandon our vessel."));
                        if(accepted)
                        {
                            if(n.Authority==WorldTraffic.Organization.None&&worldTraffic.ReportPlayerHijacking(n,ship.position,out var witness))
                                Log(ShipLog.Category.Warning,WorldTraffic.ReporterName(witness)+" reported a hijacking. Wanted status updated.");
                            CloseHail();
                        }
                    }
                }
                else DrawReadoutInset(TargetActionRect(p,3));
                if(HailAction(p,4,"Release")){worldTraffic.ReleaseSurrendered(n);Log(ShipLog.Category.Communications,n.Definition.displayName+": Resuming operations.");CloseHail();}
                if(HailAction(p,5,"Back"))CloseHail();
                return true;
            }
            if(HailAction(p,0,"Ask about\nrumours"))RequestHailRumour();
            int firstEmpty=1;
            if(hailNpc!=null&&!hailNpc.HailAbandoned){if(HailAction(p,1,"Demand\nsurrender"))RequestSurrender(hailNpc);firstEmpty=2;}
            firstEmpty=DrawEncounterHailOptions(p,hailNpc,firstEmpty);
            if(hailStation!=null){
                var station=hailStation;
                if(HailAction(p,1,"Request\ndocking")){CloseHail();RequestObjectInteraction(station);return true;}
                firstEmpty=2;
            }
            for(int i=firstEmpty;i<5;i++)DrawReadoutInset(TargetActionRect(p,i));
            if(HailAction(p,5,"Back"))CloseHail();
            return true;
        }
        private void RequestSurrender(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||worldTraffic==null||playerDurability==null)return;
            InitCombatNpc(n);
            if(worldTraffic.EncounterAnswersSurrender(n))
            {
                // Not marked engaged: automatic turrets must not fire on the player's behalf.
                if(worldTraffic.ReportPlayerAssault(n,ship.position,out var seen,false))
                    Log(ShipLog.Category.Warning,WorldTraffic.ReporterName(seen)+" reported a hold-up. Wanted status applied.");
                return;
            }
            var response=worldTraffic.DemandSurrender(n,ship.position,activeShipDefinition,playerDurability.Hull,playerDurability.Shields,systemPower[4],systemPower[0]);
            string name=n.Definition.displayName;
            if(response==WorldTraffic.SurrenderResponse.Wait){Log(ShipLog.Category.Communications,name+": Our answer has not changed.");return;}
            if(response==WorldTraffic.SurrenderResponse.Unavailable)return;
            if(worldTraffic.ReportPlayerAssault(n,ship.position,out var witness,false))
                Log(ShipLog.Category.Warning,WorldTraffic.ReporterName(witness)+" reported a hold-up. Wanted status applied.");
            switch(response)
            {
                case WorldTraffic.SurrenderResponse.Surrender:engagedNpcs.Remove(n);Log(ShipLog.Category.Communications,name+": We surrender. Awaiting instructions.");break;
                case WorldTraffic.SurrenderResponse.Flee:Log(ShipLog.Category.Communications,name+": Negative. Attempting to escape.");break;
                case WorldTraffic.SurrenderResponse.Resist:engagedNpcs.Add(n);Log(ShipLog.Category.Communications,name+": Stand down or we will open fire.");break;
                default:Log(ShipLog.Category.Communications,name+": We are not concerned by your threats.");break;
            }
        }
        private void TakeHailCredits(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||!n.HailCompliant)return;
            long amount=System.Math.Min(worldTraffic.SurrenderedCredits(n),long.MaxValue-playerCredits);
            if(amount<=0){Log(ShipLog.Category.Communications,n.Definition.displayName+": No further credits available.");return;}
            n.HailCredits-=amount;playerCredits+=amount;earnings.Record(EarningsKind.Surrenders,amount);
            Log(ShipLog.Category.Commerce,"Received "+amount.ToString("N0")+" ₵ from "+n.Definition.displayName+".");
        }
        private void TakeHailCargo(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||!n.HailCompliant||TakeHijackedShipment(n))return;
            int free=Mathf.Max(0,PlayerCargoCapacity-PlayerCargoUsed),total=0;
            for(int i=0;i<CommodityMarket.Names.Length&&free>0;i++)
            {
                var commodity=(WorldTraffic.Commodity)i;
                int held=playerCargo.Quantity(commodity);
                int taken=n.Cargo.Remove(commodity,free);
                if(taken<=0)continue;
                worldTraffic.CargoTaken(n,commodity,taken);
                playerAverageCosts[i]=playerAverageCosts[i]*held/(held+taken);
                if(n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)playerCargo.Add(commodity,taken);
                else playerCargo.AddStolen(commodity,taken,worldTraffic.SystemAt(n.Position),marketTime);
                free-=taken;total+=taken;
                Log(ShipLog.Category.Commerce,"Received "+taken+" "+CommodityMarket.Names[i]+" from "+n.Definition.displayName+".");
            }
            if(total==0)Log(ShipLog.Category.Communications,n.Definition.displayName+(free==0?": Your cargo hold is full.":": No cargo remains."));
        }
        private void RequestHailRumour()
        {
            if(hailNpc==null&&hailStation==null)return;
            hailedRumourShips.RemoveWhere(n=>n.Retired);
            string source=hailNpc!=null?hailNpc.Definition.displayName:hailStation.Name;
            bool first=hailNpc!=null?hailedRumourShips.Add(hailNpc):hailedRumourStations.Add(hailStation);
            if(!first){Log(ShipLog.Category.Communications,source+": I've told you all I know.");return;}
            if(UnityEngine.Random.value>=.4f){Log(ShipLog.Category.Communications,source+": I haven't heard anything interesting.");return;}
            var leads=RumourLeads(hailNpc!=null?NpcPosition(hailNpc):hailStation.Position);
            var lead=leads.Find(l=>!hailedRumourKeys.Contains(l.Key));
            if(lead==null){Log(ShipLog.Category.Communications,source+": I haven't heard anything interesting.");return;}
            hailedRumourKeys.Add(lead.Key);knownSystems.Add(lead.System);
            Log(ShipLog.Category.Communications,source+": "+lead.Message);
            Log(ShipLog.Category.Intelligence,"Rumour ("+source+"): "+lead.Message);
        }
    }
}
