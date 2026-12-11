using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace UniCom.Prototype
{
    // The Economy Report saved as a plain-English text file, for review outside the game.
    // It runs its own copy of the economy, so saving changes nothing. Developer tool.
    public sealed partial class SpaceMovementPrototype
    {
        private string economySavedNote="";

        private static readonly int[] EconomyReportHours={1,2,12,50,100};
        // The owner's real-world reference for trade, in EconomyGood order: share of tonnage and of value.
        private static readonly string[] RealTonnage={"28-32%","7-9%","18-22%","8-10%","33-36%","under 2%","under 0.5%"};
        private static readonly string[] RealValue={"1.5-3%","7%","47%","9%","10%","21%","4%"};

        private void SaveEconomyReport()
        {
            try
            {
                string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs"));
                Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,"EconomyReport.txt");
                var pirateText=new StringBuilder();
                AppendPirateReport(pirateText);
                File.WriteAllText(path,SavedEconomyText()+pirateText,new UTF8Encoding(false));
                economySavedNote="Saved to "+path;
                Debug.Log("UniCom economy report saved: "+path);
            }
            catch(Exception error) when(error is IOException||error is UnauthorizedAccessException)
            {
                economySavedNote="Could not save: "+error.Message;
                Debug.LogWarning("UniCom economy report not saved: "+error.Message);
            }
        }

        private string SavedEconomyText()
        {
            var run=BuildEconomy();
            List<EconomyColony> colonies=new List<EconomyColony>(run.Colonies);
            var text=new StringBuilder();
            text.AppendLine("UNICOM ECONOMY REPORT");
            text.AppendLine("Galaxy seed "+galaxy.GalaxySeed+", "+galaxy.Stars.Count+" systems, "+colonies.Count+" colonies.");
            text.AppendLine("Stage 2: goods are used, made and carried by cargo ships (records, not flying ships). Your market does not use this yet.");

            var levels=new int[6];
            foreach(var colony in colonies)levels[Mathf.Clamp(colony.Level,0,5)]++;
            text.AppendLine();
            text.AppendLine("COLONIES BY LEVEL");
            for(int level=1;level<=5;level++)text.AppendLine("  Level "+level+": "+levels[level]);

            text.AppendLine();
            text.AppendLine("INDUSTRIES (how many, their combined size, and full output per 10-minute cycle)");
            for(int type=1;type<=(int)EconomyIndustry.UniCom;type++)
            {
                var industry=(EconomyIndustry)type;
                int count=0;
                double points=0,output=0;
                foreach(var colony in colonies)
                {
                    if(colony.Industry!=industry)continue;
                    count++;
                    points+=colony.SizePoints;
                    output+=run.FullOutput(colony);
                }
                text.Append("  "+industry+": "+count+" stations, size "+points.ToString("0.#"));
                if(EconomySimulation.Produces(industry))
                    text.Append(", makes "+output.ToString("N0")+" "+EconomyGoodName(EconomySimulation.Product(industry)));
                text.AppendLine();
            }

            double volume=0,value=0;
            for(int g=0;g<EconomySimulation.Goods;g++)
            {
                volume+=run.Demand((EconomyGood)g);
                value+=run.Demand((EconomyGood)g)*EconomyPrice((EconomyGood)g);
            }
            text.AppendLine();
            text.AppendLine("TRADE MIX: what has to be moved per cycle, compared with the real-world reference");
            text.AppendLine("  Good | m3 | share of volume (reference) | share of value (reference) | reference price");
            for(int g=0;g<EconomySimulation.Goods;g++)
            {
                var good=(EconomyGood)g;
                double moved=run.Demand(good);
                text.AppendLine("  "+EconomyGoodName(good)+" | "+moved.ToString("N0")+
                    " | "+Percent(moved,volume)+" ("+RealTonnage[g]+")"+
                    " | "+Percent(moved*EconomyPrice(good),value)+" ("+RealValue[g]+")"+
                    " | "+EconomyPrice(good));
            }

            text.AppendLine();
            text.AppendLine("SHIPBUILDING AND UNICOM: m3 used per cycle at full rate (share of all demand for that good)");
            foreach(var sink in new[]{EconomyIndustry.Shipyard,EconomyIndustry.UniCom})
            {
                text.AppendLine("  "+(sink==EconomyIndustry.Shipyard?"Merchant shipyards":"UniCom (Unity Stardock)")+":");
                for(int g=0;g<EconomySimulation.Goods;g++)
                {
                    double used=0;
                    foreach(var colony in colonies)
                        if(colony.Industry==sink)used+=run.FullNeed(colony,g);
                    text.AppendLine("    "+EconomyGoodName((EconomyGood)g)+": "+used.ToString("N0")+" ("+Percent(used,run.Demand((EconomyGood)g))+")");
                }
            }

            text.AppendLine();
            text.AppendLine("FOOD BY WORLD (to import is positive, to sell is negative, m3 per cycle)");
            foreach(char planetClass in "OMLKHD")
            {
                int count=0;
                double gap=0;
                foreach(var colony in colonies)
                {
                    if(colony.PlanetClass!=planetClass)continue;
                    count++;
                    gap+=(1-EconomySimulation.FoodCover(planetClass))*colony.BaseUse(EconomyGood.Provisions);
                }
                text.AppendLine("  "+GalaxyChunkPrototype.PlanetClassName(planetClass)+": "+count+" colonies, "+gap.ToString("N0"));
            }

            var shortages=new StringBuilder();
            var critical=new StringBuilder();
            var running=new StringBuilder();
            var fleets=new StringBuilder();
            foreach(int hours in EconomyReportHours)
            {
                run.AdvanceTo(hours*3600d);
                shortages.Append("  After "+hours+" h:");
                critical.Append("  After "+hours+" h:");
                for(int g=0;g<EconomySimulation.Goods;g++)
                {
                    var good=(EconomyGood)g;
                    int shortCount=0,criticalCount=0;
                    foreach(var colony in colonies)
                    {
                        if(colony.Short(good))shortCount++;
                        if(colony.Critical(good))criticalCount++;
                    }
                    shortages.Append(" "+EconomyGoodName(good)+" "+Percent(shortCount,colonies.Count)+";");
                    critical.Append(" "+EconomyGoodName(good)+" "+Percent(criticalCount,colonies.Count)+";");
                }
                shortages.AppendLine();
                critical.AppendLine();
                int industries=0;
                double share=0;
                foreach(var colony in colonies)
                {
                    if(colony.Industry==EconomyIndustry.None)continue;
                    industries++;
                    share+=colony.Operating;
                }
                running.AppendLine("  After "+hours+" h: "+Percent(share,industries));
                fleets.AppendLine("  After "+hours+" h: "+FleetLine(run));
            }

            // Lose a quarter of the cargo ships and watch the recovery.
            var recovery=new StringBuilder();
            double after=100*3600d;
            run.DestroyFleet(.25);
            recovery.AppendLine("  Just after: "+RecoveryLine(run,colonies));
            foreach(int hours in new[]{1,2,5,10,20})
            {
                run.AdvanceTo(after+hours*3600d);
                recovery.AppendLine("  "+hours+" h later: "+RecoveryLine(run,colonies));
            }

            text.AppendLine();
            text.AppendLine("CARGO SHIPS (freighters/transports/merchants now, then trips so far, goods sent in the last cycle, free ships built, ships lost)");
            text.Append(fleets);
            text.AppendLine();
            text.AppendLine("IF A QUARTER OF THE CARGO SHIPS IS DESTROYED AT 100 h (ships now, industry running, colonies critically short of anything)");
            text.Append(recovery);
            text.AppendLine();
            text.AppendLine("COLONIES SHORT OF EACH GOOD (random shortages only)");
            text.Append(shortages);
            text.AppendLine();
            text.AppendLine("COLONIES CRITICALLY SHORT (these would post procurement missions)");
            text.Append(critical);
            text.AppendLine();
            text.AppendLine("INDUSTRY RUNNING (average share of full output)");
            text.Append(running);
            return text.ToString();
        }

        private static string FleetLine(EconomySimulation run)
        {
            long free=run.EmergencyBuilt[0]+run.EmergencyBuilt[1]+run.EmergencyBuilt[2];
            long lost=run.ShipsLost[0]+run.ShipsLost[1]+run.ShipsLost[2];
            return run.FleetCount(EconomyCarrier.Freighter)+"/"+run.FleetCount(EconomyCarrier.Transport)+"/"+run.FleetCount(EconomyCarrier.Merchant)
                +" (targets "+run.FleetTarget[0]+"/"+run.FleetTarget[1]+"/"+run.FleetTarget[2]+"), trips "+run.Trips
                +", sent "+run.DispatchedLastCycle.ToString("N0")+" m3, free "+free+", lost "+lost;
        }

        private static string RecoveryLine(EconomySimulation run,List<EconomyColony> colonies)
        {
            int industries=0,anyCritical=0;
            double share=0;
            foreach(var colony in colonies)
            {
                if(colony.Industry!=EconomyIndustry.None){industries++;share+=colony.Operating;}
                for(int g=0;g<EconomySimulation.Goods;g++)
                    if(colony.Critical((EconomyGood)g)){anyCritical++;break;}
            }
            return run.FleetCount(EconomyCarrier.Freighter)+"/"+run.FleetCount(EconomyCarrier.Transport)+"/"+run.FleetCount(EconomyCarrier.Merchant)
                +" ships, industry "+Percent(share,industries)+", critical "+Percent(anyCritical,colonies.Count);
        }

        private static string Percent(double part,double whole)=>(whole<=0?0:100*part/whole).ToString("0.#")+"%";

        private static int EconomyPrice(EconomyGood good)=>
            CommodityMarket.ReferencePrice(good==EconomyGood.Pharmaceuticals
                ?WorldTraffic.Commodity.Pharmaceuticals:(WorldTraffic.Commodity)(int)good);
    }
}
