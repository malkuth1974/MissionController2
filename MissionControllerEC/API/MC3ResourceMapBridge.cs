using System;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Thin bridge over KSP's stock ResourceMap, OverlayGenerator, and PlanetariumCamera.
    /// Provides M700 scan checks, active overlay discovery, lat/lon abundance lookups,
    /// and analytic Map-View click-to-surface coordinate conversion.
    /// </summary>
    public static class MC3ResourceMapBridge
    {
        /// <summary>
        /// Returns true when the given celestial body has been scanned by an orbital survey scanner (M700).
        /// </summary>
        public static bool IsPlanetScanned(CelestialBody body)
        {
            if (body == null || ResourceMap.Instance == null)
                return false;

            return ResourceMap.Instance.IsPlanetScanned(body.flightGlobalsIndex);
        }

        /// <summary>
        /// Returns the celestial body currently focused in Map View or the Tracking Station.
        /// </summary>
        public static CelestialBody GetFocusedMapBody()
        {
            if (PlanetariumCamera.fetch != null && PlanetariumCamera.fetch.target != null)
            {
                MapObject target = PlanetariumCamera.fetch.target;
                if (target.celestialBody != null)
                    return target.celestialBody;
                if (target.vessel != null && target.vessel.mainBody != null)
                    return target.vessel.mainBody;
            }

            if (OverlayGenerator.Instance != null && OverlayGenerator.Instance.DisplayBody != null)
                return OverlayGenerator.Instance.DisplayBody;

            return null;
        }

        /// <summary>
        /// Reads the currently active stock resource overlay (body, resource name, and harvest type).
        /// </summary>
        public static bool TryGetActiveOverlay(out CelestialBody body, out string resourceName, out HarvestTypes harvestType)
        {
            body = null;
            resourceName = null;
            harvestType = HarvestTypes.Planetary;

            OverlayGenerator gen = OverlayGenerator.Instance;
            if (gen == null || !gen.IsActive || gen.DisplayResource == null)
                return false;

            body = gen.DisplayBody ?? GetFocusedMapBody();
            resourceName = gen.DisplayResource.name;
            harvestType = gen.DisplayResourceType;
            return body != null && !string.IsNullOrEmpty(resourceName);
        }

        /// <summary>
        /// Queries KSP's stock ResourceMap for resource abundance at (latDeg, lonDeg) and returns 0-100%.
        /// </summary>
        public static bool TryGetAbundancePercent(
            CelestialBody body,
            string resourceName,
            double latDeg,
            double lonDeg,
            HarvestTypes harvestType,
            out float abundancePercent)
        {
            abundancePercent = 0f;
            if (body == null || string.IsNullOrEmpty(resourceName) || ResourceMap.Instance == null)
                return false;

            // KSP's ResourceMap.GetAbundance expects Latitude/Longitude in degrees and returns [0..1].
            AbundanceRequest request = new AbundanceRequest
            {
                BodyId = body.flightGlobalsIndex,
                ResourceName = resourceName,
                ResourceType = harvestType,
                Latitude = latDeg,
                Longitude = NormalizeLongitude(lonDeg),
                Altitude = 0.0,
                CheckForLock = true
            };

            float rawFraction = ResourceMap.Instance.GetAbundance(request);
            if (float.IsNaN(rawFraction) || float.IsInfinity(rawFraction))
                rawFraction = 0f;

            abundancePercent = Mathf.Clamp(rawFraction * 100f, 0f, 100f);
            return true;
        }

        /// <summary>
        /// Analytic ray-sphere intersection returning the nearest forward surface hit point.
        /// Used in ScaledSpace so Map-View clicking never depends on Unity mesh colliders.
        /// </summary>
        public static bool TryIntersectSphere(
            Vector3d rayOrigin,
            Vector3d rayDirNormalized,
            Vector3d sphereCenter,
            double sphereRadius,
            out Vector3d hitPoint)
        {
            hitPoint = Vector3d.zero;
            if (sphereRadius <= 0.0)
                return false;

            Vector3d oc = rayOrigin - sphereCenter;
            double b = Vector3d.Dot(oc, rayDirNormalized);
            double c = oc.sqrMagnitude - (sphereRadius * sphereRadius);
            double discriminant = (b * b) - c;
            if (discriminant < 0.0)
                return false;

            double sqrtD = Math.Sqrt(discriminant);
            double t = -b - sqrtD;
            if (t <= 0.0)
                t = -b + sqrtD;
            if (t <= 0.0)
                return false;

            hitPoint = rayOrigin + rayDirNormalized * t;
            return true;
        }

        /// <summary>
        /// Converts a Map-View / Tracking Station screen click into surface latitude, longitude, and altitude
        /// on the specified celestial body.
        /// </summary>
        public static bool TryScreenPointToBodySurface(
            Camera mapCam,
            Vector2 screenPos,
            CelestialBody body,
            out double latDeg,
            out double lonDeg,
            out double altMeters)
        {
            latDeg = 0.0;
            lonDeg = 0.0;
            altMeters = 0.0;

            if (mapCam == null || body == null)
                return false;

            Ray ray = mapCam.ScreenPointToRay(screenPos);
            Vector3d origin = ray.origin;
            Vector3d dir = ((Vector3d)ray.direction).normalized;

            Vector3d bodyScaled = ScaledSpace.LocalToScaledSpace(body.position);
            double scaledRadius = body.Radius * ScaledSpace.InverseScaleFactor;

            Vector3d hitScaled;
            if (!TryIntersectSphere(origin, dir, bodyScaled, scaledRadius, out hitScaled))
                return false;

            Vector3d worldHit = ScaledSpace.ScaledToLocalSpace((Vector3)hitScaled);
            latDeg = body.GetLatitude(worldHit);
            lonDeg = NormalizeLongitude(body.GetLongitude(worldHit));

            if (body.pqsController != null)
            {
                double terrainAlt = body.TerrainAltitude(latDeg, lonDeg);
                altMeters = body.ocean ? Math.Max(0.0, terrainAlt) : terrainAlt;
            }
            else
            {
                altMeters = 0.0;
            }

            return !double.IsNaN(latDeg) && !double.IsNaN(lonDeg);
        }

        /// <summary>
        /// Wraps any longitude angle into the standard [-180, 180] degree range.
        /// </summary>
        public static double NormalizeLongitude(double lonDeg)
        {
            if (double.IsNaN(lonDeg) || double.IsInfinity(lonDeg))
                return 0.0;

            double wrapped = ((lonDeg + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
            if (wrapped == -180.0 && lonDeg > 0.0)
                return 180.0;
            return wrapped;
        }
    }
}
