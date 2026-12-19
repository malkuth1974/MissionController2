using System;
using System.Collections.Generic;
using Contracts;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Renders Map-View and 3D Flight/EVA HUD cues for active Orbital Scan Zone
    /// and Surface Survey Landing Zone contracts.
    ///
    /// Design Highlights:
    /// - Map-View LineRenderers are parented to targetBody.scaledBody.transform with
    ///   useWorldSpace = false and updated in Camera.onPreCull (PlanetariumCamera.Camera)
    ///   for zero camera-pan jitter.
    /// - Back-side planet occlusion (ScanZoneMath.IsOccludedByBody) hides labels/rings
    ///   when the target lies behind the planet sphere.
    /// - Line widths scale dynamically with body.Radius for tiny moons (Gilly) and
    ///   giant/rescaled worlds (Jool / RSS).
    /// - IVA and null-camera guards protect OnGUI() from invalid camera projections.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class ScanZoneMapRenderer : MonoBehaviour
    {
        private const int ScaledSpaceLayer = 10;
        private const int WedgeSegments = 24;
        private const int CircleSegments = 48;
        private const double FlightHudMaxRangeMeters = 100000.0; // 100 km
        private const float ScreenEdgeMargin = 44f;

        private Material lineMaterial;

        // Orbital Scan Zone ScaledSpace lines
        private LineRenderer orbWedgeLine;
        private LineRenderer orbSpokeLine;

        // Surface Survey Map-View ScaledSpace lines
        private LineRenderer surfMapRingLine;
        private LineRenderer surfMapCrossALine;
        private LineRenderer surfMapCrossBLine;

        // Surface Survey 3D Flight-View terrain beacon ring
        private LineRenderer surfFlightRingLine;

        // Active Resource Hotspot 3D Flight-View terrain beacon ring + API surface beacons
        private const int MaxApiFlightBeacons = 4;
        private LineRenderer resourceFlightRingLine;
        private readonly List<LineRenderer> apiFlightRings = new List<LineRenderer>();

        private sealed class FlightBeaconLabel
        {
            public Vector3d WorldPos;
            public Color Color;
            public string Title;
            public string SubTitle;
        }
        private readonly List<FlightBeaconLabel> activeFlightApiBeacons = new List<FlightBeaconLabel>();

        // Cached GUI resources
        private Texture2D whiteTex;
        private Texture2D arrowTex;
        private GUIStyle labelStyle;
        private GUIStyle subLabelStyle;

        // Per-frame cached state for OnGUI
        private OrbitalScanZoneParameter activeOrbitalParam;
        private Vector3 orbitalCenterScaled;
        private bool orbitalVisibleOnScreen;

        private SurfaceSurveyZoneParameter activeSurfaceParam;
        private Vector3d surfaceWorldPos;
        private Vector3 surfaceScaledPos;
        private bool surfaceVisibleInMap;

        private MC3ResourceTarget activeResourceTarget;
        private Vector3d resourceFlightWorldPos;
        private double resourceFlightDist;
        private bool resourceFlightVisible;

        // =====================================================================
        // Unity Lifecycle & Cleanup
        // =====================================================================
        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Alpha Blended");
            if (shader != null)
                lineMaterial = new Material(shader);

            orbWedgeLine = CreateLine("MCE_OrbScanWedge", WedgeSegments + 1, ScaledSpaceLayer);
            orbSpokeLine = CreateLine("MCE_OrbScanSpoke", 2, ScaledSpaceLayer);

            surfMapRingLine = CreateLine("MCE_SurfMapRing", CircleSegments + 1, ScaledSpaceLayer);
            surfMapCrossALine = CreateLine("MCE_SurfMapCrossA", 2, ScaledSpaceLayer);
            surfMapCrossBLine = CreateLine("MCE_SurfMapCrossB", 2, ScaledSpaceLayer);

            surfFlightRingLine = CreateLine("MCE_SurfFlightBeacon", CircleSegments + 1, 0);
            surfFlightRingLine.useWorldSpace = true;

            resourceFlightRingLine = CreateLine("MCE_ResourceFlightBeacon", CircleSegments + 1, 0);
            resourceFlightRingLine.useWorldSpace = true;

            for (int i = 0; i < MaxApiFlightBeacons; i++)
            {
                LineRenderer apiRing = CreateLine("MCE_ApiFlightBeacon_" + i, CircleSegments + 1, 0);
                apiRing.useWorldSpace = true;
                apiFlightRings.Add(apiRing);
            }

            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
            arrowTex = CreateArrowTexture(16);

            SetAllLinesVisible(false);
            Camera.onPreCull += OnCameraPreCull;
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= OnCameraPreCull;

            DestroyLine(orbWedgeLine);
            DestroyLine(orbSpokeLine);
            DestroyLine(surfMapRingLine);
            DestroyLine(surfMapCrossALine);
            DestroyLine(surfMapCrossBLine);
            DestroyLine(surfFlightRingLine);
            DestroyLine(resourceFlightRingLine);
            for (int i = 0; i < apiFlightRings.Count; i++)
                DestroyLine(apiFlightRings[i]);
            apiFlightRings.Clear();

            if (lineMaterial != null) { Destroy(lineMaterial); lineMaterial = null; }
            if (whiteTex != null) { Destroy(whiteTex); whiteTex = null; }
            if (arrowTex != null) { Destroy(arrowTex); arrowTex = null; }
        }

        // =====================================================================
        // PreCull Updates (Map-View ScaledSpace + Flight 3D Terrain Ring)
        // =====================================================================
        private void OnCameraPreCull(Camera cam)
        {
            if (cam == null)
                return;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null)
            {
                SetAllLinesVisible(false);
                return;
            }

            if (cam == PlanetariumCamera.Camera)
            {
                UpdateMapViewVisuals(cam);
            }
            else if (FlightCamera.fetch != null && cam == FlightCamera.fetch.mainCamera)
            {
                UpdateFlightBeaconVisuals();
            }
        }

        private void UpdateMapViewVisuals(Camera planetCam)
        {
            orbitalVisibleOnScreen = false;
            surfaceVisibleInMap = false;
            activeOrbitalParam = null;
            activeSurfaceParam = null;

            if (!MapView.MapIsEnabled)
            {
                SetMapLinesVisible(false);
                return;
            }

            Vessel v = FlightGlobals.ActiveVessel;
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 3.5f);

            // 1) Orbital Scan Zone Wedge + Radial Spoke
            activeOrbitalParam = OrbitalScanZoneParameter.FindActiveForVessel(v);
            if (activeOrbitalParam != null &&
                activeOrbitalParam.TargetBody != null &&
                activeOrbitalParam.TargetBody.scaledBody != null &&
                activeOrbitalParam.TryGetScanWindowGeometry(
                    activeOrbitalParam.TargetTrueAnomalyDeg,
                    out Vector3d centerWorld,
                    out Vector3d orbitNormal))
            {
                CelestialBody body = activeOrbitalParam.TargetBody;
                Transform bodyTf = body.scaledBody.transform;
                AttachToBody(orbWedgeLine, bodyTf);
                AttachToBody(orbSpokeLine, bodyTf);

                double ta = activeOrbitalParam.TargetTrueAnomalyDeg;
                double tol = activeOrbitalParam.ToleranceDeg;
                float camDist = Vector3.Distance(planetCam.transform.position, ScaledSpace.LocalToScaledSpace(centerWorld));
                float width = ScanZoneMath.GetScaledLineWidth(body.Radius, Mathf.Clamp(camDist * 0.0055f, 0.03f, 2.5f));

                Color c = activeOrbitalParam.IsInScanZone
                    ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                    : new Color(0.20f, 0.88f, 1.00f, 0.85f * pulse);

                orbWedgeLine.positionCount = WedgeSegments + 1;
                for (int i = 0; i <= WedgeSegments; i++)
                {
                    double deg = (ta - tol) + (2.0 * tol * i / WedgeSegments);
                    if (activeOrbitalParam.TryGetScanWindowGeometry(deg, out Vector3d ptWorld, out _))
                    {
                        orbWedgeLine.SetPosition(i, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(ptWorld)));
                    }
                }
                ApplyLineStyle(orbWedgeLine, c, width);

                Vector3 bodyLocal = bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(body.position));
                orbitalCenterScaled = ScaledSpace.LocalToScaledSpace(centerWorld);
                Vector3 centerLocal = bodyTf.InverseTransformPoint(orbitalCenterScaled);
                orbSpokeLine.positionCount = 2;
                orbSpokeLine.SetPosition(0, bodyLocal);
                orbSpokeLine.SetPosition(1, centerLocal);
                ApplyLineStyle(orbSpokeLine, new Color(c.r, c.g, c.b, 0.45f), width * 0.5f);

                Vector3 bodyScaled = ScaledSpace.LocalToScaledSpace(body.position);
                double bodyScaledRadius = body.Radius * ScaledSpace.InverseScaleFactor;
                orbitalVisibleOnScreen = !ScanZoneMath.IsOccludedByBody(
                    planetCam.transform.position,
                    orbitalCenterScaled,
                    bodyScaled,
                    bodyScaledRadius);
            }
            else
            {
                orbWedgeLine.enabled = false;
                orbSpokeLine.enabled = false;
            }

            // 2) Surface Survey Landing Zone Map Crosshair + Radius Ring
            activeSurfaceParam = SurfaceSurveyZoneParameter.FindActiveForVessel(v);
            if (activeSurfaceParam != null &&
                activeSurfaceParam.TargetBody != null &&
                activeSurfaceParam.TargetBody.scaledBody != null)
            {
                CelestialBody body = activeSurfaceParam.TargetBody;
                Color c = activeSurfaceParam.IsInsideZone
                    ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                    : new Color(1.00f, 0.72f, 0.20f, 0.90f * pulse);
                SurfaceRingDrawHelper.UpdateMapSurfaceRing(
                    planetCam,
                    body,
                    activeSurfaceParam.TargetLat,
                    activeSurfaceParam.TargetLon,
                    activeSurfaceParam.TargetAlt,
                    activeSurfaceParam.RadiusMeters,
                    c,
                    surfMapRingLine,
                    surfMapCrossALine,
                    surfMapCrossBLine,
                    out surfaceScaledPos,
                    out surfaceVisibleInMap);
                surfaceWorldPos = body.GetWorldSurfacePosition(activeSurfaceParam.TargetLat, activeSurfaceParam.TargetLon, activeSurfaceParam.TargetAlt);
            }
            else
            {
                surfMapRingLine.enabled = false;
                surfMapCrossALine.enabled = false;
                surfMapCrossBLine.enabled = false;
            }
        }

        private void UpdateFlightBeaconVisuals()
        {
            if (MapView.MapIsEnabled)
            {
                surfFlightRingLine.enabled = false;
                if (resourceFlightRingLine != null) resourceFlightRingLine.enabled = false;
                for (int i = 0; i < apiFlightRings.Count; i++)
                {
                    if (apiFlightRings[i] != null) apiFlightRings[i].enabled = false;
                }
                activeFlightApiBeacons.Clear();
                return;
            }

            Vessel v = FlightGlobals.ActiveVessel;
            activeSurfaceParam = SurfaceSurveyZoneParameter.FindActiveForVessel(v);
            if (activeSurfaceParam != null && activeSurfaceParam.TargetBody != null)
            {
                Color c = activeSurfaceParam.IsInsideZone
                    ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                    : new Color(1.00f, 0.72f, 0.20f, 0.90f);
                SurfaceRingDrawHelper.UpdateFlightSurfaceBeacon(
                    v,
                    activeSurfaceParam.TargetBody,
                    activeSurfaceParam.TargetLat,
                    activeSurfaceParam.TargetLon,
                    activeSurfaceParam.TargetAlt,
                    activeSurfaceParam.RadiusMeters,
                    c,
                    surfFlightRingLine,
                    FlightHudMaxRangeMeters,
                    out surfaceWorldPos,
                    out _,
                    out _);
            }
            else if (surfFlightRingLine != null)
            {
                surfFlightRingLine.enabled = false;
            }

            // Active Resource Hotspot 3D terrain beacon
            activeResourceTarget = MC3Api.GetActiveResourceTarget();
            resourceFlightVisible = false;
            if (activeResourceTarget != null && activeResourceTarget.IsValid)
            {
                CelestialBody resBody = Tools.GetSafeBody(activeResourceTarget.BodyIndex);
                Color gold = new Color(1.0f, 0.78f, 0.15f, 0.95f);
                SurfaceRingDrawHelper.UpdateFlightSurfaceBeacon(
                    v,
                    resBody,
                    activeResourceTarget.Latitude,
                    activeResourceTarget.Longitude,
                    activeResourceTarget.Altitude,
                    activeResourceTarget.RadiusMeters,
                    gold,
                    resourceFlightRingLine,
                    FlightHudMaxRangeMeters,
                    out resourceFlightWorldPos,
                    out resourceFlightDist,
                    out resourceFlightVisible);
            }
            else if (resourceFlightRingLine != null)
            {
                resourceFlightRingLine.enabled = false;
            }

            // External API surface coordinate beacons
            activeFlightApiBeacons.Clear();
            IReadOnlyList<MC3TargetMarker> markers = MC3Api.GetRegisteredTargetMarkers();
            int ringIdx = 0;
            for (int i = 0; i < markers.Count && ringIdx < apiFlightRings.Count; i++)
            {
                MC3TargetMarker m = markers[i];
                if (m == null || !m.IsSurfaceCoordinate || !m.ShowInFlightHud)
                    continue;

                CelestialBody mBody = Tools.GetSafeBody(m.BodyIndex);
                if (mBody == null || v == null || v.mainBody != mBody)
                    continue;

                Vector3d wPos;
                double dist;
                bool vis;
                if (m.ShowSurfaceRing)
                {
                    SurfaceRingDrawHelper.UpdateFlightSurfaceBeacon(
                        v, mBody, m.Latitude, m.Longitude, m.Altitude, m.SurfaceRadiusMeters,
                        m.AccentColor, apiFlightRings[ringIdx++], FlightHudMaxRangeMeters,
                        out wPos, out dist, out vis);
                }
                else
                {
                    wPos = mBody.GetWorldSurfacePosition(m.Latitude, m.Longitude, m.Altitude);
                    dist = Vector3d.Distance(v.GetWorldPos3D(), wPos);
                    vis = dist <= FlightHudMaxRangeMeters;
                }

                if (vis)
                {
                    activeFlightApiBeacons.Add(new FlightBeaconLabel
                    {
                        WorldPos = wPos,
                        Color = m.AccentColor,
                        Title = string.IsNullOrEmpty(m.DisplayName) ? "Target Site" : m.DisplayName,
                        SubTitle = FormatDistance(dist)
                    });
                }
            }

            for (int i = ringIdx; i < apiFlightRings.Count; i++)
            {
                if (apiFlightRings[i] != null)
                    apiFlightRings[i].enabled = false;
            }
        }

        // =====================================================================
        // OnGUI Labels, 3D Flight Diamond & Directional Edge Arrow
        // =====================================================================
        private void OnGUI()
        {
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null)
                return;

            // IVA & Null-Camera Guard
            if (CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.IVA)
                return;

            EnsureGuiStyles();

            if (MapView.MapIsEnabled)
            {
                Camera mapCam = PlanetariumCamera.Camera;
                if (mapCam == null)
                    return;

                if (activeOrbitalParam != null && orbitalVisibleOnScreen)
                {
                    Color c = activeOrbitalParam.IsInScanZone
                        ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                        : new Color(0.20f, 0.88f, 1.00f, 0.95f);
                    string title = activeOrbitalParam.IsInScanZone ? "[IN SCAN ZONE]" : "[Orbital Scan Zone]";
                    string sub = string.Format("TA {0:F0}° ±{1:F0}°", activeOrbitalParam.TargetTrueAnomalyDeg, activeOrbitalParam.ToleranceDeg);
                    DrawScreenMarker(mapCam, orbitalCenterScaled, c, title, sub, false);
                }

                if (activeSurfaceParam != null && surfaceVisibleInMap)
                {
                    Color c = activeSurfaceParam.IsInsideZone
                        ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                        : new Color(1.00f, 0.72f, 0.20f, 0.95f);
                    string title = activeSurfaceParam.IsInsideZone ? "[IN SURVEY ZONE]" : "[Surface Survey Zone]";
                    string sub = string.Format("{0:F2}°, {1:F2}° ({2:F0} m)", activeSurfaceParam.TargetLat, activeSurfaceParam.TargetLon, activeSurfaceParam.RadiusMeters);
                    DrawScreenMarker(mapCam, surfaceScaledPos, c, title, sub, false);
                }
            }
            else
            {
                Camera flightCam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
                if (flightCam == null)
                    return;

                Vessel v = FlightGlobals.ActiveVessel;
                if (activeSurfaceParam != null && activeSurfaceParam.TargetBody != null && v.mainBody == activeSurfaceParam.TargetBody)
                {
                    double dist = Vector3d.Distance(v.GetWorldPos3D(), surfaceWorldPos);
                    if (dist <= FlightHudMaxRangeMeters)
                    {
                        bool occluded = ScanZoneMath.IsOccludedByBody(
                            flightCam.transform.position,
                            surfaceWorldPos,
                            activeSurfaceParam.TargetBody.position,
                            activeSurfaceParam.TargetBody.Radius);

                        if (!occluded)
                        {
                            Color c = activeSurfaceParam.IsInsideZone
                                ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                                : new Color(1.00f, 0.72f, 0.20f, 0.95f);
                            string title = activeSurfaceParam.IsInsideZone ? "SURVEY ZONE (READY)" : "Survey Landing Zone";
                            string sub = FormatDistance(dist);
                            DrawScreenMarker(flightCam, (Vector3)surfaceWorldPos, c, title, sub, true);
                        }
                    }
                }

                if (resourceFlightVisible && activeResourceTarget != null)
                {
                    CelestialBody resBody = Tools.GetSafeBody(activeResourceTarget.BodyIndex);
                    if (resBody != null && !ScanZoneMath.IsOccludedByBody(flightCam.transform.position, resourceFlightWorldPos, resBody.position, resBody.Radius))
                    {
                        Color gold = new Color(1.0f, 0.78f, 0.15f, 0.95f);
                        string title = string.Format("{0} Spot ({1:F1}%)", activeResourceTarget.ResourceName, activeResourceTarget.AbundancePercent);
                        DrawScreenMarker(flightCam, (Vector3)resourceFlightWorldPos, gold, title, FormatDistance(resourceFlightDist), true);
                    }
                }

                for (int i = 0; i < activeFlightApiBeacons.Count; i++)
                {
                    FlightBeaconLabel b = activeFlightApiBeacons[i];
                    if (v.mainBody != null && !ScanZoneMath.IsOccludedByBody(flightCam.transform.position, b.WorldPos, v.mainBody.position, v.mainBody.Radius))
                        DrawScreenMarker(flightCam, (Vector3)b.WorldPos, b.Color, b.Title, b.SubTitle, true);
                }
            }
        }

        private void DrawScreenMarker(Camera cam, Vector3 worldPos, Color color, string title, string sub, bool allowOffscreenArrow)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            float guiX = sp.x;
            float guiY = Screen.height - sp.y;
            bool inFront = sp.z > 0f;
            bool onScreen = inFront && guiX >= 20f && guiX <= Screen.width - 20f && guiY >= 20f && guiY <= Screen.height - 20f;

            if (onScreen)
            {
                DrawDiamond(guiX, guiY, 10f, color);
                labelStyle.normal.textColor = color;
                GUI.Label(new Rect(guiX + 14f, guiY - 11f, 220f, 18f), title, labelStyle);
                GUI.Label(new Rect(guiX + 14f, guiY + 5f, 220f, 16f), sub, subLabelStyle);
            }
            else if (allowOffscreenArrow && arrowTex != null)
            {
                Vector2 dir = new Vector2(guiX - Screen.width * 0.5f, guiY - Screen.height * 0.5f);
                if (!inFront)
                    dir = -dir;
                if (dir.sqrMagnitude < 1e-4f)
                    dir = Vector2.up;
                dir.Normalize();

                float halfW = Screen.width * 0.5f - ScreenEdgeMargin;
                float halfH = Screen.height * 0.5f - ScreenEdgeMargin;
                float tx = Math.Abs(dir.x) > 1e-4f ? halfW / Math.Abs(dir.x) : float.MaxValue;
                float ty = Math.Abs(dir.y) > 1e-4f ? halfH / Math.Abs(dir.y) : float.MaxValue;
                float t = Mathf.Min(tx, ty);

                float edgeX = Screen.width * 0.5f + dir.x * t;
                float edgeY = Screen.height * 0.5f + dir.y * t;
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

                Matrix4x4 prev = GUI.matrix;
                Color prevCol = GUI.color;
                GUI.color = color;
                GUIUtility.RotateAroundPivot(angleDeg, new Vector2(edgeX, edgeY));
                GUI.DrawTexture(new Rect(edgeX - 8f, edgeY - 8f, 16f, 16f), arrowTex);
                GUI.matrix = prev;
                GUI.color = prevCol;

                labelStyle.normal.textColor = color;
                float textX = Mathf.Clamp(edgeX - 65f, 8f, Screen.width - 140f);
                float textY = edgeY > Screen.height * 0.5f ? edgeY - 30f : edgeY + 14f;
                GUI.Label(new Rect(textX, textY, 140f, 18f), title + " • " + sub, subLabelStyle);
            }
        }

        // =====================================================================
        // Helpers
        // =====================================================================
        private LineRenderer CreateLine(string name, int count, int layer)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = count;
            lr.material = lineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private static void AttachToBody(LineRenderer lr, Transform bodyTf)
        {
            if (lr.transform.parent != bodyTf)
            {
                lr.transform.SetParent(bodyTf, false);
                lr.transform.localPosition = Vector3.zero;
                lr.transform.localRotation = Quaternion.identity;
                lr.transform.localScale = Vector3.one;
            }
            lr.useWorldSpace = false;
        }

        private static void ApplyLineStyle(LineRenderer lr, Color c, float width)
        {
            lr.startColor = c;
            lr.endColor = c;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.enabled = true;
        }

        private void SetMapLinesVisible(bool visible)
        {
            if (orbWedgeLine != null) orbWedgeLine.enabled = visible;
            if (orbSpokeLine != null) orbSpokeLine.enabled = visible;
            if (surfMapRingLine != null) surfMapRingLine.enabled = visible;
            if (surfMapCrossALine != null) surfMapCrossALine.enabled = visible;
            if (surfMapCrossBLine != null) surfMapCrossBLine.enabled = visible;
        }

        private void SetAllLinesVisible(bool visible)
        {
            SetMapLinesVisible(visible);
            if (surfFlightRingLine != null) surfFlightRingLine.enabled = visible;
            if (resourceFlightRingLine != null) resourceFlightRingLine.enabled = visible;
            for (int i = 0; i < apiFlightRings.Count; i++)
            {
                if (apiFlightRings[i] != null) apiFlightRings[i].enabled = visible;
            }
        }

        private static void DestroyLine(LineRenderer lr)
        {
            if (lr != null && lr.gameObject != null)
                Destroy(lr.gameObject);
        }

        private static void BuildTangentFrame(Vector3d normal, out Vector3d east, out Vector3d north)
        {
            Vector3d refVec = Math.Abs(Vector3d.Dot(normal, Vector3d.up)) > 0.9 ? Vector3d.right : Vector3d.up;
            east = Vector3d.Cross(refVec, normal).normalized;
            north = Vector3d.Cross(normal, east).normalized;
        }

        private void DrawDiamond(float cx, float cy, float radius, Color color)
        {
            if (whiteTex == null) return;
            Matrix4x4 prev = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            float size = radius * 1.4f;
            GUI.DrawTexture(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), whiteTex);
            GUI.matrix = prev;
            GUI.color = prevCol;
        }

        private static Texture2D CreateArrowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    float v = Mathf.Abs((float)y / (size - 1) - 0.5f) * 2f;
                    bool inside = v <= (1f - u);
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return tex;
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
                    normal = { textColor = new Color(0.88f, 0.93f, 0.98f, 0.92f) }
                };
            }
        }

        private static string FormatDistance(double meters)
        {
            if (meters >= 1000.0)
                return string.Format("{0:F1} km", meters / 1000.0);
            return string.Format("{0:F0} m", meters);
        }
    }
}
