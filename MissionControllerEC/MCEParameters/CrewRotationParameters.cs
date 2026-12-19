using System;
using System.Collections.Generic;
using Contracts;
using KSP;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// Shared station-lookup and crew-inspection helpers used by One-Way Delivery
    /// and Crew Rotation (Station Handover) contract parameters.
    /// </summary>
    internal static class CrewTransferVesselHelper
    {
        /// <summary>
        /// Finds the target station or base across loaded and unloaded vessels,
        /// preferring immutable part flight IDs before falling back to vessel GUID or name.
        /// </summary>
        internal static Vessel FindStationVessel(uint anchorFlightId, uint rootFlightId, string vesselId, string vesselName)
        {
            if (FlightGlobals.Vessels == null)
                return null;

            if (anchorFlightId != 0)
            {
                Vessel byAnchor = FindVesselByPartFlightId(anchorFlightId);
                if (byAnchor != null)
                    return byAnchor;
            }

            if (rootFlightId != 0 && rootFlightId != anchorFlightId)
            {
                Vessel byRoot = FindVesselByPartFlightId(rootFlightId);
                if (byRoot != null)
                    return byRoot;
            }

            Vessel byId = FindVesselByGuidString(vesselId);
            if (byId != null)
                return byId;

            return FindVesselByName(vesselName);
        }

        /// <summary>
        /// Returns true if the given vessel represents the target station or base
        /// (including while docked with another craft).
        /// </summary>
        internal static bool IsTargetStation(Vessel v, uint anchorFlightId, uint rootFlightId, string vesselId, string vesselName)
        {
            if (v == null)
                return false;

            if (anchorFlightId != 0 && VesselContainsFlightId(v, anchorFlightId))
                return true;

            if (rootFlightId != 0 && rootFlightId != anchorFlightId && VesselContainsFlightId(v, rootFlightId))
                return true;

            // Only fall back to GUID/name if no immutable part IDs were captured yet.
            if (anchorFlightId == 0 && rootFlightId == 0)
            {
                if (!string.IsNullOrEmpty(vesselId) && string.Equals(v.id.ToString(), vesselId, StringComparison.OrdinalIgnoreCase))
                    return true;

                string cleanTarget = CleanVesselName(vesselName);
                string cleanCandidate = CleanVesselName(v.vesselName);
                if (!string.IsNullOrEmpty(cleanTarget) && string.Equals(cleanTarget, cleanCandidate, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Captures an immutable anchor part ID (preferring a permanent station lab/cabin/probe
        /// over a potentially detachable parachute pod) alongside the root part ID.
        /// </summary>
        internal static void CaptureStationAnchorAndRoot(Vessel station, out uint anchorFlightId, out uint rootFlightId)
        {
            anchorFlightId = 0;
            rootFlightId = 0;
            if (station == null)
                return;

            if (station.loaded && station.Parts != null)
            {
                if (station.rootPart != null)
                    rootFlightId = station.rootPart.flightID;

                uint crewedNonChute = 0;
                uint probeNonChute = 0;
                for (int i = 0; i < station.Parts.Count; i++)
                {
                    Part p = station.Parts[i];
                    if (p == null || p.flightID == 0 || p.Modules == null)
                        continue;

                    if (p.Modules.Contains("ModuleScienceLab"))
                    {
                        anchorFlightId = p.flightID;
                        break;
                    }

                    bool hasParachute = p.Modules.Contains("ModuleParachute") || p.Modules.Contains("ModuleDragChute");
                    if (!hasParachute)
                    {
                        if (crewedNonChute == 0 && p.CrewCapacity > 0)
                            crewedNonChute = p.flightID;
                        else if (probeNonChute == 0 && p.Modules.Contains("ModuleCommand"))
                            probeNonChute = p.flightID;
                    }
                }

                if (anchorFlightId == 0)
                    anchorFlightId = crewedNonChute != 0 ? crewedNonChute : (probeNonChute != 0 ? probeNonChute : rootFlightId);
                return;
            }

            if (station.protoVessel != null && station.protoVessel.protoPartSnapshots != null && station.protoVessel.protoPartSnapshots.Count > 0)
            {
                List<ProtoPartSnapshot> snapshots = station.protoVessel.protoPartSnapshots;
                int rIdx = station.protoVessel.rootIndex;
                if (rIdx >= 0 && rIdx < snapshots.Count && snapshots[rIdx] != null)
                    rootFlightId = snapshots[rIdx].flightID;
                else if (snapshots[0] != null)
                    rootFlightId = snapshots[0].flightID;

                uint crewedNonChute = 0;
                uint probeNonChute = 0;
                for (int i = 0; i < snapshots.Count; i++)
                {
                    ProtoPartSnapshot ps = snapshots[i];
                    if (ps == null || ps.flightID == 0)
                        continue;

                    bool hasLab = ProtoPartHasModule(ps, "ModuleScienceLab");
                    if (hasLab)
                    {
                        anchorFlightId = ps.flightID;
                        break;
                    }

                    bool hasParachute = ProtoPartHasModule(ps, "ModuleParachute") || ProtoPartHasModule(ps, "ModuleDragChute");
                    if (!hasParachute)
                    {
                        int cap = ps.partInfo != null && ps.partInfo.partPrefab != null ? ps.partInfo.partPrefab.CrewCapacity : 0;
                        if (crewedNonChute == 0 && cap > 0)
                            crewedNonChute = ps.flightID;
                        else if (probeNonChute == 0 && ProtoPartHasModule(ps, "ModuleCommand"))
                            probeNonChute = ps.flightID;
                    }
                }

                if (anchorFlightId == 0)
                    anchorFlightId = crewedNonChute != 0 ? crewedNonChute : (probeNonChute != 0 ? probeNonChute : rootFlightId);
            }
        }

        internal static bool VesselContainsFlightId(Vessel v, uint flightId)
        {
            if (v == null || flightId == 0)
                return false;

            if (v.loaded && v.Parts != null)
            {
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    if (v.Parts[i] != null && v.Parts[i].flightID == flightId)
                        return true;
                }
                return false;
            }

            return ProtoVesselContainsFlightId(v.protoVessel, flightId);
        }

        internal static bool ProtoVesselContainsFlightId(ProtoVessel pv, uint flightId)
        {
            if (pv == null || flightId == 0 || pv.protoPartSnapshots == null)
                return false;

            for (int i = 0; i < pv.protoPartSnapshots.Count; i++)
            {
                if (pv.protoPartSnapshots[i] != null && pv.protoPartSnapshots[i].flightID == flightId)
                    return true;
            }
            return false;
        }

        internal static Vessel FindVesselByGuidString(string vesselId)
        {
            if (string.IsNullOrEmpty(vesselId) || FlightGlobals.Vessels == null)
                return null;

            if (!Guid.TryParse(vesselId, out Guid targetGuid))
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v != null && v.id == targetGuid)
                    return v;
            }
            return null;
        }

        /// <summary>
        /// Counts non-tourist crew members currently aboard the vessel matching the given GUID string.
        /// </summary>
        internal static int CountNonTouristCrewByVesselId(string vesselId)
        {
            Vessel v = FindVesselByGuidString(vesselId);
            return v != null ? GetNonTouristCrewNames(v).Count : 0;
        }

        /// <summary>
        /// Collects unique names of all active crew (excluding tourists) aboard a loaded or unloaded vessel.
        /// </summary>
        internal static List<string> GetNonTouristCrewNames(Vessel v)
        {
            List<string> names = new List<string>();
            if (v == null)
                return names;

            if (v.loaded)
            {
                List<ProtoCrewMember> crew = v.GetVesselCrew();
                AddUniqueCrewNames(crew, names);
                return names;
            }

            return GetNonTouristCrewNames(v.protoVessel);
        }

        internal static List<string> GetNonTouristCrewNames(ProtoVessel pv)
        {
            List<string> names = new List<string>();
            if (pv == null || pv.protoPartSnapshots == null)
                return names;

            for (int i = 0; i < pv.protoPartSnapshots.Count; i++)
            {
                ProtoPartSnapshot ps = pv.protoPartSnapshots[i];
                if (ps?.protoModuleCrew == null)
                    continue;
                AddUniqueCrewNames(ps.protoModuleCrew, names);
            }
            return names;
        }

        internal static int CountIntersection(List<string> expectedNames, List<string> presentNames)
        {
            if (expectedNames == null || expectedNames.Count == 0 || presentNames == null || presentNames.Count == 0)
                return 0;

            HashSet<string> presentSet = new HashSet<string>(presentNames, StringComparer.Ordinal);
            int matches = 0;
            for (int i = 0; i < expectedNames.Count; i++)
            {
                if (presentSet.Contains(expectedNames[i]))
                    matches++;
            }
            return matches;
        }

        internal static List<string> LoadStringList(ConfigNode node, string key)
        {
            List<string> list = new List<string>();
            if (node == null || string.IsNullOrEmpty(key))
                return list;

            string[] values = node.GetValues(key);
            if (values == null)
                return list;

            for (int i = 0; i < values.Length; i++)
            {
                if (!string.IsNullOrEmpty(values[i]) && !list.Contains(values[i]))
                    list.Add(values[i]);
            }
            return list;
        }

        internal static void SaveStringList(ConfigNode node, string key, List<string> values)
        {
            if (node == null || string.IsNullOrEmpty(key) || values == null)
                return;

            for (int i = 0; i < values.Count; i++)
            {
                if (!string.IsNullOrEmpty(values[i]))
                    node.AddValue(key, values[i]);
            }
        }

        private static Vessel FindVesselByPartFlightId(uint flightId)
        {
            if (flightId == 0 || FlightGlobals.Vessels == null)
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (VesselContainsFlightId(v, flightId))
                    return v;
            }
            return null;
        }

        private static Vessel FindVesselByName(string vesselName)
        {
            string cleanTarget = CleanVesselName(vesselName);
            if (string.IsNullOrEmpty(cleanTarget) || FlightGlobals.Vessels == null)
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v == null)
                    continue;
                if (string.Equals(cleanTarget, CleanVesselName(v.vesselName), StringComparison.OrdinalIgnoreCase))
                    return v;
            }
            return null;
        }

        internal static string CleanVesselName(string rawName)
        {
            return string.IsNullOrEmpty(rawName) ? string.Empty : rawName.Replace("(unloaded)", "").Trim();
        }

        internal static bool ProtoPartHasModule(ProtoPartSnapshot ps, string moduleName)
        {
            if (ps?.modules == null || string.IsNullOrEmpty(moduleName))
                return false;

            for (int i = 0; i < ps.modules.Count; i++)
            {
                if (ps.modules[i] != null && string.Equals(ps.modules[i].moduleName, moduleName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static void AddUniqueCrewNames(List<ProtoCrewMember> crew, List<string> target)
        {
            if (crew == null)
                return;

            for (int i = 0; i < crew.Count; i++)
            {
                ProtoCrewMember pcm = crew[i];
                if (pcm == null || pcm.type != ProtoCrewMember.KerbalType.Crew || string.IsNullOrEmpty(pcm.name))
                    continue;
                if (!target.Contains(pcm.name))
                    target.Add(pcm.name);
            }
        }
    }

    /// <summary>
    /// Tracks delivery of freshly launched crew to a target station or base.
    /// Used by both One-Way Crew Delivery and Crew Rotation (Station Handover) contracts.
    /// </summary>
    public class CrewStationDeliveryParameter : ContractParameter
    {
        private string vesselId = string.Empty;
        private string vesselName = "Target Station";
        private uint stationAnchorFlightId;
        private uint stationRootFlightId;
        private int requiredCrewCount = 1;
        private bool isRotation;
        private bool dockedWithNewShip;
        private int presentCount;
        private bool eventsRegistered;
        private float nextCheckTime;

        private List<string> outgoingCrewNames = new List<string>();
        private List<string> deliveredCrewNames = new List<string>();
        private List<string> freshEvaCrewNames = new List<string>();

        internal bool IsDockedWithNewShip => dockedWithNewShip;
        internal uint StationAnchorFlightId => stationAnchorFlightId;
        internal uint StationRootFlightId => stationRootFlightId;

        public CrewStationDeliveryParameter()
        {
        }

        public CrewStationDeliveryParameter(string targetVesselId, string targetVesselName, int crewCount, bool rotationMode)
        {
            vesselId = targetVesselId ?? string.Empty;
            vesselName = string.IsNullOrEmpty(targetVesselName) ? "Target Station" : targetVesselName;
            requiredCrewCount = Math.Max(1, crewCount);
            isRotation = rotationMode;
        }

        internal void InitializeStationSnapshot(uint anchorId, uint rootId, List<string> initialOutgoingCrew)
        {
            if (anchorId != 0)
                stationAnchorFlightId = anchorId;
            if (rootId != 0)
                stationRootFlightId = rootId;

            outgoingCrewNames.Clear();
            if (initialOutgoingCrew != null)
            {
                for (int i = 0; i < initialOutgoingCrew.Count; i++)
                {
                    if (!string.IsNullOrEmpty(initialOutgoingCrew[i]) && !outgoingCrewNames.Contains(initialOutgoingCrew[i]))
                        outgoingCrewNames.Add(initialOutgoingCrew[i]);
                }
            }
        }

        protected override string GetHashString()
        {
            string seed = Root != null ? Root.MissionSeed.ToString() : "0";
            return (isRotation ? "ReliefCrewStationed_" : "OneWayCrewDelivery_") + vesselName + "_" + seed;
        }

        protected override string GetTitle()
        {
            string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Station" : vesselName;
            if (!dockedWithNewShip)
            {
                return isRotation
                    ? string.Format("Dock a new ship with {0} fresh relief crew at {1}", requiredCrewCount, safeVessel)
                    : string.Format("Deliver {0} newly launched crew to {1}", requiredCrewCount, safeVessel);
            }

            return isRotation
                ? string.Format("Keep {0} relief crew aboard {1} ({2}/{0})", requiredCrewCount, safeVessel, presentCount)
                : string.Format("Delivered crew aboard {0} ({1}/{2})", safeVessel, presentCount, requiredCrewCount);
        }

        protected override string GetNotes()
        {
            return isRotation
                ? "Launch a new ship with fresh crew after accepting this contract, dock with the station, and keep the relief crew aboard."
                : "Launch a new ship with fresh crew after accepting this contract, dock with the station or base, and keep the delivered crew aboard.";
        }

        protected override void OnRegister()
        {
            disableOnStateChange = false;
            eventsRegistered = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onPartCouple.Add(OnPartCouple);
                GameEvents.onVesselWasModified.Add(OnVesselWasModified);
                GameEvents.onCrewOnEva.Add(OnCrewOnEva);
                GameEvents.onCrewBoardVessel.Add(OnCrewBoardVessel);
                eventsRegistered = true;
            }
        }

        protected override void OnUnregister()
        {
            if (eventsRegistered)
            {
                GameEvents.onPartCouple.Remove(OnPartCouple);
                GameEvents.onVesselWasModified.Remove(OnVesselWasModified);
                GameEvents.onCrewOnEva.Remove(OnCrewOnEva);
                GameEvents.onCrewBoardVessel.Remove(OnCrewBoardVessel);
                eventsRegistered = false;
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (Time.realtimeSinceStartup < nextCheckTime)
                return;
            nextCheckTime = Time.realtimeSinceStartup + 0.25f;

            EnsureStationIdsCaptured();
            EvaluateStationCrewState();
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref vesselId, string.Empty, vesselId, "vesselid");
            Tools.ContractLoadCheck(node, ref vesselName, "Target Station", vesselName, "vesselname");
            Tools.ContractLoadCheck(node, ref requiredCrewCount, 1, requiredCrewCount, "requiredcrew");
            Tools.ContractLoadCheck(node, ref isRotation, false, isRotation, "isrotation");
            Tools.ContractLoadCheck(node, ref dockedWithNewShip, false, dockedWithNewShip, "dockednewship");

            uint loadedAnchor = 0;
            uint loadedRoot = 0;
            if (node.HasValue("anchorflightid"))
                uint.TryParse(node.GetValue("anchorflightid"), out loadedAnchor);
            if (node.HasValue("rootflightid"))
                uint.TryParse(node.GetValue("rootflightid"), out loadedRoot);
            stationAnchorFlightId = loadedAnchor;
            stationRootFlightId = loadedRoot;

            outgoingCrewNames = CrewTransferVesselHelper.LoadStringList(node, "outgoingcrew");
            deliveredCrewNames = CrewTransferVesselHelper.LoadStringList(node, "deliveredcrew");
            freshEvaCrewNames = CrewTransferVesselHelper.LoadStringList(node, "freshevacrew");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("vesselid", vesselId ?? string.Empty);
            node.AddValue("vesselname", vesselName ?? "Target Station");
            node.AddValue("anchorflightid", stationAnchorFlightId);
            node.AddValue("rootflightid", stationRootFlightId);
            node.AddValue("requiredcrew", requiredCrewCount);
            node.AddValue("isrotation", isRotation);
            node.AddValue("dockednewship", dockedWithNewShip);
            CrewTransferVesselHelper.SaveStringList(node, "outgoingcrew", outgoingCrewNames);
            CrewTransferVesselHelper.SaveStringList(node, "deliveredcrew", deliveredCrewNames);
            CrewTransferVesselHelper.SaveStringList(node, "freshevacrew", freshEvaCrewNames);
        }

        private void EnsureStationIdsCaptured()
        {
            if (stationAnchorFlightId != 0 && stationRootFlightId != 0)
                return;

            Vessel station = CrewTransferVesselHelper.FindStationVessel(stationAnchorFlightId, stationRootFlightId, vesselId, vesselName);
            if (station == null)
                return;

            CrewTransferVesselHelper.CaptureStationAnchorAndRoot(station, out uint anchorId, out uint rootId);
            if (stationAnchorFlightId == 0)
                stationAnchorFlightId = anchorId;
            if (stationRootFlightId == 0)
                stationRootFlightId = rootId;
        }

        private void OnVesselWasModified(Vessel v)
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            EvaluateStationCrewState();
        }

        // Track fresh crew who go on EVA from a newly launched ship so boarding the station via EVA
        // before docking (e.g. to attach a docking port) still counts once the ship docks.
        private void OnCrewOnEva(GameEvents.FromToAction<Part, Part> action)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || !HighLogic.LoadedSceneIsFlight)
                return;
            if (action.from?.vessel == null || action.to?.vessel == null)
                return;
            if (action.from.vessel.launchTime <= Root.DateAccepted)
                return;
            if (CrewTransferVesselHelper.IsTargetStation(action.from.vessel, stationAnchorFlightId, stationRootFlightId, vesselId, vesselName))
                return;

            List<string> evaCrew = CrewTransferVesselHelper.GetNonTouristCrewNames(action.to.vessel);
            for (int i = 0; i < evaCrew.Count; i++)
            {
                string kerbalName = evaCrew[i];
                if (!outgoingCrewNames.Contains(kerbalName) && !freshEvaCrewNames.Contains(kerbalName))
                    freshEvaCrewNames.Add(kerbalName);
            }
        }

        private void OnCrewBoardVessel(GameEvents.FromToAction<Part, Part> action)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || !HighLogic.LoadedSceneIsFlight)
                return;
            if (action.from?.vessel == null || action.to?.vessel == null)
                return;
            if (!CrewTransferVesselHelper.IsTargetStation(action.to.vessel, stationAnchorFlightId, stationRootFlightId, vesselId, vesselName))
                return;

            List<string> boardingCrew = CrewTransferVesselHelper.GetNonTouristCrewNames(action.from.vessel);
            bool added = false;
            for (int i = 0; i < boardingCrew.Count; i++)
            {
                string kerbalName = boardingCrew[i];
                if (freshEvaCrewNames.Contains(kerbalName) && !outgoingCrewNames.Contains(kerbalName))
                {
                    if (!deliveredCrewNames.Contains(kerbalName))
                    {
                        deliveredCrewNames.Add(kerbalName);
                        added = true;
                    }
                }
            }

            if (added && dockedWithNewShip)
                EvaluateStationCrewState();
        }

        private void OnPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || !HighLogic.LoadedSceneIsFlight)
                return;
            if (action.from?.vessel == null || action.to?.vessel == null)
                return;

            Vessel fromV = action.from.vessel;
            Vessel toV = action.to.vessel;

            Vessel stationVessel = null;
            Vessel arrivingVessel = null;

            if (CrewTransferVesselHelper.IsTargetStation(fromV, stationAnchorFlightId, stationRootFlightId, vesselId, vesselName))
            {
                stationVessel = fromV;
                arrivingVessel = toV;
            }
            else if (CrewTransferVesselHelper.IsTargetStation(toV, stationAnchorFlightId, stationRootFlightId, vesselId, vesselName))
            {
                stationVessel = toV;
                arrivingVessel = fromV;
            }

            if (stationVessel == null || arrivingVessel == null)
                return;

            if (stationAnchorFlightId == 0 || stationRootFlightId == 0)
            {
                CrewTransferVesselHelper.CaptureStationAnchorAndRoot(stationVessel, out uint anchorId, out uint rootId);
                if (stationAnchorFlightId == 0)
                    stationAnchorFlightId = anchorId;
                if (stationRootFlightId == 0)
                    stationRootFlightId = rootId;
            }

            if (arrivingVessel.launchTime <= Root.DateAccepted)
            {
                ScreenMessages.PostScreenMessage(
                    "Crew transfer craft must be a new vessel launched after accepting this contract.",
                    5f,
                    ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            List<string> arrivingCrew = CrewTransferVesselHelper.GetNonTouristCrewNames(arrivingVessel);
            HashSet<string> outgoingSet = new HashSet<string>(outgoingCrewNames, StringComparer.Ordinal);

            int newlyRecorded = 0;
            for (int i = 0; i < arrivingCrew.Count; i++)
            {
                string kerbalName = arrivingCrew[i];
                if (outgoingSet.Contains(kerbalName))
                    continue;
                if (!deliveredCrewNames.Contains(kerbalName))
                {
                    deliveredCrewNames.Add(kerbalName);
                    newlyRecorded++;
                }
            }

            if (deliveredCrewNames.Count >= requiredCrewCount)
            {
                dockedWithNewShip = true;
                string safeVessel = string.IsNullOrEmpty(vesselName) ? "Target Station" : vesselName;
                string msg = isRotation
                    ? string.Format("Relief crew docked at {0}. Keep {1} relief crew aboard and return the outgoing crew to Kerbin!", safeVessel, requiredCrewCount)
                    : string.Format("Delivered {0} fresh crew to {1}!", requiredCrewCount, safeVessel);
                ScreenMessages.PostScreenMessage(msg, 5f, ScreenMessageStyle.UPPER_CENTER);
            }
            else if (newlyRecorded > 0)
            {
                ScreenMessages.PostScreenMessage(
                    string.Format("Arrived with {0}/{1} required fresh crew for {2}.", deliveredCrewNames.Count, requiredCrewCount, vesselName),
                    4.5f,
                    ScreenMessageStyle.UPPER_CENTER);
            }
            else
            {
                ScreenMessages.PostScreenMessage(
                    string.Format("Arriving ship carried no fresh crew for {0}.", vesselName),
                    4.5f,
                    ScreenMessageStyle.UPPER_CENTER);
            }
        }

        private void EvaluateStationCrewState()
        {
            if (!dockedWithNewShip)
            {
                presentCount = 0;
                if (State == ParameterState.Complete)
                    base.SetIncomplete();
                return;
            }

            Vessel station = CrewTransferVesselHelper.FindStationVessel(stationAnchorFlightId, stationRootFlightId, vesselId, vesselName);
            List<string> stationCrew = CrewTransferVesselHelper.GetNonTouristCrewNames(station);
            presentCount = CrewTransferVesselHelper.CountIntersection(deliveredCrewNames, stationCrew);

            bool satisfied = presentCount >= requiredCrewCount;
            if (satisfied)
            {
                if (State != ParameterState.Complete)
                    base.SetComplete();
            }
            else if (State == ParameterState.Complete)
            {
                base.SetIncomplete();
            }
        }
    }

    /// <summary>
    /// Verifies that the requested number of original station crew return safely to Kerbin
    /// (on either the newly launched ship or a previously docked return craft) while the relief crew
    /// remain aboard the station.
    /// </summary>
    public class CrewRotationReturnParameter : ContractParameter
    {
        private string vesselId = string.Empty;
        private string vesselName = "Target Station";
        private uint stationAnchorFlightId;
        private uint stationRootFlightId;
        private int requiredReturnCount = 1;
        private bool eventsRegistered;
        private float nextCheckTime;

        private List<string> outgoingCrewNames = new List<string>();
        private List<string> returnedCrewNames = new List<string>();

        public CrewRotationReturnParameter()
        {
        }

        public CrewRotationReturnParameter(string targetVesselId, string targetVesselName, int returnCount)
        {
            vesselId = targetVesselId ?? string.Empty;
            vesselName = string.IsNullOrEmpty(targetVesselName) ? "Target Station" : targetVesselName;
            requiredReturnCount = Math.Max(0, returnCount);
        }

        internal void InitializeStationSnapshot(uint anchorId, uint rootId, List<string> initialOutgoingCrew, int returnCount)
        {
            if (anchorId != 0)
                stationAnchorFlightId = anchorId;
            if (rootId != 0)
                stationRootFlightId = rootId;

            requiredReturnCount = Math.Max(0, returnCount);
            outgoingCrewNames.Clear();
            if (initialOutgoingCrew != null)
            {
                for (int i = 0; i < initialOutgoingCrew.Count; i++)
                {
                    if (!string.IsNullOrEmpty(initialOutgoingCrew[i]) && !outgoingCrewNames.Contains(initialOutgoingCrew[i]))
                        outgoingCrewNames.Add(initialOutgoingCrew[i]);
                }
            }
        }

        protected override string GetHashString()
        {
            string seed = Root != null ? Root.MissionSeed.ToString() : "0";
            return "RotationOutgoingReturn_" + vesselName + "_" + seed;
        }

        protected override string GetTitle()
        {
            return string.Format("Return {0} original station crew safely to Kerbin ({1}/{0})", requiredReturnCount, returnedCrewNames.Count);
        }

        protected override string GetNotes()
        {
            return "Transfer the outgoing crew into your new ship or a docked return capsule, undock, and land or splash down safely on Kerbin.";
        }

        protected override void OnRegister()
        {
            disableOnStateChange = false;
            eventsRegistered = false;
            if (Root != null && Root.ContractState == Contract.State.Active)
            {
                GameEvents.onVesselRecovered.Add(OnVesselRecovered);
                eventsRegistered = true;
            }
        }

        protected override void OnUnregister()
        {
            if (eventsRegistered)
            {
                GameEvents.onVesselRecovered.Remove(OnVesselRecovered);
                eventsRegistered = false;
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (Time.realtimeSinceStartup < nextCheckTime)
                return;
            nextCheckTime = Time.realtimeSinceStartup + 0.25f;

            CrewStationDeliveryParameter deliveryParam = FindSiblingDeliveryParameter();
            SyncStationIdsFromDelivery(deliveryParam);

            if (deliveryParam == null || !deliveryParam.IsDockedWithNewShip)
            {
                if (State == ParameterState.Complete)
                    base.SetIncomplete();
                return;
            }

            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.Vessels != null && Planetarium.fetch != null && Planetarium.fetch.Home != null)
            {
                CelestialBody home = Planetarium.fetch.Home;
                for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
                {
                    Vessel v = FlightGlobals.Vessels[i];
                    if (v == null || v.mainBody != home)
                        continue;

                    bool safelyDown = (v.situation == Vessel.Situations.LANDED || v.situation == Vessel.Situations.SPLASHED)
                        && v.situation != Vessel.Situations.PRELAUNCH;
                    if (!safelyDown)
                        continue;

                    if (CrewTransferVesselHelper.IsTargetStation(v, stationAnchorFlightId, stationRootFlightId, vesselId, vesselName))
                        continue;

                    RecordReturnedCrew(CrewTransferVesselHelper.GetNonTouristCrewNames(v));
                }
            }

            bool satisfied = returnedCrewNames.Count >= requiredReturnCount
                && deliveryParam.State == ParameterState.Complete;

            if (satisfied)
            {
                if (State != ParameterState.Complete)
                    base.SetComplete();
            }
            else if (State == ParameterState.Complete)
            {
                base.SetIncomplete();
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref vesselId, string.Empty, vesselId, "vesselid");
            Tools.ContractLoadCheck(node, ref vesselName, "Target Station", vesselName, "vesselname");
            Tools.ContractLoadCheck(node, ref requiredReturnCount, 1, requiredReturnCount, "requiredreturn");

            uint loadedAnchor = 0;
            uint loadedRoot = 0;
            if (node.HasValue("anchorflightid"))
                uint.TryParse(node.GetValue("anchorflightid"), out loadedAnchor);
            if (node.HasValue("rootflightid"))
                uint.TryParse(node.GetValue("rootflightid"), out loadedRoot);
            stationAnchorFlightId = loadedAnchor;
            stationRootFlightId = loadedRoot;

            outgoingCrewNames = CrewTransferVesselHelper.LoadStringList(node, "outgoingcrew");
            returnedCrewNames = CrewTransferVesselHelper.LoadStringList(node, "returnedcrew");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("vesselid", vesselId ?? string.Empty);
            node.AddValue("vesselname", vesselName ?? "Target Station");
            node.AddValue("anchorflightid", stationAnchorFlightId);
            node.AddValue("rootflightid", stationRootFlightId);
            node.AddValue("requiredreturn", requiredReturnCount);
            CrewTransferVesselHelper.SaveStringList(node, "outgoingcrew", outgoingCrewNames);
            CrewTransferVesselHelper.SaveStringList(node, "returnedcrew", returnedCrewNames);
        }

        private void OnVesselRecovered(ProtoVessel pv, bool quick)
        {
            if (pv == null || Root == null || Root.ContractState != Contract.State.Active)
                return;
            if (pv.situation == Vessel.Situations.PRELAUNCH)
                return;

            CrewStationDeliveryParameter deliveryParam = FindSiblingDeliveryParameter();
            SyncStationIdsFromDelivery(deliveryParam);

            if (deliveryParam == null || !deliveryParam.IsDockedWithNewShip)
                return;

            if (stationAnchorFlightId != 0 && CrewTransferVesselHelper.ProtoVesselContainsFlightId(pv, stationAnchorFlightId))
                return;
            if (stationRootFlightId != 0 && CrewTransferVesselHelper.ProtoVesselContainsFlightId(pv, stationRootFlightId))
                return;

            RecordReturnedCrew(CrewTransferVesselHelper.GetNonTouristCrewNames(pv));
        }

        private void RecordReturnedCrew(List<string> candidateNames)
        {
            if (candidateNames == null || candidateNames.Count == 0 || outgoingCrewNames.Count == 0)
                return;

            HashSet<string> outgoingSet = new HashSet<string>(outgoingCrewNames, StringComparer.Ordinal);
            for (int i = 0; i < candidateNames.Count; i++)
            {
                string kerbalName = candidateNames[i];
                if (outgoingSet.Contains(kerbalName) && !returnedCrewNames.Contains(kerbalName))
                    returnedCrewNames.Add(kerbalName);
            }
        }

        private CrewStationDeliveryParameter FindSiblingDeliveryParameter()
        {
            if (Root == null)
                return null;

            foreach (ContractParameter param in Root.AllParameters)
            {
                if (param is CrewStationDeliveryParameter delivery)
                    return delivery;
            }
            return null;
        }

        private void SyncStationIdsFromDelivery(CrewStationDeliveryParameter deliveryParam)
        {
            if (deliveryParam == null)
                return;
            if (stationAnchorFlightId == 0 && deliveryParam.StationAnchorFlightId != 0)
                stationAnchorFlightId = deliveryParam.StationAnchorFlightId;
            if (stationRootFlightId == 0 && deliveryParam.StationRootFlightId != 0)
                stationRootFlightId = deliveryParam.StationRootFlightId;
        }
    }
}
