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
            // The posted price as a multiple of the reference price.
            public double Level;
        }

        // What one station has posted for one good, until the next market tick.
        internal struct Posting
        {
            // 1 the station sells, -1 it buys, 0 neither.
            public int Side, Quantity;
            public MarketRole Role;
            public double Level;
            // The side it was last on, and the ticks since it posted an order.
            public int LastSide, Idle;
        }

        // Orders smaller than this are not posted. A station that only uses a good may ask to
        // buy less of it.
        public const double MinimumOrder = 10, MinimumUserBuy = 5;
        // A producer keeps this many cycles of its output; a Hub sells this share of its stock.
        private const double ProducerReserve = .5, HubSellShare = .9;

        // A station sells only what it holds above a share of its comfortable stock, and buys
        // only to bring itself up to a lower share, so a purchase never makes it buy back.
        // These are the shares for the producer of the good and for a Hub.
        private const double SellAbove = .7, BuyBelow = .6;
        // A station that only uses the good asks for it sooner, so more stations want to buy.
        private const double UserSellAbove = .95, UserBuyBelow = .85;
        // Ticks with no order before a station may change from selling to buying or back (1 hour).
        private const int SwitchTicks = 6;

        // Each station has one price level for a good, set by everything it holds of it. It sells
        // at that level and buys at a share of it, so it pays less than it charges.
        private const double PriceTop = 1.4, PriceSlope = .4, LeastLevel = .6, MostLevel = 1.8, BuyShare = .9;
        // The comfortable stock, in cycles: a producer's output, an industry's inputs and a
        // colony's own use. A colony's balance is counted from this many cycles below zero.
        private const double OutputComfort = 4, InputComfort = 6, ColonyComfort = 2;
        // Below these a buy order is urgent (see Urgent).
        private const double UrgentInputCycles = 4, UrgentHubShare = .5;

        // Bumped by every change a trade makes, so saved text is made again.
        public long Revision;

        // The order the colony's station has posted for one good. Trading only lowers what is
        // left of it; the price and the side change only at a market tick.
        public MarketQuote Quote(EconomyColony colony, int good)
        {
            Posting posted = colony.Board[good];
            if (posted.Side == 0 || posted.Quantity <= 0)
                return default;
            return new MarketQuote { StationSells = posted.Side > 0, Quantity = posted.Quantity, Role = posted.Role, Level = posted.Level };
        }

        // The market tick: every station reviews its stock and posts new orders and prices.
        public void PostMarket()
        {
            foreach (var colony in Colonies)
                for (int g = 0; g < Goods; g++)
                    Post(colony, g);
            Revision++;
        }

        private void Post(EconomyColony colony, int good)
        {
            Supply(colony, good, out double held, out double comfort);
            double output = SpareOutput(colony, good), hub = SpareHub(colony, good), surplus = SpareSurplus(colony, good);
            bool user = OnlyUses(colony, good);
            double sells = Math.Min(output + hub + surplus, held - (user ? UserSellAbove : SellAbove) * comfort);
            double buys = (user ? UserBuyBelow : BuyBelow) * comfort - held;
            int side = sells >= MinimumOrder ? 1 : buys >= (user ? MinimumUserBuy : MinimumOrder) ? -1 : 0;

            Posting posted = colony.Board[good];
            if (side != 0 && posted.LastSide != 0 && side != posted.LastSide && posted.Idle < SwitchTicks)
                side = 0;
            if (side == 0)
            {
                posted.Side = posted.Quantity = 0;
                posted.Role = MarketRole.None;
                posted.Level = 0;
                posted.Idle++;
            }
            else
            {
                posted.Side = posted.LastSide = side;
                posted.Idle = 0;
                posted.Quantity = (int)Math.Floor(side > 0 ? sells : buys);
                posted.Role = side > 0 ? SellRole(output, hub, surplus) : BuyRole(colony, good);
                posted.Level = Level(held / comfort) * (side > 0 ? 1 : BuyShare);
            }
            colony.Board[good] = posted;
        }

        private static bool Makes(EconomyColony colony, int good) =>
            Produces(colony.Industry) && (int)Product(colony.Industry) == good;

        // True where the station neither makes the good nor is a Hub trading it on.
        public static bool OnlyUses(EconomyColony colony, int good) => !colony.IsHub && !Makes(colony, good);

        private double SpareOutput(EconomyColony colony, int good) =>
            Makes(colony, good) ? Math.Max(0, colony.OutputStock - ProducerReserve * FullOutput(colony)) : 0;

        private static double SpareHub(EconomyColony colony, int good) => colony.IsHub ? HubSellShare * colony.HubStock[good] : 0;

        private static double SpareSurplus(EconomyColony colony, int good) =>
            Math.Max(0, colony.Balance[good] - .25) * colony.BaseUse((EconomyGood)good);

        // The stock most of a sale comes from.
        private static MarketRole SellRole(double output, double hub, double surplus) =>
            output >= hub && output >= surplus ? MarketRole.Producer : hub >= surplus ? MarketRole.HubSell : MarketRole.Surplus;

        // What each stock lacks of what it would like.
        private double InputGap(EconomyColony colony, int good)
        {
            double need = colony.Industry == EconomyIndustry.None ? 0 : FullNeed(colony, good);
            return Math.Max(0, InputComfort * need - colony.InputStock[good]);
        }

        private double HubGap(EconomyColony colony, int good) => colony.IsHub ? Math.Max(0, hubTarget[good] - colony.HubStock[good]) : 0;

        private static double ColonyGap(EconomyColony colony, int good) =>
            Math.Max(0, -colony.Balance[good]) * colony.BaseUse((EconomyGood)good);

        // Why the station buys, for jobs: an urgent stock first, otherwise the one lacking most.
        private MarketRole BuyRole(EconomyColony colony, int good)
        {
            double need = colony.Industry == EconomyIndustry.None ? 0 : FullNeed(colony, good);
            if (need > 0 && colony.InputStock[good] < UrgentInputCycles * need)
                return MarketRole.Industry;
            if (colony.Balance[good] <= -OrderBalance)
                return MarketRole.Shortage;
            if (colony.IsHub && colony.HubStock[good] < UrgentHubShare * hubTarget[good])
                return MarketRole.HubBuy;
            double input = InputGap(colony, good), hub = HubGap(colony, good), own = ColonyGap(colony, good);
            return input > 0 && input >= hub && input >= own ? MarketRole.Industry
                : hub > 0 && hub >= own ? MarketRole.HubBuy : MarketRole.Shortage;
        }

        // A buy order is urgent (stage 5, see Design/EconomyJobs.md) when a colony is in shortage,
        // an industry holds under 4 cycles of an input, or a Hub holds under half its target.
        public bool Urgent(EconomyColony colony, int good, MarketQuote quote, out string text)
        {
            text = "";
            if (quote.Quantity <= 0 || quote.StationSells)
                return false;
            switch (quote.Role)
            {
                case MarketRole.Shortage:
                    text = "short " + Math.Max(0, -colony.Balance[good]).ToString("0.0") + " cycles";
                    return colony.Balance[good] <= -OrderBalance;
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

        private static bool IsSale(MarketRole role) =>
            role == MarketRole.Producer || role == MarketRole.HubSell || role == MarketRole.Surplus;

        private void Supply(EconomyColony colony, int good, out double held, out double comfort)
        {
            double use = colony.BaseUse((EconomyGood)good);
            held = (colony.Balance[good] + ColonyComfort) * use;
            comfort = ColonyComfort * use;
            if (Produces(colony.Industry) && (int)Product(colony.Industry) == good)
            {
                held += colony.OutputStock;
                comfort += OutputComfort * FullOutput(colony);
            }
            double need = colony.Industry == EconomyIndustry.None ? 0 : FullNeed(colony, good);
            if (need > 0)
            {
                held += colony.InputStock[good];
                comfort += InputComfort * need;
            }
            if (colony.IsHub)
            {
                held += colony.HubStock[good];
                comfort += hubTarget[good];
            }
        }

        private static double Level(double ratio) => Clamp(PriceTop - PriceSlope * ratio, LeastLevel, MostLevel);

        // A trade at the posted order: bought from the station, or sold to it.
        public void Trade(EconomyColony colony, int good, double units)
        {
            Posting posted = colony.Board[good];
            if (posted.Side == 0)
                return;
            double left = units, part;
            if (posted.Side > 0)
            {
                part = Math.Min(left, SpareOutput(colony, good));
                Move(colony, good, MarketRole.Producer, part); left -= part;
                part = Math.Min(left, SpareHub(colony, good));
                Move(colony, good, MarketRole.HubSell, part); left -= part;
                Move(colony, good, MarketRole.Surplus, left);
            }
            else
            {
                part = Math.Min(left, InputGap(colony, good));
                Move(colony, good, MarketRole.Industry, part); left -= part;
                part = Math.Min(left, HubGap(colony, good));
                Move(colony, good, MarketRole.HubBuy, part); left -= part;
                part = Math.Min(left, ColonyGap(colony, good));
                Move(colony, good, MarketRole.Shortage, part); left -= part;
                Move(colony, good, posted.Role, left);
            }
            Use(colony, good, units);
        }

        // Stock moves into or out of one of the station's stocks, and any order that way shrinks.
        public void ApplyTrade(EconomyColony colony, int good, MarketRole role, double units)
        {
            Move(colony, good, role, units);
            if (colony.Board[good].Side == (IsSale(role) ? 1 : -1))
                Use(colony, good, units);
            else
                Revision++;
        }

        private void Use(EconomyColony colony, int good, double units)
        {
            colony.Board[good].Quantity = Math.Max(0, colony.Board[good].Quantity - (int)Math.Round(units));
            Revision++;
        }

        private void Move(EconomyColony colony, int good, MarketRole role, double units)
        {
            if (units <= 0)
                return;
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
