using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Semantic status indicator icons rendered in the Dossier status card and pinned payout strip.
    /// </summary>
    internal enum DossierStatusIcon
    {
        Ready = 0,
        Active = 1,
        Warning = 2,
        CheckOk = 3,
        CheckFail = 4
    }

    /// <summary>
    /// Generates and caches theme-adapted procedural 18x18 and 20x20 Texture2D icons for
    /// <see cref="ContractBuilderWindow"/> and <see cref="ContractBuilderModularUI"/> with zero external PNGs.
    /// Created once per theme in InitStyles() and disposed cleanly on window destroy.
    /// </summary>
    internal sealed class ContractBuilderIconSet : IDisposable
    {
        private readonly struct IconPalette
        {
            public readonly Color Primary;
            public readonly Color Secondary;
            public readonly Color Accent;
            public readonly Color Success;
            public readonly Color Warning;
            public readonly Color PlanetBlue;
            public readonly Color Slate;
            public readonly Color White;
            public readonly Color Outline;
            public readonly bool UseOutline;

            public IconPalette(MceUiTheme theme)
            {
                bool vanilla = theme == MceUiTheme.VanillaKspUi;
                UseOutline = vanilla;
                Outline = new Color(0.06f, 0.07f, 0.09f, 0.72f);

                if (vanilla)
                {
                    Primary = new Color(0.62f, 0.86f, 0.98f, 1f);
                    Secondary = new Color(0.84f, 0.88f, 0.93f, 1f);
                    Accent = new Color(0.96f, 0.76f, 0.28f, 1f);
                    Success = new Color(0.46f, 0.88f, 0.48f, 1f);
                    Warning = new Color(1.00f, 0.56f, 0.30f, 1f);
                    PlanetBlue = new Color(0.24f, 0.54f, 0.86f, 1f);
                    Slate = new Color(0.76f, 0.80f, 0.86f, 1f);
                    White = new Color(0.96f, 0.97f, 0.99f, 1f);
                }
                else
                {
                    Primary = new Color(0.32f, 0.86f, 1.00f, 1f);
                    Secondary = new Color(0.76f, 0.84f, 0.94f, 1f);
                    Accent = new Color(1.00f, 0.80f, 0.28f, 1f);
                    Success = new Color(0.38f, 0.92f, 0.56f, 1f);
                    Warning = new Color(1.00f, 0.58f, 0.28f, 1f);
                    PlanetBlue = new Color(0.20f, 0.50f, 0.86f, 1f);
                    Slate = new Color(0.68f, 0.75f, 0.84f, 1f);
                    White = new Color(0.95f, 0.97f, 1.00f, 1f);
                }
            }
        }

        private readonly Dictionary<string, Texture2D> tabIcons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> mastheadIcons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> modularIcons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<DossierStatusIcon, Texture2D> statusIcons = new Dictionary<DossierStatusIcon, Texture2D>();
        private readonly List<Texture2D> allTextures = new List<Texture2D>();
        private readonly IconPalette palette;
        private Texture2D fallbackTabIcon;
        private Texture2D fallbackAddonIcon;
        private bool disposed;

        private ContractBuilderIconSet(MceUiTheme theme)
        {
            palette = new IconPalette(theme);
            BuildAll();
        }

        internal static ContractBuilderIconSet Create(MceUiTheme theme)
        {
            return new ContractBuilderIconSet(theme);
        }

        internal Texture2D GetTemplateTabIcon(string contractDefId)
        {
            if (disposed) return null;
            if (!string.IsNullOrEmpty(contractDefId) && tabIcons.TryGetValue(contractDefId, out Texture2D tex))
                return tex;
            return fallbackTabIcon;
        }

        internal Texture2D GetMastheadIcon(string key)
        {
            if (disposed || string.IsNullOrEmpty(key)) return null;
            mastheadIcons.TryGetValue(key, out Texture2D tex);
            return tex;
        }

        internal Texture2D GetModularObjectiveIcon(string moduleKey)
        {
            if (disposed) return null;
            if (!string.IsNullOrEmpty(moduleKey) && modularIcons.TryGetValue(moduleKey, out Texture2D tex))
                return tex;
            return fallbackAddonIcon;
        }

        internal Texture2D GetStatusIcon(DossierStatusIcon status)
        {
            if (disposed) return null;
            statusIcons.TryGetValue(status, out Texture2D tex);
            return tex;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;

            for (int i = 0; i < allTextures.Count; i++)
            {
                if (allTextures[i] != null)
                    UnityEngine.Object.Destroy(allTextures[i]);
            }
            allTextures.Clear();
            tabIcons.Clear();
            mastheadIcons.Clear();
            modularIcons.Clear();
            statusIcons.Clear();
            fallbackTabIcon = null;
            fallbackAddonIcon = null;
        }

        private void BuildAll()
        {
            // Horizontal Template Tabs (20x20)
            tabIcons["ComSat"] = BuildComSat20();
            tabIcons["LandingOrbit"] = BuildLanding20();
            tabIcons["SpaceStation"] = BuildStation20();
            tabIcons["CrewTransfer"] = BuildCrew20();
            tabIcons["ResourceSupply"] = BuildSupply20();
            tabIcons["SampleReturn"] = BuildSample20();
            tabIcons["ModularMission"] = BuildModular20();
            fallbackTabIcon = BuildGenericTab20();

            // Masthead Controls (20x20)
            mastheadIcons["Filters"] = BuildFilters20();
            mastheadIcons["Ledger"] = BuildLedger20();
            mastheadIcons["WhatsNew"] = BuildWhatsNew20();
            mastheadIcons["AddOns"] = BuildAddOns20();
            mastheadIcons["Contracts"] = BuildContracts20();
            mastheadIcons["Revert"] = BuildRevert20();

            // Modular Objective Cards (18x18)
            modularIcons["core:orbithold"] = BuildModOrbitHold18();
            modularIcons["core:satspec"] = BuildModSatSpec18();
            modularIcons["core:science"] = BuildModScience18();
            modularIcons["core:crew"] = BuildModCrew18();
            modularIcons["core:tourists"] = BuildModTourists18();
            modularIcons["core:flag"] = BuildModPlantFlag18();
            modularIcons["core:return"] = BuildModReturnHome18();
            modularIcons["core:docking"] = BuildModDocking18();
            modularIcons["core:eva"] = BuildModEva18();
            modularIcons["core:phase"] = BuildModPhasing18();
            modularIcons["core:repair"] = BuildModRepair18();
            fallbackAddonIcon = BuildModAddon18();

            // Overview & Payout Strip Status Indicators (18x18 / 16x16)
            statusIcons[DossierStatusIcon.Ready] = BuildStatusReady18();
            statusIcons[DossierStatusIcon.Active] = BuildStatusActive18();
            statusIcons[DossierStatusIcon.Warning] = BuildStatusWarning18();
            statusIcons[DossierStatusIcon.CheckOk] = BuildCheckOk16();
            statusIcons[DossierStatusIcon.CheckFail] = BuildCheckFail16();
        }

        private Texture2D FinalizeTexture(int size, Color[] pixels)
        {
            if (palette.UseOutline)
                ApplyContrastOutline(pixels, size);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(pixels);
            tex.Apply();
            allTextures.Add(tex);
            return tex;
        }

        private static Color[] NewCanvas(int size)
        {
            return new Color[size * size];
        }

        private static void ApplyContrastOutline(Color[] p, int s)
        {
            Color outline = new Color(0.05f, 0.06f, 0.08f, 0.65f);
            Color[] copy = (Color[])p.Clone();
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (copy[y * s + x].a > 0.15f)
                        continue;

                    bool neighborOpaque =
                        (x > 0 && copy[y * s + (x - 1)].a > 0.35f) ||
                        (x < s - 1 && copy[y * s + (x + 1)].a > 0.35f) ||
                        (y > 0 && copy[(y - 1) * s + x].a > 0.35f) ||
                        (y < s - 1 && copy[(y + 1) * s + x].a > 0.35f);

                    if (neighborOpaque)
                        p[y * s + x] = outline;
                }
            }
        }

        #region Pixel Primitives

        private static void SetPx(Color[] p, int s, int x, int y, Color col)
        {
            if (x < 0 || y < 0 || x >= s || y >= s)
                return;
            int idx = y * s + x;
            float a = col.a;
            if (a >= 0.99f || p[idx].a <= 0.01f)
            {
                p[idx] = col;
                return;
            }
            p[idx] = Color.Lerp(p[idx], new Color(col.r, col.g, col.b, 1f), a);
            p[idx].a = Mathf.Max(p[idx].a, a);
        }

        private static void DrawDisc(Color[] p, int s, float cx, float cy, float r, Color col)
        {
            float rSq = r * r;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r));
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt(cx + r));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r));
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt(cy + r));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= rSq)
                        SetPx(p, s, x, y, col);
        }

        private static void DrawRect(Color[] p, int s, int x0, int y0, int w, int h, Color col)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    SetPx(p, s, x, y, col);
        }

        private static void DrawLine(Color[] p, int s, int x0, int y0, int x1, int y1, Color col, int thickness = 1)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                if (thickness <= 1)
                {
                    SetPx(p, s, px, py, col);
                }
                else
                {
                    SetPx(p, s, px, py, col);
                    SetPx(p, s, px + 1, py, col);
                    SetPx(p, s, px, py + 1, col);
                }
            }
        }

        private static void DrawCircleRing(Color[] p, int s, float cx, float cy, float r, float halfThick, Color col)
        {
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
                    if (d <= halfThick)
                        SetPx(p, s, x, y, col);
                }
        }

        private static void DrawEllipseRing(Color[] p, int s, float cx, float cy, float rx, float ry, float tiltDeg, Color col)
        {
            float rad = tiltDeg * Mathf.Deg2Rad;
            float cosT = Mathf.Cos(rad);
            float sinT = Mathf.Sin(rad);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float ax = dx * cosT + dy * sinT;
                    float ay = -dx * sinT + dy * cosT;
                    float e = Mathf.Sqrt((ax * ax) / (rx * rx) + (ay * ay) / (ry * ry));
                    if (Mathf.Abs(e - 1f) < 0.16f)
                        SetPx(p, s, x, y, col);
                }
            }
        }

        private static void DrawArc(Color[] p, int s, float cx, float cy, float r, float startDeg, float endDeg, Color col)
        {
            for (float a = startDeg; a <= endDeg; a += 4f)
            {
                float rad = a * Mathf.Deg2Rad;
                int px = Mathf.RoundToInt(cx + Mathf.Cos(rad) * r);
                int py = Mathf.RoundToInt(cy + Mathf.Sin(rad) * r);
                SetPx(p, s, px, py, col);
            }
        }

        private static void DrawFilledTriangle(Color[] p, int s, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 pt = new Vector2(x, y);
                    if (PointInTriangle(pt, a, b, c))
                        SetPx(p, s, x, y, col);
                }
            }
        }

        private static bool PointInTriangle(Vector2 pt, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(pt, a, b);
            float d2 = Sign(pt, b, c);
            float d3 = Sign(pt, c, a);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        #endregion

        #region Template Tabs & Masthead (20x20)

        private Texture2D BuildComSat20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawEllipseRing(p, s, 9.5f, 9.5f, 8.0f, 3.2f, -26f, palette.Primary);
            DrawDisc(p, s, 9.5f, 9.5f, 4.2f, palette.PlanetBlue);
            DrawDisc(p, s, 15.5f, 13.5f, 2.0f, palette.Accent);
            DrawArc(p, s, 15.5f, 13.5f, 3.5f, 15f, 110f, palette.Primary);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildLanding20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 9.5f, -5.0f, 10.5f, palette.Slate);
            DrawLine(p, s, 8, 9, 5, 5, palette.Primary, 1);
            DrawLine(p, s, 11, 9, 14, 5, palette.Primary, 1);
            DrawRect(p, s, 7, 9, 6, 4, palette.White);
            DrawRect(p, s, 8, 13, 4, 3, palette.Accent);
            DrawRect(p, s, 9, 6, 2, 3, palette.Warning);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildStation20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 9, 14, 2, palette.Secondary);
            DrawRect(p, s, 8, 6, 4, 8, palette.Accent);
            DrawRect(p, s, 2, 4, 3, 12, palette.Primary);
            DrawRect(p, s, 15, 4, 3, 12, palette.Primary);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildCrew20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 5.5f, 13.5f, 2.3f, palette.Accent);
            DrawRect(p, s, 3, 7, 5, 4, palette.Accent);
            DrawDisc(p, s, 13.5f, 13.5f, 2.3f, palette.Primary);
            DrawRect(p, s, 11, 7, 5, 4, palette.Primary);
            DrawLine(p, s, 5, 3, 14, 3, palette.Success, 1);
            DrawLine(p, s, 12, 5, 14, 3, palette.Success, 1);
            DrawLine(p, s, 12, 1, 14, 3, palette.Success, 1);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildSupply20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 6, 3, 8, 13, palette.Secondary);
            DrawRect(p, s, 8, 16, 4, 2, palette.Accent);
            DrawRect(p, s, 7, 5, 6, 6, palette.Success);
            DrawRect(p, s, 7, 12, 6, 2, palette.Accent);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildSample20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 9.5f, 4.5f, 4.0f, palette.Accent);
            DrawRect(p, s, 5, 2, 9, 3, palette.Slate);
            DrawLine(p, s, 9, 9, 9, 17, palette.Success, 2);
            DrawLine(p, s, 6, 14, 9, 17, palette.Success, 1);
            DrawLine(p, s, 13, 14, 10, 17, palette.Success, 1);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModular20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 11, 6, 6, palette.Primary);
            DrawRect(p, s, 11, 11, 6, 6, palette.Accent);
            DrawRect(p, s, 7, 3, 6, 6, palette.Success);
            DrawRect(p, s, 9, 13, 2, 2, palette.White);
            DrawRect(p, s, 9, 9, 2, 2, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildGenericTab20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 4, 3, 12, 14, palette.Secondary);
            DrawRect(p, s, 7, 14, 6, 3, palette.Accent);
            DrawRect(p, s, 6, 9, 8, 2, palette.Primary);
            DrawRect(p, s, 6, 5, 6, 2, palette.Success);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildFilters20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 14, 14, 2, palette.Primary);
            DrawRect(p, s, 3, 9, 14, 2, palette.Secondary);
            DrawRect(p, s, 3, 4, 14, 2, palette.Accent);
            DrawDisc(p, s, 13f, 14.5f, 2.0f, palette.Success);
            DrawDisc(p, s, 7f, 9.5f, 2.0f, palette.Accent);
            DrawDisc(p, s, 12f, 4.5f, 2.0f, palette.Primary);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildLedger20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 4, 2, 12, 16, palette.Secondary);
            DrawRect(p, s, 6, 14, 8, 2, palette.Accent);
            DrawRect(p, s, 6, 10, 8, 2, palette.Success);
            DrawRect(p, s, 6, 7, 6, 1, palette.Primary);
            DrawRect(p, s, 6, 4, 7, 2, palette.Success);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildWhatsNew20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawLine(p, s, 9, 3, 9, 16, palette.Accent, 2);
            DrawLine(p, s, 3, 9, 16, 9, palette.Accent, 2);
            DrawLine(p, s, 5, 5, 13, 13, palette.Primary, 1);
            DrawLine(p, s, 5, 13, 13, 5, palette.Primary, 1);
            DrawDisc(p, s, 9.5f, 9.5f, 2.3f, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildAddOns20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 4, 4, 9, 10, palette.Primary);
            DrawRect(p, s, 13, 7, 4, 4, palette.Accent);
            DrawRect(p, s, 7, 14, 3, 3, palette.Success);
            return FinalizeTexture(s, p);
        }

        #endregion

        #region Modular Objective Cards (18x18)

        private Texture2D BuildModOrbitHold18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawCircleRing(p, s, 8.5f, 8.5f, 6.2f, 0.9f, palette.Primary);
            DrawLine(p, s, 8, 9, 8, 13, palette.Accent, 1);
            DrawLine(p, s, 8, 9, 12, 9, palette.Accent, 1);
            DrawDisc(p, s, 8.5f, 8.5f, 1.3f, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModSatSpec18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 5.5f, 5.5f, 3.0f, palette.Secondary);
            DrawLine(p, s, 5, 5, 9, 9, palette.Accent, 1);
            DrawArc(p, s, 6f, 6f, 5.5f, 5f, 85f, palette.Primary);
            DrawArc(p, s, 6f, 6f, 8.5f, 8f, 82f, palette.Primary);
            DrawArc(p, s, 6f, 6f, 11.5f, 10f, 80f, palette.Success);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModScience18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawEllipseRing(p, s, 8.5f, 8.5f, 6.5f, 2.5f, 38f, palette.Primary);
            DrawEllipseRing(p, s, 8.5f, 8.5f, 6.5f, 2.5f, -38f, palette.Success);
            DrawDisc(p, s, 8.5f, 8.5f, 2.1f, palette.Accent);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModCrew18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 8.5f, 12.0f, 3.1f, palette.White);
            DrawRect(p, s, 7, 11, 4, 2, palette.Primary);
            DrawRect(p, s, 4, 3, 9, 5, palette.Accent);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModTourists18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawFilledTriangle(p, s, new Vector2(8.5f, 15f), new Vector2(3f, 5f), new Vector2(14f, 5f), palette.Accent);
            DrawFilledTriangle(p, s, new Vector2(8.5f, 2f), new Vector2(3f, 12f), new Vector2(14f, 12f), palette.Accent);
            DrawDisc(p, s, 8.5f, 8.5f, 2.0f, palette.Primary);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModPlantFlag18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 2, 12, 2, palette.Slate);
            DrawRect(p, s, 5, 4, 2, 11, palette.White);
            DrawRect(p, s, 7, 10, 7, 5, palette.Success);
            DrawRect(p, s, 7, 12, 4, 1, palette.Accent);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModReturnHome18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 8.5f, -3.5f, 8.0f, palette.PlanetBlue);
            DrawArc(p, s, 8.5f, 10.5f, 5.0f, 15f, 165f, palette.Accent);
            DrawLine(p, s, 4, 11, 8, 7, palette.Secondary, 1);
            DrawLine(p, s, 13, 11, 9, 7, palette.Secondary, 1);
            DrawRect(p, s, 7, 5, 4, 3, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModDocking18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawCircleRing(p, s, 5.5f, 8.5f, 3.6f, 0.9f, palette.Primary);
            DrawCircleRing(p, s, 11.5f, 8.5f, 3.6f, 0.9f, palette.Accent);
            DrawRect(p, s, 8, 5, 2, 7, palette.Success);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModEva18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawLine(p, s, 4, 4, 12, 12, palette.Secondary, 2);
            DrawDisc(p, s, 12.5f, 12.5f, 2.7f, palette.Accent);
            // Carve the open spanner jaw notch cleanly
            for (int y = 12; y <= 16; y++)
                for (int x = 12; x <= 16; x++)
                    if (x + y >= 26)
                        p[y * s + x] = Color.clear;
            DrawDisc(p, s, 4.5f, 4.5f, 1.8f, palette.Primary);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModPhasing18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawCircleRing(p, s, 8.5f, 8.5f, 5.8f, 0.8f, palette.Primary);
            DrawDisc(p, s, 8.5f, 14.3f, 1.7f, palette.Accent);
            DrawDisc(p, s, 3.5f, 5.5f, 1.7f, palette.Accent);
            DrawDisc(p, s, 13.5f, 5.5f, 1.7f, palette.Success);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModRepair18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 4, 10, 9, palette.Slate);
            DrawRect(p, s, 5, 9, 3, 2, palette.Success);
            DrawLine(p, s, 9, 4, 15, 13, palette.Accent, 2);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildModAddon18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 3, 4, 9, 9, palette.Primary);
            DrawRect(p, s, 12, 7, 3, 3, palette.Accent);
            DrawRect(p, s, 6, 13, 3, 3, palette.Success);
            return FinalizeTexture(s, p);
        }

        #endregion

        #region Status Indicators (18x18)

        private Texture2D BuildStatusReady18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 8.5f, 8.5f, 6.8f, palette.Success);
            DrawLine(p, s, 5, 8, 8, 5, palette.White, 2);
            DrawLine(p, s, 8, 5, 13, 12, palette.White, 2);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildStatusActive18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawCircleRing(p, s, 8.5f, 8.5f, 6.2f, 1.0f, palette.Primary);
            DrawDisc(p, s, 8.5f, 8.5f, 2.8f, palette.Accent);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildStatusWarning18()
        {
            const int s = 18;
            Color[] p = NewCanvas(s);
            DrawFilledTriangle(p, s, new Vector2(8.5f, 15.0f), new Vector2(2.0f, 3.0f), new Vector2(15.0f, 3.0f), palette.Warning);
            DrawRect(p, s, 8, 7, 2, 5, palette.White);
            DrawRect(p, s, 8, 4, 2, 2, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildContracts20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawRect(p, s, 4, 2, 12, 15, palette.Secondary);
            DrawRect(p, s, 7, 15, 6, 3, palette.Accent);
            DrawRect(p, s, 6, 11, 2, 2, palette.Success);
            DrawRect(p, s, 9, 11, 5, 2, palette.White);
            DrawRect(p, s, 6, 8, 2, 2, palette.Success);
            DrawRect(p, s, 9, 8, 5, 2, palette.White);
            DrawRect(p, s, 6, 5, 2, 2, palette.Warning);
            DrawRect(p, s, 9, 5, 5, 2, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildRevert20()
        {
            const int s = 20;
            Color[] p = NewCanvas(s);
            DrawArc(p, s, 10f, 9.5f, 6.0f, -45f, 225f, palette.Accent);
            DrawFilledTriangle(p, s, new Vector2(3.5f, 8.5f), new Vector2(8.0f, 11.5f), new Vector2(6.5f, 6.0f), palette.Accent);
            DrawDisc(p, s, 10f, 9.5f, 2.0f, palette.White);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildCheckOk16()
        {
            const int s = 16;
            Color[] p = NewCanvas(s);
            DrawDisc(p, s, 7.5f, 7.5f, 6.2f, palette.Success);
            DrawLine(p, s, 4, 7, 7, 4, palette.White, 2);
            DrawLine(p, s, 7, 4, 12, 11, palette.White, 2);
            return FinalizeTexture(s, p);
        }

        private Texture2D BuildCheckFail16()
        {
            const int s = 16;
            Color[] p = NewCanvas(s);
            Color dangerRed = new Color(0.92f, 0.30f, 0.28f, 1f);
            DrawDisc(p, s, 7.5f, 7.5f, 6.2f, dangerRed);
            DrawLine(p, s, 5, 5, 11, 11, palette.White, 2);
            DrawLine(p, s, 11, 5, 5, 11, palette.White, 2);
            return FinalizeTexture(s, p);
        }

        #endregion
    }
}
