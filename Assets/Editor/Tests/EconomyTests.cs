using System.Collections.Generic;
using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // The living economy's production and use.
    public sealed class EconomyTests
    {
        private static List<EconomyColony> SmallGalaxy()
        {
            var colonies = new List<EconomyColony>();
            for (int type = 0; type <= (int)EconomyIndustry.Shipyard; type++)
                for (int level = 1; level <= 5; level++)
                    colonies.Add(new EconomyColony { Name = type + "-" + level, Level = level, PlanetClass = "OMLKHD"[level], Industry = (EconomyIndustry)type });
            return colonies;
        }

        [Test]
        public void TheSameGalaxyAndTimeGiveTheSameEconomy()
        {
            var once = new EconomySimulation(12, SmallGalaxy());
            var inSteps = new EconomySimulation(12, SmallGalaxy());
            once.AdvanceTo(36000);
            for (int second = 0; second <= 36000; second += 250)
                inSteps.AdvanceTo(second);

            Assert.AreEqual(60, inSteps.Cycles);
            for (int i = 0; i < once.Colonies.Count; i++)
            {
                CollectionAssert.AreEqual(once.Colonies[i].Balance, inSteps.Colonies[i].Balance);
                Assert.AreEqual(once.Colonies[i].OutputStock, inSteps.Colonies[i].OutputStock);
            }
        }

        [Test]
        public void WithNothingCarriedIndustriesStopWithoutGoingNegative()
        {
            var economy = new EconomySimulation(5, SmallGalaxy());
            economy.AdvanceTo(36000);

            foreach (var colony in economy.Colonies)
            {
                if (colony.Industry == EconomyIndustry.None)
                    continue;
                Assert.Less(colony.Operating, .01);
                foreach (double stock in colony.InputStock)
                    Assert.GreaterOrEqual(stock, 0);
            }
        }
    }
}
