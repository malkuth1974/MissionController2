#if MC3_DEV
// MC3-DEV: Developer-only QA & Contract Spawner Console.
// Compiled ONLY when MC3_DEV is defined (Debug configuration); omitted from Release builds.
using System;
using System.Collections.Generic;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.PopUpGUI
{
    /// <summary>
    /// Isolated developer QA console providing one-click contract spawning
    /// and Flight quick-test helpers (test debris &amp; constellation wedge nudge).
    /// </summary>
    internal class MC3DevTestWindow : MonoBehaviour
    {
        private static MC3DevTestWindow instance;
        private static Rect windowRect = new Rect(500, 80, 420, 380);
        private string status = "Ready.";

        internal static void Open()
        {
            if (instance != null) return;
            GameObject host = new GameObject("MC3_DevQAWindow");
            instance = host.AddComponent<MC3DevTestWindow>();
        }

        internal static void Close()
        {
            if (instance == null) return;
            MC3DevTestWindow closing = instance;
            instance = null;
            Destroy(closing.gameObject);
        }

        private void Awake() { GameEvents.onGameSceneSwitchRequested.Add(OnScene); }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnScene);
            if (instance == this) instance = null;
        }

        private void OnScene(GameEvents.FromToAction<GameScenes, GameScenes> d) { Close(); }

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            windowRect = GUILayout.Window(GetInstanceID(), windowRect, Draw, "MC3 QA & Spawner Console");
        }

        private void Draw(int id)
        {
            GUILayout.Label("<b>One-Click Contract Spawner</b>");
            if (ContractSystem.Instance == null)
            {
                GUILayout.Label("ContractSystem not active.");
            }
            else
            {
                if (GUILayout.Button("Spawn & Accept: Constellation Phasing"))
                    SpawnContract("MCE_Constellation_Contract");
                if (GUILayout.Button("Spawn & Accept: Kessler Debris Cleanup"))
                    SpawnContract("MCE_DebrisSalvage_Contract");
                if (GUILayout.Button("Spawn & Accept: Satellite Repair"))
                    SpawnContract("MCE_Repair_Goal");
                if (GUILayout.Button("Spawn & Accept: Station Repair"))
                    SpawnContract("MCE_Repair_Station");
                if (GUILayout.Button("Spawn & Accept: Rover Expedition"))
                    SpawnContract("MCE_Rover_Contract");
                if (GUILayout.Button("Spawn & Accept: Orbital Ionization Scan"))
                    SpawnContract("MCE_orbital_Scan_Contract");
                if (GUILayout.Button("Spawn & Accept: Surface Ground Scan"))
                    SpawnContract("MCE_Lander_Research_Scan");
            }

            GUILayout.Space(8);
            GUILayout.Label("<b>Flight Quick-Test Helpers</b>");
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || FlightGlobals.ActiveVessel == null)
            {
                GUILayout.Label("Enter Flight with an active vessel to use Flight helpers.");
            }
            else
            {
                if (GUILayout.Button("Spawn Test Debris (100 km LKO)"))
                    SpawnTestDebrisLKO();
                if (GUILayout.Button("Spawn Test Station (100 km LKO, 2 Crew)"))
                    MC3DevFlightHelpers.SpawnTestStationLKO(out status);
                if (GUILayout.Button("Nudge Near Constellation Wedge (~10 deg)"))
                    NudgeNearConstellationWedge();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fast-Forward Timers (-10m)"))
                    MC3DevFlightHelpers.FastForwardActiveTimers(600.0, out status);
                if (GUILayout.Button("Fast-Forward Timers (-1d)"))
                    MC3DevFlightHelpers.FastForwardActiveTimers(MC3DevFlightHelpers.GetDaySeconds(), out status);
                GUILayout.EndHorizontal();
                if (GUILayout.Button("Ease Active Vessel to Ground"))
                {
                    Vessel active = FlightGlobals.ActiveVessel;
                    MC3DevFlightHelpers.EaseVesselToSurface(active, active.mainBody, active.latitude, active.longitude, 0.0, 0.25, out status);
                }
                if (MC3Api.GetActiveResourceTarget() != null && GUILayout.Button("Ground-Warp to Marked Resource Spot"))
                    MC3DevFlightHelpers.EaseToActiveResourceSpot(out status);
            }

            GUILayout.Space(8);
            GUILayout.Label("<b>Resource & Minmus QA Helpers</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn M700 Polar Scanner (Minmus)"))
                MC3DevFlightHelpers.SpawnMinmusM700Scanner(out status);
            if (GUILayout.Button("Instant Scan Minmus", GUILayout.Width(145f)))
                MC3DevFlightHelpers.InstantScanMinmus(out status);
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("<b>UI & Release Helpers</b>");
            if (GUILayout.Button("Preview What's New"))
                WhatsNewWindow.Open();
            if (GUILayout.Button("Preview Repair Mini-Game"))
                RepairMiniGameWindow.Open(null);

            GUILayout.Space(8);
            GUILayout.Label("<b>MC3Api Diagnostics</b>");
            MC3ResourceTarget spot = MC3Api.GetActiveResourceTarget();
            if (spot != null && spot.IsValid)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(string.Format("Spot: {0} {1} ({2:F1}°, {3:F1}°, {4:F1}%)",
                    spot.BodyName, spot.ResourceName, spot.Latitude, spot.Longitude, spot.AbundancePercent));
                if (GUILayout.Button("Clear", GUILayout.Width(54f)))
                {
                    MC3Api.ClearResourceTarget();
                    status = "Cleared active resource spot.";
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("Active Resource Spot: None");
            }
            IReadOnlyList<IMC3Extension> exts = MC3Api.GetRegisteredExtensions();
            string extNames = exts.Count == 0 ? "None" : string.Join(", ", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(exts, e => e.DisplayName + " v" + e.Version)));
            GUILayout.Label(string.Format("Extensions ({0}): {1}", exts.Count, extNames));
            GUILayout.Label(string.Format("Hooks: {0} buttons | {1} modules | {2} markers",
                MC3Api.GetRegisteredMenuButtons().Count,
                MC3Api.GetRegisteredModularModules().Count,
                MC3Api.GetRegisteredTargetMarkers().Count));

            GUILayout.Space(8);
            GUILayout.Label("Status: " + status);
            if (GUILayout.Button("Close")) Close();
            GUI.DragWindow();
        }

        /// <summary>
        /// Uses ContractSystem to generate, offer, and accept a contract by type name.
        /// </summary>
        private void SpawnContract(string typeName)
        {
            try
            {
                Type targetType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    targetType = asm.GetType("MissionControllerEC.MCEContracts." + typeName) ?? asm.GetType(typeName);
                    if (targetType != null) break;
                }

                if (targetType == null)
                {
                    status = "Type not found: " + typeName;
                    return;
                }

                int seed = UnityEngine.Random.Range(1000, 999999);
                Contract c = ContractSystem.Instance.GenerateContract(seed, Contract.ContractPrestige.Significant, targetType);
                if (c == null)
                {
                    status = "Generator returned null (preconditions not met): " + typeName;
                    return;
                }

                ContractSystem.Instance.Contracts.Add(c);
                c.Offer();
                c.Accept();
                status = "Accepted: " + c.Title;
            }
            catch (Exception ex)
            {
                status = "Spawn error: " + ex.Message;
            }
        }

        /// <summary>
        /// Creates a real ~1.2t VesselType.Debris in 100 km circular LKO for Kessler testing.
        /// </summary>
        private void SpawnTestDebrisLKO()
        {
            try
            {
                CelestialBody kerbin = FlightGlobals.GetHomeBody();
                double sma = kerbin.Radius + 100000.0;
                Orbit orb = new Orbit(0.0, 0.0, sma, 0.0, 0.0, UnityEngine.Random.Range(0f, 6.28f), Planetarium.GetUniversalTime(), kerbin);

                ConfigNode partNode = ProtoVessel.CreatePartNode("fuelTankSmallFlat", 0);
                ConfigNode vesselNode = ProtoVessel.CreateVesselNode(
                    "MC3 Test Debris " + UnityEngine.Random.Range(10, 99),
                    VesselType.Debris,
                    orb,
                    0,
                    new[] { partNode });

                HighLogic.CurrentGame.AddVessel(vesselNode);
                status = "Spawned 100 km LKO test debris.";
            }
            catch (Exception ex)
            {
                status = "Debris spawn error: " + ex.Message;
            }
        }

        /// <summary>
        /// Places the active vessel ~10 deg outside a matched circular orbit for quick phasing tests.
        /// </summary>
        private void NudgeNearConstellationWedge()
        {
            try
            {
                Vessel v = FlightGlobals.ActiveVessel;
                Orbit o = v.orbit;
                double newMeanAnomaly = o.meanAnomalyAtEpoch + (10.0 * Math.PI / 180.0);
                Orbit nudged = new Orbit(o.inclination, 0.001, o.semiMajorAxis, o.LAN, o.argumentOfPeriapsis, newMeanAnomaly, o.epoch, o.referenceBody);
                v.orbitDriver.orbit = nudged;
                v.orbitDriver.orbit.Init();
                v.orbitDriver.UpdateOrbit();
                GameEvents.onVesselWasModified.Fire(v);
                status = "Nudged active vessel ~10 deg in circularized orbit.";
            }
            catch (Exception ex)
            {
                status = "Nudge error: " + ex.Message;
            }
        }
    }
}
#endif
