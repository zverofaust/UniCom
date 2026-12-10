using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UniCom.Prototype
{
    // Saving and restoring the living economy (stage 3). Everything that cannot be worked out
    // again from the galaxy seed is written as one text block of numbers, exactly as held, so a
    // restored economy carries on identically to one that never stopped. See Design/EconomySaving.md.
    public sealed partial class EconomySimulation
    {
        private const int StateVersion = 6;

        public string Capture()
        {
            var text = new StringBuilder(1 << 18);
            Write(text, StateVersion, seed, Colonies.Count, Cycles, currentTime, fuelTurn, Trips);
            WriteAll(text, ShipsBuilt); WriteAll(text, EmergencyBuilt); WriteAll(text, ShipsLost);
            foreach (long count in Hijacked) text.Append(count).Append(' ');
            WriteAll(text, emergencyOwed); WriteAll(text, Delivered); WriteAll(text, UnservedLastCycle);
            Write(text, GoodsLost, FuelBurned, DispatchedLastCycle);
            WriteAll(text, FleetTarget);

            foreach (var colony in Colonies)
            {
                WriteAll(text, colony.Balance);
                for (int g = 0; g < Goods; g++) Write(text, colony.Condition[g]);
                WriteAll(text, colony.InputStock);
                Write(text, colony.OutputStock, colony.Operating, colony.ShipWork);
                WriteAll(text, colony.HubStock);
                WriteAll(text, colony.Inbound);
                WriteAll(text, colony.Claim);
                Write(text, colony.Building, colony.BuildProgress);
                foreach (var posted in colony.Board)
                {
                    Write(text, posted.Side, posted.Quantity, (int)posted.Role, posted.LastSide, posted.Idle);
                    Number(text, posted.Level);
                }
            }

            // Each shipment names its ship by type and place in that fleet, in order.
            var owner = new Dictionary<EconomyShip, int>();
            for (int t = 0; t < 3; t++)
            {
                Write(text, fleet[t].Count);
                for (int n = 0; n < fleet[t].Count; n++)
                {
                    owner[fleet[t][n]] = t * 1000000 + n;
                    Write(text, fleet[t][n].Id);
                    Write(text, fleet[t][n].FreeAt);
                }
            }
            Write(text, shipments.Count);
            foreach (var shipment in shipments)
            {
                int place = owner[shipment.Ship];
                Write(text, shipment.From, shipment.To, shipment.ArriveAt, place);
                Write(text, shipment.Id);
                Write(text, shipment.DepartAt);
                WriteAll(text, shipment.Quantity);
            }
            Write(text, nextCarrierId, nextRunId, returns.Count);
            foreach (var run in returns)
            {
                Write(text, run.Id, run.CarrierId, (int)run.Type, run.From, run.To, run.Military ? 1 : 0);
                Write(text, run.DepartAt, run.ArriveAt);
            }
            Write(text, flows.Count);
            foreach (var flow in flows.Values)
            {
                Write(text, flow.From, flow.To, flow.Good, flow.Charter ? 1 : 0, flow.Cycles.Count);
                foreach (long cycle in flow.Cycles) text.Append(cycle).Append(' ');
                Number(text, flow.LastLoad);
            }
            return text.ToString();
        }

        // Returns false when the text is empty, damaged or from another galaxy. The economy is
        // then half-restored and must be thrown away and built again.
        public bool Restore(string state)
        {
            if (string.IsNullOrEmpty(state))
                return false;
            try
            {
                var read = new Reader(state);
                if (read.Int() != StateVersion || read.Int() != seed || read.Int() != Colonies.Count)
                    return false;
                Cycles = read.Long();
                currentTime = read.Double();
                fuelTurn = read.Int();
                Trips = read.Long();
                ReadAll(read, ShipsBuilt); ReadAll(read, EmergencyBuilt); ReadAll(read, ShipsLost);
                for (int t = 0; t < 3; t++) Hijacked[t] = read.Long();
                ReadAll(read, emergencyOwed); ReadAll(read, Delivered); ReadAll(read, UnservedLastCycle);
                GoodsLost = read.Double(); FuelBurned = read.Double(); DispatchedLastCycle = read.Double();
                for (int t = 0; t < 3; t++)
                    if (read.Int() != FleetTarget[t])
                        return false;

                foreach (var colony in Colonies)
                {
                    ReadAll(read, colony.Balance);
                    for (int g = 0; g < Goods; g++) colony.Condition[g] = read.Int();
                    ReadAll(read, colony.InputStock);
                    colony.OutputStock = read.Double(); colony.Operating = read.Double(); colony.ShipWork = read.Double();
                    ReadAll(read, colony.HubStock);
                    ReadAll(read, colony.Inbound);
                    ReadAll(read, colony.Claim);
                    colony.Building = read.Int(); colony.BuildProgress = read.Double();
                    for (int g = 0; g < Goods; g++)
                        colony.Board[g] = new Posting
                        {
                            Side = read.Int(), Quantity = read.Int(), Role = (MarketRole)read.Int(),
                            LastSide = read.Int(), Idle = read.Int(), Level = read.Double()
                        };
                }

                for (int t = 0; t < 3; t++)
                {
                    fleet[t].Clear();
                    int count = read.Int();
                    for (int n = 0; n < count; n++)
                        fleet[t].Add(new EconomyShip { Type = (EconomyCarrier)t, Id = read.Int(), FreeAt = read.Double() });
                }
                shipments.Clear();
                int flying = read.Int();
                for (int n = 0; n < flying; n++)
                {
                    var shipment = new EconomyShipment { From = read.Int(), To = read.Int(), ArriveAt = read.Double() };
                    int place = read.Int();
                    var ship = fleet[place / 1000000][place % 1000000];
                    shipment.Ship = ship;
                    shipment.Id = read.Int();
                    shipment.DepartAt = read.Double();
                    ReadAll(read, shipment.Quantity);
                    shipments.Add(shipment);
                }
                nextCarrierId = read.Int();
                nextRunId = read.Int();
                returns.Clear();
                int homing = read.Int();
                for (int n = 0; n < homing; n++)
                    returns.Add(new EconomyRun
                    {
                        Id = read.Int(), CarrierId = read.Int(), Type = (EconomyCarrier)read.Int(),
                        From = read.Int(), To = read.Int(), Military = read.Int() == 1, DepartAt = read.Double(), ArriveAt = read.Double()
                    });
                flows.Clear();
                int running = read.Int();
                for (int n = 0; n < running; n++)
                {
                    var flow = new Flow { From = read.Int(), To = read.Int(), Good = read.Int(), Charter = read.Int() == 1 };
                    int count = read.Int();
                    for (int i = 0; i < count; i++)
                        flow.Cycles.Add(read.Long());
                    flow.LastLoad = read.Double();
                    if (count == 0)
                        return false;
                    flows.Add(FlowKey(flow.From, flow.To, flow.Good), flow);
                }
                return read.AtEnd;
            }
            catch (Exception error) when (error is FormatException || error is ArgumentOutOfRangeException
                || error is IndexOutOfRangeException || error is OverflowException || error is InvalidOperationException
                || error is KeyNotFoundException)
            {
                return false;
            }
        }

        private static void Write(StringBuilder text, params double[] values)
        {
            foreach (double value in values)
                Number(text, value);
        }

        private static void Write(StringBuilder text, params int[] values)
        {
            foreach (int value in values)
                text.Append(value.ToString(CultureInfo.InvariantCulture)).Append(' ');
        }

        private static void Write(StringBuilder text, int a, int b, long c, long d, double e, int f, long g)
        {
            text.Append(a).Append(' ').Append(b).Append(' ').Append(c).Append(' ').Append(d).Append(' ');
            Number(text, e);
            text.Append(f).Append(' ').Append(g).Append(' ');
        }

        private static void Write(StringBuilder text, int from, int to, double arriveAt, int place)
        {
            text.Append(from).Append(' ').Append(to).Append(' ');
            Number(text, arriveAt);
            text.Append(place).Append(' ');
        }

        private static void Write(StringBuilder text, int from, int to, int good, int charter, int count)
        {
            text.Append(from).Append(' ').Append(to).Append(' ').Append(good).Append(' ').Append(charter).Append(' ').Append(count).Append(' ');
        }

        private static void Write(StringBuilder text, int building, double progress)
        {
            text.Append(building).Append(' ');
            Number(text, progress);
        }

        private static void Number(StringBuilder text, double value)
        {
            // "R" gives the shortest text that reads back as the very same number.
            text.Append(value == 0 ? "0" : value.ToString("R", CultureInfo.InvariantCulture)).Append(' ');
        }

        private static void WriteAll(StringBuilder text, double[] values)
        {
            foreach (double value in values)
                Number(text, value);
        }

        private static void WriteAll(StringBuilder text, long[] values)
        {
            foreach (long value in values)
                text.Append(value).Append(' ');
        }

        private static void WriteAll(StringBuilder text, int[] values)
        {
            foreach (int value in values)
                text.Append(value).Append(' ');
        }

        private static void ReadAll(Reader read, double[] values)
        {
            for (int i = 0; i < values.Length; i++) values[i] = read.Double();
        }

        private static void ReadAll(Reader read, long[] values)
        {
            for (int i = 0; i < values.Length; i++) values[i] = read.Long();
        }

        private sealed class Reader
        {
            private readonly string[] parts;
            private int next;

            public Reader(string text)
            {
                parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }

            public bool AtEnd => next == parts.Length;
            public int Int() => int.Parse(parts[next++], CultureInfo.InvariantCulture);
            public long Long() => long.Parse(parts[next++], CultureInfo.InvariantCulture);
            public double Double() => double.Parse(parts[next++], NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
