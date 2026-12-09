using System;

namespace UniCom.Prototype
{
    // The player market's view of the living economy (stage 4): what a colony's station has to
    // spare or needs, at what price, and what a trade does to the stock. No game objects or
    // screen code. See Design/EconomyMarket.md. All figures are provisional.
    public sealed partial class EconomySimulation
    {
        public enum MarketRole { None, Producer, HubSell, Surplus, Industry, HubBuy, Shortage }

        public struct MarketQuote
        {
            public bool StationSells;
            public int Quantity;
            public MarketRole Role;
        }

        // Orders smaller than this are not shown.
        public const double MinimumOrder = 10;
        // A producer keeps this many cycles of its output; a Hub sells this share of its stock.
        private const double ProducerReserve = .5, HubSellShare = .9;
        // An industry buys up to this many cycles of its needs; a colony up to this far over zero.
        private const double InputLimit = 8, ShortageOver = 1;

        // Bumped by every change a trade makes, so saved text is made again.
        public long Revision;

        // What the colony's station sells, or else buys, of one good, from the real stock.
        public MarketQuote Quote(EconomyColony colony, int good)
        {
            double sells = SellAmount(colony, good, out MarketRole sellRole);
            double buys = BuyAmount(colony, good, out MarketRole buyRole);
            if (sellRole != MarketRole.None && sells >= buys)
                return new MarketQuote { StationSells = true, Quantity = (int)Math.Floor(sells), Role = sellRole };
            if (buyRole != MarketRole.None)
                return new MarketQuote { StationSells = false, Quantity = (int)Math.Floor(buys), Role = buyRole };
            return default;
        }

        private double SellAmount(EconomyColony colony, int good, out MarketRole role)
        {
            double amount;
            if (Produces(colony.Industry) && (int)Product(colony.Industry) == good)
            {
                amount = colony.OutputStock - ProducerReserve * FullOutput(colony);
                if (amount >= MinimumOrder) { role = MarketRole.Producer; return amount; }
            }
            if (colony.IsHub)
            {
                amount = HubSellShare * colony.HubStock[good];
                if (amount >= MinimumOrder) { role = MarketRole.HubSell; return amount; }
            }
            if (colony.Balance[good] >= OrderBalance)
            {
                amount = (colony.Balance[good] - .25) * colony.BaseUse((EconomyGood)good);
                if (amount >= MinimumOrder) { role = MarketRole.Surplus; return amount; }
            }
            role = MarketRole.None;
            return 0;
        }

        private double BuyAmount(EconomyColony colony, int good, out MarketRole role)
        {
            double amount;
            double need = colony.Industry == EconomyIndustry.None ? 0 : FullNeed(colony, good);
            if (need > 0)
            {
                amount = InputLimit * need - colony.InputStock[good];
                if (amount >= MinimumOrder) { role = MarketRole.Industry; return amount; }
            }
            if (colony.IsHub)
            {
                amount = hubTarget[good] - colony.HubStock[good];
                if (amount >= MinimumOrder) { role = MarketRole.HubBuy; return amount; }
            }
            if (colony.Balance[good] <= -OrderBalance)
            {
                amount = (-colony.Balance[good] + ShortageOver) * colony.BaseUse((EconomyGood)good);
                if (amount >= MinimumOrder) { role = MarketRole.Shortage; return amount; }
            }
            role = MarketRole.None;
            return 0;
        }

        // A buy order is urgent (stage 5, see Design/EconomyJobs.md) when a colony is in shortage,
        // an industry holds under 4 cycles of an input, or a Hub holds under half its target.
        private const double UrgentInputCycles = 4, UrgentHubShare = .5;

        public bool Urgent(EconomyColony colony, int good, MarketQuote quote, out string text)
        {
            text = "";
            if (quote.Quantity <= 0 || quote.StationSells)
                return false;
            switch (quote.Role)
            {
                case MarketRole.Shortage:
                    text = "short " + (-colony.Balance[good]).ToString("0.0") + " cycles";
                    return true;
                case MarketRole.Industry:
                    double need = FullNeed(colony, good);
                    double cycles = need > 0 ? colony.InputStock[good] / need : 0;
                    text = "holds " + cycles.ToString("0.0") + " cycles";
                    return cycles < UrgentInputCycles;
                case MarketRole.HubBuy:
                    double share = colony.HubStock[good] / Math.Max(1, hubTarget[good]);
                    text = "holds " + (100 * share).ToString("0") + "% of its target";
                    return share < UrgentHubShare;
                default:
                    return false;
            }
        }

        // Jobs (stage 5) may claim at most this share of a buyer's open need.
        public const double ClaimShare = .5;

        public static int PurposeOf(MarketRole role)
        {
            switch (role)
            {
                case MarketRole.Industry: return 0;
                case MarketRole.Shortage: return 1;
                case MarketRole.HubBuy: return 2;
                default: return -1;
            }
        }

        private static MarketRole RoleOfPurpose(int purpose) =>
            purpose == 0 ? MarketRole.Industry : purpose == 1 ? MarketRole.Shortage : MarketRole.HubBuy;

        // How much more of a good a job may claim at this buyer for this purpose.
        public int Claimable(EconomyColony colony, int good, int purpose)
        {
            var quote = Quote(colony, good);
            if (quote.StationSells || quote.Quantity <= 0 || PurposeOf(quote.Role) != purpose)
                return 0;
            return Math.Max(0, (int)Math.Floor(ClaimShare * quote.Quantity - colony.Claim[purpose * Goods + good]));
        }

        public void Claim(EconomyColony colony, int good, int purpose, double units)
        {
            colony.Claim[purpose * Goods + good] += units;
            Revision++;
        }

        public void Release(EconomyColony colony, int good, int purpose, double units)
        {
            int slot = purpose * Goods + good;
            colony.Claim[slot] = Math.Max(0, colony.Claim[slot] - units);
            Revision++;
        }

        // Goods brought by a job: the claim is released and the goods join the buyer's stock.
        public void Deliver(EconomyColony colony, int good, int purpose, double units)
        {
            Release(colony, good, purpose, units);
            ApplyTrade(colony, good, RoleOfPurpose(purpose), units);
        }

        private static double Clamp(double value, double least, double most) => value < least ? least : value > most ? most : value;

        // The price as a multiple of the reference price, after this many units have been traded.
        public double Factor(EconomyColony colony, int good, MarketRole role, double units)
        {
            double use = colony.BaseUse((EconomyGood)good);
            switch (role)
            {
                case MarketRole.Producer:
                    return Clamp(1.45 - .07 * (colony.OutputStock - units) / Math.Max(1, FullOutput(colony)), .6, 1.45);
                case MarketRole.HubSell:
                    return Clamp(1.3 - .5 * (colony.HubStock[good] - units) / Math.Max(1, hubTarget[good]), .7, 1.4);
                case MarketRole.Surplus:
                    return Clamp(.9 - .1 * (colony.Balance[good] - units / use), .6, .9);
                case MarketRole.Industry:
                    return Clamp(1.7 - .12 * (colony.InputStock[good] + units) / Math.Max(1, FullNeed(colony, good)), .8, 1.8);
                case MarketRole.HubBuy:
                    return Clamp(1.1 + .4 * (1 - (colony.HubStock[good] + units) / Math.Max(1, hubTarget[good])), .8, 1.5);
                case MarketRole.Shortage:
                    return Clamp(1.1 + .3 * (-colony.Balance[good] - units / use), 1.1, 1.8);
                default:
                    return 1;
            }
        }

        // Stock moves by a trade made at the station: sold to the player, or bought from the player.
        public void ApplyTrade(EconomyColony colony, int good, MarketRole role, double units)
        {
            double use = colony.BaseUse((EconomyGood)good);
            switch (role)
            {
                case MarketRole.Producer: colony.OutputStock = Math.Max(0, colony.OutputStock - units); break;
                case MarketRole.HubSell: colony.HubStock[good] = Math.Max(0, colony.HubStock[good] - units); break;
                case MarketRole.Surplus: colony.Balance[good] -= units / use; break;
                case MarketRole.Industry: colony.InputStock[good] += units; break;
                case MarketRole.HubBuy: colony.HubStock[good] += units; break;
                case MarketRole.Shortage: colony.Balance[good] += units / use; break;
            }
            Revision++;
        }

        // Goods handed in for nothing, such as a delivered procurement cargo.
        public void Deposit(EconomyColony colony, int good, double units)
        {
            if (colony.Industry != EconomyIndustry.None && FullNeed(colony, good) > 0)
                ApplyTrade(colony, good, MarketRole.Industry, units);
            else if (colony.IsHub)
                ApplyTrade(colony, good, MarketRole.HubBuy, units);
            else
                ApplyTrade(colony, good, MarketRole.Shortage, units);
        }
    }
}
