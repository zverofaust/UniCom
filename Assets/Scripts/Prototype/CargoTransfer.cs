using UnityEngine;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The Cargo Transfer window: moving cargo between the ship and a wreck (#88), and what a wreck holds.
    public sealed partial class SpaceMovementPrototype
    {
        private const int CargoTransferWindow=15;
        private const float CargoTransferRange=50f;
        // Each unit aboard a destroyed ship has this chance of surviving.
        private const float CargoSurvivalChance=.25f;

        private Recoverable cargoTransferTarget;
        private int transferGive=-1,transferTake=-1;
        private string transferGiveText="",transferTakeText="";
        private Vector2 transferGiveScroll,transferTakeScroll;
        private Vector2? cargoTransferPosition;

        private bool CargoTransferOpen=>cargoTransferTarget!=null&&cargoTransferTarget==selectedRecoverable&&
            CanTransferCargo(cargoTransferTarget);

        private bool CanTransferCargo(Recoverable wreck)=>wreck.kind=="wreck"&&recoverables.Contains(wreck)&&
            !IsDocked&&!playerWrecked&&!lifepodActive&&!jumpTransitActive&&!relativisticDriveEngaged&&
            Vector3.Distance(ship.position,wreck.position)<=CargoTransferRange;

        private void OpenCargoTransfer(Recoverable wreck)
        {
            cargoTransferTarget=wreck;
            transferGive=transferTake=-1;
            transferGiveText=transferTakeText="";
            transferGiveScroll=transferTakeScroll=Vector2.zero;
            RaiseWindow(CargoTransferWindow);
        }

        // How many of a stack survive the ship's destruction.
        private static int SurvivingUnits(int units)
        {
            int survived=0;
            for(int i=0;i<units;i++)if(UnityEngine.Random.value<CargoSurvivalChance)survived++;
            return survived;
        }

        // What is left of a destroyed ship's cargo. Taking it is theft unless the ship was a pirate's.
        private static void FillWreckCargo(Recoverable wreck,WorldTraffic.CargoManifest hold,bool stolen)
        {
            wreck.cargoStolen=stolen;
            for(int i=0;i<wreck.cargo.Length;i++)wreck.cargo[i]=SurvivingUnits(hold.Quantity((Commodity)i));
        }

        // The player's own surviving cargo keeps any stolen marks it already had.
        private void LeavePlayerCargo(Recoverable wreck)
        {
            for(int i=0;i<wreck.cargo.Length;i++)
                StowInWreck(wreck,i,SurvivingUnits(playerCargo.Quantity((Commodity)i)));
        }

        private static int WreckQuantity(Recoverable wreck,int commodity)=>
            wreck.cargo[commodity]+wreck.stowed.Quantity((Commodity)commodity);

        private static int WreckCargoUsed(Recoverable wreck)
        {
            int total=wreck.stowed.Total;
            foreach(int units in wreck.cargo)total+=units;
            return total;
        }

        private static int WreckCapacity(Recoverable wreck)=>
            wreck.definition==null?0:Mathf.Max(0,Mathf.FloorToInt(wreck.definition.cargoCapacity));

        private int RoomInWreck(Recoverable wreck)=>Mathf.Max(0,WreckCapacity(wreck)-WreckCargoUsed(wreck));
        private int RoomInHold()=>Mathf.Max(0,PlayerCargoCapacity-PlayerCargoUsed);

        private void StowInWreck(Recoverable wreck,int commodity,int units)
        {
            int held=playerCargo.Quantity((Commodity)commodity);
            int moved=playerCargo.MoveTo(wreck.stowed,(Commodity)commodity,units);
            if(moved<=0)return;
            int before=wreck.stowed.Quantity((Commodity)commodity)-moved;
            wreck.stowedCosts[commodity]=(wreck.stowedCosts[commodity]*before+playerAverageCosts[commodity]*moved)/(before+moved);
            if(moved==held)playerAverageCosts[commodity]=0;
        }

        // The player's own stowed cargo comes back first; the rest is loot. Returns the units of loot taken.
        private int TakeFromWreck(Recoverable wreck,int commodity,int units)
        {
            var good=(Commodity)commodity;
            units=Mathf.Min(units,Mathf.Min(WreckQuantity(wreck,commodity),RoomInHold()));
            if(units<=0)return 0;
            int held=playerCargo.Quantity(good);
            int returned=wreck.stowed.MoveTo(playerCargo,good,units);
            int loot=Mathf.Min(units-returned,wreck.cargo[commodity]);
            playerAverageCosts[commodity]=(playerAverageCosts[commodity]*held+wreck.stowedCosts[commodity]*returned)/(held+returned+loot);
            if(loot>0)
            {
                if(wreck.cargoStolen)playerCargo.AddStolen(good,loot,worldTraffic.SystemAt(wreck.position),marketTime);
                else playerCargo.Add(good,loot);
                wreck.cargo[commodity]-=loot;
            }
            Log(ShipLog.Category.Commerce,"Cargo transfer: took "+(returned+loot)+" "+CommodityMarket.Names[commodity]+
                (loot>0&&wreck.cargoStolen?" ("+loot+" stolen).":"."));
            return loot;
        }

        private Rect CargoTransferRect()
        {
            float width=Mathf.Min(500f,Screen.width-20f),height=Mathf.Min(340f,Screen.height-20f);
            return FloatingRect(cargoTransferPosition,new Rect((Screen.width-width)*.5f,(Screen.height-height)*.4f,width,height));
        }

        private void DrawCargoTransferWindow()
        {
            if(!CargoTransferOpen){cargoTransferTarget=null;return;}
            var wreck=cargoTransferTarget;
            Rect panel=DragPanel(CargoTransferRect(),CargoTransferWindow,ref cargoTransferPosition,36f);
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,GUIContent.none);
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,clipping=TextClipping.Clip};
            GUI.Label(new Rect(panel.x+8,panel.y+3,panel.width-44,20),"CARGO TRANSFER",heading);
            if(GUI.Button(new Rect(panel.xMax-30,panel.y+3,26,19),"X")){cargoTransferTarget=null;GUI.FocusControl(null);return;}

            float width=(panel.width-18f)*.5f,left=panel.x+6f,right=left+width+6f,top=panel.y+28f;
            float listHeight=panel.height-112f;
            GUI.Label(new Rect(left,top,width,20),"Your Ship  "+PlayerCargoUsed+" / "+PlayerCargoCapacity,heading);
            GUI.Label(new Rect(right,top,width,20),"Target  "+WreckCargoUsed(wreck)+" / "+WreckCapacity(wreck),heading);

            int give=transferGive,take=transferTake;
            DrawTransferList(new Rect(left,top+22,width,listHeight),null,ref transferGive,ref transferGiveScroll);
            DrawTransferList(new Rect(right,top+22,width,listHeight),wreck,ref transferTake,ref transferTakeScroll);

            int giveMaximum=transferGive<0?0:Mathf.Min(playerCargo.Quantity((Commodity)transferGive),RoomInWreck(wreck));
            int takeMaximum=transferTake<0?0:Mathf.Min(WreckQuantity(wreck,transferTake),RoomInHold());
            // A newly picked item starts at the most that can be moved.
            if(give!=transferGive){transferGiveText=giveMaximum.ToString();GUI.FocusControl(null);}
            if(take!=transferTake){transferTakeText=takeMaximum.ToString();GUI.FocusControl(null);}

            float y=top+26f+listHeight;
            transferGiveText=GUI.TextField(new Rect(left,y,width-46,24),transferGiveText??"",6);
            transferTakeText=GUI.TextField(new Rect(right+46,y,width-46,24),transferTakeText??"",6);
            bool old=GUI.enabled;
            int giving=TransferAmount(transferGiveText,giveMaximum),taking=TransferAmount(transferTakeText,takeMaximum);
            GUI.enabled=old&&giving>0;
            bool giveClicked=GUI.Button(new Rect(left+width-40,y,40,24),">");
            GUI.enabled=old&&taking>0;
            bool takeClicked=GUI.Button(new Rect(right,y,40,24),"<");
            GUI.enabled=old;
            if(giveClicked)
            {
                StowInWreck(wreck,transferGive,giving);
                Log(ShipLog.Category.Commerce,"Cargo transfer: moved "+giving+" "+CommodityMarket.Names[transferGive]+" to the wreck.");
                transferGiveText=Mathf.Min(playerCargo.Quantity((Commodity)transferGive),RoomInWreck(wreck)).ToString();
                if(playerCargo.Quantity((Commodity)transferGive)<=0)transferGive=-1;
                GUI.FocusControl(null);
            }
            if(takeClicked)
            {
                TakeFromWreck(wreck,transferTake,taking);
                transferTakeText=Mathf.Min(WreckQuantity(wreck,transferTake),RoomInHold()).ToString();
                if(WreckQuantity(wreck,transferTake)<=0)transferTake=-1;
                GUI.FocusControl(null);
            }

            var note=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=true};
            note.normal.textColor=new Color(1f,.65f,.25f);
            bool loot=false;
            foreach(int units in wreck.cargo)loot|=units>0;
            if(loot&&wreck.cargoStolen)GUI.Label(new Rect(left,y+28,panel.width-12,18),"Taking this wreck's cargo is theft: it is marked stolen.",note);
        }

        // Typed text as a number of units, limited to what can be moved.
        private static int TransferAmount(string text,int maximum)=>
            int.TryParse(text,out int amount)?Mathf.Clamp(amount,0,maximum):0;

        // The ship's hold when wreck is null.
        private void DrawTransferList(Rect area,Recoverable wreck,ref int selected,ref Vector2 scroll)
        {
            DrawReadoutInset(area);
            int rows=wreck==null?playerShipments.Shipments.Count:0;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
                if((wreck==null?playerCargo.Quantity((Commodity)i):WreckQuantity(wreck,i))>0)rows++;
            if(selected>=0&&(wreck==null?playerCargo.Quantity((Commodity)selected):WreckQuantity(wreck,selected))<=0)selected=-1;
            var name=new GUIStyle(GUI.skin.label){fontSize=11,clipping=TextClipping.Clip};
            var count=new GUIStyle(name){alignment=TextAnchor.MiddleRight};
            float width=area.width-20f;
            scroll=GUI.BeginScrollView(area,scroll,new Rect(0,0,width,Mathf.Max(1,rows*20f)));
            float y=0;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
            {
                int units=wreck==null?playerCargo.Quantity((Commodity)i):WreckQuantity(wreck,i);
                if(units<=0)continue;
                var row=new Rect(0,y,width,20);
                if(selected==i)DrawRadarLine(row,new Color(.18f,.35f,.45f));
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selected=i;
                DrawCommodityIcon(new Rect(2,y+2,16,16),i);
                GUI.Label(new Rect(22,y,width-72,20),CommodityMarket.Names[i],name);
                GUI.Label(new Rect(width-52,y,50,20),units.ToString(),count);
                y+=20;
            }
            // Shipments belong to a job and stay aboard.
            if(wreck==null)
                foreach(var shipment in playerShipments.Shipments)
                {
                    bool old=GUI.enabled;GUI.enabled=false;
                    GUI.Label(new Rect(22,y,width-72,20),"Cargo Shipment",name);
                    GUI.Label(new Rect(width-52,y,50,20),shipment.Volume.ToString(),count);
                    GUI.enabled=old;
                    y+=20;
                }
            if(rows==0)GUI.Label(new Rect(4,0,width,20),"Empty",name);
            GUI.EndScrollView();
        }

        // Salvage renders down the hull itself into a few stacks of materials (#88). Bigger ships give bigger stacks.
        private static readonly Commodity[] SalvageGoods=
            {Commodity.RawMaterials,Commodity.Fuel,Commodity.ManufacturedGoods,Commodity.AdvancedComponents};

        private static void SalvageStackRange(string shipType,out int low,out int high)
        {
            switch(shipType)
            {
                case "shuttle": low=3;high=8;break;
                case "cutter": low=3;high=12;break;
                case "corvette": low=3;high=14;break;
                case "frigate": low=6;high=22;break;
                case "merchant": low=8;high=26;break;
                case "transport": low=14;high=34;break;
                case "cruiser": low=18;high=39;break;
                case "battlecruiser": low=24;high=39;break;
                case "freighter":
                case "battleship": low=28;high=50;break;
                default: low=6;high=22;break;
            }
        }

        private void SalvageHull(Recoverable target)
        {
            string type=target.definition==null?"":target.definition.shipType;
            SalvageStackRange(type,out int low,out int high);
            bool small=type=="shuttle"||type=="cutter"||type=="corvette";
            var goods=(Commodity[])SalvageGoods.Clone();
            int stacks=UnityEngine.Random.Range(0,goods.Length+1);
            if(stacks==0)Log(ShipLog.Category.Commerce,ModuleName(extractionKind)+": nothing usable in the hull.");
            for(int i=0;i<stacks;i++)
            {
                int pick=UnityEngine.Random.Range(i,goods.Length);
                var good=goods[pick];goods[pick]=goods[i];
                int amount=UnityEngine.Random.Range(low,high+1);
                // The smallest ships lean towards the bottom of their range.
                if(small)amount=Mathf.Min(amount,UnityEngine.Random.Range(low,high+1));
                int accepted=Mathf.Min(amount,RoomInHold());
                playerCargo.Add(good,accepted);
                Log(ShipLog.Category.Commerce,ModuleName(extractionKind)+": recovered "+accepted+" units of "+CommodityMarket.Names[(int)good]+(amount>accepted?"; "+(amount-accepted)+" units lost to overflow":"")+".");
            }
            int lost=WreckCargoUsed(target);
            if(lost>0)Log(ShipLog.Category.Warning,lost+" units of cargo still aboard were lost with the hull.");
        }
    }
}
