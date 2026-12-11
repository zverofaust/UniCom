using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UniCom.Prototype
{
    // One Pirate Haven or Freeport.
    public sealed class PirateBase
    {
        public bool Haven;
        public int System;
        public double Strength;
        // Strength lost each hour. Until loot exists (stage 3) this is all that changes it.
        public double FadePerHour;
        // Economy seconds.
        public double Born;
        // The player has learned of this base, so the map shows it.
        public bool Known;
    }

    // A Freeport that no longer exists, kept for the report.
    public struct LostFreeport
    {
        public int System;
        public double Born, Died;
    }

    // The pirate bases: their strength, zones and the Freeports that come and go. Rules and
    // tuning figures only, no screen code. See Design/Piracy.md.
    public sealed class PirateEconomy
    {
        public const double CycleSeconds = 600;
        public const double MinimumStrength = 10, MaximumStrength = 100;
        public const int MaximumFreeports = 2;
        private const double HavenStartLow = 13, HavenStartHigh = 20, HavenFadePerHour = 1;
        private const double FreeportStartLow = 45, FreeportStartHigh = 60;
        // How long a Freeport left alone lasts, in hours of play.
        private const double FreeportLifeLow = 8, FreeportLifeHigh = 16;
        // The chance each cycle of a new Freeport: about one in 6 hours while there are none, one
        // in 12 hours while there is one. Left alone there are then none a quarter of the time, one
        // half the time and two a quarter of the time.
        private const double SpawnChanceWithNone = 1d / 36, SpawnChanceWithOne = 1d / 72;
        // Zone radius at the weakest and strongest, in typical distances between neighbouring systems.
        private const double ZoneWeakest = 2.5, ZoneStrongest = 5;
        // A zone's uneven edge: how far its centre may sit from the base, and how much its radius
        // swells and shrinks round the circle, all as shares of the zone radius.
        private const double ZoneDrift = .25, ZoneBulge = .15, ZoneRipple = .1;
        // Version 1 had no "known" mark.
        private const int LostKept = 3, StateVersion = 2;

        private readonly int seed;
        private readonly double[] x, z;
        private readonly bool[] empty;
        private int spawned;

        public readonly List<PirateBase> Bases = new List<PirateBase>();
        public readonly List<LostFreeport> Lost = new List<LostFreeport>();
        public long Cycles { get; private set; }
        public double Spacing { get; }

        // x and z give each system's place; empty marks systems a Freeport may appear in.
        public PirateEconomy(int seed, double[] x, double[] z, bool[] empty, IList<int> havens)
        {
            this.seed = seed;
            this.x = x;
            this.z = z;
            this.empty = empty;
            Spacing = TypicalSpacing();
            for (int n = 0; n < havens.Count; n++)
            {
                ulong state = Roll(1, n);
                Bases.Add(new PirateBase
                {
                    Haven = true, System = havens[n], FadePerHour = HavenFadePerHour,
                    Strength = Between(ref state, HavenStartLow, HavenStartHigh)
                });
            }
        }

        public int FreeportCount
        {
            get
            {
                int count = 0;
                foreach (var one in Bases)
                    if (!one.Haven)
                        count++;
                return count;
            }
        }

        public double ZoneRadius(PirateBase one)
        {
            double share = (one.Strength - MinimumStrength) / (MaximumStrength - MinimumStrength);
            return Spacing * (ZoneWeakest + (ZoneStrongest - ZoneWeakest) * share);
        }

        // The middle of the zone, which is near the base but not on it.
        public void ZoneCentre(PirateBase one, out double centreX, out double centreZ)
        {
            ulong state = Shape(one);
            double angle = Between(ref state, 0, 2 * Math.PI), drift = Between(ref state, 0, ZoneDrift) * ZoneRadius(one);
            centreX = x[one.System] + drift * Math.Cos(angle);
            centreZ = z[one.System] + drift * Math.Sin(angle);
        }

        // How far the zone reaches from its centre in a direction (radians, from the x axis to z).
        public double ZoneEdge(PirateBase one, double angle)
        {
            ulong state = Shape(one);
            Next(ref state);
            Next(ref state);
            double first = Between(ref state, 0, 2 * Math.PI), second = Between(ref state, 0, 2 * Math.PI);
            return ZoneRadius(one) * (1 + ZoneBulge * Math.Sin(2 * angle + first) + ZoneRipple * Math.Sin(3 * angle + second));
        }

        public bool InZone(PirateBase one, int system)
        {
            ZoneCentre(one, out double centreX, out double centreZ);
            double dx = x[system] - centreX, dz = z[system] - centreZ;
            double edge = ZoneEdge(one, Math.Atan2(dz, dx));
            return dx * dx + dz * dz <= edge * edge;
        }

        // Each base keeps one shape for life, so nothing about it needs saving.
        private ulong Shape(PirateBase one) => Roll(4, one.System * 1000003L + (long)(one.Born / CycleSeconds));

        public void AdvanceTo(double time)
        {
            while ((Cycles + 1) * CycleSeconds <= time)
                Step();
        }

        private void Step()
        {
            Cycles++;
            for (int i = 0; i < Bases.Count; i++)
            {
                Bases[i].Strength -= Bases[i].FadePerHour * CycleSeconds / 3600;
                if (Settle(i))
                    i--;
            }
            ulong state = Roll(2, Cycles);
            if (Next(ref state) < (FreeportCount == 0 ? SpawnChanceWithNone : SpawnChanceWithOne))
                SpawnFreeport();
        }

        // Holds a base within its limits. A Freeport at the minimum is destroyed; true if it was.
        private bool Settle(int index)
        {
            var one = Bases[index];
            one.Strength = Math.Min(one.Strength, MaximumStrength);
            if (one.Strength > MinimumStrength + 1e-6)
                return false;
            one.Strength = MinimumStrength;
            if (one.Haven)
                return false;
            Bases.RemoveAt(index);
            Lost.Insert(0, new LostFreeport { System = one.System, Born = one.Born, Died = Cycles * CycleSeconds });
            if (Lost.Count > LostKept)
                Lost.RemoveAt(Lost.Count - 1);
            return true;
        }

        // A new Freeport in one of the empty systems farthest from every other base.
        public PirateBase SpawnFreeport()
        {
            if (FreeportCount >= MaximumFreeports)
                return null;
            var candidates = new List<int>();
            for (int system = 0; system < empty.Length; system++)
                if (empty[system] && !Bases.Exists(one => one.System == system))
                    candidates.Add(system);
            if (candidates.Count == 0)
                return null;
            var room = new double[x.Length];
            foreach (int system in candidates)
            {
                room[system] = double.MaxValue;
                foreach (var one in Bases)
                    room[system] = Math.Min(room[system], Distance(system, one.System));
            }
            candidates.Sort((a, b) => room[a] != room[b] ? room[b].CompareTo(room[a]) : a.CompareTo(b));
            int pool = Math.Min(candidates.Count, Math.Max(5, candidates.Count / 10));

            ulong state = Roll(3, ++spawned);
            int pick = candidates[(int)(Next(ref state) * pool)];
            double strength = Between(ref state, FreeportStartLow, FreeportStartHigh);
            var born = new PirateBase
            {
                System = pick, Strength = strength, Born = Cycles * CycleSeconds,
                FadePerHour = (strength - MinimumStrength) / Between(ref state, FreeportLifeLow, FreeportLifeHigh)
            };
            Bases.Add(born);
            return born;
        }

        // Developer test: every base gains or loses strength at once.
        public void Adjust(double change)
        {
            for (int i = 0; i < Bases.Count; i++)
            {
                Bases[i].Strength += change;
                if (Settle(i))
                    i--;
            }
        }

        public string Capture()
        {
            var text = new StringBuilder();
            Add(text, StateVersion); Add(text, seed); Add(text, Cycles); Add(text, spawned);
            Add(text, Bases.Count);
            foreach (var one in Bases)
            {
                Add(text, one.Haven ? 1 : 0); Add(text, one.System);
                Add(text, one.Strength); Add(text, one.FadePerHour); Add(text, one.Born); Add(text, one.Known ? 1 : 0);
            }
            Add(text, Lost.Count);
            foreach (var one in Lost)
            {
                Add(text, one.System); Add(text, one.Born); Add(text, one.Died);
            }
            return text.ToString();
        }

        // Returns false, changing nothing, when the text is empty, damaged or from another galaxy.
        public bool Restore(string saved)
        {
            if (string.IsNullOrEmpty(saved))
                return false;
            var parts = saved.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int next = 0;
            double Read() => double.Parse(parts[next++], NumberStyles.Float, CultureInfo.InvariantCulture);
            int ReadSystem()
            {
                int system = (int)Read();
                if (system < 0 || system >= x.Length)
                    throw new FormatException();
                return system;
            }
            try
            {
                int version = (int)Read();
                if (version < 1 || version > StateVersion || (int)Read() != seed)
                    return false;
                long cycles = (long)Read();
                int count = (int)Read();
                var bases = new List<PirateBase>();
                for (int n = (int)Read(); n > 0; n--)
                    bases.Add(new PirateBase
                    {
                        Haven = (int)Read() == 1, System = ReadSystem(),
                        Strength = Read(), FadePerHour = Read(), Born = Read(),
                        Known = version >= 2 && (int)Read() == 1
                    });
                var lost = new List<LostFreeport>();
                for (int n = (int)Read(); n > 0; n--)
                    lost.Add(new LostFreeport { System = ReadSystem(), Born = Read(), Died = Read() });
                if (next != parts.Length || cycles < 0)
                    return false;
                Cycles = cycles;
                spawned = count;
                Bases.Clear();
                Bases.AddRange(bases);
                Lost.Clear();
                Lost.AddRange(lost);
                return true;
            }
            catch (Exception error) when (error is FormatException || error is IndexOutOfRangeException || error is OverflowException)
            {
                return false;
            }
        }

        private static void Add(StringBuilder text, double value) =>
            text.Append(value.ToString("R", CultureInfo.InvariantCulture)).Append(' ');

        private double Distance(int a, int b)
        {
            double dx = x[a] - x[b], dz = z[a] - z[b];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // The average distance from a system to its nearest neighbour.
        private double TypicalSpacing()
        {
            if (x.Length < 2)
                return 0;
            double total = 0;
            for (int a = 0; a < x.Length; a++)
            {
                double nearest = double.MaxValue;
                for (int b = 0; b < x.Length; b++)
                    if (a != b)
                        nearest = Math.Min(nearest, Distance(a, b));
                total += nearest;
            }
            return total / x.Length;
        }

        // The same galaxy and moment always give the same rolls, saved and reloaded or not.
        private ulong Roll(int purpose, long number) =>
            unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)number * 0xD1B54A32D192ED03UL ^ (ulong)purpose * 0x2545F4914F6CDD1DUL);

        // SplitMix64, as a fraction from 0 up to 1.
        private static double Next(ref ulong state)
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong value = state;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return ((value ^ (value >> 31)) >> 11) * (1d / (1UL << 53));
            }
        }

        private static double Between(ref ulong state, double low, double high) => low + (high - low) * Next(ref state);
    }
}
