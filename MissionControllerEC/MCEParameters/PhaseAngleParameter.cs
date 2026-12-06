using System;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// Stage 1 Constellation Phasing ContractParameter.
    ///
    /// Why this exists:
    /// Stock KSP's SpecificOrbitParameter matches an orbit's shape and plane (SMA, eccentricity,
    /// inclination, LAN), but has no concept of *where* along that ring a satellite sits relative
    /// to another satellite. PhaseAngleParameter fills that gap by measuring the signed angular
    /// separation between the active vessel and a chosen circular anchor satellite.
    ///
    /// Two-Stage Anti-Drift Design:
    /// 1) Stage 1 (this parameter): The player maneuvers into the Tolerance Wedge (±6.0°) and
    ///    matches the anchor's orbital period (±0.5%), then holds formation for 15 minutes (900s).
    ///    Once complete, DisableOnStateChange = true permanently locks this parameter so minor
    ///    KSP physics/SAS drift never invalidates it later.
    /// 2) Stage 2 (optional TimeCountdownOrbits): Any multi-day ComSat/research hold timer only
    ///    checks SpecificOrbitParameter (general orbit), not micro-drift over 10+ days.
    /// </summary>
    public class PhaseAngleParameter : ContractParameter
    {
        // =====================================================================
        // Tuning Constants (Tolerances & Hysteresis)
        // =====================================================================
        public const double EnterPhaseToleranceDeg = 6.0;
        public const double ExitPhaseToleranceDeg = 8.0;       // Hysteresis prevents SAS jitter resets
        public const double EnterPeriodToleranceRatio = 0.005; // ±0.5% orbital period match
        public const double ExitPeriodToleranceRatio = 0.0075; // ±0.75% to break lock
        public const double DefaultHoldSeconds = 900.0;        // 15 minutes stabilization hold

        // =====================================================================
        // Persisted Contract Configuration
        // =====================================================================
        private CelestialBody targetBody;
        private uint anchorPersistentId;
        private string anchorVesselName = "Anchor Satellite";
        private double targetPhaseDeg = 120.0;
        private double holdDurationSec = DefaultHoldSeconds;

        // Cached orbital elements of the anchor satellite so that if the anchor
        // is destroyed or de-orbited mid-mission, we can still evaluate against
        // its last known virtual orbit rather than soft-locking the contract.
        private bool hasCachedOrbit;
        private double cachedSma;
        private double cachedEcc;
        private double cachedInc;
        private double cachedLan;
        private double cachedArgPe;
        private double cachedMeanAnomalyAtEpoch;
        private double cachedEpoch;

        // =====================================================================
        // Live Runtime State (Read by GetTitle & ConstellationMapRenderer)
        // =====================================================================
        private bool isLockedInWedge;
        private double holdElapsedSec;
        private double lastUpdateUT = -1.0;
        private float nextTitleRefreshTime;

        private bool hasLiveTelemetry;
        private double currentPhaseDeg;
        private double currentPhaseErrorDeg;
        private double currentPeriodErrorPct;

        // Public read-only accessors used by ConstellationMapRenderer for Map-View visuals.
        internal CelestialBody TargetBody => targetBody;
        internal uint AnchorPersistentId => anchorPersistentId;
        internal string AnchorVesselName => anchorVesselName;
        internal double TargetPhaseDeg => targetPhaseDeg;
        internal double ToleranceDeg => EnterPhaseToleranceDeg;
        internal double HoldDurationSec => holdDurationSec;
        internal double HoldElapsedSec => holdElapsedSec;
        internal bool IsLockedInWedge => isLockedInWedge;
        internal bool HasLiveTelemetry => hasLiveTelemetry;
        internal double CurrentPhaseDeg => currentPhaseDeg;

        public PhaseAngleParameter()
        {
        }

        public PhaseAngleParameter(
            CelestialBody body,
            uint anchorId,
            string anchorName,
            double phaseDeg,
            double holdSeconds = DefaultHoldSeconds)
        {
            targetBody = body;
            anchorPersistentId = anchorId;
            anchorVesselName = string.IsNullOrEmpty(anchorName) ? "Anchor Satellite" : anchorName;
            targetPhaseDeg = NormalizeSignedAngle(phaseDeg);
            holdDurationSec = Math.Max(60.0, holdSeconds);

            // Snapshot the anchor's current orbit immediately at contract generation time.
            Vessel anchor = FindAnchorVessel();
            if (anchor != null && anchor.orbit != null && anchor.orbit.referenceBody == targetBody)
            {
                CacheOrbitElements(anchor.orbit);
            }
        }

        // =====================================================================
        // ContractParameter Overrides (Title, Hash, Save/Load, Update)
        // =====================================================================
        protected override string GetHashString()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Body";
            return string.Format("PhaseAngle_{0}_{1}_{2:F1}_{3}", bodyName, anchorPersistentId, targetPhaseDeg, Root != null ? Root.MissionSeed : 0);
        }

        protected override string GetTitle()
        {
            string dirLabel = FormatPhaseDirection(targetPhaseDeg);
            if (State == ParameterState.Complete)
            {
                return string.Format("Constellation Phase Locked: {0} of {1}", dirLabel, anchorVesselName);
            }

            if (isLockedInWedge)
            {
                double remaining = Math.Max(0.0, holdDurationSec - holdElapsedSec);
                return string.Format(
                    "Hold Phase {0} of {1} (Locked: {2} left | {3:F1}°)",
                    dirLabel, anchorVesselName, Tools.formatTime(remaining), currentPhaseDeg);
            }

            if (hasLiveTelemetry)
            {
                return string.Format(
                    "Phase {0} of {1} (Now: {2:F1}°, Period Δ: {3:F2}%)",
                    dirLabel, anchorVesselName, currentPhaseDeg, currentPeriodErrorPct);
            }

            return string.Format("Match Phase {0} of {1} (±{2:0.#}° for {3})",
                dirLabel, anchorVesselName, EnterPhaseToleranceDeg, Tools.formatTime(holdDurationSec));
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyIdx = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetBody", bodyIdx);
            node.AddValue("anchorPersistentId", anchorPersistentId);
            node.AddValue("anchorVesselName", anchorVesselName ?? "Anchor Satellite");
            node.AddValue("targetPhaseDeg", targetPhaseDeg);
            node.AddValue("holdDurationSec", holdDurationSec);
            node.AddValue("holdElapsedSec", holdElapsedSec);
            node.AddValue("isLockedInWedge", isLockedInWedge);

            node.AddValue("hasCachedOrbit", hasCachedOrbit);
            if (hasCachedOrbit)
            {
                node.AddValue("cachedSma", cachedSma);
                node.AddValue("cachedEcc", cachedEcc);
                node.AddValue("cachedInc", cachedInc);
                node.AddValue("cachedLan", cachedLan);
                node.AddValue("cachedArgPe", cachedArgPe);
                node.AddValue("cachedMeanAnomalyAtEpoch", cachedMeanAnomalyAtEpoch);
                node.AddValue("cachedEpoch", cachedEpoch);
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch != null ? Planetarium.fetch.Home : null, targetBody, "targetBody");
            if (uint.TryParse(node.GetValue("anchorPersistentId"), out uint pid))
                anchorPersistentId = pid;
            string name = node.GetValue("anchorVesselName");
            if (!string.IsNullOrEmpty(name))
                anchorVesselName = name;
            Tools.ContractLoadCheck(node, ref targetPhaseDeg, 120.0, targetPhaseDeg, "targetPhaseDeg");
            Tools.ContractLoadCheck(node, ref holdDurationSec, DefaultHoldSeconds, holdDurationSec, "holdDurationSec");
            Tools.ContractLoadCheck(node, ref holdElapsedSec, 0.0, holdElapsedSec, "holdElapsedSec");
            Tools.ContractLoadCheck(node, ref isLockedInWedge, false, isLockedInWedge, "isLockedInWedge");

            Tools.ContractLoadCheck(node, ref hasCachedOrbit, false, hasCachedOrbit, "hasCachedOrbit");
            if (hasCachedOrbit)
            {
                Tools.ContractLoadCheck(node, ref cachedSma, 700000.0, cachedSma, "cachedSma");
                Tools.ContractLoadCheck(node, ref cachedEcc, 0.0, cachedEcc, "cachedEcc");
                Tools.ContractLoadCheck(node, ref cachedInc, 0.0, cachedInc, "cachedInc");
                Tools.ContractLoadCheck(node, ref cachedLan, 0.0, cachedLan, "cachedLan");
                Tools.ContractLoadCheck(node, ref cachedArgPe, 0.0, cachedArgPe, "cachedArgPe");
                Tools.ContractLoadCheck(node, ref cachedMeanAnomalyAtEpoch, 0.0, cachedMeanAnomalyAtEpoch, "cachedMeanAnomalyAtEpoch");
                Tools.ContractLoadCheck(node, ref cachedEpoch, 0.0, cachedEpoch, "cachedEpoch");
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active || State != ParameterState.Incomplete)
                return;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || targetBody == null)
            {
                ResetLockState();
                return;
            }

            Vessel active = FlightGlobals.ActiveVessel;

            // Guard against switching to the anchor satellite itself or EVA kerbals.
            if (active.isEVA ||
                active.persistentId == anchorPersistentId ||
                active.situation != Vessel.Situations.ORBITING ||
                active.orbit == null ||
                active.orbit.referenceBody != targetBody)
            {
                hasLiveTelemetry = false;
                ResetLockState();
                return;
            }

            Orbit anchorOrbit = ResolveAnchorOrbit();
            if (anchorOrbit == null || anchorOrbit.period <= 0.0)
            {
                hasLiveTelemetry = false;
                ResetLockState();
                return;
            }

            double ut = Planetarium.GetUniversalTime();
            if (!TryComputePhaseMetrics(anchorOrbit, active.orbit, ut, out double signedPhaseDeg, out double periodRatio))
            {
                hasLiveTelemetry = false;
                ResetLockState();
                return;
            }

            // Shortest signed angular distance around the 360° circle (prevents ±180° flicker).
            double phaseError = Math.Abs(DeltaAngleDeg(signedPhaseDeg, targetPhaseDeg));
            hasLiveTelemetry = true;
            currentPhaseDeg = signedPhaseDeg;
            currentPhaseErrorDeg = phaseError;
            currentPeriodErrorPct = periodRatio * 100.0;

            // Hysteresis: tighter thresholds to enter lock, slightly wider to break lock.
            double phaseTol = isLockedInWedge ? ExitPhaseToleranceDeg : EnterPhaseToleranceDeg;
            double periodTol = isLockedInWedge ? ExitPeriodToleranceRatio : EnterPeriodToleranceRatio;

            if (phaseError <= phaseTol && periodRatio <= periodTol)
            {
                if (!isLockedInWedge)
                {
                    isLockedInWedge = true;
                    lastUpdateUT = ut;
                    holdElapsedSec = 0.0;
                }
                else if (lastUpdateUT > 0.0 && ut >= lastUpdateUT)
                {
                    holdElapsedSec += (ut - lastUpdateUT);
                }
                lastUpdateUT = ut;

                if (holdElapsedSec >= holdDurationSec)
                {
                    // Stage 1 Complete: lock permanently so future orbital drift cannot undo this.
                    DisableOnStateChange = true;
                    isLockedInWedge = true;
                    base.SetComplete();
                    GameEvents.Contract.onParameterChange.Fire(Root, this);
                    ScreenMessages.PostScreenMessage(
                        string.Format("Constellation Phase Locked ({0} of {1})!", FormatPhaseDirection(targetPhaseDeg), anchorVesselName),
                        5.0f,
                        ScreenMessageStyle.UPPER_CENTER);
                    return;
                }
            }
            else
            {
                ResetLockState();
            }

            // Refresh the stock Contracts window title at ~1 Hz so the countdown stays live.
            if (Time.unscaledTime >= nextTitleRefreshTime)
            {
                nextTitleRefreshTime = Time.unscaledTime + 1.0f;
                GameEvents.Contract.onParameterChange.Fire(Root, this);
            }
        }

        // =====================================================================
        // Orbital Geometry & Map-View Data Helpers
        // =====================================================================

        /// <summary>
        /// Supplies world-space positions and the anchor's orbit normal to ConstellationMapRenderer
        /// so the Map-View visuals (Wedge, Clock Hands, Ghost Slot) match the exact math used here.
        /// </summary>
        internal bool TryGetMapGeometry(
            out Orbit anchorOrbit,
            out Vector3d anchorWorldPos,
            out Vector3d ghostWorldPos,
            out Vector3d orbitNormalWorld)
        {
            anchorOrbit = ResolveAnchorOrbit();
            anchorWorldPos = Vector3d.zero;
            ghostWorldPos = Vector3d.zero;
            orbitNormalWorld = Vector3d.up;

            if (anchorOrbit == null || targetBody == null)
                return false;

            double ut = Planetarium.GetUniversalTime();
            anchorWorldPos = anchorOrbit.getPositionAtUT(ut);
            Vector3d rAnchor = anchorWorldPos - targetBody.position;
            if (rAnchor.sqrMagnitude < 1.0)
                return false;

            // KSP's getOrbitalVelocityAtUT returns orbit-frame (x, z, y); swizzle to Unity world (x, y, z).
            Vector3d vOrb = anchorOrbit.getOrbitalVelocityAtUT(ut);
            Vector3d vAnchor = new Vector3d(vOrb.x, vOrb.z, vOrb.y);
            orbitNormalWorld = Vector3d.Cross(rAnchor, vAnchor).normalized;
            if (orbitNormalWorld.sqrMagnitude < 0.5)
                return false;

            // Rotate the anchor's radial vector around orbitNormalWorld by targetPhaseDeg.
            // Positive angles advance prograde (ahead of anchor); negative angles trail behind.
            Vector3d ghostRel = RotateAroundAxis(rAnchor, orbitNormalWorld, targetPhaseDeg);
            ghostWorldPos = targetBody.position + ghostRel;
            return true;
        }

        /// <summary>
        /// Computes the signed phase angle (in [-180, +180]) of the active vessel relative to
        /// the anchor satellite, projected onto the anchor's orbital plane.
        /// </summary>
        private bool TryComputePhaseMetrics(
            Orbit anchorOrbit,
            Orbit vesselOrbit,
            double ut,
            out double signedPhaseDeg,
            out double periodErrorRatio)
        {
            signedPhaseDeg = 0.0;
            periodErrorRatio = 1.0;

            if (targetBody == null || anchorOrbit.period <= 0.0 || vesselOrbit.period <= 0.0)
                return false;

            periodErrorRatio = Math.Abs(vesselOrbit.period - anchorOrbit.period) / anchorOrbit.period;

            // 1) World-space radial vectors from the parent body's center.
            Vector3d rAnchor = anchorOrbit.getPositionAtUT(ut) - targetBody.position;
            Vector3d rVessel = vesselOrbit.getPositionAtUT(ut) - targetBody.position;
            if (rAnchor.sqrMagnitude < 1.0 || rVessel.sqrMagnitude < 1.0)
                return false;

            // 2) World-space orbit normal (angular momentum direction: r x v).
            Vector3d vOrb = anchorOrbit.getOrbitalVelocityAtUT(ut);
            Vector3d vAnchor = new Vector3d(vOrb.x, vOrb.z, vOrb.y);
            Vector3d orbitNormal = Vector3d.Cross(rAnchor, vAnchor).normalized;
            if (orbitNormal.sqrMagnitude < 0.5)
                return false;

            // 3) Project the active vessel's radial vector onto the anchor's orbital plane
            //    so slight inclination differences don't skew the phase angle.
            Vector3d rVesselProj = rVessel - orbitNormal * Vector3d.Dot(rVessel, orbitNormal);
            if (rVesselProj.sqrMagnitude < 1.0)
                return false;

            Vector3d aUnit = rAnchor.normalized;
            Vector3d vUnit = rVesselProj.normalized;

            // 4) Signed angle around orbitNormal via atan2(dot(n, a x b), dot(a, b)).
            //    In Unity's left-handed space with n = r x v, +angle = ahead (prograde).
            double sinTerm = Vector3d.Dot(orbitNormal, Vector3d.Cross(aUnit, vUnit));
            double cosTerm = Vector3d.Dot(aUnit, vUnit);
            signedPhaseDeg = Math.Atan2(sinTerm, cosTerm) * (180.0 / Math.PI);
            return true;
        }

        private Vessel FindAnchorVessel()
        {
            return FindVesselByPersistentId(anchorPersistentId);
        }

        internal static Vessel FindVesselByPersistentId(uint persistentId)
        {
            if (persistentId == 0 || FlightGlobals.Vessels == null)
                return null;
            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v != null && v.persistentId == persistentId)
                    return v;
            }
            return null;
        }

        private Orbit ResolveAnchorOrbit()
        {
            Vessel anchor = FindAnchorVessel();
            if (anchor != null && anchor.orbit != null && anchor.orbit.referenceBody == targetBody)
            {
                CacheOrbitElements(anchor.orbit);
                return anchor.orbit;
            }

            if (hasCachedOrbit && targetBody != null)
            {
                return new Orbit(cachedInc, cachedEcc, cachedSma, cachedLan, cachedArgPe, cachedMeanAnomalyAtEpoch, cachedEpoch, targetBody);
            }

            return null;
        }

        private void CacheOrbitElements(Orbit o)
        {
            if (o == null)
                return;
            hasCachedOrbit = true;
            cachedSma = o.semiMajorAxis;
            cachedEcc = o.eccentricity;
            cachedInc = o.inclination;
            cachedLan = o.LAN;
            cachedArgPe = o.argumentOfPeriapsis;
            cachedMeanAnomalyAtEpoch = o.meanAnomalyAtEpoch;
            cachedEpoch = o.epoch;
        }

        private void ResetLockState()
        {
            isLockedInWedge = false;
            holdElapsedSec = 0.0;
            lastUpdateUT = -1.0;
        }

        internal static Vector3d RotateAroundAxis(Vector3d vec, Vector3d unitAxis, double angleDeg)
        {
            double rad = angleDeg * (Math.PI / 180.0);
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);
            // Rodrigues' rotation formula: v*cos + (k x v)*sin + k*(k.v)*(1-cos)
            return vec * cos + Vector3d.Cross(unitAxis, vec) * sin + unitAxis * (Vector3d.Dot(unitAxis, vec) * (1.0 - cos));
        }

        internal static double NormalizeSignedAngle(double deg)
        {
            double d = deg % 360.0;
            if (d > 180.0) d -= 360.0;
            if (d <= -180.0) d += 360.0;
            return d;
        }

        internal static double DeltaAngleDeg(double currentDeg, double targetDeg)
        {
            return NormalizeSignedAngle(targetDeg - currentDeg);
        }

        internal static string FormatPhaseDirection(double phaseDeg)
        {
            double absDeg = Math.Abs(phaseDeg);
            if (Math.Abs(absDeg - 180.0) < 0.5)
                return "180° Opposite";
            return phaseDeg >= 0.0
                ? string.Format("{0:0.#}° Ahead", absDeg)
                : string.Format("{0:0.#}° Behind", absDeg);
        }
    }
}
