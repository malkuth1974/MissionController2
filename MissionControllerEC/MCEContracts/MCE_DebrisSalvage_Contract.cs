using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.MCEContracts
{
    /// <summary>
    /// Procedural-only Orbital Debris De-Orbit & Salvage Contract ("Kessler Cleanup").
    ///
    /// Why this exists:
    /// Players naturally leave spent upper stages and adapters in orbit around Kerbin, Mun,
    /// and Minmus. This contract scans FlightGlobals.Vessels for real player-created space junk
    /// (VesselType.Debris >= 0.5t in stable orbit) and pays the player to eliminate it—either
    /// by burning it up in the atmosphere, impacting an airless body, or recovering it intact
    /// with a Klaw / EVA-attached parachutes (which stacks naturally with MC3's StageRecoveryEngine).
    /// </summary>
    public class MCE_DebrisSalvage_Contract : Contract
    {
        // =====================================================================
        // Persisted Contract Fields
        // =====================================================================
        private CelestialBody targetBody;
        private uint debrisPersistentId;
        private uint debrisRootPartFlightId;
        private string debrisName = "Orbital Debris";
        private double debrisMassTons = 0.5;
        private double debrisAltMeters = 100000.0;
        private double debrisIncDeg = 0.0;

        // Minimum debris mass (metric tons) to ignore tiny decouplers, fairings, and struts.
        private const float MinDebrisMassTons = 0.5f;
        private const int MaxSimultaneousContracts = 2;

        public MCE_DebrisSalvage_Contract()
        {
        }

        // =====================================================================
        // Procedural Generation & Real Debris Scanner
        // =====================================================================

        /// <summary>
        /// Always allow ContractSystem to evaluate Generate(); Generate() itself returns
        /// false cleanly whenever space is clean or no qualifying debris is in orbit.
        /// </summary>
        public override bool MeetRequirements()
        {
            return true;
        }

        protected override bool Generate()
        {
            // Avoid churning contract generation while the player is actively flying.
            if (HighLogic.LoadedSceneIsFlight)
                return false;

            if (HighLogic.CurrentGame == null || ContractSystem.Instance == null)
                return false;

            MCE_IntergratedSettings settings = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings>();
            if (settings != null && !settings.DebrisSalvageContracts)
                return false;

            // Cap simultaneous offered + active Kessler cleanup contracts at 2 so Mission Control
            // never floods the board even if the player has dozens of spent stages in orbit.
            List<MCE_DebrisSalvage_Contract> existingContracts =
                ContractSystem.Instance.GetCurrentContracts<MCE_DebrisSalvage_Contract>().ToList();
            if (existingContracts.Count >= MaxSimultaneousContracts)
                return false;

            // Collect persistentIds already claimed by other offered or active cleanup contracts
            // so two contracts never target the exact same piece of debris.
            HashSet<uint> claimedIds = new HashSet<uint>();
            for (int i = 0; i < existingContracts.Count; i++)
            {
                MCE_DebrisSalvage_Contract existing = existingContracts[i];
                if (existing != null && existing.debrisPersistentId != 0)
                    claimedIds.Add(existing.debrisPersistentId);
            }

            List<Vessel> candidates = FindQualifyingDebris(claimedIds);
            if (candidates.Count == 0)
                return false;

            // Pick a random qualifying piece of debris from the player's actual save.
            Vessel chosen = candidates[SaveInfo.rnd.Next(0, candidates.Count)];
            targetBody = chosen.orbit.referenceBody;
            debrisPersistentId = chosen.persistentId;
            debrisName = string.IsNullOrEmpty(chosen.vesselName)
                ? "Orbital Debris"
                : chosen.vesselName.Replace("(unloaded)", "").Trim();
            debrisMassTons = Math.Max(MinDebrisMassTons, chosen.GetTotalMass());
            debrisAltMeters = Math.Max(0.0, (chosen.orbit.ApA + chosen.orbit.PeA) * 0.5);
            debrisIncDeg = chosen.orbit.inclination;

            // Scale payout slightly with debris mass and destination body weight so heavier
            // upper stages around Mun/Minmus pay appropriately more than small Kerbin junk.
            float payMult = 1.0f;
            MCE_IntergratedSettings3 settings3 = HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>();
            if (settings3 != null)
                payMult = settings3.MCEContractPayoutMult;

            float massBonus = Mathf.Clamp((float)debrisMassTons * 1200f, 600f, 18000f);
            float bodyMult = targetBody.bodyName == "Kerbin" ? 1.0f : 1.45f;
            float completionFunds = (14000f + massBonus) * bodyMult * payMult;
            float advanceFunds = completionFunds * 0.20f;
            float failureFunds = completionFunds * 0.50f;

            uint rootPartFlightId = chosen.rootPart != null
                ? chosen.rootPart.flightID
                : (chosen.protoVessel != null && chosen.protoVessel.protoPartSnapshots.Count > 0
                    ? chosen.protoVessel.protoPartSnapshots[0].flightID
                    : 0);

            ContractParameter deorbitParam = AddParameter(
                new DebrisDeorbitParameter(debrisPersistentId, rootPartFlightId, debrisName, debrisMassTons, targetBody.bodyName));
            deorbitParam.DisableOnStateChange = true;
            deorbitParam.SetFunds(completionFunds * 0.35f, targetBody);
            deorbitParam.SetReputation(4f, targetBody);

            SetExpiry(3f, 15f);
            SetDeadlineYears(1.5f, targetBody);
            SetReputation(10f, 18f, targetBody);
            SetScience(targetBody.bodyName == "Kerbin" ? 1.0f : 2.5f, targetBody);
            SetFunds(advanceFunds, completionFunds, failureFunds, targetBody);

            Debug.Log(string.Format(
                "[MCE DebrisSalvage] Generate() SUCCEEDED: body={0}, debris='{1}' (pid={2}, mass={3:F2}t, alt={4:F0}m)",
                targetBody.bodyName, debrisName, debrisPersistentId, debrisMassTons, debrisAltMeters));

            return true;
        }

        /// <summary>
        /// Scans FlightGlobals.Vessels for real player orbital debris around Kerbin, Mun, or Minmus.
        /// </summary>
        private static List<Vessel> FindQualifyingDebris(HashSet<uint> claimedIds)
        {
            List<Vessel> results = new List<Vessel>();
            if (FlightGlobals.Vessels == null)
                return results;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v == null)
                    continue;

                // Only target real debris—never active probes, relays, stations, or asteroids.
                if (v.vesselType != VesselType.Debris)
                    continue;

                if (v.persistentId == 0 || claimedIds.Contains(v.persistentId))
                    continue;

                // Must be in a stable orbit (not already falling, landed, or escaping).
                if (v.situation != Vessel.Situations.ORBITING)
                    continue;

                if (v.orbit == null || v.orbit.referenceBody == null)
                    continue;

                string bodyName = v.orbit.referenceBody.bodyName;
                if (bodyName != "Kerbin" && bodyName != "Mun" && bodyName != "Minmus")
                    continue;

                // Vessel.GetTotalMass() works for both loaded vessels (live Parts) and unloaded
                // vessels (ProtoPartSnapshots), letting us filter out tiny massless decouplers/fairings.
                if (v.GetTotalMass() < MinDebrisMassTons)
                    continue;

                results.Add(v);
            }

            return results;
        }

        // =====================================================================
        // Contract Text & Metadata
        // =====================================================================
        public override bool CanBeCancelled() => true;
        public override bool CanBeDeclined() => true;

        protected override string GetHashString()
        {
            return string.Format("MCE_DebrisSalvage_{0}_{1}_{2}",
                targetBody != null ? targetBody.bodyName : "Kerbin",
                debrisPersistentId,
                MissionSeed);
        }

        protected override string GetTitle()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Kerbin";
            return string.Format("Kessler Cleanup: De-Orbit {0} ({1})", debrisName, bodyName);
        }

        protected override string GetDescription()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Kerbin";
            return string.Format(
                "Tracking stations have flagged \"{0}\" ({1:F2} t) in a {2:F0} km, {3:F1}° orbit around {4} as a Kessler collision hazard. " +
                "Rendezvous with the derelict hardware using a Klaw, EVA-attached retro/parachute pack, or tug craft and either send it to burn up / impact " +
                "or bring it home intact for Stage Recovery salvage.",
                debrisName, debrisMassTons, debrisAltMeters / 1000.0, debrisIncDeg, bodyName);
        }

        protected override string GetSynopsys()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Kerbin";
            return string.Format(
                "De-orbit or salvage \"{0}\" ({1:F2} t) from {2} orbit. Complete the mission by de-orbiting the debris to burn up or impact, or by attaching parachutes / recovering it intact at Kerbin for Stage Recovery salvage cash.",
                debrisName, debrisMassTons, bodyName);
        }

        protected override string GetNotes()
        {
            return "MCETargetMarkerRenderer will highlight this debris in both Map View and Flight/EVA View even if Debris icons are hidden in the tracking filter.";
        }

        protected override string MessageCompleted()
        {
            string bodyName = targetBody != null ? targetBody.bodyName : "Kerbin";
            return string.Format(
                "Orbital debris \"{0}\" ({1:F2} t) has been cleared from {2} orbit. Tracking stations confirm the corridor is safe!",
                debrisName, debrisMassTons, bodyName);
        }

        // =====================================================================
        // Persistence (OnSave / OnLoad)
        // =====================================================================
        protected override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            if (targetBody != null)
                node.AddValue("targetBody", targetBody.bodyName);
            node.AddValue("debrisPersistentId", debrisPersistentId);
            node.AddValue("debrisRootPartFlightId", debrisRootPartFlightId);
            node.AddValue("debrisName", debrisName ?? "Orbital Debris");
            node.AddValue("debrisMassTons", debrisMassTons);
            node.AddValue("debrisAltMeters", debrisAltMeters);
            node.AddValue("debrisIncDeg", debrisIncDeg);
        }

        protected override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            if (node == null)
                return;

            string bodyName = node.GetValue("targetBody");
            if (!string.IsNullOrEmpty(bodyName))
                targetBody = FlightGlobals.Bodies.FirstOrDefault(b => b != null && b.bodyName == bodyName);
            if (targetBody == null && Planetarium.fetch != null)
                targetBody = Planetarium.fetch.Home;

            if (!uint.TryParse(node.GetValue("debrisPersistentId"), out debrisPersistentId))
                debrisPersistentId = 0;

            if (!uint.TryParse(node.GetValue("debrisRootPartFlightId"), out debrisRootPartFlightId))
                debrisRootPartFlightId = 0;

            Tools.ContractLoadCheck(node, ref debrisName, "Orbital Debris", debrisName, "debrisName");

            if (!double.TryParse(node.GetValue("debrisMassTons"), out debrisMassTons))
                debrisMassTons = 0.5;
            if (!double.TryParse(node.GetValue("debrisAltMeters"), out debrisAltMeters))
                debrisAltMeters = 100000.0;
            if (!double.TryParse(node.GetValue("debrisIncDeg"), out debrisIncDeg))
                debrisIncDeg = 0.0;
        }
    }

    /// <summary>
    /// ContractParameter that tracks a specific piece of player debris by persistentId and
    /// completes when it is destroyed on re-entry/impact, placed onto a terminal suborbital
    /// trajectory, or recovered intact (e.g. via KSP recovery or MC3's StageRecoveryEngine).
    ///
    /// Why persistentId instead of Vessel.id (Guid):
    /// When a vessel docks or gets grabbed by an Advanced Grabbing Unit (Klaw), KSP may merge
    /// or re-assign Guid IDs, whereas persistentId uniquely identifies the target craft/stage
    /// across saves and scene transitions.
    /// </summary>
    public class DebrisDeorbitParameter : ContractParameter
    {
        private uint debrisPersistentId;
        private uint debrisRootPartFlightId;
        private string debrisName = "Orbital Debris";
        private double debrisMassTons = 0.5;
        private string targetBodyName = "Kerbin";

        // Exposed internally so MCETargetMarkerRenderer can highlight the debris in Map & Flight views.
        internal uint DebrisPersistentId => debrisPersistentId;
        internal string DebrisName => debrisName;
        internal double DebrisMassTons => debrisMassTons;
        internal string TargetBodyName => targetBodyName;

        public DebrisDeorbitParameter()
        {
        }

        public DebrisDeorbitParameter(uint persistentId, uint rootPartFlightId, string name, double massTons, string bodyName)
        {
            debrisPersistentId = persistentId;
            debrisRootPartFlightId = rootPartFlightId;
            debrisName = string.IsNullOrEmpty(name) ? "Orbital Debris" : name;
            debrisMassTons = massTons;
            targetBodyName = string.IsNullOrEmpty(bodyName) ? "Kerbin" : bodyName;
        }

        protected override string GetTitle()
        {
            return string.Format("De-orbit or recover \"{0}\" ({1:F2} t) at {2}",
                debrisName, debrisMassTons, targetBodyName);
        }

        protected override string GetHashString()
        {
            return string.Format("DebrisDeorbit_{0}_{1}", debrisPersistentId, targetBodyName);
        }

        // =====================================================================
        // GameEvents Registration (Destruction & Recovery Hooks)
        // =====================================================================
        protected override void OnRegister()
        {
            // Fires right before KSP destroys a vessel (re-entry burn-up, ground impact, or
            // StageRecoveryEngine atmospheric salvage). Completing here ensures burn-up counts as success.
            GameEvents.onVesselWillDestroy.Add(OnVesselWillDestroy);

            // Fires when a vessel or recovered stage is recovered at Kerbin (stock recovery or Klaw).
            GameEvents.onVesselRecovered.Add(OnVesselRecovered);

            // Re-resolve the debris vessel when Klaw grab/release or docking modifies a vessel's parts.
            GameEvents.onVesselWasModified.Add(OnVesselWasModified);
        }

        protected override void OnUnregister()
        {
            GameEvents.onVesselWillDestroy.Remove(OnVesselWillDestroy);
            GameEvents.onVesselRecovered.Remove(OnVesselRecovered);
            GameEvents.onVesselWasModified.Remove(OnVesselWasModified);
        }

        private void OnVesselWasModified(Vessel v)
        {
            if (State != ParameterState.Incomplete)
                return;

            ResolveDebrisVessel();
        }

        private void OnVesselWillDestroy(Vessel v)
        {
            if (State != ParameterState.Incomplete || v == null || debrisPersistentId == 0)
                return;

            if (v.persistentId == debrisPersistentId ||
                (debrisRootPartFlightId != 0 && VesselHasPartFlightId(v, debrisRootPartFlightId)))
            {
                Debug.Log(string.Format("[MCE DebrisSalvage] Debris '{0}' (pid={1}) destroyed/salvaged — completing parameter.",
                    debrisName, debrisPersistentId));
                SetComplete();
            }
        }

        private void OnVesselRecovered(ProtoVessel pv, bool quick)
        {
            if (State != ParameterState.Incomplete || pv == null || debrisPersistentId == 0)
                return;

            if (pv.persistentId == debrisPersistentId)
            {
                Debug.Log(string.Format("[MCE DebrisSalvage] Debris '{0}' (pid={1}) recovered intact — completing parameter.",
                    debrisName, debrisPersistentId));
                SetComplete();
            }
        }

        // =====================================================================
        // Per-Tick Trajectory & Escape Evaluation
        // =====================================================================
        protected override void OnUpdate()
        {
            if (State != ParameterState.Incomplete || debrisPersistentId == 0)
                return;

            Vessel v = ResolveDebrisVessel();
            if (v == null)
                return;

            // Only fail if the debris somehow escapes the parent body's SOI entirely.
            if (v.situation == Vessel.Situations.ESCAPING)
            {
                Debug.Log(string.Format("[MCE DebrisSalvage] Debris '{0}' (pid={1}) escaped SOI — failing parameter.",
                    debrisName, debrisPersistentId));
                SetFailed();
                return;
            }

            // Landed or splashed down means it is out of orbit and ready for (or already) salvaged.
            if (v.situation == Vessel.Situations.LANDED || v.situation == Vessel.Situations.SPLASHED)
            {
                SetComplete();
                return;
            }

            // Suborbital trajectory guaranteed to burn up / impact:
            //   - Atmospheric body (Kerbin): PeA < 25,000 m ensures atmospheric capture & burn-up.
            //   - Airless body (Mun/Minmus): PeA < 0 m ensures surface impact.
            if (v.situation == Vessel.Situations.SUB_ORBITAL && v.orbit != null && v.mainBody != null)
            {
                double thresholdPeA = v.mainBody.atmosphere ? 25000.0 : 0.0;
                if (v.orbit.PeA < thresholdPeA)
                {
                    SetComplete();
                }
            }
        }

        /// <summary>
        /// Resolves the target debris vessel, surviving Klaw grab/release and docking ID resets.
        /// KSP assigns a new Vessel.persistentId when a Klaw releases a grabbed vessel, whereas
        /// Part.flightID on the debris root part never changes across merges or separations.
        /// </summary>
        // MC3-REVIEW: (Lesson Learned / Dev Find) Track immutable Part.flightID alongside Vessel.persistentId so Klaw grab/release never loses the target.
        internal Vessel ResolveDebrisVessel()
        {
            Vessel v = FindVesselByPersistentId(debrisPersistentId);
            if (v != null)
            {
                // Lazily capture rootPart.flightID for contracts created before this field existed.
                if (debrisRootPartFlightId == 0 && v.rootPart != null)
                    debrisRootPartFlightId = v.rootPart.flightID;
                return v;
            }

            if (FlightGlobals.Vessels == null)
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel candidate = FlightGlobals.Vessels[i];
                if (candidate == null)
                    continue;

                bool matchedByFlightId = debrisRootPartFlightId != 0 && VesselHasPartFlightId(candidate, debrisRootPartFlightId);
                bool matchedByName = !string.IsNullOrEmpty(debrisName) &&
                    candidate.vesselName == debrisName &&
                    candidate.vesselType == VesselType.Debris;

                if (matchedByFlightId || matchedByName)
                {
                    debrisPersistentId = candidate.persistentId;
                    return candidate;
                }
            }

            return null;
        }

        private static bool VesselHasPartFlightId(Vessel v, uint flightId)
        {
            if (v == null || flightId == 0)
                return false;

            if (v.Parts != null && v.Parts.Count > 0)
            {
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    Part p = v.Parts[i];
                    if (p != null && p.flightID == flightId)
                        return true;
                }
            }
            else if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
            {
                for (int i = 0; i < v.protoVessel.protoPartSnapshots.Count; i++)
                {
                    ProtoPartSnapshot snap = v.protoVessel.protoPartSnapshots[i];
                    if (snap != null && snap.flightID == flightId)
                        return true;
                }
            }

            return false;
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

        // =====================================================================
        // Persistence (OnSave / OnLoad)
        // =====================================================================
        protected override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            node.AddValue("debrisPersistentId", debrisPersistentId);
            node.AddValue("debrisRootPartFlightId", debrisRootPartFlightId);
            node.AddValue("debrisName", debrisName ?? "Orbital Debris");
            node.AddValue("debrisMassTons", debrisMassTons);
            node.AddValue("targetBodyName", targetBodyName ?? "Kerbin");
        }

        protected override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            if (node == null)
                return;

            if (!uint.TryParse(node.GetValue("debrisPersistentId"), out debrisPersistentId))
                debrisPersistentId = 0;

            if (!uint.TryParse(node.GetValue("debrisRootPartFlightId"), out debrisRootPartFlightId))
                debrisRootPartFlightId = 0;

            Tools.ContractLoadCheck(node, ref debrisName, "Orbital Debris", debrisName, "debrisName");

            if (!double.TryParse(node.GetValue("debrisMassTons"), out debrisMassTons))
                debrisMassTons = 0.5;

            Tools.ContractLoadCheck(node, ref targetBodyName, "Kerbin", targetBodyName, "targetBodyName");
        }
    }
}
