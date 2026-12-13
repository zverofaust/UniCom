using UnityEngine;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // Jettisoning from the cargo hold, Cargo Shipment rows, and the two-click confirm button.
    public sealed partial class SpaceMovementPrototype
    {
        // A pressed button that is not confirmed in this time goes back to normal.
        private const float ConfirmSeconds=5f;
        private string confirmKey;
        private float confirmUntil;
        // The cargo row picked for jettison: a commodity or one shipment.
        private string selectedCargo;

        // True only on the second click.
        private bool ConfirmButton(Rect rect,string key,string label)
        {
            bool armed=confirmKey==key&&Time.unscaledTime<confirmUntil;
            var style=new GUIStyle(GUI.skin.button){fontSize=11};
            if(armed)
            {
                var red=new Color(1f,.3f,.25f);
                style.fontStyle=FontStyle.Bold;
                style.normal.textColor=style.hover.textColor=style.active.textColor=style.focused.textColor=red;
            }
            if(!GUI.Button(rect,armed?"CONFIRM":label,style))return false;
            if(armed)
            {
                confirmKey=null;
                return true;
            }
            confirmKey=key;
            confirmUntil=Time.unscaledTime+ConfirmSeconds;
            return false;
        }

        private static string CommodityKey(int commodity)=>"commodity:"+commodity;
        private static string ShipmentKey(Shipment shipment)=>"shipment:"+shipment.Id;

        private int CargoRowCount()
        {
            int count=playerShipments.Shipments.Count;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
                if(PlayerCargoQuantity((Commodity)i)>0)count++;
            return count;
        }

        // Makes a hold row selectable and marks it when selected.
        private void CargoRowSelector(Rect row,string key)
        {
            if(selectedCargo==key)DrawRadarLine(row,new Color(.18f,.35f,.45f));
            if(GUI.Button(row,GUIContent.none,GUIStyle.none))selectedCargo=key;
        }

        // Draws the shipment rows under the commodities and returns the next free row.
        private float DrawShipmentRows(float x,float row,float width,GUIStyle name,GUIStyle volume)
        {
            foreach(Shipment shipment in playerShipments.Shipments)
            {
                var rect=new Rect(x,row,width,20f);
                CargoRowSelector(rect,ShipmentKey(shipment));
                var nameRect=new Rect(x+20,row,width-75f,20f);
                GUI.Label(nameRect,shipment.Label,name);
                GUI.Label(new Rect(x+width-55f,row,55f,20f),shipment.Volume.ToString(),volume);
                string job=ShipmentWanted(shipment.Id)?"":" No active job: jettison to free the space.";
                QueueHudTooltip(nameRect,"For "+shipment.Destination+"."+job);
                row+=20f;
            }
            return row;
        }

        private void DrawJettisonButton(Rect rect)
        {
            int commodity=-1;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
                if(selectedCargo==CommodityKey(i)&&PlayerCargoQuantity((Commodity)i)>0)commodity=i;
            Shipment chosen=null;
            foreach(Shipment shipment in playerShipments.Shipments)
                if(selectedCargo==ShipmentKey(shipment))chosen=shipment;
            if(commodity<0&&chosen==null)selectedCargo=null;
            // Spooling up and autopilot flight allow it, and carry on; FTL itself does not.
            bool atFtl=relativisticDriveEngaged||jumpTransitActive;
            // A first click made before FTL does not carry over.
            if(atFtl&&confirmKey!=null&&confirmKey.StartsWith("jettison:"))confirmKey=null;
            bool old=GUI.enabled;
            GUI.enabled=old&&selectedCargo!=null&&!playerWrecked&&!atFtl;
            if(ConfirmButton(rect,"jettison:"+selectedCargo,atFtl?"No jettison at FTL":"Jettison Cargo"))
            {
                if(chosen!=null)JettisonShipment(chosen);
                else JettisonCommodity((Commodity)commodity);
                selectedCargo=null;
            }
            GUI.enabled=old;
        }

        // Jettisoned cargo is destroyed; nothing is left to recover.
        private void JettisonCommodity(Commodity commodity)
        {
            int removed=playerCargo.Remove(commodity,playerCargo.Quantity(commodity));
            playerAverageCosts[(int)commodity]=0;
            Log(ShipLog.Category.Commerce,"Jettisoned "+removed+" "+CommodityMarket.Names[(int)commodity]+".");
        }

        private void JettisonShipment(Shipment shipment)
        {
            if(playerShipments.Remove(shipment.Id))
                Log(ShipLog.Category.Commerce,"Jettisoned "+shipment.Label+" for "+shipment.Destination+" ("+shipment.Volume+" m³).");
        }
    }
}
