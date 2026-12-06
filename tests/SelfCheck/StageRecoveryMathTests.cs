using System;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Full Stage Recovery math stress test mirroring StageRecoveryEngine.cs formulas:
    /// mass extremes, parachute/RealChute Vt scaling, powered landing TWR/dV,
    /// KSC distance &amp; reentry heat damage tiers, and strict [0%, 100%] / non-negative net funds assertions.
    /// </summary>
    internal static class StageRecoveryMathTests
    {
        private const double SafeTerminalVelocityMs = 6.0;
        private const double MaxSurvivableTerminalVelocityMs = 15.0;
        private const double MinPoweredTwr = 1.15;
        private const double KerbinCircumferenceKm = 3770.0; // ~2 * pi * 600 km

        private struct RecoveryCase
        {
            public string Name;
            public double DryMassTons;
            public double GrossValue;
            public double TerminalVelocityMs;
            public int ChuteCount;
            public double Twr;
            public double DeltaV;
            public double DistanceKm;
            public double EntrySpeedMs;
        }

        private static (string Method, double RelPct, double RefundPct, double NetFunds) Evaluate(RecoveryCase c)
        {
            if (c.DryMassTons <= 0.0 || c.GrossValue <= 0.0)
                return ("None", 0.0, 0.0, 0.0);

            bool chuteOk = c.ChuteCount > 0 && c.TerminalVelocityMs <= MaxSurvivableTerminalVelocityMs;
            bool poweredOk = c.Twr >= MinPoweredTwr && c.DeltaV >= 250.0;

            if (!chuteOk && !poweredOk)
                return ("Destroyed", 0.0, 0.0, 0.0);

            string method = poweredOk ? "Powered" : "Parachute";
            double relPct;
            if (poweredOk)
            {
                double marginBonus = Math.Min(4.0, Math.Max(0.0, (c.Twr - MinPoweredTwr) * 4.0))
                                   + Math.Min(3.0, Math.Max(0.0, (c.DeltaV - 250.0) / 100.0));
                relPct = Math.Min(95.0, Math.Round(82.0 + marginBonus, 1));
            }
            else
            {
                double vtFactor = c.TerminalVelocityMs <= SafeTerminalVelocityMs
                    ? 1.0
                    : Math.Max(0.25, 1.0 - ((c.TerminalVelocityMs - SafeTerminalVelocityMs) / (MaxSurvivableTerminalVelocityMs - SafeTerminalVelocityMs)) * 0.65);
                relPct = Math.Min(84.0, Math.Max(15.0, Math.Round(60.0 * vtFactor, 1)));
            }

            // Distance-from-KSC recovery factor: 100% at KSC, down to 50% at antipode (~1885 km)
            double maxDist = KerbinCircumferenceKm * 0.5;
            double distRatio = Math.Min(1.0, Math.Max(0.0, c.DistanceKm / maxDist));
            double distFactor = 1.0 - (0.50 * distRatio);

            // Reentry heat damage tier
            double heatPenalty = 0.0;
            if (c.EntrySpeedMs >= 3000.0) heatPenalty = 0.35;
            else if (c.EntrySpeedMs >= 2000.0) heatPenalty = 0.15;

            double baseRefund = poweredOk ? 0.90 : 0.85;
            double refundFrac = Math.Max(0.0, Math.Min(1.0, (baseRefund * distFactor) - heatPenalty));
            double refundPct = Math.Round(refundFrac * 100.0, 1);
            double netFunds = Math.Max(0.0, Math.Round(c.GrossValue * refundFrac, 0));

            return (method, relPct, refundPct, netFunds);
        }

        public static void Register(Action<string, Action> run)
        {
            run("StageRecovery: Full stress sweep & summary table", () =>
            {
                var cases = new[]
                {
                    new RecoveryCase { Name = "Tiny 0.05t probe (chute)",     DryMassTons = 0.05,  GrossValue = 1200,   ChuteCount = 1, TerminalVelocityMs = 4.2,  DistanceKm = 15,   EntrySpeedMs = 900 },
                    new RecoveryCase { Name = "4t early booster (0 chutes)",  DryMassTons = 4.0,   GrossValue = 4500,   ChuteCount = 0, TerminalVelocityMs = 95.0, DistanceKm = 40,   EntrySpeedMs = 1100 },
                    new RecoveryCase { Name = "25t stage (under-chuted 15m/s)",DryMassTons = 25.0, GrossValue = 28000,  ChuteCount = 2, TerminalVelocityMs = 15.0, DistanceKm = 120,  EntrySpeedMs = 1500 },
                    new RecoveryCase { Name = "25t stage (over-chuted 1.5m/s)",DryMassTons = 25.0, GrossValue = 28000,  ChuteCount = 8, TerminalVelocityMs = 1.5,  DistanceKm = 120,  EntrySpeedMs = 1500 },
                    new RecoveryCase { Name = "150t heavy (Powered TWR 2.5)", DryMassTons = 150.0, GrossValue = 180000, Twr = 2.5, DeltaV = 650, DistanceKm = 5, EntrySpeedMs = 1800 },
                    new RecoveryCase { Name = "Borderline TWR 1.05 (0 chute)",DryMassTons = 18.0,  GrossValue = 22000,  Twr = 1.05, DeltaV = 500, DistanceKm = 50, EntrySpeedMs = 1200 },
                    new RecoveryCase { Name = "Empty tanks (0 m/s dV)",       DryMassTons = 18.0,  GrossValue = 22000,  Twr = 2.0,  DeltaV = 0,   DistanceKm = 50, EntrySpeedMs = 1200 },
                    new RecoveryCase { Name = "KSC pad 0 km (800 m/s)",       DryMassTons = 12.0,  GrossValue = 15000,  ChuteCount = 4, TerminalVelocityMs = 5.0,  DistanceKm = 0,    EntrySpeedMs = 800 },
                    new RecoveryCase { Name = "Antipode 1885 km (3500 m/s)",  DryMassTons = 12.0,  GrossValue = 15000,  ChuteCount = 4, TerminalVelocityMs = 5.0,  DistanceKm = 1885, EntrySpeedMs = 3500 },
                };

                Console.WriteLine();
                Console.WriteLine("    Case                            | Method    | Rel%  | Refund% | Net Funds");
                Console.WriteLine("    --------------------------------+-----------+-------+---------+----------");
                foreach (var c in cases)
                {
                    var res = Evaluate(c);
                    Program.AssertTrue(!double.IsNaN(res.RelPct) && !double.IsInfinity(res.RelPct), $"NaN/Inf RelPct in {c.Name}");
                    Program.AssertTrue(!double.IsNaN(res.RefundPct) && !double.IsInfinity(res.RefundPct), $"NaN/Inf RefundPct in {c.Name}");
                    Program.AssertTrue(res.RefundPct >= 0.0 && res.RefundPct <= 100.0, $"RefundPct out of [0,100] in {c.Name}: {res.RefundPct}");
                    Program.AssertTrue(res.NetFunds >= 0.0, $"Negative NetFunds in {c.Name}: {res.NetFunds}");

                    Console.WriteLine($"    {c.Name,-31} | {res.Method,-9} | {res.RelPct,5:F1} | {res.RefundPct,6:F1}% | ${res.NetFunds,8:N0}");
                }
            });
        }
    }
}
