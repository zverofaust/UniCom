using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // The Job Board (station Contacts) and the Missions tab beside Log and Starmap.
    public sealed partial class SpaceMovementPrototype
    {
        private const float MissionLineHeight=18f;
        private const float TurnInSectionHeight=130f;
        private const float PayTitleHeight=28f;
        private const float PayBlockHeight=70f;
        private const float ProcurementPayHeight=42f;
        private const float AbandonButtonHeight=24f;
        private static readonly Color TurnInColor=new Color(1f,.82f,.2f);
        private Vector2 jobBoardScroll;
        private Vector2 turnInScroll;
        private Vector2 missionScroll;

        // One line of a mission card. A station line is clickable and selects it.
        private struct MissionLine
        {
            internal string Text;
            internal Color Color;
            internal bool Bold;
            internal GalaxyChunkPrototype.Body Station;
            // An offer's destination: clicking it also previews the route.
            internal bool PreviewsRoute;
        }

        private static readonly Color MissionTextColor=new Color(.82f,.86f,.9f);
        private static readonly Color MissionGoodColor=new Color(.40f,.90f,.55f);
        private static readonly Color MissionBadColor=new Color(1f,.45f,.45f);
        private static readonly Color MissionLinkColor=new Color(.35f,.8f,1f);

        private static MissionLine Line(string text,Color? color=null,bool bold=false)=>
            new MissionLine{Text=text,Color=color??MissionTextColor,Bold=bold};

        private static string MissionTime(double seconds)
        {
            int total=Mathf.CeilToInt((float)seconds);
            return (total/60).ToString("00")+":"+(total%60).ToString("00");
        }

        private MissionLine StationLine(string label,MissionSite site)
        {
            GalaxyChunkPrototype.Body station=SiteBody(site);
            string system=station==null?"":" ("+galaxy.Stars[station.SystemIndex].Name+")";
            MissionLine line=Line(label+": "+site.Name+system);
            line.Station=station;
            return line;
        }

        private MissionLine OfferDestinationLine(string label,MissionSite site)
        {
            MissionLine line=StationLine(label,site);
            line.PreviewsRoute=true;
            return line;
        }

        private static GUIStyle MissionStyle(MissionLine line)
        {
            var style=new GUIStyle(GUI.skin.label){fontSize=11,wordWrap=true,richText=false,padding=new RectOffset(0,0,0,0)};
            if(line.Bold||line.Station!=null)style.fontStyle=FontStyle.Bold;
            style.normal.textColor=line.Station==null?line.Color:MissionLinkColor;
            // Only station links react to the mouse; the rest of the text stays still (#72).
            return line.Station==null?StillText(style):style;
        }

        private static float MissionLinesHeight(List<MissionLine> lines,float width)
        {
            float height=0;
            foreach(MissionLine line in lines)
                height+=Mathf.Max(MissionLineHeight,MissionStyle(line).CalcHeight(new GUIContent(line.Text),width)+3);
            return height;
        }

        private void DrawMissionLines(List<MissionLine> lines,float x,float y,float width)
        {
            foreach(MissionLine line in lines)
            {
                GUIStyle style=MissionStyle(line);
                float height=Mathf.Max(MissionLineHeight,style.CalcHeight(new GUIContent(line.Text),width)+3);
                var rect=new Rect(x,y,width,height);
                if(line.Station==null)GUI.Label(rect,line.Text,style);
                else
                {
                    if(DestinationSelected(line.Station))style.normal.textColor=Color.white;
                    if(GUI.Button(rect,new GUIContent(line.Text,"Select "+line.Station.Name),style))
                    {
                        SelectInfoStation(line.Station,!line.PreviewsRoute);
                        if(line.PreviewsRoute)OpenRoutePreview(line.Station);
                    }
                }
                y+=height;
            }
        }

        private List<MissionLine> OfferLines(Mission offer)=>
            offer is FreightMission freight?FreightOfferLines(freight):
            offer is ProcurementMission procurement?ProcurementOfferLines(procurement):PirateOfferLines(offer);

        private List<MissionLine> PirateOfferLines(Mission offer)
        {
            var lines=new List<MissionLine>{Line(offer.TypeName.ToUpperInvariant(),null,true)};
            if(offer is RequisitionMission requisition)
            {
                lines.Add(Line("Bring "+requisition.Volume.ToString("N0")+" m³ of "+CommodityMarket.Names[(int)requisition.Commodity]+" (bought with your own credits)"));
                lines.Add(OfferDestinationLine("Deliver to",offer.Destination));
            }
            else if(offer is SmugglingMission smuggling)
            {
                lines.Add(Line("Contraband Package: "+smuggling.Volume.ToString("N0")+" m³. A ComSec or PACE scan that finds it is a crime."));
                lines.Add(OfferDestinationLine("Destination",offer.Destination));
            }
            else if(offer is HijackMission hijack)
            {
                lines.Add(Line("Take a "+PirateJobRules.ShipmentVolume+" m³ Shipment from a Mule and bring it back here."));
                lines.Add(OfferDestinationLine("Mule leaves",hijack.From));
                lines.Add(OfferDestinationLine("Mule is bound for",hijack.To));
                lines.Add(Line("The Mule's journey takes about "+MissionTime(offer.TimeLimit)));
                AddRequirementLines(lines,offer);
                return lines;
            }
            lines.Add(Line("Time limit: "+MissionTime(offer.TimeLimit)));
            AddRequirementLines(lines,offer);
            return lines;
        }

        private List<MissionLine> ProcurementOfferLines(ProcurementMission offer)
        {
            var lines=new List<MissionLine>
            {
                Line(offer.TypeName.ToUpperInvariant(),null,true),
                Line("Bring "+offer.Volume.ToString("N0")+" m³ of "+CommodityMarket.Names[(int)offer.Commodity]+" (bought with your own credits)"),
                Line(offer.Destination.Name+": "+offer.Need),
                OfferDestinationLine("Deliver to",offer.Destination),
                Line("Time limit: "+MissionTime(offer.TimeLimit))
            };
            AddRequirementLines(lines,offer);
            return lines;
        }

        private void AddRequirementLines(List<MissionLine> lines,Mission offer)
        {
            foreach(MissionRequirement requirement in offer.Requirements)
            {
                RequirementCheck check=requirement.Check(this);
                lines.Add(Line("Requires: "+check.Description+(check.Met?"":" - "+check.Shortfall),check.Met?MissionGoodColor:MissionBadColor));
            }
        }

        private List<MissionLine> FreightOfferLines(FreightMission offer)
        {
            var lines=new List<MissionLine>
            {
                Line(offer.TypeName.ToUpperInvariant(),offer.Express?TurnInColor:(Color?)null,true),
                Line(offer.Goods.HasValue
                    ?"Cargo Shipment: "+offer.Volume.ToString("N0")+" m³ of "+CommodityMarket.Names[(int)offer.Goods.Value]+" (taken from "+offer.Issuer.Name+" on acceptance)"
                    :"Cargo Shipment: "+offer.Volume.ToString("N0")+" m³ (supplied on acceptance)"),
                OfferDestinationLine("Destination",offer.Destination),
                Line("Time limit: "+MissionTime(offer.TimeLimit)+"     Estimated trip: "+MissionTime(offer.RouteSeconds))
            };
            AddRequirementLines(lines,offer);
            lines.Add(Line(offer.PayBreakdown.PaidDistance>0
                ?"Travel Pay applicable (after "+FreightRules.FreeTravelDistance.ToString("N0")+"SU)"
                :"Travel Pay not applicable."));
            return lines;
        }

        private static float OfferPayHeight(Mission offer)=>offer is FreightMission?PayBlockHeight:ProcurementPayHeight;

        private void DrawOfferPay(Mission offer,Rect area)
        {
            if(offer is FreightMission freight){DrawPayBreakdown(freight,area);return;}
            var style=new GUIStyle(GUI.skin.label){fontSize=11,padding=new RectOffset(0,0,0,0)};
            style.normal.textColor=MissionTextColor;
            StillText(style);
            string rate=offer is ProcurementMission procurement?PerUnit(procurement.Volume,offer.Payout):
                offer is RequisitionMission requisition?PerUnit(requisition.Volume,offer.Payout)+" (standard price +25%)":
                offer is HijackMission?"Fixed fee":"Three times freight pay";
            GUI.Label(new Rect(area.x,area.y,area.width,18),rate,style);
            var total=new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold,padding=new RectOffset(0,0,0,0)};
            StillText(total);
            GUI.Label(new Rect(area.x,area.y+19,area.width,20),"TOTAL PAY: "+offer.Payout.ToString("N0")+" ₵",total);
        }

        private static string PerUnit(int volume,long payout)=>
            volume.ToString("N0")+" m³ @ "+(payout/System.Math.Max(1,volume)).ToString("N0")+" ₵";

        // The whole pay formula, in columns across the bottom of an offer.
        private static void DrawPayBreakdown(FreightMission offer,Rect area)
        {
            FreightPay pay=offer.PayBreakdown;
            var titles=new List<string>
            {
                "Base Pay: "+offer.Volume.ToString("N0")+" m³ @ "+(offer.RateTenths/10f).ToString("0.#")+" ₵",
                pay.PaidDistance>0
                    ?"Travel Pay: "+pay.PaidDistance.ToString("N0")+" SU @ "+FreightRules.TravelRate.ToString("0.###")+" ₵"
                    :"Travel Pay: N/A",
                "Hazard Pay: Authority "+offer.DestinationAuthority+" ("+(pay.HazardFraction*100).ToString("0.#")+"%)"
            };
            var amounts=new List<long>{pay.Base,pay.Travel,pay.Hazard};
            if(offer.Express)
            {
                titles.Add("Express Premium (10%)");
                amounts.Add(pay.Express);
            }
            var title=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=true,alignment=TextAnchor.LowerCenter,padding=new RectOffset(0,0,0,0)};
            title.normal.textColor=MissionTextColor;
            StillText(title);
            var amount=new GUIStyle(title){fontSize=12,alignment=TextAnchor.MiddleCenter};
            float column=area.width/titles.Count;
            for(int i=0;i<titles.Count;i++)
            {
                float x=area.x+i*column;
                GUI.Label(new Rect(x+2,area.y,column-4,PayTitleHeight),titles[i],title);
                // Column 1 is Travel Pay.
                string capNote=i==1&&pay.TravelCapped?" (capped)":"";
                GUI.Label(new Rect(x+2,area.y+PayTitleHeight,column-4,18),amounts[i].ToString("N0")+" ₵"+capNote,amount);
            }
            var total=new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold,padding=new RectOffset(0,0,0,0)};
            StillText(total);
            GUI.Label(new Rect(area.x,area.y+PayTitleHeight+20,area.width,20),"TOTAL PAY: "+pay.Total.ToString("N0")+" ₵",total);
        }

        // Offers on top. Deliveries due at this station get their own section underneath.
        private void DrawJobBoard(Rect area)
        {
            area=DrawTurnIns(area,false);
            DrawJobOffers(area);
        }

        // The Illicit Job Board of any station: pirate jobs are posted only at Havens and Freeports.
        private void DrawIllicitJobBoard(Rect area)
        {
            area=DrawTurnIns(area,true);
            JobBoard board=CurrentPirateBoard();
            if(board==null)GUI.Label(area,"No contracts are posted here.");
            else DrawOfferList(board,area);
        }

        // Deliveries due here, along the bottom. Returns the space left above them.
        private Rect DrawTurnIns(Rect area,bool illicit)
        {
            List<Mission> turnIns=missionLog.TurnInsAt(SiteFor(dockedStation)).FindAll(m=>m.Illicit==illicit);
            if(turnIns.Count>0)
            {
                float height=Mathf.Min(TurnInSectionHeight,area.height*.5f);
                var section=new Rect(area.x,area.yMax-height,area.width,height);
                DrawRadarLine(new Rect(area.x,section.y-6,area.width,2),TurnInColor);
                DrawTurnInSection(section,turnIns);
                area.height-=height+10;
            }
            return area;
        }

        // The Commonwealth Sanction (#91): listed first, like a job, but only at Unity Stardock from Standing 8,
        // and gone once bought. Returns the space left below it.
        private Rect DrawSanctionOffer(Rect area)
        {
            if(!SanctionOffered)return area;
            float height=Mathf.Min(140f,area.height*.7f);
            var card=new Rect(area.x,area.y,area.width,height);
            GUI.Box(card,GUIContent.none);
            GUI.Label(new Rect(card.x+10,card.y+4,card.width-20,22),"COMMONWEALTH SANCTION",new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold});
            GUI.Label(new Rect(card.x+10,card.y+26,card.width-20,50),
                "A special Commission from the Commonwealth, offered once to pilots of your Standing. Buying the Sanction is permanent and unlocks the Spartan, Vanguard, Dreadnought and Cerberus warships at Unity Stardock. Price: "+SanctionPrice.ToString("N0")+" ₵.",
                new GUIStyle(GUI.skin.label){wordWrap=true});
            DrawPaymentSourceSelector(new Rect(card.x+10,card.y+80,card.width-20,22));
            bool old=GUI.enabled;
            bool affordable=AvailablePurchaseCredits>=SanctionPrice;
            GUI.enabled=old&&affordable;
            if(GUI.Button(new Rect(card.x+10,card.y+106,170,28),"PURCHASE SANCTION")&&TrySpendCredits(SanctionPrice,EarningsKind.Ships))
            {
                commonwealthSanction=true;
                Log(ShipLog.Category.Commerce,"Commonwealth Sanction purchased for "+SanctionPrice.ToString("N0")+" ₵. The Spartan, Vanguard, Dreadnought and Cerberus are now open to you at Unity Stardock.");
            }
            GUI.enabled=old;
            if(!affordable)GUI.Label(new Rect(card.x+188,card.y+108,card.width-198,22),PaymentSource(SanctionPrice));
            area.y+=height+6;area.height-=height+6;
            return area;
        }

        private void DrawJobOffers(Rect area)
        {
            area=DrawSanctionOffer(area);
            JobBoard board=CurrentJobBoard();
            if(board==null)
            {
                GUI.Label(area,"No lawful work is posted here.");
                return;
            }
            DrawOfferList(board,area);
        }

        private void DrawOfferList(JobBoard board,Rect area)
        {
            double refresh=board.ExpiresAt-marketTime;
            GUI.Label(new Rect(area.x,area.y,area.width,20),"Cargo: "+PlayerCargoUsed+" / "+PlayerCargoCapacity+" m³");
            var view=new Rect(area.x,area.y+22,area.width,Mathf.Max(24,area.height-22));
            DrawReadoutInset(view);
            if(board.Offers.Count==0)
            {
                GUI.Label(new Rect(view.x+8,view.y+6,view.width-16,22),"No jobs are posted at the moment. Check again in "+MissionTime(refresh)+".");
                return;
            }
            // A small red timer on each offer: the board is rolled again when it runs out.
            var expiryStyle=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.UpperRight,padding=new RectOffset(0,0,0,0)};
            expiryStyle.normal.textColor=new Color(.95f,.25f,.25f);
            StillText(expiryStyle);
            const float buttonWidth=84f;
            float width=Mathf.Max(1,view.width-24);
            float textWidth=Mathf.Max(1,width-buttonWidth-20);
            var cards=new List<List<MissionLine>>();
            float total=0;
            foreach(Mission offer in board.Offers)
            {
                List<MissionLine> lines=OfferLines(offer);
                cards.Add(lines);
                total+=MissionLinesHeight(lines,textWidth)+OfferPayHeight(offer)+14;
            }
            Mission accepted=null;
            jobBoardScroll=GUI.BeginScrollView(view,jobBoardScroll,new Rect(0,0,width,Mathf.Max(total,view.height)));
            float y=4;
            for(int i=0;i<cards.Count;i++)
            {
                Mission offer=board.Offers[i];
                float textHeight=MissionLinesHeight(cards[i],textWidth);
                float payHeight=OfferPayHeight(offer);
                float height=textHeight+payHeight+10;
                GUI.Box(new Rect(4,y,width-4,height),GUIContent.none);
                DrawMissionLines(cards[i],12,y+5,textWidth);
                DrawOfferPay(offer,new Rect(12,y+7+textHeight,width-20,payHeight));
                GUI.Label(new Rect(width-buttonWidth-8,y+3,buttonWidth,12),"EXPIRES "+MissionTime(refresh),expiryStyle);
                bool old=GUI.enabled;
                GUI.enabled=old&&missionLog.CanAccept(offer,this);
                if(GUI.Button(new Rect(width-buttonWidth-8,y+(textHeight-30)*.5f+9,buttonWidth,30),"Accept"))accepted=offer;
                GUI.enabled=old;
                y+=height+4;
            }
            GUI.EndScrollView();
            // Taken after drawing, so the list does not change part way through.
            if(accepted!=null)AcceptJob(board,accepted);
        }

        private List<MissionLine> TurnInLines(Mission mission)
        {
            var lines=new List<MissionLine>();
            if(mission is FreightMission freight)
                lines.Add(Line("Cargo Shipment: "+freight.Volume.ToString("N0")+" m³"));
            if(mission is ProcurementMission procurement)
                lines.Add(Line("Goods: "+procurement.Volume.ToString("N0")+" m³ of "+CommodityMarket.Names[(int)procurement.Commodity]));
            if(mission is RequisitionMission requisition)
                lines.Add(Line("Goods: "+requisition.Volume.ToString("N0")+" m³ of "+CommodityMarket.Names[(int)requisition.Commodity]));
            if(mission is SmugglingMission smuggling)
                lines.Add(Line("Contraband Package: "+smuggling.Volume.ToString("N0")+" m³"));
            if(mission is HijackMission)
                lines.Add(Line("Shipment: "+PirateJobRules.ShipmentVolume+" m³"));
            lines.Add(Line("Time limit: "+MissionTime(mission.TimeLimit)));
            lines.Add(StationLine("Origin",mission.Issuer));
            lines.Add(Line(mission.TurnInStatus(this),mission.ReadyToTurnIn(this)?MissionGoodColor:MissionBadColor));
            return lines;
        }

        private void DrawTurnInSection(Rect section,List<Mission> turnIns)
        {
            DrawReadoutInset(section);
            float width=Mathf.Max(1,section.width-(turnIns.Count>1?22:4));
            float buttonSize=Mathf.Min(width*.2f,section.height-18);
            float textWidth=Mathf.Max(1,width-buttonSize-30);
            var cards=new List<List<MissionLine>>();
            float total=0;
            foreach(Mission mission in turnIns)
            {
                List<MissionLine> lines=TurnInLines(mission);
                cards.Add(lines);
                total+=Mathf.Max(buttonSize+12,MissionLinesHeight(lines,textWidth)+34)+4;
            }
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=13,padding=new RectOffset(0,0,0,0)};
            StillText(heading);
            var title=new GUIStyle(heading){normal={textColor=TurnInColor}};
            StillText(title);
            var action=new GUIStyle(GUI.skin.button){fontStyle=FontStyle.Bold,fontSize=16,wordWrap=true};
            Mission delivered=null;
            turnInScroll=GUI.BeginScrollView(section,turnInScroll,new Rect(0,0,width,Mathf.Max(total,section.height-4)));
            float y=2;
            for(int i=0;i<cards.Count;i++)
            {
                Mission mission=turnIns[i];
                float height=Mathf.Max(buttonSize+12,MissionLinesHeight(cards[i],textWidth)+34);
                if(i>0)DrawRadarLine(new Rect(8,y-3,width-16,1),new Color(.3f,.36f,.42f));
                const string label="CURRENT MISSION:";
                float labelWidth=title.CalcSize(new GUIContent(label)).x;
                GUI.Label(new Rect(10,y+6,labelWidth,20),label,title);
                GUI.Label(new Rect(16+labelWidth,y+6,Mathf.Max(1,textWidth-labelWidth-6),20),mission.TypeName.ToUpperInvariant(),heading);
                DrawMissionLines(cards[i],10,y+28,textWidth);
                bool old=GUI.enabled;
                GUI.enabled=old&&mission.ReadyToTurnIn(this);
                if(GUI.Button(new Rect(width-buttonSize-8,y+(height-buttonSize)*.5f,buttonSize,buttonSize),"DELIVER\nCARGO",action))delivered=mission;
                GUI.enabled=old;
                y+=height+4;
            }
            GUI.EndScrollView();
            if(delivered!=null)TurnInMission(delivered);
        }
        private List<MissionLine> AcceptedLines(Mission mission)
        {
            bool active=mission.Status==MissionStatus.Active;
            Color statusColor=active?MissionTextColor:mission.Status==MissionStatus.Completed?MissionGoodColor:MissionBadColor;
            var lines=new List<MissionLine>
            {
                Line(mission.TypeName.ToUpperInvariant()+" - "+mission.Status,statusColor,true),
                Line(mission.Objective),
                StationLine("Destination",mission.Destination)
            };
            if(active&&mission is HijackMission hijack&&hijack.Hunting)
            {
                lines.Add(StationLine("Mule left",hijack.From));
                lines.Add(StationLine("Mule is bound for",hijack.To));
            }
            if(active)
            {
                lines.Add(Line(mission.Progress(this)));
                lines.Add(Line("Time remaining: "+MissionTime(mission.TimeRemaining(marketTime))+" of "+MissionTime(mission.TimeLimit)));
            }
            else
            {
                lines.Add(Line(mission.Outcome,statusColor));
                lines.Add(Line("Time limit: "+MissionTime(mission.TimeLimit)));
            }
            // Other conditions (stock, need, goods already aboard) apply only to accepting, so they are not repeated.
            foreach(MissionRequirement requirement in mission.Requirements)
                if(requirement is CargoSpaceRequirement||requirement is CargoCapacityRequirement)
                    lines.Add(Line("Required to accept: "+requirement.Check(this).Description));
            lines.Add(Line("Payout: "+mission.Payout.ToString("N0")+" ₵"));
            return lines;
        }

        // Active missions first, most urgent at the top, then the latest finished ones.
        private List<Mission> ListedMissions()
        {
            var listed=new List<Mission>(missionLog.Missions);
            listed.Sort((a,b)=>
            {
                bool aActive=a.Status==MissionStatus.Active;
                bool bActive=b.Status==MissionStatus.Active;
                if(aActive!=bActive)return aActive?-1:1;
                return aActive?a.Deadline.CompareTo(b.Deadline):b.FinishedAt.CompareTo(a.FinishedAt);
            });
            return listed;
        }

        private void DrawMissionsPanel(Rect panel)
        {
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,GUIContent.none);
            var view=new Rect(panel.x+5,panel.y+5,panel.width-10,Mathf.Max(1,panel.height-10));
            DrawReadoutInset(view);
            List<Mission> listed=ListedMissions();
            if(listed.Count==0)
            {
                GUI.Label(new Rect(view.x+6,view.y+4,view.width-12,60),"No missions accepted. Jobs are posted on station Job Boards, under Contacts.",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11});
                return;
            }
            float width=Mathf.Max(1,view.width-20);
            float textWidth=Mathf.Max(1,width-12);
            var cards=new List<List<MissionLine>>();
            float total=0;
            foreach(Mission mission in listed)
            {
                List<MissionLine> lines=AcceptedLines(mission);
                cards.Add(lines);
                total+=MissionLinesHeight(lines,textWidth)+12;
                if(mission.Status==MissionStatus.Active)total+=AbandonButtonHeight+4;
            }
            Mission abandoned=null;
            missionScroll=GUI.BeginScrollView(view,missionScroll,new Rect(0,0,width,Mathf.Max(total,view.height)));
            float y=3;
            for(int i=0;i<cards.Count;i++)
            {
                Mission mission=listed[i];
                bool active=mission.Status==MissionStatus.Active;
                float textHeight=MissionLinesHeight(cards[i],textWidth);
                float height=textHeight+8+(active?AbandonButtonHeight+4:0);
                GUI.Box(new Rect(2,y,width-2,height),GUIContent.none);
                DrawMissionLines(cards[i],8,y+4,textWidth);
                if(active&&ConfirmButton(new Rect(8,y+6+textHeight,Mathf.Min(130,textWidth),AbandonButtonHeight),"abandon:"+mission.Id,"Abandon Job"))abandoned=mission;
                y+=height+4;
            }
            GUI.EndScrollView();
            if(abandoned!=null)AbandonMission(abandoned);
        }
    }
}
