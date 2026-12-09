#if MC3_DEV
// MC3-DEV: Developer-only Flight quick-test helpers (station spawner & timer fast-forward).
// Compiled ONLY when MC3_DEV is defined (Debug configuration); omitted from Release builds.
using System;
using System.Collections.Generic;
using System.Reflection;
using Contracts;
using MCE_KacWrapper;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC.PopUpGUI
{
    /// <summary>
    /// Modular Flight QA helpers used by <see cref="MC3DevTestWindow"/> to spawn a
    /// dockable 100 km LKO test station and fast-forward active MC3 contract timers.
    /// </summary>
    internal static class MC3DevFlightHelpers
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        // =========================================================================
        // 1. Spawn Test Station (100 km LKO, 2 Crew)
        // =========================================================================

        /// <summary>
        /// Spawns a crewed <see cref="VesselType.Station"/> in a 100 km circular Kerbin orbit
        /// with 2 active Kerbals, probe control, continuous power, and both standard
        /// (<c>dockingPort2</c>) and Jr. (<c>dockingPort3</c>) docking ports.
        /// </summary>
        internal static void SpawnTestStationLKO(out string status)
        {
            try
            {
                CelestialBody kerbin = FlightGlobals.GetHomeBody();
                if (kerbin == null || HighLogic.CurrentGame == null)
                {
                    status = "Home body or active game unavailable.";
                    return;
                }

                // Resolve stock parts with safe fallbacks so missing/modded parts fail gracefully.
                string labName = ResolvePartName("Large_Crewed_Lab", "mk1-3pod");
                string probeName = ResolvePartName("probeStackLarge", "probeCoreOcto2_v2", "probeCoreOcto_v2", "probeCoreOcto");
                string powerName = ResolvePartName("rtg", "batteryBankLarge", "solarPanels5");
                string stdPortName = ResolvePartName("dockingPort2");
                string jrPortName = ResolvePartName("dockingPort3");

                if (labName == null || probeName == null || stdPortName == null || jrPortName == null)
                {
                    status = "Required stock station parts not found in PartLoader.";
                    return;
                }

                // Place the station in a 100 km equatorial circular Kerbin orbit, ~2 km ahead
                // if the active vessel is already orbiting Kerbin so docking tests start fast.
                double sma = kerbin.Radius + 100000.0;
                double meanAnomaly = UnityEngine.Random.Range(0f, 6.28f);
                Vessel active = FlightGlobals.ActiveVessel;
                if (active != null && active.orbit != null && active.mainBody == kerbin &&
                    active.situation == Vessel.Situations.ORBITING)
                {
                    meanAnomaly = active.orbit.meanAnomalyAtEpoch + 0.003;
                }

                Orbit orb = new Orbit(0.0, 0.0, sma, 0.0, 0.0, meanAnomaly, Planetarium.GetUniversalTime(), kerbin);

                // Recruit 2 fresh Kerbal crew members and mark them Assigned to the station.
                KerbalRoster roster = HighLogic.CurrentGame.CrewRoster;
                ProtoCrewMember crew1 = roster.GetNewKerbal(ProtoCrewMember.KerbalType.Crew);
                ProtoCrewMember crew2 = roster.GetNewKerbal(ProtoCrewMember.KerbalType.Crew);
                crew1.rosterStatus = ProtoCrewMember.RosterStatus.Assigned;
                crew2.rosterStatus = ProtoCrewMember.RosterStatus.Assigned;

                // Part 0 (Root): Crewed lab/pod at local origin.
                ConfigNode labNode = ProtoVessel.CreatePartNode(labName, 0, new[] { crew1, crew2 });
                SetPartTransform(labNode, Vector3.zero, Quaternion.identity, 0);

                // Part 1: Probe core stacked on top (+Y) of the lab.
                float labTopY = GetAttachNodeY(labName, "top", 1.83f);
                float probeBottomY = GetAttachNodeY(probeName, "bottom", -0.19f);
                float probeTopY = GetAttachNodeY(probeName, "top", 0.19f);
                float probeY = labTopY - probeBottomY;

                ConfigNode probeNode = ProtoVessel.CreatePartNode(probeName, 0);
                SetPartTransform(probeNode, new Vector3(0f, probeY, 0f), Quaternion.identity, 0);
                LinkStackNodes(labNode, 0, "top", probeNode, 1, "bottom");

                // Part 2: Standard Clamp-O-Tron (dockingPort2) stacked on top (+Y) of the probe core.
                float stdBottomY = GetAttachNodeY(stdPortName, "bottom", 0.0f);
                float stdY = probeY + probeTopY - stdBottomY;

                ConfigNode stdPortNode = ProtoVessel.CreatePartNode(stdPortName, 0);
                SetPartTransform(stdPortNode, new Vector3(0f, stdY, 0f), Quaternion.identity, 1);
                LinkStackNodes(probeNode, 1, "top", stdPortNode, 2, "bottom");

                // Part 3: Clamp-O-Tron Jr. (dockingPort3) stacked on bottom (-Y) of the lab, rotated 180 deg so its docking face points outward.
                float labBottomY = GetAttachNodeY(labName, "bottom", -1.83f);
                float jrBottomY = GetAttachNodeY(jrPortName, "bottom", 0.0f);
                float jrY = labBottomY + jrBottomY;
                Quaternion flip180X = new Quaternion(1f, 0f, 0f, 0f);

                ConfigNode jrPortNode = ProtoVessel.CreatePartNode(jrPortName, 0);
                SetPartTransform(jrPortNode, new Vector3(0f, jrY, 0f), flip180X, 0);
                LinkStackNodes(labNode, 0, "bottom", jrPortNode, 3, "bottom");

                var partNodes = new List<ConfigNode> { labNode, probeNode, stdPortNode, jrPortNode };

                // Part 4 (optional): Continuous power source surface-attached to the side of the lab.
                if (powerName != null)
                {
                    ConfigNode powerNode = ProtoVessel.CreatePartNode(powerName, 0);
                    SetPartTransform(powerNode, new Vector3(1.25f, 0f, 0f), Quaternion.identity, 0);
                    powerNode.AddValue("srfN", "srfAttach, 0");
                    partNodes.Add(powerNode);
                }

                string stationName = "MC3 Test Station " + UnityEngine.Random.Range(10, 99);
                ConfigNode vesselNode = ProtoVessel.CreateVesselNode(
                    stationName,
                    VesselType.Station,
                    orb,
                    0,
                    partNodes.ToArray());

                HighLogic.CurrentGame.AddVessel(vesselNode);
                status = string.Format("Spawned {0} (100 km LKO, 2 crew, std+Jr ports).", stationName);
            }
            catch (Exception ex)
            {
                status = "Station spawn error: " + ex.Message;
            }
        }

        private static string ResolvePartName(params string[] candidates)
        {
            foreach (string name in candidates)
            {
                if (PartLoader.getPartInfoByName(name) != null)
                    return name;
            }
            return null;
        }

        private static float GetAttachNodeY(string partName, string nodeId, float fallbackY)
        {
            AvailablePart info = PartLoader.getPartInfoByName(partName);
            if (info == null || info.partPrefab == null)
                return fallbackY;

            AttachNode node = info.partPrefab.FindAttachNode(nodeId);
            return node != null ? node.position.y : fallbackY;
        }

        private static void SetPartTransform(ConfigNode partNode, Vector3 pos, Quaternion rot, int parentIdx)
        {
            partNode.SetValue("position", KSPUtil.WriteVector(pos), true);
            partNode.SetValue("rotation", KSPUtil.WriteQuaternion(rot), true);
            partNode.SetValue("parent", parentIdx.ToString(), true);
        }

        private static void LinkStackNodes(ConfigNode parentNode, int parentIdx, string parentAttachId, ConfigNode childNode, int childIdx, string childAttachId)
        {
            parentNode.AddValue("attN", parentAttachId + ", " + childIdx);
            childNode.AddValue("attN", childAttachId + ", " + parentIdx);
        }

        // =========================================================================
        // 2. Fast-Forward Active Timers (-10m / -1d)
        // =========================================================================

        /// <summary>
        /// Returns the current day length in seconds (6h Kerbin day or 24h Earth day).
        /// </summary>
        internal static double GetDaySeconds()
        {
            return KSPUtil.dateTimeFormatter != null ? KSPUtil.dateTimeFormatter.Day : 21600.0;
        }

        /// <summary>
        /// Subtracts <paramref name="deltaSeconds"/> from all currently running MC3 contract
        /// countdown timers so multi-day holds can be verified without high timewarp.
        /// </summary>
        internal static void FastForwardActiveTimers(double deltaSeconds, out string status)
        {
            if (ContractSystem.Instance == null)
            {
                status = "ContractSystem not active.";
                return;
            }

            int adjusted = 0;
            foreach (Contract contract in ContractSystem.Instance.Contracts)
            {
                if (contract == null || contract.ContractState != Contract.State.Active)
                    continue;

                foreach (ContractParameter param in contract.AllParameters)
                {
                    if (param == null || param.State != ParameterState.Incomplete)
                        continue;

                    if (TryAdvanceParameterTimer(param, deltaSeconds))
                    {
                        adjusted++;
                        GameEvents.Contract.onParameterChange.Fire(contract, param);
                    }
                }
            }

            status = adjusted > 0
                ? string.Format("Fast-forwarded {0} active timer(s) by {1}.", adjusted, KSPUtil.PrintTimeCompact(deltaSeconds, false))
                : "No active running MC3 timers found.";
        }

        private static bool TryAdvanceParameterTimer(ContractParameter param, double deltaSeconds)
        {
            // Standard MC3 countdown parameters (TimeCountdownOrbits, TimeCountdownLanding,
            // TimeCountdownDocking, OrbialResearchPartCheck, LanderResearchPartCheck).
            if (param is TimeCountdownOrbits ||
                param is TimeCountdownLanding ||
                param is TimeCountdownDocking ||
                param is OrbialResearchPartCheck ||
                param is LanderResearchPartCheck)
            {
                return AdvanceStandardCountdown(param, deltaSeconds);
            }

            // Constellation 15-minute stabilization lock timer.
            if (param is PhaseAngleParameter)
                return AdvancePhaseHold(param, deltaSeconds);

            return false;
        }

        private static bool AdvanceStandardCountdown(ContractParameter param, double deltaSeconds)
        {
            Type type = param.GetType();
            FieldInfo setTimeField = type.GetField("setTime", PrivateInstance);
            FieldInfo savedTimeField = type.GetField("savedTime", PrivateInstance);
            FieldInfo diffField = type.GetField("diff", PrivateInstance);
            FieldInfo kacField = type.GetField("kacCheck", PrivateInstance);

            if (setTimeField == null || savedTimeField == null || diffField == null)
                return false;

            bool setTime = (bool)setTimeField.GetValue(param);
            double savedTime = (double)savedTimeField.GetValue(param);
            bool kacCheck = kacField != null && (bool)kacField.GetValue(param);

            // In KAC mode, diff stores target completion UT (UT + missionTime).
            if (KACWrapper.APIReady && kacCheck)
            {
                double targetUt = (double)diffField.GetValue(param);
                diffField.SetValue(param, targetUt - deltaSeconds);
                return true;
            }

            // In Stock Alarm / native mode, timer is active once setTime == false and savedTime > 0.
            if (setTime || savedTime <= 0.0)
                return false;

            double currentDiff = (double)diffField.GetValue(param);
            savedTimeField.SetValue(param, savedTime - deltaSeconds);
            diffField.SetValue(param, currentDiff + deltaSeconds);
            return true;
        }

        private static bool AdvancePhaseHold(ContractParameter param, double deltaSeconds)
        {
            Type type = param.GetType();
            FieldInfo lockedField = type.GetField("isLockedInWedge", PrivateInstance);
            FieldInfo elapsedField = type.GetField("holdElapsedSec", PrivateInstance);
            if (lockedField == null || elapsedField == null)
                return false;

            if (!(bool)lockedField.GetValue(param))
                return false;

            double elapsed = (double)elapsedField.GetValue(param);
            elapsedField.SetValue(param, elapsed + deltaSeconds);
            return true;
        }

        // =========================================================================
        // 3. Minmus M700 Polar Scanner & Instant Scan Helpers
        // =========================================================================

        /// <summary>
        /// Spawns a complete 1.25m M700 Survey Scanner probe in a 25 km circular
        /// polar orbit (89 deg) around Minmus with power, reaction wheel, comm dish,
        /// and fuel/engine for immediate orbital survey testing.
        /// </summary>
        internal static void SpawnMinmusM700Scanner(out string status)
        {
            try
            {
                if (HighLogic.CurrentGame == null)
                {
                    status = "Active game unavailable.";
                    return;
                }

                CelestialBody minmus = FindMinmusBody();
                if (minmus == null)
                {
                    status = "Minmus body not found in FlightGlobals.Bodies.";
                    return;
                }

                string coreName = ResolvePartName("probeCoreHex_v2", "probeCoreOcto2_v2", "probeCoreHex", "probeCoreOcto2");
                string sasName = ResolvePartName("advSasModule", "sasModule");
                string batName = ResolvePartName("batteryBankMini", "batteryBank");
                string scannerName = ResolvePartName("SurveyScanner");
                string tankName = ResolvePartName("fuelTankSmallFlat");
                string engineName = ResolvePartName("liquidEngine3_v2", "liquidEngine3");
                string solarName = ResolvePartName("solarPanels4", "solarPanels3", "solarPanels5");
                string dishName = ResolvePartName("mediumDishAntenna", "longAntenna");

                if (coreName == null || sasName == null || batName == null || scannerName == null || tankName == null || engineName == null)
                {
                    status = "Required stock scanner parts not found in PartLoader.";
                    return;
                }

                // Part 0 (Root, Y = 0): Probe Core
                ConfigNode coreNode = ProtoVessel.CreatePartNode(coreName, 0);
                SetPartTransform(coreNode, Vector3.zero, Quaternion.identity, 0);
                float coreTopY = GetAttachNodeY(coreName, "top", 0.19f);
                float coreBotY = GetAttachNodeY(coreName, "bottom", -0.19f);

                // Part 1 (+Y on Part 0): Inline Reaction Wheel
                float sasBotY = GetAttachNodeY(sasName, "bottom", -0.20f);
                float sasTopY = GetAttachNodeY(sasName, "top", 0.20f);
                float sasY = coreTopY - sasBotY;
                ConfigNode sasNode = ProtoVessel.CreatePartNode(sasName, 0);
                SetPartTransform(sasNode, new Vector3(0f, sasY, 0f), Quaternion.identity, 0);
                LinkStackNodes(coreNode, 0, "top", sasNode, 1, "bottom");

                // Part 2 (+Y on Part 1): Z-200 1.25m Battery
                float batBotY = GetAttachNodeY(batName, "bottom", -0.10f);
                float batTopY = GetAttachNodeY(batName, "top", 0.10f);
                float batY = sasY + sasTopY - batBotY;
                ConfigNode batNode = ProtoVessel.CreatePartNode(batName, 0);
                SetPartTransform(batNode, new Vector3(0f, batY, 0f), Quaternion.identity, 1);
                LinkStackNodes(sasNode, 1, "top", batNode, 2, "bottom");

                // Part 3 (+Y on Part 2): M700 Survey Scanner
                float scanBotY = GetAttachNodeY(scannerName, "bottom", -0.50f);
                float scanY = batY + batTopY - scanBotY;
                ConfigNode scanNode = ProtoVessel.CreatePartNode(scannerName, 0);
                SetPartTransform(scanNode, new Vector3(0f, scanY, 0f), Quaternion.identity, 2);
                LinkStackNodes(batNode, 2, "top", scanNode, 3, "bottom");

                // Part 4 (-Y on Part 0): FL-T200 1.25m Fuel Tank
                float tankTopY = GetAttachNodeY(tankName, "top", 0.45f);
                float tankBotY = GetAttachNodeY(tankName, "bottom", -0.45f);
                float tankY = coreBotY - tankTopY;
                ConfigNode tankNode = ProtoVessel.CreatePartNode(tankName, 0);
                SetPartTransform(tankNode, new Vector3(0f, tankY, 0f), Quaternion.identity, 0);
                LinkStackNodes(coreNode, 0, "bottom", tankNode, 4, "top");

                // Part 5 (-Y on Part 4): LV-909 Terrier Engine
                float engTopY = GetAttachNodeY(engineName, "top", 0.25f);
                float engY = tankY + tankBotY - engTopY;
                ConfigNode engNode = ProtoVessel.CreatePartNode(engineName, 0);
                SetPartTransform(engNode, new Vector3(0f, engY, 0f), Quaternion.identity, 4);
                LinkStackNodes(tankNode, 4, "bottom", engNode, 5, "top");

                var partNodes = new List<ConfigNode> { coreNode, sasNode, batNode, scanNode, tankNode, engNode };

                // Parts 6 & 7 (Radial on FL-T200 tank): 2x Solar Panels at X = +/-0.625
                if (solarName != null)
                {
                    partNodes.Add(CreateRadialPart(solarName, new Vector3(0.625f, tankY, 0f), Vector3.left, 4));
                    partNodes.Add(CreateRadialPart(solarName, new Vector3(-0.625f, tankY, 0f), Vector3.right, 4));
                }

                // Part 8 (Radial on FL-T200 tank): 1x Communotron DTS-M1 Dish at Z = +0.625
                if (dishName != null)
                {
                    partNodes.Add(CreateRadialPart(dishName, new Vector3(0f, tankY, 0.625f), Vector3.back, 4));
                }

                double sma = minmus.Radius + 25000.0;
                Orbit orb = new Orbit(89.0, 0.0, sma, 0.0, 0.0, 0.0, Planetarium.GetUniversalTime(), minmus);

                string vesselName = "MC3 M700 Minmus Scanner " + UnityEngine.Random.Range(10, 99);
                ConfigNode vesselNode = ProtoVessel.CreateVesselNode(
                    vesselName,
                    VesselType.Probe,
                    orb,
                    0,
                    partNodes.ToArray());

                HighLogic.CurrentGame.AddVessel(vesselNode);
                status = string.Format("Spawned {0} in 25 km polar Minmus orbit (89°).", vesselName);
            }
            catch (Exception ex)
            {
                status = "Minmus scanner spawn error: " + ex.Message;
            }
        }

        /// <summary>
        /// Unlocks Minmus's orbital resource scan immediately via KSP's ResourceMap.
        /// </summary>
        internal static void InstantScanMinmus(out string status)
        {
            if (ResourceMap.Instance == null)
            {
                status = "ResourceMap is not active.";
                return;
            }

            CelestialBody minmus = FindMinmusBody();
            if (minmus == null)
            {
                status = "Minmus body not found in FlightGlobals.Bodies.";
                return;
            }

            bool alreadyScanned = ResourceMap.Instance.IsPlanetScanned(minmus.flightGlobalsIndex);
            ResourceMap.Instance.UnlockPlanet(minmus.flightGlobalsIndex);
            status = alreadyScanned
                ? "Minmus orbital resource scan is already unlocked."
                : "Unlocked Minmus orbital resource scan (ready for Map overlay).";
        }

        private static CelestialBody FindMinmusBody()
        {
            if (FlightGlobals.Bodies == null)
                return null;

            for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
            {
                CelestialBody b = FlightGlobals.Bodies[i];
                if (b != null && string.Equals(b.bodyName, "Minmus", StringComparison.OrdinalIgnoreCase))
                    return b;
            }
            return null;
        }

        private static ConfigNode CreateRadialPart(string partName, Vector3 surfacePos, Vector3 inwardNormal, int parentIdx)
        {
            ConfigNode node = ProtoVessel.CreatePartNode(partName, 0);
            Quaternion rot = Quaternion.identity;
            Vector3 finalPos = surfacePos;

            AvailablePart info = PartLoader.getPartInfoByName(partName);
            if (info != null && info.partPrefab != null && info.partPrefab.srfAttachNode != null)
            {
                AttachNode srf = info.partPrefab.srfAttachNode;
                Vector3 nodeDir = srf.orientation.sqrMagnitude > 0.0001f ? srf.orientation.normalized : Vector3.down;
                rot = Quaternion.FromToRotation(nodeDir, inwardNormal.normalized);
                finalPos = surfacePos - (rot * srf.position);
            }

            SetPartTransform(node, finalPos, rot, parentIdx);
            node.AddValue("srfN", "srfAttach, " + parentIdx);
            return node;
        }

        // =========================================================================
        // 4. Ground-Warp Ease-to-Surface (PQS Surface Height + Bounds Offset)
        // =========================================================================

        /// <summary>
        /// Places a vessel gently onto terrain at (<paramref name="latDeg"/>, <paramref name="lonDeg"/>)
        /// using <see cref="PQS.GetSurfaceHeight"/> plus measured vessel collider bounds so it settles
        /// without bouncing or clipping underground.
        /// </summary>
        internal static void EaseVesselToSurface(
            Vessel vessel,
            CelestialBody body,
            double latDeg,
            double lonDeg,
            double distanceSouthMeters,
            double extraClearanceMeters,
            out string status)
        {
            if (vessel == null || body == null)
            {
                status = "Active vessel or target body unavailable.";
                return;
            }

            if (vessel.mainBody != body)
            {
                status = "Vessel is not at " + body.bodyName + ". Jump to Orbit for that body first.";
                return;
            }

            try
            {
                if (distanceSouthMeters > 0.0 && body.Radius > 0.0)
                {
                    double dLat = distanceSouthMeters / (body.Radius * Math.PI / 180.0);
                    latDeg -= dLat;
                }
                latDeg = Math.Max(-85.0, Math.Min(85.0, latDeg));

                double surfaceAlt = ResolveSurfaceAltitude(body, latDeg, lonDeg);
                double bottomOffset = MeasureVesselBottomOffset(vessel);
                double cushion = Math.Max(0.15, Math.Min(10.0, extraClearanceMeters));
                double targetAlt = surfaceAlt + bottomOffset + cushion;

                Vector3d worldPos = body.GetWorldSurfacePosition(latDeg, lonDeg, targetAlt);
                Vector3d surfaceUp = body.GetSurfaceNVector(latDeg, lonDeg).normalized;

                vessel.IgnoreGForces(15);
                vessel.SetPosition(worldPos, true);
                vessel.SetRotation(Quaternion.FromToRotation(Vector3.up, (Vector3)surfaceUp));
                vessel.SetWorldVelocity(body.getRFrmVel(worldPos));
                vessel.angularVelocity = Vector3.zero;
                vessel.angularMomentum = Vector3.zero;

                if (vessel.Parts != null)
                {
                    for (int i = 0; i < vessel.Parts.Count; i++)
                    {
                        Part p = vessel.Parts[i];
                        if (p != null && p.rb != null)
                        {
                            p.rb.angularVelocity = Vector3.zero;
                            p.rb.Sleep();
                            p.rb.WakeUp();
                        }
                    }
                }

                MC3DevGroundSettleGuard.Attach(vessel, body);
                status = string.Format(
                    "Eased onto {0} at {1:0.000}, {2:0.000} (terrain {3:0.#}m + bounds {4:0.##}m + {5:0.##}m).",
                    body.bodyName, latDeg, lonDeg, surfaceAlt, bottomOffset, cushion);
            }
            catch (Exception ex)
            {
                status = "Ground-warp failed: " + ex.Message;
            }
        }

        /// <summary>
        /// Eases the active vessel gently down just beside the currently marked Map-View resource hotspot.
        /// </summary>
        internal static void EaseToActiveResourceSpot(out string status)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            MC3ResourceTarget spot = MC3Api.GetActiveResourceTarget();
            if (v == null || spot == null || !spot.IsValid)
            {
                status = "Active vessel and a marked resource spot are required.";
                return;
            }

            CelestialBody body = (FlightGlobals.Bodies != null && spot.BodyIndex >= 0 && spot.BodyIndex < FlightGlobals.Bodies.Count)
                ? FlightGlobals.Bodies[spot.BodyIndex]
                : null;
            if (body == null)
            {
                status = "Resource spot body not found.";
                return;
            }

            EaseVesselToSurface(v, body, spot.Latitude, spot.Longitude, 25.0, 0.25, out status);
        }

        private static double ResolveSurfaceAltitude(CelestialBody body, double latDeg, double lonDeg)
        {
            double terrainAlt = body.TerrainAltitude(latDeg, lonDeg, true);
            double surfaceAlt = terrainAlt;

            if (body.pqsController != null)
            {
                Vector3d relRadial = body.GetRelSurfaceNVector(latDeg, lonDeg).normalized;
                double pqsAlt = body.pqsController.GetSurfaceHeight(relRadial) - body.Radius;
                if (!double.IsNaN(pqsAlt) && !double.IsInfinity(pqsAlt))
                    surfaceAlt = Math.Max(pqsAlt, terrainAlt);
            }

            if (body.ocean && surfaceAlt < 0.0)
                surfaceAlt = 0.0;

            return surfaceAlt;
        }

        private static double MeasureVesselBottomOffset(Vessel vessel)
        {
            if (vessel == null)
                return 1.0;

            Vector3 origin = vessel.transform.position;
            Vector3 upAxis = vessel.transform.up.normalized;
            double minProj = double.MaxValue;
            bool foundCollider = false;

            if (vessel.Parts != null)
            {
                for (int i = 0; i < vessel.Parts.Count; i++)
                {
                    Part p = vessel.Parts[i];
                    if (p == null)
                        continue;

                    Collider[] colliders = p.GetComponentsInChildren<Collider>(false);
                    for (int c = 0; c < colliders.Length; c++)
                    {
                        Collider col = colliders[c];
                        if (col == null || !col.enabled || col.isTrigger)
                            continue;

                        Bounds b = col.bounds;
                        Vector3 center = b.center;
                        Vector3 ext = b.extents;
                        if (ext.sqrMagnitude < 0.0001f)
                            continue;

                        foundCollider = true;
                        for (int sx = -1; sx <= 1; sx += 2)
                        {
                            for (int sy = -1; sy <= 1; sy += 2)
                            {
                                for (int sz = -1; sz <= 1; sz += 2)
                                {
                                    Vector3 corner = new Vector3(
                                        center.x + sx * ext.x,
                                        center.y + sy * ext.y,
                                        center.z + sz * ext.z);
                                    double proj = Vector3.Dot(corner - origin, upAxis);
                                    if (proj < minProj)
                                        minProj = proj;
                                }
                            }
                        }
                    }
                }
            }

            if (!foundCollider || minProj >= 0.0)
                return Math.Max(0.5, vessel.vesselSize.y * 0.5);

            return Math.Max(0.25, -minProj);
        }

        private sealed class MC3DevGroundSettleGuard : MonoBehaviour
        {
            private Vessel targetVessel;
            private CelestialBody targetBody;
            private float remainingSeconds = 0.75f;

            internal static void Attach(Vessel v, CelestialBody body)
            {
                if (v == null || body == null)
                    return;

                GameObject go = new GameObject("MC3_DevGroundSettleGuard");
                MC3DevGroundSettleGuard guard = go.AddComponent<MC3DevGroundSettleGuard>();
                guard.targetVessel = v;
                guard.targetBody = body;
            }

            private void FixedUpdate()
            {
                remainingSeconds -= Time.fixedDeltaTime;
                if (remainingSeconds <= 0f || targetVessel == null || targetBody == null || !HighLogic.LoadedSceneIsFlight)
                {
                    Destroy(gameObject);
                    return;
                }

                targetVessel.IgnoreGForces(4);
                Vector3d up = targetBody.GetSurfaceNVector(targetVessel.latitude, targetVessel.longitude).normalized;
                Vector3d relVel = targetVessel.obt_velocity - targetBody.getRFrmVel(targetVessel.GetWorldPos3D());
                double upSpeed = Vector3d.Dot(relVel, up);

                // Damp upward rebound spikes while PQS colliders finalize under the vessel.
                if (upSpeed > 0.35)
                {
                    Vector3d damped = relVel - up * (upSpeed * 0.85);
                    targetVessel.SetWorldVelocity(targetBody.getRFrmVel(targetVessel.GetWorldPos3D()) + damped);
                }
            }
        }
    }
}
#endif
