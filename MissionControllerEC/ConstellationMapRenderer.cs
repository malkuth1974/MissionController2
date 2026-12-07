using System;
using Contracts;
using MissionControllerEC.MCEParameters;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Renders Map-View visual cues for active Constellation Phasing contracts in Flight:
    ///   1) Tolerance Wedge: Highlighted ±6° arc segment + radial end ticks on the target orbit.
    ///   2) Phase Spokes ("Clock Hands"): Faint radial lines from the parent body's center to
    ///      the Anchor Satellite, the Ghost Slot, and the Active Vessel.
    ///   3) Ghost Slot Reticle + Live Readout: Pulsing diamond marker projected onto the screen
    ///      with live phase angle and lock-timer status.
    ///
    /// Why a separate KSPAddon(Startup.Flight, false):
    /// KSP automatically instantiates this MonoBehaviour when entering Flight and destroys it
    /// on scene exit, ensuring zero leaked LineRenderers in Space Center or Tracking Station.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class ConstellationMapRenderer : MonoBehaviour
    {
        // KSP's ScaledSpace / PlanetariumCamera renders layer 10 ("Scaled Scenery").
        private const int ScaledSpaceLayer = 10;
        private const int WedgeArcSegments = 24;

        private Material lineMaterial;
        private LineRenderer wedgeArcLine;
        private LineRenderer wedgeTickMinLine;
        private LineRenderer wedgeTickMaxLine;
        private LineRenderer anchorSpokeLine;
        private LineRenderer ghostSpokeLine;
        private LineRenderer vesselSpokeLine;

        // Cached 1x1 white texture and GUI styles for zero-allocation OnGUI drawing.
        private Texture2D whiteTex;
        private GUIStyle labelStyle;
        private GUIStyle subLabelStyle;

        // State updated in LateUpdate and consumed in OnGUI.
        private bool hasRenderableTarget;
        private bool ghostVisibleOnScreen;
        private Vector3 ghostScaledPos;
        private PhaseAngleParameter activeParam;

        // =====================================================================
        // Unity Lifecycle & Resource Cleanup
        // =====================================================================
        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Alpha Blended");
            if (shader != null)
            {
                lineMaterial = new Material(shader);
            }

            wedgeArcLine = CreateLine("MCE_PhaseWedgeArc", WedgeArcSegments + 1);
            wedgeTickMinLine = CreateLine("MCE_PhaseWedgeTickMin", 2);
            wedgeTickMaxLine = CreateLine("MCE_PhaseWedgeTickMax", 2);
            anchorSpokeLine = CreateLine("MCE_PhaseSpokeAnchor", 2);
            ghostSpokeLine = CreateLine("MCE_PhaseSpokeGhost", 2);
            vesselSpokeLine = CreateLine("MCE_PhaseSpokeVessel", 2);

            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            SetLinesVisible(false);
            // Subscribe to Camera.onPreCull so ScaledSpace LineRenderers update after PlanetariumCamera and ScaledSpace finish LateUpdate.
            Camera.onPreCull += OnCameraPreCull;
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= OnCameraPreCull;

            DestroyLine(wedgeArcLine);
            DestroyLine(wedgeTickMinLine);
            DestroyLine(wedgeTickMaxLine);
            DestroyLine(anchorSpokeLine);
            DestroyLine(ghostSpokeLine);
            DestroyLine(vesselSpokeLine);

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
        }

        // =====================================================================
        // Per-Frame Map-View LineRenderer Updates (Post-LateUpdate PreCull)
        // =====================================================================
        private void OnCameraPreCull(Camera cam)
        {
            if (cam == null || cam != PlanetariumCamera.Camera)
                return;

            hasRenderableTarget = false;
            ghostVisibleOnScreen = false;
            activeParam = null;

            // Only render when in Flight with Map View open and PlanetariumCamera active.
            if (!HighLogic.LoadedSceneIsFlight ||
                !MapView.MapIsEnabled ||
                PlanetariumCamera.Camera == null ||
                FlightGlobals.ActiveVessel == null)
            {
                SetLinesVisible(false);
                return;
            }

            PhaseAngleParameter param = FindActivePhaseParameter();
            if (param == null)
            {
                SetLinesVisible(false);
                return;
            }

            if (!param.TryGetMapGeometry(
                    out Orbit anchorOrbit,
                    out Vector3d anchorWorldPos,
                    out Vector3d ghostWorldPos,
                    out Vector3d orbitNormalWorld))
            {
                SetLinesVisible(false);
                return;
            }

            CelestialBody body = param.TargetBody;
            if (body == null || body.scaledBody == null)
            {
                SetLinesVisible(false);
                return;
            }

            // Parent LineRenderers to targetBody.scaledBody.transform with useWorldSpace = false so Unity moves
            // them in 100% lockstep with the planet and stock orbit lines (zero floating-origin jitter).
            Transform bodyScaledTf = body.scaledBody.transform;
            AttachLinesToBody(bodyScaledTf);

            // Convert KSP world-space positions (meters) into body-local ScaledSpace coordinates.
            Vector3 bodyLocal = WorldToBodyLocalScaled(bodyScaledTf, body.position);
            Vector3 anchorLocal = WorldToBodyLocalScaled(bodyScaledTf, anchorWorldPos);
            ghostScaledPos = ScaledSpace.LocalToScaledSpace(ghostWorldPos);
            Vector3 ghostLocal = bodyScaledTf.InverseTransformPoint(ghostScaledPos);
            Vector3 vesselLocal = WorldToBodyLocalScaled(bodyScaledTf, FlightGlobals.ActiveVessel.GetWorldPos3D());

            // Scale line thickness with camera distance so cues remain crisp at any zoom level.
            float camDist = Vector3.Distance(PlanetariumCamera.Camera.transform.position, ghostScaledPos);
            float wedgeWidth = Mathf.Clamp(camDist * 0.0055f, 0.025f, 3.0f);
            float spokeWidth = wedgeWidth * 0.45f;

            // Color-code state: Bright Green when locked & counting down, Cyan/Amber while maneuvering.
            bool locked = param.IsLockedInWedge;
            Color primaryColor = locked
                ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                : new Color(0.20f, 0.88f, 1.00f, 0.90f);
            Color spokeGhostColor = locked
                ? new Color(0.20f, 1.00f, 0.42f, 0.50f)
                : new Color(1.00f, 0.72f, 0.20f, 0.55f);
            Color spokeAnchorColor = new Color(0.85f, 0.90f, 1.00f, 0.35f);
            Color spokeVesselColor = new Color(0.45f, 0.95f, 1.00f, 0.40f);

            // 1) Tolerance Wedge arc + radial end ticks along the anchor's circular radius.
            Vector3d rAnchor = anchorWorldPos - body.position;
            double targetDeg = param.TargetPhaseDeg;
            double tolDeg = param.ToleranceDeg;
            double minDeg = targetDeg - tolDeg;
            double maxDeg = targetDeg + tolDeg;

            wedgeArcLine.positionCount = WedgeArcSegments + 1;
            for (int i = 0; i <= WedgeArcSegments; i++)
            {
                double t = (double)i / WedgeArcSegments;
                double angle = minDeg + (maxDeg - minDeg) * t;
                Vector3d ptWorld = body.position + PhaseAngleParameter.RotateAroundAxis(rAnchor, orbitNormalWorld, angle);
                wedgeArcLine.SetPosition(i, WorldToBodyLocalScaled(bodyScaledTf, ptWorld));
            }
            ApplyLineStyle(wedgeArcLine, primaryColor, wedgeWidth);

            UpdateRadialTick(wedgeTickMinLine, bodyScaledTf, body.position, rAnchor, orbitNormalWorld, minDeg, primaryColor, wedgeWidth * 0.85f);
            UpdateRadialTick(wedgeTickMaxLine, bodyScaledTf, body.position, rAnchor, orbitNormalWorld, maxDeg, primaryColor, wedgeWidth * 0.85f);

            // 2) Radial Phase Spokes ("Clock Hands") from body center to Anchor, Ghost Slot, and Active Vessel.
            UpdateSpoke(anchorSpokeLine, bodyLocal, anchorLocal, spokeAnchorColor, spokeWidth);
            UpdateSpoke(ghostSpokeLine, bodyLocal, ghostLocal, spokeGhostColor, spokeWidth);

            bool sameBodyAsTarget = FlightGlobals.ActiveVessel.mainBody == body;
            if (sameBodyAsTarget)
            {
                UpdateSpoke(vesselSpokeLine, bodyLocal, vesselLocal, spokeVesselColor, spokeWidth);
                vesselSpokeLine.enabled = true;
            }
            else
            {
                vesselSpokeLine.enabled = false;
            }

            // Bug fix — Lesson learned: Ghost-slot OnGUI reticles/labels must also be occluded
            // against TargetBody in ScaledSpace so they hide cleanly behind the planet.
            Vector3 bodyScaled = ScaledSpace.LocalToScaledSpace(body.position);
            double bodyScaledRadius = body.Radius * ScaledSpace.InverseScaleFactor;
            ghostVisibleOnScreen = !ScanZoneMath.IsOccludedByBody(
                PlanetariumCamera.Camera.transform.position,
                ghostScaledPos,
                bodyScaled,
                bodyScaledRadius);

            SetLinesVisible(true, includeVesselSpoke: sameBodyAsTarget);
            activeParam = param;
            hasRenderableTarget = true;
        }

        // =====================================================================
        // OnGUI: Moving Ghost Slot Diamond Reticle & Live Phase Readout
        // =====================================================================
        private void OnGUI()
        {
            if (!hasRenderableTarget || !ghostVisibleOnScreen || activeParam == null || PlanetariumCamera.Camera == null)
                return;

            // Project the 3D ScaledSpace Ghost Slot onto 2D screen coordinates.
            // Ignore points behind the camera (z <= 0) so the reticle never mirrors.
            Vector3 screenPos = PlanetariumCamera.Camera.WorldToScreenPoint(ghostScaledPos);
            if (screenPos.z <= 0f)
                return;

            EnsureGuiStyles();

            float guiX = screenPos.x;
            float guiY = Screen.height - screenPos.y;
            bool locked = activeParam.IsLockedInWedge;

            // Gentle pulse animation so the Ghost Slot stands out from stock orbit nodes.
            float pulse = 1.0f + 0.16f * Mathf.Sin(Time.unscaledTime * 4.2f);
            float size = 14f * pulse;

            Color reticleColor = locked
                ? new Color(0.20f, 1.00f, 0.42f, 0.95f)
                : new Color(1.00f, 0.78f, 0.22f, 0.95f);

            // Draw a 45°-rotated hollow square to form a crisp targeting diamond.
            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.color = reticleColor;
            GUIUtility.RotateAroundPivot(45f, new Vector2(guiX, guiY));

            float half = size * 0.5f;
            float thickness = 2f;
            GUI.DrawTexture(new Rect(guiX - half, guiY - half, size, thickness), whiteTex);
            GUI.DrawTexture(new Rect(guiX - half, guiY + half - thickness, size, thickness), whiteTex);
            GUI.DrawTexture(new Rect(guiX - half, guiY - half, thickness, size), whiteTex);
            GUI.DrawTexture(new Rect(guiX + half - thickness, guiY - half, thickness, size), whiteTex);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;

            // Live phase readout right beneath the Ghost Slot diamond.
            string phaseText = activeParam.HasLiveTelemetry
                ? string.Format("Phase: {0:F1}° / {1:F1}°", activeParam.CurrentPhaseDeg, activeParam.TargetPhaseDeg)
                : string.Format("Target Slot: {0}", PhaseAngleParameter.FormatPhaseDirection(activeParam.TargetPhaseDeg));

            string statusText;
            if (locked)
            {
                double rem = Math.Max(0.0, activeParam.HoldDurationSec - activeParam.HoldElapsedSec);
                statusText = string.Format("LOCKED • {0}", Tools.formatTime(rem));
                subLabelStyle.normal.textColor = new Color(0.25f, 1.00f, 0.48f, 1f);
            }
            else
            {
                statusText = string.Format("Anchor: {0}", activeParam.AnchorVesselName);
                subLabelStyle.normal.textColor = new Color(0.82f, 0.92f, 1.00f, 0.92f);
            }

            labelStyle.normal.textColor = reticleColor;
            GUI.Label(new Rect(guiX - 110f, guiY + half + 6f, 220f, 20f), phaseText, labelStyle);
            GUI.Label(new Rect(guiX - 110f, guiY + half + 22f, 220f, 18f), statusText, subLabelStyle);
        }

        // =====================================================================
        // Helpers
        // =====================================================================
        private static PhaseAngleParameter FindActivePhaseParameter()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return null;

            Vessel active = FlightGlobals.ActiveVessel;
            PhaseAngleParameter fallback = null;

            for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
            {
                Contract c = ContractSystem.Instance.Contracts[i];
                if (c == null || c.ContractState != Contract.State.Active)
                    continue;

                foreach (ContractParameter p in c.AllParameters)
                {
                    if (p is PhaseAngleParameter phaseParam && phaseParam.State == ParameterState.Incomplete)
                    {
                        // Prefer a contract targeting the body the active vessel is currently orbiting.
                        if (active != null && active.mainBody == phaseParam.TargetBody)
                            return phaseParam;
                        if (fallback == null)
                            fallback = phaseParam;
                    }
                }
            }
            return fallback;
        }

        private LineRenderer CreateLine(string objName, int pointCount)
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

        private void AttachLinesToBody(Transform bodyScaledTf)
        {
            AttachLineToBody(wedgeArcLine, bodyScaledTf);
            AttachLineToBody(wedgeTickMinLine, bodyScaledTf);
            AttachLineToBody(wedgeTickMaxLine, bodyScaledTf);
            AttachLineToBody(anchorSpokeLine, bodyScaledTf);
            AttachLineToBody(ghostSpokeLine, bodyScaledTf);
            AttachLineToBody(vesselSpokeLine, bodyScaledTf);
        }

        private static void AttachLineToBody(LineRenderer lr, Transform bodyScaledTf)
        {
            if (lr == null || bodyScaledTf == null)
                return;

            if (lr.transform.parent != bodyScaledTf)
            {
                lr.transform.SetParent(bodyScaledTf, false);
                lr.transform.localPosition = Vector3.zero;
                lr.transform.localRotation = Quaternion.identity;
                lr.transform.localScale = Vector3.one;
            }
            lr.useWorldSpace = false;
        }

        private static Vector3 WorldToBodyLocalScaled(Transform bodyScaledTf, Vector3d worldPos)
        {
            return bodyScaledTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos));
        }

        private static void UpdateRadialTick(
            LineRenderer lr,
            Transform bodyScaledTf,
            Vector3d bodyPos,
            Vector3d rAnchor,
            Vector3d orbitNormal,
            double angleDeg,
            Color color,
            float width)
        {
            Vector3d dir = PhaseAngleParameter.RotateAroundAxis(rAnchor, orbitNormal, angleDeg);
            lr.SetPosition(0, WorldToBodyLocalScaled(bodyScaledTf, bodyPos + dir * 0.955));
            lr.SetPosition(1, WorldToBodyLocalScaled(bodyScaledTf, bodyPos + dir * 1.045));
            ApplyLineStyle(lr, color, width);
        }

        private static void UpdateSpoke(LineRenderer lr, Vector3 startLocal, Vector3 endLocal, Color color, float width)
        {
            lr.SetPosition(0, startLocal);
            lr.SetPosition(1, endLocal);
            ApplyLineStyle(lr, color, width);
        }

        private static void ApplyLineStyle(LineRenderer lr, Color color, float width)
        {
            lr.startColor = color;
            lr.endColor = color;
            lr.startWidth = width;
            lr.endWidth = width;
        }

        private void SetLinesVisible(bool visible, bool includeVesselSpoke = true)
        {
            if (wedgeArcLine != null) wedgeArcLine.enabled = visible;
            if (wedgeTickMinLine != null) wedgeTickMinLine.enabled = visible;
            if (wedgeTickMaxLine != null) wedgeTickMaxLine.enabled = visible;
            if (anchorSpokeLine != null) anchorSpokeLine.enabled = visible;
            if (ghostSpokeLine != null) ghostSpokeLine.enabled = visible;
            if (vesselSpokeLine != null) vesselSpokeLine.enabled = visible && includeVesselSpoke;
        }

        private static void DestroyLine(LineRenderer lr)
        {
            if (lr != null && lr.gameObject != null)
                Destroy(lr.gameObject);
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
        }
    }
}
