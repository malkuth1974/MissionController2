using System;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// ContractParameter defining a Surface Survey Landing Zone (latitude, longitude,
    /// terrain altitude, and 250 m - 500 m arrival radius) on any solid CelestialBody.
    ///
    /// Why this exists:
    /// Replaces generic "land anywhere" ground scans with a fair, terrain-checked
    /// landing circle (&lt;= 15 deg slope, avoiding deep ocean coordinates on ocean worlds)
    /// that displays in Map View and 3D Flight/EVA HUD.
    /// </summary>
    public class SurfaceSurveyZoneParameter : ContractParameter
    {
        public const int MaxSiteAttempts = 25;
        public const double MinRadiusMeters = 250.0;
        public const double MaxRadiusMeters = 500.0;

        private CelestialBody targetBody;
        private double targetLat;
        private double targetLon;
        private double targetAlt;
        private double radiusMeters = 350.0;
        private bool isOceanTarget;

        private bool isInsideZone;
        private double currentDistanceMeters = double.MaxValue;

        internal CelestialBody TargetBody => targetBody;
        internal double TargetLat => targetLat;
        internal double TargetLon => targetLon;
        internal double TargetAlt => targetAlt;
        internal double RadiusMeters => radiusMeters;
        internal bool IsOceanTarget => isOceanTarget;
        internal bool IsInsideZone => isInsideZone;
        internal double CurrentDistanceMeters => currentDistanceMeters;

        public SurfaceSurveyZoneParameter()
        {
        }

        public SurfaceSurveyZoneParameter(CelestialBody body, int seed)
        {
            targetBody = body;
            PickFairLandingSite(body, seed);
        }

        /// <summary>
        /// Finds the active SurfaceSurveyZoneParameter for the current vessel, if any.
        /// </summary>
        public static SurfaceSurveyZoneParameter FindActiveForVessel(Vessel vessel)
        {
            if (ContractSystem.Instance == null || vessel == null)
                return null;

            foreach (Contract c in ContractSystem.Instance.Contracts)
            {
                if (c == null || c.ContractState != Contract.State.Active)
                    continue;
                if (vessel.launchTime <= c.DateAccepted)
                    continue;

                for (int i = 0; i < c.ParameterCount; i++)
                {
                    SurfaceSurveyZoneParameter p = c.GetParameter(i) as SurfaceSurveyZoneParameter;
                    if (p != null && p.State != ParameterState.Complete)
                        return p;
                }
            }
            return null;
        }

        /// <summary>
        /// Returns true if the given vessel is currently within the survey circle radius
        /// around the target surface coordinate on targetBody.
        /// </summary>
        public bool IsVesselInsideZone(Vessel vessel)
        {
            if (vessel == null || targetBody == null || vessel.mainBody != targetBody)
                return false;

            Vector3d targetWorld = targetBody.GetWorldSurfacePosition(targetLat, targetLon, targetAlt);
            double dist = Vector3d.Distance(vessel.GetWorldPos3D(), targetWorld);
            return dist <= radiusMeters;
        }

        /// <summary>
        /// Samples up to 25 candidate coordinates (avoiding deep ocean and slopes &gt; 15 deg
        /// across 20 m N/S/E/W offsets) so contract generation never stalls.
        /// </summary>
        private void PickFairLandingSite(CelestialBody body, int seed)
        {
            System.Random rng = new System.Random(seed);
            radiusMeters = MinRadiusMeters + rng.NextDouble() * (MaxRadiusMeters - MinRadiusMeters);

            if (body == null)
                return;

            double bestLat = 0.0;
            double bestLon = 0.0;
            double bestAlt = Math.Max(0.0, body.TerrainAltitude(0.0, 0.0));
            bool foundFairSite = false;

            double metersPerDegLat = (Math.PI / 180.0) * Math.Max(1000.0, body.Radius);
            double dLat = ScanZoneMath.SlopeSampleStepMeters / metersPerDegLat;

            for (int attempt = 0; attempt < MaxSiteAttempts; attempt++)
            {
                // Keep within +/- 65 deg latitude for fair orbital inclination access.
                double lat = (rng.NextDouble() * 130.0) - 65.0;
                double lon = (rng.NextDouble() * 360.0) - 180.0;
                double alt = body.TerrainAltitude(lat, lon);

                // Avoid deep ocean coordinates on ocean worlds.
                if (body.ocean && alt < 0.0)
                    continue;

                double cosLat = Math.Max(0.2, Math.Cos(lat * (Math.PI / 180.0)));
                double dLon = dLat / cosLat;

                double altN = body.TerrainAltitude(lat + dLat, lon);
                double altS = body.TerrainAltitude(lat - dLat, lon);
                double altE = body.TerrainAltitude(lat, lon + dLon);
                double altW = body.TerrainAltitude(lat, lon - dLon);

                if (ScanZoneMath.IsSlopeAcceptable(altN, altS, altE, altW))
                {
                    bestLat = lat;
                    bestLon = lon;
                    bestAlt = alt;
                    foundFairSite = true;
                    break;
                }

                // Remember last dry site as fallback if all 25 attempts hit steep terrain.
                bestLat = lat;
                bestLon = lon;
                bestAlt = alt;
            }

            if (!foundFairSite && body.ocean && bestAlt < 0.0)
                bestAlt = 0.0;

            targetLat = bestLat;
            targetLon = bestLon;
            targetAlt = bestAlt;
            isOceanTarget = body.ocean && bestAlt <= 0.0;
        }

        protected override string GetHashString()
        {
            return "SurfaceSurveyZone_" + (targetBody != null ? targetBody.bodyName : "None") + "_" +
                   (Root != null ? Root.MissionSeed.ToString() : "0");
        }

        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            string coord = string.Format("{0:F2}°, {1:F2}°", targetLat, targetLon);
            if (this.State == ParameterState.Complete)
                return string.Format("Land Inside {0} Survey Zone ({1}, {2:F0} m): Complete", bodyName, coord, radiusMeters);

            if (isInsideZone)
                return string.Format("Survey Zone ({0} {1}): IN SURVEY ZONE — Ready to Scan", bodyName, coord);

            if (currentDistanceMeters < 1000000.0)
                return string.Format("Land Inside {0} Survey Zone ({1}, {2:F0} m radius — {3:F0} m away)", bodyName, coord, radiusMeters, currentDistanceMeters);

            return string.Format("Land Inside {0} Survey Zone ({1}, {2:F0} m radius)", bodyName, coord, radiusMeters);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = true;
        }

        protected override void OnUpdate()
        {
            isInsideZone = false;
            currentDistanceMeters = double.MaxValue;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || targetBody == null)
                return;

            Vessel v = FlightGlobals.ActiveVessel;
            if (Root != null && v.launchTime <= Root.DateAccepted)
                return;

            if (v.mainBody != targetBody)
                return;

            Vector3d targetWorld = targetBody.GetWorldSurfacePosition(targetLat, targetLon, targetAlt);
            currentDistanceMeters = Vector3d.Distance(v.GetWorldPos3D(), targetWorld);
            isInsideZone = currentDistanceMeters <= radiusMeters;

            bool validSit = v.situation == Vessel.Situations.LANDED ||
                            (isOceanTarget && v.situation == Vessel.Situations.SPLASHED);

            if (isInsideZone && validSit && this.State != ParameterState.Complete)
            {
                base.SetComplete();
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch != null ? Planetarium.fetch.Home : null, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref targetLat, 0.0, targetLat, "lat");
            Tools.ContractLoadCheck(node, ref targetLon, 0.0, targetLon, "lon");
            Tools.ContractLoadCheck(node, ref targetAlt, 0.0, targetAlt, "alt");
            Tools.ContractLoadCheck(node, ref radiusMeters, 350.0, radiusMeters, "radius");
            Tools.ContractLoadCheck(node, ref isOceanTarget, false, isOceanTarget, "ocean");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("targetBody", targetBody != null ? targetBody.flightGlobalsIndex : 1);
            node.AddValue("lat", targetLat);
            node.AddValue("lon", targetLon);
            node.AddValue("alt", targetAlt);
            node.AddValue("radius", radiusMeters);
            node.AddValue("ocean", isOceanTarget);
        }
    }
}
