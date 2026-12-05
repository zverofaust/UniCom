using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;
namespace UniCom.Prototype {
public sealed partial class SpaceMovementPrototype {
private sealed class ContactTopic {
public bool NeedsBribe,Paid,Waiting;
public readonly HashSet<string> Given=new HashSet<string>();
public readonly List<string> Lines=new List<string>();
public Vector2 Scroll;
}
private readonly Dictionary<Body,ContactTopic[]> stationContactRecords=new Dictionary<Body,ContactTopic[]>();
private int contactsTab,prospectCommodity;
private int contactTopicIndex;
private bool prospectBuy=true;
private ContactTopic CurrentContactTopic(){
if(!stationContactRecords.TryGetValue(dockedStation,out var topics)){
topics=new ContactTopic[3];var rng=new System.Random(unchecked(dockedStation.SystemIndex*397+dockedStation.Name.GetHashCode()));
for(int i=0;i<topics.Length;i++)topics[i]=new ContactTopic{NeedsBribe=rng.NextDouble()<.4};
stationContactRecords.Add(dockedStation,topics);}
return topics[contactTopicIndex];}
private sealed class ContactLead {public int System;public string Key,Message;public float Distance;public WorldTraffic.Npc Ship;}
private string ProspectKey()=>prospectCommodity+":"+prospectBuy;
private List<ContactLead> RumourLeads(Vector3 origin){
 var result=new List<ContactLead>();
var seen=new HashSet<Body>();var systems=new HashSet<int>();
foreach(var pair in wormholePairs){
if(!seen.Add(pair.Key))continue;seen.Add(pair.Value);
Body near=(pair.Key.Position-origin).sqrMagnitude<=(pair.Value.Position-origin).sqrMagnitude?pair.Key:pair.Value;
float distance=(near.Position-origin).sqrMagnitude;if(distance>150000f*150000f)continue;
int system=ClosestStarIndex(near.Position);if(!systems.Add(system))continue;
result.Add(new ContactLead{System=system,Key="R:"+system,Distance=distance,Message="I hear there's some kind of anomaly near "+galaxy.Stars[system].Name+"."});}

 result.Sort((a,b)=>a.Distance.CompareTo(b.Distance));return result;}
private List<ContactLead> WhisperLeads(){
 var result=new List<ContactLead>();Vector3 origin=dockedStation.Position;
 const float range=150000f;
 foreach(var pair in commodityMarkets){
 float distance=(pair.Key.Position-origin).sqrMagnitude;if(distance>range*range)continue;
 pair.Value.Advance(marketTime);
 foreach(var order in pair.Value.Orders){
 if(order.Commodity!=Commodity.BlackMarketGoods||order.Quantity<=0)continue;
 result.Add(new ContactLead{System=pair.Key.SystemIndex,Key="BM:"+pair.Key.SystemIndex+":"+pair.Key.Name+":"+order.StationSells+":"+order.Expiry,Distance=distance,
 Message=pair.Key.Name+" in "+galaxy.Stars[pair.Key.SystemIndex].Name+(order.StationSells?" is selling ":" is buying ")+"Black Market Goods. Last known offer: "+order.Price+" ₵ per unit."});
 }}
 if(worldTraffic!=null)foreach(var npc in worldTraffic.Ships){
 if(!WorldTraffic.ContactAvailable(npc)||npc.TestEnemy||npc.Authority!=WorldTraffic.Organization.None||npc.Affiliation!=WorldTraffic.Npc.Allegiance.Civilian||
 (npc.Role!=WorldTraffic.Role.Merchant&&npc.Role!=WorldTraffic.Role.Hauler)||npc.HailAbandoned)continue;
 float distance=(npc.Position-origin).sqrMagnitude;if(distance>range*range)continue;
 int system=ClosestStarIndex(npc.Position);if(system<0||(npc.Position-galaxy.Stars[system].Position).sqrMagnitude>galaxy.SystemRadius(system)*galaxy.SystemRadius(system))continue;
 long value=0,bestValue=0;int best=-1;
 for(int i=0;i<CommodityMarket.Names.Length;i++){
 long v=(long)npc.Cargo.Quantity((Commodity)i)*CommodityMarket.ReferencePrice((Commodity)i);
 value+=v;if(v>bestValue){bestValue=v;best=i;}
 }
 if(value<1000||best<0)continue;
 var destination=npc.Returning?npc.Home:npc.Destination;
 string route=destination!=null&&destination.Kind==GalaxyChunkPrototype.BodyKind.Station?" heading towards "+destination.Name:"";
 result.Add(new ContactLead{System=system,Key="CARGO:"+npc.Id,Distance=distance,Ship=npc,
 Message="A "+npc.Definition.displayName+"-class vessel in "+galaxy.Stars[system].Name+route+" was carrying valuable cargo, mainly "+CommodityMarket.Names[best]+". Estimated manifest value: "+value.ToString("N0")+" ₵."});
 }
 result.Sort((a,b)=>a.Distance.CompareTo(b.Distance));return result;
}
 private List<ContactLead> ContactLeads(){
 if(contactTopicIndex==0)return RumourLeads(dockedStation.Position);
 if(contactTopicIndex==2)return WhisperLeads();
 var result=new List<ContactLead>();Vector3 origin=dockedStation.Position;
 {
Commodity c=(Commodity)prospectCommodity;int reference=CommodityMarket.ReferencePrice(c);
foreach(var pair in commodityMarkets){
if(pair.Key==dockedStation)continue;pair.Value.Advance(marketTime);
foreach(var order in pair.Value.Orders){
if(order.Commodity!=c||order.StationSells!=prospectBuy||order.Quantity<=0||!(prospectBuy?order.Price<reference:order.Price>reference))continue;
int system=pair.Key.SystemIndex;string name=pair.Key.Name;
result.Add(new ContactLead{System=system,Key=ProspectKey(),Distance=(pair.Key.Position-origin).sqrMagnitude,Message=prospectBuy?"I hear there's a great deal on "+CommodityMarket.Names[prospectCommodity]+" at "+name+".":"I hear they're paying well for "+CommodityMarket.Names[prospectCommodity]+" at "+name+"."});break;}}
}
result.Sort((a,b)=>a.Distance.CompareTo(b.Distance));return result;}
private void ContactLine(ContactTopic topic,string message){topic.Lines.Add(message);if(topic.Lines.Count>200)topic.Lines.RemoveAt(0);topic.Scroll.y=100000;}
private void RequestContactInfo(ContactTopic topic,bool bribe){
if(contactTopicIndex==1&&topic.Given.Contains(ProspectKey())){topic.Waiting=false;ContactLine(topic,"I\'ve told you all I know.");return;}
var leads=ContactLeads();var lead=leads.Find(l=>!topic.Given.Contains(l.Key));
if(lead==null){topic.Waiting=false;ContactLine(topic,leads.Count>0?"I've told you all I know.":"I don't know anything.");return;}
if(topic.NeedsBribe&&!topic.Paid){
if(!bribe){topic.Waiting=true;ContactLine(topic,"I might have heard something, if you make it worth my while...");return;}
if(!topic.Waiting||playerCredits<50)return;
playerCredits-=50;earnings.Record(EarningsKind.Bribes,-50);topic.Paid=true;Log(ShipLog.Category.Commerce,"Contact bribe paid: 50 ₵.");}
topic.Waiting=false;topic.Given.Add(lead.Key);knownSystems.Add(lead.System);ContactLine(topic,lead.Message);
if(lead.Ship!=null&&worldTraffic!=null)worldTraffic.Retain(lead.Ship,WorldTraffic.PersistenceReason.Contract,300f);
Log(ShipLog.Category.Intelligence,(contactTopicIndex==0?"Rumour":contactTopicIndex==2?"Whisper":"Trade lead")+" ("+dockedStation.Name+"): "+lead.Message);}
private void DrawStationContacts(Rect body){
string[] tabs={"Rumours","Job Board","Commissions"};float tw=(body.width-16)/3;
for(int i=0;i<3;i++)if(GUI.Toggle(new Rect(body.x+8+i*tw,body.y+8,tw-2,26),contactsTab==i,tabs[i],"Button"))contactsTab=i;
if(contactsTab==1)DrawJobBoard(new Rect(body.x+8,body.y+40,body.width-16,body.height-48));
if(contactsTab!=0)return;
DrawContactTopic(new Rect(body.x,body.y+34,body.width,body.height-34),0);
}
private void DrawMarketLeads(Rect area){DrawContactTopic(area,1);}
private void DrawContactTopic(Rect body,int index){
contactTopicIndex=index;
ContactTopic topic=CurrentContactTopic();float x=body.x+10,y=body.y+8,w=body.width-20;
if(contactTopicIndex==1){
DrawReadoutInset(new Rect(x-3,y-2,w+6,47));
GUI.Label(new Rect(x+4,y,w-8,19),"TRANSACTION TYPE");y+=20;
if(GUI.Toggle(new Rect(x,y,w/2-2,24),prospectBuy,"Buy","Button")&&!prospectBuy){prospectBuy=true;topic.Waiting=false;}
if(GUI.Toggle(new Rect(x+w/2,y,w/2,24),!prospectBuy,"Sell","Button")&&prospectBuy){prospectBuy=false;topic.Waiting=false;}y+=34;
DrawReadoutInset(new Rect(x-3,y-2,w+6,117));
GUI.Label(new Rect(x+4,y,w-8,19),"COMMODITY");y+=20;
float cw=w/2;
// Only Pirate Havens give Black Market Goods leads. Whispers are unaffected.
bool haven=dockedStation.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven;
if(!haven&&prospectCommodity==(int)Commodity.BlackMarketGoods){prospectCommodity=0;topic.Waiting=false;}
int slot=0;
for(int i=0;i<CommodityMarket.Names.Length;i++){if(!haven&&i==(int)Commodity.BlackMarketGoods)continue;Rect r=new Rect(x+(slot%2)*cw,y+(slot/2)*23,cw-2,22);slot++;if(GUI.Toggle(r,prospectCommodity==i,GUIContent.none,"Button")&&prospectCommodity!=i){prospectCommodity=i;topic.Waiting=false;}DrawCommodityIcon(new Rect(r.x+5,r.y+3,16,16),i);GUI.Label(new Rect(r.x+25,r.y,r.width-27,r.height),CommodityMarket.Names[i]);}y+=103;}
Rect view=new Rect(x,y,w,Mathf.Max(24,body.yMax-y-43));DrawReadoutInset(view);
var style=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=12};float width=Mathf.Max(1,w-24),height=0;
foreach(string line in topic.Lines)height+=Mathf.Max(22,style.CalcHeight(new GUIContent(line),width-4)+5);
topic.Scroll=GUI.BeginScrollView(view,topic.Scroll,new Rect(0,0,width,Mathf.Max(height,view.height)));
float yy=0;foreach(string line in topic.Lines){float h=Mathf.Max(22,style.CalcHeight(new GUIContent(line),width-4)+5);GUI.Label(new Rect(4,yy,width-4,h),line,style);yy+=h;}GUI.EndScrollView();
if(GUI.Button(new Rect(x,body.yMax-34,w*.6f-3,26),contactTopicIndex==0?"Ask about rumours":contactTopicIndex==2?"Ask for whispers":"Request Info"))RequestContactInfo(topic,false);
bool old=GUI.enabled;GUI.enabled=old&&topic.Waiting&&!topic.Paid&&playerCredits>=50;
if(GUI.Button(new Rect(x+w*.6f,body.yMax-34,w*.4f,26),"Bribe 50 ₵"))RequestContactInfo(topic,true);GUI.enabled=old;
}
}}
