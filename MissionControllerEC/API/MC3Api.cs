using System;
using System.Collections.Generic;
using Contracts;
using MissionControllerEC.MCEContracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Public extension entry point for Mission Controller 3.
    /// External addons can register Space Center masthead buttons, read/set the
    /// Map-View resource hotspot target, plug custom objectives into the Modular
    /// Mission Builder, add Map/Flight HUD markers, log Finance Ledger entries,
    /// subscribe to StageRecovery/stock recovery refunds, listen for contract
    /// completion telemetry, and request on-demand repair contracts.
    ///
    /// When no external addon is loaded, every hook in Core MC3 is a zero-cost no-op.
    /// </summary>
    public static class MC3Api
    {
        /// <summary>
        /// Semantic API version exposed by Core MC3 so expansion mods can verify feature availability at runtime.
        /// </summary>
        public const string ApiVersion = "3.4.5";

        private static readonly List<IMC3Extension> Extensions = new List<IMC3Extension>();
        private static readonly List<MC3MenuButton> MenuButtons = new List<MC3MenuButton>();
        private static readonly List<MC3ModularModule> ModularModules = new List<MC3ModularModule>();
        private static readonly List<MC3TargetMarker> TargetMarkers = new List<MC3TargetMarker>();

        private static MC3ResourceTarget activeResourceTarget;
        private static bool loggedMenuButtonOverflowWarning;

        /// <summary>
        /// Fired whenever the player marks, updates, or clears the active Map-View resource hotspot.
        /// </summary>
        public static event Action<MC3ResourceTarget> OnResourceTargetChanged;

        /// <summary>
        /// Fired when any contract completes, providing craft snapshot, trip duration, and propellant burned.
        /// </summary>
        public static event Action<MC3ContractTelemetry> OnContractCompletedTelemetry;

        /// <summary>
        /// Fired whenever MC3 StageRecovery or stock KSP vessel recovery credits positive funds in Career mode.
        /// </summary>
        public static event Action<StageRecoveryRefundInfo> OnStageRecovered;

        internal static bool HasTelemetrySubscribers => OnContractCompletedTelemetry != null;

        // =====================================================================
        // Extension Registration
        // =====================================================================

        /// <summary>
        /// Registers an external MC3 extension addon (idempotent by <see cref="IMC3Extension.Id"/>)
        /// and invokes <see cref="IMC3Extension.OnRegistered"/>.
        /// </summary>
        /// <param name="extension">Extension metadata and lifecycle handler.</param>
        public static void RegisterExtension(IMC3Extension extension)
        {
            if (extension == null || string.IsNullOrEmpty(extension.Id))
                return;

            UnregisterExtension(extension.Id);
            Extensions.Add(extension);
            try
            {
                extension.OnRegistered();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MC3Api] Extension OnRegistered failed for '" + extension.Id + "': " + ex.Message);
            }
        }

        /// <summary>
        /// Unregisters an extension by ID and invokes <see cref="IMC3Extension.OnUnregistered"/>.
        /// </summary>
        /// <param name="id">Extension identifier passed to <see cref="RegisterExtension"/>.</param>
        public static void UnregisterExtension(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            for (int i = Extensions.Count - 1; i >= 0; i--)
            {
                IMC3Extension ext = Extensions[i];
                if (ext != null && string.Equals(ext.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    Extensions.RemoveAt(i);
                    try
                    {
                        ext.OnUnregistered();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[MC3Api] Extension OnUnregistered failed for '" + id + "': " + ex.Message);
                    }
                }
            }
        }

        /// <summary>
        /// Returns a read-only view of all currently registered external extensions.
        /// </summary>
        public static IReadOnlyList<IMC3Extension> GetRegisteredExtensions()
        {
            return Extensions.AsReadOnly();
        }

        // =====================================================================
        // Space Center Menu Button Hook
        // =====================================================================

        /// <summary>
        /// Registers a launcher button inside MC3's Space Center Contract Builder masthead
        /// (idempotent by <see cref="MC3MenuButton.Id"/>).
        /// </summary>
        /// <param name="button">Button descriptor including label, icon, tooltip, and click action.</param>
        public static void RegisterMenuButton(MC3MenuButton button)
        {
            if (button == null || string.IsNullOrEmpty(button.Id))
                return;

            UnregisterMenuButton(button.Id);
            MenuButtons.Add(button);

            if (MenuButtons.Count > 20 && !loggedMenuButtonOverflowWarning)
            {
                loggedMenuButtonOverflowWarning = true;
                Debug.LogWarning("[MC3Api] More than 20 external masthead menu buttons registered (" +
                    MenuButtons.Count + "). Check for a misbehaving mod registering non-idempotent IDs.");
            }
        }

        /// <summary>
        /// Removes a previously registered Contract Builder masthead button by ID.
        /// </summary>
        /// <param name="id">Button identifier passed to <see cref="RegisterMenuButton"/>.</param>
        public static void UnregisterMenuButton(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            for (int i = MenuButtons.Count - 1; i >= 0; i--)
            {
                MC3MenuButton btn = MenuButtons[i];
                if (btn != null && string.Equals(btn.Id, id, StringComparison.OrdinalIgnoreCase))
                    MenuButtons.RemoveAt(i);
            }
        }

        /// <summary>
        /// Returns a read-only list of all currently registered Contract Builder masthead buttons.
        /// </summary>
        public static IReadOnlyList<MC3MenuButton> GetRegisteredMenuButtons()
        {
            return MenuButtons.AsReadOnly();
        }

        // =====================================================================
        // Active Resource Hotspot Target
        // =====================================================================

        /// <summary>
        /// Returns an independent copy of the player's currently marked Map-View resource hotspot,
        /// or <c>null</c> if none is set.
        /// </summary>
        public static MC3ResourceTarget GetActiveResourceTarget()
        {
            return activeResourceTarget != null ? activeResourceTarget.Clone() : null;
        }

        /// <summary>
        /// Sets or replaces the active Map-View resource hotspot target and notifies
        /// <see cref="OnResourceTargetChanged"/> subscribers. Clears the target if null or invalid.
        /// </summary>
        /// <param name="target">Resource spot coordinates, body index, resource name, and radius.</param>
        public static void SetResourceTarget(MC3ResourceTarget target)
        {
            if (target == null || !target.IsValid)
            {
                ClearResourceTarget();
                return;
            }

            activeResourceTarget = target.Clone();
            NotifyResourceTargetChanged(activeResourceTarget.Clone());
        }

        /// <summary>
        /// Clears the active Map-View resource hotspot target (if set) and notifies subscribers with <c>null</c>.
        /// </summary>
        public static void ClearResourceTarget()
        {
            bool hadTarget = activeResourceTarget != null;
            activeResourceTarget = null;
            if (hadTarget)
                NotifyResourceTargetChanged(null);
        }

        internal static void SaveResourceTarget(ConfigNode parentNode)
        {
            if (parentNode == null || activeResourceTarget == null || !activeResourceTarget.IsValid)
                return;

            parentNode.AddNode(activeResourceTarget.ToConfigNode(MC3ResourceTarget.DefaultNodeName));
        }

        internal static void LoadResourceTarget(ConfigNode parentNode)
        {
            if (parentNode == null)
            {
                activeResourceTarget = null;
                return;
            }

            ConfigNode targetNode = parentNode.GetNode(MC3ResourceTarget.DefaultNodeName);
            activeResourceTarget = MC3ResourceTarget.FromConfigNode(targetNode);
        }

        private static void NotifyResourceTargetChanged(MC3ResourceTarget snapshot)
        {
            Action<MC3ResourceTarget> handler = OnResourceTargetChanged;
            if (handler == null)
                return;

            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                Action<MC3ResourceTarget> cb = listeners[i] as Action<MC3ResourceTarget>;
                if (cb == null)
                    continue;

                try
                {
                    cb(snapshot != null ? snapshot.Clone() : null);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Api] OnResourceTargetChanged listener error: " + ex.Message);
                }
            }
        }

        // =====================================================================
        // Modular Mission Builder Hook
        // =====================================================================

        /// <summary>
        /// Registers a custom objective module in MC3's Modular Custom Mission Builder
        /// (idempotent by <see cref="MC3ModularModule.Id"/>).
        /// </summary>
        /// <param name="module">Module callbacks covering availability, UI, validation, rewards, and parameters.</param>
        public static void RegisterModularModule(MC3ModularModule module)
        {
            if (module == null || string.IsNullOrEmpty(module.Id))
                return;

            UnregisterModularModule(module.Id);
            ModularModules.Add(module);
        }

        /// <summary>
        /// Unregisters a previously registered Modular Mission Builder module by ID.
        /// </summary>
        /// <param name="id">Module identifier passed to <see cref="RegisterModularModule"/>.</param>
        public static void UnregisterModularModule(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            for (int i = ModularModules.Count - 1; i >= 0; i--)
            {
                MC3ModularModule mod = ModularModules[i];
                if (mod != null && string.Equals(mod.Id, id, StringComparison.OrdinalIgnoreCase))
                    ModularModules.RemoveAt(i);
            }
        }

        /// <summary>
        /// Returns a read-only list of all registered external Modular Mission Builder modules.
        /// </summary>
        public static IReadOnlyList<MC3ModularModule> GetRegisteredModularModules()
        {
            return ModularModules.AsReadOnly();
        }

        internal static bool SafeIsAvailable(MC3ModularModule module, CelestialBody body, SaveInfo.ModularMissionMode mode)
        {
            if (module == null)
                return false;
            if (module.IsAvailable == null)
                return true;

            try { return module.IsAvailable(body, mode); }
            catch (Exception ex)
            {
                Debug.LogWarning("[MC3Api] Modular module IsAvailable error (" + module.Id + "): " + ex.Message);
                return false;
            }
        }

        internal static bool SafeIsEnabled(MC3ModularModule module)
        {
            if (module == null || module.IsEnabled == null)
                return false;

            try { return module.IsEnabled(); }
            catch (Exception ex)
            {
                Debug.LogWarning("[MC3Api] Modular module IsEnabled error (" + module.Id + "): " + ex.Message);
                return false;
            }
        }

        internal static void SafeSetEnabled(MC3ModularModule module, bool enabled)
        {
            if (module == null || module.SetEnabled == null)
                return;

            try { module.SetEnabled(enabled); }
            catch (Exception ex)
            {
                Debug.LogWarning("[MC3Api] Modular module SetEnabled error (" + module.Id + "): " + ex.Message);
            }
        }

        internal static int CountEnabledModularModules(CelestialBody body, SaveInfo.ModularMissionMode mode)
        {
            int count = 0;
            for (int i = 0; i < ModularModules.Count; i++)
            {
                MC3ModularModule mod = ModularModules[i];
                if (SafeIsAvailable(mod, body, mode) && SafeIsEnabled(mod))
                    count++;
            }
            return count;
        }

        internal static void ResetModularModules()
        {
            for (int i = 0; i < ModularModules.Count; i++)
                SafeSetEnabled(ModularModules[i], false);
        }

        internal static string ValidateEnabledModularModules(CelestialBody body, SaveInfo.ModularMissionMode mode)
        {
            for (int i = 0; i < ModularModules.Count; i++)
            {
                MC3ModularModule mod = ModularModules[i];
                if (!SafeIsAvailable(mod, body, mode) || !SafeIsEnabled(mod) || mod.Validate == null)
                    continue;

                try
                {
                    string err = mod.Validate(body, mode);
                    if (!string.IsNullOrEmpty(err))
                        return err;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Api] Modular module Validate error (" + mod.Id + "): " + ex.Message);
                    return "An extension objective could not be validated.";
                }
            }
            return string.Empty;
        }

        internal static List<string> GetModularSummaryLines(CelestialBody body, SaveInfo.ModularMissionMode mode)
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < ModularModules.Count; i++)
            {
                MC3ModularModule mod = ModularModules[i];
                if (!SafeIsAvailable(mod, body, mode) || !SafeIsEnabled(mod))
                    continue;

                string line = null;
                if (mod.BuildSummaryLine != null)
                {
                    try { line = mod.BuildSummaryLine(body, mode); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[MC3Api] Modular module BuildSummaryLine error (" + mod.Id + "): " + ex.Message);
                    }
                }
                if (string.IsNullOrEmpty(line))
                    line = "• " + (string.IsNullOrEmpty(mod.DisplayName) ? mod.Id : mod.DisplayName);
                lines.Add(line);
            }
            return lines;
        }

        internal static MC3ModularModuleReward ComputeModularRewardDelta(CelestialBody body, SaveInfo.ModularMissionMode mode)
        {
            MC3ModularModuleReward total = new MC3ModularModuleReward();
            for (int i = 0; i < ModularModules.Count; i++)
            {
                MC3ModularModule mod = ModularModules[i];
                if (!SafeIsAvailable(mod, body, mode) || !SafeIsEnabled(mod) || mod.GetRewardDelta == null)
                    continue;

                try
                {
                    MC3ModularModuleReward delta = mod.GetRewardDelta(body, mode);
                    if (delta != null)
                    {
                        total.CompletionFundsDelta += delta.CompletionFundsDelta;
                        total.ScienceDelta += delta.ScienceDelta;
                        total.ReputationDelta += delta.ReputationDelta;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Api] Modular module GetRewardDelta error (" + mod.Id + "): " + ex.Message);
                }
            }
            return total;
        }

        // =====================================================================
        // Map & 3D Flight Target Markers Hook
        // =====================================================================

        /// <summary>
        /// Registers a custom Map-View and/or 3D Flight HUD target marker
        /// (idempotent by <see cref="MC3TargetMarker.Id"/>).
        /// </summary>
        /// <param name="marker">Vessel or surface-coordinate marker definition.</param>
        public static void RegisterTargetMarker(MC3TargetMarker marker)
        {
            if (marker == null || string.IsNullOrEmpty(marker.Id))
                return;

            UnregisterTargetMarker(marker.Id);
            TargetMarkers.Add(marker);
        }

        /// <summary>
        /// Removes a previously registered target marker by ID.
        /// </summary>
        /// <param name="id">Marker identifier passed to <see cref="RegisterTargetMarker"/>.</param>
        public static void UnregisterTargetMarker(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;

            for (int i = TargetMarkers.Count - 1; i >= 0; i--)
            {
                MC3TargetMarker m = TargetMarkers[i];
                if (m != null && string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))
                    TargetMarkers.RemoveAt(i);
            }
        }

        /// <summary>
        /// Returns a read-only list of all currently registered external target markers.
        /// </summary>
        public static IReadOnlyList<MC3TargetMarker> GetRegisteredTargetMarkers()
        {
            return TargetMarkers.AsReadOnly();
        }

        // =====================================================================
        // Extensible Finance Ledger Hook
        // =====================================================================

        /// <summary>
        /// Appends a persisted transaction entry to Mission Controller 3's Finance Ledger.
        /// This method records accounting history only and does not modify <see cref="Funding.Instance"/>.
        /// </summary>
        /// <param name="modId">Identifier of the originating mod (e.g., <c>"MC3-MiningLogistics"</c>).</param>
        /// <param name="category">Transaction category tag (e.g., <c>"Refinery"</c>, <c>"Hauling"</c>).</param>
        /// <param name="description">Human-readable description displayed in the Ledger UI.</param>
        /// <param name="deltaFunds">Signed funds change (positive for revenue, negative for expenses).</param>
        /// <param name="ut">Universal Time in seconds; values &lt; 0 default to <see cref="Planetarium.GetUniversalTime"/>.</param>
        public static void RecordLedgerEntry(string modId, string category, string description, double deltaFunds, double ut = -1)
        {
            MC3LedgerService.RecordEntry(modId, category, description, deltaFunds, ut);
        }

        /// <summary>
        /// Registers a dedicated P&amp;L filter tab in MC3's Finance Ledger window for an external mod
        /// or category (idempotent by <paramref name="tabId"/>).
        /// </summary>
        /// <param name="tabId">Unique tab identifier.</param>
        /// <param name="tabTitle">Short label displayed on the Ledger filter pill.</param>
        /// <param name="categoryOrModFilter">Case-insensitive filter matched against entry <c>ModId</c> or <c>Category</c>.</param>
        public static void RegisterLedgerTab(string tabId, string tabTitle, string categoryOrModFilter)
        {
            MC3LedgerService.RegisterTab(tabId, tabTitle, categoryOrModFilter);
        }

        /// <summary>
        /// Unregisters a previously registered Finance Ledger tab by ID.
        /// </summary>
        /// <param name="tabId">Tab identifier passed to <see cref="RegisterLedgerTab"/>.</param>
        public static void UnregisterLedgerTab(string tabId)
        {
            MC3LedgerService.UnregisterTab(tabId);
        }

        /// <summary>
        /// Returns a read-only snapshot of all registered Finance Ledger tabs.
        /// </summary>
        public static IReadOnlyList<MC3LedgerTab> GetRegisteredLedgerTabs()
        {
            return MC3LedgerService.GetTabsSnapshot();
        }

        /// <summary>
        /// Returns newest-first read-only snapshots of Finance Ledger entries across both external mods
        /// and Core MC3 Stage Recovery history, optionally filtered by mod ID or category.
        /// </summary>
        /// <param name="modIdOrCategory">Optional case-insensitive mod ID or category filter; <c>null</c> returns all entries.</param>
        public static IReadOnlyList<MC3LedgerEntry> GetLedgerEntries(string modIdOrCategory = null)
        {
            return MC3LedgerService.GetEntriesSnapshot(modIdOrCategory);
        }

        // =====================================================================
        // StageRecovery & Vessel Recovery Refund Hook
        // =====================================================================

        /// <summary>
        /// Returns cumulative Career funds credited by MC3 StageRecovery and stock vessel recovery
        /// at or after <paramref name="startUT"/>.
        /// </summary>
        /// <param name="startUT">Minimum Universal Time in seconds (inclusive).</param>
        public static double GetRecoveredFundsSince(double startUT)
        {
            return MC3LedgerService.GetRecoveredFundsSince(startUT);
        }

        /// <summary>
        /// Evaluates a live or unloaded <see cref="Vessel"/> using Core MC3's <c>StageRecoveryEngine</c>
        /// stage-partitioning, parachute, landing-leg (including modded legs), and powered-landing math.
        /// </summary>
        /// <param name="vessel">Target vessel to evaluate; <c>null</c> returns a safe zeroed estimate.</param>
        /// <returns>Read-only <see cref="MC3VesselRecoveryEstimate"/> summary for the vessel.</returns>
        public static MC3VesselRecoveryEstimate EvaluateVesselRecovery(Vessel vessel)
        {
            return StageRecoveryEngine.EvaluateVesselRecovery(vessel);
        }

        internal static void NotifyStageRecovered(StageRecoveryRefundInfo info)
        {
            if (info == null || info.RecoveredFunds <= 0.0)
                return;

            MC3LedgerService.RecordRecoveryRefund(info);

            Action<StageRecoveryRefundInfo> handler = OnStageRecovered;
            if (handler == null)
                return;

            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                Action<StageRecoveryRefundInfo> cb = listeners[i] as Action<StageRecoveryRefundInfo>;
                if (cb == null)
                    continue;

                try
                {
                    cb(info.Clone());
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Api] OnStageRecovered listener error: " + ex.Message);
                }
            }
        }

        internal static void SaveLedgerAndRefunds(ConfigNode parentNode)
        {
            MC3LedgerService.Save(parentNode);
        }

        internal static void LoadLedgerAndRefunds(ConfigNode parentNode)
        {
            MC3LedgerService.Load(parentNode);
        }

        // =====================================================================
        // Contract Completion Telemetry Hook
        // =====================================================================
        internal static void NotifyContractCompletedTelemetry(MC3ContractTelemetry telemetry)
        {
            Action<MC3ContractTelemetry> handler = OnContractCompletedTelemetry;
            if (handler == null || telemetry == null)
                return;

            Delegate[] listeners = handler.GetInvocationList();
            for (int i = 0; i < listeners.Length; i++)
            {
                Action<MC3ContractTelemetry> cb = listeners[i] as Action<MC3ContractTelemetry>;
                if (cb == null)
                    continue;

                try
                {
                    cb(telemetry);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3Api] OnContractCompletedTelemetry listener error: " + ex.Message);
                }
            }
        }

        // =====================================================================
        // On-Demand Breakdown / Repair Contract Hook
        // =====================================================================

        /// <summary>
        /// Creates a targeted Satellite or Station Repair contract for an active vessel,
        /// optionally offering and accepting it immediately in <see cref="ContractSystem"/>.
        /// </summary>
        /// <param name="request">Target vessel details, optional custom title/briefing, and reward parameters.</param>
        /// <param name="error">Populated with a human-readable error message when creation fails.</param>
        /// <returns>The created <see cref="Contract"/>, or <c>null</c> if preconditions failed.</returns>
        public static Contract RequestRepairContract(MC3RepairContractRequest request, out string error)
        {
            if (request == null)
            {
                error = "Repair contract request cannot be null.";
                return null;
            }

            if (request.IsStation)
                return MCE_Repair_Station.CreateTargeted(request, out error);

            return MCE_Repair_Goal.CreateTargeted(request, out error);
        }
    }
}
