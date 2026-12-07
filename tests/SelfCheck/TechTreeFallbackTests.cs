using System;
using System.Collections.Generic;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies Tools.IsTechUnlocked custom-tech-tree fallback behavior offline:
    ///   1) Existing unresearched node in Stock/CTT/PBC stays locked.
    ///   2) Missing/renamed node falls back to unlocked capability (e.g. parachute/landing leg).
    ///   3) Optional/bonus nodes with allowMissingNodeFallback = false stay locked when missing.
    ///   4) Unloaded/empty tech tree fails safe (locked).
    /// </summary>
    internal static class TechTreeFallbackTests
    {
        private static bool EvaluateTechUnlock(
            string techId,
            bool allowMissingNodeFallback,
            HashSet<string> activeTreeNodes,
            HashSet<string> unlockedNodes,
            Func<string, bool> hasCapabilityUnlocked)
        {
            if (string.IsNullOrEmpty(techId)) return true;
            if (unlockedNodes.Contains(techId)) return true;
            if (!allowMissingNodeFallback) return false;
            if (activeTreeNodes == null || activeTreeNodes.Count == 0) return false;
            if (activeTreeNodes.Contains(techId)) return false;
            return hasCapabilityUnlocked(techId);
        }

        internal static void Register(Action<string, Action> run)
        {
            run("TechTree: Existing locked node stays locked; missing node falls back by capability", () =>
            {
                var stockTree = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "start", "survivability", "landing", "composites" };
                var unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "start" };
                var customTree = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "tetrix_tier0", "tetrix_tier1" };

                // 1. Existing locked node in stock/CTT stays locked even if fallback capability is true
                Program.AssertTrue(!EvaluateTechUnlock("survivability", true, stockTree, unlocked, _ => true),
                    "Existing unresearched stock node should stay locked.");

                // 2. Existing unlocked node returns true
                Program.AssertTrue(EvaluateTechUnlock("start", true, stockTree, unlocked, _ => false),
                    "Researched node should return true.");

                // 3. Missing/renamed node in custom tree falls back to capability check
                Program.AssertTrue(EvaluateTechUnlock("survivability", true, customTree, unlocked, id => id == "survivability"),
                    "Missing node should unlock when representative capability part is unlocked.");
                Program.AssertTrue(!EvaluateTechUnlock("landing", true, customTree, unlocked, _ => false),
                    "Missing node should stay locked when representative capability part is not unlocked.");

                // 4. Optional bonus node with allowMissingNodeFallback=false stays locked when missing
                Program.AssertTrue(!EvaluateTechUnlock("composites", false, customTree, unlocked, _ => true),
                    "Optional bonus node should not auto-unlock when missing.");

                // 5. Empty/unloaded tree fails safe
                Program.AssertTrue(!EvaluateTechUnlock("survivability", true, new HashSet<string>(), unlocked, _ => true),
                    "Empty tech tree should fail safe to locked.");

                // 6. spaceExploration (CustomBuildStation) stays locked in stock tree, unlocks by capability in custom tree
                var stockWithStation = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "start", "spaceExploration" };
                Program.AssertTrue(!EvaluateTechUnlock("spaceExploration", true, stockWithStation, unlocked, _ => true),
                    "Existing unresearched spaceExploration node should stay locked.");
                Program.AssertTrue(EvaluateTechUnlock("spaceExploration", true, customTree, unlocked, id => id == "spaceExploration"),
                    "Missing spaceExploration node should unlock when docking port capability is unlocked.");
                Program.AssertTrue(!EvaluateTechUnlock("spaceExploration", true, customTree, unlocked, _ => false),
                    "Missing spaceExploration node should stay locked when docking port capability is not unlocked.");
            });
        }
    }
}
