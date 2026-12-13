using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Illicit activities at stations: robbery, theft, telematics hacking and the hacked traffic readout.
    public sealed partial class SpaceMovementPrototype
    {
        private const int IllicitStandingThresholdTenths=-200;
        private enum IllicitTab { RobStation, StealCommodities, HackTelematics, JobBoard, Whispers }
        private IllicitTab illicitTab;
        private int hackSessionFailures;
        private bool hackSessionAccess;
        private string hackSessionResult="";
        private const int HackFailureLimit=3;
        private sealed class IllicitStationRecord
        {
            public double RobReady,TheftReady,HackReady;
            public string RobResult="",TheftResult="";
        }
        private readonly Dictionary<GalaxyChunkPrototype.Body,IllicitStationRecord> illicitStationRecords=new Dictionary<GalaxyChunkPrototype.Body,IllicitStationRecord>();
        private const double IllicitCooldown=300;

        private IllicitStationRecord CurrentIllicitRecord()
        {
            if(!illicitStationRecords.TryGetValue(dockedStation,out var record))
            {
                record=new IllicitStationRecord();illicitStationRecords.Add(dockedStation,record);
            }
            return record;
        }
        private int IllicitColonyLevel=>dockedStation.Parent==null?0:Mathf.Clamp(dockedStation.Parent.ColonyLevel,0,5);
        private int IllicitAuthority=>Mathf.Clamp(galaxy.Stars[dockedStation.SystemIndex].UniComAuthority,0,10);
        private float IllicitExperience=>Mathf.Clamp01(-FederationStanding/10f);
        private bool IllicitAccess=>IsDocked&&!lifepodActive&&!GalaxyChunkPrototype.IsOutlawStation(dockedStation.StationType)&&federationStandingTenths<=IllicitStandingThresholdTenths;
        // The page itself also opens at Havens and Freeports, where nothing is robbed or hacked.
        private bool IllicitPageAccess=>IsDocked&&!lifepodActive&&federationStandingTenths<=IllicitStandingThresholdTenths;
        private static string IllicitTimeRemaining(double seconds)
        {
            int t=Mathf.Max(0,Mathf.CeilToInt((float)seconds));
            return (t/60).ToString("00")+":"+(t%60).ToString("00");
        }
        private void DrawIllicitActivities(Rect body,GUIStyle heading,GUIStyle paragraph)
        {
            string[] tabs={"Rob Station","Steal Commodities","Hack System\nTelematics","Job Board","Whispers"};
            // An outlaw station offers only the last two tabs.
            int first=GalaxyChunkPrototype.IsOutlawStation(dockedStation.StationType)?(int)IllicitTab.JobBoard:0;
            if((int)illicitTab<first)illicitTab=(IllicitTab)first;
            float tw=(body.width-16)/(tabs.Length-first);
            var tabStyle=new GUIStyle(GUI.skin.button){wordWrap=true,fontSize=11};
            for(int i=first;i<tabs.Length;i++)
                if(GUI.Toggle(new Rect(body.x+8+(i-first)*tw,body.y+8,tw-2,36),illicitTab==(IllicitTab)i,tabs[i],tabStyle))illicitTab=(IllicitTab)i;
            var area=new Rect(body.x+4,body.y+50,body.width-8,Mathf.Max(1,body.height-54));
            if(illicitTab==IllicitTab.HackTelematics){DrawHackTelematics(area,heading,paragraph);return;}
            if(illicitTab==IllicitTab.Whispers){DrawContactTopic(area,2);return;}
            float x=area.x+12,y=area.y+12,w=area.width-24;
            if(illicitTab==IllicitTab.JobBoard)
            {
                GUI.Label(new Rect(x,y,w,26),"Illicit Job Board",heading);
                GUI.Label(new Rect(x,y+34,w,75),"Smuggling, assassination and other illegal contracts will be listed here. No contracts available.",paragraph);
                return;
            }
            bool robbery=illicitTab==IllicitTab.RobStation;
            var record=CurrentIllicitRecord();
            GUI.Label(new Rect(x,y,w,26),robbery?"Rob Station":"Steal Commodities",heading);
            GUI.Label(new Rect(x,y+36,w,58),robbery?
                "Attempt to seize station funds. More developed colonies and higher-Authority systems offer larger potential rewards, but stronger security increases the risk of detection.":
                "Attempt to steal commodities from the station's available sales inventory. Stolen goods occupy normal cargo space; the amount depends on stock, capacity and criminal experience.",paragraph);
            double ready=robbery?record.RobReady:record.TheftReady;
            bool canSteal=robbery||HasStealableStock();
            GUI.Label(new Rect(x,y+102,w,24),"Cargo space: "+PlayerCargoUsed+" / "+PlayerCargoCapacity);
            string result=robbery?record.RobResult:record.TheftResult;
            if(!string.IsNullOrEmpty(result))GUI.Label(new Rect(x,y+132,w,Mathf.Max(40,area.yMax-y-180)),result,paragraph);
            string action=robbery?"Attempt Robbery":"Attempt Theft";
            if(ready>marketTime)action="Available in "+IllicitTimeRemaining(ready-marketTime);
            else if(!canSteal)action="No available stock or cargo space";
            bool old=GUI.enabled;GUI.enabled=old&&IllicitAccess&&ready<=marketTime&&canSteal;
            if(GUI.Button(new Rect(x,area.yMax-44,w,32),action))AttemptStationCrime(robbery);
            GUI.enabled=old;
        }
        // Standing represents outlaw experience. Colony development affects loot, not odds.
        private float IllicitSuccessChance(float baseChance)
            =>Mathf.Clamp(baseChance+IllicitExperience*.25f-IllicitAuthority*.022f,.25f,.95f);
        private float HackDetectionChance
            =>Mathf.Clamp(.10f+IllicitAuthority*.015f-IllicitExperience*.10f,.01f,.90f);
        private void ResetHackSession()
        {
            hackSessionFailures=0;hackSessionAccess=false;hackSessionResult="";
            telemetryDragging=false;telemetryZoom=1f;telemetryPan=Vector2.zero;
        }
        private void DrawHackTelematics(Rect area,GUIStyle heading,GUIStyle paragraph)
        {
            if(!IllicitAccess)return;
            if(hackSessionAccess){DrawSystemTelemetry(area,heading);return;}
            var record=CurrentIllicitRecord();
            bool locked=record.HackReady>marketTime;
            float x=area.x+12,y=area.y+12,w=area.width-24;
            GUI.Label(new Rect(x,y,w,26),"Hack System Telematics",heading);
            GUI.Label(new Rect(x,y+34,w,60),"Attempt unauthorized access to the station's system traffic network. Three failed attempts during this docking session trigger a five-minute lockout.",paragraph);
            GUI.Label(new Rect(x,y+100,w,24),"Failed attempts this session: "+hackSessionFailures+" / "+HackFailureLimit);
            if(!string.IsNullOrEmpty(hackSessionResult))
                GUI.Label(new Rect(x,y+130,w,Mathf.Max(30,area.yMax-y-180)),hackSessionResult,paragraph);
            bool old=GUI.enabled;GUI.enabled=old&&!locked;
            if(GUI.Button(new Rect(x,area.yMax-44,w,32),locked?"Locked out — "+IllicitTimeRemaining(record.HackReady-marketTime):"Attempt Hack"))
                AttemptTelematicsHack();
            GUI.enabled=old;
        }
        private void AttemptTelematicsHack()
        {
            if(!IllicitAccess||hackSessionAccess)return;
            var record=CurrentIllicitRecord();
            if(record.HackReady>marketTime)return;
            // Independent rolls: successful access does not imply an undetected attempt.
            bool success=Random.value<IllicitSuccessChance(.75f);
            bool detected=Random.value<HackDetectionChance;
            string result;
            if(success)
            {
                hackSessionAccess=true;
                // Successful hacking is an illicit act even if it goes unnoticed.
                AdjustStandingFromGameplay(-1,"Telematics intrusion");
                result="Access granted. System traffic readout unlocked until undocking.";
            }
            else
            {
                hackSessionFailures++;
                result="Access denied.";
                if(hackSessionFailures>=HackFailureLimit)
                {
                    record.HackReady=marketTime+IllicitCooldown;
                    // Three further failures are required after this lockout expires.
                    hackSessionFailures=0;
                    result+=" Three failed attempts: access locked for five minutes.";
                }
            }
            if(detected)
            {
                result+=" Station security detected the intrusion.";
                if(IllicitAuthority>0&&worldTraffic!=null)
                {
                    worldTraffic.ReportPlayerCrime(null,dockedStation.Position,WorldTraffic.CrimeOffence.Theft);
                    result+=" ComSec notified (10 CSP).";
                }
                else if(IllicitAuthority==0)result+=" No UniCom authority in this system.";
            }
            else result+=" Intrusion undetected.";
            hackSessionResult=result;
            Log(detected?ShipLog.Category.Warning:ShipLog.Category.Communications,dockedStation.Name+": "+result);
        }
        private bool HasStealableStock()
        {
            if(PlayerCargoUsed>=PlayerCargoCapacity)return false;
            var market=CurrentMarket();
            return market!=null&&market.Orders.Exists(o=>o.StationSells&&o.Quantity>0);
        }
        private void AttemptStationCrime(bool robbery)
        {
            if(!IllicitAccess)return;
            var record=CurrentIllicitRecord();
            if((robbery?record.RobReady:record.TheftReady)>marketTime)return;
            if(!robbery&&!HasStealableStock())return;
            int authority=IllicitAuthority,colony=IllicitColonyLevel;
            float experience=IllicitExperience;
            // One roll determines success, then a separate detection roll for a successful attempt.
            // Failures are detected; an authority-free system cannot issue UniCom Wanted status.
            float successChance=IllicitSuccessChance(robbery?.62f:.76f);
            bool success=Random.value<successChance;
            bool detected=!success||Random.value<Mathf.Clamp((robbery?.45f:.20f)+authority*.035f-experience*.25f,.05f,.9f);
            if(robbery)record.RobReady=marketTime+IllicitCooldown;else record.TheftReady=marketTime+IllicitCooldown;
            string reward="";
            if(success&&robbery)
            {
                long amount=System.Math.Min(long.MaxValue-playerCredits,
                    (long)Mathf.RoundToInt((100f+colony*150f+authority*60f)*(1f+experience*2f)*Random.Range(.65f,1.35f)));
                playerCredits+=amount;
                earnings.Record(EarningsKind.Robbery,amount);
                reward="Seized "+amount.ToString("N0")+" ₵.";
                Log(ShipLog.Category.Commerce,"Station robbery: "+reward);
            }
            else if(success)
            {
                var market=CurrentMarket();
                var stock=market.Orders.FindAll(o=>o.StationSells&&o.Quantity>0);
                var order=stock[Random.Range(0,stock.Count)];
                int quantity=Mathf.Min(PlayerCargoCapacity-PlayerCargoUsed,Mathf.Min(order.Quantity,
                    Mathf.Max(1,Mathf.CeilToInt(order.Quantity*Random.Range(.05f,.15f)*(1f+experience*2f)))));
                int index=(int)order.Commodity,held=playerCargo.Quantity(order.Commodity);
                playerAverageCosts[index]=playerAverageCosts[index]*held/(held+quantity);
                order.Take(quantity,marketTime);playerCargo.AddStolen(order.Commodity,quantity,dockedStation.SystemIndex,marketTime);
                reward="Stole "+quantity+" "+CommodityMarket.Names[index]+".";
                Log(ShipLog.Category.Commerce,"Station theft: "+reward);
            }
            if(success)AdjustStandingFromGameplay(robbery?-2:-1,robbery?"Station robbery":"Station theft");
            string result=(success?reward+" ":"Attempt failed. ")+(detected?"Station security detected the offence.":"You escaped detection.");
            if(detected&&authority>0&&worldTraffic!=null)
            {
                worldTraffic.ReportPlayerCrime(null,dockedStation.Position,robbery?WorldTraffic.CrimeOffence.StationRobbery:WorldTraffic.CrimeOffence.Theft);
                result+=" ComSec has been notified.";
            }
            else if(detected&&authority==0)result+=" No UniCom authority in this system.";
            if(robbery)record.RobResult=result;else record.TheftResult=result;
            Log(detected?ShipLog.Category.Warning:ShipLog.Category.Communications,dockedStation.Name+": "+result);
        }
        private Vector2 telemetryPan;
        private float telemetryZoom=1f;
        private int telemetrySystem=-1;
        private bool telemetryDragging;

        private void DrawTelemetryLegend(Rect rect)
        {
            DrawOpaqueDockingBackground(rect);
            GUI.Box(rect,"LEGEND");
            string[] labels={"Small Craft","Medium Ships","Large Ships","Transports","Freighters",
                "Stations","Jump Bridges","UniCom","Civilian","Planets","Moons","Stars"};
            int[] glyphs={0,1,2,22,23,3,4,7,8,11,12,13};
            float row=Mathf.Min(22f,Mathf.Max(1f,(rect.height-30f)/labels.Length));
            var style=new GUIStyle(GUI.skin.label){fontSize=row>=18f?12:10};
            GUI.BeginGroup(rect);
            for(int i=0;i<labels.Length;i++)
            {
                float y=26f+i*row;
                DrawLegendGlyph(glyphs[i],17f,y+row*.5f,Mathf.Min(15f,row));
                GUI.Label(new Rect(30f,y,rect.width-36f,row),labels[i],style);
            }
            GUI.EndGroup();
        }

        private void DrawSystemTelemetry(Rect body, GUIStyle heading)
        {
            int system = dockedStation.SystemIndex;
            var star = galaxy.Stars[system];
            Vector3 center = star.Position;
            float radius = Mathf.Max(1f, galaxy.SystemRadius(system));
            // Include every charted local object, even if a gate lies outside
            // the nominal system boundary.
            float extent = radius;
            foreach (var obj in galaxy.Bodies)
                if (obj.SystemIndex == system)
                    extent = Mathf.Max(extent, Vector3.Distance(center, obj.Position) + obj.Radius);

            if(telemetrySystem!=system)
            {
                telemetrySystem=system;telemetryPan=Vector2.zero;telemetryZoom=1f;telemetryDragging=false;
            }
            var map = new Rect(body.x + 4f, body.y + 4f, body.width - 8f, body.height - 8f);
            float side = Mathf.Max(1f, Mathf.Min(map.width, map.height));
            float cx = map.width * 0.5f, cy = map.height * 0.5f;
            float legendWidth=Mathf.Min(Mathf.Clamp(map.width*.24f,145f,220f),map.width-16f);
            float legendHeight=Mathf.Min(330f,Mathf.Max(1f,map.height-40f));
            var legend=new Rect(map.x+8f,map.y+8f,legendWidth,legendHeight);
            bool overLegend = legend.Contains(Event.current.mousePosition);
            GUI.Box(map, GUIContent.none);
            float half = side * 0.5f;
            Event e=Event.current;
            bool overMap=map.Contains(e.mousePosition) && !overLegend;
            if(e.type==EventType.ScrollWheel && overMap)
            {
                telemetryZoom=Mathf.Clamp(telemetryZoom*Mathf.Pow(1.12f,-e.delta.y),1f,12f);
                e.Use();
            }
            float scale = half * 0.92f / extent * telemetryZoom;
            if(e.type==EventType.MouseDown && e.button==0 && overMap)
            { telemetryDragging=true;e.Use(); }
            else if(e.type==EventType.MouseDrag && e.button==0 && telemetryDragging)
            { telemetryPan+=new Vector2(-e.delta.x/scale,e.delta.y/scale);e.Use(); }
            else if(e.type==EventType.MouseUp && e.button==0 && telemetryDragging)
            { telemetryDragging=false;e.Use(); }
            telemetryPan=Vector2.ClampMagnitude(telemetryPan,extent*(1f-1f/telemetryZoom));
            cx-=telemetryPan.x*scale;cy+=telemetryPan.y*scale;
            int active = 0, relativistic = 0, docked = 0;
            GUI.BeginGroup(map);
            string hoverName = null;
            float hoverDistance = float.PositiveInfinity;
            Vector2 mouse = Event.current.mousePosition;
            var grid = new Color(0.25f, 0.55f, 0.65f, 0.22f);
            {
                DrawRadarLine(new Rect(cx - 0.5f, 0f, 1f, map.height), grid);
                DrawRadarLine(new Rect(0f, cy - 0.5f, map.width, 1f), grid);
                DrawRadarCircle(cx, cy, radius * scale, grid);
            }
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system || obj.Parent == null || obj.OrbitRadius <= 0f ||
                    (obj.Kind != GalaxyChunkPrototype.BodyKind.RockyPlanet &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.GasGiant &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.Moon)) continue;
                Vector3 p = obj.Parent.Position - center;
                DrawRadarCircle(cx + p.x * scale, cy - p.z * scale,
                    obj.OrbitRadius * scale, grid);
            }
            var layer = new MapIconLayer();
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system) continue;
                Vector3 p = obj.Position - center;
                float x = cx + p.x * scale, y = cy - p.z * scale;
                float size = MapBodySize(obj,scale)*.5f;
                if(x+size<0f || y+size<0f || x-size>map.width || y-size>map.height)continue;
                layer.Add(BodyIconId(obj),()=>DrawMapBody(obj,x,y,size*2f));
                float hit = Vector2.Distance(mouse, new Vector2(x, y));
                if (!overLegend && hit <= Mathf.Max(6f, size + 2f) && hit < hoverDistance)
                { hoverDistance = hit; hoverName = obj.Name; }
                if (obj.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    obj.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge)
                {

                    if (obj == dockedStation)
                        layer.Overlay(()=>DrawRadarCircle(x, y, 8f, new Color(0.25f, 1f, 0.9f)));

                }
            }
            if (worldTraffic != null)
            {
                float frameOffset = Mathf.Max(0f, Time.time - Time.fixedTime);
                // Telemetry shows the whole system, including ships held only as data.
                foreach (var npc in worldTraffic.AllTraffic)
                {
                    Vector3 p = worldTraffic.RenderPosition(npc, frameOffset) - center;
                    // Local traffic currently stays in its home system; also
                    // include visitors physically within the system boundary.
                    if (p.sqrMagnitude > extent * extent) continue;
                    if (npc.State == WorldTraffic.State.Jumping) continue;
                    if (npc.State == WorldTraffic.State.Docked) { docked++; continue; }
                    float x = cx + p.x * scale, y = cy - p.z * scale;
                    active++;
                    if (npc.Relativistic) relativistic++;
                    if(x<0f || y<0f || x>map.width || y>map.height)continue;
                    // The station readout shows allegiance only, not threat.
                    Color tint=MapIconLibrary.Colour(npc.Affiliation==WorldTraffic.Npc.Allegiance.UniCom ? "unicom" : "neutral");
                    string icon=npc.Definition.mapIcon;
                    float angle=NpcMapAngle(npc);
                    layer.Add(icon,()=>MapIconLibrary.Draw(icon,x,y,tint,angle));
                    float hit = Vector2.Distance(mouse, new Vector2(x, y));
                    if (!overLegend && hit <= 6f && hit < hoverDistance)
                    { hoverDistance = hit; hoverName = npc.Definition.displayName + "-class"; }
                }
            }
            Vector3 player = ship.position - center;
            Vector2 playerPoint = new Vector2(cx + player.x * scale, cy - player.z * scale);
            layer.Draw(()=>DrawPlayerMapIcon(playerPoint.x,playerPoint.y,Mathf.Atan2(ship.forward.x,ship.forward.z)*Mathf.Rad2Deg));
            float playerHit = Vector2.Distance(mouse, playerPoint);
            if (!overLegend && playerHit <= 6f && playerHit < hoverDistance)
                hoverName = "Your ship";
            if (hoverName != null)
            {
                float labelWidth = Mathf.Min(map.width, Mathf.Max(90f, GUI.skin.label.CalcSize(new GUIContent(hoverName)).x + 12f));
                var tooltip = new Rect(Mathf.Clamp(mouse.x + 9f, 0f, Mathf.Max(0f, map.width - labelWidth)),
                    Mathf.Clamp(mouse.y + 9f, 0f, Mathf.Max(0f, map.height - 24f)), labelWidth, 24f);
                DrawOpaqueDockingBackground(tooltip);
                GUI.Box(tooltip, hoverName);
            }
            GUI.EndGroup();
            DrawTelemetryLegend(legend);
            GUI.Label(new Rect(map.x+8f,map.yMax-24f,map.width-16f,20f),
                "Live: "+active+"   RD: "+relativistic+"   Docked: "+docked);

        }
    }
}
