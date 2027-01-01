using UnityEngine;
using UnityEngine.SceneManagement;

namespace Slipstream
{
    /// <summary>Two-player race menu. All controls use the same keyboard and mouse selection.</summary>
    public sealed class FrontEnd : MonoBehaviour
    {
        enum Page { Home, Tracks, Guide, Quit }
        Page page;
        int selection;
        bool loading;
        Vector2 lastPointer;
        Texture2D art, footerFade;
        readonly float[] emphasis = new float[3];
        float startedAt, pageOpenedAt;
        Font display;
        GUIStyle type;
        readonly GUIContent content = new GUIContent();

        static readonly Color Ink = new Color32(2, 11, 21, 255);
        static readonly Color White = new Color32(248, 252, 255, 255);
        static readonly Color Aqua = new Color32(160, 224, 129, 255);
        static readonly Color Crimson = new Color32(255, 184, 103, 255);
        static readonly Color Mist = new Color32(199, 216, 230, 255);
        static readonly Color Line = new Color32(158, 200, 222, 76);
        static readonly Color Panel = new Color32(9, 23, 38, 228);
        static readonly Color Shade = new Color32(2, 8, 18, 233);

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            art = MakeWildlinePoster();
            // Impallari Type, SIL OFL. Source: github.com/google/fonts/tree/main/ofl/racingsansone
            display = Resources.Load<Font>("RacingSansOne-Regular");
            // A single filtered strip keeps the key hints legible over road reflections.
            footerFade = new Texture2D(1, 64, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < footerFade.height; y++)
                footerFade.SetPixel(0, y, new Color(0, 0, 0, Mathf.SmoothStep(.88f, 0, y / 63f)));
            footerFade.Apply(false, true);
            startedAt = pageOpenedAt = Time.unscaledTime;
        }

        void OnDestroy()
        {
            if (footerFade) Destroy(footerFade);
            if (art) Destroy(art);
        }

        void Update()
        {
            if (loading) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (page == Page.Home) Open(Page.Quit);
                else Back();
                return;
            }
            int count = page == Page.Guide ? 1 : page == Page.Quit ? 2 : 3;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                selection = (selection + 1) % count;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
                selection = (selection + count - 1) % count;
            for (int i = 0; i < emphasis.Length; i++)
                emphasis[i] = Mathf.MoveTowards(emphasis[i], i == selection ? 1 : 0, 8f * Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space)) Choose();
        }

        void Open(Page target, int focus = 0)
        {
            page = target;
            selection = focus;
            pageOpenedAt = Time.unscaledTime;
            System.Array.Clear(emphasis, 0, emphasis.Length);
        }

        void Back() => Open(Page.Home, page == Page.Guide ? 1 : page == Page.Quit ? 2 : 0);

        void Choose()
        {
            switch (page)
            {
                case Page.Home:
                    Open(selection == 0 ? Page.Tracks : selection == 1 ? Page.Guide : Page.Quit);
                    break;
                case Page.Tracks:
                    if (selection == 2) { Back(); break; }
                    loading = true;
                    SceneManager.LoadSceneAsync(selection + 1);
                    break;
                case Page.Guide:
                    Back();
                    break;
                case Page.Quit:
                    if (selection == 0) { Back(); break; }
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        // Fit a 900-unit-high layout, including a safe area for narrower windows.
        float left, width, height;
        bool pointerMoved, clicked;

        void OnGUI()
        {
            var e = Event.current;
            if (e.type != EventType.Repaint && e.type != EventType.MouseDown) return;
            if (type == null)
                type = new GUIStyle(GUI.skin.label) {
                    padding = new RectOffset(), margin = new RectOffset(),
                    alignment = TextAnchor.MiddleLeft, wordWrap = false,
                    clipping = TextClipping.Overflow, richText = false
                };
            var previous = GUI.matrix;
            var previousColor = GUI.color;
            GUI.color = Color.white;
            if (art) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), art, ScaleMode.ScaleAndCrop);
            else Fill(0, 0, Screen.width, Screen.height, Ink);
            float scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1340f, Screen.height / 900f));
            width = Screen.width / scale;
            height = Screen.height / scale;
            GUI.matrix = Matrix4x4.TRS(new Vector3(0, (height - 900f) * scale / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            left = Mathf.Clamp(width / 16, 78, 140);
            pointerMoved = (lastPointer - e.mousePosition).sqrMagnitude > .1f;
            lastPointer = e.mousePosition;
            clicked = false;

            if (page == Page.Guide || loading)
                Fill(0, (900 - height) / 2, width, height, Shade);
            else if (width < 1500 || height > 900)
                Fill(0, (900 - height) / 2, width, height, new Color(0, .03f, .12f, .31f));

            if (loading)
                Text(left, 393, "LOADING TRACK...", 60, Aqua, true);
            else
            {
                if (page != Page.Guide)
                {
                    GUI.DrawTexture(new Rect(0, 670, width, 230 + (height - 900) * .5f), footerFade);
                    Footer();
                }
                switch (page)
                {
                    case Page.Home: Home(); break;
                    case Page.Tracks: Tracks(); break;
                    case Page.Guide: Guide(); break;
                    case Page.Quit: Quit(); break;
                }
            }
            float fade = Mathf.SmoothStep(.82f, 0, (Time.unscaledTime - startedAt) / .36f);
            if (fade > 0) Fill(0, (900 - height) * .5f, width, height, new Color(0, 0, 0, fade));
            GUI.matrix = previous;
            GUI.color = previousColor;
            if (clicked) Choose();
        }

        void Footer()
        {
            Hint(left, 104, "UP / DOWN", "Navigate");
            Hint(left + 223, 76, "ENTER", "Select");
            if (page != Page.Home) Hint(left + 404, 56, "ESC", "Back");
        }

        void Hint(float x, float w, string key, string label)
        {
            Fill(x, 807, w, 34, Line);
            Fill(x + 1, 808, w - 2, 32, Panel);
            Text(x + 11, 813, key, 16, White);
            Text(x + w + 12, 811, label, 19, Mist);
        }

        void Home()
        {
            Badge(154, "2 PLAYERS    /    LOCAL SPLIT-SCREEN");
            float size = Mathf.Min(111, width * .066f);
            Text(left - 5, 222, "WILD", size, White, true);
            Text(left - 5 + 2 * Mathf.Round(size), 222, "LINE", size, Aqua, true);
            Text(left, 354, "TWO WILDS. ONE FINISH.", 18, Mist, true);
            Button(0, 391, "PLAY");
            Button(1, 482, "HOW TO PLAY");
            Button(2, 573, "QUIT");
        }

        void Tracks()
        {
            Badge(92, "WILDLINE RALLY    /    TWO WORLDS");
            Text(left - 4, 141, "SELECT TRACK", 73, White, true);
            Track(0, 283, "CANOPY RUN  /  SKYROADS 3-3", "FOREST  •  EASIER", "TWIN TIMBER TUNNELS", Aqua);
            Track(1, 455, "RED MESA RUN  /  SKYROADS 8-1", "DESERT  •  HARDER", "SANDSTONE CAUSEWAY", Crimson);
            Button(2, 650, "BACK");
        }

        void Quit()
        {
            Badge(192, "WILDLINE RALLY");
            Text(left - 4, 256, "QUIT GAME?", 76, White, true);
            Button(0, 431, "CANCEL");
            Button(1, 522, "QUIT");
        }

        void Guide()
        {
            left = (width - 1160) / 2;
            Badge(49, "WILDLINE RALLY    /    LOCAL SPLIT-SCREEN");
            Text(left - 3, 91, "HOW TO PLAY", 65, White, true);
            Text(left, 197, "Pass every checkpoint in order. The first driver across the finish line wins the one-lap race.", 23, White);
            Text(left, 236, "Pick a left or right launch pad before each gap. The empty centre lane drops away.", 21, Mist);

            float pads = left + 681;
            Text(left, 323, "CONTROLS", 29, White, true);
            Text(left + 235, 329, "PLAYER 1", 18, Aqua);
            Text(left + 410, 329, "PLAYER 2", 18, Crimson);
            Binding(384, "Accelerate", "W", "Up arrow");
            Binding(439, "Brake / Reverse", "S", "Down arrow");
            Binding(494, "Steer", "A / D", "Left / Right arrows");
            Binding(549, "Drift while steering", "Left Shift", "Right Shift");
            Binding(604, "Reset", "R", "Backspace");
            Binding(659, "Pause / Resume", "Esc", "Esc");

            Text(pads, 323, "TRACK TILES", 29, White, true);
            Text(pads, 384, "Pick one side pad; the centre lane has no jump and falls into the gap.", 20, Mist);
            Tile(pads, 437, "BOOST", "Gain a burst of speed.", new Color32(65, 224, 255, 255));
            Tile(pads, 499, "JUMP", "Launch across a gap.", new Color32(255, 188, 49, 255));
            Tile(pads, 561, "SHIELD", "Block the next slow tile for 5 s.", new Color32(98, 248, 141, 255));
            Tile(pads, 623, "SLOW", "Lose speed temporarily.", new Color32(255, 97, 103, 255));
            Button(0, 761, "BACK");
            Text(left + 391, 788, "Press Esc to return to the main menu.", 18, Mist);
        }

        void Binding(float y, string action, string first, string second)
        {
            Fill(left, y - 12, 607, 1, Line);
            Text(left, y, action, 20, Mist);
            Text(left + 235, y, first, 20, White);
            Text(left + 410, y, second, 20, White);
        }

        void Tile(float x, float y, string title, string effect, Color accent)
        {
            Stripe(x + 3, y + 3, 11, 24, accent);
            Text(x + 30, y, title, 22, accent, true);
            Text(x + 145, y + 1, effect, 20, White);
        }

        void Badge(float y, string label)
        {
            Stripe(left + 2, y, 10, 26, Aqua);
            Stripe(left + 17, y, 10, 26, White);
            Stripe(left + 32, y, 10, 26, Crimson);
            Text(left + 63, y, label, 18, White);
        }

        bool Focus(int index, float y, float w, float h)
        {
            var e = Event.current;
            if (new Rect(left, y, w, h).Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    selection = index;
                    clicked = true;
                    e.Use();
                }
                else if (pointerMoved) selection = index;
            }
            return selection == index;
        }

        // Move the artwork only. The mouse target stays put during every transition.
        float Slide(int index)
        {
            float t = (Time.unscaledTime - pageOpenedAt - .035f * index) / .23f;
            return Mathf.SmoothStep(-22, 0, t);
        }

        void Button(int index, float y, string label)
        {
            bool active = Focus(index, y, 370, 76);
            Color accent = page == Page.Quit && index == 1 ? Crimson : Aqua;
            float x = left + Slide(index);
            float w = Mathf.SmoothStep(331, 365, emphasis[index]);
            Stripe(x, y, w, 76, active ? accent : Panel);
            Stripe(x, y, 4, 76, active ? White : Line);
            Text(x + 30, y + 13, label, 34, active ? Ink : White, true);
            if (active)
            {
                float mark = x + w - 53 + 3 * Mathf.Sin(Time.unscaledTime * 4);
                Text(mark, y + 12, ">>", 32, Ink, true);
            }
        }

        void Track(int index, float y, string name, string stats, string feature, Color accent)
        {
            bool active = Focus(index, y, 548, 151);
            float x = left + Slide(index) + Mathf.SmoothStep(0, 12, emphasis[index]);
            Stripe(x, y, 531, 151, active ? accent : Panel);
            Stripe(x, y, 6, 151, active ? White : accent);
            Text(x + 40, y + 17, index == 0 ? "WILD WORLD  01" : "WILD WORLD  02", 17, active ? Ink : accent);
            Text(x + 34, y + 40, name, 34, active ? Ink : White, true);
            Text(x + 30, y + 91, stats, 18, active ? Ink : Mist);
            Text(x + 30, y + 119, feature, 17, active ? Ink : Mist);
            if (active) Text(x + 465, y + 49, ">>", 36, Ink, true);
        }

        void Text(float x, float y, string value, float size, Color color, bool headline = false)
        {
            type.font = headline && display ? display : GUI.skin.font;
            type.fontStyle = headline && !display ? FontStyle.BoldAndItalic : FontStyle.Normal;
            type.fontSize = Mathf.RoundToInt(size);
            type.normal.textColor = color;
            content.text = value;
            GUI.Label(new Rect(x, y, 1250, size * 1.4f), content, type);
        }

        static Texture2D MakeWildlinePoster()
        {
            const int w = 1600, h = 900;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = y / (float)h;
                float seam = w * (.49f + .13f * t);
                bool forest = x < seam;
                Color top = forest ? new Color32(17, 48, 45, 255) : new Color32(63, 43, 37, 255);
                Color horizon = forest ? new Color32(113, 158, 106, 255) : new Color32(238, 157, 78, 255);
                px[y * w + x] = Color.Lerp(horizon, top, Mathf.SmoothStep(0, 1, t));
            }

            // A cinematic split horizon: layered fir ridges on one side, a glowing mesa on the other.
            Polygon(px, w, h, new Color32(41, 85, 60, 255), new Vector2(0, 258), new Vector2(130, 420), new Vector2(280, 355), new Vector2(430, 500), new Vector2(570, 382), new Vector2(770, 465), new Vector2(840, 285), new Vector2(0, 215));
            Polygon(px, w, h, new Color32(24, 59, 45, 255), new Vector2(0, 205), new Vector2(160, 328), new Vector2(330, 272), new Vector2(485, 380), new Vector2(670, 285), new Vector2(825, 336), new Vector2(825, 175), new Vector2(0, 145));
            Polygon(px, w, h, new Color32(167, 101, 65, 255), new Vector2(760, 270), new Vector2(900, 422), new Vector2(1040, 360), new Vector2(1165, 476), new Vector2(1320, 395), new Vector2(1470, 454), new Vector2(1600, 328), new Vector2(1600, 220), new Vector2(760, 190));
            Polygon(px, w, h, new Color32(121, 72, 52, 255), new Vector2(785, 205), new Vector2(925, 300), new Vector2(1070, 258), new Vector2(1200, 340), new Vector2(1360, 286), new Vector2(1500, 350), new Vector2(1600, 290), new Vector2(1600, 150), new Vector2(785, 150));
            Circle(px, w, h, 1330, 640, 76, new Color32(255, 204, 129, 255));

            // Deep forest silhouettes, set back behind the causeway.
            for (int i = 0; i < 27; i++)
            {
                int x = 16 + i * 28, baseY = 208 + (i % 4) * 13, ht = 95 + (i * 37 % 115), rw = 38 + (i * 11 % 22);
                Color c = i % 3 == 0 ? new Color32(25, 76, 49, 255) : new Color32(16, 58, 42, 255);
                Polygon(px, w, h, c, new Vector2(x - rw, baseY), new Vector2(x, baseY + ht), new Vector2(x + rw, baseY));
                Polygon(px, w, h, new Color32(19, 62, 42, 255), new Vector2(x - rw * .78f, baseY + ht * .24f), new Vector2(x, baseY + ht * .78f), new Vector2(x + rw * .78f, baseY + ht * .24f));
            }
            for (int i = 0; i < 12; i++)
            {
                int x = 1030 + i * 54, y = 230 + (i % 3) * 13;
                Polygon(px, w, h, new Color32(34, 112, 65, 255), new Vector2(x - 10, y), new Vector2(x, y + 44), new Vector2(x + 10, y));
                Polygon(px, w, h, new Color32(34, 112, 65, 255), new Vector2(x - 9, y + 13), new Vector2(x - 23, y + 9), new Vector2(x - 8, y + 5));
            }

            // The road forms the visual spine of the two environments.
            Polygon(px, w, h, new Color32(37, 48, 43, 255), new Vector2(550, 0), new Vector2(1050, 0), new Vector2(830, 372), new Vector2(773, 372));
            DrawLine(px, w, h, 550, 0, 773, 372, 5, new Color32(198, 164, 109, 255));
            DrawLine(px, w, h, 1050, 0, 830, 372, 5, new Color32(198, 164, 109, 255));
            for (int i = 0; i < 7; i++)
            {
                int y = 24 + i * i * 6;
                int half = 15 + i * 18;
                Polygon(px, w, h, new Color32(215, 191, 140, 225), new Vector2(800 - half, y), new Vector2(800 + half, y), new Vector2(800 + half + 5, y + 4), new Vector2(800 - half - 5, y + 4));
            }
            // Two launch marks frame an intentionally empty middle lane.
            for (int k = 0; k < 2; k++)
            {
                int y = 96 + k * 62, half = 45 + k * 18, cx = k == 0 ? 690 : 910;
                Polygon(px, w, h, new Color32(232, 177, 87, 255), new Vector2(cx - half, y), new Vector2(cx + half, y), new Vector2(cx + half - 6, y + 10), new Vector2(cx - half + 6, y + 10));
                DrawLine(px, w, h, cx - 12, y + 2, cx, y + 9, 3, new Color32(255, 242, 201, 255));
                DrawLine(px, w, h, cx, y + 9, cx + 12, y + 2, 3, new Color32(255, 242, 201, 255));
            }
            // Small low-poly car silhouette at the vanishing end of the road.
            Polygon(px, w, h, new Color32(211, 228, 194, 255), new Vector2(742, 124), new Vector2(756, 143), new Vector2(844, 143), new Vector2(859, 124), new Vector2(850, 112), new Vector2(750, 112));
            Polygon(px, w, h, new Color32(51, 69, 57, 255), new Vector2(768, 138), new Vector2(782, 151), new Vector2(820, 151), new Vector2(834, 138));

            // Soft dark falloff keeps the type readable without restoring the old city cover.
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float vignette = Mathf.Clamp01((x / (float)w) * .34f + (y / (float)h) * .16f);
                int i = y * w + x;
                px[i] = Color.Lerp(new Color32(7, 18, 20, 255), px[i], .44f + vignette);
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { name = "Wildline Rally — forest and mesa poster", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels(px);
            texture.Apply(false, true);
            return texture;
        }

        static void Polygon(Color[] pixels, int w, int h, Color color, params Vector2[] points)
        {
            int minX = w - 1, maxX = 0, minY = h - 1, maxY = 0;
            foreach (var p in points) { minX = Mathf.Min(minX, Mathf.FloorToInt(p.x)); maxX = Mathf.Max(maxX, Mathf.CeilToInt(p.x)); minY = Mathf.Min(minY, Mathf.FloorToInt(p.y)); maxY = Mathf.Max(maxY, Mathf.CeilToInt(p.y)); }
            minX = Mathf.Clamp(minX, 0, w - 1); maxX = Mathf.Clamp(maxX, 0, w - 1); minY = Mathf.Clamp(minY, 0, h - 1); maxY = Mathf.Clamp(maxY, 0, h - 1);
            for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
            {
                bool inside = false;
                for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                    if (((points[i].y > y) != (points[j].y > y)) && x < (points[j].x - points[i].x) * (y - points[i].y) / (points[j].y - points[i].y) + points[i].x) inside = !inside;
                if (inside) pixels[y * w + x] = color;
            }
        }

        static void Circle(Color[] pixels, int w, int h, int cx, int cy, int radius, Color color)
        {
            int r2 = radius * radius;
            for (int y = Mathf.Max(0, cy - radius); y < Mathf.Min(h, cy + radius); y++)
            for (int x = Mathf.Max(0, cx - radius); x < Mathf.Min(w, cx + radius); x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2) pixels[y * w + x] = color;
        }

        static void DrawLine(Color[] pixels, int w, int h, int x0, int y0, int x1, int y1, int thick, Color color)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                for (int oy = -thick; oy <= thick; oy++) for (int ox = -thick; ox <= thick; ox++)
                {
                    int x = x0 + ox, y = y0 + oy;
                    if (x >= 0 && x < w && y >= 0 && y < h) pixels[y * w + x] = color;
                }
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        static void Stripe(float x, float y, float w, float h, Color color)
        {
            var previous = GUI.matrix;
            var tilt = Matrix4x4.identity;
            tilt.m01 = -.22f;
            tilt.m03 = .22f * (y + h * .5f);
            GUI.matrix = previous * tilt;
            Fill(x, y, w, h, color);
            GUI.matrix = previous;
        }

        static void Fill(float x, float y, float w, float h, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
