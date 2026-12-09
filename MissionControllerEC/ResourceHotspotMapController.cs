using System;
using System.Collections.Generic;
using ClickThroughFix;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MissionControllerEC
{
    /// <summary>
    /// Map-View and Tracking Station controller for Resource Hotspot Targeting.
    ///
    /// Why this exists:
    /// Lets players use KSP's default M700 resource overlay in Map View or the
    /// Tracking Station to click a glowing hotspot on a scanned planet/moon and
    /// drop a persistent amber landing ring + marker, without blocking normal map
    /// camera panning or clicking.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class ResourceHotspotMapController : MonoBehaviour
    {
        private const int MaxApiSurfaceRings = 4;
        private const int ControlWindowId = 48291791;
        private static readonly Color ResourceGoldColor = new Color(1.0f, 0.78f, 0.15f, 0.95f);

        private sealed class ApiSurfaceVisual
        {
            public LineRenderer Ring;
            public LineRenderer CrossA;
            public LineRenderer CrossB;
            public bool Visible;
            public Vector3 ScaledPos;
            public Color Color;
            public string Title;
            public string SubTitle;
        }

        private Material lineMaterial;
        private LineRenderer resourceRingLine;
        private LineRenderer resourceCrossALine;
        private LineRenderer resourceCrossBLine;
        private readonly List<ApiSurfaceVisual> apiSurfacePool = new List<ApiSurfaceVisual>();

        private Texture2D whiteTex;
        private GUIStyle labelStyle;
        private GUIStyle subLabelStyle;

        // Per-frame Map-View label cache
        private MC3ResourceTarget activeTarget;
        private Vector3 resourceScaledPos;
        private bool resourceVisibleInMap;

        // Placement mode & compact toggle bar state
        private bool isTargetingMode;
        private bool hasMouseDown;
        private Vector3 mouseDownPos;
        private Rect controlBarRect = new Rect(Screen.width - 250f, 84f, 224f, 64f);

        // =====================================================================
        // Unity Lifecycle & Cleanup
        // =====================================================================
        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Alpha Blended");
            if (shader != null)
                lineMaterial = new Material(shader);

            resourceRingLine = SurfaceRingDrawHelper.CreateLine("MCE_ResourceMapRing", SurfaceRingDrawHelper.CircleSegments + 1, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial);
            resourceCrossALine = SurfaceRingDrawHelper.CreateLine("MCE_ResourceMapCrossA", 2, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial);
            resourceCrossBLine = SurfaceRingDrawHelper.CreateLine("MCE_ResourceMapCrossB", 2, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial);

            for (int i = 0; i < MaxApiSurfaceRings; i++)
            {
                apiSurfacePool.Add(new ApiSurfaceVisual
                {
                    Ring = SurfaceRingDrawHelper.CreateLine("MCE_ApiSurfRing_" + i, SurfaceRingDrawHelper.CircleSegments + 1, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial),
                    CrossA = SurfaceRingDrawHelper.CreateLine("MCE_ApiSurfCrossA_" + i, 2, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial),
                    CrossB = SurfaceRingDrawHelper.CreateLine("MCE_ApiSurfCrossB_" + i, 2, SurfaceRingDrawHelper.ScaledSpaceLayer, lineMaterial)
                });
            }

            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            Camera.onPreCull += OnCameraPreCull;
            GameEvents.onGameSceneSwitchRequested.Add(OnSceneSwitchRequested);
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= OnCameraPreCull;
            GameEvents.onGameSceneSwitchRequested.Remove(OnSceneSwitchRequested);

            SurfaceRingDrawHelper.DestroyLine(resourceRingLine);
            SurfaceRingDrawHelper.DestroyLine(resourceCrossALine);
            SurfaceRingDrawHelper.DestroyLine(resourceCrossBLine);

            for (int i = 0; i < apiSurfacePool.Count; i++)
            {
                SurfaceRingDrawHelper.DestroyLine(apiSurfacePool[i].Ring);
                SurfaceRingDrawHelper.DestroyLine(apiSurfacePool[i].CrossA);
                SurfaceRingDrawHelper.DestroyLine(apiSurfacePool[i].CrossB);
            }
            apiSurfacePool.Clear();

            if (lineMaterial != null) { Destroy(lineMaterial); lineMaterial = null; }
            if (whiteTex != null) { Destroy(whiteTex); whiteTex = null; }
        }

        private void OnSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> data)
        {
            isTargetingMode = false;
            hasMouseDown = false;
        }

        // =====================================================================
        // One-Shot Map Click Handling
        // =====================================================================
        private void Update()
        {
            if (!IsMapSceneActive())
            {
                isTargetingMode = false;
                hasMouseDown = false;
                return;
            }

            if (!isTargetingMode)
                return;

            // Right-click or Escape cancels placement mode cleanly.
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                isTargetingMode = false;
                hasMouseDown = false;
                ScreenMessages.PostScreenMessage("Resource spot targeting cancelled.", 3f, ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                hasMouseDown = true;
                mouseDownPos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(0) && hasMouseDown)
            {
                hasMouseDown = false;

                // Ignore camera orbit drags (> 6 px) and clicks on UI / toggle window.
                if ((Input.mousePosition - mouseDownPos).sqrMagnitude > 36f)
                    return;

                Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (controlBarRect.Contains(guiMouse))
                    return;

                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                TryMarkAtScreenPosition(Input.mousePosition);
            }
        }

        private void TryMarkAtScreenPosition(Vector3 screenPos)
        {
            Camera mapCam = PlanetariumCamera.Camera;
            if (mapCam == null)
                return;

            CelestialBody body;
            string resName;
            HarvestTypes harvestType;
            if (!MC3ResourceMapBridge.TryGetActiveOverlay(out body, out resName, out harvestType))
            {
                body = MC3ResourceMapBridge.GetFocusedMapBody();
                resName = "Ore";
                harvestType = HarvestTypes.Planetary;
            }

            if (body == null || !MC3ResourceMapBridge.IsPlanetScanned(body))
            {
                isTargetingMode = false;
                ScreenMessages.PostScreenMessage("Scan this body with an orbital survey scanner first.", 4f, ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            double lat;
            double lon;
            double alt;
            if (!MC3ResourceMapBridge.TryScreenPointToBodySurface(mapCam, screenPos, body, out lat, out lon, out alt))
            {
                ScreenMessages.PostScreenMessage("Click directly on the scanned planet surface to mark a resource spot.", 3f, ScreenMessageStyle.UPPER_CENTER);
                return;
            }

            float abundancePct;
            MC3ResourceMapBridge.TryGetAbundancePercent(body, resName, lat, lon, harvestType, out abundancePct);

            MC3ResourceTarget target = new MC3ResourceTarget
            {
                BodyIndex = body.flightGlobalsIndex,
                BodyName = Tools.GetCleanBodyName(body),
                ResourceName = resName,
                Latitude = lat,
                Longitude = lon,
                Altitude = alt,
                AbundancePercent = abundancePct,
                RadiusMeters = MC3ResourceTarget.DefaultRadiusMeters,
                MarkedUT = Planetarium.GetUniversalTime()
            };

            MC3Api.SetResourceTarget(target);
            isTargetingMode = false;

            ScreenMessages.PostScreenMessage(
                string.Format("Marked {0} spot on {1} ({2:F1}%)", resName, target.BodyName, abundancePct),
                4f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        // =====================================================================
        // PreCull ScaledSpace Ring Rendering
        // =====================================================================
        private void OnCameraPreCull(Camera cam)
        {
            if (cam == null || cam != PlanetariumCamera.Camera)
                return;

            if (!IsMapSceneActive())
            {
                HideAllMapLines();
                return;
            }

            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 3.5f);
            Color goldColor = new Color(ResourceGoldColor.r, ResourceGoldColor.g, ResourceGoldColor.b, 0.90f * pulse);

            // 1) Active player-marked Resource Hotspot ring
            activeTarget = MC3Api.GetActiveResourceTarget();
            resourceVisibleInMap = false;
            if (activeTarget != null && activeTarget.IsValid)
            {
                CelestialBody body = Tools.GetSafeBody(activeTarget.BodyIndex);
                if (body != null)
                {
                    SurfaceRingDrawHelper.UpdateMapSurfaceRing(
                        cam,
                        body,
                        activeTarget.Latitude,
                        activeTarget.Longitude,
                        activeTarget.Altitude,
                        activeTarget.RadiusMeters,
                        goldColor,
                        resourceRingLine,
                        resourceCrossALine,
                        resourceCrossBLine,
                        out resourceScaledPos,
                        out resourceVisibleInMap);
                }
                else
                {
                    HideResourceLines();
                }
            }
            else
            {
                HideResourceLines();
            }

            // 2) Dynamic external API surface markers
            IReadOnlyList<MC3TargetMarker> markers = MC3Api.GetRegisteredTargetMarkers();
            int poolIdx = 0;
            for (int i = 0; i < markers.Count && poolIdx < apiSurfacePool.Count; i++)
            {
                MC3TargetMarker m = markers[i];
                if (m == null || !m.IsSurfaceCoordinate || !m.ShowInMapView)
                    continue;

                CelestialBody mBody = Tools.GetSafeBody(m.BodyIndex);
                if (mBody == null)
                    continue;

                ApiSurfaceVisual vis = apiSurfacePool[poolIdx++];
                vis.Color = m.AccentColor;
                vis.Title = string.IsNullOrEmpty(m.DisplayName) ? "Target Site" : m.DisplayName;
                vis.SubTitle = string.IsNullOrEmpty(m.CategoryLabel)
                    ? string.Format("{0:F2}°, {1:F2}°", m.Latitude, m.Longitude)
                    : string.Format("{0} • {1:F2}°, {2:F2}°", m.CategoryLabel, m.Latitude, m.Longitude);

                if (m.ShowSurfaceRing)
                {
                    SurfaceRingDrawHelper.UpdateMapSurfaceRing(
                        cam,
                        mBody,
                        m.Latitude,
                        m.Longitude,
                        m.Altitude,
                        m.SurfaceRadiusMeters,
                        m.AccentColor,
                        vis.Ring,
                        vis.CrossA,
                        vis.CrossB,
                        out vis.ScaledPos,
                        out vis.Visible);
                }
                else
                {
                    vis.Ring.enabled = false;
                    vis.CrossA.enabled = false;
                    vis.CrossB.enabled = false;
                    Vector3d wPos = mBody.GetWorldSurfacePosition(m.Latitude, m.Longitude, m.Altitude);
                    vis.ScaledPos = ScaledSpace.LocalToScaledSpace(wPos);
                    vis.Visible = !SurfaceRingDrawHelper.IsOccludedByAnyBody(cam.transform.position, vis.ScaledPos, mBody);
                }
            }

            for (int i = poolIdx; i < apiSurfacePool.Count; i++)
            {
                ApiSurfaceVisual vis = apiSurfacePool[i];
                vis.Visible = false;
                vis.Ring.enabled = false;
                vis.CrossA.enabled = false;
                vis.CrossB.enabled = false;
            }
        }

        // =====================================================================
        // OnGUI Labels & Compact Toggle Bar
        // =====================================================================
        private void OnGUI()
        {
            if (!IsMapSceneActive())
                return;

            if (CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.IVA)
                return;

            Camera mapCam = PlanetariumCamera.Camera;
            if (mapCam == null)
                return;

            EnsureGuiStyles();

            if (Event.current.type == EventType.Repaint)
            {
                if (activeTarget != null && resourceVisibleInMap)
                {
                    string title = string.Format("[MCE {0} Target: {1:F1}%]", activeTarget.ResourceName, activeTarget.AbundancePercent);
                    string sub = string.Format("{0:F2}°, {1:F2}°", activeTarget.Latitude, activeTarget.Longitude);
                    DrawMapLabel(mapCam, resourceScaledPos, ResourceGoldColor, title, sub);
                }

                for (int i = 0; i < apiSurfacePool.Count; i++)
                {
                    ApiSurfaceVisual vis = apiSurfacePool[i];
                    if (vis.Visible)
                        DrawMapLabel(mapCam, vis.ScaledPos, vis.Color, vis.Title, vis.SubTitle);
                }
            }

            DrawCompactControlBar();
        }

        private void DrawCompactControlBar()
        {
            CelestialBody overlayBody;
            string overlayRes;
            HarvestTypes overlayHarvest;
            bool overlayActive = MC3ResourceMapBridge.TryGetActiveOverlay(out overlayBody, out overlayRes, out overlayHarvest);
            bool bodyScanned = overlayActive && MC3ResourceMapBridge.IsPlanetScanned(overlayBody);

            CelestialBody focusedBody = MC3ResourceMapBridge.GetFocusedMapBody();
            MC3ResourceTarget current = MC3Api.GetActiveResourceTarget();
            bool hasTargetOnFocused = current != null && focusedBody != null && current.BodyIndex == focusedBody.flightGlobalsIndex;

            if (!bodyScanned && !hasTargetOnFocused && !isTargetingMode)
                return;

            GUI.skin = HighLogic.Skin;
            controlBarRect.x = Mathf.Clamp(controlBarRect.x, 8f, Screen.width - controlBarRect.width - 8f);
            controlBarRect.y = Mathf.Clamp(controlBarRect.y, 40f, Screen.height - 90f);

            controlBarRect = ClickThruBlocker.GUILayoutWindow(
                ControlWindowId,
                controlBarRect,
                id =>
                {
                    if (bodyScanned)
                    {
                        string markLabel = isTargetingMode
                            ? "Click Planet to Mark (Cancel)"
                            : "Mark Resource Spot";
                        if (GUILayout.Button(markLabel))
                        {
                            isTargetingMode = !isTargetingMode;
                            hasMouseDown = false;
                        }
                    }

                    if (current != null)
                    {
                        if (GUILayout.Button("Clear Resource Spot"))
                        {
                            MC3Api.ClearResourceTarget();
                            isTargetingMode = false;
                        }
                    }

                    GUI.DragWindow();
                },
                "MC3 Resource Spot",
                GUILayout.Width(224f));
        }

        private void DrawMapLabel(Camera cam, Vector3 scaledPos, Color color, string title, string sub)
        {
            Vector3 sp = cam.WorldToScreenPoint(scaledPos);
            if (sp.z <= 0f)
                return;

            float guiX = sp.x;
            float guiY = Screen.height - sp.y;
            if (guiX < 20f || guiX > Screen.width - 20f || guiY < 20f || guiY > Screen.height - 20f)
                return;

            if (whiteTex != null)
            {
                Matrix4x4 prev = GUI.matrix;
                Color prevCol = GUI.color;
                GUI.color = color;
                GUIUtility.RotateAroundPivot(45f, new Vector2(guiX, guiY));
                GUI.DrawTexture(new Rect(guiX - 6f, guiY - 6f, 12f, 12f), whiteTex);
                GUI.matrix = prev;
                GUI.color = prevCol;
            }

            labelStyle.normal.textColor = color;
            GUI.Label(new Rect(guiX + 12f, guiY - 11f, 240f, 18f), title, labelStyle);
            GUI.Label(new Rect(guiX + 12f, guiY + 5f, 240f, 16f), sub, subLabelStyle);
        }

        // =====================================================================
        // Helpers
        // =====================================================================
        private static bool IsMapSceneActive()
        {
            if (HighLogic.LoadedScene == GameScenes.TRACKSTATION)
                return true;

            return HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && MapView.MapIsEnabled;
        }

        private void HideResourceLines()
        {
            if (resourceRingLine != null) resourceRingLine.enabled = false;
            if (resourceCrossALine != null) resourceCrossALine.enabled = false;
            if (resourceCrossBLine != null) resourceCrossBLine.enabled = false;
        }

        private void HideAllMapLines()
        {
            HideResourceLines();
            for (int i = 0; i < apiSurfacePool.Count; i++)
            {
                ApiSurfaceVisual vis = apiSurfacePool[i];
                if (vis.Ring != null) vis.Ring.enabled = false;
                if (vis.CrossA != null) vis.CrossA.enabled = false;
                if (vis.CrossB != null) vis.CrossB.enabled = false;
            }
        }

        private void EnsureGuiStyles()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold
                };
            }
            if (subLabelStyle == null)
            {
                subLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    normal = { textColor = new Color(0.90f, 0.94f, 0.98f, 0.92f) }
                };
            }
        }
    }

    /// <summary>
    /// Hosts the same Map-View Resource Hotspot controller in the Tracking Station.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.TrackingStation, false)]
    public class ResourceHotspotTrackingAddon : ResourceHotspotMapController
    {
    }
}
