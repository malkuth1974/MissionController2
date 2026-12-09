using System;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Shared geometry and LineRenderer helpers for surface landing/resource rings
    /// in Map View (ScaledSpace, body-local) and 3D Flight View.
    ///
    /// Why this exists:
    /// Keeps Surface Survey Zones, Map-View Resource Hotspots, and external API
    /// surface markers using the exact same jitter-free ScaledSpace parenting,
    /// body-radius line scaling, and all-body planet occlusion math.
    /// </summary>
    internal static class SurfaceRingDrawHelper
    {
        internal const int ScaledSpaceLayer = 10;
        internal const int CircleSegments = 48;

        /// <summary>
        /// Returns true if the line of sight from camPos to targetScaledPos is blocked by any celestial body.
        /// </summary>
        internal static bool IsOccludedByAnyBody(Vector3 camPos, Vector3 targetScaledPos, CelestialBody fallbackBody)
        {
            if (FlightGlobals.Bodies != null)
            {
                for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
                {
                    CelestialBody b = FlightGlobals.Bodies[i];
                    if (b == null)
                        continue;

                    Vector3 bScaled = ScaledSpace.LocalToScaledSpace(b.position);
                    double bScaledRad = b.Radius * ScaledSpace.InverseScaleFactor;
                    if (ScanZoneMath.IsOccludedByBody(camPos, targetScaledPos, bScaled, bScaledRad))
                        return true;
                }
                return false;
            }

            if (fallbackBody != null)
            {
                Vector3 bScaled = ScaledSpace.LocalToScaledSpace(fallbackBody.position);
                double bScaledRad = fallbackBody.Radius * ScaledSpace.InverseScaleFactor;
                return ScanZoneMath.IsOccludedByBody(camPos, targetScaledPos, bScaled, bScaledRad);
            }
            return false;
        }

        /// <summary>
        /// Updates a Map-View ScaledSpace surface ring and optional E/W + N/S crosshair lines,
        /// parented directly to body.scaledBody.transform for zero camera-pan jitter.
        /// </summary>
        internal static void UpdateMapSurfaceRing(
            Camera planetCam,
            CelestialBody body,
            double lat,
            double lon,
            double alt,
            double radiusMeters,
            Color color,
            LineRenderer ringLine,
            LineRenderer crossALine,
            LineRenderer crossBLine,
            out Vector3 worldScaledPos,
            out bool visible)
        {
            worldScaledPos = Vector3.zero;
            visible = false;

            if (planetCam == null || body == null || body.scaledBody == null || ringLine == null)
            {
                DisableLines(ringLine, crossALine, crossBLine);
                return;
            }

            Vector3d worldPos = body.GetWorldSurfacePosition(lat, lon, alt);
            worldScaledPos = ScaledSpace.LocalToScaledSpace(worldPos);

            if (IsOccludedByAnyBody(planetCam.transform.position, worldScaledPos, body))
            {
                DisableLines(ringLine, crossALine, crossBLine);
                return;
            }

            Transform bodyTf = body.scaledBody.transform;
            AttachToBody(ringLine, bodyTf);

            Vector3d normal = (worldPos - body.position).normalized;
            BuildTangentFrame(normal, out Vector3d east, out Vector3d north);

            double safeRadius = radiusMeters > 10.0 ? radiusMeters : 350.0;
            // Enforce a minimum angular radius in Map View so the ring stays legible from orbit.
            double visualRadiusM = Math.Max(safeRadius, body.Radius * 0.035);
            float camDist = Vector3.Distance(planetCam.transform.position, worldScaledPos);
            float width = ScanZoneMath.GetScaledLineWidth(body.Radius, Mathf.Clamp(camDist * 0.0045f, 0.025f, 2.0f));

            ringLine.positionCount = CircleSegments + 1;
            for (int i = 0; i <= CircleSegments; i++)
            {
                double a = (2.0 * Math.PI * i) / CircleSegments;
                Vector3d ptW = worldPos + (east * Math.Cos(a) + north * Math.Sin(a)) * visualRadiusM;
                ringLine.SetPosition(i, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(ptW)));
            }
            ApplyLineStyle(ringLine, color, width);

            double crossArm = visualRadiusM * 1.45;
            if (crossALine != null)
            {
                AttachToBody(crossALine, bodyTf);
                crossALine.positionCount = 2;
                crossALine.SetPosition(0, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos - east * crossArm)));
                crossALine.SetPosition(1, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos + east * crossArm)));
                ApplyLineStyle(crossALine, color, width * 0.85f);
            }

            if (crossBLine != null)
            {
                AttachToBody(crossBLine, bodyTf);
                crossBLine.positionCount = 2;
                crossBLine.SetPosition(0, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos - north * crossArm)));
                crossBLine.SetPosition(1, bodyTf.InverseTransformPoint(ScaledSpace.LocalToScaledSpace(worldPos + north * crossArm)));
                ApplyLineStyle(crossBLine, color, width * 0.85f);
            }

            visible = true;
        }

        /// <summary>
        /// Updates a 3D Flight-View world-space terrain beacon ring around a surface coordinate
        /// when the active vessel is orbiting or landed on the target body within maxRangeMeters.
        /// </summary>
        internal static void UpdateFlightSurfaceBeacon(
            Vessel activeVessel,
            CelestialBody body,
            double lat,
            double lon,
            double alt,
            double radiusMeters,
            Color color,
            LineRenderer flightRingLine,
            double maxRangeMeters,
            out Vector3d worldPos,
            out double distMeters,
            out bool visible)
        {
            worldPos = Vector3d.zero;
            distMeters = double.MaxValue;
            visible = false;

            if (flightRingLine == null)
                return;

            if (activeVessel == null || body == null || activeVessel.mainBody != body)
            {
                flightRingLine.enabled = false;
                return;
            }

            worldPos = body.GetWorldSurfacePosition(lat, lon, alt);
            distMeters = Vector3d.Distance(activeVessel.GetWorldPos3D(), worldPos);
            if (distMeters > maxRangeMeters)
            {
                flightRingLine.enabled = false;
                return;
            }

            Vector3d normal = (worldPos - body.position).normalized;
            BuildTangentFrame(normal, out Vector3d east, out Vector3d north);
            double r = radiusMeters > 10.0 ? radiusMeters : 350.0;

            flightRingLine.useWorldSpace = true;
            flightRingLine.positionCount = CircleSegments + 1;
            for (int i = 0; i <= CircleSegments; i++)
            {
                double a = (2.0 * Math.PI * i) / CircleSegments;
                Vector3d offset = (east * Math.Cos(a) + north * Math.Sin(a)) * r;
                Vector3d pt = worldPos + offset + normal * 2.5;
                flightRingLine.SetPosition(i, (Vector3)pt);
            }

            float width = ScanZoneMath.GetScaledLineWidth(body.Radius, Mathf.Clamp((float)(distMeters * 0.004), 0.75f, 8.0f));
            ApplyLineStyle(flightRingLine, color, width);
            visible = true;
        }

        internal static void BuildTangentFrame(Vector3d normal, out Vector3d east, out Vector3d north)
        {
            Vector3d refVec = Math.Abs(Vector3d.Dot(normal, Vector3d.up)) > 0.9 ? Vector3d.right : Vector3d.up;
            east = Vector3d.Cross(refVec, normal).normalized;
            north = Vector3d.Cross(normal, east).normalized;
        }

        internal static void AttachToBody(LineRenderer lr, Transform bodyTf)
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

        internal static void ApplyLineStyle(LineRenderer lr, Color c, float width)
        {
            lr.startColor = c;
            lr.endColor = c;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.enabled = true;
        }

        internal static LineRenderer CreateLine(string name, int count, int layer, Material material)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = count;
            lr.material = material;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        internal static void DestroyLine(LineRenderer lr)
        {
            if (lr != null && lr.gameObject != null)
                UnityEngine.Object.Destroy(lr.gameObject);
        }

        private static void DisableLines(LineRenderer a, LineRenderer b, LineRenderer c)
        {
            if (a != null) a.enabled = false;
            if (b != null) b.enabled = false;
            if (c != null) c.enabled = false;
        }
    }
}
