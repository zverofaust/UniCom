using System;
using System.Globalization;
using System.Text;

namespace UniCom.Prototype
{
    // Records where the player's credits come from and go, against time played.
    // No Unity code here; the game's side is in EarningsPanel.cs. See Design/Economy.md.
    // Saves store these by name, so the order may change but a rename loses the old figures.
    internal enum EarningsKind
    {
        // Work and other income.
        Freight,
        // The goods bought for these are counted under Trading.
        Procurement,
        Trading,
        Surrenders,
        Robbery,
        Assistance,
        // Spending.
        Ships,
        Modules,
        Upgrades,
        Repairs,
        Consumables,
        Bribes,
        // Losses.
        Taken,
        Destroyed
    }

    internal sealed class EarningsPeriod
    {
        internal static readonly int KindCount = Enum.GetValues(typeof(EarningsKind)).Length;

        internal double Seconds;
        // Time on autopilot, at R-Drive or in a bridge or wormhole transit.
        internal double TravelSeconds;
        // True once a developer tool that distorts the figures was used.
        internal bool DevtoolsUsed;
        internal readonly long[] In = new long[KindCount];
        internal readonly long[] Out = new long[KindCount];

        internal long Net(EarningsKind kind) => In[(int)kind] - Out[(int)kind];

        // Work, trading profit and other income. Trading can be negative while cargo is unsold.
        internal long Earned => Sum(EarningsKind.Freight, EarningsKind.Assistance);

        // Negative or zero unless a ship was traded down.
        internal long Spending => Sum(EarningsKind.Ships, EarningsKind.Bribes);

        internal long Losses => Sum(EarningsKind.Taken, EarningsKind.Destroyed);

        internal long Total => Earned + Spending + Losses;

        internal double PerHour(long amount) => Seconds < 1 ? 0 : amount * 3600.0 / Seconds;

        // Positive amounts are credits received, negative amounts are credits paid or lost.
        internal void Record(EarningsKind kind, long amount)
        {
            if (amount > 0) In[(int)kind] = Add(In[(int)kind], amount);
            else if (amount < 0) Out[(int)kind] = Add(Out[(int)kind], amount == long.MinValue ? long.MaxValue : -amount);
        }

        internal void Clear()
        {
            Seconds = TravelSeconds = 0;
            DevtoolsUsed = false;
            Array.Clear(In, 0, In.Length);
            Array.Clear(Out, 0, Out.Length);
        }

        private long Sum(EarningsKind first, EarningsKind last)
        {
            long total = 0;
            for (int i = (int)first; i <= (int)last; i++) total += In[i] - Out[i];
            return total;
        }

        private static long Add(long a, long b) => a > long.MaxValue - b ? long.MaxValue : a + b;
    }

    internal sealed class EarningsLedger
    {
        // Everything since recording began for this pilot.
        internal readonly EarningsPeriod Total = new EarningsPeriod();
        // Since the owner last pressed Start New Measurement.
        internal readonly EarningsPeriod Measurement = new EarningsPeriod();

        internal void Record(EarningsKind kind, long amount)
        {
            Total.Record(kind, amount);
            Measurement.Record(kind, amount);
        }

        internal void Tick(double seconds, bool travelling, bool devtools)
        {
            Tick(Total, seconds, travelling, devtools);
            Tick(Measurement, seconds, travelling, devtools);
        }

        internal void MarkDevtools() => Total.DevtoolsUsed = Measurement.DevtoolsUsed = true;

        internal void Clear()
        {
            Total.Clear();
            Measurement.Clear();
        }

        // Plain text for pasting elsewhere.
        internal static string Report(EarningsPeriod period, string title)
        {
            var text = new StringBuilder();
            text.AppendLine("UniCom earnings: " + title);
            text.AppendLine("Time played " + Duration(period.Seconds) + ", of which travelling " + Duration(period.TravelSeconds));
            if (period.DevtoolsUsed) text.AppendLine("Developer tools were used, so these figures are not a fair test.");
            text.AppendLine("Source | Received | Paid | Net | Net per hour");
            for (int i = 0; i < EarningsPeriod.KindCount; i++)
            {
                var kind = (EarningsKind)i;
                text.AppendLine(kind + " | " + Number(period.In[i]) + " | " + Number(period.Out[i]) + " | " +
                    Number(period.Net(kind)) + " | " + Number((long)period.PerHour(period.Net(kind))));
            }
            Line(text, period, "Earned", period.Earned);
            Line(text, period, "Spending", period.Spending);
            Line(text, period, "Losses", period.Losses);
            Line(text, period, "Overall", period.Total);
            return text.ToString();
        }

        internal static string Duration(double seconds)
        {
            long whole = (long)Math.Max(0, seconds);
            return (whole / 3600).ToString(CultureInfo.InvariantCulture) + "h " + (whole / 60 % 60).ToString("00", CultureInfo.InvariantCulture) + "m";
        }

        internal static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private static void Line(StringBuilder text, EarningsPeriod period, string name, long amount) =>
            text.AppendLine(name + ": " + Number(amount) + " (" + Number((long)period.PerHour(amount)) + " per hour)");

        private static void Tick(EarningsPeriod period, double seconds, bool travelling, bool devtools)
        {
            period.Seconds += seconds;
            if (travelling) period.TravelSeconds += seconds;
            if (devtools) period.DevtoolsUsed = true;
        }
    }
}
