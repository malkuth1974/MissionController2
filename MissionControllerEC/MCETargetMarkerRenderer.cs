using System;
using System.Collections.Generic;
using Contracts;
using FinePrint.Contracts.Parameters;
using MissionControllerEC.MCEContracts;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Universal Target Marker & Directional Pointer for all active vessel-targeted MCE contracts
    /// (Satellite & Station Repair, Crew Transfer, Resource Supply, Modular Docking / EVA Attach,
    /// and Kessler Debris Cleanup).
    ///
    /// Why this exists:
    /// Stock KSP hides Debris icons and orbit lines in Map View by default, and gives no
    /// directional pointer when you are on EVA or approaching an untargeted/dark craft in Flight.
    /// This single unified Flight addon automatically discovers any active MCE contract's target
    /// vessel(s) and renders:
    ///   1) Map View (MapView.MapIsEnabled): Pulsing reticle + "[MCE Target] Name • Distance"
    ///      label (even if Debris/Relay filters are off) plus a ScaledSpace orbit LineRenderer
    ///      for VesselType.Debris targets.
    ///   2) Flight & EVA View (!MapView.MapIsEnabled): Within 100 km (Flight) or 2.5 km (EVA),
    ///      draws an on-screen target diamond over the vessel (or directly over the RepairPanel
    ///      part for repair contracts), or a clamped off-screen directional arrow at the screen edge.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class MCETargetMarkerRenderer : MonoBehaviour
    {
        // =====================================================================
        // Constants & Visual Tuning
        // =====================================================================
        // KSP's ScaledSpace / PlanetariumCamera renders on layer 10 ("Scaled Scenery").
        private const int ScaledSpaceLayer = 10;
        private const int OrbitLineSegments = 72;
        private const int MaxDebrisOrbitLines = 4;

        private const double FlightMaxRangeMeters = 100000.0; // 100 km in ship Flight
        private const double EvaMaxRangeMeters = 2500.0;      // 2.5 km on EVA
        private const float ScreenEdgeMargin = 44f;

        // =====================================================================
        // Target Snapshot Model
        // =====================================================================
        private sealed class ActiveTargetInfo
        {
            public Vessel Vessel;
            public ITargetable RawTarget;
            public string DisplayName;
            public string CategoryLabel;
            public Color AccentColor;
            public bool PreferRepairPanel;
            public uint RepairPanelFlightId;
            public bool IsDebris;
            public bool IsContractTarget = true;
            public bool ShowInMapView = true;
            public bool ShowInFlightHud = true;
        }

        // =====================================================================
        // Unity Resources (Cleaned up in OnDestroy)
        // =====================================================================
        private Material lineMaterial;
        private readonly List<LineRenderer> debrisOrbitLines = new List<LineRenderer>();

        private Texture2D whiteTex;
        private Texture2D arrowTex;
        private GUIStyle labelStyle;
        private GUIStyle subLabelStyle;
        private GUIStyle edgeLabelStyle;

        // Reusable list refreshed each LateUpdate to avoid per-frame GC churn.
        private readonly List<ActiveTargetInfo> activeTargets = new List<ActiveTargetInfo>();
        private readonly HashSet<uint> seenPersistentIds = new HashSet<uint>();
        private bool uiHidden;

        // =====================================================================
        // Unity Lifecycle & Resource Cleanup
        // =====================================================================
        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Alpha Blended");
            if (shader != null)
                lineMaterial = new Material(shader);

            // Pre-allocate a small pool of ScaledSpace LineRenderers for debris orbits.
            for (int i = 0; i < MaxDebrisOrbitLines; i++)
            {
                LineRenderer lr = CreateScaledOrbitLine("MCE_DebrisTargetOrbit_" + i, OrbitLineSegments + 1);
                lr.enabled = false;
                debrisOrbitLines.Add(lr);
            }

            // 1x1 white texture for crisp rotated targeting diamonds.
            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            // 16x16 right-pointing filled triangle texture for off-screen edge arrows.
            arrowTex = CreateArrowTexture(16);

            // Subscribe to Camera.onPreCull so ScaledSpace LineRenderers update after PlanetariumCamera and ScaledSpace finish LateUpdate.
            Camera.onPreCull += OnCameraPreCull;
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= OnCameraPreCull;
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);

            for (int i = 0; i < debrisOrbitLines.Count; i++)
            {
                LineRenderer lr = debrisOrbitLines[i];
                if (lr != null && lr.gameObject != null)
                    Destroy(lr.gameObject);
            }
            debrisOrbitLines.Clear();

            if (lineMaterial != null)
            {
                Destroy(lineMaterial);
                lineMaterial = null;
            }
            if (whiteTex != null)
            {
                Destroy(whiteTex);
                whiteTex = null;
            }
            if (arrowTex != null)
            {
                Destroy(arrowTex);
                arrowTex = null;
            }
        }

        private void OnHideUI()
        {
            uiHidden = true;
            HideAllOrbitLines();
        }

        private void OnShowUI()
        {
            uiHidden = false;
        }

        // =====================================================================
        // Per-Frame Target Discovery & Map-View Orbit Line Updates
        // =====================================================================
        private void LateUpdate()
        {
            activeTargets.Clear();
            seenPersistentIds.Clear();

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null)
            {
                HideAllOrbitLines();
                return;
            }

            CollectActiveContractTargets();
            CollectPlayerSelectedTarget();
            CollectExternalApiTargets();

            // Only draw ScaledSpace debris orbit lines while Map View is open (updated in OnCameraPreCull).
            if (!MapView.MapIsEnabled || PlanetariumCamera.Camera == null)
            {
                HideAllOrbitLines();
            }
        }

        private void OnCameraPreCull(Camera cam)
        {
            if (cam == null || cam != PlanetariumCamera.Camera)
                return;

            if (uiHidden ||
                !HighLogic.LoadedSceneIsFlight ||
                FlightGlobals.ActiveVessel == null ||
                !MapView.MapIsEnabled)
            {
                HideAllOrbitLines();
                return;
            }

            UpdateDebrisOrbitLines();
        }

        private void UpdateDebrisOrbitLines()
        {
            int lineIdx = 0;
            double nowUT = Planetarium.GetUniversalTime();

            for (int i = 0; i < activeTargets.Count && lineIdx < debrisOrbitLines.Count; i++)
            {
                ActiveTargetInfo target = activeTargets[i];
                Vessel v = target.Vessel;
                if (v == null || !target.IsDebris || v == FlightGlobals.ActiveVessel)
                    continue;

                // Only draw closed elliptical orbits; hyperbolic/escaping trajectories lack a finite period.
                Orbit orb = v.orbit;
                if (orb == null || orb.referenceBody == null || orb.referenceBody.scaledBody == null || orb.eccentricity >= 1.0 || orb.period <= 0.0)
                    continue;

                LineRenderer lr = debrisOrbitLines[lineIdx++];
                lr.enabled = true;

                // Parent to referenceBody.scaledBody.transform with useWorldSpace = false so Unity moves
                // the orbit line in 100% lockstep with the planet and stock orbit lines (zero floating-origin jitter).
                Transform bodyScaledTf = orb.referenceBody.scaledBody.transform;
                if (lr.transform.parent != bodyScaledTf)
                {
                    lr.transform.SetParent(bodyScaledTf, false);
                    lr.transform.localPosition = Vector3.zero;
                    lr.transform.localRotation = Quaternion.identity;
                    lr.transform.localScale = Vector3.one;
                }
                lr.useWorldSpace = false;

                // Sample points around one full orbital period and convert to body-local ScaledSpace coordinates.
                double period = orb.period;
                for (int s = 0; s <= OrbitLineSegments; s++)
                {
                    double sampleUT = nowUT + (s / (double)OrbitLineSegments) * period;
                    Vector3d worldPos = orb.getPositionAtUT(sampleUT);
                    lr.SetPosition(s, bodyScaledTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos)));
                }

                // Scale line width with camera distance so the orbit ring stays legible at any zoom.
                Vector3 targetScaled = ScaledSpace.LocalToScaledSpace(v.GetWorldPos3D());
                float camDist = Vector3.Distance(PlanetariumCamera.Camera.transform.position, targetScaled);
                float width = Mathf.Clamp(camDist * 0.0035f, 0.02f, 2.2f);

                Color lineColor = new Color(target.AccentColor.r, target.AccentColor.g, target.AccentColor.b, 0.65f);
                lr.startColor = lineColor;
                lr.endColor = lineColor;
                lr.startWidth = width;
                lr.endWidth = width;
            }

            for (int i = lineIdx; i < debrisOrbitLines.Count; i++)
            {
                if (debrisOrbitLines[i] != null)
                    debrisOrbitLines[i].enabled = false;
            }
        }

        // =====================================================================
        // OnGUI Rendering: Map View Reticle & Flight/EVA 3D HUD Pointer
        // =====================================================================
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;

            if (uiHidden || !HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || activeTargets.Count == 0)
                return;

            EnsureGuiStyles();

            if (MapView.MapIsEnabled)
            {
                DrawMapViewMarkers();
            }
            else
            {
                DrawFlightHudMarkers();
            }
        }

        private void DrawMapViewMarkers()
        {
            if (PlanetariumCamera.Camera == null)
                return;

            Vessel active = FlightGlobals.ActiveVessel;
            Vector3d activePos = active.GetWorldPos3D();

            for (int i = 0; i < activeTargets.Count; i++)
            {
                ActiveTargetInfo target = activeTargets[i];
                // Bug fix — Lesson learned: Gating Map View on !target.IsContractTarget hid
                // player-selected VesselTarget markers even when ShowActiveTargetHUD was enabled;
                // gate on ShowInMapView instead so enabled targets render with body occlusion.
                if (!target.ShowInMapView)
                    continue;

                Vessel v = target.Vessel;
                if (v == null || v == active)
                    continue;

                // Convert world-space position (meters) to ScaledSpace (1:6000) before projecting
                // through PlanetariumCamera so the marker aligns with KSP's Map-View rendering.
                Vector3 scaledPos = ScaledSpace.LocalToScaledSpace(v.GetWorldPos3D());
                Vector3 screenPos = PlanetariumCamera.Camera.WorldToScreenPoint(scaledPos);

                // Ignore targets behind the camera (z <= 0) to prevent mirrored ghost reticles.
                if (screenPos.z <= 0f)
                    continue;

                // Bug fix — Lesson learned: WorldToScreenPoint still returns positive z for vessels
                // on the far side of a planet/moon, so we must explicitly test sphere occlusion in
                // ScaledSpace across all celestial bodies before drawing the Map-View reticle and OnGUI label.
                if (IsOccludedByAnyBody(PlanetariumCamera.Camera.transform.position, scaledPos, v))
                {
                    continue;
                }

                float guiX = screenPos.x;
                float guiY = Screen.height - screenPos.y;

                double distMeters = Vector3d.Distance(activePos, v.GetWorldPos3D());
                float pulse = 1.0f + 0.14f * Mathf.Sin(Time.unscaledTime * 4.0f);
                float size = 14f * pulse;

                DrawDiamond(guiX, guiY, size, 2f, target.AccentColor);

                string mainText = string.Format("[MCE Target] {0} • {1}", target.DisplayName, FormatDistance(distMeters));
                labelStyle.normal.textColor = target.AccentColor;
                subLabelStyle.normal.textColor = new Color(0.86f, 0.93f, 1.0f, 0.92f);

                float half = size * 0.5f;
                GUI.Label(new Rect(guiX - 150f, guiY + half + 5f, 300f, 20f), mainText, labelStyle);
                GUI.Label(new Rect(guiX - 150f, guiY + half + 21f, 300f, 18f), target.CategoryLabel, subLabelStyle);
            }
        }

        private void DrawFlightHudMarkers()
        {
            // Respect F4 vessel-label toggle and IVA camera mode in Flight/EVA view.
            if (!GameSettings.FLT_VESSEL_LABELS)
                return;

            if (CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.IVA)
                return;

            if (FlightCamera.fetch == null || FlightCamera.fetch.mainCamera == null)
                return;

            Vessel active = FlightGlobals.ActiveVessel;
            Vector3d activePos = active.GetWorldPos3D();
            double maxRange = active.isEVA ? EvaMaxRangeMeters : FlightMaxRangeMeters;
            Camera cam = FlightCamera.fetch.mainCamera;

            for (int i = 0; i < activeTargets.Count; i++)
            {
                ActiveTargetInfo target = activeTargets[i];
                // Bug fix — Lesson learned: A copy-pasted !target.IsContractTarget guard from Map View
                // silently dropped player-selected VesselTarget markers in Flight/EVA; gate strictly on
                // ShowInFlightHud so the 3D diamond and off-screen edge arrow render reliably.
                if (!target.ShowInFlightHud)
                    continue;

                Vessel v = target.Vessel;
                if (v == null)
                    continue;

                bool usingRepairPanel = false;
                Vector3d targetWorldPos = ResolveFlightTargetWorldPos(v, target.RawTarget, target.PreferRepairPanel, target.RepairPanelFlightId, out usingRepairPanel);

                // Don't draw a HUD marker on the player's own active vessel unless it's specifically
                // pinpointing a RepairPanel part on that vessel.
                if (v == active && !usingRepairPanel)
                    continue;

                double distMeters = Vector3d.Distance(activePos, targetWorldPos);
                if (distMeters > maxRange)
                    continue;

                // Project 3D Flight world coordinates onto 2D screen pixels.
                Vector3 screenPos = cam.WorldToScreenPoint((Vector3)targetWorldPos);
                float guiX = screenPos.x;
                float guiY = Screen.height - screenPos.y;

                bool inFront = screenPos.z > 0f;
                bool insideBounds = inFront &&
                                    guiX >= ScreenEdgeMargin && guiX <= Screen.width - ScreenEdgeMargin &&
                                    guiY >= ScreenEdgeMargin && guiY <= Screen.height - ScreenEdgeMargin;

                string distText = FormatDistance(distMeters);
                string titleText = usingRepairPanel
                    ? string.Format("{0} [Repair Panel]", target.DisplayName)
                    : target.DisplayName;

                if (insideBounds)
                {
                    float pulse = 1.0f + 0.12f * Mathf.Sin(Time.unscaledTime * 4.5f);
                    float size = (usingRepairPanel ? 16f : 14f) * pulse;
                    DrawDiamond(guiX, guiY, size, 2f, target.AccentColor);

                    labelStyle.normal.textColor = target.AccentColor;
                    subLabelStyle.normal.textColor = new Color(0.90f, 0.95f, 1.0f, 0.92f);

                    float half = size * 0.5f;
                    GUI.Label(new Rect(guiX - 130f, guiY + half + 4f, 260f, 20f), distText, labelStyle);
                    GUI.Label(new Rect(guiX - 130f, guiY + half + 20f, 260f, 18f), titleText, subLabelStyle);
                }
                else
                {
                    DrawOffScreenEdgeArrow(guiX, guiY, inFront, distText, titleText, target.AccentColor);
                }
            }
        }

        private void DrawOffScreenEdgeArrow(
            float guiX,
            float guiY,
            bool inFront,
            string distText,
            string titleText,
            Color color)
        {
            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;

            // When a target is behind the camera (z <= 0), WorldToScreenPoint mirrors its
            // screen-space coordinates, so negating the vector gives the true turn direction.
            Vector2 dir = new Vector2(guiX - centerX, guiY - centerY);
            if (!inFront)
                dir = -dir;

            if (dir.sqrMagnitude < 0.001f)
                dir = Vector2.up;
            dir.Normalize();

            float halfW = Mathf.Max(40f, centerX - ScreenEdgeMargin);
            float halfH = Mathf.Max(40f, centerY - ScreenEdgeMargin);

            float scaleX = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float t = Mathf.Min(scaleX, scaleY);

            Vector2 edgePos = new Vector2(centerX + dir.x * t, centerY + dir.y * t);
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            GUI.color = color;
            GUIUtility.RotateAroundPivot(angleDeg, edgePos);
            GUI.DrawTexture(new Rect(edgePos.x - 9f, edgePos.y - 9f, 18f, 18f), arrowTex);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;

            // Place the distance label slightly inward toward the screen center so it stays readable.
            Vector2 labelPos = edgePos - dir * 32f;
            edgeLabelStyle.normal.textColor = color;
            GUI.Label(new Rect(labelPos.x - 90f, labelPos.y - 16f, 180f, 18f), distText, edgeLabelStyle);

            subLabelStyle.normal.textColor = new Color(0.88f, 0.94f, 1.0f, 0.90f);
            GUI.Label(new Rect(labelPos.x - 90f, labelPos.y, 180f, 18f), titleText, subLabelStyle);
        }

        // =====================================================================
        // Contract Scanning (Hooks All Vessel-Targeted MCE Contracts)
        // =====================================================================
        private void CollectPlayerSelectedTarget()
        {
            MCE_IntergratedSettings settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings>();
            if (settings == null || !settings.ShowActiveTargetHUD)
                return;

            ITargetable rawTarget = FlightGlobals.fetch?.VesselTarget;
            Vessel targetVessel = rawTarget?.GetVessel();
            if (targetVessel == null || targetVessel == FlightGlobals.ActiveVessel)
                return;

            // Deduplicate against active MCE contract targets so contract targets never appear twice.
            if (targetVessel.persistentId != 0 && !seenPersistentIds.Add(targetVessel.persistentId))
                return;

            string cleanName = string.IsNullOrEmpty(targetVessel.vesselName)
                ? "Target Vessel"
                : targetVessel.vesselName.Replace("(unloaded)", "").Replace("(Repair)", "").Trim();

            activeTargets.Add(new ActiveTargetInfo
            {
                Vessel = targetVessel,
                RawTarget = rawTarget,
                DisplayName = cleanName,
                CategoryLabel = "Target",
                AccentColor = new Color(0.25f, 0.88f, 1.0f, 0.96f),
                PreferRepairPanel = false,
                IsDebris = false,
                IsContractTarget = false,
                ShowInMapView = true,
                ShowInFlightHud = true
            });
        }

        private void CollectExternalApiTargets()
        {
            IReadOnlyList<MC3TargetMarker> markers = MC3Api.GetRegisteredTargetMarkers();
            for (int i = 0; i < markers.Count; i++)
            {
                MC3TargetMarker m = markers[i];
                if (m == null || m.IsSurfaceCoordinate)
                    continue;

                Vessel v = m.TargetVessel;
                if (v == null && m.VesselPersistentId != 0)
                    v = PhaseAngleParameter.FindVesselByPersistentId(m.VesselPersistentId);

                if (v == null || v.persistentId == 0)
                    continue;

                if (!seenPersistentIds.Add(v.persistentId))
                    continue;

                activeTargets.Add(new ActiveTargetInfo
                {
                    Vessel = v,
                    DisplayName = string.IsNullOrEmpty(m.DisplayName) ? v.vesselName : m.DisplayName,
                    CategoryLabel = string.IsNullOrEmpty(m.CategoryLabel) ? "Target" : m.CategoryLabel,
                    AccentColor = m.AccentColor,
                    PreferRepairPanel = false,
                    IsDebris = v.vesselType == VesselType.Debris,
                    IsContractTarget = true,
                    ShowInMapView = m.ShowInMapView,
                    ShowInFlightHud = m.ShowInFlightHud
                });
            }
        }

        private void CollectActiveContractTargets()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return;

            for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
            {
                Contract c = ContractSystem.Instance.Contracts[i];
                if (c == null || c.ContractState != Contract.State.Active)
                    continue;

                // 1) Kessler Debris Cleanup (by persistentId on DebrisDeorbitParameter)
                if (c is MCE_DebrisSalvage_Contract)
                {
                    foreach (ContractParameter p in c.AllParameters)
                    {
                        if (p is DebrisDeorbitParameter debrisParam && debrisParam.State == ParameterState.Incomplete)
                        {
                            Vessel v = debrisParam.ResolveDebrisVessel();
                            AddTargetIfValid(v, debrisParam.DebrisName, "Kessler Debris Cleanup",
                                new Color(1.00f, 0.65f, 0.18f, 0.96f), false);
                        }
                    }
                    continue;
                }

                // 2) Satellite Repair (by Guid string vesselID, with immutable RepairPanel flightID fallback for docked/Klawed targets)
                if (c is MCE_Repair_Goal repairGoal && HasAnyIncompleteParameter(repairGoal))
                {
                    uint panelFlightId = ResolveRepairPanelFlightId(repairGoal, repairGoal.repairPanelFlightId);
                    Vessel v = FindRepairTargetVessel(repairGoal.vesselID, panelFlightId);
                    AddTargetIfValid(v, repairGoal.vesselName, "Satellite Repair",
                        new Color(1.00f, 0.84f, 0.22f, 0.96f), true, panelFlightId);
                    continue;
                }

                // 3) Station Repair (by Guid string vesselID, with immutable RepairPanel flightID fallback for docked/Klawed targets)
                if (c is MCE_Repair_Station repairStation && HasAnyIncompleteParameter(repairStation))
                {
                    uint panelFlightId = ResolveRepairPanelFlightId(repairStation, repairStation.repairPanelFlightId);
                    Vessel v = FindRepairTargetVessel(repairStation.vesselID, panelFlightId);
                    AddTargetIfValid(v, repairStation.vesselName, "Station Repair",
                        new Color(1.00f, 0.84f, 0.22f, 0.96f), true, panelFlightId);
                    continue;
                }

                // 4) Custom Crew Transfer (by Guid string vesselId)
                if (c is CustomCrewTransfer crewTransfer && HasIncompleteParameter<TargetDockingGoal>(crewTransfer))
                {
                    Vessel v = FindVesselByGuidString(crewTransfer.vesselId);
                    AddTargetIfValid(v, crewTransfer.vesselName, "Crew Transfer",
                        new Color(0.28f, 0.92f, 1.00f, 0.96f), false);
                    continue;
                }

                // 5) Custom Supply Delivery (by Guid string vesselId)
                if (c is CustomSupply supplyContract && HasIncompleteParameter<TargetDockingGoal>(supplyContract))
                {
                    Vessel v = FindVesselByGuidString(supplyContract.vesselId);
                    AddTargetIfValid(v, supplyContract.vesselName, "Supply Delivery",
                        new Color(0.35f, 0.95f, 0.65f, 0.96f), false);
                    continue;
                }

                // 6) Modular Custom Mission (EVA Attach by persistentId, and/or Docking by Guid string)
                if (c is CustomModularMission modular)
                {
                    if (modular.UseEvaAttach && modular.EvaVesselPersistentId != 0 &&
                        HasIncompleteParameter<ConstructionParameter>(modular))
                    {
                        Vessel v = PhaseAngleParameter.FindVesselByPersistentId(modular.EvaVesselPersistentId);
                        AddTargetIfValid(v, modular.EvaVesselName, "EVA Part Attach",
                            new Color(0.75f, 0.55f, 1.00f, 0.96f), false);
                    }

                    if (!string.IsNullOrEmpty(modular.DockVesselId) &&
                        HasIncompleteParameter<TargetDockingGoal>(modular))
                    {
                        Vessel v = FindVesselByGuidString(modular.DockVesselId);
                        AddTargetIfValid(v, modular.DockVesselName, "Modular Docking",
                            new Color(0.28f, 0.92f, 1.00f, 0.96f), false);
                    }
                }
            }
        }

        private void AddTargetIfValid(
            Vessel v,
            string fallbackName,
            string categoryLabel,
            Color accentColor,
            bool preferRepairPanel,
            uint repairPanelFlightId = 0)
        {
            if (v == null || v.persistentId == 0)
                return;

            // Avoid drawing duplicate markers if multiple parameters reference the same vessel.
            if (!seenPersistentIds.Add(v.persistentId))
                return;

            string cleanName = string.IsNullOrEmpty(v.vesselName)
                ? (fallbackName ?? "Target Vessel")
                : v.vesselName.Replace("(unloaded)", "").Replace("(Repair)", "").Trim();

            activeTargets.Add(new ActiveTargetInfo
            {
                Vessel = v,
                DisplayName = cleanName,
                CategoryLabel = categoryLabel,
                AccentColor = accentColor,
                PreferRepairPanel = preferRepairPanel,
                RepairPanelFlightId = repairPanelFlightId,
                IsDebris = v.vesselType == VesselType.Debris
            });
        }

        // =====================================================================
        // Vessel, Part & Geometry Helpers
        // =====================================================================
        private static uint ResolveRepairPanelFlightId(Contract c, uint contractFlightId)
        {
            if (contractFlightId != 0)
                return contractFlightId;

            foreach (ContractParameter p in c.AllParameters)
            {
                if (p is RepairPanelPartCheck rp && rp.RepairPanelFlightId != 0)
                    return rp.RepairPanelFlightId;
            }
            return 0;
        }

        private static Vessel FindRepairTargetVessel(string guidStr, uint repairPanelFlightId)
        {
            Vessel v = FindVesselByGuidString(guidStr);
            if (v != null)
                return v;

            // Bug fix — Lesson learned: If the target satellite/station was docked or Klaw-grabbed,
            // its original Vessel.id is gone; fall back to finding the part by immutable flightID.
            return RepairPanelPartCheck.FindVesselByPartFlightId(repairPanelFlightId);
        }

        private static Vector3d ResolveFlightTargetWorldPos(Vessel v, ITargetable rawTarget, bool preferRepairPanel, uint repairPanelFlightId, out bool foundRepairPanel)
        {
            foundRepairPanel = false;
            if (preferRepairPanel && v.loaded && v.Parts != null)
            {
                Part fallbackPanel = null;
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    Part p = v.Parts[i];
                    if (p == null || p.Modules == null)
                        continue;

                    if (repairPanelFlightId != 0 && p.flightID == repairPanelFlightId)
                    {
                        foundRepairPanel = true;
                        return p.transform.position;
                    }

                    if (fallbackPanel == null && p.Modules.Contains("RepairPanel"))
                        fallbackPanel = p;
                }

                if (fallbackPanel != null)
                {
                    foundRepairPanel = true;
                    return fallbackPanel.transform.position;
                }
            }

            // When the player targets a specific docking port on a loaded craft, pinpoint that port.
            if (v.loaded && rawTarget != null && !(rawTarget is Vessel))
            {
                UnityEngine.Object targetObj = rawTarget as UnityEngine.Object;
                if (targetObj != null)
                {
                    Transform targetTf = rawTarget.GetTransform();
                    if (targetTf != null)
                        return targetTf.position;
                }
            }

            return v.GetWorldPos3D();
        }

        private static Vessel FindVesselByGuidString(string guidStr)
        {
            if (string.IsNullOrEmpty(guidStr) || FlightGlobals.Vessels == null)
                return null;

            if (!Guid.TryParse(guidStr, out Guid targetGuid))
                return null;

            for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
            {
                Vessel v = FlightGlobals.Vessels[i];
                if (v != null && v.id == targetGuid)
                    return v;
            }
            return null;
        }

        private static bool HasAnyIncompleteParameter(Contract c)
        {
            foreach (ContractParameter p in c.AllParameters)
            {
                if (p != null && p.State == ParameterState.Incomplete)
                    return true;
            }
            return false;
        }

        private static bool HasIncompleteParameter<T>(Contract c) where T : ContractParameter
        {
            foreach (ContractParameter p in c.AllParameters)
            {
                if (p is T && p.State == ParameterState.Incomplete)
                    return true;
            }
            return false;
        }

        private static bool IsOccludedByAnyBody(Vector3 camPos, Vector3 targetScaledPos, Vessel targetVessel)
        {
            if (FlightGlobals.Bodies != null)
            {
                for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
                {
                    CelestialBody body = FlightGlobals.Bodies[i];
                    if (body == null)
                        continue;

                    Vector3 bodyScaled = ScaledSpace.LocalToScaledSpace(body.position);
                    double bodyScaledRadius = body.Radius * ScaledSpace.InverseScaleFactor;
                    if (ScanZoneMath.IsOccludedByBody(camPos, targetScaledPos, bodyScaled, bodyScaledRadius))
                        return true;
                }
                return false;
            }

            CelestialBody fallbackBody = targetVessel.mainBody ?? (targetVessel.orbit != null ? targetVessel.orbit.referenceBody : null);
            if (fallbackBody != null)
            {
                Vector3 bodyScaled = ScaledSpace.LocalToScaledSpace(fallbackBody.position);
                double bodyScaledRadius = fallbackBody.Radius * ScaledSpace.InverseScaleFactor;
                return ScanZoneMath.IsOccludedByBody(camPos, targetScaledPos, bodyScaled, bodyScaledRadius);
            }
            return false;
        }

        private static string FormatDistance(double meters)
        {
            if (meters < 1000.0)
                return string.Format("{0:F0} m", meters);
            if (meters < 100000.0)
                return string.Format("{0:F1} km", meters / 1000.0);
            if (meters < 1000000.0)
                return string.Format("{0:F0} km", meters / 1000.0);
            return string.Format("{0:F2} Mm", meters / 1000000.0);
        }

        private void DrawDiamond(float cx, float cy, float size, float thickness, Color color)
        {
            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            GUI.color = color;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));

            float half = size * 0.5f;
            GUI.DrawTexture(new Rect(cx - half, cy - half, size, thickness), whiteTex);
            GUI.DrawTexture(new Rect(cx - half, cy + half - thickness, size, thickness), whiteTex);
            GUI.DrawTexture(new Rect(cx - half, cy - half, thickness, size), whiteTex);
            GUI.DrawTexture(new Rect(cx + half - thickness, cy - half, thickness, size), whiteTex);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private LineRenderer CreateScaledOrbitLine(string objName, int pointCount)
        {
            GameObject go = new GameObject(objName);
            go.layer = ScaledSpaceLayer;
            DontDestroyOnLoad(go);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = pointCount;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (lineMaterial != null)
                lr.sharedMaterial = lineMaterial;
            return lr;
        }

        private static Texture2D CreateArrowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float mid = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs(y - mid) / mid;
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    // Right-pointing filled arrowhead: tip at x = size-1, base at x = 0.
                    bool inside = dy <= (1.0f - nx) && nx >= 0.15f;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private void HideAllOrbitLines()
        {
            for (int i = 0; i < debrisOrbitLines.Count; i++)
            {
                if (debrisOrbitLines[i] != null)
                    debrisOrbitLines[i].enabled = false;
            }
        }

        private void EnsureGuiStyles()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    fontSize = 12,
                    fontStyle = FontStyle.Bold
                };
            }
            if (subLabelStyle == null)
            {
                subLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Normal
                };
            }
            if (edgeLabelStyle == null)
            {
                edgeLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    fontStyle = FontStyle.Bold
                };
            }
        }
    }
}
