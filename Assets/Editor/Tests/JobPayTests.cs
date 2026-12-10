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
            // The stock of the issuing station, and the need the destination lets a job claim.
            public int Spare = 1000;
            public int Claimable = 1000;
            public int Taken, Claimed, Released, Delivered;
            public int SpareStock(MissionSite station, Commodity commodity) => Spare;
            public bool TakeGoods(MissionSite station, Commodity commodity, int units)
            {
                if (units > Spare) return false;
                Spare -= units;
                Taken += units;
                return true;
            }
            public int ClaimableNeed(MissionSite station, Commodity commodity, int purpose) => Claimable;
            public void ClaimNeed(MissionSite station, Commodity commodity, int units, int purpose)
            {
                Claimable -= units;
                Claimed += units;
            }
            public void ReleaseNeed(MissionSite station, Commodity commodity, int units, int purpose)
            {
                Claimable += units;
                Claimed -= units;
                Released += units;
            }
            public void DeliverGoods(MissionSite station, Commodity commodity, int units, int purpose)
            {
                Claimed -= units;
                Delivered += units;
            }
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

            var lanes = new List<FreightLane>();
            foreach (var destination in destinations)
                lanes.Add(new FreightLane { Destination = destination, Commodity = Commodity.Fuel, Purpose = 1, Claimable = 100000 });
            var spare = new Dictionary<Commodity, int> { { Commodity.Fuel, 100000 } };

            var offers = FreightRules.CreateOffers(Origin, lanes, spare, 5f, 3, 20, "board", new System.Random(7));

            Assert.AreEqual(20, offers.Count);
            foreach (FreightMission offer in offers)
            {
                Assert.AreEqual(Target.Body, offer.Destination.Body);
                Assert.AreEqual(offer.PayBreakdown.Total, offer.Payout);
                Assert.That(offer.Volume, Is.InRange(20, 550));
                Assert.AreEqual(0, offer.Volume % 5);
                Assert.AreEqual(Commodity.Fuel, offer.Goods);
            }
        }

        [Test]
        public void DeliveryOffersNeverTakeMoreThanTheStockOrTheNeedAllows()
        {
            var lanes = new List<FreightLane>
            {
                new FreightLane { Destination = new FreightDestination(Target, 300, 600000, Dangerous), Commodity = Commodity.Fuel, Purpose = 0, Claimable = 70 },
                new FreightLane { Destination = new FreightDestination(Target, 300, 600000, Dangerous), Commodity = Commodity.Provisions, Purpose = 1, Claimable = 5000 }
            };
            for (int seed = 0; seed < 30; seed++)
            {
                var spare = new Dictionary<Commodity, int> { { Commodity.Fuel, 500 }, { Commodity.Provisions, 90 } };
                var offers = FreightRules.CreateOffers(Origin, lanes, spare, 5f, 3, 10, "b", new System.Random(seed));
                int fuel = 0, food = 0;
                foreach (FreightMission offer in offers)
                {
                    Assert.GreaterOrEqual(offer.Volume, 20);
                    if (offer.Goods == Commodity.Fuel) fuel += offer.Volume; else food += offer.Volume;
                }
                Assert.LessOrEqual(fuel, 70, "The destination's need limits Fuel.");
                Assert.LessOrEqual(food, 90, "The origin's stock limits Provisions.");
            }
            // Nothing is offered when the origin has none to spare.
            var none = FreightRules.CreateOffers(Origin, lanes, new Dictionary<Commodity, int>(), 5f, 3, 10, "b", new System.Random(1));
            Assert.AreEqual(0, none.Count);
        }

        private static FreightMission RealDelivery(string id)
        {
            var job = new FreightMission(100, 300)
            {
                Id = id, Issuer = Origin, Destination = Target, TimeLimit = 600, Payout = 2800,
                Goods = Commodity.Fuel, Purpose = 1
            };
            job.RequireGoods();
            return job;
        }

        [Test]
        public void ARealDeliveryTakesTheGoodsAndClaimsTheNeedThenDeliversThemIntoStock()
        {
            var player = new FakePlayer();
            var log = new MissionLog();
            var job = RealDelivery("real");
            Assert.IsTrue(log.Accept(job, player));
            Assert.AreEqual(100, player.Taken, "The goods leave the issuer's stock on accepting.");
            Assert.AreEqual(100, player.Claimed);

            Assert.IsTrue(log.TurnIn(job, player, Target));
            Assert.AreEqual(100, player.Delivered);
            Assert.AreEqual(0, player.Claimed);
            Assert.AreEqual(0, player.Released);
        }

        [Test]
        public void ARealDeliveryNeedsTheStockAndTheOpenNeedAndGivesTheNeedBackIfItFails()
        {
            var log = new MissionLog();
            Assert.IsFalse(log.CanAccept(RealDelivery("a"), new FakePlayer { Spare = 99 }), "Not enough stock.");
            Assert.IsFalse(log.CanAccept(RealDelivery("b"), new FakePlayer { Claimable = 99 }), "Not enough open need.");

            var player = new FakePlayer();
            var job = RealDelivery("c");
            Assert.IsTrue(log.Accept(job, player));
            player.Clock = job.Deadline;
            log.Update(player);
            Assert.AreEqual(MissionStatus.Failed, job.Status);
            Assert.AreEqual(100, player.Released, "The claim is given back; the goods are not.");
            Assert.AreEqual(0, player.Claimed);
            Assert.AreEqual(900, player.Spare);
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
        public void ProcurementTakesTheGoodsAndPaysTheStationPricePlusTenPercent()
        {
            long unit = ProcurementRules.UnitPay(21, ProcurementRules.Premium);
            Assert.AreEqual(23, unit, "21 x 1.10");
            var player = new FakePlayer();
            var log = new MissionLog();
            var job = new ProcurementMission(Target, Commodity.Fuel, 40) { Id = "goods", TimeLimit = 600, Payout = ProcurementRules.Payout(unit, 40) };
            Assert.IsTrue(log.Accept(job, player));

            player.Deliverable = 39;
            Assert.IsFalse(log.TurnIn(job, player, Target));
            player.Deliverable = 50;
            Assert.IsTrue(log.TurnIn(job, player, Target));

            Assert.AreEqual(10, player.Deliverable);
            CollectionAssert.AreEqual(new[] { unit * 40 }, player.Payments);
            Assert.AreEqual(EarningsKind.Procurement, player.LastPayKind);
        }

        [Test]
        public void AProcurementJobPaysMoreThanSellingTheSameLoadToThatStation()
        {
            // 5 credits is the lowest buying price a station can post (Raw Materials).
            for (long price = 5; price <= 1000; price++)
                Assert.Greater(ProcurementRules.Payout(ProcurementRules.UnitPay(price, ProcurementRules.Premium), 100), price * 100, "price " + price);
        }

        private static ProcurementNeed Need(Commodity commodity, int quantity) =>
            new ProcurementNeed { Commodity = commodity, Quantity = quantity, Purpose = 1, Text = "short 2.0 cycles" };

        [Test]
        public void ProcurementOffersAskOnlyForRealNeedsAndNeverMoreThanAJobMayClaim()
        {
            var needs = new List<ProcurementNeed> { Need(Commodity.Provisions, 36), Need(Commodity.Fuel, 25) };
            for (int seed = 0; seed < 40; seed++)
            {
                var offers = ProcurementRules.CreateOffers(Target, needs, (c, v) => 20, 0f, 3, 2, "b", new System.Random(seed));
                Assert.LessOrEqual(offers.Count, 2);
                foreach (var offer in offers)
                {
                    Assert.IsTrue(offer.Commodity == Commodity.Provisions || offer.Commodity == Commodity.Fuel);
                    Assert.LessOrEqual(offer.Volume, offer.Commodity == Commodity.Provisions ? 36 : 25);
                    Assert.GreaterOrEqual(offer.Volume, ProcurementRules.LeastVolume);
                    Assert.AreEqual(ProcurementRules.UnitPay(20, ProcurementRules.Premium) * offer.Volume, offer.Payout);
                    Assert.AreEqual(1, offer.Purpose);
                }
                if (offers.Count == 2)
                    Assert.AreNotEqual(offers[0].Commodity, offers[1].Commodity, "Two offers never ask for the same good.");
            }
            Assert.AreEqual(0, ProcurementRules.CreateOffers(Target, new List<ProcurementNeed>(), (c, v) => 20, 0f, 3, 2, "b", new System.Random(1)).Count);
        }

        [Test]
        public void AProcurementJobClaimsTheNeedWhenAcceptedAndReleasesItWhenItFails()
        {
            var log = new MissionLog();
            var player = new FakePlayer { Claimable = 59 };
            var job = new ProcurementMission(Target, Commodity.Fuel, 60) { Id = "p", TimeLimit = 600, Payout = 900, Purpose = 1 };
            job.RequireOpenNeed();
            Assert.IsFalse(log.CanAccept(job, player), "Only 59 m³ of the need is open.");
            player.Claimable = 60;
            Assert.IsTrue(log.Accept(job, player));
            Assert.AreEqual(60, player.Claimed);

            player.Clock = job.Deadline;
            log.Update(player);
            Assert.AreEqual(60, player.Released);
            Assert.AreEqual(0, player.Claimed);

            // The goods are bought after accepting, as the job requires none aboard when it is taken.
            var other = new FakePlayer();
            var done = new ProcurementMission(Target, Commodity.Fuel, 60) { Id = "q", TimeLimit = 600, Payout = 900, Purpose = 1 };
            Assert.IsTrue(log.Accept(done, other));
            other.Deliverable = 60;
            Assert.IsTrue(log.TurnIn(done, other, Target));
            Assert.AreEqual(60, other.Delivered);
            Assert.AreEqual(0, other.Claimed);
        }
    }
}
