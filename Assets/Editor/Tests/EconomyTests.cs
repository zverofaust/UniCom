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
    }
}
