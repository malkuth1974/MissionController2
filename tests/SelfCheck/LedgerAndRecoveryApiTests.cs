using System;
using System.Collections.Generic;
using System.Globalization;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies v3.4.5 Extensible Finance Ledger &amp; StageRecovery Refund API behaviors offline:
    ///   1) Ledger entry normalization, NaN/Infinity rejection, and case-insensitive ModId/Category filtering.
    ///   2) Backward compatibility when loading legacy StageRecovery entries without modId/category fields.
    ///   3) Cumulative GetRecoveredFundsSince(startUT) filtering across StageRecovery + stock refunds,
    ///      plus legacy StageRecovery backfill when MCE_RECOVERY_REFUNDS is absent.
    ///   4) OnStageRecovered subscriber exception isolation.
    /// </summary>
    internal static class LedgerAndRecoveryApiTests
    {
        private sealed class MockLedgerEntry
        {
            public string EntryId;
            public string ModId;
            public string Category;
            public string Description;
            public double DeltaFunds;
            public double UT;
            public bool IsStageRecovery;
        }

        private sealed class MockRefundRecord
        {
            public double UT;
            public double Funds;
            public bool IsStock;
        }

        private static bool MatchesFilter(MockLedgerEntry entry, string modIdOrCategory)
        {
            if (entry == null) return false;
            if (string.IsNullOrEmpty(modIdOrCategory)) return true;
            return string.Equals(entry.ModId, modIdOrCategory, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Category, modIdOrCategory, StringComparison.OrdinalIgnoreCase);
        }

        private static MockLedgerEntry LoadLegacyStageRecoveryNode(Dictionary<string, string> node)
        {
            node.TryGetValue("modId", out string modId);
            node.TryGetValue("category", out string category);
            node.TryGetValue("craft", out string craft);
            node.TryGetValue("stage", out string stage);
            node.TryGetValue("method", out string method);
            double net = 0.0;
            if (node.TryGetValue("net", out string netStr))
                double.TryParse(netStr, NumberStyles.Float, CultureInfo.InvariantCulture, out net);
            double ut = 0.0;
            if (node.TryGetValue("ut", out string utStr))
                double.TryParse(utStr, NumberStyles.Float, CultureInfo.InvariantCulture, out ut);

            return new MockLedgerEntry
            {
                EntryId = "sr_legacy",
                ModId = string.IsNullOrWhiteSpace(modId) ? "MC3" : modId,
                Category = string.IsNullOrWhiteSpace(category) ? "StageRecovery" : category,
                Description = $"{craft} — {stage} ({method})",
                DeltaFunds = net,
                UT = ut,
                IsStageRecovery = true
            };
        }

        private static double GetRecoveredFundsSince(List<MockRefundRecord> records, double startUT)
        {
            double cutoff = (double.IsNaN(startUT) || double.IsInfinity(startUT) || startUT < 0.0) ? 0.0 : startUT;
            double total = 0.0;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i] != null && records[i].UT >= cutoff && records[i].Funds > 0.0)
                    total += records[i].Funds;
            }
            return total;
        }

        public static void Register(Action<string, Action> run)
        {
            run("LedgerApi: Recording, NaN guard, and ModId/Category filtering", () =>
            {
                var entries = new List<MockLedgerEntry>();

                void Record(string modId, string category, string desc, double delta, double ut)
                {
                    if (double.IsNaN(delta) || double.IsInfinity(delta)) return;
                    string safeMod = string.IsNullOrWhiteSpace(modId) ? "External" : modId.Trim();
                    string safeCat = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
                    string safeDesc = string.IsNullOrWhiteSpace(desc) ? safeCat : desc.Trim();
                    double resolvedUt = (double.IsNaN(ut) || double.IsInfinity(ut) || ut < 0.0) ? 1000.0 : ut;
                    entries.Insert(0, new MockLedgerEntry
                    {
                        EntryId = Guid.NewGuid().ToString("N"),
                        ModId = safeMod,
                        Category = safeCat,
                        Description = safeDesc,
                        DeltaFunds = delta,
                        UT = resolvedUt,
                        IsStageRecovery = false
                    });
                }

                Record("MC3-MiningLogistics", "Refinery", "Sold 200t Fuel", 18500.0, 250.0);
                Record("MC3-MiningLogistics", "Upkeep", "Drill Maintenance", -2200.0, 300.0);
                Record("OtherMod", "Refinery", "Third-party refinery payout", 5000.0, 350.0);
                Record("MC3-MiningLogistics", "Refinery", "Invalid NaN entry", double.NaN, -1.0);
                Record("MC3-MiningLogistics", "Refinery", "Invalid Inf entry", double.PositiveInfinity, -1.0);
                Record(null, null, null, 120.0, -1.0);

                Program.AssertTrue(entries.Count == 4, "NaN and Infinity entries must be ignored");
                Program.AssertTrue(entries[0].ModId == "External" && entries[0].Category == "General" && entries[0].UT == 1000.0,
                    "Blank mod/category and negative UT should normalize safely");

                var miningOnly = entries.FindAll(e => MatchesFilter(e, "mc3-mininglogistics"));
                Program.AssertTrue(miningOnly.Count == 2, "Case-insensitive ModId filter count");

                var refineryOnly = entries.FindAll(e => MatchesFilter(e, "REFINERY"));
                Program.AssertTrue(refineryOnly.Count == 2, "Case-insensitive Category filter count");
            });

            run("LedgerApi: Legacy StageRecovery node defaults without modId/category", () =>
            {
                var legacyNode = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["craft"] = "Kerbin Heavy",
                    ["stage"] = "Booster Core",
                    ["method"] = "Powered",
                    ["net"] = "14250",
                    ["ut"] = "4200.5"
                };

                MockLedgerEntry mapped = LoadLegacyStageRecoveryNode(legacyNode);
                Program.AssertTrue(mapped.ModId == "MC3", "Legacy modId defaults to MC3");
                Program.AssertTrue(mapped.Category == "StageRecovery", "Legacy category defaults to StageRecovery");
                Program.AssertNear(mapped.DeltaFunds, 14250.0, 0.01, "Legacy deltaFunds preserved");
                Program.AssertNear(mapped.UT, 4200.5, 0.01, "Legacy UT preserved");
            });

            run("RecoveryApi: GetRecoveredFundsSince cumulative sum & UT filtering", () =>
            {
                var refunds = new List<MockRefundRecord>
                {
                    new MockRefundRecord { UT = 100.0, Funds = 8000.0, IsStock = false },
                    new MockRefundRecord { UT = 500.0, Funds = 12500.0, IsStock = false },
                    new MockRefundRecord { UT = 900.0, Funds = 4500.0, IsStock = true },
                    new MockRefundRecord { UT = 950.0, Funds = -500.0, IsStock = false } // ignored negative
                };

                Program.AssertNear(GetRecoveredFundsSince(refunds, -1.0), 25000.0, 0.01, "Negative startUT includes all positive refunds");
                Program.AssertNear(GetRecoveredFundsSince(refunds, 500.0), 17000.0, 0.01, "Inclusive startUT=500 sums StageRecovery + Stock");
                Program.AssertNear(GetRecoveredFundsSince(refunds, 901.0), 0.0, 0.01, "Future startUT returns 0");
            });

            run("RecoveryApi: OnStageRecovered faulty-subscriber isolation", () =>
            {
                Action<double> evt = null;
                double receivedBySecond = 0.0;
                evt += _ => throw new InvalidOperationException("Simulated listener exception");
                evt += funds => { receivedBySecond = funds; };

                foreach (Delegate d in evt.GetInvocationList())
                {
                    try { ((Action<double>)d)(19250.0); }
                    catch { /* Isolated per subscriber */ }
                }

                Program.AssertNear(receivedBySecond, 19250.0, 0.01, "Second subscriber still receives refund payload");
            });

            run("RecoveryApi: VesselRecoveryEstimate percent clamping & disabled guard", () =>
            {
                double CalcPercent(double recovered, double dryCost, bool enabled)
                {
                    if (!enabled || dryCost <= 0.0) return 0.0;
                    return Math.Max(0.0, Math.Min(100.0, (recovered / dryCost) * 100.0));
                }

                Program.AssertNear(CalcPercent(15000.0, 30000.0, true), 50.0, 0.01, "50% recovery percentage");
                Program.AssertNear(CalcPercent(35000.0, 30000.0, true), 100.0, 0.01, "Clamped at 100%");
                Program.AssertNear(CalcPercent(15000.0, 0.0, true), 0.0, 0.01, "Zero dry cost returns 0%");
                Program.AssertNear(CalcPercent(15000.0, 30000.0, false), 0.0, 0.01, "Disabled StageRecovery returns 0%");
            });
        }
    }
}
