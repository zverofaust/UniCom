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
                for (int g = 0; g < EconomySimulation.Goods; g++)
                    Assert.AreEqual(a.Quote(a.Colonies[i], g), b.Quote(b.Colonies[i], g));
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

        // The first posted order of one side, of at least this many units.
        private static EconomyColony Posted(EconomySimulation economy, bool sells, int least, out int good)
        {
            foreach (var colony in economy.Colonies)
                for (good = 0; good < EconomySimulation.Goods; good++)
                {
                    var quote = economy.Quote(colony, good);
                    if (quote.StationSells == sells && quote.Quantity >= least)
                        return colony;
                }
            Assert.Fail("No station has such an order.");
            good = 0;
            return null;
        }

        [Test]
        public void TradingOnlyLowersTheOrderUntilTheNextMarketTick()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            var seller = Posted(economy, true, 50, out int good);
            var before = economy.Quote(seller, good);

            economy.Trade(seller, good, 20);
            var after = economy.Quote(seller, good);
            Assert.AreEqual(before.Quantity - 20, after.Quantity);
            Assert.AreEqual(before.Level, after.Level, "The price holds until the tick.");

            economy.Trade(seller, good, after.Quantity);
            Assert.AreEqual(0, economy.Quote(seller, good).Quantity, "A used-up order is gone, not turned round.");
        }

        [Test]
        public void ADeliveryJoinsTheStockAndShrinksTheBuyOrder()
        {
            var economy = new EconomySimulation(5, SmallGalaxy());
            // Every station starts well stocked.
            economy.AdvanceTo(24 * 3600);
            var buyer = Posted(economy, false, 50, out int good);
            var before = economy.Quote(buyer, good);
            economy.Deposit(buyer, good, 30);
            Assert.AreEqual(before.Quantity - 30, economy.Quote(buyer, good).Quantity);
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
                        Assert.GreaterOrEqual(quote.Quantity, !quote.StationSells && EconomySimulation.OnlyUses(colony, g)
                            ? EconomySimulation.MinimumUserBuy : EconomySimulation.MinimumOrder);
                        Assert.GreaterOrEqual(quote.Level, quote.StationSells ? .6 : .54);
                        Assert.LessOrEqual(quote.Level, quote.StationSells ? 1.8 : 1.62);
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

        // Hubs that also have an industry, as Unity Stardock does.
        private static EconomySimulation TradingGalaxy()
        {
            var colonies = SmallGalaxy();
            foreach (var colony in colonies)
                if (colony.Level == 2 || colony.Level == 5)
                    colony.IsHub = true;
            return new EconomySimulation(4, colonies);
        }

        // Takes or brings the whole of every order of one side, then lets the market tick again
        // and again with nothing else happening: no station may turn round and offer the reverse.
        private static void FillEveryOrder(bool sells)
        {
            // Every station starts well stocked, so there is nothing to buy at the very start.
            for (int hours = 12; hours <= 48; hours += 12)
            {
                var economy = TradingGalaxy();
                economy.AdvanceTo(hours * 3600);
                var traded = new List<(EconomyColony colony, int good)>();
                foreach (var colony in economy.Colonies)
                    for (int g = 0; g < EconomySimulation.Goods; g++)
                    {
                        var quote = economy.Quote(colony, g);
                        if (quote.Quantity <= 0 || quote.StationSells != sells)
                            continue;
                        economy.Trade(colony, g, quote.Quantity);
                        traded.Add((colony, g));
                    }
                Assert.Greater(traded.Count, 0);
                for (int tick = 0; tick < 20; tick++)
                {
                    economy.PostMarket();
                    foreach (var (colony, good) in traded)
                    {
                        var quote = economy.Quote(colony, good);
                        Assert.IsFalse(quote.Quantity > 0 && quote.StationSells != sells,
                            colony.Name + " " + (EconomyGood)good + " turned round after the player's trade.");
                    }
                }
            }
        }

        [Test]
        public void BuyingAStationOutNeverMakesItWantTheGoodsBack() => FillEveryOrder(true);

        [Test]
        public void FillingAStationsOrderNeverMakesItSellTheGoodsBack() => FillEveryOrder(false);

        [Test]
        public void AStationThatOnlyUsesAGoodAsksForItSoonerThanAHub()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            var colonies = new List<EconomyColony>(economy.Colonies);
            var user = colonies.Find(c => c.Industry == EconomyIndustry.None && !c.IsHub && c.Level == 5);
            var hub = colonies.Find(c => c.IsHub);
            int provisions = (int)EconomyGood.Provisions;
            // Both hold three quarters of what they would like. A Hub starts with 80% of its target.
            user.Balance[provisions] = -.5;
            hub.Balance[provisions] = -.5;
            hub.HubStock[provisions] *= .75 / .8;
            // Long enough for a station that was selling to be allowed to buy.
            for (int tick = 0; tick < 7; tick++)
                economy.PostMarket();

            var quote = economy.Quote(user, provisions);
            Assert.IsFalse(quote.StationSells);
            Assert.Greater(quote.Quantity, 0);
            var atHub = economy.Quote(hub, provisions);
            Assert.IsFalse(atHub.Quantity > 0 && !atHub.StationSells, "A Hub does not ask yet.");
        }

        [Test]
        public void AStationWaitsAnHourBeforeChangingFromSellingToBuying()
        {
            var economy = new EconomySimulation(4, SmallGalaxy());
            var seller = Posted(economy, true, 50, out int good);

            // Its stock is gone at once, as if used up.
            seller.OutputStock = 0;
            seller.InputStock[good] = 0;
            seller.HubStock[good] = 0;
            seller.Balance[good] = -3;
            for (int tick = 1; tick <= 6; tick++)
            {
                economy.PostMarket();
                Assert.AreEqual(0, economy.Quote(seller, good).Quantity, "Tick " + tick);
            }
            economy.PostMarket();
            var quote = economy.Quote(seller, good);
            Assert.Greater(quote.Quantity, 0);
            Assert.IsFalse(quote.StationSells);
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
        public void RaidersPickExposedSailingsWithoutRaisingTheNumberHit()
        {
            var even = new EconomySimulation(8, SmallGalaxy());
            var aimed = new EconomySimulation(8, SmallGalaxy());
            double all = 0, exposed = 0;
            aimed.Exposure = (from, to) => to < 15 ? 20 : 1;
            aimed.Looted = (from, to, volume) =>
            {
                all += volume;
                if (to < 15)
                    exposed += volume;
            };
            even.AdvanceTo(200 * 3600);
            aimed.AdvanceTo(200 * 3600);

            Assert.Greater(exposed, .5 * all);
            long Hit(EconomySimulation e) => e.Hijacked[0] + e.Hijacked[1] + e.Hijacked[2];
            Assert.AreEqual(Hit(even), Hit(aimed), .1 * Hit(even));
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
