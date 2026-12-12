using System;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    // The living economy's rules: what colonies and industries use, make and store, and the
    // carriers that move goods between them (EconomyLogistics.cs). No game objects or screen
    // code, so it can be tested on its own. Stages 1 and 2: the player's market does not read
    // it yet. All figures are provisional tuning values. See Design/EconomyNumbers.md and
    // Design/EconomyCarriers.md.
    public enum EconomyGood
    {
        RawMaterials, Volatiles, ManufacturedGoods, Provisions, Fuel, AdvancedComponents, Pharmaceuticals
    }

    public enum EconomyIndustry
    {
        None, Mining, VolatileExtraction, Manufacturing, HighTech, FuelRefinery, Agriculture, Research, Shipyard, UniCom
    }

    public sealed class EconomyColony
    {
        public string Name;
        public int Level;
        public char PlanetClass;
        public EconomyIndustry Industry;

        // Running shortage (below zero) or surplus of each good, in cycles of its own use.
        public readonly double[] Balance = new double[EconomySimulation.Goods];
        internal readonly int[] Condition = new int[EconomySimulation.Goods];

        // Industry only.
        public readonly double[] InputStock = new double[EconomySimulation.Goods];
        public double OutputStock;
        // How much of full output was reached in the latest cycle, from 0 to 1.
        public double Operating = 1;
        // Shipyards and UniCom only: full-rate building done so far.
        public double ShipWork;

        // Commercial Hubs, and Unity, keep stock for the stations around them.
        public bool IsHub;
        public readonly double[] HubStock = new double[EconomySimulation.Goods];
        // The station's posted market orders, one for each good.
        internal readonly EconomySimulation.Posting[] Board = new EconomySimulation.Posting[EconomySimulation.Goods];
        // Position in the colony list, set by the economy.
        public int Index;
        // Goods on their way here, by purpose (0 industry inputs, 1 colony, 2 Hub stock) then good.
        internal readonly double[] Inbound = new double[3 * EconomySimulation.Goods];
        // Goods a player has accepted a job to bring here; counted as on their way, so no cargo ship is sent for them.
        internal readonly double[] Claim = new double[3 * EconomySimulation.Goods];
        // Shipyards only: the ship being built and the materials put into it.
        internal int Building = -1;
        internal double BuildProgress;

        public double SizePoints => EconomySimulation.SizePoints(Level);
        public double BaseUse(EconomyGood good) => SizePoints * EconomySimulation.UsePerPoint[(int)good];
        public bool Short(EconomyGood good) => Balance[(int)good] <= -EconomySimulation.OrderBalance;
        public bool Surplus(EconomyGood good) => Balance[(int)good] >= EconomySimulation.OrderBalance;
        public bool Critical(EconomyGood good) => Balance[(int)good] <= -EconomySimulation.CriticalBalance;
    }

    public sealed partial class EconomySimulation
    {
        public const int Goods = 7;
        public const double CycleSeconds = 600;
        public const double OrderBalance = .75, CriticalBalance = 1.75;
        private const double RepeatChance = .5, BalanceKept = .75;
        private const double StartCycles = 6, StorageCycles = 12;
        // Total industrial capacity against total demand. 110% was too thin once goods were carried.
        private const double SpareCapacity = 1.3;

        // In EconomyGood order.
        internal static readonly double[] UsePerPoint = { 8, 6, 14, 20, 20, 2, 3 };
        private static readonly double[] ShipyardUsePerPoint = { 130, 6, 80, 0, 45, 10, 0 };
        // UniCom (Unity Stardock) builds its ships and runs its war on outlaws. It grows with the
        // galaxy: this is its use for each size point of every colony there is.
        private static readonly double[] UniComUsePerGalaxyPoint = { 3, .5, 2.5, 1.2, 5, .4, .08 };
        private static readonly double[] PointsByLevel = { 0, 1, 2, 3.5, 6, 10 };

        public static double SizePoints(int level) => PointsByLevel[Math.Max(0, Math.Min(5, level))];

        public static EconomyGood Product(EconomyIndustry industry)
        {
            switch (industry)
            {
                case EconomyIndustry.Mining: return EconomyGood.RawMaterials;
                case EconomyIndustry.VolatileExtraction: return EconomyGood.Volatiles;
                case EconomyIndustry.Manufacturing: return EconomyGood.ManufacturedGoods;
                case EconomyIndustry.HighTech: return EconomyGood.AdvancedComponents;
                case EconomyIndustry.FuelRefinery: return EconomyGood.Fuel;
                case EconomyIndustry.Agriculture: return EconomyGood.Provisions;
                case EconomyIndustry.Research: return EconomyGood.Pharmaceuticals;
                default: throw new ArgumentOutOfRangeException(nameof(industry));
            }
        }

        public static bool Produces(EconomyIndustry industry) =>
            industry != EconomyIndustry.None && industry != EconomyIndustry.Shipyard && industry != EconomyIndustry.UniCom;

        // Inputs for one unit of output, in EconomyGood order.
        private static readonly double[][] Recipes =
        {
            new double[] { 0, 0, 0, 0, 0, 0, 0 },
            new[] { 0, .01, .06, 0, .20, 0, 0 },
            new[] { 0, 0, .12, 0, .10, .01, 0 },
            new[] { .90, .08, 0, 0, .06, 0, 0 },
            new[] { .60, .30, .90, 0, 0, 0, 0 },
            new[] { 0, .15, .05, 0, 0, 0, 0 },
            new[] { .30, .04, 0, 0, 0, 0, 0 },
            new[] { .50, .30, 0, 0, 0, 0, 0 },
            new double[] { 0, 0, 0, 0, 0, 0, 0 },
            new double[] { 0, 0, 0, 0, 0, 0, 0 }
        };

        // The share of its own use a colony makes locally. The rest is bought in steadily (or sold,
        // above 1) and never builds into a critical shortage.
        public static double LocalCover(EconomyGood good, char planetClass)
        {
            switch (good)
            {
                case EconomyGood.Provisions: return FoodCover(planetClass);
                case EconomyGood.Fuel: return .7;
                case EconomyGood.ManufacturedGoods: return .6;
                default: return 1;
            }
        }

        // The share of its own Provisions a colony grows, by the class of its world.
        public static double FoodCover(char planetClass)
        {
            switch (planetClass)
            {
                case 'O': return 1.6;
                case 'M': return 1.3;
                case 'L': return .7;
                case 'K': return .5;
                case 'H': return .4;
                case 'D': return .2;
                default: return 1;
            }
        }

        private struct Swing
        {
            public double Short, Surplus, Least, Most;
            public Swing(double shortage, double surplus, double least, double most)
            {
                Short = shortage;
                Surplus = surplus;
                Least = least;
                Most = most;
            }
            // Average amount bought in per cycle, as a share of use.
            public double NetNeed => (Short - Surplus) * (Least + Most) * .5;
        }

        // Essentials fall short harder and more often than they overflow.
        private static Swing SwingFor(EconomyGood good, char planetClass)
        {
            switch (good)
            {
                case EconomyGood.Provisions:
                    // Temperate worlds have droughts and hard seasons.
                    return planetClass == 'M' ? new Swing(.30, .12, .45, 1.0) : new Swing(.30, .12, .35, .90);
                case EconomyGood.Pharmaceuticals:
                    return new Swing(.30, .12, .35, .90);
                case EconomyGood.Fuel:
                    return new Swing(.24, .16, .30, .85);
                default:
                    return new Swing(.20, .20, .25, .75);
            }
        }

        public readonly IReadOnlyList<EconomyColony> Colonies;
        public long Cycles { get; private set; }
        private readonly int seed;
        private readonly double[] rates = new double[Recipes.Length];
        private double[] demands = new double[Goods];
        // Size points of every colony together.
        private readonly double galaxyPoints;

        // tripSeconds gives the one-way trip between two colonies, by position in the list.
        public EconomySimulation(int seed, IReadOnlyList<EconomyColony> colonies, Func<int, int, double> tripSeconds = null)
        {
            this.seed = seed;
            Colonies = colonies;
            trip = tripSeconds ?? ((from, to) => 300);
            for (int i = 0; i < colonies.Count; i++)
            {
                colonies[i].Index = i;
                galaxyPoints += colonies[i].SizePoints;
            }
            // The fleet's fuel adds to demand, and the fleet is sized from demand.
            SetRates();
            SizeFleet();
            SetRates();
            foreach (var colony in colonies)
                Stock(colony);
            StockHubs();
            PostMarket();
        }

        // Full output per cycle for each size point of this industry.
        public double Rate(EconomyIndustry industry) => rates[(int)industry];

        public double FullOutput(EconomyColony colony) => Rate(colony.Industry) * colony.SizePoints;

        // What has to be moved to its users in an average cycle, with every industry running.
        public double Demand(EconomyGood good) => demands[(int)good];

        // What an industry takes of one good in a cycle at full rate.
        public double FullNeed(EconomyColony colony, int good)
        {
            if (colony.Industry == EconomyIndustry.UniCom)
                return UniComUsePerGalaxyPoint[good] * galaxyPoints;
            if (colony.Industry == EconomyIndustry.Shipyard)
                return ShipyardUsePerPoint[good] * colony.SizePoints;
            return Recipes[(int)colony.Industry][good] * FullOutput(colony);
        }

        // Station numbers vary by galaxy, so each type's rate is set from this galaxy's demand.
        private void SetRates()
        {
            var points = new double[Recipes.Length];
            var outside = new double[Goods];
            double foodGap = 0;
            foreach (var colony in Colonies)
            {
                points[(int)colony.Industry] += colony.SizePoints;
                for (int g = 0; g < Goods; g++)
                {
                    var good = (EconomyGood)g;
                    outside[g] += SwingFor(good, colony.PlanetClass).NetNeed * colony.BaseUse(good);
                    if (good != EconomyGood.Provisions)
                        outside[g] += (1 - LocalCover(good, colony.PlanetClass)) * colony.BaseUse(good);
                }
                foodGap += (1 - FoodCover(colony.PlanetClass)) * colony.BaseUse(EconomyGood.Provisions);
            }
            outside[(int)EconomyGood.Provisions] += Math.Max(0, foodGap);
            for (int g = 0; g < Goods; g++)
                outside[g] += PeaceYardDuty * ShipyardUsePerPoint[g] * points[(int)EconomyIndustry.Shipyard]
                    + (points[(int)EconomyIndustry.UniCom] > 0 ? UniComUsePerGalaxyPoint[g] * galaxyPoints : 0);
            outside[(int)EconomyGood.Fuel] += carrierFuel;

            // Industries use each other's goods, so repeat until the rates settle.
            for (int pass = 0; pass < 200; pass++)
            {
                var demand = (double[])outside.Clone();
                for (int type = 0; type < Recipes.Length; type++)
                    for (int g = 0; g < Goods; g++)
                        demand[g] += Recipes[type][g] * rates[type] * points[type];
                for (int type = 0; type < Recipes.Length; type++)
                {
                    var industry = (EconomyIndustry)type;
                    if (!Produces(industry) || points[type] <= 0)
                        continue;
                    rates[type] = SpareCapacity * demand[(int)Product(industry)] / points[type];
                }
                demands = demand;
            }
        }

        private void Stock(EconomyColony colony)
        {
            if (colony.Industry == EconomyIndustry.None)
                return;
            for (int g = 0; g < Goods; g++)
                colony.InputStock[g] = StartCycles * FullNeed(colony, g);
            if (Produces(colony.Industry))
                colony.OutputStock = StartCycles * FullOutput(colony);
        }

        // Runs every whole cycle up to this many seconds since the galaxy began.
        public void AdvanceTo(double seconds)
        {
            long due = (long)Math.Floor(seconds / CycleSeconds);
            while (Cycles < due)
            {
                Cycles++;
                double now = Cycles * CycleSeconds;
                CycleStarting?.Invoke(now);
                Deliver(now);
                for (int i = 0; i < Colonies.Count; i++)
                {
                    Drift(Colonies[i], i);
                    Work(Colonies[i]);
                }
                Shipbuilding(now);
                Dispatch(now);
                UpdateCharters();
                PostMarket();
            }
        }

        private void Drift(EconomyColony colony, int index)
        {
            for (int g = 0; g < Goods; g++)
            {
                Swing swing = SwingFor((EconomyGood)g, colony.PlanetClass);
                ulong state = unchecked((ulong)(uint)seed * 0xD1B54A32D192ED03UL
                    ^ (ulong)Cycles * 0xABC98388FB8FAC03UL
                    ^ (ulong)(index * Goods + g + 1) * 0x9E3779B97F4A7C15UL);
                if (Next(ref state) >= RepeatChance)
                {
                    double draw = Next(ref state);
                    colony.Condition[g] = draw < swing.Short ? -1 : draw < swing.Short + swing.Surplus ? 1 : 0;
                }
                double move = swing.Least + (swing.Most - swing.Least) * Next(ref state);
                // A steady gap is bought in every cycle; an excess (food) builds up to be sold.
                double cover = LocalCover((EconomyGood)g, colony.PlanetClass);
                colony.Balance[g] = colony.Balance[g] * BalanceKept + colony.Condition[g] * move + (cover - 1);
            }
        }

        // A number from 0 up to 1, the same for the same galaxy, colony, good and cycle.
        private static double Next(ref ulong state)
        {
            unchecked
            {
                ulong z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return ((z ^ (z >> 31)) >> 11) * (1.0 / 9007199254740992.0);
            }
        }

        // An industry makes as much as its scarcest input and its storage room allow.
        private void Work(EconomyColony colony)
        {
            if (colony.Industry == EconomyIndustry.None)
                return;
            double share = 1;
            for (int g = 0; g < Goods; g++)
            {
                double need = FullNeed(colony, g);
                if (need > 0)
                    share = Math.Min(share, colony.InputStock[g] / need);
            }
            double output = Produces(colony.Industry) ? FullOutput(colony) : 0;
            if (output > 0)
                share = Math.Min(share, (StorageCycles * output - colony.OutputStock) / output);
            share = Math.Max(0, share);
            // Shipyards work at full rate only while a fleet is short.
            if (colony.Industry == EconomyIndustry.Shipyard)
                share = Math.Min(share, YardActivity());
            double used = 0;
            for (int g = 0; g < Goods; g++)
            {
                double taken = Math.Min(colony.InputStock[g], share * FullNeed(colony, g));
                colony.InputStock[g] -= taken;
                used += taken;
            }
            colony.OutputStock += share * output;
            if (colony.Industry == EconomyIndustry.Shipyard)
            {
                colony.ShipWork += share * colony.SizePoints;
                AddToBuild(colony, used);
            }
            if (colony.Industry == EconomyIndustry.UniCom)
                colony.ShipWork += share;
            colony.Operating = share;
        }
    }
}
