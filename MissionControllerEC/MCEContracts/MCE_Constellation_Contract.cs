using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using FinePrint.Contracts.Parameters;
using FinePrint.Utilities;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC.MCEContracts
{
    /// <summary>
    /// Standalone procedural Mission Control contract that automatically appears in the
    /// Available Contracts list whenever the player already has at least one near-circular
    /// (eccentricity <= 0.03) Relay or Probe orbiting a celestial body.
    ///
    /// Why this exists:
    /// Players don't have to open the Custom Contract Dossier to get constellation missions—
    /// Career Mode naturally notices existing satellites and offers follow-up missions to
    /// place 180°, 120°, or 90° phased companions into the exact same orbital plane.
    /// </summary>
    public class MCE_Constellation_Contract : Contract
    {
        // =====================================================================
        // Persisted Contract Fields
        // =====================================================================
        private CelestialBody targetBody;
        private uint anchorPersistentId;
        private string anchorName = "Anchor Satellite";
        private double targetPhaseDeg = 120.0;
        private double anchorAltMeters = 100000.0;
        private double anchorIncDeg = 0.0;

        private static readonly double[] SpacingPresets = { 180.0, 120.0, -120.0, 90.0, -90.0 };

        public MCE_Constellation_Contract()
        {
        }

        // =====================================================================
        // Procedural Generation
        // =====================================================================
        public override bool MeetRequirements()
        {
            return true;
        }

        protected override bool Generate()
        {
            // Avoid churning procedural generation while in Flight.
            if (HighLogic.LoadedSceneIsFlight)
                return false;

            if (HighLogic.CurrentGame == null || ContractSystem.Instance == null)
                return false;

            MCE_IntergratedSettings settings = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>();
            if (settings != null && !settings.ConstellationContracts)
                return false;

            // Cap simultaneous offered + active constellation contracts so Mission Control stays balanced.
            int currentCount = ContractSystem.Instance.GetCurrentContracts<MCE_Constellation_Contract>().Count();
            if (currentCount >= 2)
                return false;

            // Scan for existing near-circular Relays/Probes in stable orbit.
            List<Vessel> candidates = FindValidCircularAnchors();
            if (candidates.Count == 0)
                return false;

            // Pick a random anchor satellite and a constellation spacing preset.
            Vessel anchor = candidates[SaveInfo.rnd.Next(0, candidates.Count)];
            targetBody = anchor.orbit.referenceBody;
            anchorPersistentId = anchor.persistentId;
            anchorName = string.IsNullOrEmpty(anchor.vesselName)
                ? "Relay Satellite"
                : anchor.vesselName.Replace("(unloaded)", "").Trim();
            targetPhaseDeg = SpacingPresets[SaveInfo.rnd.Next(0, SpacingPresets.Length)];

            anchorAltMeters = Math.Max(1000.0, (anchor.orbit.ApA + anchor.orbit.PeA) * 0.5);
            anchorIncDeg = anchor.orbit.inclination;

            // 1) Stock SpecificOrbitParameter synced to the anchor's exact orbital plane.
            //    This draws the glowing target orbit ring in Map View and checks shape/plane.
            OrbitType orbitType = Math.Abs(anchorIncDeg) >= 75.0 && Math.Abs(anchorIncDeg) <= 105.0
                ? OrbitType.POLAR
                : (Math.Abs(anchorIncDeg) <= 5.0 || Math.Abs(anchorIncDeg) >= 175.0 ? OrbitType.EQUATORIAL : OrbitType.RANDOM);

            ContractParameter specOrbit = AddParameter(new SpecificOrbitParameter(
                orbitType,
                anchor.orbit.inclination,
                anchor.orbit.eccentricity,
                anchor.orbit.semiMajorAxis,
                anchor.orbit.LAN,
                anchor.orbit.argumentOfPeriapsis,
                0.0,
                0.0,
                targetBody,
                4.0));
            specOrbit.SetFunds(6000f, targetBody);
            specOrbit.SetReputation(3f, targetBody);

            // 2) Stage 1 PhaseAngleParameter: 15-minute stabilization lock inside the ±6°
            //    Tolerance Wedge with ±0.5% orbital period match, then locks permanently.
            float payMult = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEContractPayoutMult;
            ContractParameter phaseParam = AddParameter(
                new PhaseAngleParameter(targetBody, anchorPersistentId, anchorName, targetPhaseDeg));
            phaseParam.DisableOnStateChange = true;
            phaseParam.SetFunds(8500f * payMult, targetBody);
            phaseParam.SetReputation(5f, targetBody);

            // 3) Uncrewed relay/probe requirement.
            AddParameter(new GetCrewCount(0));

            SetExpiry(3f, 15f);
            SetDeadlineYears(1.5f, targetBody);
            SetReputation(12f, 20f, targetBody);
            SetFunds(6000f * payMult, 36000f * payMult, 30000f * payMult, targetBody);

            Debug.Log(string.Format("[MCE Constellation] Generate() SUCCEEDED: body={0}, anchor={1} (id={2}), phase={3}",
                targetBody.bodyName, anchorName, anchorPersistentId, targetPhaseDeg));
            return true;
        }

        /// <summary>
        /// Scans FlightGlobals.Vessels for orbiting Relay or Probe craft in near-circular
        /// orbits (eccentricity <= 0.03) suitable as constellation anchors.
        /// </summary>
        private static List<Vessel> FindValidCircularAnchors()
        {
            List<Vessel> results = new List<Vessel>();
            if (FlightGlobals.Vessels == null)
                return results;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v == null || v.orbit == null || v.orbit.referenceBody == null)
                    continue;
                if (v.situation != Vessel.Situations.ORBITING)
                    continue;
                if (v.vesselType != VesselType.Relay && v.vesselType != VesselType.Probe)
                    continue;
                if (v.orbit.eccentricity > 0.03)
                    continue;

                results.Add(v);
            }
            return results;
        }

        // =====================================================================
        // Contract Metadata & Persistence
        // =====================================================================
        public override bool CanBeCancelled() => true;
        public override bool CanBeDeclined() => true;

        protected override string GetHashString()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format("MCE_Constellation_{0}_{1}_{2:F0}_{3}", bodyName, anchorPersistentId, targetPhaseDeg, MissionSeed);
        }

        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Target";
            return string.Format(
                "Expand {0} Relay Constellation: Phase {1} from {2}",
                bodyName,
                PhaseAngleParameter.FormatPhaseDirection(targetPhaseDeg),
                anchorName);
        }

        protected override string GetDescription()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return string.Format(
                "Our communications network around {0} has an active relay ({1}) in a stable circular orbit. " +
                "Launch a new uncrewed relay satellite into the exact same orbital plane and position it {2} from {1} " +
                "to expand coverage.\n\n" +
                "Use Map View's Ghost Slot reticle, Tolerance Wedge, and Phase Spokes to line up your phasing burn, " +
                "then hold formation within ±6° and ±0.5% orbital period for 15 minutes to lock the slot.",
                bodyName,
                anchorName,
                PhaseAngleParameter.FormatPhaseDirection(targetPhaseDeg));
        }

        protected override string GetSynopsys()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return string.Format(
                "Launch an uncrewed relay into {0} orbit (~{1:N0} km, {2:0.#}° inc) and phase {3} from {4}.",
                bodyName,
                anchorAltMeters / 1000.0,
                anchorIncDeg,
                PhaseAngleParameter.FormatPhaseDirection(targetPhaseDeg),
                anchorName);
        }

        protected override string GetNotes()
        {
            return "Anchor must remain in orbit (or fallback orbital plane is used). Hold the Tolerance Wedge for 15 minutes to lock.";
        }

        protected override string MessageCompleted()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "the target body";
            return string.Format(
                "Constellation slot locked! The {0} relay network is now expanded {1} from {2}.",
                bodyName,
                PhaseAngleParameter.FormatPhaseDirection(targetPhaseDeg),
                anchorName);
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyIdx = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetBody", bodyIdx);
            node.AddValue("anchorPersistentId", anchorPersistentId);
            node.AddValue("anchorName", anchorName ?? "Anchor Satellite");
            node.AddValue("targetPhaseDeg", targetPhaseDeg);
            node.AddValue("anchorAltMeters", anchorAltMeters);
            node.AddValue("anchorIncDeg", anchorIncDeg);
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch != null ? Planetarium.fetch.Home : null, targetBody, "targetBody");
            if (!uint.TryParse(node.GetValue("anchorPersistentId"), out anchorPersistentId))
                anchorPersistentId = 0;
            Tools.ContractLoadCheck(node, ref anchorName, "Anchor Satellite", anchorName, "anchorName");
            Tools.ContractLoadCheck(node, ref targetPhaseDeg, 120.0, targetPhaseDeg, "targetPhaseDeg");
            Tools.ContractLoadCheck(node, ref anchorAltMeters, 100000.0, anchorAltMeters, "anchorAltMeters");
            Tools.ContractLoadCheck(node, ref anchorIncDeg, 0.0, anchorIncDeg, "anchorIncDeg");
        }
    }
}
