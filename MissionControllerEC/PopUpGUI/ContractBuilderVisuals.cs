using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Cached procedural aerospace icons, MCE3 masthead emblem lookup, and live celestial-body +
    /// orbit preview textures for <see cref="ContractBuilderWindow"/>.
    /// Zero per-frame allocations once generated.
    /// </summary>
    internal static class ContractBuilderVisuals
    {
        private static readonly Dictionary<string, Texture2D> IconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static Texture2D mceEmblem;
        private static bool emblemSearched;

        private static Texture2D planetPreviewTex;
        private static int lastBodyIdx = -1;
        private static bool lastShowOrbit;
        private static double lastApoMeters = -1;
        private static double lastIncDeg = -999;

        private static readonly Color BgTile = new Color(0.08f, 0.11f, 0.15f, 1f);
        private static readonly Color BorderTile = new Color(0.24f, 0.34f, 0.46f, 1f);
        private static readonly Color CyanGlow = new Color(0.32f, 0.85f, 1f, 1f);
        private static readonly Color GoldAccent = new Color(1f, 0.80f, 0.25f, 1f);
        private static readonly Color EmeraldAccent = new Color(0.38f, 0.92f, 0.56f, 1f);
        private static readonly Color SlateAccent = new Color(0.76f, 0.84f, 0.94f, 1f);

        internal static Texture2D GetMceEmblem()
        {
            if (emblemSearched)
                return mceEmblem;

            emblemSearched = true;
            if (GameDatabase.Instance != null)
            {
                mceEmblem = GameDatabase.Instance.GetTexture("Missioncontroller/PluginData/MCEStockToolbar", false)
                         ?? GameDatabase.Instance.GetTexture("Missioncontroller/Agencies/MainIngameLogoHead", false);
            }

            if (mceEmblem == null)
                mceEmblem = BuildComSatIcon();

            return mceEmblem;
        }

        internal static Texture2D GetMissionIcon(string id)
        {
            string key = string.IsNullOrEmpty(id) ? "Custom" : id;
            Texture2D cached;
            if (IconCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            Texture2D created;
            if (string.Equals(key, "ComSat", StringComparison.OrdinalIgnoreCase))
                created = BuildComSatIcon();
            else if (string.Equals(key, "LandingOrbit", StringComparison.OrdinalIgnoreCase))
                created = BuildLandingOrbitIcon();
            else if (string.Equals(key, "SpaceStation", StringComparison.OrdinalIgnoreCase))
                created = BuildSpaceStationIcon();
            else if (string.Equals(key, "CrewTransfer", StringComparison.OrdinalIgnoreCase))
                created = BuildCrewTransferIcon();
            else if (string.Equals(key, "ResourceSupply", StringComparison.OrdinalIgnoreCase))
                created = BuildSupplyIcon();
            else if (string.Equals(key, "SampleReturn", StringComparison.OrdinalIgnoreCase))
                created = BuildSampleReturnIcon();
            else if (string.Equals(key, "ContractFilters", StringComparison.OrdinalIgnoreCase))
                created = BuildFiltersIcon();
            else
                created = BuildGenericContractIcon();

            IconCache[key] = created;
            return created;
        }

        internal static Texture2D GetBodyPreviewTexture(CelestialBody body, bool showOrbit, double apoMeters, double incDeg)
        {
            int bodyIdx = body != null ? body.flightGlobalsIndex : 1;
            if (planetPreviewTex != null &&
                lastBodyIdx == bodyIdx &&
                lastShowOrbit == showOrbit &&
                Math.Abs(lastApoMeters - apoMeters) < 100.0 &&
                Math.Abs(lastIncDeg - incDeg) < 0.2)
            {
                return planetPreviewTex;
            }

            const int w = 112;
            const int h = 88;
            if (planetPreviewTex == null)
            {
                planetPreviewTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                planetPreviewTex.wrapMode = TextureWrapMode.Clamp;
            }

            lastBodyIdx = bodyIdx;
            lastShowOrbit = showOrbit;
            lastApoMeters = apoMeters;
            lastIncDeg = incDeg;

            Color primary;
            Color secondary;
            Color rim;
            ResolveBodyPalette(body, out primary, out secondary, out rim);

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float radius = showOrbit ? 18.5f : 27f;

            // Normalized orbit radius factor & tilt
            float orbitFactor = 1.6f;
            if (showOrbit && body != null && body.Radius > 0)
            {
                double altRatio = Math.Max(0.05, apoMeters / Math.Max(100000.0, body.Radius));
                orbitFactor = Mathf.Clamp(1.38f + (float)Math.Log10(1.0 + altRatio * 3.0) * 1.1f, 1.35f, 2.35f);
            }

            float semiMajor = radius * orbitFactor;
            float semiMinor = semiMajor * 0.44f;
            float tiltRad = (float)(-incDeg * Mathf.Deg2Rad * 0.65);
            float cosT = Mathf.Cos(tiltRad);
            float sinT = Mathf.Sin(tiltRad);

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color col = new Color(0.03f, 0.045f, 0.07f, 1f);

                    // Subtle corner star dots (deterministic hash)
                    int hash = ((x * 73856093) ^ (y * 19349663)) & 1023;
                    if (hash == 7)
                        col = new Color(0.55f, 0.62f, 0.72f, 1f);
                    else if (hash == 91)
                        col = new Color(0.32f, 0.38f, 0.48f, 1f);

                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // Back half of orbit ring (behind planet)
                    bool behindOrbit = false;
                    bool frontOrbit = false;
                    if (showOrbit)
                    {
                        float rx = dx * cosT + dy * sinT;
                        float ry = -dx * sinT + dy * cosT;
                        float ellDist = Mathf.Sqrt((rx * rx) / (semiMajor * semiMajor) + (ry * ry) / (semiMinor * semiMinor));
                        if (Mathf.Abs(ellDist - 1.0f) < 0.055f)
                        {
                            if (ry > 0f) behindOrbit = true;
                            else frontOrbit = true;
                        }
                    }

                    if (behindOrbit)
                        col = Color.Lerp(col, CyanGlow, 0.45f);

                    // Atmosphere outer glow
                    if (body != null && body.atmosphere && dist >= radius - 1f && dist < radius + 5.5f)
                    {
                        float halo = 1f - ((dist - (radius - 1f)) / 6.5f);
                        col = Color.Lerp(col, rim, Mathf.Clamp01(halo) * 0.50f);
                    }

                    // Shaded planet disc
                    if (dist <= radius)
                    {
                        float nx = dx / radius;
                        float ny = dy / radius;
                        float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));
                        float light = Mathf.Clamp01(nx * -0.45f + ny * 0.45f + nz * 0.76f) * 0.85f + 0.15f;

                        // Surface noise pattern
                        float band = Mathf.Sin((ny * 6.5f) + (nx * 2.2f)) * 0.5f + 0.5f;
                        float spot = Mathf.Sin(nx * 9.0f + 1.2f) * Mathf.Cos(ny * 8.0f - 0.6f);
                        Color surf = Color.Lerp(primary, secondary, Mathf.Clamp01(band * 0.6f + spot * 0.4f));

                        // Polar ice cap hint for Kerbin / Duna / Eeloo
                        if (body != null && (body.flightGlobalsIndex == 1 || body.flightGlobalsIndex == 6) && Mathf.Abs(ny) > 0.78f)
                            surf = Color.Lerp(surf, new Color(0.92f, 0.96f, 1f, 1f), 0.75f);

                        col = surf * light;
                        col.a = 1f;

                        if (dist > radius - 1.5f)
                            col = Color.Lerp(col, rim, 0.45f);
                    }

                    if (frontOrbit)
                        col = Color.Lerp(col, CyanGlow, 0.90f);

                    // Satellite marker on front arc
                    if (showOrbit)
                    {
                        float satAngle = -0.55f;
                        float sx = semiMajor * Mathf.Cos(satAngle);
                        float sy = semiMinor * Mathf.Sin(satAngle);
                        float wx = cx + (sx * cosT - sy * sinT);
                        float wy = cy + (sx * sinT + sy * cosT);
                        float sDist = Mathf.Sqrt((x - wx) * (x - wx) + (y - wy) * (y - wy));
                        if (sDist < 2.6f)
                            col = GoldAccent;
                    }

                    // Subtle border
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                        col = BorderTile;

                    pixels[y * w + x] = col;
                }
            }

            planetPreviewTex.SetPixels(pixels);
            planetPreviewTex.Apply();
            return planetPreviewTex;
        }

        private static void ResolveBodyPalette(CelestialBody body, out Color primary, out Color secondary, out Color rim)
        {
            if (body == null)
            {
                primary = new Color(0.14f, 0.42f, 0.78f, 1f);
                secondary = new Color(0.24f, 0.64f, 0.34f, 1f);
                rim = CyanGlow;
                return;
            }

            string n = body.bodyName ?? string.Empty;
            if (n.IndexOf("Kerbin", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.11f, 0.39f, 0.76f, 1f);
                secondary = new Color(0.24f, 0.62f, 0.30f, 1f);
                rim = new Color(0.45f, 0.82f, 1f, 1f);
            }
            else if (n.IndexOf("Mun", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.46f, 0.48f, 0.52f, 1f);
                secondary = new Color(0.62f, 0.64f, 0.68f, 1f);
                rim = new Color(0.75f, 0.78f, 0.82f, 1f);
            }
            else if (n.IndexOf("Minmus", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.42f, 0.82f, 0.68f, 1f);
                secondary = new Color(0.66f, 0.94f, 0.82f, 1f);
                rim = new Color(0.72f, 1f, 0.88f, 1f);
            }
            else if (n.IndexOf("Duna", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.72f, 0.30f, 0.16f, 1f);
                secondary = new Color(0.86f, 0.46f, 0.24f, 1f);
                rim = new Color(0.95f, 0.58f, 0.36f, 1f);
            }
            else if (n.IndexOf("Eve", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.45f, 0.24f, 0.64f, 1f);
                secondary = new Color(0.64f, 0.42f, 0.84f, 1f);
                rim = new Color(0.78f, 0.54f, 1f, 1f);
            }
            else if (n.IndexOf("Jool", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.20f, 0.58f, 0.28f, 1f);
                secondary = new Color(0.44f, 0.82f, 0.38f, 1f);
                rim = EmeraldAccent;
            }
            else if (n.IndexOf("Laythe", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                primary = new Color(0.14f, 0.45f, 0.72f, 1f);
                secondary = new Color(0.62f, 0.60f, 0.44f, 1f);
                rim = CyanGlow;
            }
            else
            {
                Color c = body.orbitDriver != null && body.orbitDriver.orbitColor != Color.clear
                    ? body.orbitDriver.orbitColor
                    : new Color(0.55f, 0.58f, 0.65f, 1f);
                primary = Color.Lerp(c, Color.gray, 0.35f);
                secondary = Color.Lerp(c, Color.white, 0.25f);
                rim = Color.Lerp(c, Color.white, 0.5f);
                primary.a = secondary.a = rim.a = 1f;
            }
        }

        private static Texture2D CreateIconCanvas(out Color[] pixels)
        {
            const int s = 40;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            pixels = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool edge = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                    pixels[y * s + x] = edge ? BorderTile : BgTile;
                }
            }
            return tex;
        }

        private static void DrawDisc(Color[] p, int s, float cx, float cy, float r, Color col)
        {
            for (int y = 1; y < s - 1; y++)
            {
                for (int x = 1; x < s - 1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= r)
                        p[y * s + x] = col;
                }
            }
        }

        private static void DrawRect(Color[] p, int s, int x0, int y0, int w, int h, Color col)
        {
            for (int y = Math.Max(1, y0); y < Math.Min(s - 1, y0 + h); y++)
                for (int x = Math.Max(1, x0); x < Math.Min(s - 1, x0 + w); x++)
                    p[y * s + x] = col;
        }

        private static void DrawRing(Color[] p, int s, float cx, float cy, float rx, float ry, float tiltDeg, Color col)
        {
            float rad = tiltDeg * Mathf.Deg2Rad;
            float cosT = Mathf.Cos(rad);
            float sinT = Mathf.Sin(rad);
            for (int y = 1; y < s - 1; y++)
            {
                for (int x = 1; x < s - 1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float ax = dx * cosT + dy * sinT;
                    float ay = -dx * sinT + dy * cosT;
                    float e = Mathf.Sqrt((ax * ax) / (rx * rx) + (ay * ay) / (ry * ry));
                    if (Mathf.Abs(e - 1f) < 0.11f)
                        p[y * s + x] = col;
                }
            }
        }

        private static Texture2D BuildComSatIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRing(p, s, 20f, 20f, 15f, 6.5f, -26f, CyanGlow);
            DrawDisc(p, s, 20f, 20f, 8.5f, new Color(0.20f, 0.50f, 0.85f, 1f));
            DrawDisc(p, s, 32f, 14f, 3.2f, GoldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildLandingOrbitIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawDisc(p, s, 20f, -4f, 18f, new Color(0.55f, 0.58f, 0.65f, 1f));
            DrawRect(p, s, 17, 17, 6, 7, SlateAccent);
            DrawRect(p, s, 18, 24, 4, 3, GoldAccent);
            DrawRect(p, s, 14, 15, 3, 2, CyanGlow);
            DrawRect(p, s, 23, 15, 3, 2, CyanGlow);
            DrawRect(p, s, 19, 29, 2, 6, GoldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSpaceStationIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRect(p, s, 8, 19, 24, 3, SlateAccent);
            DrawRect(p, s, 17, 13, 6, 14, GoldAccent);
            DrawRect(p, s, 6, 10, 5, 20, CyanGlow);
            DrawRect(p, s, 29, 10, 5, 20, CyanGlow);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCrewTransferIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawDisc(p, s, 13f, 25f, 4f, GoldAccent);
            DrawRect(p, s, 9, 13, 8, 7, GoldAccent);
            DrawDisc(p, s, 27f, 25f, 4f, CyanGlow);
            DrawRect(p, s, 23, 13, 8, 7, CyanGlow);
            DrawRect(p, s, 14, 8, 12, 2, EmeraldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSupplyIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRect(p, s, 12, 8, 16, 24, SlateAccent);
            DrawRect(p, s, 14, 10, 12, 11, EmeraldAccent);
            DrawRect(p, s, 15, 24, 10, 5, GoldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildFiltersIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRect(p, s, 9, 27, 22, 3, CyanGlow);
            DrawRect(p, s, 9, 19, 22, 3, SlateAccent);
            DrawRect(p, s, 9, 11, 22, 3, GoldAccent);
            DrawDisc(p, s, 24f, 28f, 3.5f, EmeraldAccent);
            DrawDisc(p, s, 14f, 20f, 3.5f, EmeraldAccent);
            DrawDisc(p, s, 27f, 12f, 3.5f, EmeraldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSampleReturnIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawDisc(p, s, 20f, -4f, 17f, new Color(0.55f, 0.58f, 0.65f, 1f));
            DrawRect(p, s, 14, 15, 12, 8, GoldAccent);
            DrawRect(p, s, 16, 23, 8, 4, SlateAccent);
            DrawRect(p, s, 19, 28, 2, 7, EmeraldAccent);
            DrawRect(p, s, 17, 32, 6, 2, EmeraldAccent);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildGenericContractIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRect(p, s, 10, 8, 20, 24, SlateAccent);
            DrawRect(p, s, 13, 25, 14, 3, CyanGlow);
            DrawRect(p, s, 13, 19, 14, 2, BgTile);
            DrawRect(p, s, 13, 14, 10, 2, BgTile);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }
    }
}
