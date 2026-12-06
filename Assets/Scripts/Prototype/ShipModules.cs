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
        private bool pendingModuleRemoval;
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
        private bool CanInstallShopModule(ModuleDefinition m,ShipDefinition d)
        {
            if(m==null||d==null||!HasHangar(dockedStation)||!StationOffersModule(dockedStation,m)||!m.Compatible(d)||AvailablePurchaseCredits<(freeStuff?0:m.price)||d.installedModules.Contains(m.id))return false;
            if(IsMarketReceiver(m.id)&&d.installedModules.Any(IsMarketReceiver))return false;
            var slots=ModuleSlotContents(d);
            return selectedModuleSlot>=0&&selectedModuleSlot<d.auxiliarySlots&&slots[selectedModuleSlot]==null&&slots.Count(a=>a!=null)+m.slots<=d.auxiliarySlots;
        }
        private void DrawModules(Rect rect)
        {
            var d=activeShipDefinition;if(d==null||!HasHangar(dockedStation))return;
            if(!ReferenceEquals(moduleShopOwner,d)||moduleShopStation!=dockedStation){moduleShopOwner=d;moduleShopStation=dockedStation;selectedModuleSlot=-1;selectedShopModule=null;pendingModule=null;moduleScroll=Vector2.zero;}
            var slots=ModuleSlotContents(d);
            DrawModuleSockets(new Rect(rect.x,rect.y,rect.width,112),d,true);
            GUI.Label(new Rect(rect.x,rect.y+114,rect.width,20),"Module Slots: "+slots.Count(a=>a!=null)+" / "+d.auxiliarySlots+"    Available: "+AvailablePurchaseCredits.ToString("N0")+" ₵");
            DrawPaymentSourceSelector(new Rect(rect.x,rect.y+114,rect.width,20));
            if(selectedModuleSlot<0||selectedModuleSlot>=d.auxiliarySlots)return;
            var installed=slots[selectedModuleSlot];
            var list=new Rect(rect.x,rect.y+138,rect.width,Mathf.Max(24,rect.height-180));
            DrawReadoutInset(list);
            var visible=ModuleDefinition.Catalogue.Where(m=>StationOffersModule(dockedStation,m)||d.installedModules.Contains(m.id)).ToArray();
            float w=Mathf.Max(1,list.width-24),y=24;
            var right=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight};
            moduleScroll=GUI.BeginScrollView(new Rect(list.x+4,list.y+4,list.width-8,list.height-8),moduleScroll,new Rect(0,0,w,Mathf.Max(30,24+3*25+visible.Length*26)));
            GUI.Label(new Rect(5,0,w*.6f,22),"Module Type");GUI.Label(new Rect(w*.6f,0,w*.15f,22),"Slots",right);GUI.Label(new Rect(w*.75f,0,w*.25f-5,22),"Cost (₵)",right);
            string[] categories={"EXPLORATION","UTILITY","SECURITY"};
            for(int cat=0;cat<3;cat++){
                GUI.Label(new Rect(4,y,w-8,23),categories[cat],new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold});y+=25;
                foreach(var m in visible.Where(a=>ModuleCategory(a.id)==cat).OrderBy(a=>!a.Compatible(d)).ThenBy(a=>a.price).ThenBy(a=>a.slots)){
                    bool owned=d.installedModules.Contains(m.id),compatible=m.Compatible(d);
                    string status=owned?"Installed":!compatible?"Incompatible hull":IsMarketReceiver(m.id)&&d.installedModules.Any(IsMarketReceiver)?"Only one market receiver per ship":slots.Count(a=>a!=null)+m.slots>d.auxiliarySlots?"Insufficient slots":AvailablePurchaseCredits<(freeStuff?0:m.price)?"Insufficient credits":"";
                    Rect row=new Rect(3,y,w-6,25);
                    bool selectable=installed==null&&compatible&&!owned;
                    if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&row.Contains(Event.current.mousePosition)&&selectable){selectedShopModule=m;Event.current.Use();}
                    if(selectedShopModule==m)DrawRadarLine(row,new Color(.18f,.35f,.45f));
                    else if(((int)y/26)%2==0)DrawRadarLine(row,new Color(.10f,.15f,.19f));
                    Color oldColor=GUI.contentColor;if(!compatible||owned)GUI.contentColor=new Color(.48f,.53f,.58f);
                    GUI.Label(new Rect(6,y,w*.6f-6,25),new GUIContent(m.name,status));
                    GUI.Label(new Rect(w*.6f,y,w*.15f,25),m.slots.ToString(),right);
                    GUI.Label(new Rect(w*.75f,y,w*.25f-5,25),(freeStuff?0:m.price).ToString("N0"),right);
                    GUI.contentColor=oldColor;y+=26;
                }
            }
            GUI.EndScrollView();
            Rect action=new Rect(rect.x,rect.yMax-34,rect.width,32);
            bool previous=GUI.enabled;
            GUI.enabled=previous&&installed==null&&CanInstallShopModule(selectedShopModule,d);
            if(GUI.Button(action,selectedShopModule==null?"Select a Module":"Purchase & Install")){
                pendingModule=selectedShopModule;pendingModuleRemoval=false;
            }
            GUI.enabled=previous;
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
                case "interdictor":return "Activate to create a temporary artificial gravity well that disrupts relativistic travel within 150 SU.";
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
            float width=Mathf.Min(460,outer.width-24),height=pendingModuleRemoval?180:322;
            Rect p=new Rect(outer.center.x-width/2,outer.center.y-height/2,width,height);
            DrawOpaqueDockingBackground(p);GUI.Box(p,pendingModuleRemoval?"Uninstall "+m.name:"Purchase & Install");
            var wrap=new GUIStyle(GUI.skin.label){wordWrap=true};
            if(pendingModuleRemoval)GUI.Label(new Rect(p.x+16,p.y+36,p.width-32,90),"Are you sure you want to Uninstall this Module? It will be permanently destroyed.",wrap);
            else{
                DrawReadoutInset(new Rect(p.x+16,p.y+35,84,84));
                GUI.Label(new Rect(p.x+112,p.y+35,p.width-128,25),m.name,new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold});
                GUI.Label(new Rect(p.x+112,p.y+62,p.width-128,22),"Cost: "+(freeStuff?0:m.price).ToString("N0")+" ₵");
                GUI.Label(new Rect(p.x+112,p.y+84,p.width-128,22),"Slots: "+m.slots);
                GUI.Label(new Rect(p.x+16,p.yMax-66,p.width-32,20),PaymentSource(freeStuff?0:m.price));
                GUI.Label(new Rect(p.x+16,p.y+128,p.width-32,42),"Power: "+ModulePowerDescription(m),wrap);
                GUI.Label(new Rect(p.x+16,p.y+172,p.width-32,72),ModuleUsage(m),wrap);
            }
            float bw=(p.width-38)/2;
            if(GUI.Button(new Rect(p.x+16,p.yMax-42,bw,30),"Cancel")){pendingModule=null;return;}
            bool old=GUI.enabled;GUI.enabled=old&&(pendingModuleRemoval?d!=null&&d.installedModules.Contains(m.id)&&!d.IsBuiltInModule(m.id):CanInstallShopModule(m,d));
            if(GUI.Button(new Rect(p.x+22+bw,p.yMax-42,bw,30),pendingModuleRemoval?"Confirm Removal":"Confirm Purchase")){
                if(pendingModuleRemoval){d.installedModules=d.installedModules.Where(id=>id!=m.id).ToArray();RemoveModuleInvestment(d,m);Log(ShipLog.Category.Commerce,m.name+" permanently removed (no refund).");}
                else{long cost=freeStuff?0:m.price;if(!TrySpendCredits(cost,EarningsKind.Modules)){GUI.enabled=old;return;}d.moduleInvestment+=cost;d.installedModules=d.installedModules.Concat(new[]{m.id}).ToArray();Log(ShipLog.Category.Commerce,m.name+" installed.");}
                SyncModuleStates();pendingModule=null;selectedShopModule=null;
            }
            GUI.enabled=old;
        }
    }
}
