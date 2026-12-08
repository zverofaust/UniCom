using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // The earnings tracker's sums.
    public sealed class EarningsTests
    {
        [Test]
        public void MoneyInAndOutIsKeptSeparatelyForEachSource()
        {
            var period = new EarningsPeriod();
            period.Record(EarningsKind.Trading, -300);
            period.Record(EarningsKind.Trading, 500);

            Assert.AreEqual(500, period.In[(int)EarningsKind.Trading]);
            Assert.AreEqual(300, period.Out[(int)EarningsKind.Trading]);
            Assert.AreEqual(200, period.Net(EarningsKind.Trading));
        }

        [Test]
        public void TotalsGroupEarningsSpendingAndLosses()
        {
            var period = new EarningsPeriod();
            period.Record(EarningsKind.Freight, 1000);
            period.Record(EarningsKind.Assistance, 50);
            period.Record(EarningsKind.Ships, -400);
            period.Record(EarningsKind.Bribes, -20);
            period.Record(EarningsKind.Taken, -5);
            period.Record(EarningsKind.Destroyed, -100);

            Assert.AreEqual(1050, period.Earned);
            Assert.AreEqual(-420, period.Spending);
            Assert.AreEqual(-105, period.Losses);
            Assert.AreEqual(525, period.Total);
        }

        [Test]
        public void VeryLargeAmountsStopAtTheLimitInsteadOfTurningNegative()
        {
            var period = new EarningsPeriod();
            period.Record(EarningsKind.Freight, long.MaxValue);
            period.Record(EarningsKind.Freight, 1);

            Assert.AreEqual(long.MaxValue, period.In[(int)EarningsKind.Freight]);
        }

        [Test]
        public void StartingANewMeasurementLeavesTheTotalAlone()
        {
            var ledger = new EarningsLedger();
            ledger.Record(EarningsKind.Freight, 100);
            ledger.Tick(60, true, false);

            ledger.Measurement.Clear();
            ledger.Record(EarningsKind.Freight, 7);
            ledger.Tick(30, false, false);

            Assert.AreEqual(107, ledger.Total.Earned);
            Assert.AreEqual(90, ledger.Total.Seconds);
            Assert.AreEqual(60, ledger.Total.TravelSeconds);
            Assert.AreEqual(7, ledger.Measurement.Earned);
            Assert.AreEqual(30, ledger.Measurement.Seconds);
            Assert.AreEqual(0, ledger.Measurement.TravelSeconds);
        }

        [Test]
        public void HourlyRatesUseTheTimePlayed()
        {
            var period = new EarningsPeriod();
            Assert.AreEqual(0, period.PerHour(1000));

            period.Seconds = 1800;

            Assert.AreEqual(2000, period.PerHour(1000));
        }

        [Test]
        public void UsingDeveloperToolsMarksBothSetsOfFigures()
        {
            var ledger = new EarningsLedger();

            ledger.MarkDevtools();

            Assert.IsTrue(ledger.Total.DevtoolsUsed);
            Assert.IsTrue(ledger.Measurement.DevtoolsUsed);
        }
    }
}
