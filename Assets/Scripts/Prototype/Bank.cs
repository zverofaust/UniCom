using UnityEngine;

namespace UniCom.Prototype
{
    // Commonwealth Galactic Bank: which stations have it, deposits, withdrawals and the bank page.
    public sealed partial class SpaceMovementPrototype
    {
        private string bankAmountText="";
        private static bool HasBank(GalaxyChunkPrototype.Body station)=>station!=null&&station.Kind==GalaxyChunkPrototype.BodyKind.Station&&
            (IsUniversalServiceStation(station)||station.StationType==GalaxyChunkPrototype.StationArchetype.CommercialHub);
        private string bankWithdrawalAmountText="";
        private Vector2 bankPageScroll;

        private static string BankCreditLabel(long amount)=>amount.ToString("N0")+" ₵";
        private long BankTransferMaximum(bool deposit)
        {
            long source=deposit?playerCredits:playerBankCredits;
            long destination=deposit?playerBankCredits:playerCredits;
            return System.Math.Max(0L,System.Math.Min(source,long.MaxValue-destination));
        }
        private static bool ValidBankAmount(string text,long maximum,out long amount)
        {
            return long.TryParse(text,out amount)&&amount>0&&amount<=maximum;
        }
        private bool CompleteBankTransfer(bool deposit,long amount)
        {
            if(!IsDocked||!HasBank(dockedStation)||amount<=0||amount>BankTransferMaximum(deposit))return false;
            if(deposit){playerCredits-=amount;playerBankCredits+=amount;}
            else{playerBankCredits-=amount;playerCredits+=amount;}
            Log(ShipLog.Category.Commerce,"CGB "+(deposit?"deposit: ":"withdrawal: ")+BankCreditLabel(amount)+".");
            return true;
        }
        private void DrawBankBalanceRow(Rect row,string account,string balance,GUIStyle label,GUIStyle value)
        {
            float divider=row.width*.56f;
            DrawReadoutInset(new Rect(row.x,row.y,divider-1f,row.height));
            DrawReadoutInset(new Rect(row.x+divider,row.y,row.width-divider,row.height));
            GUI.Label(new Rect(row.x+8f,row.y,divider-16f,row.height),account,label);
            GUI.Label(new Rect(row.x+divider+8f,row.y,row.width-divider-16f,row.height),balance,value);
        }
        private void DrawBankTransferPanel(Rect panel,bool deposit,ref string amountText)
        {
            DrawReadoutInset(panel);
            float x=panel.x+10f,y=panel.y+5f,w=panel.width-20f;
            var title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=13};
            var right=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight,fontSize=11,clipping=TextClipping.Clip};
            long maximum=BankTransferMaximum(deposit);
            float labelWidth=Mathf.Min(120f,w*.36f);
            float maxWidth=Mathf.Min(56f,w*.22f);
            GUI.Label(new Rect(x,y,w*.5f,22f),deposit?"Deposit":"Withdrawal",title);
            GUI.Label(new Rect(x+w*.5f,y,w*.5f,22f),"Available: "+BankCreditLabel(maximum),right);
            GUI.Label(new Rect(x,y+27f,labelWidth,24f),"Transfer Amount");
            bool old=GUI.enabled;
            GUI.enabled=old&&maximum>0;
            amountText=GUI.TextField(new Rect(x+labelWidth,y+26f,Mathf.Max(1f,w-labelWidth-maxWidth-8f),26f),amountText??"",19);
            if(GUI.Button(new Rect(x+w-maxWidth,y+26f,maxWidth,26f),"Max")){
                amountText=maximum.ToString();GUI.FocusControl(null);
            }
            long entered;
            long.TryParse(amountText,out entered);
            // A normalized slider avoids float overflow and preserves exact
            // integer text unless the player actually moves the slider.
            float fraction=maximum>0?(float)((decimal)System.Math.Max(0L,System.Math.Min(entered,maximum))/maximum):0f;
            float slider=GUI.HorizontalSlider(new Rect(x,y+61f,w,18f),fraction,0f,1f);
            if(slider!=fraction){
                decimal selected=(decimal)Mathf.Clamp01(slider)*maximum;
                amountText=((long)System.Math.Round(selected,0,System.MidpointRounding.AwayFromZero)).ToString();
                GUI.FocusControl(null);
            }
            bool valid=ValidBankAmount(amountText,maximum,out long amount);
            GUI.enabled=old&&valid;
            float buttonWidth=Mathf.Min(170f,w);
            if(GUI.Button(new Rect(x+w-buttonWidth,panel.yMax-32f,buttonWidth,27f),"Complete Transaction")&&CompleteBankTransfer(deposit,amount))
                amountText="";
            GUI.enabled=old;
        }
        private void DrawBankPage(Rect area,GUIStyle heading,GUIStyle paragraph)
        {
            // Both transaction panels remain usable in shorter station windows.
            const float contentHeight=418f;
            float width=Mathf.Max(1f,area.width-(area.height<contentHeight?18f:0f));
            bankPageScroll=GUI.BeginScrollView(area,bankPageScroll,new Rect(0,0,width,contentHeight),false,area.height<contentHeight);
            GUI.Label(new Rect(0,0,width,26f),"Commonwealth Galactic Bank (CGB)",heading);
            var tableHeader=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=11};
            var headerRight=new GUIStyle(tableHeader){alignment=TextAnchor.MiddleRight};
            var accountStyle=new GUIStyle(GUI.skin.label){fontSize=12};
            var balanceStyle=new GUIStyle(accountStyle){alignment=TextAnchor.MiddleRight,fontStyle=FontStyle.Bold};
            DrawBankBalanceRow(new Rect(0,32f,width,22f),"ACCOUNT","BALANCE",tableHeader,headerRight);
            DrawBankBalanceRow(new Rect(0,55f,width,26f),"CGB Balance",BankCreditLabel(playerBankCredits),accountStyle,balanceStyle);
            DrawBankBalanceRow(new Rect(0,82f,width,26f),"Shipboard Credits",BankCreditLabel(playerCredits),accountStyle,balanceStyle);
            DrawBankTransferPanel(new Rect(0,118f,width,124f),true,ref bankAmountText);
            DrawBankTransferPanel(new Rect(0,250f,width,124f),false,ref bankWithdrawalAmountText);
            GUI.Label(new Rect(0,382f,width,36f),"Credits deposited with CGB remain safe if your ship is destroyed. Shipboard credits are lost on destruction.",paragraph);
            GUI.EndScrollView();
        }
    }
}
