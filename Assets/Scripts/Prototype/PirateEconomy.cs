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
        // Strength gained each hour from background piracy, besides what loot adds.
        public double ClimbPerHour;
        // Stolen goods in m³: those still being turned into ships, and all ever taken.
        public double Loot, Taken;
        // Economy seconds.
        public double Born;
        // Which Freeport this is, counting from the first. It decides the name. 0 for a Haven.
        public int Number;
        // The player has learned of this base, so the map shows it.
        public bool Known;
        // Systems of an unknown base's zone where the player has found its pirates.
        public readonly HashSet<int> Seen = new HashSet<int>();
    }

    // A base's drive into one system of its zone.
    public sealed class Incursion
    {
        public PirateBase Base;
        public int System;
        // The pirates' strength in the fighting. It runs out, and UniCom has won.
        public double Force, DrainPerHour;
    }

    // A Freeport that no longer exists, kept for the report.
    public struct LostFreeport
    {
        public int System;
        public double Born, Died;
        public int Number;
    }

    // The pirate bases: their strength, zones, Incursions and the Freeports that come and go. Rules and
    // tuning figures only, no screen code. See Design/Piracy.md.
    public sealed class PirateEconomy
    {
        public const double CycleSeconds = 600;
        public const double MinimumStrength = 10, MaximumStrength = 100;
        public const int MaximumFreeports = 2;
        // Every base starts in this range and climbs until it launches an Incursion.
        public const double StartLow = 10, StartHigh = 24;
        private const double HavenClimbLow = .2, HavenClimbHigh = .3;
        // A new Freeport's climb is set so that, without loot, it launches after this many hours.
        private const double FreeportLaunchLow = 6, FreeportLaunchHigh = 12;
        // An Incursion launches at this strength and costs as much when it ends. A base this
        // strong can have two at once.
        public const double LaunchStrength = 25, LaunchCost = 25, SecondStrength = 50;
        public const double IncursionForce = 25;
        private const double IncursionHoursLow = 2, IncursionHoursHigh = 4;
        // The chance each cycle of a new Freeport: about one in 6 hours while there are none, one
        // in 12 hours while there is one. Left alone there are then none a quarter of the time, one
        // half the time and two a quarter of the time.
        private const double SpawnChanceWithNone = 1d / 36, SpawnChanceWithOne = 1d / 72;
        // How many systems a zone holds, the base's own included, at the weakest and strongest.
        private const int ZoneSystemsWeakest = 8, ZoneSystemsStrongest = 12;
        // How far a zone spreads round its systems and the lines joining them, as shares of the
        // typical distance between neighbours. It stays short of systems outside the zone where
        // there is room to. The ripple makes its edge uneven.
        private const double ZoneMarginLeast = .2, ZoneMarginMost = .5, ZoneRipple = .12;
        // How much likelier a sailing through a zone is to be raided than one in open space, at the
        // weakest and strongest.
        private const double DangerWeakest = 3, DangerStrongest = 15;
        // Each cycle this share of the loot becomes ships. The strength gained approaches the
        // most as loot grows, is half that at the half figure, and is worth less to a strong base.
        private const double ConvertShare = 1d / 36, GainPerHourMost = .4, LootForHalfGain = 2000;
        // Version 1 had no "known" mark, versions 1 and 2 no loot, 1 to 3 no seen systems, and
        // 1 to 4 bases that faded and no Incursions.
        private const int LostKept = 3, StateVersion = 6;

        // How often a new Freeport is in the Rim and not the Mids, when both have room.
        private const double FreeportRimShare = .85;

        private readonly int seed;
        private readonly double[] x, z;
        private readonly bool[] empty, rim, targets;
        private int spawned;

        public readonly List<PirateBase> Bases = new List<PirateBase>();
        public readonly List<LostFreeport> Lost = new List<LostFreeport>();
        public readonly List<Incursion> Incursions = new List<Incursion>();
        // Told as each Incursion starts and ends.
        public Action<Incursion> Launched, Ended;
        public long Cycles { get; private set; }
        public double Spacing { get; }

        // x and z give each system's place; empty marks systems a Freeport may appear in, and rim,
        // when given, which of the systems are in the Rim; targets, which an Incursion can strike.
        public PirateEconomy(int seed, double[] x, double[] z, bool[] empty, IList<int> havens, bool[] rim = null,
            bool[] targets = null)
        {
            this.rim = rim;
            this.targets = targets;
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
                    Haven = true, System = havens[n],
                    Strength = Between(ref state, StartLow, StartHigh),
                    ClimbPerHour = Between(ref state, HavenClimbLow, HavenClimbHigh)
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

        public int ZoneCount(PirateBase one)
        {
            double share = (one.Strength - MinimumStrength) / (MaximumStrength - MinimumStrength);
            int count = (int)Math.Round(ZoneSystemsWeakest + (ZoneSystemsStrongest - ZoneSystemsWeakest) * share);
            return Math.Min(count, x.Length);
        }

        // The base's system and those nearest to it.
        public IReadOnlyList<int> ZoneSystems(PirateBase one) => ZoneOf(one).Systems;

        public bool InZone(PirateBase one, int system) => ZoneOf(one).Systems.Contains(system);

        // The rectangle holding the whole drawn zone.
        public void ZoneBounds(PirateBase one, out double minX, out double minZ, out double maxX, out double maxZ)
        {
            var zone = ZoneOf(one);
            minX = minZ = double.MaxValue;
            maxX = maxZ = double.MinValue;
            double reach = zone.Margin * (1 + ZoneRipple);
            foreach (int system in zone.Systems)
            {
                minX = Math.Min(minX, x[system] - reach);
                maxX = Math.Max(maxX, x[system] + reach);
                minZ = Math.Min(minZ, z[system] - reach);
                maxZ = Math.Max(maxZ, z[system] + reach);
            }
        }

        // Negative inside the drawn zone, positive outside, nothing on its edge.
        public double ZoneField(PirateBase one, double atX, double atZ)
        {
            var zone = ZoneOf(one);
            double nearest = double.MaxValue;
            foreach (var link in zone.Links)
                nearest = Math.Min(nearest, ToLine(atX, atZ, link.From, link.To));
            return nearest - zone.Margin * Ripple(one, atX, atZ);
        }

        // The small blob round one system of a zone, drawn while the base is unknown: how far it
        // reaches, and its own inside and outside.
        public double SystemReach(PirateBase one, double least) => Math.Max(least, ZoneOf(one).Margin) * (1 + ZoneRipple);

        public double SystemField(PirateBase one, int system, double atX, double atZ, double least)
        {
            double dx = atX - x[system], dz = atZ - z[system];
            return Math.Sqrt(dx * dx + dz * dz) - Math.Max(least, ZoneOf(one).Margin) * Ripple(one, atX, atZ);
        }

        // How uneven a base's edge is at a point.
        private double Ripple(PirateBase one, double atX, double atZ)
        {
            ulong state = Shape(one);
            double first = Between(ref state, 0, 2 * Math.PI), second = Between(ref state, 0, 2 * Math.PI);
            double wave = 2 * Math.PI / Math.Max(1, 1.5 * Spacing);
            return 1 + ZoneRipple * Math.Sin(atX * wave + first) * Math.Sin(atZ * wave + second);
        }

        private sealed class Zone
        {
            public int Base, Count;
            public double Margin;
            public readonly List<int> Systems = new List<int>();
            public readonly List<(int From, int To)> Links = new List<(int, int)>();
        }

        private readonly Dictionary<PirateBase, Zone> zones = new Dictionary<PirateBase, Zone>();

        // Worked out again only when the number of systems changes.
        private Zone ZoneOf(PirateBase one)
        {
            int count = ZoneCount(one);
            if (zones.TryGetValue(one, out var zone) && zone.Count == count && zone.Base == one.System)
                return zone;
            zone = new Zone { Base = one.System, Count = count };
            var order = new List<int>();
            for (int system = 0; system < x.Length; system++)
                if (system != one.System)
                    order.Add(system);
            order.Sort((a, b) =>
            {
                int nearer = Distance(one.System, a).CompareTo(Distance(one.System, b));
                return nearer != 0 ? nearer : a.CompareTo(b);
            });
            zone.Systems.Add(one.System);
            for (int i = 0; i < count - 1; i++)
                zone.Systems.Add(order[i]);

            // Join them by the shortest set of lines that reaches them all.
            var joined = new List<int> { one.System };
            var left = zone.Systems.GetRange(1, zone.Systems.Count - 1);
            while (left.Count > 0)
            {
                int from = joined[0], to = left[0];
                foreach (int a in joined)
                    foreach (int b in left)
                        if (Distance(a, b) < Distance(from, to))
                        {
                            from = a;
                            to = b;
                        }
                zone.Links.Add((from, to));
                joined.Add(to);
                left.Remove(to);
            }
            if (zone.Links.Count == 0)
                zone.Links.Add((one.System, one.System));

            double room = double.MaxValue;
            for (int i = count - 1; i < order.Count; i++)
                foreach (var link in zone.Links)
                    room = Math.Min(room, ToLine(x[order[i]], z[order[i]], link.From, link.To));
            zone.Margin = Math.Max(ZoneMarginLeast * Spacing, Math.Min(ZoneMarginMost * Spacing, .7 * room));
            zones[one] = zone;
            return zone;
        }

        // From a point to the straight line between two systems.
        private double ToLine(double atX, double atZ, int from, int to)
        {
            double alongX = x[to] - x[from], alongZ = z[to] - z[from];
            double length = alongX * alongX + alongZ * alongZ;
            double share = length > 0 ? ((atX - x[from]) * alongX + (atZ - z[from]) * alongZ) / length : 0;
            share = Math.Max(0, Math.Min(1, share));
            double dx = x[from] + alongX * share - atX, dz = z[from] + alongZ * share - atZ;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // Whether the lines between two pairs of systems cross each other.
        private bool Cross(int a, int b, int c, int d)
        {
            double Side(int from, int to, int point) =>
                (x[to] - x[from]) * (z[point] - z[from]) - (z[to] - z[from]) * (x[point] - x[from]);
            return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
        }

        // The strongest base whose zone holds a system, or a point in space; none outside every zone.
        public PirateBase CoverOf(int system) => Strongest(one => InZone(one, system));
        public PirateBase CoverAt(double atX, double atZ) => Strongest(one => ZoneField(one, atX, atZ) <= 0);
        private PirateBase Strongest(Predicate<PirateBase> covers)
        {
            PirateBase best = null;
            foreach (var one in Bases)
                if ((best == null || one.Strength > best.Strength) && covers(one))
                    best = one;
            return best;
        }

        // Average minutes of play between outlaw incidents in a system away from pirates, by
        // Authority 0 to 10; none from 9 up. A day of play is 24 hours.
        private static readonly double[] OutlawMinutes = { 30, 30, 37.5, 45, 52.5, 60, 300, 1440, 10080, 0, 0 };
        private const double PirateFrequency = 3;

        // The chance of an incident in any one minute.
        public static double OutlawChance(int authority, bool pirates)
        {
            double mean = OutlawMinutes[Math.Max(0, Math.Min(10, authority))];
            return mean <= 0 ? 0 : Math.Min(1, (pirates ? PirateFrequency : 1) / mean);
        }

        // Each base keeps one edge for life, so nothing about it needs saving.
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
                var one = Bases[i];
                one.Strength = Math.Min(MaximumStrength, one.Strength + (Gain(one) + one.ClimbPerHour) * CycleSeconds / 3600);
                one.Loot -= one.Loot * ConvertShare;
            }
            for (int i = Incursions.Count - 1; i >= 0; i--)
                if (i < Incursions.Count)
                    Reinforce(Incursions[i], -Incursions[i].DrainPerHour * CycleSeconds / 3600);
            foreach (var one in Bases)
                if (one.Strength >= LaunchStrength && ActiveFor(one) < (one.Strength >= SecondStrength ? 2 : 1))
                    Launch(one);
            ulong state = Roll(2, Cycles);
            if (Next(ref state) < (FreeportCount == 0 ? SpawnChanceWithNone : SpawnChanceWithOne))
                SpawnFreeport();
        }

        private int ActiveFor(PirateBase one)
        {
            int count = 0;
            foreach (var incursion in Incursions)
                if (incursion.Base == one)
                    count++;
            return count;
        }

        public Incursion IncursionAt(int system) => Incursions.Find(incursion => incursion.System == system);

        private bool CanStrike(PirateBase one, int system) =>
            (targets == null || targets[system]) && IncursionAt(system) == null;

        // Starts an Incursion on a system, by default one in the base's zone, or failing that the
        // nearest that can be struck. None when the system is taken or nothing can be struck.
        public Incursion Launch(PirateBase one, int system = -1)
        {
            ulong state = Roll(5, Cycles * 1000 + one.System);
            if (system < 0)
            {
                var choices = new List<int>();
                foreach (int there in ZoneSystems(one))
                    if (CanStrike(one, there))
                        choices.Add(there);
                if (choices.Count > 0)
                    system = choices[(int)(Next(ref state) * choices.Count)];
                else
                    for (int there = 0; there < x.Length; there++)
                        if (CanStrike(one, there) && (system < 0 || Distance(one.System, there) < Distance(one.System, system)))
                            system = there;
                if (system < 0)
                    return null;
            }
            else if (IncursionAt(system) != null)
                return null;
            var incursion = new Incursion
            {
                Base = one, System = system, Force = IncursionForce,
                DrainPerHour = IncursionForce / Between(ref state, IncursionHoursLow, IncursionHoursHigh)
            };
            Incursions.Add(incursion);
            Launched?.Invoke(incursion);
            return incursion;
        }

        // Losses in the fighting bring its end nearer; UniCom's put it off. It can never have more
        // than it started with, and at nothing it is over.
        public void Reinforce(Incursion incursion, double change)
        {
            if (!Incursions.Contains(incursion))
                return;
            incursion.Force = Math.Min(IncursionForce, incursion.Force + change);
            if (incursion.Force <= 1e-6)
                End(incursion);
        }

        // UniCom prevails, and the base pays what it spent to launch.
        private void End(Incursion incursion)
        {
            Incursions.Remove(incursion);
            Ended?.Invoke(incursion);
            int index = Bases.IndexOf(incursion.Base);
            if (index < 0)
                return;
            incursion.Base.Strength -= LaunchCost;
            Settle(index);
        }

        // What UniCom puts up against an Incursion, which follows the system's fixed Authority.
        public static double UniComFigure(int authority) => 25 + 2 * authority;
        // Strength gained each hour from the loot in hand.
        public double Gain(PirateBase one) =>
            GainPerHourMost * one.Loot / (one.Loot + LootForHalfGain) * (1 - one.Strength / MaximumStrength);

        // The pull a base has on a sailing between two systems: nothing unless the straight line
        // between them passes through its zone.
        private double Pull(PirateBase one, int from, int to)
        {
            var zone = ZoneOf(one);
            bool passes = false;
            foreach (var link in zone.Links)
                if (Cross(from, to, link.From, link.To) ||
                    ToLine(x[link.From], z[link.From], from, to) <= zone.Margin ||
                    ToLine(x[link.To], z[link.To], from, to) <= zone.Margin ||
                    ToLine(x[from], z[from], link.From, link.To) <= zone.Margin ||
                    ToLine(x[to], z[to], link.From, link.To) <= zone.Margin)
                {
                    passes = true;
                    break;
                }
            if (!passes)
                return 0;
            double strength = (one.Strength - MinimumStrength) / (MaximumStrength - MinimumStrength);
            return DangerWeakest + (DangerStrongest - DangerWeakest) * strength;
        }
        // How likely a sailing is to be raided, 1 being open space.
        public double Exposure(int from, int to)
        {
            double total = 1;
            foreach (var one in Bases)
                total += Pull(one, from, to);
            return total;
        }

        // Goods taken from a sailing go to the bases whose zones it crosses, by their pull. The
        // open-space share is lost to bandits and accidents.
        public void TakeLoot(int from, int to, double volume)
        {
            double total = Exposure(from, to);
            foreach (var one in Bases)
            {
                double share = volume * Pull(one, from, to) / total;
                one.Loot += share;
                one.Taken += share;
            }
        }

        // Cargo taken from a ship destroyed where the player could see it.
        public void Seize(PirateBase one, double volume)
        {
            one.Loot += volume;
            one.Taken += volume;
        }

        // What a base loses with each of its pirates the player destroys outside an Incursion.
        public const double HuntedCost = .5;

        // True when the loss destroyed a Freeport.
        public bool Hunt(PirateBase one)
        {
            int index = Bases.IndexOf(one);
            if (index < 0)
                return false;
            one.Strength -= HuntedCost;
            return Settle(index);
        }

        // Shrinkage: this share of every delivery to a system inside a zone goes to its base.
        public const double ShrinkageShare = .05;
        public double ShrinkageAt(int system) => CoverOf(system) == null ? 0 : ShrinkageShare;

        public void Skim(int system, double volume)
        {
            var one = CoverOf(system);
            if (one != null)
                Seize(one, volume);
        }

        // Holds a base within its limits, after its strength is cut. A Freeport reduced to the
        // minimum is destroyed; true if it was.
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
            Incursions.RemoveAll(incursion => incursion.Base == one);
            Lost.Insert(0, new LostFreeport { System = one.System, Born = one.Born, Number = one.Number, Died = Cycles * CycleSeconds });
            if (Lost.Count > LostKept)
                Lost.RemoveAt(Lost.Count - 1);
            return true;
        }

        // A new Freeport in one of the empty systems farthest from every other base, usually in
        // the Rim.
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
            ulong state = Roll(3, ++spawned);
            if (rim != null)
            {
                bool outer = Next(ref state) < FreeportRimShare;
                var there = candidates.FindAll(system => rim[system] == outer);
                if (there.Count > 0)
                    candidates = there;
            }
            var room = new double[x.Length];
            foreach (int system in candidates)
            {
                room[system] = double.MaxValue;
                foreach (var one in Bases)
                    room[system] = Math.Min(room[system], Distance(system, one.System));
            }
            candidates.Sort((a, b) => room[a] != room[b] ? room[b].CompareTo(room[a]) : a.CompareTo(b));
            int pool = Math.Min(candidates.Count, Math.Max(5, candidates.Count / 10));

            int pick = candidates[(int)(Next(ref state) * pool)];
            double strength = Between(ref state, StartLow, StartHigh);
            var born = new PirateBase
            {
                System = pick, Strength = strength, Born = Cycles * CycleSeconds, Number = spawned,
                ClimbPerHour = (LaunchStrength - strength) / Between(ref state, FreeportLaunchLow, FreeportLaunchHigh)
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
                Add(text, one.Strength); Add(text, one.ClimbPerHour); Add(text, one.Born); Add(text, one.Known ? 1 : 0);
                Add(text, one.Loot); Add(text, one.Taken); Add(text, one.Number);
                var seen = new List<int>(one.Seen);
                seen.Sort();
                Add(text, seen.Count);
                foreach (int system in seen)
                    Add(text, system);
            }
            Add(text, Lost.Count);
            foreach (var one in Lost)
            {
                Add(text, one.System); Add(text, one.Born); Add(text, one.Died); Add(text, one.Number);
            }
            Add(text, Incursions.Count);
            foreach (var one in Incursions)
            {
                Add(text, Bases.IndexOf(one.Base)); Add(text, one.System); Add(text, one.Force); Add(text, one.DrainPerHour);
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
                {
                    var one = new PirateBase
                    {
                        Haven = (int)Read() == 1, System = ReadSystem(),
                        Strength = Read(), ClimbPerHour = Read(), Born = Read(),
                        Known = version >= 2 && (int)Read() == 1
                    };
                    if (version >= 3)
                    {
                        one.Loot = Read();
                        one.Taken = Read();
                    }
                    if (version >= 6)
                        one.Number = (int)Read();
                    if (version >= 4)
                        for (int seen = (int)Read(); seen > 0; seen--)
                            one.Seen.Add(ReadSystem());
                    // Bases saved when they faded start the climb afresh.
                    if (version < 5)
                    {
                        ulong state = Roll(6, one.System);
                        one.Strength = Math.Max(MinimumStrength, Math.Min(one.Strength, StartHigh));
                        one.ClimbPerHour = one.Haven ? Between(ref state, HavenClimbLow, HavenClimbHigh)
                            : (LaunchStrength - one.Strength) / Between(ref state, FreeportLaunchLow, FreeportLaunchHigh);
                    }
                    bases.Add(one);
                }
                var lost = new List<LostFreeport>();
                for (int n = (int)Read(); n > 0; n--)
                    lost.Add(new LostFreeport { System = ReadSystem(), Born = Read(), Died = Read(),
                        Number = version >= 6 ? (int)Read() : 0 });
                var incursions = new List<Incursion>();
                if (version >= 5)
                    for (int n = (int)Read(); n > 0; n--)
                        incursions.Add(new Incursion
                        {
                            Base = bases[(int)Read()], System = ReadSystem(), Force = Read(), DrainPerHour = Read()
                        });
                if (next != parts.Length || cycles < 0)
                    return false;
                // Saves from before Freeports were numbered: the latest numbers are handed out again.
                if (version < 6)
                {
                    int number = count;
                    foreach (var one in bases)
                        if (!one.Haven)
                            one.Number = number--;
                    for (int i = 0; i < lost.Count; i++)
                    {
                        var gone = lost[i];
                        gone.Number = number--;
                        lost[i] = gone;
                    }
                }
                // A Freeport saved where one may no longer be is dropped, and its Incursion with it.
                incursions.RemoveAll(one => !one.Base.Haven && !empty[one.Base.System]);
                bases.RemoveAll(one => !one.Haven && !empty[one.System]);
                Cycles = cycles;
                spawned = count;
                Bases.Clear();
                Bases.AddRange(bases);
                Lost.Clear();
                Lost.AddRange(lost);
                Incursions.Clear();
                Incursions.AddRange(incursions);
                return true;
            }
            catch (Exception error) when (error is FormatException || error is IndexOutOfRangeException || error is ArgumentOutOfRangeException || error is OverflowException)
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
