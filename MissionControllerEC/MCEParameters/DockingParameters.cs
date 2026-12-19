using System;
using UnityEngine;
using Contracts;
using KSP;
using KSPAchievements;
using KSP.Localization;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEParameters
{
   
    #region Target Docking Goal
    public class TargetDockingGoal : ContractParameter
    {
        private string targetDockingID;
        private string targetDockingName;
        private bool updated = false;
        private static bool DockedTrue = false;

        public TargetDockingGoal()
        {
        }


        public static string ItargetDockingName(ContractParameter cp)
        {
            TargetDockingGoal instance = (TargetDockingGoal)cp;
            return instance.targetDockingName;
        }

        public static string ItargetDockingID(ContractParameter cp)
        {
            TargetDockingGoal instance = (TargetDockingGoal)cp;
            return instance.targetDockingID;
        }

        internal static bool isDockedTrue
        {
            get { return DockedTrue; }
            private set { }
        }

        public TargetDockingGoal(string targetID, string targetName)
        {
            this.targetDockingID = targetID;
            this.targetDockingName = targetName;
        }

        // Bug fix — Lesson learned: Keep TargetDockingGoal synced with StationExpansionParameter's
        // Part.flightID station resolution so visiting ships or docking root shifts cannot soft-lock docking.
        internal void UpdateTargetVessel(string targetID, string targetName)
        {
            if (this.State == ParameterState.Complete)
                return;

            if (!string.IsNullOrEmpty(targetID))
                this.targetDockingID = targetID;
            if (!string.IsNullOrEmpty(targetName))
                this.targetDockingName = targetName;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000204") + " " + targetDockingName + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000204 = Dock with Vessel:\n 
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000205") + " " + targetDockingName;		// #autoLOC_MissionController2_1000205 = Dock with Vessel: \n
        }

        protected override void OnRegister()
        {
            updated = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onPartCouple.Add(onPartCouple);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onPartCouple.Remove(onPartCouple);
                updated = false;
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetDockingID, string.Empty, targetDockingID, "VesselID");
            Tools.ContractLoadCheck(node, ref targetDockingName, "Target Vessel", targetDockingName, "VesselName");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("VesselID", targetDockingID ?? string.Empty);
            node.AddValue("VesselName", targetDockingName ?? "Target Vessel");
        }

        // MC3-REVIEW: Modernized docking check with active/complete guards and safe name/ID matching.
        private void onPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if (this.State == ParameterState.Complete || Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null ||
                action.from?.vessel == null || action.to?.vessel == null)
                return;

            Vessel fromV = action.from.vessel;
            Vessel toV = action.to.vessel;

            bool matchesId = !string.IsNullOrEmpty(targetDockingID) &&
                (string.Equals(targetDockingID, fromV.id.ToString(), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(targetDockingID, toV.id.ToString(), StringComparison.OrdinalIgnoreCase));

            bool matchesName = !string.IsNullOrEmpty(targetDockingName) &&
                (string.Equals(targetDockingName, fromV.vesselName, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(targetDockingName, toV.vesselName, StringComparison.OrdinalIgnoreCase));

            if (matchesId || matchesName)
            {
                ScreenMessages.PostScreenMessage("Docked with target vessel (" + (targetDockingName ?? "Target") + ") — Docking Goal Complete!", 5f, ScreenMessageStyle.UPPER_CENTER);
                DockedTrue = true;
                base.SetComplete();
                if (!string.IsNullOrEmpty(fromV.vesselName))
                    fromV.vesselName = fromV.vesselName.Replace("(Repair)", "").Trim();
                if (!string.IsNullOrEmpty(toV.vesselName))
                    toV.vesselName = toV.vesselName.Replace("(Repair)", "").Trim();
            }
            else if (fromV.isActiveVessel || toV.isActiveVessel)
            {
                ScreenMessages.PostScreenMessage("Docked vessel did not match contract target (" + (targetDockingName ?? "Target") + ").", 4f, ScreenMessageStyle.UPPER_CENTER);
            }
        }
    }
    #endregion

    #region Two-Launch Rendezvous & Docking Goal
    // MC3-REVIEW: Gemini-style 2-launch orbital docking goal using stock part.launchID != and launchTime > DateAccepted.
    public class TwoLaunchDockingGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private bool registered;

        public TwoLaunchDockingGoal()
        {
        }

        public TwoLaunchDockingGoal(CelestialBody target)
        {
            this.targetBody = target;
        }

        protected override string GetHashString()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return "Two-Launch Docking in Orbit of " + bodyName + " " + (Root != null ? Root.MissionSeed.ToString() : "");
        }

        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return "Launch 2 separate vessels & dock in orbit of " + bodyName;
        }

        protected override void OnRegister()
        {
            registered = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onPartCouple.Add(OnPartCouple);
                registered = true;
            }
        }

        protected override void OnUnregister()
        {
            if (registered)
            {
                GameEvents.onPartCouple.Remove(OnPartCouple);
                registered = false;
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyId = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetBody", bodyId);
        }

        private void OnPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if (this.State == ParameterState.Complete || Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null ||
                action.from?.vessel == null || action.to?.vessel == null)
                return;

            Vessel fromV = action.from.vessel;
            Vessel toV = action.to.vessel;

            if (!fromV.isActiveVessel && !toV.isActiveVessel)
                return;

            if (targetBody != null)
            {
                bool atBody = (fromV.mainBody == targetBody && fromV.situation == Vessel.Situations.ORBITING) ||
                              (toV.mainBody == targetBody && toV.situation == Vessel.Situations.ORBITING);
                if (!atBody)
                    return;
            }

            if (action.from.launchID == action.to.launchID)
            {
                ScreenMessages.PostScreenMessage(
                    "Docking must be between 2 separate launches (single-launch undock/redock does not count).",
                    5f,
                    ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            if (fromV.launchTime <= Root.DateAccepted || toV.launchTime <= Root.DateAccepted)
            {
                ScreenMessages.PostScreenMessage(
                    "Both docked vessels must be launched after accepting this contract.",
                    5f,
                    ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            ScreenMessages.PostScreenMessage(
                "Two-launch orbital docking complete!",
                5f,
                ScreenMessageStyle.UPPER_CENTER);
            base.SetComplete();
        }
    }
    #endregion

}
