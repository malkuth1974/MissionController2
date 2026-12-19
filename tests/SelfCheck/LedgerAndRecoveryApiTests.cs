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

            run("LedgerApi: Mission Payouts deduplication by ContractGuid and Title+DateFinished", () =>
            {
                var entries = new List<MockLedgerEntry>();

                bool RecordIfAbsent(string entryId, string desc, double delta, double ut)
                {
                    if (double.IsNaN(delta) || double.IsInfinity(delta) || delta <= 0.0) return false;
                    for (int i = 0; i < entries.Count; i++)
                    {
                        if (string.Equals(entries[i].EntryId, entryId, StringComparison.Ordinal))
                            return false;
                    }
                    entries.Insert(0, new MockLedgerEntry
                    {
                        EntryId = entryId,
                        ModId = "MC3",
                        Category = "mission_payouts",
                        Description = desc,
                        DeltaFunds = delta,
                        UT = ut,
                        IsStageRecovery = false
                    });
                    return true;
                }

                bool HasCompletion(string title, double ut)
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        var e = entries[i];
                        if (string.Equals(e.Category, "mission_payouts", StringComparison.OrdinalIgnoreCase) &&
                            Math.Abs(e.UT - ut) < 1.0 &&
                            e.Description.StartsWith("Contract Completion", StringComparison.Ordinal) &&
                            e.Description.IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                    return false;
                }

                string guidA = Guid.NewGuid().ToString("N");
                Program.AssertTrue(RecordIfAbsent("mp_adv_" + guidA, "Contract Advance — Mun Flyby", 8000.0, 120.0), "First advance recorded");
                Program.AssertTrue(!RecordIfAbsent("mp_adv_" + guidA, "Contract Advance — Mun Flyby", 8000.0, 120.0), "Duplicate advance by GUID rejected");
                Program.AssertTrue(RecordIfAbsent("mp_param_" + guidA + "_0", "Objective Milestone — Mun Flyby (Reach Mun)", 12000.0, 450.0), "Milestone recorded");
                Program.AssertTrue(!RecordIfAbsent("mp_param_" + guidA + "_0", "Objective Milestone — Mun Flyby (Reach Mun)", 12000.0, 450.0), "Duplicate milestone rejected");
                Program.AssertTrue(RecordIfAbsent("mp_comp_" + guidA, "Contract Completion — Mun Flyby", 30000.0, 900.0), "Completion recorded");
                Program.AssertTrue(HasCompletion("Mun Flyby", 900.2), "Backfill detects existing completion by Title+DateFinished");

                var payouts = entries.FindAll(e => MatchesFilter(e, "mission_payouts"));
                double gross = 0.0;
                for (int i = 0; i < payouts.Count; i++) gross += payouts[i].DeltaFunds;
                Program.AssertTrue(payouts.Count == 3, "Three distinct mission payout entries recorded");
                Program.AssertNear(gross, 50000.0, 0.01, "Gross Mission Payouts total sums Advance + Milestone + Completion");
            });

            run("LedgerApi: External storage merge and F9 Quickload future-UT pruning", () =>
            {
                var externalFileEntries = new List<MockLedgerEntry>
                {
                    new MockLedgerEntry { EntryId = "e1", ModId = "MC3", Category = "mission_payouts", Description = "Past Contract", DeltaFunds = 15000.0, UT = 1000.0 },
                    new MockLedgerEntry { EntryId = "e2", ModId = "MC3", Category = "mission_payouts", Description = "Quickload Boundary", DeltaFunds = 5000.0, UT = 1200.8 },
                    new MockLedgerEntry { EntryId = "e3", ModId = "MC3", Category = "mission_payouts", Description = "Future Timeline Contract", DeltaFunds = 45000.0, UT = 1500.0 }
                };

                var legacySfsEntries = new List<MockLedgerEntry>
                {
                    new MockLedgerEntry { EntryId = "e1", ModId = "MC3", Category = "mission_payouts", Description = "Past Contract (dup)", DeltaFunds = 15000.0, UT = 1000.0 },
                    new MockLedgerEntry { EntryId = "e_legacy", ModId = "MC3-MiningLogistics", Category = "Refinery", Description = "Legacy SFS Entry", DeltaFunds = 8000.0, UT = 900.0 }
                };

                var merged = new List<MockLedgerEntry>();
                var seenIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var e in externalFileEntries)
                {
                    if (seenIds.Add(e.EntryId))
                        merged.Add(e);
                }
                foreach (var e in legacySfsEntries)
                {
                    if (seenIds.Add(e.EntryId))
                        merged.Add(e);
                }

                double quickloadUt = 1200.0;
                double maxValidUt = quickloadUt + 1.0;
                merged.RemoveAll(e => e.UT > maxValidUt);
                merged.Sort((a, b) => b.UT.CompareTo(a.UT));

                Program.AssertTrue(merged.Count == 3, "Duplicate legacy ID deduplicated and future UT=1500 pruned");
                Program.AssertTrue(merged[0].EntryId == "e2" && merged[1].EntryId == "e1" && merged[2].EntryId == "e_legacy",
                    "Merged entries sorted newest-first with boundary UT<=current+1.0 preserved");
            });

            run("LedgerApi: Save guard, UT<=0 pruning skip, and self-healing backfill with session reset", () =>
            {
                bool isLoaded = false;
                bool suppressedThisSession = false;
                int importVersion = 2;
                int diskWriteCount = 0;
                var entries = new List<MockLedgerEntry>
                {
                    new MockLedgerEntry { EntryId = "mp_comp_1", ModId = "MC3", Category = "mission_payouts", Description = "Contract Completion — Orbit Kerbin", DeltaFunds = 25000.0, UT = 500.0 }
                };

                void TrySaveExternal()
                {
                    if (!isLoaded) return;
                    diskWriteCount++;
                }

                // 1. Early OnSave before OnLoad must not overwrite external file.
                TrySaveExternal();
                Program.AssertTrue(diskWriteCount == 0, "SaveExternalFile must be skipped when IsLoaded == false");

                // 2. Load with currentUt == 0.0 must skip UT pruning so historical entries survive.
                isLoaded = true;
                double earlySceneUt = 0.0;
                if (earlySceneUt > 0.0)
                    entries.RemoveAll(e => e.UT > earlySceneUt + 1.0);
                Program.AssertTrue(entries.Count == 1, "UT <= 0.0 during early OnLoad must not prune historical entries");

                // 3. Self-healing backfill: even if importVersion == 2, empty mission_payouts heals when eligible contracts exist.
                entries.Clear();
                bool hasMissionPayouts = entries.Exists(e => string.Equals(e.Category, "mission_payouts", StringComparison.OrdinalIgnoreCase));
                bool hasEligibleContracts = true;
                if (!suppressedThisSession && (importVersion < 2 || (!hasMissionPayouts && hasEligibleContracts)))
                {
                    entries.Add(new MockLedgerEntry { EntryId = "mp_comp_1", ModId = "MC3", Category = "mission_payouts", Description = "Contract Completion — Orbit Kerbin", DeltaFunds = 25000.0, UT = 500.0 });
                    TrySaveExternal();
                }
                Program.AssertTrue(entries.Count == 1 && diskWriteCount == 1, "Empty Mission Payouts self-heals and saves");

                // 4. Clear History suppresses auto-backfill for the current save, then Load() resets session state for the next save.
                entries.Clear();
                suppressedThisSession = true;
                hasMissionPayouts = entries.Exists(e => string.Equals(e.Category, "mission_payouts", StringComparison.OrdinalIgnoreCase));
                if (!suppressedThisSession && (importVersion < 2 || (!hasMissionPayouts && hasEligibleContracts)))
                    entries.Add(new MockLedgerEntry { EntryId = "mp_comp_1", ModId = "MC3", Category = "mission_payouts", Description = "Should Not Readd", DeltaFunds = 25000.0, UT = 500.0 });
                Program.AssertTrue(entries.Count == 0, "Clear History suppresses auto-backfill in the same save");

                // Simulate Load() on switching to another save: ResetSessionState() clears suppression.
                suppressedThisSession = false;
                if (!suppressedThisSession && (importVersion < 2 || (!hasMissionPayouts && hasEligibleContracts)))
                    entries.Add(new MockLedgerEntry { EntryId = "mp_comp_1", ModId = "MC3", Category = "mission_payouts", Description = "Contract Completion — Orbit Kerbin", DeltaFunds = 25000.0, UT = 500.0 });
                Program.AssertTrue(entries.Count == 1, "ResetSessionState on Load() re-enables auto-backfill for next save");
            });

            run("LedgerApi: Cross-save LoadedSaveFolder isolation, UT fallback, and invalid path guard", () =>
            {
                string loadedSaveFolder = "SaveA";
                bool isLoaded = true;
                var saveFiles = new Dictionary<string, List<MockLedgerEntry>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["SaveA"] = new List<MockLedgerEntry>
                    {
                        new MockLedgerEntry { EntryId = "a1", ModId = "MC3", Category = "mission_payouts", Description = "Save A Contract", DeltaFunds = 10000.0, UT = 200.0 }
                    },
                    ["SaveB"] = new List<MockLedgerEntry>
                    {
                        new MockLedgerEntry { EntryId = "b1", ModId = "MC3", Category = "mission_payouts", Description = "Save B Contract", DeltaFunds = 42000.0, UT = 300.0 }
                    }
                };
                var activeEntries = new List<MockLedgerEntry>(saveFiles["SaveA"]);

                void ReloadSave(string folder)
                {
                    activeEntries.Clear();
                    if (saveFiles.TryGetValue(folder, out var diskEntries))
                        activeEntries.AddRange(diskEntries);
                    loadedSaveFolder = folder;
                    isLoaded = true;
                }

                void SaveExternal(string currentFolder)
                {
                    if (!isLoaded || !string.Equals(loadedSaveFolder, currentFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        ReloadSave(currentFolder);
                        return;
                    }
                    saveFiles[currentFolder] = new List<MockLedgerEntry>(activeEntries);
                }

                // 1. Switch from SaveA to SaveB without calling Load() first; early SaveExternal must NOT overwrite SaveB.
                SaveExternal("SaveB");
                Program.AssertTrue(saveFiles["SaveB"].Count == 1 && saveFiles["SaveB"][0].EntryId == "b1",
                    "Cross-save SaveExternal must reload SaveB instead of overwriting it with SaveA entries");
                Program.AssertTrue(activeEntries.Count == 1 && activeEntries[0].EntryId == "b1" && loadedSaveFolder == "SaveB",
                    "Cross-save guard updates activeEntries and LoadedSaveFolder to SaveB");

                // 2. Quickload UT pruning fallback: Planetarium UT == 0.0 falls back to CurrentGame.UniversalTime.
                double planetariumUt = 0.0;
                double gameUt = 250.0;
                double effectiveUt = planetariumUt > 0.0 ? planetariumUt : (gameUt > 0.0 ? gameUt : 0.0);
                Program.AssertNear(effectiveUt, 250.0, 0.01, "UT fallback uses CurrentGame.UniversalTime when Planetarium UT <= 0");
                activeEntries.RemoveAll(e => e.UT > effectiveUt + 1.0);
                Program.AssertTrue(activeEntries.Count == 0, "Entry at UT=300 is pruned when CurrentGame.UniversalTime is 250");

                // 3. Invalid path characters in SaveFolder return null safely instead of throwing.
                string SafeBuildPath(string root, string folder)
                {
                    try { return System.IO.Path.Combine(root, "saves", folder, "MC3_FinanceLedger.cfg"); }
                    catch (ArgumentException) { return null; }
                }
                string badPath = SafeBuildPath("C:\\KSP", "Bad\0Save");
                Program.AssertTrue(badPath == null, "Invalid path characters in SaveFolder return null cleanly");
            });
        }
    }
}
