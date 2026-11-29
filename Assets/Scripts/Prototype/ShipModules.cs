using System;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Vector2 moduleScroll;
        private void DrawModules(Rect rect)
        {
            var d=activeShipDefinition;if(d==null||!HasHangar(dockedStation))return;
            var all=ModuleDefinition.Catalogue;
            int used=all.Where(m=>Array.IndexOf(d.installedModules,m.id)>=0).Sum(m=>m.slots);
            GUI.Label(new Rect(rect.x,rect.y,rect.width,24),"Module Slots: "+used+" / "+d.auxiliarySlots+"    Credits: "+playerCredits.ToString("N0")+" ₵");
            var visible=all.Where(m=>StationOffersModule(dockedStation,m)||Array.IndexOf(d.installedModules,m.id)>=0).ToArray();
            float w=Mathf.Max(1,rect.width-20);
            moduleScroll=GUI.BeginScrollView(new Rect(rect.x,rect.y+26,rect.width,Mathf.Max(1,rect.height-26)),moduleScroll,new Rect(0,0,w,Mathf.Max(30,visible.Length*68)));
            if(visible.Length==0)GUI.Label(new Rect(0,0,w,24),"No modules available.");
            for(int i=0;i<visible.Length;i++)
            {
                var m=visible[i];float y=i*68;
                bool installed=Array.IndexOf(d.installedModules,m.id)>=0;
                bool compatible=m.Compatible(d);
                GUI.Label(new Rect(0,y,w,22),m.name+" | "+m.slots+" slots | "+m.price.ToString("N0")+" ₵");
                GUI.Label(new Rect(0,y+22,w*.68f,22),installed?(ModuleImplemented(m.id)?"Installed":"Installed (effect pending)"):!compatible?"Incompatible hull":used+m.slots>d.auxiliarySlots?"Insufficient slots":m.description);
                bool old=GUI.enabled;
                GUI.enabled=old&&(installed||StationOffersModule(dockedStation,m)&&compatible&&used+m.slots<=d.auxiliarySlots&&playerCredits>=m.price);
                if(GUI.Button(new Rect(w*.69f,y+22,w*.31f,30),installed?"Remove":"Purchase & Install"))
                {
                    if(installed){d.installedModules=d.installedModules.Where(id=>id!=m.id).ToArray();long refund=m.price/3;playerCredits+=refund;d.moduleInvestment=Math.Max(0,d.moduleInvestment-m.price);Log(ShipLog.Category.Commerce,m.name+" removed.");}
                    else {playerCredits-=m.price;d.moduleInvestment+=m.price;d.installedModules=d.installedModules.Concat(new[]{m.id}).ToArray();Log(ShipLog.Category.Commerce,m.name+" installed.");}
                    SyncModuleStates();
                }
                GUI.enabled=old;
            }
            GUI.EndScrollView();
        }
    }
}
