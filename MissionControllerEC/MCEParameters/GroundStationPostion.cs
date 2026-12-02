using System;
using UnityEngine;
using Contracts;
using KSP;
using KSPAchievements;
using KSP.Localization;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEParameters
{
    class GroundStationPostion : ContractParameter
    {
        private FinePrint.Waypoint wp;
        private bool submittedWaypoint;
        private CelestialBody targetBody = Planetarium.fetch.Home;
        private double longitude = 0;
        private double latitude = 0;
        private string stationName = "none";
        private float frequency = 0;
        bool eventsAdded;
        bool freqPass = false;
        private bool PolarRegionLock = false;
        bool angleCheck = false;

        public static float checkFrequency;
        public delegate void OnGroundStationCall();
        public event OnGroundStationCall SatelliteTest;

        public GroundStationPostion()
        {
            wp = new FinePrint.Waypoint();
        }

        public GroundStationPostion(string NameStation, double longitudeValue,double latitudeValue,float coreFreq,bool polarLock)
        {
            this.stationName = NameStation;
            this.longitude = longitudeValue;
            this.latitude = latitudeValue;
            this.frequency = coreFreq;
            //Log.Error("frequency is now set to " + frequency + " from " + coreFreq);
            this.PolarRegionLock = polarLock;
            wp = new FinePrint.Waypoint();
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000206") + " " + stationName + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000206 = Must be in Line of sight of 
        }
        protected override string GetTitle()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000207") + " " + stationName + " " + Localizer.Format("#autoLOC_MissionController2_1000208") + " " + frequency;		// #autoLOC_MissionController2_1000207 = Have line of sight of 		// #autoLOC_MissionController2_1000208 = . With Frequency: 
        }

        protected override void OnRegister()
        {
            if (PolarRegionLock)
            {
                this.disableOnStateChange = true;
            }
            else
            {
                this.DisableOnStateChange = false;
            }

            if (Root.ContractState == Contract.State.Active && freqPass)
            {
                GameEvents.onFlightReady.Add(FlightReady);
                GameEvents.onVesselChange.Add(VesselChange);
                GameEvents.onTimeWarpRateChanged.Add(FlightReady);
                eventsAdded = true;
            }
            else { }
        }

        protected override void OnUnregister()
        {
            if (eventsAdded)
            {
                GameEvents.onFlightReady.Remove(FlightReady);
                GameEvents.onVesselChange.Remove(VesselChange);
                GameEvents.onTimeWarpRateChanged.Remove(FlightReady);
            }
            if (submittedWaypoint)
            {
                FinePrint.WaypointManager.RemoveWaypoint(wp);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null)
                {
                    if (FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody) && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                    {                                                                 
                        freqPass = Math.Abs(frequency - checkFrequency) < 0.05f;
                        float GroundToVesselAngle = CheckVectorAngle2Objects(FlightGlobals.ActiveVessel,longitude,latitude);
                        if (FlightGlobals.ActiveVessel.orbit.altitude > 1000000)
                        {
                            angleCheck = (GroundToVesselAngle <= 45 && GroundToVesselAngle >= 0);
                        }
                        if (FlightGlobals.ActiveVessel.orbit.altitude <= 1000000 && FlightGlobals.ActiveVessel.orbit.altitude >= 500000)
                        {
                            angleCheck = (GroundToVesselAngle <= 65 && GroundToVesselAngle >= 0);
                        }
                        if (FlightGlobals.ActiveVessel.orbit.altitude < 500000)
                        {
                            angleCheck = (GroundToVesselAngle <= 85 && GroundToVesselAngle >= 0);
                        }

                        if (this.State == ParameterState.Incomplete && freqPass)
                        {
                            if (angleCheck)
                            {
                                base.SetComplete();
                                MCESatelliteCore.GroundStationLockedText = "Locked";
                                //Log.Info("SetComplete Logitude is " + longitude + " Latitude is " + latitude);
                            }
                            else { MCESatelliteCore.GroundStationLockedText = "No Lock"; }
                        }

                        if (this.State == ParameterState.Complete && freqPass)
                        {
                            if (!angleCheck)
                                base.SetIncomplete();
                            else { }
                        }
                        else { }
                    }
                    else { }
                }
                else { }

            }
            else { }
        }
        protected virtual void OnSatelliteChanged()
        {
            if (SatelliteTest != null)
            {
                SatelliteTest();
            }
            else
            {
                //Log.Info("Event fired for OnSatelliteChanged! In GroundStation Parameter");
            }
        }

        internal static void SetActiveFrequency(float freq)
        {
            checkFrequency = freq;
        }

        public GroundStationPostion(float a)
        {
            SetGroundStationCheck(a);
            //Log.Info("GroundStation Event Fired with float " + a);
        }
        public void SetGroundStationCheck(float Freq)
        {
            checkFrequency = Freq;
            OnSatelliteChanged();
            //Log.Info("GroundStation Frequency set to " + checkFrequency);
        }
        private void FlightReady()
        {
            base.SetIncomplete();
        }

        private void VesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
        private float CheckVectorAngle2Objects(Vessel v, double LongT,double latT)
        {           
            Vector3 groundStation = new Vector3();
            groundStation = Planetarium.fetch.Home.GetWorldSurfacePosition(latT, LongT, 0);
            Vector3 groundStationUpVec = (groundStation - v.mainBody.position);
            Vector3 groundToVesselVec = (v.rootPart.transform.position - groundStation);
            float angle = Vector3.Angle(groundToVesselVec, groundStationUpVec);
            //Log.Info("MCE GroundStation Angle: " + angle + " Vessel Height is: " + v.heightFromSurface);
            return angle;          
        }
        
        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetbody");
            Tools.ContractLoadCheck(node, ref longitude, 0, longitude, "long");
            Tools.ContractLoadCheck(node, ref latitude, 0, latitude, "lati");
            Tools.ContractLoadCheck(node, ref stationName, "None", stationName, "station");
            Tools.ContractLoadCheck(node, ref frequency, 5, frequency, "freq");
            Tools.ContractLoadCheck(node, ref PolarRegionLock, false, PolarRegionLock, "polarlock");

            if (HighLogic.LoadedSceneIsFlight && this.Root.ContractState == Contract.State.Active)
            {
                try
                {
                    wp.celestialName = targetBody.name;
                    wp.latitude = latitude;
                    wp.longitude = longitude;
                    wp.seed = Root.MissionSeed;
                    wp.id = "dish";
                    wp.name = stationName;
                    wp.index = 1;
                    wp.altitude = 0;
                    wp.isOnSurface = true;
                    wp.isNavigatable = true;
                    wp.contractReference = this.Root;
                    FinePrint.WaypointManager.AddWaypoint(wp);
                    submittedWaypoint = true;
                }
                catch (ArgumentOutOfRangeException r)
                {
                    Log.Error(r.Message + " " + r.Source);
                }
                catch (Exception e)
                {
                    Log.Error(e.Message + " " + e.Source);
                }
            }
            if (HighLogic.LoadedScene == GameScenes.TRACKSTATION)
            {
                if (this.Root.ContractState != Contract.State.Completed)
                {
                    if (this.Root.ContractState != Contract.State.Cancelled)
                    {
                        try
                        {
                            wp.celestialName = targetBody.name;
                            wp.latitude = latitude;
                            wp.longitude = longitude;
                            wp.seed = Root.MissionSeed;
                            wp.id = "dish";
                            wp.name = stationName;
                            wp.index = 1;
                            wp.altitude = 0;
                            wp.isOnSurface = true;
                            wp.isNavigatable = true;
                            wp.contractReference = this.Root;
                            FinePrint.WaypointManager.AddWaypoint(wp);
                            submittedWaypoint = true;
                        }
                        catch (ArgumentOutOfRangeException r)
                        {
                            Log.Error(r.Message + " " + r.Source);
                        }
                        catch (Exception e)
                        {
                            Log.Error(e.Message + " " + e.Source);
                        }
                    }
                    else { }
                }
                else { }
            }
            else { }

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetbody", bodyID);
            node.AddValue("long", longitude);
            node.AddValue("lati", latitude);
            node.AddValue("station", stationName);
            node.AddValue("freq", frequency);
            node.AddValue("polarlock", PolarRegionLock);
        }
    }
    internal static class RoverWaypointHelper
    {
        public static void TryAddSurfaceWaypoint(
            FinePrint.Waypoint wp,
            ref bool submitted,
            CelestialBody body,
            double lat,
            double lon,
            string name,
            Contract root)
        {
            if (submitted || wp == null || body == null || root == null)
                return;

            bool inMapOrFlight = HighLogic.LoadedSceneIsFlight ||
                (HighLogic.LoadedScene == GameScenes.TRACKSTATION &&
                 root.ContractState != Contract.State.Completed &&
                 root.ContractState != Contract.State.Cancelled);

            if (!inMapOrFlight || root.ContractState != Contract.State.Active)
                return;

            try
            {
                wp.celestialName = body.name;
                wp.latitude = Tools.ClampLatitude(lat, 85.0);
                wp.longitude = Tools.NormalizeLongitude(lon);
                wp.seed = root.MissionSeed;
                wp.id = "dish";
                wp.name = name;
                wp.index = 1;
                wp.altitude = 0;
                wp.isOnSurface = true;
                wp.isNavigatable = true;
                wp.contractReference = root;
                FinePrint.WaypointManager.AddWaypoint(wp);
                submitted = true;
            }
            catch (Exception e)
            {
                Log.Error(e.Message + " " + e.Source);
            }
        }
    }

    class RoverLandingPositionCheck : ContractParameter
    {
        private FinePrint.Waypoint wp;
        private bool submittedWaypoint;
        private CelestialBody targetBody = Planetarium.fetch.Home;
        private double longitude = 0;
        private double latitude = 0;
        private double SavedLong;
        private double SavedLat;
        private string LandingName = "Landing Zone";
        bool eventsAdded;
        private double MarginOfErrorInDegree = 5.0;
        private bool HasToBeNewVessel = false;
      
        public RoverLandingPositionCheck()
        {
            wp = new FinePrint.Waypoint();
        }

        public RoverLandingPositionCheck(CelestialBody targetBody, string landingSite, double longitudeValue, double latitudeValue, double margofErrInDegree, bool HasToBeNewVessel)
        {
            this.targetBody = targetBody;
            this.SavedLong = Tools.NormalizeLongitude(longitudeValue);
            this.SavedLat = Tools.ClampLatitude(latitudeValue, 85.0);
            this.LandingName = landingSite;
            this.HasToBeNewVessel = HasToBeNewVessel;
            this.MarginOfErrorInDegree = margofErrInDegree > 0 ? Math.Min(margofErrInDegree, 45.0) : 5.0;
            wp = new FinePrint.Waypoint();
        }

        protected override string GetHashString()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Land rover at {0:0.00}, {1:0.00}", SavedLat, SavedLong);
        }
        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} on {1} (within {2:0.#}° of map marker)", LandingName, bodyName, MarginOfErrorInDegree);
        }

        protected override void OnRegister()
        {
            eventsAdded = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(FlightReady);
                GameEvents.onVesselChange.Add(VesselChange);
                eventsAdded = true;
                RoverWaypointHelper.TryAddSurfaceWaypoint(wp, ref submittedWaypoint, targetBody, SavedLat, SavedLong, LandingName, Root);
            }
        }

        protected override void OnUnregister()
        {
            if (eventsAdded)
            {
                GameEvents.onFlightReady.Remove(FlightReady);
                GameEvents.onVesselChange.Remove(VesselChange);
            }
            if (submittedWaypoint)
            {
                FinePrint.WaypointManager.RemoveWaypoint(wp);
                submittedWaypoint = false;
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            Vessel active = FlightGlobals.ActiveVessel;
            if (HighLogic.LoadedSceneIsFlight && active != null && active.orbit != null && targetBody != null && active.orbit.referenceBody.Equals(targetBody))
            {
                latitude = active.latitude;
                longitude = active.longitude;
                if (active.situation == Vessel.Situations.LANDED && this.state == ParameterState.Incomplete)
                {
                    Landing(active);
                }
            }
        }

        public void Landing(Vessel vessel)
        {
            if (vessel == null || vessel.orbit == null || targetBody == null || !vessel.orbit.referenceBody.Equals(targetBody))
                return;

            if (vessel.situation == Vessel.Situations.PRELAUNCH)
                return;

            if (HasToBeNewVessel && (Root == null || vessel.launchTime <= this.Root.DateAccepted))
                return;

            double angularDist = Tools.GetAngularDistanceDeg(vessel.latitude, vessel.longitude, SavedLat, SavedLong);
            if (angularDist <= MarginOfErrorInDegree)
            {
                base.SetComplete();
            }
        }
                
        private void FlightReady()
        {
            base.SetIncomplete();
        }

        private void VesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
        
        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetbody");
            Tools.ContractLoadCheck(node, ref longitude, 0, longitude, "long");
            Tools.ContractLoadCheck(node, ref latitude, 0, latitude, "lati");
            Tools.ContractLoadCheck(node, ref LandingName, "Landing Zone", LandingName, "landingName");
            Tools.ContractLoadCheck(node, ref SavedLat, 0, SavedLat, "savedLat");
            Tools.ContractLoadCheck(node, ref SavedLong, 0, SavedLong, "savedLong");
            Tools.ContractLoadCheck(node, ref HasToBeNewVessel, false, HasToBeNewVessel, "vesselNew");
            Tools.ContractLoadCheck(node, ref MarginOfErrorInDegree, 5.0, MarginOfErrorInDegree, "marginDeg");
            SavedLat = Tools.ClampLatitude(SavedLat, 85.0);
            SavedLong = Tools.NormalizeLongitude(SavedLong);
            if (MarginOfErrorInDegree <= 0 || MarginOfErrorInDegree > 45.0)
                MarginOfErrorInDegree = 5.0;

            RoverWaypointHelper.TryAddSurfaceWaypoint(wp, ref submittedWaypoint, targetBody, SavedLat, SavedLong, LandingName, Root);
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetbody", bodyID);
            node.AddValue("long", longitude);
            node.AddValue("lati", latitude);
            node.AddValue("landingName", LandingName);
            node.AddValue("savedLong", SavedLong);
            node.AddValue("savedLat", SavedLat);
            node.AddValue("vesselNew", HasToBeNewVessel);
            node.AddValue("marginDeg", MarginOfErrorInDegree);
        }
    }
    class RoverGroundWaypointPara : ContractParameter
    {
        private FinePrint.Waypoint wp;
        private bool submittedWaypoint;
        private CelestialBody targetBody = Planetarium.fetch.Home;
        private double longitude = 0;
        private double latitude = 0;
        private double SavedLong;
        private double SavedLat;
        private string GroundWaypointName = "Rover Waypoint";
        bool eventsAdded;
        private double MarginOfErrorInDegree = 1.0;
        private string RoverName = "None";

        public RoverGroundWaypointPara()
        {
            wp = new FinePrint.Waypoint();
        }

        public RoverGroundWaypointPara(CelestialBody targetBody, string groundWaypointName, double longitudeValue, double latitudeValue, double margofErrInDegree, string RoverName)
        {
            this.targetBody = targetBody;
            this.SavedLong = Tools.NormalizeLongitude(longitudeValue);
            this.SavedLat = Tools.ClampLatitude(latitudeValue, 85.0);
            this.GroundWaypointName = groundWaypointName;
            this.MarginOfErrorInDegree = margofErrInDegree > 0 ? Math.Min(margofErrInDegree, 15.0) : 1.0;
            this.RoverName = RoverName;
            wp = new FinePrint.Waypoint();
        }

        protected override string GetHashString()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Bring Rover To Waypoint At {0:0.00}, {1:0.00}", SavedLat, SavedLong);
        }
        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Drive {0} ({1}) to {2} on {3} (within {4:0.#}°)", RoverName, "Rover", GroundWaypointName, bodyName, MarginOfErrorInDegree);
        }

        protected override void OnRegister()
        {
            eventsAdded = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(FlightReady);
                GameEvents.onVesselChange.Add(VesselChange);
                eventsAdded = true;
                RoverWaypointHelper.TryAddSurfaceWaypoint(wp, ref submittedWaypoint, targetBody, SavedLat, SavedLong, GroundWaypointName, Root);
            }
        }

        protected override void OnUnregister()
        {
            if (eventsAdded)
            {
                GameEvents.onFlightReady.Remove(FlightReady);
                GameEvents.onVesselChange.Remove(VesselChange);
            }
            if (submittedWaypoint)
            {
                FinePrint.WaypointManager.RemoveWaypoint(wp);
                submittedWaypoint = false;
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            Vessel active = FlightGlobals.ActiveVessel;
            if (HighLogic.LoadedSceneIsFlight && active != null && active.orbit != null && targetBody != null && active.orbit.referenceBody.Equals(targetBody))
            {
                latitude = active.latitude;
                longitude = active.longitude;
                if (active.situation == Vessel.Situations.LANDED && this.state == ParameterState.Incomplete)
                {
                    Landing(active);
                }
            }
        }

        public void Landing(Vessel vessel)
        {
            if (vessel == null || vessel.orbit == null || targetBody == null || !vessel.orbit.referenceBody.Equals(targetBody))
                return;

            if (vessel.situation == Vessel.Situations.PRELAUNCH)
                return;

            double angularDist = Tools.GetAngularDistanceDeg(vessel.latitude, vessel.longitude, SavedLat, SavedLong);
            if (angularDist <= MarginOfErrorInDegree)
            {
                base.SetComplete();
            }
        }

        private void FlightReady()
        {
            base.SetIncomplete();
        }

        private void VesselChange(Vessel v)
        {
            base.SetIncomplete();
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetbody");
            Tools.ContractLoadCheck(node, ref longitude, 0, longitude, "long");
            Tools.ContractLoadCheck(node, ref latitude, 0, latitude, "lati");
            Tools.ContractLoadCheck(node, ref GroundWaypointName, "Rover Waypoint", GroundWaypointName, "landingName");
            Tools.ContractLoadCheck(node, ref SavedLat, 0, SavedLat, "savedLat");
            Tools.ContractLoadCheck(node, ref SavedLong, 0, SavedLong, "savedLong");
            Tools.ContractLoadCheck(node, ref RoverName, "Rover", RoverName, "roverName");
            Tools.ContractLoadCheck(node, ref MarginOfErrorInDegree, 1.0, MarginOfErrorInDegree, "marginDeg");
            SavedLat = Tools.ClampLatitude(SavedLat, 85.0);
            SavedLong = Tools.NormalizeLongitude(SavedLong);
            if (MarginOfErrorInDegree <= 0 || MarginOfErrorInDegree > 15.0)
                MarginOfErrorInDegree = 1.0;

            RoverWaypointHelper.TryAddSurfaceWaypoint(wp, ref submittedWaypoint, targetBody, SavedLat, SavedLong, GroundWaypointName, Root);
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetbody", bodyID);
            node.AddValue("long", longitude);
            node.AddValue("lati", latitude);
            node.AddValue("landingName", GroundWaypointName);
            node.AddValue("savedLong", SavedLong);
            node.AddValue("savedLat", SavedLat);
            node.AddValue("roverName", RoverName);
            node.AddValue("marginDeg", MarginOfErrorInDegree);
        }
    }
}
