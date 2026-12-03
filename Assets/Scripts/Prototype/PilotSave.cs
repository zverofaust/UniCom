using System;
using System.IO;

namespace UniCom.Prototype
{
    // Saved pilot data and where it is kept. No game objects or screen code belong here.
    // See Design/Persistence.md.
    [Serializable]
    public sealed class PilotSave
    {
        // Version 2 added the ship. Version 1 saves still load, without ship data.
        public const int CurrentVersion = 2;
        public const int ShipVersion = 2;

        public int version;
        public int galaxySeed;
        public int starCount;
        public bool randomSystemSpawn;
        public string pilotName;
        public int portraitIndex;
        public double clock;
        public long shipCredits;
        public long bankCredits;
        public int standingHundredths;
        public SavedShip shipState;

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

    // All reading and writing goes through this, so a server can replace the local file later.
    public interface IPilotStore
    {
        PilotSave Load();
        void Save(PilotSave save);
        void ArchiveCurrent();
    }

    public sealed class LocalPilotStore : IPilotStore
    {
        private readonly string folder;
        private readonly string main;
        private readonly string backup;
        private readonly string temporary;
        private readonly string previousPilot;
        private readonly string unreadable;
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
            unreadable = Path.Combine(folder, "pilot.unreadable.json");
        }

        // The current save, or the copy before it if the current one is damaged. Null if neither is usable.
        public PilotSave Load()
        {
            PilotSave save = Read(main);
            if (save != null) return save;
            return Read(backup);
        }

        // Write a complete new file first, then swap it in, so an interrupted write cannot lose the save.
        public void Save(PilotSave save)
        {
            Directory.CreateDirectory(folder);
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
                // Set a damaged file aside without letting it overwrite the good backup.
                File.Copy(main, unreadable, true);
                File.Delete(main);
                File.Move(temporary, main);
            }
        }

        // Called when a new pilot starts: keep one copy of the old pilot, then clear the way.
        public void ArchiveCurrent()
        {
            string source = File.Exists(main) ? main : backup;
            if (!File.Exists(source)) return;
            File.Copy(source, previousPilot, true);
            File.Delete(main);
            File.Delete(backup);
        }

        private PilotSave Read(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                PilotSave save = deserialize(File.ReadAllText(path));
                return save != null && save.IsUsable() ? save : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
