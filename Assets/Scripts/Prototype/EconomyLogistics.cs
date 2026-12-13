using System;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    public enum EconomyCarrier
    {
        Freighter, Transport, Merchant
    }

    // A cargo ship, as a record. It is not a flying ship.
    public sealed class EconomyShip
    {
        public EconomyCarrier Type;
        public double FreeAt;
        // Stays with the ship for its whole life, so it can always be shown as the same one.
        public int Id;
    }

    public sealed class EconomyShipment
    {
        public int From, To;
        public double ArriveAt;
        // This sailing's number, and when it left after loading.
        public int Id;
        public double DepartAt;
        // By purpose (0 industry inputs, 1 colony, 2 Hub stock) then good.
        public readonly double[] Quantity = new double[3 * EconomySimulation.Goods];
        internal EconomyShip Ship;
    }

    // One leg of a cargo ship's work, for showing it as a real ship: loaded on the way out, empty
    // on the way back. Times are economy seconds. See Design/TrafficDirector.md.
    public struct EconomyRun
    {
        public int Id, CarrierId, From, To;
        public EconomyCarrier Type;
        public double DepartAt, ArriveAt;
        public bool Loaded;
        // Carrying military supplies to Unity, or coming back from doing so.
        public bool Military;
    }

    // The carriers, shipbuilding and Hubs of the living economy. See Design/EconomyCarriers.md.
    // Simplification: a carrier is free again after a round trip from where it loaded, wherever it
    // starts its next job.
    public sealed partial class EconomySimulation
    {
        public static readonly double[] CarrierHold = { 1000, 250, 100 };
        public static readonly double[] CarrierCost = { 10000, 2500, 1000 };
        private static readonly double[] CarrierFuelPerMinute = { 6, 1.5, .8 };
        // Share of the fleet's total hold space.
        private static readonly double[] FleetShare = { .65, .25, .10 };

        private const double PeaceYardDuty = .4, ReserveYardActivity = .25, YardFullBelow = .95;
        private const double HijackPerCycle = .03 / 6;
        private const double LossPerCycle = .01 / 6, EmergencyLevel = .8, EmergencyPerCycle = .02 / 6;
        private const double HubCycles = 3, LegsFactor = 1.5, FleetSpare = 1.75, FleetBusyShare = .6;
        private const double LoadSeconds = 60, FreighterLeast = 500, MinimumLoad = 25;

        private readonly Func<int, int, double> trip;
        private double carrierFuel;
        private double currentTime;
        private readonly List<EconomyShip>[] fleet = { new List<EconomyShip>(), new List<EconomyShip>(), new List<EconomyShip>() };
        private readonly List<EconomyShipment> shipments = new List<EconomyShipment>();
        // Empty trips home, which carry nothing and change nothing.
        private readonly List<EconomyRun> returns = new List<EconomyRun>();
        private int nextCarrierId, nextRunId;
        private readonly double[] hubTarget = new double[Goods];
        private readonly double[] emergencyOwed = new double[3];

        public readonly int[] FleetTarget = new int[3];
        public readonly long[] ShipsBuilt = new long[3], EmergencyBuilt = new long[3], ShipsLost = new long[3];
        public readonly double[] Delivered = new double[Goods], UnservedLastCycle = new double[Goods];
        public double GoodsLost, FuelBurned, DispatchedLastCycle;
        // Loads taken from carriers that stayed in service, by carrier type.
        public readonly long[] Hijacked = new long[3];
        public long Trips;

        // Raiding is not evenly spread. Exposure says how likely a sailing between two colonies is
        // to be hit compared with others (1 everywhere when unset), and Looted is told of the goods
        // taken from it. How many are hit does not change. See Design/Piracy.md.
        public Func<int, int, double> Exposure;
        public Action<int, int, double> Looted;
        // The share of goods reaching a colony that goes missing on the way in, and who is told.
        public Func<int, double> Shrinkage;
        public Action<int, double> Shrunk;
        // Called as each cycle begins, with its time.
        public Action<double> CycleStarting;

        private double ExposureOf(EconomyShipment shipment) => Exposure == null ? 1 : Exposure(shipment.From, shipment.To);

        // One place in the list, in proportion to its weight. Equal weights give an even choice.
        private static int Pick(List<double> weights, double roll)
        {
            double total = 0;
            foreach (double weight in weights)
                total += weight;
            double left = roll * total;
            for (int i = 0; i < weights.Count - 1; i++)
            {
                left -= weights[i];
                if (left < 0)
                    return i;
            }
            return weights.Count - 1;
        }

        private void Loot(EconomyShipment shipment)
        {
            if (Looted == null)
                return;
            double volume = 0;
            foreach (double amount in shipment.Quantity)
                volume += amount;
            if (volume > 0)
                Looted(shipment.From, shipment.To, volume);
        }

        public int FleetCount(EconomyCarrier type) => fleet[(int)type].Count;
        public int ShipsInFlight => shipments.Count;

        public int FleetBusy(EconomyCarrier type)
        {
            int busy = 0;
            foreach (var ship in fleet[(int)type])
                if (ship.FreeAt > currentTime)
                    busy++;
            return busy;
        }

        // What the routes need, from this galaxy's demand and typical trip to a Hub.
        private void SizeFleet()
        {
            double total = 0;
            for (int g = 0; g < Goods; g++)
                total += Demand((EconomyGood)g);
            double meanTrip = 300;
            double sum = 0;
            int counted = 0;
            foreach (var colony in Colonies)
            {
                if (colony.IsHub)
                    continue;
                double nearest = double.MaxValue;
                foreach (var hub in Colonies)
                    if (hub.IsHub)
                        nearest = Math.Min(nearest, trip(colony.Index, hub.Index));
                if (nearest < double.MaxValue)
                {
                    sum += nearest;
                    counted++;
                }
            }
            if (counted > 0)
                meanTrip = sum / counted;
            double hold = total * LegsFactor * (2 * meanTrip / CycleSeconds + .4) * FleetSpare;
            carrierFuel = 0;
            for (int t = 0; t < 3; t++)
            {
                FleetTarget[t] = Math.Max(1, (int)Math.Ceiling(hold * FleetShare[t] / CarrierHold[t]));
                for (int n = 0; n < FleetTarget[t]; n++)
                    fleet[t].Add(new EconomyShip { Type = (EconomyCarrier)t, Id = ++nextCarrierId });
                carrierFuel += FleetTarget[t] * CarrierFuelPerMinute[t] * (CycleSeconds / 60) * FleetBusyShare;
            }
        }

        private void StockHubs()
        {
            int hubs = 0;
            foreach (var colony in Colonies)
                if (colony.IsHub)
                    hubs++;
            if (hubs == 0)
                return;
            for (int g = 0; g < Goods; g++)
                hubTarget[g] = HubCycles * Demand((EconomyGood)g) / hubs;
            foreach (var colony in Colonies)
                if (colony.IsHub)
                    for (int g = 0; g < Goods; g++)
                        colony.HubStock[g] = .8 * hubTarget[g];
        }

        // Shipments that have arrived are put into their destination.
        private void Deliver(double now)
        {
            currentTime = now;
            returns.RemoveAll(run => run.ArriveAt <= now);
            Hijack(now);
            for (int i = 0; i < shipments.Count; i++)
            {
                var shipment = shipments[i];
                if (shipment.ArriveAt > now)
                    continue;
                var to = Colonies[shipment.To];
                double share = Shrinkage == null ? 0 : Math.Max(0, Math.Min(1, Shrinkage(shipment.To))), missing = 0;
                for (int slot = 0; slot < 3 * Goods; slot++)
                {
                    double amount = shipment.Quantity[slot];
                    if (amount <= 0)
                        continue;
                    int good = slot % Goods;
                    to.Inbound[slot] = Math.Max(0, to.Inbound[slot] - amount);
                    missing += amount * share;
                    amount -= amount * share;
                    Delivered[good] += amount;
                    switch (slot / Goods)
                    {
                        case 0: to.InputStock[good] += amount; break;
                        case 1: to.Balance[good] += amount / to.BaseUse((EconomyGood)good); break;
                        default: to.HubStock[good] += amount; break;
                    }
                }
                if (missing > 0)
                    Shrunk?.Invoke(shipment.To, missing);
                shipments.RemoveAt(i);
                i--;
            }
        }

        // Carriers robbed on the way: 3% of each fleet an hour loses a load and keeps flying, three
        // times as often as a ship is lost outright. The goods fail to arrive.
        private void Hijack(double now)
        {
            for (int t = 0; t < 3; t++)
            {
                ulong state = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL
                    ^ (ulong)Cycles * 0xD1B54A32D192ED03UL ^ (ulong)(t + 1) * 0x2545F4914F6CDD1DUL);
                var arriving = new List<EconomyShipment>();
                foreach (var shipment in shipments)
                {
                    if (shipment.ArriveAt > now || (int)shipment.Ship.Type != t)
                        continue;
                    foreach (double amount in shipment.Quantity)
                        if (amount > 0)
                        {
                            arriving.Add(shipment);
                            break;
                        }
                }
                int count = (int)Math.Floor(fleet[t].Count * HijackPerCycle + Next(ref state));
                var weights = new List<double>(arriving.Count);
                if (count > 0)
                    foreach (var shipment in arriving)
                        weights.Add(ExposureOf(shipment));
                for (; count > 0 && arriving.Count > 0; count--)
                {
                    int pick = Pick(weights, Next(ref state));
                    var robbed = arriving[pick];
                    arriving.RemoveAt(pick);
                    weights.RemoveAt(pick);
                    Loot(robbed);
                    var to = Colonies[robbed.To];
                    for (int slot = 0; slot < 3 * Goods; slot++)
                    {
                        to.Inbound[slot] = Math.Max(0, to.Inbound[slot] - robbed.Quantity[slot]);
                        GoodsLost += robbed.Quantity[slot];
                        robbed.Quantity[slot] = 0;
                    }
                    Hijacked[t]++;
                }
            }
        }

        // Yards work at full rate while any carrier type is short, and otherwise only to keep up.
        private double YardActivity()
        {
            for (int t = 0; t < 3; t++)
                if (fleet[t].Count < YardFullBelow * FleetTarget[t])
                    return 1;
            return ReserveYardActivity;
        }

        private int NextBuild()
        {
            var building = new int[3];
            foreach (var colony in Colonies)
                if (colony.Industry == EconomyIndustry.Shipyard && colony.Building >= 0)
                    building[colony.Building]++;
            int best = -1;
            double lowest = 1;
            for (int t = 0; t < 3; t++)
            {
                double ratio = (fleet[t].Count + building[t]) / (double)FleetTarget[t];
                if (ratio < lowest)
                {
                    lowest = ratio;
                    best = t;
                }
            }
            return best;
        }

        // Materials used this cycle go into the ship being built, which is the type furthest short.
        private void AddToBuild(EconomyColony yard, double used)
        {
            yard.BuildProgress += used;
            while (yard.BuildProgress > 0)
            {
                if (yard.Building < 0)
                    yard.Building = NextBuild();
                if (yard.Building < 0)
                {
                    // Every fleet is at strength: the materials only keep the yard going.
                    yard.BuildProgress = 0;
                    return;
                }
                double cost = CarrierCost[yard.Building];
                if (yard.BuildProgress < cost)
                    return;
                yard.BuildProgress -= cost;
                fleet[yard.Building].Add(new EconomyShip { Type = (EconomyCarrier)yard.Building, FreeAt = currentTime, Id = ++nextCarrierId });
                ShipsBuilt[yard.Building]++;
                yard.Building = -1;
            }
        }

        // Background losses, and Unity's emergency yards.
        private void Shipbuilding(double now)
        {
            for (int t = 0; t < 3; t++)
            {
                ulong state = unchecked((ulong)(uint)seed * 0x2545F4914F6CDD1DUL
                    ^ (ulong)Cycles * 0xABC98388FB8FAC03UL ^ (ulong)(t + 1) * 0x9E3779B97F4A7C15UL);
                double expected = fleet[t].Count * LossPerCycle;
                int losses = (int)Math.Floor(expected + Next(ref state));
                for (int n = 0; n < losses && fleet[t].Count > 0; n++)
                {
                    int lost = Pick(ShipExposure(t), Next(ref state));
                    foreach (var shipment in shipments)
                        if (shipment.Ship == fleet[t][lost])
                            Loot(shipment);
                    Lose(t, lost);
                }

                double level = EmergencyLevel * FleetTarget[t];
                if (fleet[t].Count >= level)
                {
                    emergencyOwed[t] = 0;
                    continue;
                }
                emergencyOwed[t] += FleetTarget[t] * EmergencyPerCycle;
                while (emergencyOwed[t] >= 1 && fleet[t].Count < level)
                {
                    fleet[t].Add(new EconomyShip { Type = (EconomyCarrier)t, FreeAt = now + CycleSeconds, Id = ++nextCarrierId });
                    EmergencyBuilt[t]++;
                    emergencyOwed[t] -= 1;
                }
            }
        }

        // A ship is as exposed as the most dangerous load it carries; an idle one as any other.
        private List<double> ShipExposure(int type)
        {
            var worst = new Dictionary<EconomyShip, double>();
            if (Exposure != null)
                foreach (var shipment in shipments)
                {
                    double danger = ExposureOf(shipment);
                    if (!worst.TryGetValue(shipment.Ship, out double held) || danger > held)
                        worst[shipment.Ship] = danger;
                }
            var weights = new List<double>(fleet[type].Count);
            foreach (var ship in fleet[type])
                weights.Add(worst.TryGetValue(ship, out double danger) ? danger : 1);
            return weights;
        }

        private void Lose(int type, int index)
        {
            var ship = fleet[type][index];
            fleet[type].RemoveAt(index);
            ShipsLost[type]++;
            returns.RemoveAll(run => run.CarrierId == ship.Id);
            // A ship may be on more than one trip at once, so every shipment it carries is lost.
            for (int n = shipments.Count - 1; n >= 0; n--)
            {
                var shipment = shipments[n];
                if (shipment.Ship != ship)
                    continue;
                var to = Colonies[shipment.To];
                for (int slot = 0; slot < 3 * Goods; slot++)
                {
                    to.Inbound[slot] = Math.Max(0, to.Inbound[slot] - shipment.Quantity[slot]);
                    GoodsLost += shipment.Quantity[slot];
                }
                shipments.RemoveAt(n);
            }
        }
        // Every sailing under way or about to leave: loaded ones out, empty ones home.
        public List<EconomyRun> Runs()
        {
            var runs = new List<EconomyRun>(shipments.Count + returns.Count);
            foreach (var shipment in shipments)
                runs.Add(new EconomyRun
                {
                    Id = shipment.Id, CarrierId = shipment.Ship.Id, Type = shipment.Ship.Type, From = shipment.From,
                    To = shipment.To, DepartAt = shipment.DepartAt, ArriveAt = shipment.ArriveAt, Loaded = true,
                    Military = IsMilitary(shipment)
                });
            runs.AddRange(returns);
            return runs;
        }

        // Goods for UniCom's own use, as opposed to ordinary restocking of Unity's Hub.
        private bool IsMilitary(EconomyShipment shipment)
        {
            if (Colonies[shipment.To].Industry != EconomyIndustry.UniCom) return false;
            for (int g = 0; g < Goods; g++)
                if (shipment.Quantity[g] > 0) return true;
            return false;
        }

        // How much of each good a loaded sailing carries; null if there is no such sailing.
        public double[] CargoOf(int runId)
        {
            foreach (var shipment in shipments)
            {
                if (shipment.Id != runId) continue;
                var goods = new double[Goods];
                for (int slot = 0; slot < 3 * Goods; slot++)
                    goods[slot % Goods] += shipment.Quantity[slot];
                return goods;
            }
            return null;
        }

        // Goods and ships are lost separately: a robbed carrier loses its load and stays in
        // service; a destroyed one is gone along with everything it was to carry (step 6c-3).

        // Goods taken off a loaded sailing. Returns how much was really there.
        public double TakeCargo(int runId, int good, double amount)
        {
            double taken = 0;
            foreach (var shipment in shipments)
            {
                if (shipment.Id != runId) continue;
                var to = Colonies[shipment.To];
                for (int purpose = 0; purpose < 3; purpose++)
                {
                    int slot = purpose * Goods + good;
                    double part = Math.Min(shipment.Quantity[slot], amount - taken);
                    if (part <= 0) continue;
                    shipment.Quantity[slot] -= part;
                    to.Inbound[slot] = Math.Max(0, to.Inbound[slot] - part);
                    taken += part;
                }
            }
            if (taken > 0)
            {
                GoodsLost += taken;
                Revision++;
            }
            return taken;
        }

        // The carrier of this sailing is destroyed. False if the sailing is already over.
        public bool LoseSailing(int runId)
        {
            int carrier = CarrierOf(runId);
            for (int t = 0; carrier > 0 && t < 3; t++)
                for (int n = 0; n < fleet[t].Count; n++)
                {
                    if (fleet[t][n].Id != carrier) continue;
                    Lose(t, n);
                    Revision++;
                    return true;
                }
            return false;
        }

        // A sailing that is held up arrives later by this many seconds, and at least DelayMargin
        // from now, so its goods wait for it. The carrier's later sailings move with it. Returns
        // how far the arrival moved.
        public const double DelayMargin = 30;
        public double Delay(int runId, double seconds, double now)
        {
            int carrier = CarrierOf(runId);
            if (carrier == 0) return 0;
            double arrive = 0;
            foreach (var shipment in shipments)
                if (shipment.Id == runId) arrive = shipment.ArriveAt;
            foreach (var run in returns)
                if (run.Id == runId) arrive = run.ArriveAt;
            double shift = Math.Max(arrive + seconds, now + DelayMargin) - arrive;
            if (shift <= 0) return 0;
            EconomyShip ship = null;
            foreach (var shipment in shipments)
            {
                if (shipment.Ship.Id != carrier) continue;
                ship = shipment.Ship;
                if (shipment.Id == runId)
                    shipment.ArriveAt += shift;
                else if (shipment.DepartAt > arrive)
                {
                    shipment.DepartAt += shift;
                    shipment.ArriveAt += shift;
                }
            }
            for (int i = 0; i < returns.Count; i++)
            {
                var run = returns[i];
                if (run.CarrierId != carrier) continue;
                if (run.Id == runId)
                    run.ArriveAt += shift;
                else if (run.DepartAt > arrive)
                {
                    run.DepartAt += shift;
                    run.ArriveAt += shift;
                }
                returns[i] = run;
            }
            for (int t = 0; t < 3; t++)
                foreach (var owned in fleet[t])
                    if (owned.Id == carrier) ship = owned;
            if (ship != null) ship.FreeAt += shift;
            Revision++;
            return shift;
        }

        // 0 if there is no such sailing.
        private int CarrierOf(int runId)
        {
            foreach (var shipment in shipments)
                if (shipment.Id == runId) return shipment.Ship.Id;
            foreach (var run in returns)
                if (run.Id == runId) return run.CarrierId;
            return 0;
        }

        // Developer test: this share of the cargo fleet is lost, with whatever it carries.
        public void DestroyFleet(double share)
        {
            Revision++;
            var random = new Random(unchecked((int)Cycles * 7919 + seed));
            for (int t = 0; t < 3; t++)
            {
                int losses = (int)Math.Round(fleet[t].Count * share);
                for (int n = 0; n < losses && fleet[t].Count > 0; n++)
                    Lose(t, random.Next(fleet[t].Count));
            }
        }

        private struct Need
        {
            public int Colony, Good, Purpose, Priority;
            public double Amount;
        }

        private struct Supplier
        {
            public int Colony, Kind;
            public double Available;
        }

        private sealed class Order
        {
            public int From, Kind, To;
            public readonly double[] Quantity = new double[3 * Goods];
        }

        private void Dispatch(double now)
        {
            var needs = new List<Need>();
            var suppliers = new List<Supplier>[Goods];
            for (int g = 0; g < Goods; g++)
                suppliers[g] = new List<Supplier>();
            foreach (var colony in Colonies)
            {
                CollectNeeds(colony, needs);
                CollectSuppliers(colony, suppliers);
            }
            needs.Sort((a, b) =>
            {
                if (a.Priority != b.Priority) return a.Priority.CompareTo(b.Priority);
                if (a.Amount != b.Amount) return b.Amount.CompareTo(a.Amount);
                if (a.Colony != b.Colony) return a.Colony.CompareTo(b.Colony);
                return a.Good != b.Good ? a.Good.CompareTo(b.Good) : a.Purpose.CompareTo(b.Purpose);
            });

            Array.Clear(UnservedLastCycle, 0, Goods);
            var orders = new List<Order>();
            var byRoute = new Dictionary<long, Order>();
            var unserved = new double[needs.Count];
            for (int n = 0; n < needs.Count; n++)
                unserved[n] = Reserve(needs[n], suppliers[needs[n].Good], orders, byRoute);

            DispatchedLastCycle = 0;
            foreach (var order in orders)
                Send(order, now);
            for (int n = 0; n < needs.Count; n++)
                UnservedLastCycle[needs[n].Good] += unserved[n];
        }

        private void CollectNeeds(EconomyColony colony, List<Need> needs)
        {
            if (colony.Industry != EconomyIndustry.None)
            {
                for (int g = 0; g < Goods; g++)
                {
                    double full = FullNeed(colony, g);
                    if (full <= 0)
                        continue;
                    double have = colony.InputStock[g] + colony.Inbound[g] + colony.Claim[g];
                    if (have < 4 * full)
                        AddNeed(needs, colony, g, 0, 6 * full - have, colony.InputStock[g] < full ? 0 : 2);
                }
            }
            for (int g = 0; g < Goods; g++)
            {
                double balance = colony.Balance[g];
                double lead = Math.Max(0, 1 - LocalCover((EconomyGood)g, colony.PlanetClass));
                double trigger = -OrderBalance;
                if (balance > trigger)
                    continue;
                double amount = (-balance + lead) * colony.BaseUse((EconomyGood)g) - colony.Inbound[Goods + g] - colony.Claim[Goods + g];
                AddNeed(needs, colony, g, 1, amount, balance <= -CriticalBalance ? 1 : 3);
            }
            if (!colony.IsHub)
                return;
            for (int g = 0; g < Goods; g++)
            {
                double have = colony.HubStock[g] + colony.Inbound[2 * Goods + g] + colony.Claim[2 * Goods + g];
                if (have < .6 * hubTarget[g])
                    AddNeed(needs, colony, g, 2, hubTarget[g] - have, 4);
            }
        }

        private static void AddNeed(List<Need> needs, EconomyColony colony, int good, int purpose, double amount, int priority)
        {
            if (amount >= 1)
                needs.Add(new Need { Colony = colony.Index, Good = good, Purpose = purpose, Priority = priority, Amount = amount });
        }

        private void CollectSuppliers(EconomyColony colony, List<Supplier>[] suppliers)
        {
            if (Produces(colony.Industry))
            {
                int good = (int)Product(colony.Industry);
                double spare = colony.OutputStock - .5 * FullOutput(colony);
                if (spare >= 1)
                    suppliers[good].Add(new Supplier { Colony = colony.Index, Kind = 0, Available = spare });
            }
            for (int g = 0; g < Goods; g++)
            {
                if (colony.IsHub && colony.HubStock[g] >= 1)
                    suppliers[g].Add(new Supplier { Colony = colony.Index, Kind = 1, Available = .9 * colony.HubStock[g] });
                double balance = colony.Balance[g];
                if (balance >= OrderBalance)
                    suppliers[g].Add(new Supplier { Colony = colony.Index, Kind = 2, Available = (balance - .25) * colony.BaseUse((EconomyGood)g) });
            }
        }

        // Takes the need from the nearest suppliers. Returns what could not be found.
        private double Reserve(Need need, List<Supplier> list, List<Order> orders, Dictionary<long, Order> byRoute)
        {
            var candidates = new List<KeyValuePair<double, int>>();
            for (int s = 0; s < list.Count; s++)
            {
                var supplier = list[s];
                if (supplier.Colony == need.Colony || supplier.Available < 1)
                    continue;
                // Hubs restock from producers, not from each other.
                if (need.Purpose == 2 && supplier.Kind == 1)
                    continue;
                candidates.Add(new KeyValuePair<double, int>(trip(supplier.Colony, need.Colony), s));
            }
            candidates.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
            double remaining = need.Amount;
            for (int k = 0; k < candidates.Count && remaining >= 1; k++)
            {
                var supplier = list[candidates[k].Value];
                double take = Math.Min(remaining, supplier.Available);
                if (take < Math.Min(MinimumLoad, need.Amount))
                    continue;
                long key = ((long)supplier.Colony * 3 + supplier.Kind) * 1000000L + need.Colony;
                if (!byRoute.TryGetValue(key, out Order order))
                {
                    order = new Order { From = supplier.Colony, Kind = supplier.Kind, To = need.Colony };
                    byRoute.Add(key, order);
                    orders.Add(order);
                }
                order.Quantity[need.Purpose * Goods + need.Good] += take;
                supplier.Available -= take;
                list[candidates[k].Value] = supplier;
                remaining -= take;
            }
            return Math.Max(0, remaining);
        }

        private EconomyShip FreeShip(params EconomyCarrier[] preference)
        {
            foreach (var type in preference)
                foreach (var ship in fleet[(int)type])
                    if (ship.FreeAt < currentTime + CycleSeconds)
                        return ship;
            return null;
        }

        // Splits a route's goods into loads: freighters for big single goods, the rest mixed.
        private void Send(Order order, double now)
        {
            double seconds = trip(order.From, order.To);
            for (int slot = 0; slot < 3 * Goods; slot++)
                while (order.Quantity[slot] >= FreighterLeast)
                {
                    var ship = FreeShip(EconomyCarrier.Freighter);
                    if (ship == null)
                        break;
                    double load = Math.Min(CarrierHold[0], order.Quantity[slot]);
                    var items = new double[3 * Goods];
                    items[slot] = load;
                    order.Quantity[slot] -= load;
                    Launch(ship, order, items, seconds, now);
                    RecordLoad(order.From, order.To, slot % Goods, load);
                }
            while (true)
            {
                double total = 0;
                for (int slot = 0; slot < 3 * Goods; slot++)
                    total += order.Quantity[slot];
                if (total < 1)
                    return;
                var ship = total > CarrierHold[2]
                    ? FreeShip(EconomyCarrier.Transport, EconomyCarrier.Merchant, EconomyCarrier.Freighter)
                    : FreeShip(EconomyCarrier.Merchant, EconomyCarrier.Transport, EconomyCarrier.Freighter);
                if (ship == null)
                    return;
                double room = CarrierHold[(int)ship.Type];
                var items = new double[3 * Goods];
                for (int slot = 0; slot < 3 * Goods && room > 0; slot++)
                {
                    double part = Math.Min(room, order.Quantity[slot]);
                    items[slot] = part;
                    order.Quantity[slot] -= part;
                    room -= part;
                }
                Launch(ship, order, items, seconds, now);
            }
        }

        // Refineries and Hubs, in turn, so no one source carries all the ships' fuel.
        private List<EconomyColony> fuelSources;
        private int fuelTurn;

        private bool TakeFuel(Order order, double burn)
        {
            int fuel = (int)EconomyGood.Fuel;
            var from = Colonies[order.From];
            if (from.Industry == EconomyIndustry.FuelRefinery && order.Kind == 0 && from.OutputStock >= burn)
            {
                from.OutputStock -= burn;
                FuelBurned += burn;
                return true;
            }
            if (from.IsHub && order.Kind == 1 && from.HubStock[fuel] >= burn)
            {
                from.HubStock[fuel] -= burn;
                FuelBurned += burn;
                return true;
            }
            if (fuelSources == null)
            {
                fuelSources = new List<EconomyColony>();
                foreach (var colony in Colonies)
                    if (colony.Industry == EconomyIndustry.FuelRefinery || colony.IsHub)
                        fuelSources.Add(colony);
            }
            for (int tries = 0; tries < fuelSources.Count && tries < 12; tries++)
            {
                var source = fuelSources[fuelTurn++ % fuelSources.Count];
                if (source.Industry == EconomyIndustry.FuelRefinery && source.OutputStock >= burn)
                    source.OutputStock -= burn;
                else if (source.IsHub && source.HubStock[fuel] >= burn)
                    source.HubStock[fuel] -= burn;
                else
                    continue;
                FuelBurned += burn;
                return true;
            }
            return false;
        }

        private void Launch(EconomyShip ship, Order order, double[] items, double seconds, double now)
        {
            var from = Colonies[order.From];
            var to = Colonies[order.To];
            // The ship takes its round trip's fuel from a refinery or Hub, never from an ordinary
            // colony's own supply. Without any, it flies at half speed.
            double burn = CarrierFuelPerMinute[(int)ship.Type] * 2 * seconds / 60;
            double slow = TakeFuel(order, burn) ? 1 : 2;
            var shipment = new EconomyShipment { From = order.From, To = order.To, Ship = ship };
            double loaded = 0;
            for (int slot = 0; slot < 3 * Goods; slot++)
            {
                if (items[slot] <= 0)
                    continue;
                int good = slot % Goods;
                double amount = items[slot];
                switch (order.Kind)
                {
                    case 0:
                        amount = Math.Min(amount, from.OutputStock);
                        from.OutputStock -= amount;
                        break;
                    case 1:
                        amount = Math.Min(amount, from.HubStock[good]);
                        from.HubStock[good] -= amount;
                        break;
                    default:
                        from.Balance[good] -= amount / from.BaseUse((EconomyGood)good);
                        break;
                }
                shipment.Quantity[slot] = amount;
                to.Inbound[slot] += amount;
                loaded += amount;
            }
            if (loaded <= 0)
                return;
            // A ship that comes free part-way through the cycle leaves then, so ships make
            // as many trips as their time allows rather than one per cycle.
            double start = Math.Max(now, ship.FreeAt);
            shipment.ArriveAt = start + seconds * slow + LoadSeconds;
            ship.FreeAt = start + 2 * seconds * slow + 2 * LoadSeconds;
            shipment.Id = ++nextRunId;
            shipment.DepartAt = start + LoadSeconds;
            shipments.Add(shipment);
            returns.Add(new EconomyRun
            {
                Id = ++nextRunId, CarrierId = ship.Id, Type = ship.Type, From = order.To, To = order.From,
                DepartAt = shipment.ArriveAt + LoadSeconds, ArriveAt = ship.FreeAt, Military = IsMilitary(shipment)
            });
            Trips++;
            DispatchedLastCycle += loaded;
        }
    }
}
