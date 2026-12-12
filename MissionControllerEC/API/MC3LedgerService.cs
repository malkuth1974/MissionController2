using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Internal persistence, filtering, and refund-tracking store backing <see cref="MC3Api"/>'s
    /// extensible Finance Ledger and StageRecovery refund queries.
    /// </summary>
    internal static class MC3LedgerService
    {
        internal const string DefaultCoreModId = "MC3";
        internal const string DefaultStageRecoveryCategory = "StageRecovery";
        internal const string MissionPayoutsCategory = "mission_payouts";

        private const string LedgerNodeName = "MCE_LEDGER_ENTRIES";
        private const string RefundsNodeName = "MCE_RECOVERY_REFUNDS";
        private const string ExternalFileName = "MC3_FinanceLedger.cfg";
        private const string ExternalRootNodeName = "MC3_FINANCE_LEDGER";
        private const string FinishedContractsImportedKey = "finishedContractsImported";
        private const string FinishedContractsImportVersionKey = "finishedContractsImportVersion";
        internal const int CurrentFinishedImportVersion = 2;
        private const double QuickloadPruneToleranceSeconds = 1.0;
        private const int MaxExternalLedgerEntries = 500;
        private const int MaxRefundRecords = 500;

        private sealed class RefundRecord
        {
            public double UT;
            public double Funds;
            public bool IsStock;
        }

        private static readonly List<MC3LedgerEntry> ExternalEntries = new List<MC3LedgerEntry>();
        private static readonly List<MC3LedgerTab> RegisteredTabs = new List<MC3LedgerTab>();
        private static readonly List<RefundRecord> RefundRecords = new List<RefundRecord>();

        // Deduplicates stock recovery callbacks if KSP triggers multiple notifications for one recovery.
        private static string lastStockRecoveryKey = string.Empty;
        private static double lastStockRecoveryUt = -1.0;
        private static bool loggedLedgerTabOverflowWarning;

        internal static bool FinishedContractsImported { get; set; }
        internal static int FinishedContractsImportVersion { get; set; }
        internal static bool IsLoaded { get; private set; }

        internal static bool HasExternalLedgerContent =>
            ExternalEntries.Count > 0 || RegisteredTabs.Count > 0;

        internal static void ClearExternalEntries()
        {
            ExternalEntries.Clear();
        }

        internal static bool HasMissionPayoutEntries()
        {
            for (int i = 0; i < ExternalEntries.Count; i++)
            {
                MC3LedgerEntry e = ExternalEntries[i];
                if (e != null && string.Equals(e.Category, MissionPayoutsCategory, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        internal static void ClearMissionPayouts()
        {
            for (int i = ExternalEntries.Count - 1; i >= 0; i--)
            {
                MC3LedgerEntry e = ExternalEntries[i];
                if (e != null && string.Equals(e.Category, MissionPayoutsCategory, StringComparison.OrdinalIgnoreCase))
                    ExternalEntries.RemoveAt(i);
            }
        }

        internal static void ClearAllForTestsOrReset()
        {
            ExternalEntries.Clear();
            RefundRecords.Clear();
            FinishedContractsImported = false;
            FinishedContractsImportVersion = 0;
            IsLoaded = false;
            lastStockRecoveryKey = string.Empty;
            lastStockRecoveryUt = -1.0;
        }

        // =====================================================================
        // Ledger Entry Recording & Querying
        // =====================================================================
        internal static void RecordEntry(string modId, string category, string description, double deltaFunds, double ut)
        {
            RecordEntryWithId(null, modId, category, description, deltaFunds, ut, false);
        }

        internal static bool RecordEntryIfAbsent(string entryId, string modId, string category, string description, double deltaFunds, double ut)
        {
            return RecordEntryWithId(entryId, modId, category, description, deltaFunds, ut, true);
        }

        internal static bool HasEntryById(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                return false;

            string target = entryId.Trim();
            for (int i = 0; i < ExternalEntries.Count; i++)
            {
                MC3LedgerEntry e = ExternalEntries[i];
                if (e != null && string.Equals(e.EntryId, target, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        internal static bool HasMissionPayoutCompletion(string contractTitle, double utSeconds)
        {
            if (string.IsNullOrWhiteSpace(contractTitle))
                return false;

            string cleanTitle = contractTitle.Trim();
            for (int i = 0; i < ExternalEntries.Count; i++)
            {
                MC3LedgerEntry e = ExternalEntries[i];
                if (e == null || !string.Equals(e.Category, MissionPayoutsCategory, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (Math.Abs(e.UT - utSeconds) < 1.0 &&
                    e.Description != null &&
                    e.Description.StartsWith("Contract Completion", StringComparison.Ordinal) &&
                    e.Description.IndexOf(cleanTitle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool RecordEntryWithId(string entryId, string modId, string category, string description, double deltaFunds, double ut, bool deduplicateById)
        {
            if (double.IsNaN(deltaFunds) || double.IsInfinity(deltaFunds))
                return false;

            string cleanId = string.IsNullOrWhiteSpace(entryId) ? Guid.NewGuid().ToString("N") : entryId.Trim();
            if (deduplicateById && HasEntryById(cleanId))
                return false;

            string safeModId = string.IsNullOrWhiteSpace(modId) ? "External" : modId.Trim();
            string safeCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
            string safeDesc = string.IsNullOrWhiteSpace(description) ? safeCategory : description.Trim();

            double resolvedUt = ut;
            if (double.IsNaN(resolvedUt) || double.IsInfinity(resolvedUt) || resolvedUt < 0.0)
                resolvedUt = Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0;

            MC3LedgerEntry entry = new MC3LedgerEntry
            {
                EntryId = cleanId,
                ModId = safeModId,
                Category = safeCategory,
                Description = safeDesc,
                DeltaFunds = deltaFunds,
                UT = resolvedUt,
                IsStageRecovery = false
            };

            ExternalEntries.Insert(0, entry);
            if (ExternalEntries.Count > MaxExternalLedgerEntries)
                ExternalEntries.RemoveRange(MaxExternalLedgerEntries, ExternalEntries.Count - MaxExternalLedgerEntries);
            return true;
        }

        internal static void RegisterTab(string tabId, string tabTitle, string categoryOrModFilter)
        {
            if (string.IsNullOrWhiteSpace(tabId) || string.IsNullOrWhiteSpace(categoryOrModFilter))
                return;

            string cleanId = tabId.Trim();
            string cleanTitle = string.IsNullOrWhiteSpace(tabTitle) ? categoryOrModFilter.Trim() : tabTitle.Trim();
            string cleanFilter = categoryOrModFilter.Trim();

            UnregisterTab(cleanId);
            RegisteredTabs.Add(new MC3LedgerTab
            {
                TabId = cleanId,
                TabTitle = cleanTitle,
                CategoryOrModFilter = cleanFilter
            });

            if (RegisteredTabs.Count > 20 && !loggedLedgerTabOverflowWarning)
            {
                loggedLedgerTabOverflowWarning = true;
                UnityEngine.Debug.LogWarning("[MC3Api] More than 20 external Finance Ledger tabs registered (" +
                    RegisteredTabs.Count + "). Check for a misbehaving mod registering non-idempotent IDs.");
            }
        }

        internal static void UnregisterTab(string tabId)
        {
            if (string.IsNullOrWhiteSpace(tabId))
                return;

            string target = tabId.Trim();
            for (int i = RegisteredTabs.Count - 1; i >= 0; i--)
            {
                MC3LedgerTab tab = RegisteredTabs[i];
                if (tab != null && string.Equals(tab.TabId, target, StringComparison.OrdinalIgnoreCase))
                    RegisteredTabs.RemoveAt(i);
            }
        }

        internal static IReadOnlyList<MC3LedgerTab> GetTabsSnapshot()
        {
            List<MC3LedgerTab> copy = new List<MC3LedgerTab>(RegisteredTabs.Count);
            for (int i = 0; i < RegisteredTabs.Count; i++)
            {
                if (RegisteredTabs[i] != null)
                    copy.Add(RegisteredTabs[i].Clone());
            }
            return copy.AsReadOnly();
        }

        internal static IReadOnlyList<MC3LedgerEntry> GetEntriesSnapshot(string modIdOrCategory)
        {
            string filter = string.IsNullOrWhiteSpace(modIdOrCategory) ? null : modIdOrCategory.Trim();
            List<MC3LedgerEntry> results = new List<MC3LedgerEntry>();

            // Include external addon ledger entries.
            for (int i = 0; i < ExternalEntries.Count; i++)
            {
                MC3LedgerEntry e = ExternalEntries[i];
                if (e != null && MatchesFilter(e, filter))
                    results.Add(e.Clone());
            }

            // Include Core MC3 StageRecovery history projected into unified ledger snapshots.
            IReadOnlyList<RecoveryHistoryEntry> srEntries = StageRecoveryEngine.History;
            for (int i = 0; i < srEntries.Count; i++)
            {
                RecoveryHistoryEntry sr = srEntries[i];
                if (sr == null)
                    continue;

                MC3LedgerEntry mapped = ProjectStageRecoveryEntry(sr, i);
                if (MatchesFilter(mapped, filter))
                    results.Add(mapped);
            }

            results.Sort((a, b) => b.UT.CompareTo(a.UT));
            return results.AsReadOnly();
        }

        internal static bool MatchesFilter(MC3LedgerEntry entry, string modIdOrCategory)
        {
            if (entry == null)
                return false;
            if (string.IsNullOrEmpty(modIdOrCategory))
                return true;

            return string.Equals(entry.ModId, modIdOrCategory, StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Category, modIdOrCategory, StringComparison.OrdinalIgnoreCase);
        }

        private static MC3LedgerEntry ProjectStageRecoveryEntry(RecoveryHistoryEntry sr, int index)
        {
            string modId = string.IsNullOrEmpty(sr.ModId) ? DefaultCoreModId : sr.ModId;
            string category = string.IsNullOrEmpty(sr.Category) ? DefaultStageRecoveryCategory : sr.Category;
            string stageText = sr.UnitCount > 1
                ? string.Format("{0} (x{1})", sr.StageName, sr.UnitCount)
                : sr.StageName;
            string desc = string.Format("{0} — {1} ({2})",
                string.IsNullOrEmpty(sr.CraftName) ? "Vessel" : sr.CraftName,
                string.IsNullOrEmpty(stageText) ? "Stage" : stageText,
                string.IsNullOrEmpty(sr.Method) ? "Recovery" : sr.Method);

            return new MC3LedgerEntry
            {
                EntryId = "sr_" + index.ToString(CultureInfo.InvariantCulture),
                ModId = modId,
                Category = category,
                Description = desc,
                DeltaFunds = sr.NetRefund,
                UT = sr.UtSeconds,
                IsStageRecovery = true
            };
        }

        // =====================================================================
        // StageRecovery & Stock Recovery Refund Tracking
        // =====================================================================
        internal static void RecordRecoveryRefund(StageRecoveryRefundInfo info)
        {
            if (info == null || double.IsNaN(info.RecoveredFunds) || double.IsInfinity(info.RecoveredFunds) || info.RecoveredFunds <= 0.0)
                return;

            double ut = (!double.IsNaN(info.UT) && !double.IsInfinity(info.UT) && info.UT >= 0.0)
                ? info.UT
                : (Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0);

            RefundRecords.Insert(0, new RefundRecord
            {
                UT = ut,
                Funds = info.RecoveredFunds,
                IsStock = info.IsStockRecovery
            });

            if (RefundRecords.Count > MaxRefundRecords)
                RefundRecords.RemoveRange(MaxRefundRecords, RefundRecords.Count - MaxRefundRecords);
        }

        internal static bool TryClaimStockRecovery(string vesselKey, double ut)
        {
            string safeKey = vesselKey ?? string.Empty;
            if (string.Equals(lastStockRecoveryKey, safeKey, StringComparison.Ordinal) &&
                Math.Abs(ut - lastStockRecoveryUt) < 1.0)
            {
                return false;
            }

            lastStockRecoveryKey = safeKey;
            lastStockRecoveryUt = ut;
            return true;
        }

        internal static double GetRecoveredFundsSince(double startUT)
        {
            double cutoff = (double.IsNaN(startUT) || double.IsInfinity(startUT) || startUT < 0.0)
                ? 0.0
                : startUT;

            double total = 0.0;
            for (int i = 0; i < RefundRecords.Count; i++)
            {
                RefundRecord r = RefundRecords[i];
                if (r != null && r.UT >= cutoff && r.Funds > 0.0)
                    total += r.Funds;
            }
            return total;
        }

        // =====================================================================
        // Per-Save External Ledger Storage & ScenarioModule Persistence
        // =====================================================================
        internal static string GetExternalLedgerPath()
        {
            if (string.IsNullOrWhiteSpace(KSPUtil.ApplicationRootPath) || string.IsNullOrWhiteSpace(HighLogic.SaveFolder))
                return null;

            return Path.Combine(KSPUtil.ApplicationRootPath, "saves", HighLogic.SaveFolder, ExternalFileName);
        }

        internal static void SaveExternalFile(string overridePath = null)
        {
            // Bug fix — Lesson learned: ScenarioModule.OnSave can fire during transitional states or
            // before OnLoad completes; never overwrite MC3_FinanceLedger.cfg unless loaded in an active game.
            if (string.IsNullOrEmpty(overridePath))
            {
                if (!IsLoaded || HighLogic.CurrentGame == null || HighLogic.LoadedScene == GameScenes.MAINMENU)
                    return;
            }

            string path = string.IsNullOrEmpty(overridePath) ? GetExternalLedgerPath() : overridePath;
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                ConfigNode wrapper = new ConfigNode();
                ConfigNode root = wrapper.AddNode(ExternalRootNodeName);
                root.AddValue(FinishedContractsImportedKey, FinishedContractsImported);
                root.AddValue(FinishedContractsImportVersionKey, FinishedContractsImportVersion);

                ConfigNode ledgerNode = root.AddNode(LedgerNodeName);
                for (int i = 0; i < ExternalEntries.Count; i++)
                {
                    MC3LedgerEntry e = ExternalEntries[i];
                    if (e == null)
                        continue;

                    ConfigNode en = ledgerNode.AddNode("ENTRY");
                    en.AddValue("id", e.EntryId ?? string.Empty);
                    en.AddValue("modId", e.ModId ?? "External");
                    en.AddValue("category", e.Category ?? "General");
                    en.AddValue("description", e.Description ?? string.Empty);
                    en.AddValue("deltaFunds", e.DeltaFunds.ToString("R", CultureInfo.InvariantCulture));
                    en.AddValue("ut", e.UT.ToString("R", CultureInfo.InvariantCulture));
                }

                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                wrapper.Save(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MC3Ledger] Failed to save external finance ledger: " + ex.Message);
            }
        }

        internal static void Save(ConfigNode rootNode)
        {
            // Persist Finance Ledger entries and import flag outside persistent.sfs
            // so KSP automatically strips legacy MCE_LEDGER_ENTRIES bloat on save.
            SaveExternalFile();

            if (rootNode == null)
                return;

            ConfigNode refundsNode = rootNode.AddNode(RefundsNodeName);
            for (int i = 0; i < RefundRecords.Count; i++)
            {
                RefundRecord r = RefundRecords[i];
                if (r == null || r.Funds <= 0.0)
                    continue;

                ConfigNode rn = refundsNode.AddNode("REFUND");
                rn.AddValue("ut", r.UT.ToString("R", CultureInfo.InvariantCulture));
                rn.AddValue("funds", r.Funds.ToString("R", CultureInfo.InvariantCulture));
                rn.AddValue("isStock", r.IsStock);
            }
        }

        private static void ReadLedgerEntriesFromNode(ConfigNode ledgerNode, List<MC3LedgerEntry> target, HashSet<string> seenIds)
        {
            if (ledgerNode == null || target == null)
                return;

            ConfigNode[] nodes = ledgerNode.GetNodes("ENTRY");
            for (int i = 0; i < nodes.Length; i++)
            {
                ConfigNode en = nodes[i];
                if (en == null)
                    continue;

                double delta;
                if (!double.TryParse(en.GetValue("deltaFunds"), NumberStyles.Float, CultureInfo.InvariantCulture, out delta) ||
                    double.IsNaN(delta) || double.IsInfinity(delta))
                    continue;

                double ut = 0.0;
                double.TryParse(en.GetValue("ut"), NumberStyles.Float, CultureInfo.InvariantCulture, out ut);
                if (double.IsNaN(ut) || double.IsInfinity(ut) || ut < 0.0)
                    ut = 0.0;

                string modId = en.GetValue("modId");
                string category = en.GetValue("category");
                string desc = en.GetValue("description");
                string id = en.GetValue("id");
                string cleanId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id.Trim();

                if (seenIds != null && !seenIds.Add(cleanId))
                    continue;

                target.Add(new MC3LedgerEntry
                {
                    EntryId = cleanId,
                    ModId = string.IsNullOrWhiteSpace(modId) ? "External" : modId,
                    Category = string.IsNullOrWhiteSpace(category) ? "General" : category,
                    Description = desc ?? string.Empty,
                    DeltaFunds = delta,
                    UT = ut,
                    IsStageRecovery = false
                });
            }
        }

        internal static void Load(ConfigNode rootNode)
        {
            MC3ContractPayoutTracker.ResetSessionState();
            ExternalEntries.Clear();
            RefundRecords.Clear();
            FinishedContractsImported = false;
            FinishedContractsImportVersion = 0;
            IsLoaded = false;
            lastStockRecoveryKey = string.Empty;
            lastStockRecoveryUt = -1.0;

            HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);

            // 1. Load per-save external ledger file (saves/<SaveFolder>/MC3_FinanceLedger.cfg).
            string extPath = GetExternalLedgerPath();
            if (!string.IsNullOrEmpty(extPath) && File.Exists(extPath))
            {
                try
                {
                    ConfigNode fileRoot = ConfigNode.Load(extPath);
                    ConfigNode extNode = fileRoot != null ? fileRoot.GetNode(ExternalRootNodeName) : null;
                    if (extNode != null)
                    {
                        bool imported;
                        if (bool.TryParse(extNode.GetValue(FinishedContractsImportedKey), out imported))
                            FinishedContractsImported = imported;

                        int importVersion;
                        if (int.TryParse(extNode.GetValue(FinishedContractsImportVersionKey), out importVersion))
                            FinishedContractsImportVersion = importVersion;

                        ReadLedgerEntriesFromNode(extNode.GetNode(LedgerNodeName), ExternalEntries, seenIds);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Ledger] Failed to load external finance ledger: " + ex.Message);
                }
            }

            // 2. Merge any legacy MCE_LEDGER_ENTRIES still present in persistent.sfs.
            if (rootNode != null)
                ReadLedgerEntriesFromNode(rootNode.GetNode(LedgerNodeName), ExternalEntries, seenIds);

            // 3. Prune future-timeline entries on F9 Quickload / flight revert.
            // Bug fix — Lesson learned: Planetarium.GetUniversalTime() can be 0.0 during early OnLoad
            // before the scene clock syncs; pruning against UT <= 0 wipes all historical entries while
            // leaving FinishedContractsImportVersion set. Skip pruning when currentUt <= 0, and reset
            // the import version if pruning removed any entries so remaining contracts can re-backfill.
            bool prunedAny = false;
            if (Planetarium.fetch != null)
            {
                double currentUt = Planetarium.GetUniversalTime();
                if (!double.IsNaN(currentUt) && !double.IsInfinity(currentUt) && currentUt > 0.0)
                {
                    double maxValidUt = currentUt + QuickloadPruneToleranceSeconds;
                    for (int i = ExternalEntries.Count - 1; i >= 0; i--)
                    {
                        MC3LedgerEntry e = ExternalEntries[i];
                        if (e == null || e.UT > maxValidUt)
                        {
                            ExternalEntries.RemoveAt(i);
                            prunedAny = true;
                        }
                    }
                }
            }

            if (prunedAny && !HasMissionPayoutEntries())
            {
                FinishedContractsImported = false;
                FinishedContractsImportVersion = 0;
            }

            ExternalEntries.Sort((a, b) => b.UT.CompareTo(a.UT));
            if (ExternalEntries.Count > MaxExternalLedgerEntries)
                ExternalEntries.RemoveRange(MaxExternalLedgerEntries, ExternalEntries.Count - MaxExternalLedgerEntries);

            // Bug fix — Lesson learned: Mark the external ledger loaded before returning (even if rootNode
            // is null) so deferred contract backfill knows whether save-file state has been read.
            IsLoaded = true;

            if (rootNode == null)
                return;

            ConfigNode refundsNode = rootNode.GetNode(RefundsNodeName);
            if (refundsNode != null)
            {
                ConfigNode[] nodes = refundsNode.GetNodes("REFUND");
                for (int i = 0; i < nodes.Length && RefundRecords.Count < MaxRefundRecords; i++)
                {
                    ConfigNode rn = nodes[i];
                    if (rn == null)
                        continue;

                    double ut = 0.0;
                    double funds = 0.0;
                    bool isStock = false;
                    if (!double.TryParse(rn.GetValue("funds"), NumberStyles.Float, CultureInfo.InvariantCulture, out funds) ||
                        double.IsNaN(funds) || double.IsInfinity(funds) || funds <= 0.0)
                        continue;

                    double.TryParse(rn.GetValue("ut"), NumberStyles.Float, CultureInfo.InvariantCulture, out ut);
                    if (double.IsNaN(ut) || double.IsInfinity(ut) || ut < 0.0)
                        ut = 0.0;

                    bool.TryParse(rn.GetValue("isStock"), out isStock);
                    RefundRecords.Add(new RefundRecord
                    {
                        UT = ut,
                        Funds = funds,
                        IsStock = isStock
                    });
                }
            }
            else
            {
                // Backward compatibility: older saves without MCE_RECOVERY_REFUNDS backfill from StageRecovery history.
                IReadOnlyList<RecoveryHistoryEntry> srEntries = StageRecoveryEngine.History;
                for (int i = 0; i < srEntries.Count && RefundRecords.Count < MaxRefundRecords; i++)
                {
                    RecoveryHistoryEntry sr = srEntries[i];
                    if (sr != null && sr.Recovered && sr.NetRefund > 0.0)
                    {
                        RefundRecords.Add(new RefundRecord
                        {
                            UT = Math.Max(0.0, sr.UtSeconds),
                            Funds = sr.NetRefund,
                            IsStock = false
                        });
                    }
                }
            }
        }
    }
}
