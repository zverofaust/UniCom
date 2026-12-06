using System;

namespace UniCom.Prototype
{
    // How many jobs a station posts when its board is rolled (#71). All values are provisional.
    // A board is rolled when the player first docks, lasts 15 minutes, and is rolled again once it
    // expires (live if the player is docked, otherwise at the next docking). Jobs accepted from it
    // leave the board and take no further part in the roll.
    internal static class MissionRoll
    {
        // Chance of 0, 1, 2 or 3 jobs at Standing 0 or below: about half the time nothing is posted.
        private static readonly double[] BaseChances={50,35,12,3};
        // Extra jobs added at the most favourable Standing (+10.00), so a full-Standing pilot sees about ten.
        private const double MostExtraJobs=9.3;
        // Share of jobs that are procurement; the rest are freight.
        internal const double ProcurementShare=.25;

        // Standing below 0 never lowers the baseline; the extra jobs grow gradually, faster as Standing rises.
        internal static int Count(float standing,Random rng)
        {
            double total=0;
            foreach(double chance in BaseChances)total+=chance;
            double roll=rng.NextDouble()*total;
            int count=0;
            for(int i=0;i<BaseChances.Length;i++)
            {
                if(roll<BaseChances[i]){count=i;break;}
                roll-=BaseChances[i];
            }
            double s=Math.Max(0,Math.Min(10,standing))/10.0;
            double extra=MostExtraJobs*s*s;
            int whole=(int)Math.Floor(extra);
            count+=whole+(rng.NextDouble()<extra-whole?1:0);
            return count;
        }

        // How many of the jobs are procurement.
        internal static int ProcurementCount(int count,Random rng)
        {
            int procurement=0;
            for(int i=0;i<count;i++)if(rng.NextDouble()<ProcurementShare)procurement++;
            return procurement;
        }
    }
}
