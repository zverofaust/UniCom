using System;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    // A Charter: a long-standing supply of one good from one colony to another, run by the cargo
    // ships. It is only a name for a flow that has become regular; it changes nothing about how the
    // ships carry it. See Design/EconomyCharters.md. All figures are provisional.
    public struct EconomyCharter
    {
        public int From, To, Good;
        // The size of the latest full load, and how many full loads in the last 12 cycles.
        public double LastLoad;
        public int Loads;
        public long LastCycle;
    }

    public sealed partial class EconomySimulation
    {
        // A pair becomes a Charter after this many full loads of one good within this many cycles,
        // and stops being one when this many cycles pass without a full load.
        public const int CharterLoads = 3, CharterCycles = 12;

        private sealed class Flow
        {
            public int From, To, Good;
            // The cycles of the latest full loads, oldest first (at most CharterLoads kept).
            public readonly List<long> Cycles = new List<long>();
            public double LastLoad;
            public bool Charter;
            public long Last => Cycles[Cycles.Count - 1];
        }

        // Keyed by from, to and good.
        private readonly SortedDictionary<long, Flow> flows = new SortedDictionary<long, Flow>();

        private static long FlowKey(int from, int to, int good) => ((long)from * 100000 + to) * 16 + good;

        // A freighter has set out with a full load of one good.
        private void RecordLoad(int from, int to, int good, double load)
        {
            long key = FlowKey(from, to, good);
            if (!flows.TryGetValue(key, out Flow flow))
            {
                flow = new Flow { From = from, To = to, Good = good };
                flows.Add(key, flow);
            }
            flow.Cycles.Add(Cycles);
            while (flow.Cycles.Count > CharterLoads)
                flow.Cycles.RemoveAt(0);
            flow.LastLoad = load;
            if (flow.Cycles.Count >= CharterLoads && Cycles - flow.Cycles[0] <= CharterCycles)
                flow.Charter = true;
        }

        // Flows with no full load for a while end; those that were Charters stop being one.
        private void UpdateCharters()
        {
            List<long> stale = null;
            foreach (var pair in flows)
                if (Cycles - pair.Value.Last > CharterCycles)
                    (stale ?? (stale = new List<long>())).Add(pair.Key);
            if (stale != null)
                foreach (long key in stale)
                    flows.Remove(key);
        }

        // The Charters running now, in a steady order.
        public List<EconomyCharter> Charters()
        {
            var list = new List<EconomyCharter>();
            foreach (var flow in flows.Values)
                if (flow.Charter)
                    list.Add(new EconomyCharter { From = flow.From, To = flow.To, Good = flow.Good, LastLoad = flow.LastLoad, Loads = flow.Cycles.Count, LastCycle = flow.Last });
            return list;
        }
    }
}
