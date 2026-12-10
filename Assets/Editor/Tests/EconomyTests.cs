using System.Collections.Generic;
using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // The living economy's production, use and cargo ships.
    public sealed class EconomyTests
    {
        private static List<EconomyColony> SmallGalaxy()
        {
            var colonies = new List<EconomyColony>();
            for (int type = 0; type <= (int)EconomyIndustry.Shipyard; type++)
                for (int level = 1; level <= 5; level++)
                    colonies.Add(new EconomyColony
                    {
                        Name = type + "-" + level, Level = level, PlanetClass = "OMLKHD"[level], Industry = (EconomyIndustry)type,
                        // One Commercial Hub.
                        IsHub = type == 0 && level == 3
                    });
            return colonies;
        }

        private static int Ships(EconomySimulation economy, EconomyCarrier type) => economy.FleetCount(type);

        [Test]
        public void TheSameGalaxyAndTimeGiveTheSameEconomy()
        {
            var once = new EconomySimulation(12, SmallGalaxy());
            var inSteps = new EconomySimulation(12, SmallGalaxy());
            once.AdvanceTo(36000);
            for (int second = 0; second <= 36000; second += 250)
                inSteps.AdvanceTo(second);

            Assert.AreEqual(60, inSteps.Cycles);
            Assert.AreEqual(once.Trips, inSteps.Trips);
            for (int i = 0; i < once.Colonies.Count; i++)
            {
                CollectionAssert.AreEqual(once.Colonies[i].Balance, inSteps.Colonies[i].Balance);
                CollectionAssert.AreEqual(once.Colonies[i].InputStock, inSteps.Colonies[i].InputStock);
                Assert.AreEqual(once.Colonies[i].OutputStock, inSteps.Colonies[i].OutputStock);
            }
        }

        [Test]
        public void CargoShipsKeepIndustriesRunningWithoutGoingNegative()
        {
            var economy = new EconomySimulation(5, SmallGalaxy());
            economy.AdvanceTo(48 * 3600);

            int industries = 0;
            double running = 0;
            foreach (var colony in economy.Colonies)
            {
                foreach (double stock in colony.InputStock)
                    Assert.GreaterOrEqual(stock, 0);
                Assert.GreaterOrEqual(colony.OutputStock, 0);
                if (colony.Industry == EconomyIndustry.None)
                    continue;
                industries++;
                running += colony.Operating;
            }
            Assert.Greater(running / industries, .5, "Industries should not stop once ships deliver.");
            Assert.Greater(economy.Trips, 0);
        }

        private static void AssertSame(EconomySimulation a, EconomySimulation b)
        {
            Assert.AreEqual(a.Cycles, b.Cycles);
            Assert.AreEqual(a.Trips, b.Trips);
            Assert.AreEqual(a.ShipsInFlight, b.ShipsInFlight);
            Assert.AreEqual(a.GoodsLost, b.GoodsLost);
            Assert.AreEqual(a.FuelBurned, b.FuelBurned);
            CollectionAssert.AreEqual(a.ShipsBuilt, b.ShipsBuilt);
            CollectionAssert.AreEqual(a.ShipsLost, b.ShipsLost);
            CollectionAssert.AreEqual(a.EmergencyBuilt, b.EmergencyBuilt);
            for (int t = 0; t < 3; t++)
            {
                Assert.AreEqual(a.FleetCount((EconomyCarrier)t), b.FleetCount((EconomyCarrier)t));
                Assert.AreEqual(a.FleetBusy((EconomyCarrier)t), b.FleetBusy((EconomyCarrier)t));
            }
            for (int i = 0; i < a.Colonies.Count; i++)
            {
                CollectionAssert.AreEqual(a.Colonies[i].Balance, b.Colonies[i].Balance);
                CollectionAssert.AreEqual(a.Colonies[i].InputStock, b.Colonies[i].InputStock);
                CollectionAssert.AreEqual(a.Colonies[i].HubStock, b.Colonies[i].HubStock);
                Assert.AreEqual(a.Colonies[i].OutputStock, b.Colonies[i].OutputStock);
                Assert.AreEqual(a.Colonies[i].Operating, b.Colonies[i].Operating);
                Assert.AreEqual(a.Colonies[i].ShipWork, b.Colonies[i].ShipWork);
            }
        }

        [Test]
        public void ASavedEconomyCarriesOnExactlyLikeOneThatNeverStopped()
        {
            var straight = new EconomySimulation(21, SmallGalaxy());
            var interrupted = new EconomySimulation(21, SmallGalaxy());
            straight.AdvanceTo(30 * 3600);
            interrupted.AdvanceTo(30 * 3600);
            interrupted.DestroyFleet(.25);
            straight.DestroyFleet(.25);
            // Part-way through a cycle's trips, with ships on their way.
            straight.AdvanceTo(30 * 3600 + 1800);
            interrupted.AdvanceTo(30 * 3600 + 1800);
            Assert.Greater(interrupted.ShipsInFlight, 0);

            string saved = interrupted.Capture();
            var restored = new EconomySimulation(21, SmallGalaxy());
            Assert.IsTrue(restored.Restore(saved));
            AssertSame(interrupted, restored);
            Assert.AreEqual(saved, restored.Capture());

            straight.AdvanceTo(60 * 3600);
            restored.AdvanceTo(60 * 3600);
            AssertSame(straight, restored);
        }

        [Test]
        public void ASavedEconomyOfAnotherGalaxyOrDamagedTextIsRefused()
        {
            var economy = new EconomySimulation(21, SmallGalaxy());
            economy.AdvanceTo(3600);
            string saved = economy.Capture();

            Assert.IsFalse(new EconomySimulation(22, SmallGalaxy()).Restore(saved));
            Assert.IsFalse(new EconomySimulation(21, SmallGalaxy()).Restore(saved.Substring(0, saved.Length / 2)));
            Assert.IsFalse(new EconomySimulation(21, SmallGalaxy()).Restore(""));
            Assert.IsFalse(new EconomySimulation(21, SmallGalaxy()).Restore(saved + "7"));
        }

        [Test]
        public void AProducerSellsItsRealSpareStockAndATradeMovesIt()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            EconomyColony producer = null;
            int good = 0;
            foreach (var colony in economy.Colonies)
            {
                if (!EconomySimulation.Produces(colony.Industry))
                    continue;
                good = (int)EconomySimulation.Product(colony.Industry);
                if (economy.Quote(colony, good).Quantity >= 50)
                {
                    producer = colony;
                    break;
                }
            }
            Assert.IsNotNull(producer);

            var quote = economy.Quote(producer, good);
            Assert.IsTrue(quote.StationSells);
            Assert.AreEqual(EconomySimulation.MarketRole.Producer, quote.Role);
            Assert.AreEqual((int)System.Math.Floor(producer.OutputStock - .5 * economy.FullOutput(producer)), quote.Quantity);

            double before = producer.OutputStock;
            double first = economy.Factor(producer, good, quote.Role, 0);
            double middle = economy.Factor(producer, good, quote.Role, quote.Quantity / 2.0);
            double last = economy.Factor(producer, good, quote.Role, quote.Quantity);
            Assert.Less(first, middle);
            Assert.LessOrEqual(middle, last);

            int half = quote.Quantity / 2;
            economy.ApplyTrade(producer, good, quote.Role, half);
            Assert.AreEqual(before - half, producer.OutputStock, 1e-9);
            Assert.Greater(economy.Factor(producer, good, quote.Role, 0), first);

            // Buying all that is offered leaves the half-cycle reserve and no order.
            economy.ApplyTrade(producer, good, quote.Role, economy.Quote(producer, good).Quantity);
            Assert.IsFalse(economy.Quote(producer, good).StationSells);
            Assert.GreaterOrEqual(producer.OutputStock, .5 * economy.FullOutput(producer) - 1e-9);
        }

        [Test]
        public void AnIndustryBuysOnlyWhatItNeedsAndPaysLessAsItFills()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            EconomyColony buyer = null;
            int good = 0;
            foreach (var colony in economy.Colonies)
                for (int g = 0; g < EconomySimulation.Goods && buyer == null; g++)
                {
                    var quote = economy.Quote(colony, g);
                    if (!quote.StationSells && quote.Role == EconomySimulation.MarketRole.Industry && quote.Quantity >= 20)
                    {
                        buyer = colony;
                        good = g;
                    }
                }
            Assert.IsNotNull(buyer);

            var order = economy.Quote(buyer, good);
            double stock = buyer.InputStock[good];
            double first = economy.Factor(buyer, good, order.Role, 0);
            economy.ApplyTrade(buyer, good, order.Role, order.Quantity);
            Assert.AreEqual(stock + order.Quantity, buyer.InputStock[good], 1e-9);
            Assert.Less(economy.Factor(buyer, good, order.Role, 0), first);
            Assert.AreEqual(0, economy.Quote(buyer, good).Quantity, "It buys no more once at its limit.");
        }

        [Test]
        public void PricesStayWithinTheProposedRangeAndStateStaysNonNegative()
        {
            var economy = new EconomySimulation(6, SmallGalaxy());
            for (int hours = 6; hours <= 48; hours += 6)
            {
                economy.AdvanceTo(hours * 3600);
                foreach (var colony in economy.Colonies)
                    for (int g = 0; g < EconomySimulation.Goods; g++)
                    {
                        var quote = economy.Quote(colony, g);
                        if (quote.Quantity <= 0)
                            continue;
                        Assert.GreaterOrEqual(quote.Quantity, EconomySimulation.MinimumOrder);
                        double factor = economy.Factor(colony, g, quote.Role, quote.Quantity / 2.0);
                        Assert.GreaterOrEqual(factor, .6);
                        Assert.LessOrEqual(factor, 1.8);
                    }
            }
        }

        [Test]
        public void UrgentNeedsAreRealBuyOrdersAndDeliveringEasesThem()
        {
            var economy = new EconomySimulation(5, SmallGalaxy());
            economy.AdvanceTo(24 * 3600);
            int found = 0;
            foreach (var colony in economy.Colonies)
                for (int g = 0; g < EconomySimulation.Goods; g++)
                {
                    var quote = economy.Quote(colony, g);
                    bool urgent = economy.Urgent(colony, g, quote, out string text);
                    if (quote.StationSells || quote.Quantity <= 0)
                    {
                        Assert.IsFalse(urgent, "A station that sells or has no order has no urgent need.");
                        continue;
                    }
                    if (!urgent)
                        continue;
                    found++;
                    Assert.IsNotEmpty(text);
                    if (quote.Role == EconomySimulation.MarketRole.Shortage)
                        Assert.LessOrEqual(colony.Balance[g], -.75);
                    if (quote.Role == EconomySimulation.MarketRole.Industry)
                        Assert.Less(colony.InputStock[g], 4 * economy.FullNeed(colony, g) + 1e-9);

                    // Handing over the whole order removes it.
                    economy.Deposit(colony, g, quote.Quantity);
                    Assert.IsFalse(economy.Urgent(colony, g, economy.Quote(colony, g), out _));
                    return;
                }
            Assert.Greater(found, 0, "Some station should need something.");
        }

        [Test]
        public void JobsMayClaimAtMostHalfOfANeedAndDeliveringTurnsTheClaimIntoStock()
        {
            var economy = new EconomySimulation(5, SmallGalaxy());
            economy.AdvanceTo(24 * 3600);
            foreach (var colony in economy.Colonies)
                for (int g = 0; g < EconomySimulation.Goods; g++)
                {
                    var quote = economy.Quote(colony, g);
                    if (!economy.Urgent(colony, g, quote, out _))
                        continue;
                    int purpose = EconomySimulation.PurposeOf(quote.Role);
                    int open = economy.Claimable(colony, g, purpose);
                    Assert.LessOrEqual(open, quote.Quantity * EconomySimulation.ClaimShare + 1e-9);

                    economy.Claim(colony, g, purpose, open);
                    Assert.AreEqual(0, economy.Claimable(colony, g, purpose), "Nothing more may be claimed.");
                    economy.Release(colony, g, purpose, open);
                    Assert.AreEqual(open, economy.Claimable(colony, g, purpose), "A released claim is open again.");

                    // Delivering gives the goods to the buyer and ends the claim.
                    economy.Claim(colony, g, purpose, open);
                    var before = economy.Quote(colony, g).Quantity;
                    economy.Deliver(colony, g, purpose, open);
                    Assert.LessOrEqual(economy.Quote(colony, g).Quantity, before);
                    return;
                }
            Assert.Fail("Some station should need something.");
        }

        [Test]
        public void ChartersFormFromRepeatedFullLoadsAndAreKeptInASavedEconomy()
        {
            var economy = new EconomySimulation(8, SmallGalaxy());
            economy.AdvanceTo(60 * 3600);
            var charters = economy.Charters();
            foreach (var charter in charters)
            {
                Assert.GreaterOrEqual(charter.Loads, EconomySimulation.CharterLoads);
                Assert.GreaterOrEqual(charter.LastLoad, 500);
            }

            var restored = new EconomySimulation(8, SmallGalaxy());
            Assert.IsTrue(restored.Restore(economy.Capture()));
            var again = restored.Charters();
            Assert.AreEqual(charters.Count, again.Count);
            for (int i = 0; i < charters.Count; i++)
            {
                Assert.AreEqual(charters[i].From, again[i].From);
                Assert.AreEqual(charters[i].To, again[i].To);
                Assert.AreEqual(charters[i].Good, again[i].Good);
            }
        }

        [Test]
        public void ATradeIsKeptInASavedEconomyAndProcurementGoodsJoinTheStock()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            economy.AdvanceTo(6 * 3600);
            int index = 0;
            while (economy.Colonies[index].Industry != EconomyIndustry.Manufacturing)
                index++;
            var colony = economy.Colonies[index];
            int raw = (int)EconomyGood.RawMaterials;
            double stock = colony.InputStock[raw];
            long revision = economy.Revision;
            economy.Deposit(colony, raw, 100);
            Assert.AreEqual(stock + 100, colony.InputStock[raw], 1e-9);
            Assert.Greater(economy.Revision, revision);

            var restored = new EconomySimulation(4, SmallGalaxy());
            Assert.IsTrue(restored.Restore(economy.Capture()));
            Assert.AreEqual(stock + 100, restored.Colonies[index].InputStock[raw], 1e-9);
        }

        [Test]
        public void ALostFleetIsRebuiltAndShipsLostWithCargoLoseTheCargo()
        {
            var economy = new EconomySimulation(8, SmallGalaxy());
            economy.AdvanceTo(24 * 3600);
            int before = Ships(economy, EconomyCarrier.Freighter) + Ships(economy, EconomyCarrier.Transport) + Ships(economy, EconomyCarrier.Merchant);
            long lostBefore = economy.ShipsLost[0] + economy.ShipsLost[1] + economy.ShipsLost[2];

            economy.DestroyFleet(.5);
            int after = Ships(economy, EconomyCarrier.Freighter) + Ships(economy, EconomyCarrier.Transport) + Ships(economy, EconomyCarrier.Merchant);
            Assert.Less(after, before * .6);
            Assert.Greater(economy.ShipsLost[0] + economy.ShipsLost[1] + economy.ShipsLost[2], lostBefore);

            economy.AdvanceTo(48 * 3600);
            for (int t = 0; t < 3; t++)
                Assert.GreaterOrEqual(economy.FleetCount((EconomyCarrier)t), .6 * economy.FleetTarget[t], "Fleet type " + t + " should recover.");
        }

        [Test]
        public void EverySailingGoesOutLoadedAndComesHomeEmpty()
        {
            var economy = new EconomySimulation(8, SmallGalaxy());
            economy.AdvanceTo(6 * 3600);
            var runs = economy.Runs();
            var ids = new HashSet<int>();
            int loaded = 0;
            foreach (var run in runs)
            {
                Assert.IsTrue(ids.Add(run.Id), "Each sailing has its own number.");
                Assert.Less(run.DepartAt, run.ArriveAt);
                Assert.Greater(run.CarrierId, 0);
                if (!run.Loaded) continue;
                loaded++;
                var home = runs.Find(r => !r.Loaded && r.Id == run.Id + 1);
                Assert.AreEqual(run.CarrierId, home.CarrierId);
                Assert.AreEqual(run.To, home.From);
                Assert.AreEqual(run.From, home.To);
                Assert.Greater(home.DepartAt, run.ArriveAt);
                Assert.AreEqual(run.ArriveAt - run.DepartAt, home.ArriveAt - home.DepartAt, 1e-6);
            }
            Assert.AreEqual(economy.ShipsInFlight, loaded);
            Assert.Greater(loaded, 0);
            foreach (var run in runs)
            {
                var goods = economy.CargoOf(run.Id);
                Assert.AreEqual(run.Loaded, goods != null);
                if (run.Military) Assert.AreEqual(EconomyIndustry.UniCom, economy.Colonies[run.Loaded ? run.To : run.From].Industry);
            }

            var restored = new EconomySimulation(8, SmallGalaxy());
            Assert.IsTrue(restored.Restore(economy.Capture()));
            CollectionAssert.AreEqual(runs, restored.Runs());

            // A lost ship takes its sailings with it, loaded or empty.
            economy.DestroyFleet(1);
            Assert.AreEqual(0, economy.Runs().Count);
        }

        [Test]
        public void ARobbedCarrierLosesOnlyItsCargoAndADestroyedOneIsGone()
        {
            var economy = new EconomySimulation(8, SmallGalaxy());
            economy.AdvanceTo(6 * 3600);
            var run = economy.Runs().Find(r => r.Loaded);
            var goods = economy.CargoOf(run.Id);
            int good = System.Array.FindIndex(goods, amount => amount > 0);
            long ships = economy.FleetCount(run.Type), lost = economy.ShipsLost[(int)run.Type];

            // Robbed: the goods are gone, the ship and its sailing carry on.
            Assert.AreEqual(goods[good], economy.TakeCargo(run.Id, good, 1e9), 1e-9);
            Assert.AreEqual(0, economy.CargoOf(run.Id)[good], 1e-9);
            Assert.AreEqual(ships, economy.FleetCount(run.Type));
            Assert.IsNotNull(economy.CargoOf(run.Id));

            // Held up: it arrives later, and not before the time of the hold-up.
            double shift = economy.Delay(run.Id, 500, 6 * 3600);
            Assert.GreaterOrEqual(shift, 500 - 1e-9);
            var late = economy.Runs().Find(r => r.Id == run.Id);
            Assert.AreEqual(run.ArriveAt + shift, late.ArriveAt, 1e-6);

            // Destroyed: the carrier and its sailings are gone.
            Assert.IsTrue(economy.LoseSailing(run.Id));
            Assert.AreEqual(ships - 1, economy.FleetCount(run.Type));
            Assert.AreEqual(lost + 1, economy.ShipsLost[(int)run.Type]);
            Assert.IsFalse(economy.Runs().Exists(r => r.CarrierId == run.CarrierId));
            Assert.IsFalse(economy.LoseSailing(run.Id));
        }

        [Test]
        public void CarriersAreRobbedMoreOftenThanTheyAreLost()
        {
            var economy = new EconomySimulation(8, SmallGalaxy());
            economy.AdvanceTo(200 * 3600);
            long robbed = economy.Hijacked[0] + economy.Hijacked[1] + economy.Hijacked[2];
            long lost = economy.ShipsLost[0] + economy.ShipsLost[1] + economy.ShipsLost[2];
            Assert.Greater(robbed, lost);

            var restored = new EconomySimulation(8, SmallGalaxy());
            Assert.IsTrue(restored.Restore(economy.Capture()));
            CollectionAssert.AreEqual(economy.Hijacked, restored.Hijacked);
        }
    }
}
