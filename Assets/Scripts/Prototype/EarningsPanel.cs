using System;
using UnityEngine;

namespace UniCom.Prototype
{
    // The game's side of the earnings ledger: timing, saving and the developer report window.
    // The figures are in EarningsLedger.cs.
    public sealed partial class SpaceMovementPrototype
    {
        private readonly EarningsLedger earnings=new EarningsLedger();
        private bool earningsVisible;
        private bool earningsShowTotal;
        private float earningsCopiedUntil;

        private Rect EarningsRect()
        {
            const float width=460f,height=498f;
            return new Rect(Mathf.Max(4f,(Screen.width-width)*.5f),Mathf.Max(4f,(Screen.height-height)*.5f),width,height);
        }

        private void TickEarnings(float seconds)
        {
            bool travelling=autopilotActive||relativisticDriveEngaged||jumpTransitActive;
            earnings.Tick(seconds,travelling,freeStuff||teleportEnabled);
        }

        private void DrawEarningsReport()
        {
            if(!earningsVisible)return;
            Rect panel=EarningsRect();
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,"EARNINGS REPORT");
            float x=panel.x+10f,width=panel.width-20f,y=panel.y+28f;
            if(GUI.Toggle(new Rect(x,y,width*.5f-2f,24f),!earningsShowTotal,"This Measurement","Button"))earningsShowTotal=false;
            if(GUI.Toggle(new Rect(x+width*.5f+2f,y,width*.5f-2f,24f),earningsShowTotal,"All Recorded","Button"))earningsShowTotal=true;
            EarningsPeriod period=earningsShowTotal?earnings.Total:earnings.Measurement;
            y+=30f;
            GUI.Label(new Rect(x,y,width,20f),"Time played "+EarningsLedger.Duration(period.Seconds)+
                "   |   travelling "+EarningsLedger.Duration(period.TravelSeconds));
            y+=20f;
            if(period.DevtoolsUsed)GUI.Label(new Rect(x,y,width,20f),"Developer tools used: not a fair test.");
            y+=22f;
            var left=new GUIStyle(GUI.skin.label){fontSize=12};
            var right=new GUIStyle(left){alignment=TextAnchor.UpperRight};
            void Row(string name,string received,string paid,string net,string hourly)
            {
                GUI.Label(new Rect(x,y,100f,19f),name,left);
                GUI.Label(new Rect(x+100f,y,80f,19f),received,right);
                GUI.Label(new Rect(x+180f,y,80f,19f),paid,right);
                GUI.Label(new Rect(x+260f,y,90f,19f),net,right);
                GUI.Label(new Rect(x+350f,y,90f,19f),hourly,right);
                y+=19f;
            }
            string Amount(long value)=>value==0?"—":EarningsLedger.Number(value);
            string Hourly(long value)=>Amount((long)period.PerHour(value));
            Row("Source","Received","Paid","Net","Per hour");
            for(int i=0;i<EarningsPeriod.KindCount;i++)
            {
                var kind=(EarningsKind)i;
                Row(kind.ToString(),Amount(period.In[i]),Amount(period.Out[i]),Amount(period.Net(kind)),Hourly(period.Net(kind)));
            }
            y+=6f;
            Row("Earned","","",Amount(period.Earned),Hourly(period.Earned));
            Row("Spending","","",Amount(period.Spending),Hourly(period.Spending));
            Row("Losses","","",Amount(period.Losses),Hourly(period.Losses));
            Row("Overall","","",Amount(period.Total),Hourly(period.Total));
            y+=4f;
            GUI.Label(new Rect(x,y,width,19f),"Trading counts cargo when bought, so it dips until you sell.",left);
            float third=(width-8f)/3f,bottom=panel.yMax-34f;
            if(GUI.Button(new Rect(x,bottom,third,26f),Time.unscaledTime<earningsCopiedUntil?"Copied":"Copy Report"))
            {
                GUIUtility.systemCopyBuffer=EarningsLedger.Report(period,earningsShowTotal?"all recorded":"this measurement");
                earningsCopiedUntil=Time.unscaledTime+2f;
            }
            if(ConfirmButton(new Rect(x+third+4f,bottom,third,26f),"earnings:reset","New Measurement"))earnings.Measurement.Clear();
            if(GUI.Button(new Rect(x+2f*(third+4f),bottom,third,26f),"Close"))earningsVisible=false;
            if(Event.current.isMouse&&panel.Contains(Event.current.mousePosition))Event.current.Use();
        }

        private SavedEarnings CaptureEarnings()=>
            new SavedEarnings{total=CaptureEarnings(earnings.Total),measurement=CaptureEarnings(earnings.Measurement)};

        private static SavedEarningsPeriod CaptureEarnings(EarningsPeriod period)
        {
            var lines=new SavedEarningsLine[EarningsPeriod.KindCount];
            for(int i=0;i<lines.Length;i++)
                lines[i]=new SavedEarningsLine{kind=((EarningsKind)i).ToString(),received=period.In[i],paid=period.Out[i]};
            return new SavedEarningsPeriod{seconds=period.Seconds,travelSeconds=period.TravelSeconds,devtools=period.DevtoolsUsed,lines=lines};
        }

        // A save made before earnings were recorded starts from nothing.
        private void RestoreEarnings(SavedEarnings save)
        {
            earnings.Clear();
            if(save==null)return;
            RestoreEarnings(earnings.Total,save.total);
            RestoreEarnings(earnings.Measurement,save.measurement);
        }

        private static void RestoreEarnings(EarningsPeriod period,SavedEarningsPeriod save)
        {
            if(save==null)return;
            period.Seconds=save.seconds;
            period.TravelSeconds=save.travelSeconds;
            period.DevtoolsUsed=save.devtools;
            if(save.lines==null)return;
            foreach(SavedEarningsLine line in save.lines)
            {
                if(line==null||!Enum.TryParse(line.kind,out EarningsKind kind))continue;
                period.In[(int)kind]=line.received;
                period.Out[(int)kind]=line.paid;
            }
        }
    }
}
