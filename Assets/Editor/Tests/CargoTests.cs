using NUnit.Framework;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;
using Hold = UniCom.Prototype.WorldTraffic.CargoManifest;

namespace UniCom.Prototype.Tests
{
    // The cargo hold: adding, removing, selling and the temporary mark on stolen goods.
    public sealed class CargoTests
    {
        // Two star systems and a clock time. The values only need to differ.
        private const int TakenSystem = 3;
        private const int OtherSystem = 8;
        private const double Now = 1000;

        // Ten units of Fuel bought honestly and six stolen in TakenSystem.
        private static Hold MixedHold()
        {
            var hold = new Hold();
            hold.Add(Commodity.Fuel, 10);
            hold.AddStolen(Commodity.Fuel, 6, TakenSystem, Now);
            return hold;
        }

        [Test]
        public void AddingGoodsRaisesThatCommodityAndTheTotal()
        {
            var hold = new Hold();
            hold.Add(Commodity.Fuel, 10);
            hold.Add(Commodity.Provisions, 4);

            Assert.AreEqual(10, hold.Quantity(Commodity.Fuel));
            Assert.AreEqual(4, hold.Quantity(Commodity.Provisions));
            Assert.AreEqual(14, hold.Total);
        }

        [Test]
        public void AddingANegativeAmountChangesNothing()
        {
            var hold = new Hold();
            hold.Add(Commodity.Fuel, 10);
            hold.Add(Commodity.Fuel, -3);

            Assert.AreEqual(10, hold.Quantity(Commodity.Fuel));
        }

        [Test]
        public void RemovingNeverTakesMoreThanIsHeld()
        {
            var hold = new Hold();
            hold.Add(Commodity.Fuel, 10);

            Assert.AreEqual(0, hold.Remove(Commodity.Fuel, -5));
            Assert.AreEqual(10, hold.Remove(Commodity.Fuel, 25));
            Assert.AreEqual(0, hold.Total);
        }

        [Test]
        public void StolenGoodsCannotBeSoldWhereTheyWereTaken()
        {
            Hold hold = MixedHold();

            Assert.AreEqual(10, hold.Saleable(Commodity.Fuel, TakenSystem, Now));
            Assert.AreEqual(10, hold.RemoveForSale(Commodity.Fuel, 16, TakenSystem, Now));
            Assert.AreEqual(6, hold.Quantity(Commodity.Fuel));
            Assert.AreEqual(6, hold.StolenIn(Commodity.Fuel, TakenSystem, Now));
        }

        [Test]
        public void StolenGoodsCanBeSoldInAnotherSystem()
        {
            Hold hold = MixedHold();

            Assert.AreEqual(16, hold.Saleable(Commodity.Fuel, OtherSystem, Now));
            Assert.AreEqual(16, hold.RemoveForSale(Commodity.Fuel, 16, OtherSystem, Now));
            Assert.AreEqual(0, hold.StolenIn(Commodity.Fuel, TakenSystem, Now));
        }

        [Test]
        public void HonestGoodsAreSoldBeforeStolenOnes()
        {
            Hold hold = MixedHold();

            hold.RemoveForSale(Commodity.Fuel, 12, OtherSystem, Now);

            Assert.AreEqual(4, hold.Quantity(Commodity.Fuel));
            Assert.AreEqual(4, hold.StolenIn(Commodity.Fuel, TakenSystem, Now));
        }

        [Test]
        public void TheStolenMarkEndsAfterFiveMinutes()
        {
            Hold hold = MixedHold();

            Assert.AreEqual(6, hold.StolenIn(TakenSystem, Now + 299));
            Assert.AreEqual(0, hold.StolenIn(TakenSystem, Now + 300));
            Assert.AreEqual(16, hold.Saleable(Commodity.Fuel, TakenSystem, Now + 300));
        }

        [Test]
        public void TheStolenMarkSurvivesSavingAndLoading()
        {
            SavedStolenLot[] saved = MixedHold().CaptureStolen(Now);
            var loaded = new Hold();
            loaded.Add(Commodity.Fuel, 16);
            loaded.RestoreStolen(saved);

            Assert.AreEqual(16, loaded.Quantity(Commodity.Fuel));
            Assert.AreEqual(10, loaded.Saleable(Commodity.Fuel, TakenSystem, Now));
        }

        [Test]
        public void ClearingEmptiesTheHoldAndForgetsStolenMarks()
        {
            Hold hold = MixedHold();

            hold.Clear();

            Assert.AreEqual(0, hold.Total);
            Assert.AreEqual(0, hold.StolenIn(TakenSystem, Now));
        }
    }
}
