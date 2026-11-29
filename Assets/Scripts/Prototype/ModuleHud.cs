using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const int ModulePanelCount=3;
        private const float ModulePanelGap=6f;
        private sealed class ModuleState { public int power; public bool active; public float readyAt; public int charges; }
        private readonly Dictionary<string,ModuleState> moduleStates=new Dictionary<string,ModuleState>();
        private ShipDefinition moduleOwner;
        private string[] InstalledModuleIds=>activeShipDefinition?.installedModules??Array.Empty<string>();
        private void SyncModuleStates()
        {
            if(!ReferenceEquals(moduleOwner,activeShipDefinition)){moduleStates.Clear();moduleOwner=activeShipDefinition;}
            var ids=InstalledModuleIds;
            foreach(var id in moduleStates.Keys.ToArray())if(!ids.Contains(id))moduleStates.Remove(id);
            foreach(var id in ids)if(!moduleStates.ContainsKey(id))moduleStates[id]=new ModuleState{charges=id=="probe"?1:0};
        }
        private static int ModulePowerRequirement(string id)
        {
            switch(id){
                case "tractor":case "repair":case "jammer":return 3;
                case "salvage":case "mining":case "market_receiver":case "cartography":case "iff":return 2;
                case "cloak":case "emp":return 4;
                case "radiation":case "interdictor":case "transwarp":return 6;
                default:return 0;
            }
        }
        private int ModulePowerUsed { get { SyncModuleStates();return moduleStates.Values.Sum(s=>s.power); } }
        private bool ModuleConditions(string id,ModuleState s)
        {
            if(s.power<ModulePowerRequirement(id))return false;
            if(id=="tractor"&&systemPower[4]<3||id=="probe"&&systemPower[4]<2)return false;
            if((id=="radiation"||id=="emp")&&systemPower[1]!=0||id=="transwarp"&&systemPower[3]!=0)return false;
            if(id=="repair"&&PowerUsed!=s.power)return false;
            return true;
        }
        private void UpdateModuleEffects()
        {
            SyncModuleStates();
            foreach(var pair in moduleStates)
            {
                var s=pair.Value;
                if(!s.active)continue;
                if(!ModuleConditions(pair.Key,s)){s.active=false;continue;}
                if(pair.Key=="repair")
                {
                    var d=ship==null?null:ship.GetComponent<ShipDurability>();
                    if(d==null||d.IsDestroyed||d.Hull>=d.MaxHull){s.active=false;continue;}
                    d.RepairHull(10f*Time.deltaTime);
                }
            }
        }
        private void DrawModulePowerRows(float x,float y,float w,float row,GUIStyle small)
        {
            foreach(string id in InstalledModuleIds)
            {
                if(ModulePowerRequirement(id)==0||id=="iff")continue;
                var s=moduleStates[id];
                var m=ModuleDefinition.Catalogue.FirstOrDefault(a=>a.id==id);
                GUI.Label(new Rect(x,y,w,13),id=="market_receiver"?"SIGNAL RECEIVER":(m?.name??id).ToUpperInvariant(),small);
                float h=Mathf.Max(8,row-14);
                if(GUI.Button(new Rect(x,y+13,18,h),"-"))s.power=Mathf.Max(0,s.power-1);
                if(GUI.Button(new Rect(x+w-18,y+13,18,h),"+")&&PowerUsed<ReactorCapacity)s.power=Mathf.Min(6,s.power+1);
                float step=(w-40)/6;
                for(int j=0;j<6;j++){
                    var r=new Rect(x+20+j*step,y+13,Mathf.Max(1,step),h);
                    if(GUI.Button(r,GUIContent.none,GUIStyle.none)&&PowerUsed-s.power+j+1<=ReactorCapacity)s.power=j+1;
                    DrawRadarLine(new Rect(r.x,r.y+2,Mathf.Max(1,r.width-2),Mathf.Max(3,h-4)),j<s.power?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
                }
                y+=row;
            }
        }
        private Rect ModulePanelRect(int index)
        {
            Rect area=ModuleHudRect();
            float width=Mathf.Max(0f,(area.width-ModulePanelGap*(ModulePanelCount-1))/ModulePanelCount);
            return new Rect(area.x+index*(width+ModulePanelGap),area.y,width,area.height);
        }
        private void DrawModuleHud()
        {
            SyncModuleStates();
            var ids=InstalledModuleIds;
            for(int i=0;i<ModulePanelCount;i++)
            {
                Rect p=ModulePanelRect(i);
                if(p.width<=0)continue;
                GUI.Box(p,GUIContent.none);
                if(i>=ids.Length)continue;
                string id=ids[i];var s=moduleStates[id];
                var m=ModuleDefinition.Catalogue.FirstOrDefault(a=>a.id==id);
                if(m==null)continue;
                var label=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter,fontSize=11};
                GUI.Label(new Rect(p.x+3,p.y+4,p.width-6,34),m.name.ToUpperInvariant(),label);
                GUI.Label(new Rect(p.x+3,p.y+42,p.width-6,32),m.description,label);
                string info=ModulePowerRequirement(id)>0?"Power "+s.power+" / "+ModulePowerRequirement(id):id=="probe"?"Fire Control 2":"";
                GUI.Label(new Rect(p.x+3,p.y+78,p.width-6,25),info,label);
                if(id=="probe")GUI.Label(new Rect(p.x+3,p.y+106,p.width-6,24),"Probes "+s.charges+" / 5",label);
                if(id=="repair"&&ship!=null){
                    var d=ship.GetComponent<ShipDurability>();
                    if(d!=null)GUI.Label(new Rect(p.x+3,p.y+106,p.width-6,42),d.Hull.ToString("0")+" / "+d.MaxHull.ToString("0")+" HP\n+10 HP/sec",label);
                }
                bool implemented=id=="repair";
                string status=!implemented?"Effect pending":s.active?"ACTIVE":ModuleConditions(id,s)?"READY":"Insufficient power";
                GUI.Label(new Rect(p.x+3,p.yMax-60,p.width-6,24),status,label);
                bool old=GUI.enabled;GUI.enabled=old&&implemented&&(s.active||ModuleConditions(id,s));
                if(GUI.Button(new Rect(p.x+4,p.yMax-32,p.width-8,26),s.active?"STOP":"USE"))s.active=!s.active;
                GUI.enabled=old;
            }
        }
        private void DrawModuleConsumables(Rect area)
        {
            SyncModuleStates();
            DrawDroneSupply(area.x,area.y,area.width);
            if(!moduleStates.TryGetValue("probe",out var s))return;
            GUI.Label(new Rect(area.x,area.y+100,area.width,24),"Reconnaissance probes: "+s.charges+" / 5   Unit price: 1,000 ₵");
            int count=(int)Math.Min(5-s.charges,Math.Max(0,playerCredits/1000));
            bool old=GUI.enabled;GUI.enabled=old&&count>0;
            if(GUI.Button(new Rect(area.x,area.y+128,area.width,28),"Purchase "+count+" probes — "+(count*1000)+" ₵")){playerCredits-=count*1000;s.charges+=count;}
            GUI.enabled=old;
        }
    }
}
