using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Pure math, planet-pack scaling, and camera-occlusion safeguards for
    /// Orbital Scan Zones and Surface Survey Landing Zones.
    ///
    /// Why a separate static helper:
    /// Keeps geometric checks (planet occlusion, slope sampling, body-radius line
    /// scaling, and progression body selection) small, readable, and decoupled from
    /// MonoBehaviour rendering or ContractParameter persistence.
    /// </summary>
    public static class ScanZoneMath
    {
        public const double KerbinReferenceRadiusMeters = 600000.0;
        public const double DefaultMaxLandingSlopeDeg = 15.0;
        public const double SlopeSampleStepMeters = 20.0;

        /// <summary>
        /// Returns true when the line of sight from camPos to targetPos passes through
        /// the celestial body sphere (with a 0.995 radius margin so surface markers on
        /// the near hemisphere never self-occlude).
        /// </summary>
        public static bool IsOccludedByBody(Vector3d camPos, Vector3d targetPos, Vector3d bodyPos, double bodyRadius)
        {
            if (bodyRadius <= 0.0)
                return false;

            Vector3d ray = targetPos - camPos;
            double dist = ray.magnitude;
            if (dist < 1e-6)
                return false;

            Vector3d dir = ray / dist;
            Vector3d toBody = bodyPos - camPos;
            double proj = Vector3d.Dot(toBody, dir);

            // Sphere center is behind the camera or beyond the target point.
            if (proj <= 0.0 || proj >= dist)
                return false;

            double rMargin = bodyRadius * 0.995;
            double perpSq = toBody.sqrMagnitude - (proj * proj);
            return perpSq < (rMargin * rMargin);
        }

        /// <summary>
        /// Scales Map-View / 3D LineRenderer widths proportionally to body.Radius so
        /// rings remain crisp on tiny moons (Gilly) and giant worlds (Jool / RSS).
        /// </summary>
        public static float GetScaledLineWidth(double bodyRadius, float baseWidth)
        {
            float scale = Mathf.Clamp((float)(bodyRadius / KerbinReferenceRadiusMeters), 0.35f, 3.0f);
            return baseWidth * scale;
        }

        /// <summary>
        /// Scales atmospheric scan/entry thresholds dynamically to the target planet's
        /// atmosphere depth instead of using hardcoded Kerbin altitudes (e.g. 25,000 m).
        /// </summary>
        public static double GetAtmosphereThreshold(CelestialBody body)
        {
            if (body == null || !body.atmosphere)
                return 0.0;
            return body.atmosphereDepth * 0.35;
        }

        /// <summary>
        /// Evaluates 4-point terrain altitude samples (N/S/E/W at sampleStepMeters) and
        /// returns true when the combined terrain slope is within maxSlopeDeg (&lt;= 15 deg).
        /// </summary>
        public static bool IsSlopeAcceptable(
            double altN,
            double altS,
            double altE,
            double altW,
            double sampleStepMeters = SlopeSampleStepMeters,
            double maxSlopeDeg = DefaultMaxLandingSlopeDeg)
        {
            if (sampleStepMeters <= 0.0)
                return false;

            double span = 2.0 * sampleStepMeters;
            double gradNS = (altN - altS) / span;
            double gradEW = (altE - altW) / span;
            double gradMag = Math.Sqrt((gradNS * gradNS) + (gradEW * gradEW));
            double slopeDeg = Math.Atan(gradMag) * (180.0 / Math.PI);
            return slopeDeg <= maxSlopeDeg;
        }

        /// <summary>
        /// Wraps an angle in degrees into [0, 360).
        /// </summary>
        public static double NormalizeAngle360(double deg)
        {
            double wrapped = deg % 360.0;
            return wrapped < 0.0 ? wrapped + 360.0 : wrapped;
        }

        /// <summary>
        /// Returns the absolute shortest angular distance in degrees [0, 180] between two angles.
        /// </summary>
        public static double ShortestAngularDistanceDeg(double aDeg, double bDeg)
        {
            double diff = ((aDeg - bDeg + 540.0) % 360.0) - 180.0;
            return Math.Abs(diff);
        }

        /// <summary>
        /// Selects a progression-appropriate CelestialBody from reachedBodies /
        /// FlightGlobals.Bodies without hardcoding stock body names.
        /// </summary>
        public static CelestialBody PickProgressionBody(
            List<CelestialBody> reachedBodies,
            bool requireSolidSurface,
            bool preferNonHome = true)
        {
            List<CelestialBody> candidates = new List<CelestialBody>();

            if (reachedBodies != null)
            {
                for (int i = 0; i < reachedBodies.Count; i++)
                {
                    CelestialBody b = reachedBodies[i];
                    if (IsValidScanBody(b, requireSolidSurface))
                        candidates.Add(b);
                }
            }

            // Fallback to FlightGlobals.Bodies if Contract.GetBodies_Reached yielded none.
            if (candidates.Count == 0 && FlightGlobals.Bodies != null)
            {
                for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
                {
                    CelestialBody b = FlightGlobals.Bodies[i];
                    if (IsValidScanBody(b, requireSolidSurface))
                        candidates.Add(b);
                }
            }

            if (candidates.Count == 0)
                return null;

            if (preferNonHome && candidates.Count > 1 && Planetarium.fetch != null && Planetarium.fetch.Home != null)
            {
                List<CelestialBody> nonHome = new List<CelestialBody>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i] != Planetarium.fetch.Home)
                        nonHome.Add(candidates[i]);
                }
                if (nonHome.Count > 0)
                    return nonHome[UnityEngine.Random.Range(0, nonHome.Count)];
            }

            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        private static bool IsValidScanBody(CelestialBody body, bool requireSolidSurface)
        {
            if (body == null)
                return false;
            // Exclude the Sun unless specifically supported.
            if (Planetarium.fetch != null && body == Planetarium.fetch.Sun)
                return false;
            if (requireSolidSurface && !body.hasSolidSurface)
                return false;
            return true;
        }
    }
}
