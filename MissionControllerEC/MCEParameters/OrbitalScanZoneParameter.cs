using System;
using Contracts;
using FinePrint.Contracts.Parameters;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// ContractParameter defining an Orbital Scan Window (targetTrueAnomalyDeg +/- toleranceDeg)
    /// along a SpecificOrbitParameter around any CelestialBody.
    ///
    /// Why this exists:
    /// Stock SpecificOrbitParameter verifies the vessel's orbital shape and plane, but not
    /// *where* along the orbit the player performs the Ionization Scan. This parameter
    /// highlights a specific orbital arc in Map View and tracks whether the active vessel
    /// is currently inside the Green Scan Zone (and holding inside during the scan).
    /// </summary>
    public class OrbitalScanZoneParameter : ContractParameter
    {
        public const double DefaultToleranceDeg = 15.0; // +/-15 deg (30 deg total arc) for multi-pass orbital scans

        private CelestialBody targetBody;
        private double inclination;
        private double eccentricity;
        private double semiMajorAxis;
        private double lan;
        private double argumentOfPeriapsis;
        private double meanAnomalyAtEpoch;
        private double epoch;

        private double targetTrueAnomalyDeg = 90.0;
        private double toleranceDeg = DefaultToleranceDeg;

        private Orbit cachedTargetOrbit;
        private bool isInScanZone;
        private bool orbitMatched;
        private double currentAngleErrorDeg = 180.0;

        internal CelestialBody TargetBody => targetBody;
        internal double TargetTrueAnomalyDeg => targetTrueAnomalyDeg;
        internal double ToleranceDeg => toleranceDeg;
        internal bool IsInScanZone => isInScanZone;
        internal bool OrbitMatched => orbitMatched;
        internal double CurrentAngleErrorDeg => currentAngleErrorDeg;

        public OrbitalScanZoneParameter()
        {
        }

        public OrbitalScanZoneParameter(
            CelestialBody body,
            Orbit targetOrbit,
            double trueAnomalyDeg,
            double tolDeg = DefaultToleranceDeg)
        {
            targetBody = body;
            if (targetOrbit != null)
            {
                inclination = targetOrbit.inclination;
                eccentricity = targetOrbit.eccentricity;
                semiMajorAxis = targetOrbit.semiMajorAxis;
                lan = targetOrbit.LAN;
                argumentOfPeriapsis = targetOrbit.argumentOfPeriapsis;
                meanAnomalyAtEpoch = targetOrbit.meanAnomalyAtEpoch;
                epoch = targetOrbit.epoch;
            }
            targetTrueAnomalyDeg = ScanZoneMath.NormalizeAngle360(trueAnomalyDeg);
            toleranceDeg = Mathf.Clamp((float)tolDeg, 8.0f, 20.0f);
        }

        /// <summary>
        /// Finds the active OrbitalScanZoneParameter for the current vessel, if any.
        /// Used by MCEOrbitalScanning and ScanZoneMapRenderer.
        /// </summary>
        public static OrbitalScanZoneParameter FindActiveForVessel(Vessel vessel)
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
                    OrbitalScanZoneParameter p = c.GetParameter(i) as OrbitalScanZoneParameter;
                    if (p != null)
                        return p;
                }
            }
            return null;
        }

        /// <summary>
        /// Computes the world-space position on the target orbit at the given true anomaly (deg)
        /// and the orbit normal vector for Map-View wedge rendering.
        /// </summary>
        internal bool TryGetScanWindowGeometry(
            double trueAnomalyDeg,
            out Vector3d pointWorldPos,
            out Vector3d orbitNormalWorld)
        {
            pointWorldPos = Vector3d.zero;
            orbitNormalWorld = Vector3d.up;

            Orbit orbit = GetOrCreateTargetOrbit();
            if (orbit == null || targetBody == null)
                return false;

            double taRad = ScanZoneMath.NormalizeAngle360(trueAnomalyDeg) * (Math.PI / 180.0);
            double ut = orbit.GetUTforTrueAnomaly(taRad, 0.0);
            pointWorldPos = orbit.getPositionAtUT(ut);

            Vector3d r = pointWorldPos - targetBody.position;
            // Slightly advance UT to get a tangent vector in world space without swizzle ambiguity.
            double dt = Math.Max(1.0, orbit.period * 0.001);
            Vector3d rNext = orbit.getPositionAtUT(ut + dt) - targetBody.position;
            Vector3d cross = Vector3d.Cross(r, rNext);
            if (cross.sqrMagnitude > 1e-12)
                orbitNormalWorld = cross.normalized;

            return true;
        }

        protected override string GetHashString()
        {
            return "OrbitalScanZone_" + (targetBody != null ? targetBody.bodyName : "None") + "_" +
                   (Root != null ? Root.MissionSeed.ToString() : "0");
        }

        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            if (this.State == ParameterState.Complete)
                return string.Format("Enter {0} Orbital Scan Window ({1:F0}° ±{2:F0}°): Complete", bodyName, targetTrueAnomalyDeg, toleranceDeg);

            if (isInScanZone)
                return string.Format("Orbital Scan Window ({0} {1:F0}° ±{2:F0}°): IN SCAN ZONE", bodyName, targetTrueAnomalyDeg, toleranceDeg);

            if (orbitMatched)
                return string.Format("Enter {0} Orbital Scan Window ({1:F0}° ±{2:F0}° — {3:F1}° away)", bodyName, targetTrueAnomalyDeg, toleranceDeg, currentAngleErrorDeg);

            return string.Format("Match {0} Orbit & Enter Scan Window ({1:F0}° ±{2:F0}°)", bodyName, targetTrueAnomalyDeg, toleranceDeg);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
        }

        protected override void OnUpdate()
        {
            isInScanZone = false;
            orbitMatched = false;
            currentAngleErrorDeg = 180.0;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || targetBody == null)
                return;

            Vessel v = FlightGlobals.ActiveVessel;
            if (Root != null && v.launchTime <= Root.DateAccepted)
                return;

            if (v.situation != Vessel.Situations.ORBITING || v.orbit == null || v.orbit.referenceBody != targetBody)
                return;

            // Check sibling SpecificOrbitParameter if present; otherwise verify basic orbital match.
            orbitMatched = IsSiblingOrbitComplete();
            if (!orbitMatched)
                return;

            if (!TryGetScanWindowGeometry(targetTrueAnomalyDeg, out Vector3d centerWorld, out Vector3d normal))
                return;

            Vector3d rCenter = (centerWorld - targetBody.position).normalized;
            Vector3d rVessel = (v.GetWorldPos3D() - targetBody.position).normalized;
            double cosA = Math.Max(-1.0, Math.Min(1.0, Vector3d.Dot(rCenter, rVessel)));
            double sinA = Vector3d.Dot(normal, Vector3d.Cross(rCenter, rVessel));
            currentAngleErrorDeg = Math.Abs(Math.Atan2(sinA, cosA) * (180.0 / Math.PI));

            isInScanZone = currentAngleErrorDeg <= toleranceDeg;
            if (isInScanZone && this.State != ParameterState.Complete)
            {
                // Mark complete once the player enters the scan zone (OrbialResearchPartCheck
                // enforces staying inside the zone while the scan countdown runs).
                base.SetComplete();
            }
        }

        private bool IsSiblingOrbitComplete()
        {
            if (Root == null)
                return false;

            bool foundSpecificOrbit = false;
            for (int i = 0; i < Root.ParameterCount; i++)
            {
                SpecificOrbitParameter sop = Root.GetParameter(i) as SpecificOrbitParameter;
                if (sop != null)
                {
                    foundSpecificOrbit = true;
                    if (sop.State == ParameterState.Complete)
                        return true;
                }
            }

            if (foundSpecificOrbit)
                return false;

            // Fallback if no SpecificOrbitParameter exists.
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || v.orbit == null || semiMajorAxis <= 0.0)
                return false;

            double smaRatio = Math.Abs(v.orbit.semiMajorAxis - semiMajorAxis) / semiMajorAxis;
            return smaRatio <= 0.10;
        }

        private Orbit GetOrCreateTargetOrbit()
        {
            if (cachedTargetOrbit == null && targetBody != null && semiMajorAxis > 0.0)
            {
                cachedTargetOrbit = new Orbit(
                    inclination,
                    eccentricity,
                    semiMajorAxis,
                    lan,
                    argumentOfPeriapsis,
                    meanAnomalyAtEpoch,
                    epoch,
                    targetBody);
            }
            return cachedTargetOrbit;
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch != null ? Planetarium.fetch.Home : null, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref inclination, 0.0, inclination, "inc");
            Tools.ContractLoadCheck(node, ref eccentricity, 0.0, eccentricity, "ecc");
            Tools.ContractLoadCheck(node, ref semiMajorAxis, 700000.0, semiMajorAxis, "sma");
            Tools.ContractLoadCheck(node, ref lan, 0.0, lan, "lan");
            Tools.ContractLoadCheck(node, ref argumentOfPeriapsis, 0.0, argumentOfPeriapsis, "argPe");
            Tools.ContractLoadCheck(node, ref meanAnomalyAtEpoch, 0.0, meanAnomalyAtEpoch, "mna");
            Tools.ContractLoadCheck(node, ref epoch, 0.0, epoch, "epoch");
            Tools.ContractLoadCheck(node, ref targetTrueAnomalyDeg, 90.0, targetTrueAnomalyDeg, "targetTA");
            Tools.ContractLoadCheck(node, ref toleranceDeg, DefaultToleranceDeg, toleranceDeg, "tolDeg");
            cachedTargetOrbit = null;
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("targetBody", targetBody != null ? targetBody.flightGlobalsIndex : 1);
            node.AddValue("inc", inclination);
            node.AddValue("ecc", eccentricity);
            node.AddValue("sma", semiMajorAxis);
            node.AddValue("lan", lan);
            node.AddValue("argPe", argumentOfPeriapsis);
            node.AddValue("mna", meanAnomalyAtEpoch);
            node.AddValue("epoch", epoch);
            node.AddValue("targetTA", targetTrueAnomalyDeg);
            node.AddValue("tolDeg", toleranceDeg);
        }
    }
}
