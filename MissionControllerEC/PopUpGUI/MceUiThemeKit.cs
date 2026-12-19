using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Shared IMGUI theme builder, 28px dark title-bar frame generator, bordered 9-slice
    /// texture helpers, and procedural pixel-art primitives used across MCE3's modern windows.
    /// </summary>
    internal static class MceUiThemeKit
    {
        internal readonly struct Palette
        {
            public readonly Color Primary;
            public readonly Color Secondary;
            public readonly Color Accent;
            public readonly Color Success;
            public readonly Color Warning;
            public readonly Color Danger;
            public readonly Color Slate;
            public readonly Color White;
            public readonly bool UseOutline;

            public Palette(MceUiTheme theme)
            {
                bool vanilla = theme == MceUiTheme.VanillaKspUi;
                UseOutline = vanilla;
                if (vanilla)
                {
                    Primary = new Color(0.62f, 0.86f, 0.98f, 1f);
                    Secondary = new Color(0.84f, 0.88f, 0.93f, 1f);
                    Accent = new Color(0.96f, 0.76f, 0.28f, 1f);
                    Success = new Color(0.46f, 0.88f, 0.48f, 1f);
                    Warning = new Color(1.00f, 0.68f, 0.26f, 1f);
                    Danger = new Color(0.96f, 0.40f, 0.34f, 1f);
                    Slate = new Color(0.76f, 0.80f, 0.86f, 1f);
                    White = new Color(0.96f, 0.97f, 0.99f, 1f);
                }
                else
                {
                    Primary = new Color(0.32f, 0.86f, 1.00f, 1f);
                    Secondary = new Color(0.76f, 0.84f, 0.94f, 1f);
                    Accent = new Color(1.00f, 0.80f, 0.28f, 1f);
                    Success = new Color(0.38f, 0.92f, 0.56f, 1f);
                    Warning = new Color(1.00f, 0.68f, 0.28f, 1f);
                    Danger = new Color(0.98f, 0.42f, 0.36f, 1f);
                    Slate = new Color(0.68f, 0.75f, 0.84f, 1f);
                    White = new Color(0.95f, 0.97f, 1.00f, 1f);
                }
            }
        }

        internal static void DisposeAll(List<Texture2D> textures)
        {
            if (textures == null)
                return;

            for (int i = 0; i < textures.Count; i++)
            {
                if (textures[i] != null)
                    UnityEngine.Object.Destroy(textures[i]);
            }
            textures.Clear();
        }

        internal static Texture2D MakeWindowFrameTex(List<Texture2D> tracker, int size = 48)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color outerBorder = new Color(0.34f, 0.37f, 0.43f, 1f);
            Color topHighlight = new Color(0.44f, 0.48f, 0.54f, 1f);
            Color titleBarFill = new Color(0.12f, 0.14f, 0.16f, 0.99f);
            Color titleDivider = new Color(0.24f, 0.27f, 0.32f, 1f);
            Color bodyFill = new Color(0.20f, 0.22f, 0.26f, 0.98f);

            const int titleBarPx = 28;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int fromTop = (size - 1) - y;
                for (int x = 0; x < size; x++)
                {
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                        pixels[y * size + x] = outerBorder;
                    else if (fromTop == 1)
                        pixels[y * size + x] = topHighlight;
                    else if (fromTop < titleBarPx)
                        pixels[y * size + x] = titleBarFill;
                    else if (fromTop == titleBarPx)
                        pixels[y * size + x] = titleDivider;
                    else
                        pixels[y * size + x] = bodyFill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tracker?.Add(tex);
            return tex;
        }

        internal static Texture2D MakeBorderedTex(List<Texture2D> tracker, int size, Color fill, Color border, Color? topHighlight = null)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (isBorder)
                        pixels[y * size + x] = border;
                    else if (topHighlight.HasValue && y == size - 2)
                        pixels[y * size + x] = topHighlight.Value;
                    else
                        pixels[y * size + x] = fill;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tracker?.Add(tex);
            return tex;
        }

        internal static GUIStyle CreateWindowStyle(bool isAi, Texture2D frameTex)
        {
            GUIStyle style = new GUIStyle(GUI.skin.window);
            if (isAi && frameTex != null)
            {
                style.normal.background = frameTex;
                style.onNormal.background = frameTex;
                style.focused.background = frameTex;
                style.onFocused.background = frameTex;
                style.active.background = frameTex;
                style.onActive.background = frameTex;
                style.border = new RectOffset(2, 2, 30, 2);
                style.padding = new RectOffset(10, 10, 32, 8);
            }
            return style;
        }

        internal static GUIStyle CreateTitleBarStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.78f, 0.34f) }
            };
        }

        internal static GUIStyle CreateBoxStyle(bool isAi, Texture2D bgTex, RectOffset padding)
        {
            GUIStyle style = new GUIStyle(GUI.skin.box) { padding = padding };
            if (isAi && bgTex != null)
            {
                style.normal.background = bgTex;
                style.border = new RectOffset(2, 2, 2, 2);
            }
            return style;
        }

        internal static GUIStyle CreateButtonStyle(
            bool useCustomTex,
            Texture2D normal,
            Texture2D hover,
            Texture2D active,
            Color textCol,
            RectOffset padding,
            int fontSize)
        {
            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                padding = padding,
                alignment = TextAnchor.MiddleCenter
            };
            if (useCustomTex)
            {
                style.normal.background = normal;
                style.hover.background = hover;
                style.active.background = active;
                style.onNormal.background = active;
                style.onHover.background = active;
                style.border = new RectOffset(2, 2, 2, 2);
                style.normal.textColor = textCol;
                style.hover.textColor = Color.white;
                style.active.textColor = Color.white;
            }
            return style;
        }

        internal static GUIStyle CreatePillStyle(Texture2D bg, Color textCol)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 2, 2),
                border = new RectOffset(2, 2, 2, 2),
                normal = { background = bg, textColor = textCol }
            };
        }

        internal static void DrawTitleBarOverlay(Rect rect, string title, GUIStyle titleStyle, GUIStyle closeBtnStyle, Action onClose)
        {
            if (ContractBuilderVisuals.CurrentUiTheme != MceUiTheme.VanillaKspUi && titleStyle != null)
                GUI.Label(new Rect(12f, 4f, Math.Max(120f, rect.width - 50f), 20f), title ?? string.Empty, titleStyle);

            if (closeBtnStyle != null && GUI.Button(new Rect(rect.width - 28f, 4f, 22f, 20f), "X", closeBtnStyle))
                onClose?.Invoke();
        }

        internal static void DrawInlineIcon(Texture2D tex, float size)
        {
            if (tex == null)
                return;
            Rect r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        }

        internal static void DrawPulsingIcon(Texture2D tex, float size, float speed = 3.2f, float minAlpha = 0.60f)
        {
            if (tex == null)
                return;
            Rect r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            Color prev = GUI.color;
            float pulse = Mathf.Lerp(minAlpha, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed));
            GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * pulse);
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        #region Zero-Allocation IMGUI Animations

        private static Texture2D animWhiteTex;
        private static Texture2D animDotTex;
        private static Texture2D animRingTex;
        private static Texture2D animGlowStripTex;

        private static void EnsureAnimTextures()
        {
            if (animWhiteTex == null)
            {
                animWhiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                animWhiteTex.SetPixel(0, 0, Color.white);
                animWhiteTex.Apply();
            }

            if (animDotTex == null)
            {
                const int s = 16;
                animDotTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                animDotTex.wrapMode = TextureWrapMode.Clamp;
                Color[] p = new Color[s * s];
                float c = (s - 1) * 0.5f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        float a = Mathf.Clamp01(1f - d * d);
                        p[y * s + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                animDotTex.SetPixels(p);
                animDotTex.Apply();
            }

            if (animRingTex == null)
            {
                const int s = 24;
                animRingTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                animRingTex.wrapMode = TextureWrapMode.Clamp;
                Color[] p = new Color[s * s];
                float c = (s - 1) * 0.5f;
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.72f) / 0.22f);
                        p[y * s + x] = new Color(1f, 1f, 1f, ring);
                    }
                }
                animRingTex.SetPixels(p);
                animRingTex.Apply();
            }

            if (animGlowStripTex == null)
            {
                const int w = 32;
                animGlowStripTex = new Texture2D(w, 1, TextureFormat.RGBA32, false);
                animGlowStripTex.wrapMode = TextureWrapMode.Clamp;
                Color[] p = new Color[w];
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float bell = Mathf.Sin(u * Mathf.PI);
                    p[x] = new Color(1f, 1f, 1f, bell * bell);
                }
                animGlowStripTex.SetPixels(p);
                animGlowStripTex.Apply();
            }
        }

        internal static Color BeginWindowFadeIn(float openedAtUnscaled, float duration = 0.16f)
        {
            Color prev = GUI.color;
            if (duration <= 0.001f)
                return prev;

            float t = Mathf.Clamp01((Time.unscaledTime - openedAtUnscaled) / duration);
            if (t < 1f)
            {
                float eased = 1f - (1f - t) * (1f - t);
                GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * eased);
            }
            return prev;
        }

        internal static void DrawMastheadScanline(Rect headerRect, Color accentColor)
        {
            if (Event.current.type != EventType.Repaint || headerRect.width < 40f)
                return;

            EnsureAnimTextures();
            Color prev = GUI.color;
            float y = headerRect.yMax - 2f;

            // Subtle base track
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.16f * prev.a);
            GUI.DrawTexture(new Rect(headerRect.x + 2f, y, headerRect.width - 4f, 1f), animWhiteTex);

            // Smooth ping-pong telemetry blip
            float sweepW = Mathf.Min(96f, headerRect.width * 0.25f);
            float travel = Mathf.Max(0f, headerRect.width - 4f - sweepW);
            float phase = Mathf.PingPong(Time.unscaledTime * 0.42f, 1f);
            float smooth = phase * phase * (3f - 2f * phase);
            float x = headerRect.x + 2f + travel * smooth;

            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f * prev.a);
            GUI.DrawTexture(new Rect(x, y - 0.5f, sweepW, 2f), animGlowStripTex);
            GUI.color = prev;
        }

        internal static void DrawRectBorderGlow(Rect r, Color col, float thickness = 1f)
        {
            if (Event.current.type != EventType.Repaint || r.width < 4f || r.height < 4f)
                return;

            EnsureAnimTextures();
            Color prev = GUI.color;
            GUI.color = new Color(col.r, col.g, col.b, col.a * prev.a);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), animWhiteTex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), animWhiteTex);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), animWhiteTex);
            GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), animWhiteTex);
            GUI.color = prev;
        }

        internal static void DrawAnimatedBar(Rect r, float normalizedFill, Color fillColor, Color trackColor)
        {
            if (Event.current.type != EventType.Repaint || r.width < 8f || r.height < 2f)
                return;

            EnsureAnimTextures();
            Color prev = GUI.color;
            float fill = Mathf.Clamp01(normalizedFill);

            GUI.color = new Color(trackColor.r, trackColor.g, trackColor.b, trackColor.a * prev.a);
            GUI.DrawTexture(r, animWhiteTex);

            if (fill > 0.005f)
            {
                float fillW = Mathf.Max(2f, r.width * fill);
                Rect fillRect = new Rect(r.x, r.y, fillW, r.height);
                GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * prev.a);
                GUI.DrawTexture(fillRect, animWhiteTex);

                // Gliding highlight sheen inside the filled bar
                float sheenW = Mathf.Min(36f, fillW * 0.45f);
                float t = (Time.unscaledTime * 0.65f) % 1.4f;
                if (t <= 1f && fillW > 12f)
                {
                    float sx = fillRect.x + (fillW - sheenW) * t;
                    GUI.color = new Color(1f, 1f, 1f, 0.38f * prev.a);
                    GUI.DrawTexture(new Rect(sx, fillRect.y, sheenW, fillRect.height), animGlowStripTex);
                }
            }

            GUI.color = prev;
        }

        internal static void DrawGlowDot(Vector2 center, float diameter, Color col)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            EnsureAnimTextures();
            Color prev = GUI.color;
            GUI.color = new Color(col.r, col.g, col.b, col.a * prev.a);
            GUI.DrawTexture(new Rect(center.x - diameter * 0.5f, center.y - diameter * 0.5f, diameter, diameter), animDotTex);
            GUI.color = prev;
        }

        internal static void DrawGlowRing(Vector2 center, float diameter, Color col)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            EnsureAnimTextures();
            Color prev = GUI.color;
            GUI.color = new Color(col.r, col.g, col.b, col.a * prev.a);
            GUI.DrawTexture(new Rect(center.x - diameter * 0.5f, center.y - diameter * 0.5f, diameter, diameter), animRingTex);
            GUI.color = prev;
        }

        #endregion

        #region Procedural Icon Primitives

        internal static Texture2D FinalizeIcon(int size, Color[] pixels, bool useOutline, List<Texture2D> tracker)
        {
            if (useOutline)
                ApplyContrastOutline(pixels, size);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(pixels);
            tex.Apply();
            tracker?.Add(tex);
            return tex;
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

        internal static void SetPx(Color[] p, int s, int x, int y, Color col)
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

        internal static void DrawDisc(Color[] p, int s, float cx, float cy, float r, Color col)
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

        internal static void DrawRect(Color[] p, int s, int x0, int y0, int w, int h, Color col)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    SetPx(p, s, x, y, col);
        }

        internal static void DrawLine(Color[] p, int s, int x0, int y0, int x1, int y1, Color col, int thickness = 1)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                SetPx(p, s, px, py, col);
                if (thickness > 1)
                {
                    SetPx(p, s, px + 1, py, col);
                    SetPx(p, s, px, py + 1, col);
                }
            }
        }

        internal static void DrawCircleRing(Color[] p, int s, float cx, float cy, float r, float halfThick, Color col)
        {
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
                    if (d <= halfThick)
                        SetPx(p, s, x, y, col);
                }
        }

        internal static void DrawArc(Color[] p, int s, float cx, float cy, float r, float startDeg, float endDeg, Color col)
        {
            for (float a = startDeg; a <= endDeg; a += 4f)
            {
                float rad = a * Mathf.Deg2Rad;
                int px = Mathf.RoundToInt(cx + Mathf.Cos(rad) * r);
                int py = Mathf.RoundToInt(cy + Mathf.Sin(rad) * r);
                SetPx(p, s, px, py, col);
            }
        }

        internal static void DrawFilledTriangle(Color[] p, int s, Vector2 a, Vector2 b, Vector2 c, Color col)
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

        #region Floating Hover Tooltip

        private static Texture2D tooltipDarkBgTex;
        private static Texture2D tooltipVanillaBgTex;
        private static GUIStyle tooltipWindowDarkStyle;
        private static GUIStyle tooltipWindowVanillaStyle;
        private static GUIStyle tooltipTextDarkStyle;
        private static GUIStyle tooltipTextVanillaStyle;

        private static Vector2 activeTooltipScreenPos;
        private static Rect activeTooltipRect;
        private static string activeTooltipText;
        private static GUIStyle activeTooltipTextStyle;

        internal static void Dispose()
        {
            if (tooltipDarkBgTex != null)
            {
                UnityEngine.Object.Destroy(tooltipDarkBgTex);
                tooltipDarkBgTex = null;
            }
            if (tooltipVanillaBgTex != null)
            {
                UnityEngine.Object.Destroy(tooltipVanillaBgTex);
                tooltipVanillaBgTex = null;
            }
            tooltipWindowDarkStyle = null;
            tooltipWindowVanillaStyle = null;
            tooltipTextDarkStyle = null;
            tooltipTextVanillaStyle = null;
            activeTooltipText = null;
            activeTooltipTextStyle = null;
        }

        internal static void BeginTooltipPass(ref string pendingTooltip)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
                pendingTooltip = string.Empty;
        }

        internal static void CaptureWindowTooltip(ref string pendingTooltip)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (!string.IsNullOrEmpty(GUI.tooltip))
            {
                pendingTooltip = GUI.tooltip;
                // Bug fix — Lesson learned: Event.current.mousePosition inside a GUI.Window callback
                // is relative to the window's GUI group. Convert it to true screen coordinates here.
                activeTooltipScreenPos = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            }
        }

        internal static void DrawFloatingTooltip(string tooltipText, int ownerWindowId = 900000)
        {
            if (string.IsNullOrEmpty(tooltipText) || Event.current == null)
                return;

            bool isVanilla = ContractBuilderVisuals.CurrentUiTheme == MceUiTheme.VanillaKspUi;
            GUIStyle windowStyle = GetTooltipWindowStyle(isVanilla);
            GUIStyle textStyle = GetTooltipTextStyle(isVanilla);

            GUIContent content = new GUIContent(tooltipText);
            float tipWidth = Mathf.Min(280f, Mathf.Max(140f, textStyle.CalcSize(content).x + 4f));
            float tipHeight = Mathf.Max(26f, Mathf.Ceil(textStyle.CalcHeight(content, tipWidth)));

            float x = activeTooltipScreenPos.x + 14f;
            float y = activeTooltipScreenPos.y + 18f;

            if (x + tipWidth > Screen.width - 8f)
                x = activeTooltipScreenPos.x - tipWidth - 10f;
            if (y + tipHeight > Screen.height - 8f)
                y = activeTooltipScreenPos.y - tipHeight - 10f;

            x = Mathf.Clamp(x, 8f, Mathf.Max(8f, Screen.width - tipWidth - 8f));
            y = Mathf.Clamp(y, 8f, Mathf.Max(8f, Screen.height - tipHeight - 8f));

            activeTooltipRect = new Rect(x, y, tipWidth, tipHeight);
            activeTooltipText = tooltipText;
            activeTooltipTextStyle = textStyle;

            // Bug fix — Lesson learned: GUI.Box always renders in the base IMGUI layer behind all
            // GUI.Window / GUILayoutWindow calls regardless of GUI.depth. Rendering the tooltip as its
            // own GUI.Window + BringWindowToFront across all event types keeps it above parent windows.
            int tooltipWindowId = ownerWindowId + 1000;
            int prevDepth = GUI.depth;
            try
            {
                GUI.depth = -100;
                GUI.color = Color.white;
                GUI.Window(tooltipWindowId, activeTooltipRect, DrawTooltipWindowInternal, GUIContent.none, windowStyle);
                GUI.BringWindowToFront(tooltipWindowId);
            }
            finally
            {
                GUI.depth = prevDepth;
                GUI.color = Color.white;
            }
        }

        private static void DrawTooltipWindowInternal(int id)
        {
            if (!string.IsNullOrEmpty(activeTooltipText) && activeTooltipTextStyle != null)
                GUI.Label(new Rect(0f, 0f, activeTooltipRect.width, activeTooltipRect.height), activeTooltipText, activeTooltipTextStyle);
        }

        private static Texture2D MakeSolidTex1x1(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static GUIStyle GetTooltipWindowStyle(bool isVanilla)
        {
            if (isVanilla)
            {
                if (tooltipVanillaBgTex == null)
                    tooltipVanillaBgTex = MakeSolidTex1x1(new Color(0.14f, 0.15f, 0.17f, 1f));

                if (tooltipWindowVanillaStyle == null || tooltipWindowVanillaStyle.normal.background != tooltipVanillaBgTex)
                {
                    tooltipWindowVanillaStyle = new GUIStyle
                    {
                        border = new RectOffset(0, 0, 0, 0),
                        margin = new RectOffset(0, 0, 0, 0),
                        padding = new RectOffset(0, 0, 0, 0),
                        overflow = new RectOffset(0, 0, 0, 0),
                        contentOffset = Vector2.zero,
                        normal = { background = tooltipVanillaBgTex },
                        onNormal = { background = tooltipVanillaBgTex },
                        focused = { background = tooltipVanillaBgTex },
                        onFocused = { background = tooltipVanillaBgTex },
                        active = { background = tooltipVanillaBgTex },
                        onActive = { background = tooltipVanillaBgTex }
                    };
                }
                return tooltipWindowVanillaStyle;
            }

            if (tooltipDarkBgTex == null)
                tooltipDarkBgTex = MakeSolidTex1x1(new Color(0.08f, 0.10f, 0.14f, 1f));

            if (tooltipWindowDarkStyle == null || tooltipWindowDarkStyle.normal.background != tooltipDarkBgTex)
            {
                tooltipWindowDarkStyle = new GUIStyle
                {
                    border = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0),
                    overflow = new RectOffset(0, 0, 0, 0),
                    contentOffset = Vector2.zero,
                    normal = { background = tooltipDarkBgTex },
                    onNormal = { background = tooltipDarkBgTex },
                    focused = { background = tooltipDarkBgTex },
                    onFocused = { background = tooltipDarkBgTex },
                    active = { background = tooltipDarkBgTex },
                    onActive = { background = tooltipDarkBgTex }
                };
            }
            return tooltipWindowDarkStyle;
        }

        private static GUIStyle GetTooltipTextStyle(bool isVanilla)
        {
            if (isVanilla)
            {
                if (tooltipTextVanillaStyle == null)
                {
                    tooltipTextVanillaStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 11,
                        fontStyle = FontStyle.Normal,
                        alignment = TextAnchor.MiddleLeft,
                        wordWrap = true,
                        richText = false,
                        padding = new RectOffset(8, 8, 6, 6),
                        normal =
                        {
                            background = null,
                            textColor = new Color(0.95f, 0.96f, 0.98f, 1f)
                        }
                    };
                }
                return tooltipTextVanillaStyle;
            }

            if (tooltipTextDarkStyle == null)
            {
                tooltipTextDarkStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = true,
                    richText = false,
                    padding = new RectOffset(8, 8, 6, 6),
                    normal =
                    {
                        background = null,
                        textColor = new Color(0.94f, 0.97f, 1.00f, 1f)
                    }
                };
            }
            return tooltipTextDarkStyle;
        }

        #endregion
    }
}
