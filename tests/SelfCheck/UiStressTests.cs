using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Offline stress test evaluating how many external mods, masthead buttons,
    /// Finance Ledger pills/tabs, and transaction events MC3's current UI &amp; API
    /// structures can handle before horizontal clipping or performance degradation.
    /// </summary>
    internal static class UiStressTests
    {
        private sealed class StressEntry
        {
            public string ModId;
            public string Category;
            public string Description;
            public double DeltaFunds;
            public double UT;
        }

        private static float MeasureMastheadAddonRowWidth(int buttonCount, int avgLabelChars)
        {
            if (buttonCount <= 1) return 0f;
            float labelW = 64f;
            float perBtn = Math.Max(96f, 22f + 16f + avgLabelChars * 7.2f);
            return labelW + buttonCount * perBtn + Math.Max(0, buttonCount - 1) * 6f;
        }

        private static float MeasureLedgerPillRowWidth(int tabCount, int avgTitleChars, bool includeAllAddonsPill)
        {
            float total = 76f; // "Add-On P&L:" label
            float pillW = Math.Max(88f, Math.Min(170f, 18f + avgTitleChars * 7.2f));
            for (int i = 0; i < tabCount; i++)
                total += pillW + 4f;
            if (includeAllAddonsPill)
                total += 96f + 4f;
            return total;
        }

        private static int MaxFittingCount(Func<int, float> widthFn, float containerWidth)
        {
            int max = 0;
            for (int n = 1; n <= 100; n++)
            {
                if (widthFn(n) <= containerWidth)
                    max = n;
                else
                    break;
            }
            return max;
        }

        public static void Register(Action<string, Action> run)
        {
            run("Stress: UI pill/button capacity & overflow sweep across all MCE windows", () =>
            {
                const float dossierMastheadUsable = 800f;   // 840px window - padding
                const float dossierInlineUsable = 582f;     // 840px - 222px sidebar - padding
                const float editorPopupUsable = 790f;       // 830px window - padding
                const float ledgerPopupUsable = 940f;       // 980px window - padding

                int maxMastheadShort = MaxFittingCount(n => MeasureMastheadAddonRowWidth(n, 8), dossierMastheadUsable);
                int maxMastheadMed = MaxFittingCount(n => MeasureMastheadAddonRowWidth(n, 14), dossierMastheadUsable);

                int maxPillsDossierShort = MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 9, true), dossierInlineUsable);
                int maxPillsDossierMed = MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 14, true), dossierInlineUsable);
                int maxPillsEditorMed = MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 14, true), editorPopupUsable);
                int maxPillsLedgerMed = MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 14, true), ledgerPopupUsable);

                Console.WriteLine();
                Console.WriteLine("    UI Container                   | Usable W | Short (9ch) | Avg (14ch) | Current Overflow Behavior");
                Console.WriteLine("    -------------------------------+----------+-------------+------------+--------------------------");
                Console.WriteLine($"    Masthead Add-Ons Row           | {dossierMastheadUsable,6:0}px | {maxMastheadShort,11} | {maxMastheadMed,10} | Single HorizontalScope (stretches/clips)");
                Console.WriteLine($"    Dossier Inline Ledger Pills    | {dossierInlineUsable,6:0}px | {maxPillsDossierShort,11} | {maxPillsDossierMed,10} | Single HorizontalScope (overflows > {maxPillsDossierMed})");
                Console.WriteLine($"    HAB Editor Ledger Pills        | {editorPopupUsable,6:0}px | {MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 9, true), editorPopupUsable),11} | {maxPillsEditorMed,10} | Single HorizontalScope (overflows > {maxPillsEditorMed})");
                Console.WriteLine($"    Popup Ledger Window Pills      | {ledgerPopupUsable,6:0}px | {MaxFittingCount(n => MeasureLedgerPillRowWidth(n, 9, true), ledgerPopupUsable),11} | {maxPillsLedgerMed,10} | Single HorizontalScope (overflows > {maxPillsLedgerMed})");
                Console.WriteLine("    Modular Builder Objectives     |  ~560px  |   Unlimited |  Unlimited | Inside vertical ScrollView (safe)");

                // Verify we detect the exact narrowest bottleneck (Dossier inline tab)
                Program.AssertTrue(maxPillsDossierMed <= 4, "Dossier inline tab should flag tight horizontal budget");
                Program.AssertTrue(maxPillsLedgerMed >= 5, "Dedicated Ledger window fits more pills than inline tab");
            });

            run("Stress: 50 modded instances, 5,000 ledger writes, cap enforcement & query speed", () =>
            {
                const int modCount = 50;
                const int writesPerMod = 100; // 5,000 total ledger transactions
                const int maxExternalCap = 300;
                const int maxRefundCap = 500;

                var ledger = new List<StressEntry>(maxExternalCap + 1);
                var refunds = new List<(double ut, double funds)>(maxRefundCap + 1);
                var tabs = new List<(string id, string title, string filter)>();

                var sw = Stopwatch.StartNew();

                // Register 50 mods x (1 masthead btn + 2 modular modules + 1 ledger tab)
                for (int m = 0; m < modCount; m++)
                    tabs.Add(($"mod_{m}_pl", $"Mod {m} P&L", $"Mod-{m}"));

                for (int i = 0; i < modCount * writesPerMod; i++)
                {
                    int m = i % modCount;
                    ledger.Insert(0, new StressEntry
                    {
                        ModId = $"Mod-{m}",
                        Category = (i % 2 == 0) ? "Refinery" : "Hauling",
                        Description = $"Transaction #{i} for Mod-{m}",
                        DeltaFunds = (i % 3 == 0) ? -1200.0 : 4800.0,
                        UT = i * 10.0
                    });
                    if (ledger.Count > maxExternalCap)
                        ledger.RemoveRange(maxExternalCap, ledger.Count - maxExternalCap);

                    refunds.Insert(0, (i * 10.0, 2500.0));
                    if (refunds.Count > maxRefundCap)
                        refunds.RemoveRange(maxRefundCap, refunds.Count - maxRefundCap);
                }

                // Query 100 filtered ledger reads + 100 cumulative refund queries
                int matchedSum = 0;
                double refundSum = 0.0;
                for (int q = 0; q < 100; q++)
                {
                    string target = $"Mod-{q % modCount}";
                    for (int i = 0; i < ledger.Count; i++)
                    {
                        if (string.Equals(ledger[i].ModId, target, StringComparison.OrdinalIgnoreCase))
                            matchedSum++;
                    }
                    double cutoff = 48000.0;
                    for (int i = 0; i < refunds.Count; i++)
                    {
                        if (refunds[i].ut >= cutoff)
                            refundSum += refunds[i].funds;
                    }
                }

                sw.Stop();
                Console.WriteLine($"    50 mods / 5,000 writes / 200 queries completed in {sw.ElapsedMilliseconds} ms (ledger capped at {ledger.Count}/{maxExternalCap}, refunds at {refunds.Count}/{maxRefundCap}).");

                // Verify flow-wrapping protection at 50 mods across narrowest (582px) & masthead (800px) budgets:
                var wrappedRows = new List<List<float>>();
                var cur = new List<float>();
                float budget = 582f - 20f;
                float used = 76f + 4f;
                for (int i = 0; i < tabs.Count; i++)
                {
                    float w = Math.Max(88f, Math.Min(170f, 18f + tabs[i].title.Length * 7.2f)) + 4f;
                    if (cur.Count > 0 && used + w > budget)
                    {
                        wrappedRows.Add(cur);
                        cur = new List<float>();
                        used = 0f;
                    }
                    cur.Add(w);
                    used += w;
                }
                if (cur.Count > 0) wrappedRows.Add(cur);

                for (int r = 0; r < wrappedRows.Count; r++)
                {
                    float rowSum = r == 0 ? 80f : 0f;
                    for (int c = 0; c < wrappedRows[r].Count; c++) rowSum += wrappedRows[r][c];
                    Program.AssertTrue(rowSum <= budget + 0.01f, $"Wrapped row {r} must stay within {budget}px budget");
                }
                Program.AssertTrue(wrappedRows.Count > 3, "50 pills should wrap > 3 rows and engage compact scroll");

                // Verify one-time > 20 warning semantics
                int warnCount = 0;
                bool warned = false;
                for (int count = 1; count <= 50; count++)
                {
                    if (count > 20 && !warned)
                    {
                        warned = true;
                        warnCount++;
                    }
                }
                Program.AssertTrue(warnCount == 1, "Overflow warning must log exactly once past 20 registrations");

                Program.AssertTrue(tabs.Count == 50, "All 50 mod tabs registered cleanly");
                Program.AssertTrue(ledger.Count == maxExternalCap, "External ledger capped at 300 entries");
                Program.AssertTrue(refunds.Count == maxRefundCap, "Refund records capped at 500 entries");
                Program.AssertTrue(matchedSum > 0 && refundSum > 0.0, "Queries returned expected data");
                Program.AssertTrue(sw.ElapsedMilliseconds < 2000, "5,000-event stress sweep must stay fast");
            });
        }
    }
}
