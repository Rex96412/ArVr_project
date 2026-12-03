using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public sealed class PixelDraw
    {
        public static readonly Color Ink = Hex(0x0C0817), Panel = Hex(0x1B132B), Purple = Hex(0x38244A);
        public static readonly Color Edge = Hex(0x513761), Pale = Hex(0xF8E9D7), Muted = Hex(0xB9A5C0);
        public static readonly Color Soft = Hex(0x9D84AB), Gold = Hex(0xFFD267), Mint = Hex(0x8DE8D1);
        public static readonly Color Danger = Hex(0xFF7297), Pink = Hex(0xF9AFD1);
        readonly Dictionary<(int, bool, bool, TextAnchor), GUIStyle> styles = new Dictionary<(int, bool, bool, TextAnchor), GUIStyle>();
        readonly Font display, mono;
        readonly Texture2D[] cratePoses;
        const int CratePoseStep = 4;
        const int CratePosesEachSide = (int)(ItemSystem.MaxCrateTilt / CratePoseStep);
        public bool Painting => Event.current.type == EventType.Repaint;
        public Texture2D Landscape { get; }
        public Texture2D Atlas { get; }

        public PixelDraw()
        {
            display = LoadFont(new[] { "Avenir Next", "Helvetica Neue", "Arial" });
            mono = LoadFont(new[] { "Menlo", "Consolas", "Courier New" });
            Atlas = Resources.Load<Texture2D>("DragonAtlas");
            if (Atlas != null) Atlas.filterMode = FilterMode.Point;
            Landscape = MakeLandscape();
            cratePoses = new Texture2D[2 * CratePosesEachSide + 1];
            for (int i = 0; i < cratePoses.Length; i++)
                cratePoses[i] = MakeCratePose((i - CratePosesEachSide) * CratePoseStep);
        }

        static Font LoadFont(string[] names)
        {
            Font font = Font.CreateDynamicFontFromOSFont(names, 24);
            if (font != null && font.HasCharacter('A')) return font;
            if (font != null) Object.Destroy(font);
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public void Dispose()
        {
            Object.Destroy(Landscape);
            foreach (var pose in cratePoses) Object.Destroy(pose);
        }

        public static Color Hex(uint color) => new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
        public static Color Fade(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public void Fill(float x, float y, float w, float h, Color c) => Fill(new Rect(x, y, w, h), c);
        public void Fill(Rect rect, Color c)
        {
            if (!Painting || rect.width <= 0 || rect.height <= 0) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public void Outline(Rect r, Color c, int size = 1)
        {
            Fill(r.x, r.y, r.width, size, c);
            Fill(r.x, r.yMax - size, r.width, size, c);
            Fill(r.x, r.y + size, size, r.height - 2 * size, c);
            Fill(r.xMax - size, r.y + size, size, r.height - 2 * size, c);
        }

        public void Text(string value, Rect r, int size, Color color, bool coding = true,
            bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (!Painting) return;
            var key = (size, coding, bold, anchor);
            if (!styles.TryGetValue(key, out var style))
            {
                style = new GUIStyle(GUIStyle.none) {
                    font = coding ? mono : display, fontSize = size,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = anchor, clipping = TextClipping.Clip
                };
                styles.Add(key, style);
            }
            style.normal.textColor = color;
            GUI.Label(r, value, style);
        }

        public bool Button(Rect r, string text, bool featured = false, int size = 16)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Color bg = featured ? (hover ? Hex(0xFFE39A) : Gold) : hover ? Hex(0x3C2B4F) : Hex(0x251A36);
            Fill(r.x, r.y + 4, r.width, r.height, Hex(0x0C0813));
            Fill(r, bg);
            Outline(r, featured ? Hex(0xFFE9AD) : Edge);
            Fill(r.x + 2, r.yMax - 4, r.width - 4, 3, featured ? Hex(0xDEA148) : Hex(0x352446));
            Text(text, r, size, featured ? Ink : Pale, true, true, TextAnchor.MiddleCenter);
            return Click(r);
        }

        public bool Click(Rect r)
        {
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0 ||
                !r.Contains(Event.current.mousePosition)) return false;
            Event.current.Use();
            return true;
        }

        public void Dragon(int col, int row, Rect rect, bool flip = false)
        {
            if (!Painting) return;
            if (Atlas == null)
            {
                Fill(rect.x + rect.width * .24f, rect.y + rect.height * .2f, rect.width * .55f, rect.height * .72f, Gold);
                Fill(rect.x + rect.width * .59f, rect.y + rect.height * .35f, rect.width * .08f, rect.height * .1f, Ink);
                return;
            }
            Frame(Atlas, col, row, 5, rect, flip);
        }

        public void Frame(Texture2D atlas, int col, int row, int rowCount, Rect rect, bool flip = false, int columns = 6)
        {
            if (!Painting || atlas == null) return;
            float cell = 1f / columns;
            GUI.DrawTextureWithTexCoords(rect, atlas, new Rect((col + (flip ? 1 : 0)) * cell,
                (rowCount - 1 - row) / (float)rowCount, flip ? -cell : cell, 1f / rowCount));
        }

        public void Crate(Vector2 center, float angle = 0)
        {
            if (!Painting) return;
            int index = Mathf.Clamp(Mathf.RoundToInt(angle / CratePoseStep) + CratePosesEachSide, 0, cratePoses.Length - 1);
            float radius = ItemSystem.CrateRadius;
            GUI.DrawTexture(new Rect(Mathf.Round(center.x) - radius, Mathf.Round(center.y) - radius, radius * 2, radius * 2),
                cratePoses[index]);
        }

        static Texture2D MakeCratePose(float degrees)
        {
            const int size = (int)(ItemSystem.CrateRadius * 2);
            const float center = size * .5f;
            float radians = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            float extent = c + Mathf.Abs(s);
            Color32 edge = Hex(0x392335), rail = Hex(0xBB783F), inset = Hex(0x6F422E), brace = Hex(0xDE9F61), rim = Gold;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f - center) * extent;
                float dy = (y + .5f - center) * extent;
                int u = Mathf.FloorToInt(center + dx * c + dy * s);
                int v = Mathf.FloorToInt(center - dx * s + dy * c);
                if (u < 0 || u >= size || v < 0 || v >= size) continue;
                int border = Mathf.Min(Mathf.Min(u, v), Mathf.Min(size - 1 - u, size - 1 - v));
                Color32 pixel = edge;
                if (border >= 2) pixel = v <= 3 ? rim : rail;
                if (border >= 5) pixel = Mathf.Abs(u - v) <= 1 || Mathf.Abs(u + v - size + 1) <= 1 ? brace : inset;
                pixels[(size - 1 - y) * size + x] = pixel;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public void Heart(float x, float y, bool full)
        {
            Color c = full ? Danger : Hex(0x55415F);
            Fill(x + 3, y, 6, 3, c); Fill(x + 12, y, 6, 3, c);
            Fill(x, y + 3, 21, 7, c); Fill(x + 3, y + 10, 15, 3, c);
            Fill(x + 6, y + 13, 9, 3, c); Fill(x + 9, y + 16, 3, 3, c);
            if (full) Fill(x + 3, y + 4, 5, 3, Pink);
        }

        public void Spark(float x, float y, int size, Color c)
        {
            Fill(x, y - size, 2, size * 2 + 2, c);
            Fill(x - size, y, size * 2 + 2, 2, c);
        }

        static Texture2D MakeLandscape()
        {
            const int size = 360;
            var color = new Color32[size * size];
            var random = new System.Random(4621);
            Color skyTop = Hex(0x161022), skyBottom = Hex(0x382039);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float band = (y / 5 * 5) / 360f;
                float glow = Mathf.Max(0, 1 - Vector2.Distance(new Vector2(x, y), new Vector2(274, 121)) / 195);
                color[(size - 1 - y) * size + x] = Color.Lerp(Color.Lerp(skyTop, skyBottom, band),
                    Hex(0x53324D), glow * .26f);
            }

            void Dot(int x, int y, Color c)
            {
                if (x >= 0 && x < size && y >= 0 && y < size) color[(size - 1 - y) * size + x] = c;
            }
            for (int i = 0; i < 180; i++)
            {
                int x = random.Next(10, 350), y = random.Next(36, 261);
                Color star = Color.Lerp(Hex(0x493451), Hex(0xA98799), (float)random.NextDouble());
                Dot(x, y, star);
                if (i % 17 == 0) { Dot(x - 1, y, star); Dot(x + 1, y, star); Dot(x, y - 1, star); Dot(x, y + 1, star); }
            }

            for (int y = 67; y < 166; y++)
            for (int x = 231; x < 331; x++)
            {
                int dx = x - 280, dy = y - 113;
                int radius = dx * dx + dy * dy;
                if (radius > 42 * 42) continue;
                Color moon = Color.Lerp(Hex(0xA7748D), Hex(0x54304E), (y - 72) / 83f);
                if (y >= 113 && (y % 8 < 2 || y > 139 && y % 6 < 3))
                    moon = Color.Lerp(moon, Hex(0x583953), .62f);
                if ((x * 17 + y * 31) % 39 == 0) moon = Color.Lerp(moon, Hex(0x4B2B49), .21f);
                Dot(x, y, moon);
            }

            void Ridge(int[] peaks, Color face, Color cap)
            {
                int span = 359 / (peaks.Length - 1);
                for (int x = 0; x < size; x++)
                {
                    int segment = Mathf.Min(peaks.Length - 2, x / span);
                    int ridge = Mathf.RoundToInt(Mathf.Lerp(peaks[segment], peaks[segment + 1], (x - segment * span) / (float)span));
                    ridge = ridge / 2 * 2;
                    for (int y = ridge; y < size; y++) Dot(x, y, y <= ridge + 1 ? cap : face);
                }
            }
            Ridge(new[] { 181, 175, 205, 158, 189, 214, 191, 151, 205, 177, 132, 169, 175, 157, 165, 188 },
                Hex(0x332139), Hex(0x412944));
            Ridge(new[] { 182, 218, 209, 188, 221, 239, 223, 232, 203, 228, 241, 220, 204, 222, 179, 173 },
                Hex(0x25182F), Hex(0x30203A));
            Ridge(new[] { 200, 229, 254, 266, 295, 272, 283, 291, 288, 277, 293, 279, 255, 264, 215, 206 },
                Hex(0x1C1428), Hex(0x281B34));

            for (int y = GameTuning.VoidTop / 2; y < 360; y++)
            for (int x = 0; x < 360; x++)
            {
                int floor = 318 + Mathf.RoundToInt(2 * Mathf.Sin(x / 15f) + 3 * Mathf.Sin(x / 45f));
                if (y < floor) continue;
                Color bottom = Color.Lerp(Hex(0x351B31), Hex(0x0D0918), (y - 314) / 38f);
                Dot(x, y, y == floor ? Color.Lerp(bottom, Hex(0xA44763), .46f) : bottom);
            }
            for (int i = 0; i < 76; i++)
            {
                int x = random.Next(16, 344), y = random.Next(317, 350);
                Dot(x, y, Color.Lerp(Hex(0x441F38), Hex(0xC15D6D), (float)random.NextDouble() * (354 - y) / 38));
                if (i % 4 == 0) Dot(x + 1, y, Hex(0x58314C));
            }

            var result = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            result.SetPixels32(color);
            result.Apply(false, true);
            return result;
        }
    }
}
