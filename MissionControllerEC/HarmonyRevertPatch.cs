using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.UI.Dialogs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    /// <summary>
    /// One-time Harmony bootstrapper that installs MC3's stock-revert interception patches
    /// at the Main Menu without duplicate patching across scene reloads.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    internal class HarmonyRevertBootstrap : MonoBehaviour
    {
        private static bool isPatched;

        private void Awake()
        {
            if (isPatched)
                return;

            isPatched = true;
            var harmony = new Harmony("MissionControllerEC.RevertPatch");
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            if (Log != null)
                Log.Info("HarmonyRevertPatch initialized.");
        }
    }

    /// <summary>
    /// Routes stock KSP revert actions (ESC Pause Menu, FlightDriver direct calls, and post-crash
    /// Flight Results revert buttons) to MC3's Paid Simulation Revert window when enabled.
    /// </summary>
    internal static class HarmonyRevertPatch
    {
        private static readonly FieldInfo PauseMenuFetchField =
            typeof(PauseMenu).GetField("fetch", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo[] PauseMenuDialogFields = FindPauseMenuDialogFields();

        private static FieldInfo[] FindPauseMenuDialogFields()
        {
            FieldInfo[] allFields = typeof(PauseMenu).GetFields(
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var dialogFields = new List<FieldInfo>();
            foreach (FieldInfo field in allFields)
            {
                if (field.FieldType == typeof(PopupDialog))
                    dialogFields.Add(field);
            }
            return dialogFields.ToArray();
        }

        /// <summary>
        /// Returns true only when MC3 Paid Simulation Revert should intercept stock revert:
        /// in Flight, in Career or Science mode, with MCERevertAllow enabled, and not already
        /// executing an approved revert from RevertWindow.
        /// </summary>
        private static bool ShouldInterceptRevert()
        {
            if (RevertWindow.IsExecutingApprovedRevert)
                return false;

            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
                return false;

            Game game = HighLogic.CurrentGame;
            if (game == null)
                return false;

            // Sandbox and non-progression modes always use stock revert normally.
            if (game.Mode != Game.Modes.CAREER && game.Mode != Game.Modes.SCIENCE_SANDBOX)
                return false;

            // MCE_IntergratedSettings3 uses GameMode.CAREER, so it may be null in Science mode.
            MCE_IntergratedSettings3 settings = game.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool paidRevertEnabled = settings != null
                ? settings.MCERevertAllow
                : game.Mode == Game.Modes.SCIENCE_SANDBOX;

            if (!paidRevertEnabled)
                return false;

            return FlightDriver.CanRevertToPrelaunch || FlightDriver.CanRevertToPostInit;
        }

        /// <summary>
        /// Shared Harmony prefix handler: closes any blocking KSP pause or post-crash summary UI,
        /// opens MC3's RevertWindow, and skips the free stock revert when interception is active.
        /// </summary>
        internal static bool TryRedirectToPaidRevert()
        {
            if (!ShouldInterceptRevert())
                return true;

            // Bug fix — Lesson learned: Close PauseMenu before opening RevertWindow so the two
            // windows never overlap and cancelling RevertWindow does not leave the game stuck paused.
            if (PauseMenu.isOpen)
                PauseMenu.Close();

            // Close the post-crash Flight Results dialog if its Revert button triggered this call.
            if (FlightResultsDialog.isDisplaying)
                FlightResultsDialog.Close();

            ClearRevertingDialogsAndMessages();
            ScheduleDelayedCleanup();

            RevertWindow.Open(MissionControllerEC.toolbarControl_MCERevert);
            return false;
        }

        /// <summary>
        /// Dismisses and destroys any leftover KSP "Reverting Flight" PopupDialogs (via PauseMenu
        /// reflection and child TMP/UI text scan) as well as any matching ScreenMessages.
        /// </summary>
        internal static void ClearRevertingDialogsAndMessages()
        {
            // Sweep PauseMenu's PopupDialog fields, active scene PopupDialogs, and any matching ScreenMessages.
            if (PauseMenuFetchField != null)
            {
                PauseMenu pauseMenu = PauseMenuFetchField.GetValue(null) as PauseMenu;
                if (pauseMenu != null)
                {
                    foreach (FieldInfo field in PauseMenuDialogFields)
                    {
                        PopupDialog dlg = field.GetValue(pauseMenu) as PopupDialog;
                        if (dlg != null)
                            dlg.Dismiss();
                    }
                }
            }

            PopupDialog.DismissPopup("Reverting Flight");
            PopupDialog.DismissPopup("RevertingFlight");

            foreach (PopupDialog dlg in UnityEngine.Object.FindObjectsOfType<PopupDialog>())
            {
                if (dlg == null)
                    continue;

                if (IsRevertPopupDialog(dlg))
                {
                    dlg.Dismiss();
                    UnityEngine.Object.Destroy(dlg.gameObject);
                }
            }

            ClearRevertingScreenMessage();
        }

        private static bool IsRevertPopupDialog(PopupDialog dlg)
        {
            if (dlg.dialogToDisplay != null)
            {
                if (ContainsRevertText(dlg.dialogToDisplay.name) ||
                    ContainsRevertText(dlg.dialogToDisplay.title))
                    return true;
            }

            foreach (TMP_Text tmp in dlg.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp != null && ContainsRevertText(tmp.text))
                    return true;
            }

            foreach (Text uiText in dlg.GetComponentsInChildren<Text>(true))
            {
                if (uiText != null && ContainsRevertText(uiText.text))
                    return true;
            }

            return false;
        }

        private static bool ContainsRevertText(string text)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf("Revert", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Removes any active KSP "Reverting Flight" ScreenMessage pill from the upper-center HUD.
        /// </summary>
        internal static void ClearRevertingScreenMessage()
        {
            if (ScreenMessages.Instance == null || ScreenMessages.Instance.ActiveMessages == null)
                return;

            List<ScreenMessage> active = ScreenMessages.Instance.ActiveMessages;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ScreenMessage msg = active[i];
                if (msg != null && !string.IsNullOrEmpty(msg.message) &&
                    msg.message.IndexOf("Reverting Flight", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ScreenMessages.RemoveMessage(msg);
                }
            }
        }

        private static void ScheduleDelayedCleanup()
        {
            var runnerObj = new GameObject("MCE_RevertPopupCleanup");
            runnerObj.AddComponent<RevertCleanupRunner>();
        }

        private class RevertCleanupRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                yield return null;
                ClearRevertingDialogsAndMessages();
                yield return new WaitForSecondsRealtime(0.05f);
                ClearRevertingDialogsAndMessages();
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Intercepts PauseMenu's "Revert Flight" button handler before it calls
        /// PopupDialog.SpawnPopupDialog("RevertingFlight", ...) so the empty stock
        /// "Reverting Flight" dialog is never spawned in the first place.
        /// </summary>
        // Bug fix — Lesson learned: In KSP's PauseMenu.<draw>b__25_1, clicking "Revert Flight"
        // calls drawRevertOptions() first to build the button list and THEN spawns a
        // "RevertingFlight" PopupDialog right after drawRevertOptions() returns. This little
        // stubborn popup banner was a pain in my ass to fix for sure — kept coming back like
        // a bad habit until we intercepted <draw>b__25_1 directly!
        [HarmonyPatch]
        private static class PauseMenuRevertButtonPatch
        {
            private static bool Prepare()
            {
                return TargetMethod() != null;
            }

            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(PauseMenu), "<draw>b__25_1");
            }

            private static bool Prefix()
            {
                return TryRedirectToPaidRevert();
            }
        }

        [HarmonyPatch(typeof(PauseMenu), "drawRevertOptions")]
        private static class PauseMenuDrawRevertOptionsPatch
        {
            // Bug fix — Lesson learned: PauseMenu.drawRevertOptions returns DialogGUIBase[];
            // initialize __result to an empty array when skipping so KSP never dereferences null.
            private static bool Prefix(ref DialogGUIBase[] __result)
            {
                if (!TryRedirectToPaidRevert())
                {
                    __result = new DialogGUIBase[0];
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(FlightDriver), nameof(FlightDriver.RevertToLaunch))]
        private static class FlightDriverRevertToLaunchPatch
        {
            private static bool Prefix()
            {
                return TryRedirectToPaidRevert();
            }
        }

        [HarmonyPatch(typeof(FlightDriver), nameof(FlightDriver.RevertToPrelaunch), new[] { typeof(EditorFacility) })]
        private static class FlightDriverRevertToPrelaunchPatch
        {
            private static bool Prefix()
            {
                return TryRedirectToPaidRevert();
            }
        }
    }
}
