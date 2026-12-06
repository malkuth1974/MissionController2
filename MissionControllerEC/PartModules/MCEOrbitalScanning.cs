using KSP.Localization;
using MissionControllerEC.MCEParameters;

namespace MissionControllerEC.PartModules
{
    class MCEOrbitalScanning : PartModule
    {
        [KSPField(isPersistant = true)]
        public static bool doOrbitResearch = false;

        [KSPField(isPersistant = false, guiActive = true, guiName = "Ionization chamber ready to scan:")]
        private bool probeOrbitResearch = false;

        [KSPField(isPersistant = false, guiActive = true, guiName = "Starting Scan:")]
        private bool scanStart = false;

        [KSPField(isPersistant = false, guiActive = true, guiName = "Scan Status:")]
        private string scanStatus = "Standby";

        private bool wasInScanZone = false;

        [KSPEvent(guiActive = true, guiName = "Ionization Scan(Contract)", active = true)]
        public void StartResearchMCE()
        {           
          checkVesselResearch();           
        }

        [KSPAction("Start Scanning")]
        public void ToggleAction(KSPActionParam param)
        {
            StartResearchMCE();
        }

        public void checkVesselResearch()
        {
            OrbitalScanZoneParameter zone = OrbitalScanZoneParameter.FindActiveForVessel(FlightGlobals.ActiveVessel);
            if (zone != null && !zone.IsInScanZone)
            {
                doOrbitResearch = false;
                scanStart = false;
                ScreenMessages.PostScreenMessage("Enter the highlighted Green Orbital Scan Zone before starting the Ionization Scan.");
                return;
            }

            if (probeOrbitResearch == true)
            {
                doOrbitResearch = true;
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000248"));		// #autoLOC_MissionController2_1000248 = Ionization Chamber Filling, Please Stand By...
            }
            else
            {
                doOrbitResearch = false;
                scanStart = false;
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000249"));		// #autoLOC_MissionController2_1000249 = Vessel Needs to be In Orbit to Conduct Ionization Scan
            }
        }

        public override void OnUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || this.vessel != FlightGlobals.ActiveVessel)
                return;

            OrbitalScanZoneParameter zone = OrbitalScanZoneParameter.FindActiveForVessel(FlightGlobals.ActiveVessel);
            if (doOrbitResearch && zone != null)
            {
                // Keep doOrbitResearch armed across passes so multi-minute scans pause
                // outside the Scan Zone and automatically resume on re-entry.
                if (wasInScanZone && !zone.IsInScanZone)
                    ScreenMessages.PostScreenMessage("Left Orbital Scan Zone — Scan Paused. Re-enter Scan Zone to resume.");
                else if (!wasInScanZone && zone.IsInScanZone)
                    ScreenMessages.PostScreenMessage("Entered Orbital Scan Zone — Resuming Ionization Scan.");

                wasInScanZone = zone.IsInScanZone;
                scanStatus = zone.IsInScanZone ? "Scanning (In Zone)" : "Paused — Re-enter Scan Zone";
            }
            else
            {
                wasInScanZone = zone != null && zone.IsInScanZone;
                scanStatus = doOrbitResearch ? "Scanning" : (wasInScanZone ? "In Zone — Ready" : "Standby");
            }

            if (doOrbitResearch == true)
            {
                scanStart = true;
            }
            else { scanStart = false; }

            if (FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING && (zone == null || zone.IsInScanZone))
            {
                probeOrbitResearch = true;
            }
            else
                probeOrbitResearch = false;
        }
    }
    
}
