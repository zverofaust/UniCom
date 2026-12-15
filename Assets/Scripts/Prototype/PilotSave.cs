using System;
using System.IO;

namespace UniCom.Prototype
{
    // Saved pilot data and where it is kept. No game objects or screen code belong here.
    // See Design/Persistence.md.
    [Serializable]
    public sealed class PilotSave
    {
        // Version 2 added the ship, 3 added Wanted status, 4 added the world, 5 added missions
        // 6 marks saves made while a Connections slider was tried (no data now) and 7 added the
        // living economy. Older saves still load; the economy of one made before 7 starts afresh
        // and runs on to the saved clock.
        public const int CurrentVersion = 7;
        public const int EconomyVersion = 7;
        public const int MissionVersion = 5;
        public const int ShipVersion = 2;
        public const int LawVersion = 3;
        public const int WorldVersion = 4;

        public int version;
        public int galaxySeed;
        public int starCount;
        public bool randomSystemSpawn;
        public string pilotName;
        public int portraitIndex;
        public double clock;
        public long shipCredits;
        public long bankCredits;
        // The chosen payment source. Saves without it pay from the Wallet.
        public bool payFromBank;
        public int standingHundredths;
        public SavedShip shipState;
        public SavedLaw lawState;
        public SavedWorld worldState;
        public SavedMissions missionState;
        // Empty in older saves.
        public SavedEarnings earningsState;
        // The living economy, as one text block of numbers. Empty before version 7.
        public string economyState;
        // The pirate bases. Empty in older saves, which work them out again from the clock.
        public string piracyState;
        // Describes the galaxy the seed produced when saving. Empty in older saves.
        public string galaxyFingerprint;

        // Rejects empty, damaged or newer-format saves.
        public bool IsUsable()
        {
            if (version >= ShipVersion && (shipState == null || !shipState.IsUsable())) return false;
            return version >= 1 && version <= CurrentVersion
                && starCount >= 1
                && !string.IsNullOrEmpty(pilotName)
                && clock >= 0 && !double.IsInfinity(clock)
                && shipCredits >= 0 && bankCredits >= 0;
        }
    }

    [Serializable]
    public sealed class SavedShip
    {
        public string shipId;
        public int[] upgradeSteps;
        public long upgradeInvestment;
        public string[] modules;
        public long moduleInvestment;
        public float hull;
        public float shields;
        public int[] systemPower;
        public SavedModule[] moduleStates;
        public SavedCargo[] cargo;
        public SavedStolenLot[] stolenCargo;
        public float x;
        public float y;
        public float z;
        public float heading;
        // Position in the galaxy's body list, or -1 when not docked. The name confirms the match.
        public int dockedBody;
        public string dockedName;
        public bool wrecked;
        public bool recoveryOffer;

        public bool IsUsable()
        {
            return !string.IsNullOrEmpty(shipId)
                && IsFinite(x) && IsFinite(y) && IsFinite(z) && IsFinite(heading)
                && IsFinite(hull) && IsFinite(shields)
                && hull >= 0 && shields >= 0;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    [Serializable]
    public sealed class SavedModule
    {
        public string id;
        public int power;
        public int charges;
        public float cooldownSeconds;
    }

    [Serializable]
    public sealed class SavedCargo
    {
        public string commodity;
        public int quantity;
        // Text, because the save format cannot hold an exact decimal.
        public string averageCost;
    }

    [Serializable]
    public sealed class SavedStolenLot
    {
        public string commodity;
        public int system;
        public int quantity;
        public double expires;
    }

    // The game's traffic clock restarts each session, so times are saved as ages or seconds left.
    [Serializable]
    public sealed class SavedLaw
    {
        // A flag, because Unity's save format cannot leave a nested record empty.
        public bool wanted;
        public SavedIncident incident;
        public SavedAlert[] alerts;
        public SavedDiscovery[] discoveries;
        public SavedCrimeReport[] pendingReports;
        // The system where the IFF mask is compromised, or -1.
        public int iffSystem;
    }

    [Serializable]
    public sealed class SavedIncident
    {
        public int points;
        public int system;
        public int sector;
        public string quadrant;
        public int authority;
        public float startedAge;
        public float contactAge;
        public float sensorAge;
        public float responseIn;
        public float failureToComplySeconds;
        public int responseWaves;
        public float x;
        public float y;
        public float z;
    }

    [Serializable]
    public sealed class SavedAlert
    {
        public int system;
        public int level;
        public float decayIn;
        public bool quiet;
    }

    // A missing vessel that has not been discovered yet.
    [Serializable]
    public sealed class SavedDiscovery
    {
        public int system;
        public int offence;
        public float dueIn;
    }

    // A civilian victim who had not yet been able to report.
    [Serializable]
    public sealed class SavedCrimeReport
    {
        public int offences;
        public float age;
        public float x;
        public float y;
        public float z;
        public float attackerX;
        public float attackerY;
        public float attackerZ;
    }

    // Only changes from the generated galaxy are saved. Stations are identified by their
    // position in the galaxy's body list, with the name to confirm the match.
    [Serializable]
    public sealed class SavedWorld
    {
        public int[] visitedSectors;
        public int[] exploredSystems;
        public int[] knownSystems;
        public int[] scannedSystems;
        public int[] chartedWormholes;
        public SavedMarket[] markets;
        public SavedShipStock[] shipStocks;
        public SavedIllicit[] illicit;
        // Market Leads attempts used during the current system visit.
        public SavedLeadVisit[] leadVisits;
        // The market receiver's last snapshot. Empty in older saves.
        public SavedMarketFeed marketFeed;
        // Telematics hacking during the current docking session.
        public int hackFailures;
        public bool hackAccess;
    }

    [Serializable]
    public sealed class SavedMarketFeed
    {
        public string receiver;
        public bool received;
        public double receivedAt;
        public float x;
        public float z;
        public float progress;
        public SavedFeedStation[] stations;
    }

    [Serializable]
    public sealed class SavedFeedStation
    {
        public int body;
        public string name;
        // Four numbers for each order: commodity, 1 if the station sells, quantity, price.
        public int[] orders;
    }

    [Serializable]
    public sealed class SavedLeadVisit
    {
        public int body;
        public string name;
        public bool offered;
        public long cost;
        public string commodity;
        public bool buy;
    }

    [Serializable]
    public sealed class SavedMarket
    {
        public int body;
        public string name;
        public double nextRefresh;
        // 0 in saves made before markets ran on a fixed schedule (#55).
        public int schedule;
        public bool fromEarlierSave;
        public SavedOrder[] orders;
    }

    [Serializable]
    public sealed class SavedEarnings
    {
        public SavedEarningsPeriod total;
        public SavedEarningsPeriod measurement;
    }

    [Serializable]
    public sealed class SavedEarningsPeriod
    {
        public double seconds;
        public double travelSeconds;
        public bool devtools;
        public SavedEarningsLine[] lines;
    }

    [Serializable]
    public sealed class SavedEarningsLine
    {
        public string kind;
        public long received;
        public long paid;
    }

    [Serializable]
    public sealed class SavedMissions
    {
        // Accepted missions, active and recently finished.
        public SavedMission[] accepted;
        public SavedJobBoard[] boards;
        // Shipments aboard, including those left over from failed jobs.
        public SavedShipment[] shipments;
        // The Commonwealth Sanction has been bought (#91).
        public bool sanction;
    }

    [Serializable]
    public sealed class SavedShipment
    {
        public string id;
        public int volume;
        public string destination;
        public bool contraband;
        public string name;
    }

    [Serializable]
    public sealed class SavedJobBoard
    {
        public int body;
        public string name;
        // When the board was rolled, and when its offers expire. Boards saved without an expiry are rolled afresh.
        public long period;
        public double expiresAt;
        public SavedMission[] offers;
        // The Illicit Job Board of a Haven or Freeport.
        public bool illicit;
    }

    // Stations are identified by body list position and name. Times are simulation clock times.
    [Serializable]
    public sealed class SavedMission
    {
        public string type;
        // Shipment Hijack: the stations the Mule flies between.
        public int fromBody,toBody;
        public string fromName,toName;
        public string id;
        public string status;
        public int issuerBody;
        public string issuerName;
        public int destinationBody;
        public string destinationName;
        public double timeLimit;
        public double deadline;
        public double finishedAt;
        public long payout;
        public int stage;
        public double stageStarted;
        public string outcome;
        // Freight.
        public int volume;
        public double routeSeconds;
        public int rateTenths;
        public long distance;
        public int destinationAuthority;
        public bool express;
        // Procurement, and the real goods of a freight delivery. Purpose: 0 industry input, 1 colony, 2 Hub stock.
        public string commodity;
        public string need;
        public int purpose;
    }

    [Serializable]
    public sealed class SavedOrder
    {
        public string commodity;
        public bool stationSells;
        public int quantity;
        public int capacity;
        public int basePrice;
        public double expiry;
        public double recovery;
        public double lastUpdate;
    }

    [Serializable]
    public sealed class SavedShipStock
    {
        public int body;
        public string name;
        public long epoch;
        public SavedShipOffer[] offers;
    }

    [Serializable]
    public sealed class SavedShipOffer
    {
        public string shipId;
        public int stock;
    }

    [Serializable]
    public sealed class SavedIllicit
    {
        public int body;
        public string name;
        // Simulation clock times at which each action is available again.
        public double robReady;
        public double theftReady;
        public double hackReady;
        public string robResult;
        public string theftResult;
    }

    // A short summary of a generated galaxy, to notice when the same seed no longer produces the same one.
    public sealed class GalaxyFingerprint
    {
        // Raise this only if what goes into the summary changes. Different schemes are not compared.
        private const string Scheme = "1:";
        private ulong hash = 14695981039346656037UL;

        public void Add(int value)
        {
            for (int shift = 0; shift < 32; shift += 8) AddByte((byte)(value >> shift));
        }

        public void Add(string text)
        {
            string value = text ?? "";
            Add(value.Length);
            foreach (char character in value) Add((int)character);
        }

        public override string ToString()
        {
            return Scheme + hash.ToString("x16");
        }

        // True when the two agree, or when there is nothing comparable to judge by.
        public static bool Matches(string saved, string current)
        {
            if (string.IsNullOrEmpty(saved) || !saved.StartsWith(Scheme, StringComparison.Ordinal)) return true;
            return saved == current;
        }

        private void AddByte(byte value)
        {
            unchecked
            {
                hash = (hash ^ value) * 1099511628211UL;
            }
        }
    }

    // Why the latest saved file cannot be opened.
    public enum SaveProblem
    {
        None,
        Damaged,
        NewerVersion
    }

    // All reading and writing goes through this, so a server can replace the local file later.
    // A save that cannot be read is never overwritten or deleted without a lasting copy.
    public interface IPilotStore
    {
        PilotSave Load();
        SaveProblem FindProblem();
        void Save(PilotSave save);
        void ArchiveCurrent();
        void KeepCurrent();
    }

    public sealed class LocalPilotStore : IPilotStore
    {
        private readonly string folder;
        private readonly string main;
        private readonly string backup;
        private readonly string temporary;
        private readonly string previousPilot;
        private bool backupChecked;
        private readonly Func<PilotSave, string> serialize;
        private readonly Func<string, PilotSave> deserialize;

        public LocalPilotStore(string folder, Func<PilotSave, string> serialize, Func<string, PilotSave> deserialize)
        {
            this.folder = folder;
            this.serialize = serialize;
            this.deserialize = deserialize;
            main = Path.Combine(folder, "pilot.json");
            backup = Path.Combine(folder, "pilot.backup.json");
            temporary = Path.Combine(folder, "pilot.writing.json");
            previousPilot = Path.Combine(folder, "pilot.previous.json");
        }

        // The current save, or the copy before it if the current one is damaged. Null if neither is usable.
        public PilotSave Load()
        {
            PilotSave save = Read(main);
            if (save != null) return save;
            return Read(backup);
        }

        // Judged on the latest file: the main save, or the backup when there is no main save.
        public SaveProblem FindProblem()
        {
            string latest = File.Exists(main) ? main : backup;
            if (!File.Exists(latest) || Read(latest) != null) return SaveProblem.None;
            PilotSave save = Parse(latest);
            if (save != null && save.version > PilotSave.CurrentVersion) return SaveProblem.NewerVersion;
            return SaveProblem.Damaged;
        }

        // Write a complete new file first, then swap it in, so an interrupted write cannot lose the save.
        public void Save(PilotSave save)
        {
            Directory.CreateDirectory(folder);
            // The first write replaces the backup, so check once that it holds nothing unreadable.
            if (!backupChecked)
            {
                KeepIfUnreadable(backup);
                backupChecked = true;
            }
            File.WriteAllText(temporary, serialize(save));
            if (!File.Exists(main))
            {
                File.Move(temporary, main);
            }
            else if (Read(main) != null)
            {
                File.Replace(temporary, main, backup);
            }
            else
            {
                // Set an unreadable file aside without letting it overwrite the good backup.
                Keep(main);
                File.Delete(main);
                File.Move(temporary, main);
            }
        }

        // Called when a new pilot starts: keep one copy of the old pilot, then clear the way.
        public void ArchiveCurrent()
        {
            if (!File.Exists(main) && !File.Exists(backup)) return;
            KeepIfUnreadable(main);
            KeepIfUnreadable(backup);
            string source = UsablePath();
            if (source != null) File.Copy(source, previousPilot, true);
            File.Delete(main);
            File.Delete(backup);
        }

        // A lasting copy of a pilot that reads correctly but cannot be resumed.
        public void KeepCurrent()
        {
            string source = UsablePath();
            if (source != null) Keep(source);
        }

        private string UsablePath()
        {
            if (Read(main) != null) return main;
            if (Read(backup) != null) return backup;
            return null;
        }

        private void KeepIfUnreadable(string path)
        {
            if (File.Exists(path) && Read(path) == null) Keep(path);
        }

        // Kept copies are numbered so that one never replaces another.
        private void Keep(string path)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string copy = Path.Combine(folder, "pilot.kept-" + stamp + ".json");
            for (int number = 2; File.Exists(copy); number++)
            {
                copy = Path.Combine(folder, "pilot.kept-" + stamp + "-" + number + ".json");
            }
            File.Copy(path, copy);
        }

        // The save in a file if this version can use it, otherwise null.
        private PilotSave Read(string path)
        {
            PilotSave save = Parse(path);
            return save != null && save.IsUsable() ? save : null;
        }

        private PilotSave Parse(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return deserialize(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
