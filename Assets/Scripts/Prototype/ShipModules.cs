using System;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Vector2 moduleScroll;
        private int selectedModuleSlot=-1;
        private ModuleDefinition selectedShopModule, pendingModule;
        private ShipDefinition moduleShopOwner;
        private GalaxyChunkPrototype.Body moduleShopStation;
        private static int ModuleCategory(string id)
        {
            switch(id){
                case "market_receiver":case "market_receiver_regional":case "cartography":case "probe":case "radiation":case "transwarp":return 0;
                case "cargo_scanner":case "tractor":case "salvage":case "mining":case "repair":case "teleporter":return 1;
                default:return 2;
            }
        }
        private ModuleDefinition[] ModuleSlotContents(ShipDefinition d)
        {
            var slots=new ModuleDefinition[3];int i=0;
            foreach(string id in d.installedModules){
                var m=ModuleDefinition.Catalogue.FirstOrDefault(a=>a.id==id);
                if(m==null)continue;
                for(int j=0;j<m.slots&&i<slots.Length;j++)slots[i++]=m;
            }
            return slots;
        }
        private bool CanInstallShopModule(ModuleDefinition m,ShipDefinition d)=>
            m!=null&&d!=null&&HasHangar(dockedStation)&&StationOffersModule(dockedStation,m)&&ModuleUnavailableReason(m,d)==null;
        // Short enough to sit in the middle of a list row; null when the module can be bought.
        private string ModuleUnavailableReason(ModuleDefinition m,ShipDefinition d)
        {
            if(d.installedModules.Contains(m.id))return "INSTALLED";
            // A hull with too few slots in total is reported as such, not as the wrong hull.
            if(m.slots>d.auxiliarySlots)return "TOO FEW SLOTS";
            if(!m.Compatible(d))return "WRONG HULL";
            if(IsMarketReceiver(m.id)&&d.installedModules.Any(IsMarketReceiver))return "ONE RECEIVER ONLY";
            if(ModuleSlotContents(d).Count(a=>a!=null)+m.slots>d.auxiliarySlots)return "SLOTS FULL";
            if(AvailablePurchaseCredits<(freeStuff?0:m.price))return "NOT ENOUGH CREDITS";
            return null;
        }
        // The Hangar's Module page (#81). Purchases fill slot 1 first; slots are only selected to uninstall.
        private string armedUninstall;
        private void DrawModules(Rect rect)
        {
            var d=activeShipDefinition;if(d==null||!HasHangar(dockedStation))return;
            if(!ReferenceEquals(moduleShopOwner,d)||moduleShopStation!=dockedStation){moduleShopOwner=d;moduleShopStation=dockedStation;selectedModuleSlot=-1;selectedShopModule=null;pendingModule=null;armedUninstall=null;moduleScroll=Vector2.zero;}
            DrawModuleSummaryLine(new Rect(rect.x,rect.y,rect.width,24),d);
            DrawPaymentSourceSelector(new Rect(rect.x,rect.y+26,rect.width,22));
            var list=new Rect(rect.x+8,rect.y+52,rect.width-16,Mathf.Max(48,rect.height-94));
            GUI.Box(list,GUIContent.none);
            var visible=ModuleDefinition.Catalogue.Where(m=>StationOffersModule(dockedStation,m)).ToArray();
            if(!visible.Contains(selectedShopModule))selectedShopModule=null;
            float w=Mathf.Max(1,list.width-28);
            var style=new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleLeft};
            var right=new GUIStyle(style){alignment=TextAnchor.MiddleRight};
            var heading=new GUIStyle(style){fontStyle=FontStyle.Bold};
            var reasonStyle=new GUIStyle(style){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            reasonStyle.normal.textColor=reasonStyle.hover.textColor=new Color(1f,.40f,.40f);
            GUI.Label(new Rect(list.x+10,list.y+3,w*.6f,20),"Module",style);
            GUI.Label(new Rect(list.x+4+w*.68f,list.y+3,w*.12f,20),"Slots",right);
            GUI.Label(new Rect(list.x+4+w*.80f,list.y+3,w*.20f-6,20),"Cost (₵)",right);
            string[] categories={"EXPLORATION","UTILITY","SECURITY"};
            var view=new Rect(list.x+4,list.y+25,list.width-8,Mathf.Max(1,list.height-29));
            moduleScroll=GUI.BeginScrollView(view,moduleScroll,new Rect(0,0,w,Mathf.Max(20,categories.Length*22+visible.Length*26)));
            float y=0;
            for(int cat=0;cat<categories.Length;cat++){
                GUI.Label(new Rect(6,y,w-8,22),categories[cat],heading);y+=22;
                foreach(var m in visible.Where(a=>ModuleCategory(a.id)==cat).OrderBy(a=>!a.Compatible(d)).ThenBy(a=>a.price).ThenBy(a=>a.slots)){
                    string reason=ModuleUnavailableReason(m,d);
                    Color background=GUI.backgroundColor,content=GUI.contentColor;
                    if(reason!=null){GUI.backgroundColor=new Color(.45f,.45f,.45f);}
                    if(GUI.Toggle(new Rect(0,y,w,25),selectedShopModule==m,GUIContent.none,"Button")&&selectedShopModule!=m){selectedShopModule=m;armedUninstall=null;}
                    GUI.backgroundColor=background;
                    if(reason!=null)GUI.contentColor=new Color(.48f,.53f,.58f);
                    GUI.Label(new Rect(6,y,w*.6f,25),m.name,style);
                    GUI.Label(new Rect(w*.68f,y,w*.12f,25),m.slots.ToString(),right);
                    GUI.Label(new Rect(w*.80f,y,w*.20f-6,25),(freeStuff?0:m.price).ToString("N0"),right);
                    GUI.contentColor=content;
                    if(reason!=null)GUI.Label(new Rect(w*.35f,y,w*.30f,25),reason,reasonStyle);
                    y+=26;
                }
            }
            GUI.EndScrollView();
            DrawModuleActions(new Rect(rect.x+8,rect.yMax-34,rect.width-16,32),d);
        }
        private void DrawModuleActions(Rect row,ShipDefinition d)
        {
            var slots=ModuleSlotContents(d);
            var installed=selectedModuleSlot>=0&&selectedModuleSlot<d.auxiliarySlots?slots[selectedModuleSlot]:null;
            float width=installed==null?row.width:(row.width-6)/2;
            bool previous=GUI.enabled;
            GUI.enabled=previous&&CanInstallShopModule(selectedShopModule,d);
            if(GUI.Button(new Rect(row.x,row.y,width,row.height),"Buy")){pendingModule=selectedShopModule;armedUninstall=null;}
            GUI.enabled=previous;
            if(installed==null)return;
            var button=new Rect(row.x+width+6,row.y,width,row.height);
            if(d.IsBuiltInModule(installed.id)){
                GUI.enabled=false;GUI.Button(button,"Module Can Not Be Removed");GUI.enabled=previous;return;
            }
            // The first press asks for confirmation; the second destroys the module.
            bool armed=armedUninstall==installed.id;
            if(!GUI.Button(button,armed?"CONFIRM":"Uninstall "+installed.name))return;
            if(!armed){armedUninstall=installed.id;return;}
            d.installedModules=d.installedModules.Where(id=>id!=installed.id).ToArray();RemoveModuleInvestment(d,installed);
            Log(ShipLog.Category.Commerce,installed.name+" permanently removed (no refund).");
            SyncModuleStates();selectedModuleSlot=-1;armedUninstall=null;
        }
        // Credits, a miniature of the module slots and the hull's name, all on one line.
        private void DrawModuleSummaryLine(Rect line,ShipDefinition d)
        {
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft};
            string credits="Available Credits: "+AvailablePurchaseCredits.ToString("N0")+" ₵";
            GUI.Label(new Rect(line.x,line.y,line.width,line.height),credits,style);
            float x=line.x+style.CalcSize(new GUIContent(credits)).x+18;
            int count=Mathf.Clamp(d.auxiliarySlots,0,3);
            if(count==0){GUI.Label(new Rect(x,line.y,120,line.height),"No module slots",style);}
            var slots=ModuleSlotContents(d);
            const float side=22,pitch=27;
            Color old=GUI.color;
            for(int i=0;i<count;){
                var module=slots[i];int end=i;
                if(module!=null)while(end+1<count&&slots[end+1]==module)end++;
                var group=new Rect(x+i*pitch,line.y+(line.height-side)*.5f,(end-i)*pitch+side,side);
                bool selected=selectedModuleSlot>=i&&selectedModuleSlot<=end,hovered=group.Contains(Event.current.mousePosition);
                Color edge=selected?Color.white:hovered?new Color(.35f,.8f,.95f):new Color(.32f,.44f,.52f);
                Color fill=module==null?new Color(.045f,.075f,.10f):new Color(.20f,.43f,.53f);
                DrawModuleHexGroup(group.x,group.center.y,side,pitch,end-i+1,edge,fill,2);
                GUI.color=old;
                if(module!=null)QueueHudTooltip(group,module.name);else QueueHudTooltip(group,"Empty slot");
                if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&hovered){selectedModuleSlot=i;armedUninstall=null;Event.current.Use();}
                i=end+1;
            }
            GUI.color=old;
            float after=x+(count==0?120:count*pitch+14);
            GUI.Label(new Rect(after,line.y,Mathf.Max(1,line.xMax-after),line.height),"Current Ship: "+d.displayName,style);
        }
        private string ModulePowerDescription(ModuleDefinition m)
        {
            string power=ModulePowerRequirement(m.id)+" dedicated reactor power";
            if(IsMarketReceiver(m.id))power+=" or more (more refreshes sooner)";
            if(m.id=="radiation"||m.id=="emp")power+="; Shields off";
            if(m.id=="transwarp")power+="; R-Drive off";
            if(m.id=="repair")power+="; all other systems off";
            return power;
        }
        private static string ModuleUsage(ModuleDefinition m)
        {
            switch(m.id){
                case "cargo_scanner":return "Select a ship within 120 SU and press SCAN to attempt a cargo manifest scan. Extra power improves success.";
                case "tractor":return "Select a wreck or shield-depleted ship within 80 SU and activate to tow it. Extra power increases holding strength.";
                case "salvage":return "Select a wreck within 50 SU and activate to recover commodities through repeated extraction attempts.";
                case "mining":return "Select an asteroid or comet within 50 SU and activate to extract resources into the cargo hold.";
                case "market_receiver":return "Works while powered. Receives timed market snapshots from visited systems across the galaxy. One receiver per ship.";
                case "market_receiver_regional":return "Works while powered. Receives timed market snapshots from visited systems within 500,000 SU. One receiver per ship.";
                case "cartography":return "Activate and aim the survey cone on the Starmap. Click to scan a 25-degree sector up to 600,000 SU away.";
                case "probe":return "Launch a reconnaissance probe to a selected Starmap destination. It flies for up to ten minutes; one probe at a time, and it can be abandoned.";
                case "radiation":return "Disable conventional shields and activate to protect the hull against neutron-star radiation.";
                case "repair":return "Divert all other subsystem power away and activate to repair hull damage at 10 HP per second.";
                case "jammer":return "Activate to interfere with customs cargo inspections and reduce the chance of contraband detection.";
                case "cloak":return "Activate to hide the ship from sensors and sight. Any ship coming within 50 SU sees through it and shuts it off. Deactivating, or being found, starts a 60-second cooldown.";
                case "emp":return "Disable shields and activate to briefly stun hostile ships within 100 SU.";
                case "interdictor":return "Activate to project a gravity well 400 SU around the ship. No ship inside it, yours included, can use its R-Drive. A 5-minute cooldown follows.";
                case "transwarp":return "Disable R-Drive power, activate and select a Starmap destination within 150,000 SU for an instant jump.";
                default:return m.description+" (Operational effect pending.)";
            }
        }
        // A module bought before its price rose must not take the other modules' value with it.
        private static void RemoveModuleInvestment(ShipDefinition d,ModuleDefinition removed)
        {
            long others=ModuleDefinition.Catalogue.Where(m=>d.installedModules.Contains(m.id)).Sum(m=>(long)m.price);
            long least=Math.Min(d.moduleInvestment,others);
            d.moduleInvestment=Math.Max(least,d.moduleInvestment-removed.price);
        }
        private void DrawModuleConfirmation(Rect outer)
        {
            var m=pendingModule;var d=activeShipDefinition;
            if(m==null)return;
            if(d!=moduleShopOwner||dockedStation!=moduleShopStation){pendingModule=null;return;}
            float width=Mathf.Min(460,outer.width-24),height=322;
            Rect p=new Rect(outer.center.x-width/2,outer.center.y-height/2,width,height);
            DrawOpaqueDockingBackground(p);GUI.Box(p,"Purchase & Install");
            var wrap=new GUIStyle(GUI.skin.label){wordWrap=true};
            DrawReadoutInset(new Rect(p.x+16,p.y+35,84,84));
            GUI.Label(new Rect(p.x+112,p.y+35,p.width-128,25),m.name,new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold});
            GUI.Label(new Rect(p.x+112,p.y+62,p.width-128,22),"Cost: "+(freeStuff?0:m.price).ToString("N0")+" ₵");
            GUI.Label(new Rect(p.x+112,p.y+84,p.width-128,22),"Slots: "+m.slots);
            GUI.Label(new Rect(p.x+16,p.yMax-66,p.width-32,20),PaymentSource(freeStuff?0:m.price));
            GUI.Label(new Rect(p.x+16,p.y+128,p.width-32,42),"Power: "+ModulePowerDescription(m),wrap);
            GUI.Label(new Rect(p.x+16,p.y+172,p.width-32,72),ModuleUsage(m),wrap);
            float bw=(p.width-38)/2;
            if(GUI.Button(new Rect(p.x+16,p.yMax-42,bw,30),"Cancel")){pendingModule=null;return;}
            bool old=GUI.enabled;GUI.enabled=old&&CanInstallShopModule(m,d);
            if(GUI.Button(new Rect(p.x+22+bw,p.yMax-42,bw,30),"Confirm Purchase")){
                long cost=freeStuff?0:m.price;if(!TrySpendCredits(cost,EarningsKind.Modules)){GUI.enabled=old;return;}
                d.moduleInvestment+=cost;d.installedModules=d.installedModules.Concat(new[]{m.id}).ToArray();Log(ShipLog.Category.Commerce,m.name+" installed.");
                SyncModuleStates();pendingModule=null;selectedShopModule=null;
            }
            GUI.enabled=old;
        }
    }
}
