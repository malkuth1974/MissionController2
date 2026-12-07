using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ClickThroughFix;

namespace MissionControllerEC
{
    internal class BodySelection : MonoBehaviour
    {
        public delegate void CallBackFunction();

        internal enum TargetKind
        {
            ComSat,
            LandingOrbit,
            BuildSpaceStation,
            SampleReturn,
            ModularMission
        }

        internal enum BodyTypeFilter
        {
            ALL,
            PLANETS,
            MOONS
        }

        private static BodySelection instance;
        private static CallBackFunction callback;
        private static TargetKind activeTarget = TargetKind.ComSat;

        private static readonly int activeWinID = 353465756;
        private static Rect win = new Rect(100, 100, 300, 600);
        private static List<CelestialBody> celestialBodies = new List<CelestialBody>();
        private static CelestialBody selectedBody;
        private static Vector2 sitesScrollPosition;
        private static BodyTypeFilter filter = BodyTypeFilter.ALL;

        private int originalBodyIndex;
        private const string indent = "     ";

        internal static void StartBodySelection(CallBackFunction c, bool comsat = false, bool landingOrbit = false, bool buildSpaceStation = false, bool sampleReturn = false, bool modularMission = false)
        {
            callback = c;

            if (modularMission)
                activeTarget = TargetKind.ModularMission;
            else if (sampleReturn)
                activeTarget = TargetKind.SampleReturn;
            else if (landingOrbit)
                activeTarget = TargetKind.LandingOrbit;
            else if (buildSpaceStation)
                activeTarget = TargetKind.BuildSpaceStation;
            else
                activeTarget = TargetKind.ComSat;

            if (instance != null)
            {
                instance.SyncSelectedBody();
                return;
            }

            GameObject gameObject = new GameObject("MCE_BodySelection");
            instance = gameObject.AddComponent<BodySelection>();
            MissionControllerEC.bodySelWin = instance;
            instance.SyncSelectedBody();
        }

        internal static void CloseIfOpen()
        {
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
            MissionControllerEC.bodySelWin = null;
        }

        private void SyncSelectedBody()
        {
            int idx;
            switch (activeTarget)
            {
                case TargetKind.LandingOrbit:
                    idx = SaveInfo.LandingOrbitIDX;
                    break;
                case TargetKind.BuildSpaceStation:
                    idx = SaveInfo.BuildSpaceStationIDX;
                    break;
                case TargetKind.SampleReturn:
                    idx = SaveInfo.SampleReturnBodyIDX;
                    break;
                case TargetKind.ModularMission:
                    idx = SaveInfo.ModularMissionBodyIDX;
                    break;
                default:
                    idx = SaveInfo.comSatBodyName;
                    break;
            }

            originalBodyIndex = Tools.GetSafeBodyIndex(idx);
            selectedBody = Tools.GetSafeBody(originalBodyIndex);
        }

        private List<CelestialBody> GetAllowableBodies(BodyTypeFilter bodyFilter = BodyTypeFilter.ALL)
        {
            var allRegisteredBodies = FlightGlobals.Bodies ?? new List<CelestialBody>();
            List<CelestialBody> allowableBodies = allRegisteredBodies.Where(body =>
            {
                CelestialBody parent = body.orbit != null && body.orbit.referenceBody != null ? body.orbit.referenceBody : null;
                bool isPseudoObject = !body.isStar && (body.orbit == null || Double.IsInfinity(body.sphereOfInfluence));
                if (isPseudoObject)
                    return false;

                switch (bodyFilter)
                {
                    case BodyTypeFilter.ALL:
                    case BodyTypeFilter.PLANETS:
                        return parent != null && parent.isStar;
                    case BodyTypeFilter.MOONS:
                        return parent != null && !parent.isStar;
                    default:
                        return false;
                }
            }).ToList();

            if (bodyFilter == BodyTypeFilter.ALL)
            {
                List<CelestialBody> bodiesAndMoons = new List<CelestialBody>();
                foreach (var body in allowableBodies)
                {
                    bodiesAndMoons.Add(body);
                    if (body.orbitingBodies != null)
                    {
                        foreach (var moon in body.orbitingBodies)
                        {
                            bodiesAndMoons.Add(moon);
                        }
                    }
                }
                return bodiesAndMoons;
            }

            return allowableBodies;
        }

        private void Awake()
        {
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);
            celestialBodies.Clear();
            if (instance == this)
                instance = null;
            if (MissionControllerEC.bodySelWin == this)
                MissionControllerEC.bodySelWin = null;
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            CloseIfOpen();
        }

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            win = ClickThruBlocker.GUILayoutWindow(activeWinID, win, BodySelectionWin, "Body Selection");
        }

        private void BodySelectionWin(int id)
        {
            if (celestialBodies.Count == 0)
            {
                celestialBodies = GetAllowableBodies(filter);
            }

            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Planets"))
                {
                    filter = BodyTypeFilter.PLANETS;
                    celestialBodies.Clear();
                }
                if (GUILayout.Button("Moons"))
                {
                    filter = BodyTypeFilter.MOONS;
                    celestialBodies.Clear();
                }
                if (GUILayout.Button("All"))
                {
                    filter = BodyTypeFilter.ALL;
                    celestialBodies.Clear();
                }
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Selected body:");
                GUILayout.Label(selectedBody != null ? Tools.GetCleanBodyName(selectedBody) : "None");
            }

            using (new GUILayout.VerticalScope())
            {
                sitesScrollPosition = GUILayout.BeginScrollView(sitesScrollPosition);
                foreach (var b in celestialBodies)
                {
                    if (activeTarget == TargetKind.SampleReturn)
                    {
                        CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
                        if (b == home || !b.hasSolidSurface || b.isStar)
                            continue;
                    }
                    using (new GUILayout.HorizontalScope())
                    {
                        string cleanBodyName = Tools.GetCleanBodyName(b);
                        string label = indent + cleanBodyName;
                        if (filter == BodyTypeFilter.ALL)
                        {
                            CelestialBody parent = b.orbit != null && b.orbit.referenceBody != null ? b.orbit.referenceBody : null;
                            if (parent == null || !parent.isStar)
                                label = indent + "   |--> " + cleanBodyName;
                        }

                        if (GUILayout.Button(label, RegisterToolbar.buttonLeft))
                        {
                            selectedBody = b;
                            SetSelectedBody(selectedBody);
                        }
                    }
                }
                GUILayout.EndScrollView();

                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Accept"))
                    {
                        CloseIfOpen();
                    }
                    if (GUILayout.Button("Cancel"))
                    {
                        ApplyBodyIndex(originalBodyIndex);
                        callback?.Invoke();
                        CloseIfOpen();
                    }
                }
            }

            GUI.DragWindow();
        }

        private void SetSelectedBody(CelestialBody body)
        {
            if (body == null)
                return;

            ApplyBodyIndex(body.flightGlobalsIndex);
            callback?.Invoke();
        }

        private static void ApplyBodyIndex(int bodyIndex)
        {
            int safeIndex = Tools.GetSafeBodyIndex(bodyIndex);
            switch (activeTarget)
            {
                case TargetKind.LandingOrbit:
                    SaveInfo.LandingOrbitIDX = safeIndex;
                    break;
                case TargetKind.BuildSpaceStation:
                    SaveInfo.BuildSpaceStationIDX = safeIndex;
                    break;
                case TargetKind.SampleReturn:
                    SaveInfo.SampleReturnBodyIDX = safeIndex;
                    break;
                case TargetKind.ModularMission:
                    SaveInfo.ModularMissionBodyIDX = safeIndex;
                    break;
                default:
                    SaveInfo.comSatBodyName = safeIndex;
                    break;
            }
        }
    }
}
