using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace UniCom.Prototype.Tests
{
    // The save file and the records inside it: Design/Persistence.md.
    // These work in a throwaway folder and never touch a real pilot.
    public sealed class SaveTests
    {
        private string folder;

        [SetUp]
        public void MakeFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "UniComTests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        // Written and read the same way as the game does it.
        private LocalPilotStore Store() => new LocalPilotStore(folder,
            save => JsonUtility.ToJson(save, true),
            json => JsonUtility.FromJson<PilotSave>(json));

        private static PilotSave Pilot(long credits)
        {
            return new PilotSave
            {
                version = PilotSave.CurrentVersion,
                galaxySeed = 12345,
                starCount = 100,
                pilotName = "Tester",
                clock = 500.5,
                shipCredits = credits,
                bankCredits = 9000,
                payFromBank = true,
                standingHundredths = -125,
                shipState = new SavedShip
                {
                    shipId = "shuttle_cherub",
                    hull = 80,
                    shields = 20,
                    x = 1.5f,
                    z = -2.5f,
                    heading = 90,
                    dockedBody = -1,
                    cargo = new[] { new SavedCargo { commodity = "Fuel", quantity = 12, averageCost = "17.25" } }
                }
            };
        }

        private string FilePath(string name) => Path.Combine(folder, name);
        private int KeptCopies() => Directory.GetFiles(folder, "pilot.kept-*.json").Length;

        [Test]
        public void ASavedPilotLoadsWithTheSameValues()
        {
            Store().Save(Pilot(1234));

            PilotSave loaded = Store().Load();

            Assert.AreEqual(1234, loaded.shipCredits);
            Assert.AreEqual(9000, loaded.bankCredits);
            Assert.AreEqual(500.5, loaded.clock);
            Assert.IsTrue(loaded.payFromBank);
            Assert.AreEqual(-125, loaded.standingHundredths);
            Assert.AreEqual("shuttle_cherub", loaded.shipState.shipId);
            Assert.AreEqual(-2.5f, loaded.shipState.z);
            Assert.AreEqual(12, loaded.shipState.cargo[0].quantity);
            Assert.AreEqual("17.25", loaded.shipState.cargo[0].averageCost);
            Assert.AreEqual(SaveProblem.None, Store().FindProblem());
        }

        [Test]
        public void ADamagedSaveFallsBackToTheCopyBeforeIt()
        {
            LocalPilotStore store = Store();
            store.Save(Pilot(1));
            store.Save(Pilot(2));
            File.WriteAllText(FilePath("pilot.json"), "not a save");

            Assert.AreEqual(1, Store().Load().shipCredits);
            Assert.AreEqual(SaveProblem.Damaged, Store().FindProblem());
        }

        [Test]
        public void SavingOverADamagedFileKeepsACopyAndTheGoodBackup()
        {
            LocalPilotStore store = Store();
            store.Save(Pilot(1));
            store.Save(Pilot(2));
            File.WriteAllText(FilePath("pilot.json"), "not a save");

            Store().Save(Pilot(3));

            Assert.AreEqual(3, Store().Load().shipCredits);
            Assert.AreEqual(1, KeptCopies());
            StringAssert.Contains("\"shipCredits\": 1,", File.ReadAllText(FilePath("pilot.backup.json")));
        }

        [Test]
        public void ASaveFromANewerVersionIsReportedAndNotOpened()
        {
            Directory.CreateDirectory(folder);
            PilotSave newer = Pilot(1);
            newer.version = PilotSave.CurrentVersion + 1;
            File.WriteAllText(FilePath("pilot.json"), JsonUtility.ToJson(newer, true));

            Assert.IsNull(Store().Load());
            Assert.AreEqual(SaveProblem.NewerVersion, Store().FindProblem());
        }

        [Test]
        public void StartingANewPilotKeepsOneCopyOfTheOldOne()
        {
            Store().Save(Pilot(77));

            Store().ArchiveCurrent();

            Assert.IsNull(Store().Load());
            StringAssert.Contains("\"shipCredits\": 77,", File.ReadAllText(FilePath("pilot.previous.json")));
        }

        [Test]
        public void ImpossibleValuesMakeASaveUnusable()
        {
            Assert.IsTrue(Pilot(1).IsUsable());
            Assert.IsFalse(Pilot(-1).IsUsable());
            PilotSave nameless = Pilot(1);
            nameless.pilotName = "";
            Assert.IsFalse(nameless.IsUsable());
            PilotSave nowhere = Pilot(1);
            nowhere.shipState.x = float.NaN;
            Assert.IsFalse(nowhere.IsUsable());
        }

        [Test]
        public void AFirstVersionSaveWithoutAShipStillLoads()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(FilePath("pilot.json"), "{\"version\":1,\"galaxySeed\":5,\"starCount\":100,\"pilotName\":\"Old\",\"shipCredits\":42}");

            Assert.AreEqual(42, Store().Load().shipCredits);
        }

        // Writes a record out as text and reads it back, as a real save and load would.
        private static T ThroughText<T>(T record) => JsonUtility.FromJson<T>(JsonUtility.ToJson(record));

        [Test]
        public void AnAcceptedFreightJobComesBackUnchanged()
        {
            var job = new FreightMission(120, 340)
            {
                Id = "board:1",
                Status = MissionStatus.Active,
                Issuer = new MissionSite(3, "Here"),
                Destination = new MissionSite(9, "There"),
                TimeLimit = 600,
                Deadline = 1500.25,
                Payout = 5225,
                RateTenths = 291,
                Distance = 750000,
                DestinationAuthority = 2,
                Express = true
            };

            FreightMission loaded = FreightSave.Restore(ThroughText(FreightSave.Capture(job)));

            Assert.AreEqual(JsonUtility.ToJson(FreightSave.Capture(job)), JsonUtility.ToJson(FreightSave.Capture(loaded)));
            Assert.AreEqual(MissionStatus.Active, loaded.Status);
            Assert.AreEqual(1500.25, loaded.Deadline);
            Assert.AreEqual(5225, loaded.Payout);
        }

        [Test]
        public void AProcurementJobComesBackUnchanged()
        {
            var job = new ProcurementMission(new MissionSite(4, "Depot"), WorldTraffic.Commodity.Fuel, 60)
            {
                Id = "board:P0",
                Status = MissionStatus.Active,
                TimeLimit = 1800,
                Deadline = 2400,
                Payout = 999
            };

            ProcurementMission loaded = ProcurementSave.Restore(ThroughText(ProcurementSave.Capture(job)));

            Assert.AreEqual(JsonUtility.ToJson(ProcurementSave.Capture(job)), JsonUtility.ToJson(ProcurementSave.Capture(loaded)));
            Assert.AreEqual(WorldTraffic.Commodity.Fuel, loaded.Commodity);
            Assert.AreEqual(60, loaded.Volume);
        }

        [Test]
        public void AProcurementJobComesBackWithItsNeedAndPurpose()
        {
            var job = new ProcurementMission(new MissionSite(4, "Hub"), WorldTraffic.Commodity.Fuel, 400)
            {
                Id = "board:P0",
                Status = MissionStatus.Active,
                TimeLimit = 1800,
                Deadline = 5000,
                Payout = 8400,
                Need = "holds 12% of its target",
                Purpose = 2
            };

            ProcurementMission loaded = ProcurementSave.Restore(ThroughText(ProcurementSave.Capture(job)));

            Assert.AreEqual(2, loaded.Purpose);
            Assert.AreEqual("holds 12% of its target", loaded.Need);
            Assert.AreEqual(JsonUtility.ToJson(ProcurementSave.Capture(job)), JsonUtility.ToJson(ProcurementSave.Capture(loaded)));
        }

        [Test]
        public void ARealFreightDeliveryComesBackWithItsGoodsAndPurpose()
        {
            var job = new FreightMission(120, 340)
            {
                Id = "board:3",
                Status = MissionStatus.Active,
                Issuer = new MissionSite(1, "Origin"),
                Destination = new MissionSite(4, "Depot"),
                TimeLimit = 900,
                Deadline = 2000,
                Payout = 5225,
                RateTenths = 280,
                Distance = 400000,
                DestinationAuthority = 4,
                Goods = WorldTraffic.Commodity.Provisions,
                Purpose = 1
            };

            FreightMission loaded = FreightSave.Restore(ThroughText(FreightSave.Capture(job)));

            Assert.AreEqual(WorldTraffic.Commodity.Provisions, loaded.Goods);
            Assert.AreEqual(1, loaded.Purpose);
            Assert.AreEqual(JsonUtility.ToJson(FreightSave.Capture(job)), JsonUtility.ToJson(FreightSave.Capture(loaded)));
        }
        [Test]
        public void EarningsFiguresComeBackUnchanged()
        {
            var period = new EarningsPeriod { Seconds = 3600, TravelSeconds = 900, DevtoolsUsed = true };
            period.Record(EarningsKind.Freight, 5000);
            period.Record(EarningsKind.Repairs, -250);
            var loaded = new EarningsPeriod();

            // The two conversions are private parts of the game, so the test reaches them by name.
            Type game = typeof(SpaceMovementPrototype);
            const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
            var saved = (SavedEarningsPeriod)game.GetMethod("CaptureEarnings", hidden, null, new[] { typeof(EarningsPeriod) }, null)
                .Invoke(null, new object[] { period });
            game.GetMethod("RestoreEarnings", hidden, null, new[] { typeof(EarningsPeriod), typeof(SavedEarningsPeriod) }, null)
                .Invoke(null, new object[] { loaded, ThroughText(saved) });

            Assert.AreEqual(3600, loaded.Seconds);
            Assert.AreEqual(900, loaded.TravelSeconds);
            Assert.IsTrue(loaded.DevtoolsUsed);
            CollectionAssert.AreEqual(period.In.ToArray(), loaded.In.ToArray());
            CollectionAssert.AreEqual(period.Out.ToArray(), loaded.Out.ToArray());
        }
    }
}
