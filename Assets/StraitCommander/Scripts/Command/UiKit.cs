using UnityEngine;
using System.Collections.Generic;

namespace StraitCommander.Command
{
    /// <summary>Small immediate-mode UI toolkit: rounded panels, pills, bars, buttons, lines. Call Ensure() at the start of OnGUI.</summary>
    public static class UiKit
    {
        public static readonly Color Good = new Color(0.45f, 0.95f, 0.55f), Warn = new Color(1f, 0.72f, 0.25f), Bad = new Color(1f, 0.38f, 0.33f);
        public static readonly Color Accent = new Color(0.35f, 0.85f, 1f), PanelBg = new Color(0.035f, 0.06f, 0.1f, 0.88f), Dim = new Color(1f, 1f, 1f, 0.55f);
        public static GUIStyle Label, Center, Right, Small, SmallC, SmallR, Big, Title;
        static Texture2D disc, ringTex;
        static GUIStyle buttonText;
        static readonly Dictionary<GUIStyle, GUIStyle> drawStyles = new Dictionary<GUIStyle, GUIStyle>();

        static Texture2D MakeDisc(int n, bool ring)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    float a = Mathf.Clamp01((1f - r) * (n / 2f));
                    if (ring) a *= Mathf.Clamp01((r - 0.86f) * (n / 2f));
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply(); return t;
        }

        public static void Ensure()
        {
            if (Label != null) return;
            Label = new GUIStyle(GUI.skin.label) { font = PersianUi.UiFont(true), fontSize = 17, fontStyle = FontStyle.Normal, wordWrap = false }; Label.normal.textColor = Color.white;
            Label.padding = new RectOffset(2, 2, 0, 0);
            Label.alignment = TextAnchor.MiddleLeft;
            Center = new GUIStyle(Label) { alignment = TextAnchor.MiddleCenter };
            Right = new GUIStyle(Label) { alignment = TextAnchor.MiddleRight };
            Small = new GUIStyle(Label) { font = PersianUi.UiFont(), fontSize = 14, fontStyle = FontStyle.Normal };
            SmallC = new GUIStyle(Small) { alignment = TextAnchor.MiddleCenter };
            SmallR = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight };
            Big = new GUIStyle(Label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            Title = new GUIStyle(Label) { fontSize = 20 };
            buttonText = new GUIStyle(Center) { fontSize = 15, padding = new RectOffset(0, 0, 0, 0) };
            disc = MakeDisc(64, false); ringTex = MakeDisc(128, true);
        }

        public static void RRect(Rect r, Color fill, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
        }
        public static void RBorder(Rect r, Color c, float radius, float width)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }
        public static void Panel(Rect r, float a = 1f)
        {
            Color bg = PanelBg; bg.a *= a;
            RRect(new Rect(r.x, r.y + 2, r.width, r.height), new Color(0, 0.02f, 0.04f, 0.24f * a), 9f);
            RRect(r, bg, 9f); RBorder(r, new Color(0.47f, 0.69f, 0.78f, 0.45f * a), 9f, 1f);
        }
        public static void Txt(Rect r, string s, GUIStyle st, Color? col = null)
        {
            s = PersianUi.Translate(s);
            if (st == null) return;
            GUIStyle draw;
            if (!drawStyles.TryGetValue(st, out draw))
            {
                draw = new GUIStyle(st);
                drawStyles.Add(st, draw);
            }

            bool rtl = PersianUi.ContainsPersian(s);
            TextAnchor alignment = st.alignment;
            if (rtl)
            {
                if (alignment == TextAnchor.UpperLeft) alignment = TextAnchor.UpperRight;
                else if (alignment == TextAnchor.MiddleLeft) alignment = TextAnchor.MiddleRight;
                else if (alignment == TextAnchor.LowerLeft) alignment = TextAnchor.LowerRight;
            }
            // Use wrapping only when the control has enough vertical room. For compact
            // HUD rows, gently reduce the font instead of cutting Persian words in half.
            bool wrap = st.wordWrap || r.height >= st.fontSize * 2.1f;
            draw.alignment = alignment;
            draw.wordWrap = wrap;
            draw.fontSize = st.fontSize;
            if (rtl && !wrap && r.width > 0f)
            {
                float measured = draw.CalcSize(new GUIContent(s)).x;
                if (measured > r.width)
                {
                    int minSize = Mathf.Max(10, st.fontSize - 7);
                    while (draw.fontSize > minSize && draw.CalcSize(new GUIContent(s)).x > r.width)
                        draw.fontSize--;
                }
            }
            Color c = col ?? Color.white;
            draw.clipping = TextClipping.Clip;
            draw.normal.textColor = new Color(0, 0, 0, 0.72f * c.a);
            GUI.Label(new Rect(r.x, r.y + 1f, r.width, r.height), s, draw);
            draw.normal.textColor = c;
            GUI.Label(r, s, draw);
        }
        public static void Chip(Rect r, string text, Color col)
        {
            RRect(r, new Color(0.03f, 0.05f, 0.08f, 0.85f), r.height * 0.5f);
            RBorder(r, new Color(col.r, col.g, col.b, 0.5f), r.height * 0.5f, 1.2f);
            Txt(r, text, SmallC, col);
        }
        public static void Bar(Rect r, float frac, Color fill)
        {
            RRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0, 0, 0, 0.5f), r.height * 0.5f + 1f);
            RRect(r, new Color(1, 1, 1, 0.12f), r.height * 0.5f);
            float w = r.width * Mathf.Clamp01(frac);
            if (w > 1f) RRect(new Rect(r.x, r.y, Mathf.Max(w, r.height), r.height), fill, r.height * 0.5f);
        }
        /// <summary>Rounded button. Returns true when clicked.</summary>
        public static bool Button(Rect r, string text, bool active = false, Color? accent = null)
        {
            Ensure();
            Color ac = accent ?? Accent;
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            Color surface = new Color(0.09f, 0.16f, 0.22f);
            Color bg = Color.Lerp(surface, ac, active ? (hover ? 0.44f : 0.32f) : (hover ? 0.22f : 0.04f));
            RRect(r, bg, 6f);
            RBorder(r, Color.Lerp(surface, ac, active || hover ? 0.9f : 0.42f), 6f, 1f);
            if (active) RRect(new Rect(r.center.x - 7, r.yMax - 3, 14, 2), ac, 1f);
            float inset = Mathf.Min(8f, r.width * 0.08f);
            Txt(new Rect(r.x + inset, r.y, r.width - 2 * inset, r.height), text, buttonText);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        public static void Disc(Vector2 p, float r, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), disc); GUI.color = Color.white; }
        public static void RingAt(Vector2 p, float r, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), ringTex); GUI.color = Color.white; }
        public static void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d = b - a; float len = d.magnitude; if (len < 0.01f) return;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.color = c; GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.matrix = old; GUI.color = Color.white;
        }
        public static void Diamond(Vector2 p, float half, Color c)
        {
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, p);
            GUI.color = c; GUI.DrawTexture(new Rect(p.x - half, p.y - half, half * 2f, half * 2f), Texture2D.whiteTexture);
            GUI.matrix = old; GUI.color = Color.white;
        }
    }
}
