using System;
using System.Collections.Generic;
using System.Globalization;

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

        private const string LedgerNodeName = "MCE_LEDGER_ENTRIES";
        private const string RefundsNodeName = "MCE_RECOVERY_REFUNDS";
        private const int MaxExternalLedgerEntries = 300;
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

        internal static bool HasExternalLedgerContent =>
            ExternalEntries.Count > 0 || RegisteredTabs.Count > 0;

        internal static void ClearExternalEntries()
        {
            ExternalEntries.Clear();
        }

        internal static void ClearAllForTestsOrReset()
        {
            ExternalEntries.Clear();
            RefundRecords.Clear();
            lastStockRecoveryKey = string.Empty;
            lastStockRecoveryUt = -1.0;
        }

        // =====================================================================
        // Ledger Entry Recording & Querying
        // =====================================================================
        internal static void RecordEntry(string modId, string category, string description, double deltaFunds, double ut)
        {
            if (double.IsNaN(deltaFunds) || double.IsInfinity(deltaFunds))
                return;

            string safeModId = string.IsNullOrWhiteSpace(modId) ? "External" : modId.Trim();
            string safeCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
            string safeDesc = string.IsNullOrWhiteSpace(description) ? safeCategory : description.Trim();

            double resolvedUt = ut;
            if (double.IsNaN(resolvedUt) || double.IsInfinity(resolvedUt) || resolvedUt < 0.0)
                resolvedUt = Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0;

            MC3LedgerEntry entry = new MC3LedgerEntry
            {
                EntryId = Guid.NewGuid().ToString("N"),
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
        // ScenarioModule Persistence (Revert-Safe)
        // =====================================================================
        internal static void Save(ConfigNode rootNode)
        {
            if (rootNode == null)
                return;

            ConfigNode ledgerNode = rootNode.AddNode(LedgerNodeName);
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

        internal static void Load(ConfigNode rootNode)
        {
            ExternalEntries.Clear();
            RefundRecords.Clear();
            lastStockRecoveryKey = string.Empty;
            lastStockRecoveryUt = -1.0;

            if (rootNode == null)
                return;

            ConfigNode ledgerNode = rootNode.GetNode(LedgerNodeName);
            if (ledgerNode != null)
            {
                ConfigNode[] nodes = ledgerNode.GetNodes("ENTRY");
                for (int i = 0; i < nodes.Length && ExternalEntries.Count < MaxExternalLedgerEntries; i++)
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

                    ExternalEntries.Add(new MC3LedgerEntry
                    {
                        EntryId = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id,
                        ModId = string.IsNullOrWhiteSpace(modId) ? "External" : modId,
                        Category = string.IsNullOrWhiteSpace(category) ? "General" : category,
                        Description = desc ?? string.Empty,
                        DeltaFunds = delta,
                        UT = ut,
                        IsStageRecovery = false
                    });
                }
            }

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
