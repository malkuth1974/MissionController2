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

        private static readonly Color KspBgTile = new Color(0.18f, 0.19f, 0.21f, 1f);
        private static readonly Color KspBorderTile = new Color(0.11f, 0.12f, 0.13f, 1f);
        private static readonly Color BevelLight = new Color(0.38f, 0.40f, 0.43f, 1f);
        private static readonly Color BevelDark = new Color(0.08f, 0.09f, 0.10f, 1f);
        private static readonly Color KspCyanGlow = new Color(0.76f, 0.87f, 0.95f, 1f);
        private static readonly Color KspGoldAccent = new Color(0.88f, 0.68f, 0.28f, 1f);
        private static readonly Color KspEmeraldAccent = new Color(0.48f, 0.78f, 0.42f, 1f);
        private static readonly Color KspSlateAccent = new Color(0.90f, 0.91f, 0.93f, 1f);

        private static readonly Color ClassicBgTile = new Color(0.08f, 0.11f, 0.15f, 1f);
        private static readonly Color ClassicBorderTile = new Color(0.24f, 0.34f, 0.46f, 1f);
        private static readonly Color ClassicCyanGlow = new Color(0.32f, 0.85f, 1f, 1f);
        private static readonly Color ClassicGoldAccent = new Color(1f, 0.80f, 0.25f, 1f);
        private static readonly Color ClassicEmeraldAccent = new Color(0.38f, 0.92f, 0.56f, 1f);
        private static readonly Color ClassicSlateAccent = new Color(0.76f, 0.84f, 0.94f, 1f);

        private static MceUiTheme lastTheme = MceUiTheme.AiCodedUi;
        private static MceUiTheme? fallbackTheme;

        // Reads the active theme from KSP's Difficulty Settings node when a game is loaded,
        // or falls back to the cached in-memory selection before a save is loaded.
        internal static MceUiTheme CurrentUiTheme
        {
            get
            {
                MCE_UIThemeSettings s = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_UIThemeSettings>();
                if (s != null)
                    return s.GetActiveTheme();
                return fallbackTheme ?? MceUiTheme.AiCodedUi;
            }
        }

        // Updates both the Difficulty Settings node and fallback cache, then clears cached icons if the theme changed.
        internal static void SetUiTheme(MceUiTheme theme)
        {
            fallbackTheme = theme;
            MCE_UIThemeSettings s = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_UIThemeSettings>();
            if (s != null)
                s.SetActiveTheme(theme);
            EnsureThemeCache();
        }

        // Renders the 2-card UI theme picker shared by Dossier, HAB Stage Recovery, and Flight Revert.
        internal static void DrawUiThemeSelector(GUIStyle boxStyle, GUIStyle titleStyle, GUIStyle mutedStyle, GUIStyle activeBtnStyle)
        {
            MceUiTheme current = CurrentUiTheme;

            DrawThemeOptionCard(
                "AI Coded UI (Default)",
                "Sleek dark-slate MCE3 HUD windows, crisp bordered cards, and neon-cyan icon accents.",
                current == MceUiTheme.AiCodedUi,
                () => SetUiTheme(MceUiTheme.AiCodedUi),
                boxStyle, titleStyle, mutedStyle, activeBtnStyle);

            GUILayout.Space(4f);

            DrawThemeOptionCard(
                "Vanilla KSP UI",
                "Native KSP HighLogic.Skin window/box colors with KSP charcoal-gray beveled icons & transparent header buttons.",
                current == MceUiTheme.VanillaKspUi,
                () => SetUiTheme(MceUiTheme.VanillaKspUi),
                boxStyle, titleStyle, mutedStyle, activeBtnStyle);
        }

        private static void DrawThemeOptionCard(
            string title,
            string desc,
            bool isSelected,
            Action onSelect,
            GUIStyle boxStyle,
            GUIStyle titleStyle,
            GUIStyle mutedStyle,
            GUIStyle activeBtnStyle)
        {
            using (new GUILayout.VerticalScope(boxStyle))
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(title, titleStyle);
                    GUILayout.FlexibleSpace();
                    GUIStyle btnStyle = isSelected ? activeBtnStyle : GUI.skin.button;
                    if (GUILayout.Button(isSelected ? "Active" : "Select", btnStyle, GUILayout.Width(90f), GUILayout.Height(24f)))
                        onSelect?.Invoke();
                }
                GUILayout.Space(2f);
                GUILayout.Label(desc, mutedStyle);
            }
        }

        // Destroys cached procedural icon textures when the active theme changes so they regenerate in the new palette.
        private static void EnsureThemeCache()
        {
            MceUiTheme current = CurrentUiTheme;
            if (current == lastTheme)
                return;

            lastTheme = current;
            foreach (Texture2D tex in IconCache.Values)
            {
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            }
            IconCache.Clear();
        }

        private static Color BgTile => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspBgTile : ClassicBgTile;
        private static Color BorderTile => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspBorderTile : ClassicBorderTile;
        private static Color CyanGlow => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspCyanGlow : ClassicCyanGlow;
        private static Color GoldAccent => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspGoldAccent : ClassicGoldAccent;
        private static Color EmeraldAccent => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspEmeraldAccent : ClassicEmeraldAccent;
        private static Color SlateAccent => CurrentUiTheme == MceUiTheme.VanillaKspUi ? KspSlateAccent : ClassicSlateAccent;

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
            EnsureThemeCache();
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
            else if (string.Equals(key, "ModularMission", StringComparison.OrdinalIgnoreCase))
                created = BuildModularIcon();
            else if (string.Equals(key, "ContractFilters", StringComparison.OrdinalIgnoreCase))
                created = BuildFiltersIcon(false);
            else
                created = BuildGenericContractIcon(false);

            IconCache[key] = created;
            return created;
        }

        internal static Texture2D GetHeaderButtonIcon(string id)
        {
            EnsureThemeCache();
            string key = "hdr_" + (string.IsNullOrEmpty(id) ? "Custom" : id);
            Texture2D cached;
            if (IconCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            bool transparent = CurrentUiTheme == MceUiTheme.VanillaKspUi;
            Texture2D src;
            if (string.Equals(id, "ContractFilters", StringComparison.OrdinalIgnoreCase))
                src = BuildFiltersIcon(transparent);
            else if (string.Equals(id, "Extensions", StringComparison.OrdinalIgnoreCase))
                src = BuildExtensionsPlaceholderIcon(transparent);
            else
                src = BuildGenericContractIcon(transparent);
            Texture2D scaled = DownscaleTexture(src, 22, 22);
            UnityEngine.Object.Destroy(src);
            IconCache[key] = scaled;
            return scaled;
        }

        private static Texture2D DownscaleTexture(Texture2D src, int targetW, int targetH)
        {
            Texture2D dst = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
            dst.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < targetH; y++)
            {
                float v = (y + 0.5f) / targetH;
                for (int x = 0; x < targetW; x++)
                {
                    float u = (x + 0.5f) / targetW;
                    dst.SetPixel(x, y, src.GetPixelBilinear(u, v));
                }
            }
            dst.Apply();
            return dst;
        }

        internal static void DrawAnimatedBodyPreview(Rect previewSlot, CelestialBody body, bool showOrbit, double apoMeters, double incDeg)
        {
            Texture2D preview = GetBodyPreviewTexture(body, showOrbit, apoMeters, incDeg);
            if (preview != null)
                GUI.DrawTexture(previewSlot, preview, ScaleMode.ScaleToFit);

            if (Event.current.type != EventType.Repaint)
                return;

            const float w = 112f;
            const float h = 88f;
            float cx = previewSlot.x + previewSlot.width * 0.5f;
            float cy = previewSlot.y + previewSlot.height * 0.5f;
            float scaleX = previewSlot.width / w;
            float scaleY = previewSlot.height / h;

            if (showOrbit)
            {
                float radius = 18.5f;
                float orbitFactor = ComputeOrbitFactor(body, apoMeters);
                float semiMajor = radius * orbitFactor;
                float semiMinor = semiMajor * 0.44f;
                float tiltRad = (float)(-incDeg * Mathf.Deg2Rad * 0.65);
                float cosT = Mathf.Cos(tiltRad);
                float sinT = Mathf.Sin(tiltRad);

                float satAngle = -Time.unscaledTime * 1.15f;
                float sx = semiMajor * Mathf.Cos(satAngle);
                float sy = semiMinor * Mathf.Sin(satAngle);
                float dxTex = sx * cosT - sy * sinT;
                float dyTex = sx * sinT + sy * cosT;

                // Planet disc occlusion when satellite passes behind the back arc (sy > 0 in texture coords).
                float distToCenter = Mathf.Sqrt(dxTex * dxTex + dyTex * dyTex);
                bool occluded = sy > 0f && distToCenter < radius;
                if (!occluded)
                {
                    Vector2 satPos = new Vector2(cx + dxTex * scaleX, cy - dyTex * scaleY);
                    float pulsePhase = (Time.unscaledTime * 1.4f) % 1f;
                    float ringSize = Mathf.Lerp(8f, 20f, pulsePhase);
                    Color ringCol = new Color(CyanGlow.r, CyanGlow.g, CyanGlow.b, (1f - pulsePhase) * 0.65f);
                    MceUiThemeKit.DrawGlowRing(satPos, ringSize, ringCol);
                    MceUiThemeKit.DrawGlowDot(satPos, 7.5f, GoldAccent);
                }
            }
            else
            {
                // Subtle surface landing beacon pulse on sunlit hemisphere
                Vector2 beaconPos = new Vector2(cx - 7f * scaleX, cy - 5f * scaleY);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.0f);
                MceUiThemeKit.DrawGlowRing(beaconPos, Mathf.Lerp(10f, 17f, pulse), new Color(EmeraldAccent.r, EmeraldAccent.g, EmeraldAccent.b, (1f - pulse * 0.55f) * 0.70f));
                MceUiThemeKit.DrawGlowDot(beaconPos, 5.5f, EmeraldAccent);
            }
        }

        private static float ComputeOrbitFactor(CelestialBody body, double apoMeters)
        {
            if (body != null && body.Radius > 0)
            {
                double altRatio = Math.Max(0.05, apoMeters / Math.Max(100000.0, body.Radius));
                return Mathf.Clamp(1.38f + (float)Math.Log10(1.0 + altRatio * 3.0) * 1.1f, 1.35f, 2.35f);
            }
            return 1.6f;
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
            float orbitFactor = showOrbit ? ComputeOrbitFactor(body, apoMeters) : 1.6f;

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

        private static Texture2D CreateIconCanvas(out Color[] pixels, bool transparent = false)
        {
            const int s = 40;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            pixels = new Color[s * s];
            if (transparent)
                return tex;

            bool kspBevel = CurrentUiTheme == MceUiTheme.VanillaKspUi;
            for (int y = 0; y < s; y++)
            {
                float grad = kspBevel ? Mathf.Lerp(-0.025f, 0.03f, y / (float)(s - 1)) : 0f;
                Color fill = new Color(
                    Mathf.Clamp01(BgTile.r + grad),
                    Mathf.Clamp01(BgTile.g + grad),
                    Mathf.Clamp01(BgTile.b + grad),
                    1f);

                for (int x = 0; x < s; x++)
                {
                    if (x == 0 || y == 0 || x == s - 1 || y == s - 1)
                        pixels[y * s + x] = BorderTile;
                    else if (kspBevel && (y == s - 2 || x == 1))
                        pixels[y * s + x] = BevelLight;
                    else if (kspBevel && (y == 1 || x == s - 2))
                        pixels[y * s + x] = BevelDark;
                    else
                        pixels[y * s + x] = fill;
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

        private static Texture2D BuildFiltersIcon(bool transparent = false)
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p, transparent);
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

        private static Texture2D BuildModularIcon()
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p);
            DrawRect(p, s, 9, 22, 10, 9, SlateAccent);
            DrawRect(p, s, 21, 22, 10, 9, GoldAccent);
            DrawRect(p, s, 15, 10, 10, 9, EmeraldAccent);
            DrawRect(p, s, 19, 25, 2, 3, CyanGlow);
            DrawRect(p, s, 19, 19, 2, 3, CyanGlow);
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

        private static Texture2D BuildExtensionsPlaceholderIcon(bool transparent = false)
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p, transparent);
            Color mutedLight = new Color(0.58f, 0.62f, 0.68f, 0.80f);
            Color mutedMid = new Color(0.42f, 0.46f, 0.52f, 0.75f);
            DrawRect(p, s, 9, 22, 10, 9, mutedLight);
            DrawRect(p, s, 21, 22, 10, 9, mutedMid);
            DrawRect(p, s, 15, 10, 10, 9, mutedMid);
            DrawRect(p, s, 19, 25, 2, 3, mutedLight);
            DrawRect(p, s, 19, 19, 2, 3, mutedLight);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildGenericContractIcon(bool transparent = false)
        {
            const int s = 40;
            Color[] p;
            Texture2D tex = CreateIconCanvas(out p, transparent);
            DrawRect(p, s, 10, 8, 20, 24, SlateAccent);
            DrawRect(p, s, 13, 25, 14, 3, GoldAccent);
            DrawRect(p, s, 13, 19, 14, 2, BevelDark);
            DrawRect(p, s, 13, 14, 10, 2, BevelDark);
            tex.SetPixels(p);
            tex.Apply();
            return tex;
        }
    }
}
