using Contracts;
using KSP;
using KSP.Localization;
using KSPAchievements;
using MCE_KacWrapper;
using MissionControllerEC.PartModules;
using System;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEParameters
{
    #region PartGoal
    public class PartGoal : ContractParameter
    {
        private String partName = "";
        private String partName2 = "";
        private int partCount = 0;
        private int maxPartCount = 0;
        private bool twoPartsTrue = false;
        private bool updated = false;
        private bool disableRecheck = false;
        private bool requireOrbit = false;

        public PartGoal()
        {
        }

        /// <summary>
        /// Used to get the Partname of this ContractParameter
        /// </summary>
        /// <param name="cp">Instance of this parameter</param>
        /// <returns>returns the actual name of part</returns>
        public static string iPartName(ContractParameter cp)
        {
            PartGoal instance = (PartGoal)cp;
            return instance.partName;
        }

        public PartGoal(string name, string name2, int maxCount, bool partTrue)
            : this(name, name2, maxCount, partTrue, false)
        {
        }

        public PartGoal(string name, string name2, int maxCount, bool partTrue, bool requireOrbit)
        {
            this.partName = name;
            this.partName2 = name2;
            this.maxPartCount = maxCount;
            this.twoPartsTrue = partTrue;
            this.requireOrbit = requireOrbit;
        }

        public PartGoal(string name, int maxCount, bool disableRecheck)
        {
            this.partName = name;
            this.maxPartCount = maxCount;
            this.disableRecheck = disableRecheck;

        }

        protected override string GetHashString()
        {
            if (twoPartsTrue)
                return Localizer.Format("#autoLOC_MissionController2_1000227") + " " + maxPartCount + " " + Localizer.Format("#autoLOC_MissionController2_1000228") + " " + partName + " " + Localizer.Format("#autoLOC_MissionController2_1000229") + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000227 = You Must Have 		// #autoLOC_MissionController2_1000228 =  Part Type 		// #autoLOC_MissionController2_1000229 =  On your vessel
            else
                return Localizer.Format("#autoLOC_MissionController2_1000230") + " " + maxPartCount + " " + Localizer.Format("#autoLOC_MissionController2_1000231") + " " + partName + " " + Localizer.Format("#autoLOC_MissionController2_1000232") + " " + partName2 + " " + Localizer.Format("#autoLOC_MissionController2_1000233") + " " + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000230 = You Must Have 		// #autoLOC_MissionController2_1000231 =  Part Type 		// #autoLOC_MissionController2_1000232 =  or 		// #autoLOC_MissionController2_1000233 =  On your vessel
        }
        protected override string GetTitle()
        {
            string baseTitle = Localizer.Format("#autoLOC_MissionController2_1000234") + " " + partName;		// #autoLOC_MissionController2_1000234 = Have part type 
            if (!string.IsNullOrEmpty(partName2) &&
                !partName2.Equals("Error Defaults Loaded", StringComparison.Ordinal) &&
                !partName2.Equals(partName, StringComparison.Ordinal))
            {
                baseTitle += " or " + partName2;
            }
            if (Optional)
                baseTitle += requireOrbit ? " (Optional, In Orbit)" : " (Optional)";
            return baseTitle;
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = requireOrbit;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !disableRecheck && !requireOrbit)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
            else { }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel)
                CheckPartGoal(FlightGlobals.ActiveVessel);
            else { }
        }

        protected override void OnLoad(ConfigNode node)
        {          
            Tools.ContractLoadCheck(node, ref partName, "Error Defaults Loaded", partName, "partname");
            Tools.ContractLoadCheck(node, ref partName2, "Error Defaults Loaded", partName2, "partname2");
            Tools.ContractLoadCheck(node, ref maxPartCount, 1, maxPartCount, "maxcount");
            Tools.ContractLoadCheck(node, ref requireOrbit, false, requireOrbit, "requireorbit");
            Tools.ContractLoadCheck(node, ref disableRecheck, false, disableRecheck, "disablerecheck");
        }
        protected override void OnSave(ConfigNode node)
        {

            node.AddValue("partname", partName);
            node.AddValue("partname2", partName2);
            node.AddValue("maxcount", maxPartCount);
            node.AddValue("requireorbit", requireOrbit);
            node.AddValue("disablerecheck", disableRecheck);
        }

        public void CheckPartGoal(Vessel vessel)
        {
            if (vessel == null || this.State == ParameterState.Complete)
                return;
            if (vessel.situation == Vessel.Situations.PRELAUNCH)
                return;
            if (requireOrbit && vessel.situation != Vessel.Situations.ORBITING)
                return;
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    partCount = 0;
                    foreach (Part p in vessel.Parts)
                    {
                        if (p?.partInfo != null && (p.partInfo.title.Equals(partName) || p.partInfo.title.Equals(partName2)))
                        {
                            partCount++;
                        }
                    }
                    if (partCount > 0 && partCount >= maxPartCount)
                    {
                        base.SetComplete();
                    }
                }
            }
        }
        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
    }
    #endregion
    #region Repair Panel Part Check
    public class RepairPanelPartCheck : ContractParameter
    {
        private string TitleName;
        private string ShipVesselID;
        private string ShipName;
        private string SavedOriginalID = "NONE";
        private uint repairPanelFlightId = 0;
        internal uint RepairPanelFlightId => repairPanelFlightId;
        private bool updated = false;
        //bool must be static and global for check.

        public RepairPanelPartCheck()
        {
        }

        public RepairPanelPartCheck(string title, string vesselId, string vesselName, uint repairPanelFlightId = 0)
        {
            this.TitleName = title;
            this.ShipVesselID = vesselId;
            this.ShipName = vesselName;
            this.repairPanelFlightId = repairPanelFlightId;
        }

        protected override string GetHashString()
        {
            string title = TitleName ?? string.Empty;
            string ship = ShipName ?? string.Empty;
            string seed = this.Root != null ? this.Root.MissionSeed.ToString() : "0";
            return title + " " + ship + seed;
        }
        protected override string GetTitle()
        {
            string title = TitleName ?? string.Empty;
            string ship = ShipName ?? string.Empty;
            if (string.IsNullOrEmpty(title))
                return string.IsNullOrEmpty(ship) ? "Repair Target Vessel" : "Repair " + ship;
            if (string.IsNullOrEmpty(ship) || title.IndexOf(ship, StringComparison.OrdinalIgnoreCase) >= 0)
                return title;
            return title + " " + ship;
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight)
                CheckIfRepaired(FlightGlobals.ActiveVessel);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                GameEvents.onPartCouple.Add(onPartCouple);
                GameEvents.onVesselWasModified.Add(onVesselWasModified);
                updated = true;
            }
            else { }
        }
        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
                GameEvents.onPartCouple.Remove(onPartCouple);
                GameEvents.onVesselWasModified.Remove(onVesselWasModified);
            }
            else { }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref TitleName, "Error Defaults Loaded",TitleName, "titlename");
            Tools.ContractLoadCheck(node, ref ShipVesselID, "Defaults Loaded", ShipVesselID, "vesselid");
            Tools.ContractLoadCheck(node, ref ShipName, "Error Defaults Loaded", ShipName, "shipname");
            Tools.ContractLoadCheck(node, ref SavedOriginalID, "Error Defaults Loaded", SavedOriginalID, "savedid");
            if (!uint.TryParse(node.GetValue("repairpanelflightid"), out repairPanelFlightId))
                repairPanelFlightId = 0;
        }
        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("titlename", TitleName);
            node.AddValue("vesselid", ShipVesselID);
            node.AddValue("shipname", ShipName);
            node.AddValue("savedid", SavedOriginalID);
            node.AddValue("repairpanelflightid", repairPanelFlightId);
        }

        /// <summary>
        /// Finds the Vessel (loaded or unloaded) that currently contains a part with the given immutable flightID.
        /// </summary>
        internal static Vessel FindVesselByPartFlightId(uint flightId)
        {
            if (flightId == 0 || FlightGlobals.Vessels == null)
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v == null)
                    continue;

                if (v.loaded && v.Parts != null)
                {
                    for (int p = 0; p < v.Parts.Count; p++)
                    {
                        if (v.Parts[p] != null && v.Parts[p].flightID == flightId)
                            return v;
                    }
                }
                else if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
                {
                    for (int p = 0; p < v.protoVessel.protoPartSnapshots.Count; p++)
                    {
                        if (v.protoVessel.protoPartSnapshots[p] != null && v.protoVessel.protoPartSnapshots[p].flightID == flightId)
                            return v;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Finds the first RepairPanel part's flightID on a given vessel (used to backfill legacy contracts).
        /// </summary>
        internal static uint FindFirstRepairPanelFlightId(Vessel v)
        {
            if (v == null)
                return 0;

            if (v.loaded && v.Parts != null)
            {
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    Part p = v.Parts[i];
                    if (p != null && p.Modules != null && p.Modules.Contains("RepairPanel"))
                        return p.flightID;
                }
            }
            else if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
            {
                for (int i = 0; i < v.protoVessel.protoPartSnapshots.Count; i++)
                {
                    ProtoPartSnapshot ps = v.protoVessel.protoPartSnapshots[i];
                    if (ps == null || ps.modules == null)
                        continue;
                    for (int m = 0; m < ps.modules.Count; m++)
                    {
                        if (ps.modules[m] != null && ps.modules[m].moduleName == "RepairPanel")
                            return ps.flightID;
                    }
                }
            }
            return 0;
        }

        private void EnsureFlightIdCached()
        {
            if (repairPanelFlightId != 0 || FlightGlobals.Vessels == null)
                return;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v == null)
                    continue;
                string vid = v.id.ToString();
                if (vid == ShipVesselID || vid == SavedOriginalID)
                {
                    uint found = FindFirstRepairPanelFlightId(v);
                    if (found != 0)
                    {
                        repairPanelFlightId = found;
                        break;
                    }
                }
            }
        }

        private void RefreshOwnerVesselFromFlightId()
        {
            if (repairPanelFlightId == 0)
                return;

            Vessel owner = FindVesselByPartFlightId(repairPanelFlightId);
            if (owner != null)
            {
                if (SavedOriginalID == "NONE")
                    SavedOriginalID = ShipVesselID;
                ShipVesselID = owner.id.ToString();
            }
        }

        private void CheckIfRepaired(Vessel name)
        {
            if (SavedOriginalID == "NONE")
            {
                SavedOriginalID = ShipVesselID;
            }

            EnsureFlightIdCached();

            if (!RepairPanel.repair)
                return;

            // Bug fix — Lesson learned: Docking or Klaw-grabbing merges the target satellite into
            // the tug's Vessel.id, so matching by immutable Part.flightID (with vesselId fallback
            // for legacy saves) guarantees completion even on combined vessels.
            bool partMatches = repairPanelFlightId != 0 && RepairPanel.repairedFlightId == repairPanelFlightId;
            bool vesselIdMatches = ShipVesselID == RepairPanel.vesselId || SavedOriginalID == RepairPanel.vesselId;
            bool combinedVesselOwnsPart = false;
            if (!partMatches && !vesselIdMatches && repairPanelFlightId != 0)
            {
                Vessel owner = FindVesselByPartFlightId(repairPanelFlightId);
                if (owner != null && owner.id.ToString() == RepairPanel.vesselId)
                    combinedVesselOwnsPart = true;
            }

            if (partMatches || vesselIdMatches || combinedVesselOwnsPart)
            {
                base.SetComplete();
            }
        }

        private void onVesselWasModified(Vessel v)
        {
            if (!HighLogic.LoadedSceneIsFlight)
                return;

            EnsureFlightIdCached();
            RefreshOwnerVesselFromFlightId();
        }

        private void onPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if (action.from == null || action.from.vessel == null || action.to == null || action.to.vessel == null)
                return;

            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel)
            {
                Log.Info("Docked FROM: " + action.from.vessel.vesselName);
                Log.Info("Docked TO: " + action.to.vessel.vesselName);

                Log.Info("Docked TO Type Vessel: " + action.to.vessel.vesselType);

                Log.Info("Docked FROM ID: " + action.from.vessel.id.ToString());
                Log.Info("Docked TO ID: " + action.to.vessel.id.ToString());

                if (action.from.vessel.id.ToString() == ShipVesselID || action.to.vessel.id.ToString() == ShipVesselID)
                {
                    Log.Info("saved vessel Id Changed to new docking ID for vessel " + ShipName);
                    ShipVesselID = action.from.vessel.id.ToString();
                    SavedOriginalID = action.to.vessel.id.ToString();
                }
                else Log.Info("Docked to vessel was not repair vessel, no ID change needed");

                EnsureFlightIdCached();
                RefreshOwnerVesselFromFlightId();
            }
            else { }
        }
        public void flightReady()
        {
            EnsureFlightIdCached();
            RefreshOwnerVesselFromFlightId();
            if (this.State != ParameterState.Complete)
                base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            EnsureFlightIdCached();
            RefreshOwnerVesselFromFlightId();
            if (this.State != ParameterState.Complete)
                base.SetIncomplete();
        }
    }
    #endregion

    #region Satellite Core Check
    public class satelliteCoreCheck : ContractParameter
    {
     
        private string satType = "none";
        private float frequency = 1;
        private float Moduletype = 1;
        private CelestialBody targetBody;
        public static bool SatelliteCalled = false;
        public static bool APReady = true;
        public static bool PEReady = true;

        //Should not have to Save Or Load these Below Values, since they are changed on spot by MCECommunicationsCore rather not use static but for now they work.
        public static string testSatType = "test";
        public static float testModuleType = 0;
        public static float testFreq = 0;
        private static float lastMismatchMessageTime = -10f;
        //Below Values set up Delegte and the two events that communicate between Parameter and PartModules.
        public delegate void OnSatelliteCall();
        public event OnSatelliteCall ChangeBool;
        public event OnSatelliteCall SatelliteTest;

        public satelliteCoreCheck()
        {
        }

        public satelliteCoreCheck(string typeSatellite,float satFrequency,float SatModule,CelestialBody body)
        {
            this.satType = typeSatellite;
            this.frequency = satFrequency;
            this.Moduletype = SatModule;
            this.targetBody = body;
        }
        
        internal string TargetSatType => satType;
        internal float TargetFrequency => frequency;
        internal CelestialBody TargetBody => targetBody;

        protected override string GetHashString()
        {
            return "Transmit Data (" + satType + " | Freq: " + frequency.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ") " + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Transmit Data: {0} | Freq: {1:0.0}", satType, frequency);
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
            {
                if (APReady && PEReady)
                {
                    checkPartDataPacket();
                }
                else { }
            }
            else { }
        }
       

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref satType, "Communication", satType, "typeofsat");
            Tools.ContractLoadCheck(node, ref frequency, 0, frequency, "frequency");
            Tools.ContractLoadCheck(node, ref Moduletype, 0, Moduletype, "moduletype");
            Tools.ContractLoadCheck(node, ref SatelliteCalled, false, SatelliteCalled, "satcalled");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("typeofsat", satType);
            node.AddValue("frequency", frequency);
            node.AddValue("moduletype", Moduletype);
            node.AddValue("satcalled", SatelliteCalled);
        }

        public void checkPartDataPacket()
        {
            if (SatelliteCalled == true)
            {
                Log.Info("Satellite Called Checking If satellite has matching type and frequency");
                if (string.Equals(testSatType, satType, StringComparison.OrdinalIgnoreCase))
                {
                    Log.Info("Satellite Type matches " + satType);
                    if (Math.Abs(testFreq - frequency) < 0.05f)
                    {
                        Log.Info("Satellite Frequency matches " + frequency);
                        base.SetComplete();
                        SatelliteCalled = false;
                        APReady = true;
                        PEReady = true;
                    }
                    else
                    {
                        Log.Info("Satellite Frequency Failed " + frequency);
                    }
                }
                else
                {
                    Log.Info("Satellite Type Failed " + satType);
                }
            }
        }

        protected virtual void OnBoolChanged()
        {
            if (ChangeBool != null)
            {
                ChangeBool();
            }
            else
            {
                //Log.Info("Event fired for OnBoolCharged! In SatelliteCoreCheck Parameter");
            }
        }
        protected virtual void OnSatelliteChanged()
        {
            if (SatelliteTest != null)
            {
                SatelliteTest();
            }
            else
            {
                //Log.Info("Event fired for OnSatelliteChanged! In SatelliteCoreCheck Parameter");
            }
        }

        internal static void SubmitPacket(string satType, float moduleType, float freq)
        {
            testSatType = satType;
            testModuleType = moduleType;
            testFreq = freq;
            SatelliteCalled = true;

            Vessel activeVessel = FlightGlobals.ActiveVessel;
            string lastFailureReason = null;
            bool checkedAnyOnBody = false;

            if (HighLogic.LoadedSceneIsFlight &&
                activeVessel != null &&
                activeVessel.orbit != null &&
                APReady &&
                PEReady &&
                ContractSystem.Instance != null)
            {
                foreach (Contract contract in ContractSystem.Instance.Contracts)
                {
                    if (contract == null || contract.ContractState != Contract.State.Active)
                        continue;

                    foreach (ContractParameter param in contract.AllParameters)
                    {
                        if (!SatelliteCalled)
                            break;

                        if (param is satelliteCoreCheck coreCheck &&
                            coreCheck.State == ParameterState.Incomplete &&
                            activeVessel.orbit.referenceBody.Equals(coreCheck.targetBody))
                        {
                            checkedAnyOnBody = true;
                            coreCheck.checkPartDataPacket();
                            if (SatelliteCalled)
                            {
                                // MC3-REVIEW: Tell player why transmit failed (wrong type or wrong frequency) instead of failing silently.
                                // Bug Fix & Lesson: Playtesters thought satellite contracts were broken when transmitting with a mismatched
                                // type or frequency gave no feedback. Surfacing the exact expected vs. actual values makes debugging obvious.
                                if (!string.Equals(testSatType, coreCheck.satType, StringComparison.OrdinalIgnoreCase))
                                {
                                    lastFailureReason = string.Format(
                                        System.Globalization.CultureInfo.InvariantCulture,
                                        "Transmit Failed: Wrong Satellite Type (core is '{0}', contract requires '{1}').",
                                        testSatType, coreCheck.satType);
                                }
                                else
                                {
                                    lastFailureReason = string.Format(
                                        System.Globalization.CultureInfo.InvariantCulture,
                                        "Transmit Failed: Wrong Frequency (core is {0:0.0}, contract requires {1:0.0}).",
                                        testFreq, coreCheck.frequency);
                                }
                            }
                        }
                    }

                    if (!SatelliteCalled)
                        break;
                }
            }

            if (SatelliteCalled && HighLogic.LoadedSceneIsFlight && (Time.unscaledTime - lastMismatchMessageTime) >= 2.0f)
            {
                if (checkedAnyOnBody && !string.IsNullOrEmpty(lastFailureReason))
                {
                    lastMismatchMessageTime = Time.unscaledTime;
                    ScreenMessages.PostScreenMessage(lastFailureReason, 6f, ScreenMessageStyle.UPPER_CENTER);
                }
                else if (activeVessel != null && activeVessel.orbit != null)
                {
                    lastMismatchMessageTime = Time.unscaledTime;
                    ScreenMessages.PostScreenMessage(
                        "Transmit Failed: No active satellite data contract around " + activeVessel.orbit.referenceBody.bodyName + ".",
                        5f,
                        ScreenMessageStyle.UPPER_CENTER);
                }
            }

            // Always clear after transmit attempt so mismatched values never remain armed across contracts/launches.
            SatelliteCalled = false;
        }

        public satelliteCoreCheck(bool n) 
        {
            //Log.Info("EventTest Fired with Bool Value " + n + " In SatelliteCoreCheck Parameter");
            SetBoolSatelliteCoreValue(n);
        }        
        public satelliteCoreCheck(string a, float b, float c)
        {
            //Log.Info("EventTest Fired with string " + a + "Float " + b + "float " + c + "In SatelliteCoreCheck Parameter");
            SetSatelliteCoreCheck(a, b, c);
        }
        // SetBoolSatelliteCoreValue Communicates Between Parameter and Part Module.
        public void SetBoolSatelliteCoreValue(bool n)
        {
            SatelliteCalled = n;
            OnBoolChanged();
            //Log.Info("Called Bool is now " + n + " In SatelliteCoreCheck Parameter");
        }
        //SetSatelliteCoreCheck Communicates Between Parameter and Part Module.
        public void SetSatelliteCoreCheck(string satType, float ModuleType, float Freq)
        {
            testSatType = satType;
            testModuleType = ModuleType;
            testFreq = Freq;
            OnSatelliteChanged();
            //Log.Info("Satellite Values In Parameters Now Set to string " + satType + "Float " + ModuleType + "float " + Freq + "In SatelliteCoreCheck Parameter");
        }
        public void SetApaBoolSatelliteCoreValue(bool n)
        {
            APReady = n;
            OnBoolChanged();
            //Log.Info("ApA Bool is now " + n + " In SatelliteCoreCheck Parameter");
        }
        public void SetPeABoolSatelliteCoreValue(bool n)
        {
            PEReady = n;
            OnBoolChanged();
            //Log.Info("PeA Bool is now " + n + " In SatelliteCoreCheck Parameter");
        }
          
    }
    #endregion

    #region Orbital Research Part Check
    public class OrbialResearchPartCheck : ContractParameter
    {
        private CelestialBody targetBody;

        private double diff;
        private double savedTime;
        private double missionTime;
        private bool kacCheck = false;
        private bool setTime = true;
        private bool updated = false;
        private double lastTickUT = 0.0;
        private bool isPausedOutsideZone = false;

        public OrbialResearchPartCheck()
        {
        }

        public OrbialResearchPartCheck(CelestialBody target, double Mtime)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000219") + " " + targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000220") + " " + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000219 = Orbit 		// #autoLOC_MissionController2_1000220 =  and conduct Ionization Scan.
        }
        protected override string GetTitle()
        {
            string baseTitle = Tools.AppendBodyIfMissing(Localizer.Format("#autoLOC_MissionController2_1000221"), targetBody);
            if (isPausedOutsideZone && this.State != ParameterState.Complete)
            {
                double remaining = Math.Max(0.0, missionTime - diff);
                return string.Format("{0} (Paused — Re-enter Scan Zone, {1} left)",
                    baseTitle,
                    KSPUtil.PrintTimeCompact(remaining, false));
            }
            return ContractTimerUI.FormatTitleWithRemaining(
                baseTitle + " ",
                missionTime,
                !setTime && !KACWrapper.APIReady,
                diff,
                this.State == ParameterState.Complete);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
            else { }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (this.State == ParameterState.Complete || Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
            {
                CheckIfOrbit(FlightGlobals.ActiveVessel);
            }
        }
        protected override void OnLoad(ConfigNode node)
        {         
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref savedTime, 0, savedTime, "savedtime");
            Tools.ContractLoadCheck(node, ref missionTime, 1000, missionTime, "missiontime");
            Tools.ContractLoadCheck(node, ref diff, 0, diff, "diff");
            Tools.ContractLoadCheck(node, ref setTime, false, setTime, "settime");
            lastTickUT = 0.0;
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("savedtime", savedTime);
            node.AddValue("missiontime", missionTime);
            node.AddValue("diff", diff);
            node.AddValue("settime", setTime);
        }

        private void CheckIfOrbit(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {

                    if (MCEOrbitalScanning.doOrbitResearch)
                    {
                        OrbitalScanZoneParameter zone = GetSiblingScanZoneParameter();
                        if (zone != null && !zone.IsInScanZone)
                        {
                            // Pause cumulative scan progress outside the Scan Zone without resetting diff,
                            // so multi-minute scans resume cleanly on the next orbital pass.
                            isPausedOutsideZone = true;
                            lastTickUT = 0.0;
                            KACHelper.RemoveStockParameterAlarm(this);
                            if (diff > 0.0)
                                ContractTimerUI.Update(this, "Paused — Re-enter Scan Zone", Math.Max(0.0, missionTime - diff), true);
                            return;
                        }

                        isPausedOutsideZone = false;
                        double now = Planetarium.GetUniversalTime();

                        if (HighLogic.LoadedSceneIsFlight && setTime)
                        {
                            contractSetTime();
                            lastTickUT = now;
                        }

                        if (!KACWrapper.APIReady && !setTime)
                        {
                            if (zone != null)
                            {
                                // Cumulative mode: only accumulate elapsed UT while inside the Green Scan Zone.
                                if (lastTickUT <= 0.0 || lastTickUT > now)
                                    lastTickUT = now;
                                diff += Math.Max(0.0, now - lastTickUT);
                                lastTickUT = now;
                            }
                            else
                            {
                                diff = now - savedTime;
                            }

                            if (diff >= missionTime)
                            {
                                KACHelper.RemoveStockParameterAlarm(this);
                                ContractTimerUI.Complete(this, "Orbital Ionization Scan Complete!");
                                base.SetComplete();
                                Log.Info("Time Completed");
                            }
                            else
                            {
                                double remaining = missionTime - diff;
                                KACHelper.EnsureStockParameterAlarm(
                                    this,
                                    KACHelper.TitleOrbitalScan,
                                    now + remaining,
                                    vessel,
                                    detailLabel: Tools.GetCleanBodyName(targetBody));
                                ContractTimerUI.Update(this, "Ionization Scan", remaining, true);
                            }
                        }
                        if (KACWrapper.APIReady && !setTime && kacCheck == false)
                        {
                            double remaining = zone != null ? Math.Max(0.0, missionTime - diff) : missionTime;
                            double alarmUT = now + remaining;
                            KACHelper.CreateAlarmMC2("Wait For Time TO End Orbital Research", alarmUT);
                            kacCheck = true;
                        }
                        if (zone != null && KACWrapper.APIReady && !setTime)
                        {
                            if (lastTickUT <= 0.0 || lastTickUT > now)
                                lastTickUT = now;
                            diff += Math.Max(0.0, now - lastTickUT);
                            lastTickUT = now;
                            if (diff >= missionTime)
                            {
                                ContractTimerUI.Complete(this, "Orbital Ionization Scan Complete!");
                                base.SetComplete();
                            }
                        }
                        else if (zone == null && Planetarium.GetUniversalTime() > diff && kacCheck)
                        {
                            base.SetComplete();
                        }
                    }
                    else { }
                }
                else { }
            }
            else { }
        }

        internal void TickNonFlight()
        {
            if (GetSiblingScanZoneParameter() != null)
                return;

            if (!setTime && savedTime > 0 && !KACWrapper.APIReady)
            {
                diff = Planetarium.GetUniversalTime() - savedTime;
                if (diff >= missionTime)
                {
                    KACHelper.RemoveStockParameterAlarm(this);
                    ContractTimerUI.Complete(this, "Orbital Ionization Scan Complete!");
                    base.SetComplete();
                    Log.Info("Time Completed");
                }
                else
                {
                    KACHelper.EnsureStockParameterAlarm(
                        this,
                        KACHelper.TitleOrbitalScan,
                        savedTime + missionTime,
                        null,
                        detailLabel: Tools.GetCleanBodyName(targetBody));
                    ContractTimerUI.Update(this, "Ionization Scan", missionTime - diff, false);
                }
            }
        }

        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
        public void contractSetTime()
        {
            savedTime = Planetarium.GetUniversalTime();
            setTime = false;
            Log.Info("Time countdown has been set");
        }

        private OrbitalScanZoneParameter GetSiblingScanZoneParameter()
        {
            if (this.Root == null)
                return null;
            for (int i = 0; i < this.Root.ParameterCount; i++)
            {
                OrbitalScanZoneParameter zone = this.Root.GetParameter(i) as OrbitalScanZoneParameter;
                if (zone != null)
                    return zone;
            }
            return null;
        }


    }
    #endregion
    #region Lander Research Part Check
    public class LanderResearchPartCheck : ContractParameter
    {
        private CelestialBody targetBody;

        private double diff;
        private double savedTime;
        private double missionTime;

        private bool setTime = true;
        private bool updated = false;

        public LanderResearchPartCheck()
        {
        }

        public LanderResearchPartCheck(CelestialBody target, double Mtime)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000217") + " " + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000217 = Land Vessel And Conduct Research
        }
        protected override string GetTitle()
        {
            string baseTitle = Tools.AppendBodyIfMissing(Localizer.Format("#autoLOC_MissionController2_1000218"), targetBody);
            return ContractTimerUI.FormatTitleWithRemaining(
                baseTitle + " ",
                missionTime,
                !setTime && !KACWrapper.APIReady,
                diff,
                this.State == ParameterState.Complete);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
            {
                CheckIflanded(FlightGlobals.ActiveVessel);
            }
        }
        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref savedTime, 0, savedTime, "savedtime");
            Tools.ContractLoadCheck(node, ref missionTime, 1000, missionTime, "missiontime");
            Tools.ContractLoadCheck(node, ref diff, 0, diff, "diff");
            Tools.ContractLoadCheck(node, ref setTime, false, setTime, "settime");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);

            node.AddValue("savedtime", savedTime);
            node.AddValue("missiontime", missionTime);
            node.AddValue("diff", diff);

            node.AddValue("settime", setTime);
        }

        private void CheckIflanded(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel && (FlightGlobals.ActiveVessel.situation == Vessel.Situations.LANDED || FlightGlobals.ActiveVessel.situation == Vessel.Situations.SPLASHED))
                {
                    if (MCELanderResearch.doLanderResearch)
                    {
                        if (HighLogic.LoadedSceneIsFlight && setTime)
                        {
                            contractSetTime();
                            KACHelper.EnsureStockParameterAlarm(
                                this,
                                KACHelper.TitleGroundScan,
                                savedTime + missionTime,
                                vessel,
                                forceRefresh: true,
                                detailLabel: Tools.GetCleanBodyName(targetBody));
                        }
                        if (!setTime)
                        {
                            diff = Planetarium.GetUniversalTime() - savedTime;
                            if (diff >= missionTime)
                            {
                                KACHelper.RemoveStockParameterAlarm(this);
                                ContractTimerUI.Complete(this, "Surface Research Scan Complete!");
                                base.SetComplete();
                                Log.Info("Time Completed");
                            }
                            else
                            {
                                KACHelper.EnsureStockParameterAlarm(
                                    this,
                                    KACHelper.TitleGroundScan,
                                    savedTime + missionTime,
                                    vessel,
                                    detailLabel: Tools.GetCleanBodyName(targetBody));
                                ContractTimerUI.Update(this, "Mass Spec Scan", missionTime - diff, true);
                            }
                        }
                        else { }

                    }
                    else { }
                }
            }
            else { }
        }

        internal void TickNonFlight()
        {
            if (!setTime && savedTime > 0 && !KACWrapper.APIReady)
            {
                diff = Planetarium.GetUniversalTime() - savedTime;
                if (diff >= missionTime)
                {
                    KACHelper.RemoveStockParameterAlarm(this);
                    ContractTimerUI.Complete(this, "Surface Research Scan Complete!");
                    base.SetComplete();
                    Log.Info("Time Completed");
                }
                else
                {
                    KACHelper.EnsureStockParameterAlarm(
                        this,
                        KACHelper.TitleGroundScan,
                        savedTime + missionTime,
                        null,
                        detailLabel: Tools.GetCleanBodyName(targetBody));
                    ContractTimerUI.Update(this, "Mass Spec Scan", missionTime - diff, false);
                }
            }
        }

        public void contractSetTime()
        {
            savedTime = Planetarium.GetUniversalTime();
            setTime = false;
            Log.Info("Time countdown has been set");
        }

        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
    }
    #endregion    
    #region Module Goal
    public class ModuleGoal : ContractParameter
    {
        private String moduleName;
        private string moduleName2 = "NoneTest";
        private String ModuleGoalname;
        private bool requireNewVessel = true;
        private bool updated = false;
       
        public ModuleGoal()
        {
        }

        public ModuleGoal(string Modulename, string TitleName, bool requireNewVessel = true)
        {
            this.moduleName = Modulename;
            this.ModuleGoalname = TitleName;
            this.requireNewVessel = requireNewVessel;
        }
        public ModuleGoal(string Modulename, String Modulename2, string TitleName, bool requireNewVessel = true)
        {
            this.moduleName = Modulename;
            this.ModuleGoalname = TitleName;
            this.moduleName2 = Modulename2;
            this.requireNewVessel = requireNewVessel;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000213") + " " + ModuleGoalname + " " + Localizer.Format("#autoLOC_MissionController2_1000214") + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000213 = Must Have  		// #autoLOC_MissionController2_1000214 =  On your vessel
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000215") + " " + ModuleGoalname + " " + Localizer.Format("#autoLOC_MissionController2_1000216");		// #autoLOC_MissionController2_1000215 = Must Have  		// #autoLOC_MissionController2_1000216 =  On your vessel
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
            {
                CheckPartGoal(FlightGlobals.ActiveVessel);
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref moduleName, "ModuleWheelBase", moduleName, "partname");
            Tools.ContractLoadCheck(node, ref moduleName2, "NoneTest", moduleName2, "partname2");
            Tools.ContractLoadCheck(node, ref ModuleGoalname, "Wheels", ModuleGoalname, "modulegoalname");
            Tools.ContractLoadCheck(node, ref requireNewVessel, true, requireNewVessel, "requirenewvessel");
        }
        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("partname", moduleName);
            node.AddValue("partname2", moduleName2);
            node.AddValue("modulegoalname", ModuleGoalname);
            node.AddValue("requirenewvessel", requireNewVessel);
        }

        public void CheckPartGoal(Vessel vessel)
        {
            if (vessel == null || !vessel.isActiveVessel || Root == null)
                return;

            if (requireNewVessel && vessel.launchTime <= this.Root.DateAccepted)
                return;

            foreach (Part p in vessel.parts)
            {
                if (p == null || p.Modules == null)
                    continue;
                foreach (PartModule pm in p.Modules)
                {
                    if (pm != null && (pm.moduleName.Equals(moduleName) || pm.moduleName.Equals(moduleName2)))
                    {
                        base.SetComplete();
                        return;
                    }
                }
            }
        }
        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
    }

    #endregion  



}
