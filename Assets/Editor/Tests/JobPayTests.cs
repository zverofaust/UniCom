using System.Collections.Generic;
using NUnit.Framework;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype.Tests
{
    // Job pay and the rules for being paid: Design/Missions.md.
    // The expected figures are the current provisional tuning, so retuning means updating them here.
    public sealed class JobPayTests
    {
        private const int Safest = 10;
        private const int Dangerous = 2;

        // Stands in for the player's ship and wallet.
        private sealed class FakePlayer : IMissionPlayer
        {
            public double Clock { get; set; }
            public int FreeCargoSpace { get; set; } = 500;
            public int CargoCapacity { get; set; } = 500;
            public readonly ShipmentHold Hold = new ShipmentHold();
            public readonly List<long> Payments = new List<long>();
            public EarningsKind LastPayKind;
            public int Deliverable;
            public bool HasShipment(string id) => Hold.Has(id);
            public void LoadShipment(Shipment shipment) => Hold.Load(shipment);
            public void UnloadShipment(string id) => Hold.Remove(id);
            public bool HasModule(string id) => false;
            public int CargoHeld(Commodity commodity) => Deliverable;
            public int DeliverableCargo(Commodity commodity) => Deliverable;
            public bool TakeCargo(Commodity commodity, int quantity)
            {
                if (quantity > Deliverable) return false;
                Deliverable -= quantity;
                return true;
            }
            public bool StationSells(MissionSite station, Commodity commodity) => false;
            public void Pay(long amount, string payer, EarningsKind kind)
            {
                Payments.Add(amount);
                LastPayKind = kind;
            }
            public void Transmit(string speaker, string message) { }
            public void Report(string message, bool warning) { }
        }

        private static readonly MissionSite Origin = new MissionSite(1, "Origin Station");
        private static readonly MissionSite Target = new MissionSite(2, "Target Station");

        private static FreightMission Offer()
        {
            return new FreightMission(100, 300)
            {
                Id = "job",
                Issuer = Origin,
                Destination = Target,
                TimeLimit = 600,
                Payout = 2800
            };
        }

        [Test]
        public void ShortSafeJobPaysOnlyTheRatePerCubicMetre()
        {
            FreightPay pay = FreightRules.Pay(100, 280, 250000, Safest, false);

            Assert.AreEqual(2800, pay.Base);
            Assert.AreEqual(0, pay.Travel);
            Assert.AreEqual(0, pay.Hazard);
            Assert.AreEqual(0, pay.Express);
            Assert.AreEqual(2800, pay.Total);
        }

        [Test]
        public void OnlyDistanceBeyondTheFreeAllowancePaysTravel()
        {
            FreightPay pay = FreightRules.Pay(100, 280, 750000, Safest, false);

            Assert.AreEqual(500000, pay.PaidDistance);
            Assert.AreEqual(1000, pay.Travel);
            Assert.IsFalse(pay.TravelCapped);
        }

        [Test]
        public void TravelPayStopsAtTheCap()
        {
            FreightPay pay = FreightRules.Pay(100, 280, 5000000, Safest, false);

            Assert.AreEqual(2000, pay.Travel);
            Assert.IsTrue(pay.TravelCapped);
        }

        [Test]
        public void HazardPercentagesFallFromTheMostToTheLeastDangerousSystem()
        {
            int[] percent = { 25, 22, 19, 16, 13, 9, 6, 3, 0 };
            for (int authority = 2; authority <= 10; authority++)
                Assert.AreEqual(percent[authority - 2] / 100.0, FreightRules.HazardFraction(authority), 1e-9, "Authority " + authority);
            Assert.AreEqual(.25, FreightRules.HazardFraction(0), 1e-9);
        }

        [Test]
        public void ExpressIsAShareOfBaseTravelAndHazardTogether()
        {
            FreightPay pay = FreightRules.Pay(100, 280, 750000, Dangerous, true);

            Assert.AreEqual(950, pay.Hazard);
            Assert.AreEqual(475, pay.Express);
            Assert.AreEqual(5225, pay.Total);
        }

        [Test]
        public void TheTimeLimitIsTheTripPlusAnAllowance()
        {
            Assert.IsTrue(FreightRules.TryTimeLimit(100, out double shortTrip));
            Assert.AreEqual(280, shortTrip);
            Assert.IsTrue(FreightRules.TryTimeLimit(1000, out double longTrip));
            Assert.AreEqual(1500, longTrip);
            Assert.IsFalse(FreightRules.TryTimeLimit(100000, out _));
        }

        [Test]
        public void OffersCarryThePayTheyShowAndNeverPointAtTheirOwnStation()
        {
            var destinations = new List<FreightDestination>
            {
                new FreightDestination(Origin, 100, 0, Safest),
                new FreightDestination(Target, 300, 600000, Dangerous)
            };

            var offers = FreightRules.CreateOffers(Origin, destinations, 5f, 3, 20, "board", new System.Random(7));

            Assert.AreEqual(20, offers.Count);
            foreach (FreightMission offer in offers)
            {
                Assert.AreEqual(Target.Body, offer.Destination.Body);
                Assert.AreEqual(offer.PayBreakdown.Total, offer.Payout);
                Assert.That(offer.Volume, Is.InRange(20, 550));
                Assert.AreEqual(0, offer.Volume % 5);
            }
        }

        [Test]
        public void AcceptingLoadsTheShipmentAndStartsTheDeadline()
        {
            var player = new FakePlayer { Clock = 100 };
            var log = new MissionLog();
            FreightMission job = Offer();

            Assert.IsTrue(log.Accept(job, player));

            Assert.AreEqual(100, player.Hold.Volume);
            Assert.AreEqual(700, job.Deadline);
            Assert.AreEqual(0, player.Payments.Count);
        }

        [Test]
        public void AJobCannotBeAcceptedWithoutRoomForIt()
        {
            var player = new FakePlayer { FreeCargoSpace = 99 };

            Assert.IsFalse(new MissionLog().Accept(Offer(), player));

            Assert.AreEqual(0, player.Hold.Volume);
        }

        [Test]
        public void DeliveringPaysExactlyOnce()
        {
            var player = new FakePlayer();
            var log = new MissionLog();
            FreightMission job = Offer();
            log.Accept(job, player);

            Assert.IsFalse(log.TurnIn(job, player, Origin));
            Assert.IsTrue(log.TurnIn(job, player, Target));
            Assert.IsFalse(log.TurnIn(job, player, Target));

            CollectionAssert.AreEqual(new long[] { 2800 }, player.Payments);
            Assert.AreEqual(EarningsKind.Freight, player.LastPayKind);
            Assert.AreEqual(0, player.Hold.Volume);
        }

        [Test]
        public void ALateOrMissingShipmentIsNotPaid()
        {
            var player = new FakePlayer();
            var log = new MissionLog();
            FreightMission lost = Offer();
            log.Accept(lost, player);
            player.Hold.Remove(lost.Id);

            Assert.IsFalse(log.TurnIn(lost, player, Target));
            player.Clock = lost.Deadline;
            log.Update(player);

            Assert.AreEqual(MissionStatus.Failed, lost.Status);
            Assert.AreEqual(0, player.Payments.Count);
        }

        [Test]
        public void ProcurementTakesTheGoodsAndPaysAboveTheBestStationPrice()
        {
            long unit = ProcurementRules.UnitPay(Commodity.Fuel);
            Assert.Greater(unit, CommodityMarket.BestBuyPrice(Commodity.Fuel));
            var player = new FakePlayer();
            var log = new MissionLog();
            var job = new ProcurementMission(Target, Commodity.Fuel, 40) { Id = "goods", TimeLimit = 600, Payout = ProcurementRules.Payout(Commodity.Fuel, 40) };
            Assert.IsTrue(log.Accept(job, player));

            player.Deliverable = 39;
            Assert.IsFalse(log.TurnIn(job, player, Target));
            player.Deliverable = 50;
            Assert.IsTrue(log.TurnIn(job, player, Target));

            Assert.AreEqual(10, player.Deliverable);
            CollectionAssert.AreEqual(new[] { unit * 40 }, player.Payments);
            Assert.AreEqual(EarningsKind.Procurement, player.LastPayKind);
        }
    }
}
