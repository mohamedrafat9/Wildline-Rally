using UnityEngine;
using System;
using Phase = Slipstream.RaceDirector.Phase;

namespace Slipstream
{
    public sealed class RaceDisplay : MonoBehaviour
    {
        static readonly Color Ink = new Color32(3, 9, 22, 255);
        static readonly Color White = new Color32(248, 252, 255, 255);
        static readonly Color Ice = new Color32(199, 219, 239, 255);
        static readonly Color Line = new Color32(200, 225, 255, 71);
        static readonly Color[] Paint = { new Color32(50, 241, 255, 255), new Color32(255, 102, 82, 255) };
        static readonly string[] PauseActions = { "RESUME", "RESTART RACE", "MAIN MENU" };
        static readonly string[] ResultActions = { "RACE AGAIN", "SWITCH TRACK", "MAIN MENU" };
        static readonly string[] Bindings = {
            "WASD   Drive       LEFT SHIFT   Drift       R   Reset",
            "ARROWS   Drive       RIGHT SHIFT   Drift       BACKSPACE   Reset"
        };
        static readonly string[] Count = { "GO", "1", "2", "3" };
        static readonly Color Boost = new Color32(75, 218, 255, 255);
        static readonly Color Jump = new Color32(255, 200, 61, 255);
        static readonly Color Shield = new Color32(96, 255, 161, 255);
        static readonly Color Slow = new Color32(255, 85, 122, 255);
        static readonly Color Drift = new Color32(200, 156, 255, 255);
        readonly GUIContent content = new GUIContent();
        readonly string[] speedText = new string[240];
        readonly string[] details = new string[2];
        readonly int[] previousGate = { -1, -1 }, previousLap = { -1, -1 };
        RaceDirector race;
        GUIStyle normal, title, menu;
        Font dashboard, headings;
        Texture2D corner, meter, flags;
        int choice;
        Phase last;
        float cx, height;
        Vector2 previousPointer;

        void Awake()
        {
            race = GetComponent<RaceDirector>();
            // Each meter uses two clipped draws regardless of the number of segments.
            // The alpha masks are built once and shared by both sides of the split.
            corner = Mask("Corner falloff", 96, 48, (x, y) =>
                (1 - Mathf.SmoothStep(0, 1, (x - .38f) / .62f)) *
                (1 - Mathf.SmoothStep(0, 1, (y - .15f) / .85f)));
            meter = Mask("Speed segments", 576, 48, (x, y) =>
            {
                float cell = (x - y * .023f) * 18.5f;
                int bar = Mathf.FloorToInt(cell);
                if (bar < 0 || bar >= 18 || cell - bar > .76f) return 0f;
                return y < .35f + bar * .038f ? 1f : 0f;
            });
            flags = Mask("Finish flag", 384, 72, (x, y) =>
            {
                int square = Mathf.FloorToInt((x - y * .055f) * 16) + Mathf.FloorToInt(y * 3);
                return (square & 1) == 0 ? 1 - x : 0f;
            });
            // Give the in-race display its own atlas. Reserving the persistent
            // labels first keeps the menu's large headline from evicting them.
            var face = Resources.Load<Font>("RacingSansOne-Regular");
            if (!face) return;
            dashboard = Resources.Load<Font>("Meter") ?? face;
            dashboard.RequestCharactersInTexture("P12", 28, FontStyle.Normal);
            dashboard.RequestCharactersInTexture("1st2nd", 26, FontStyle.Normal);
            dashboard.RequestCharactersInTexture("0123456789", 53, FontStyle.Normal);
            dashboard.RequestCharactersInTexture("0123456789:.", 30, FontStyle.Normal);
            dashboard.RequestCharactersInTexture("321GO", 70, FontStyle.Normal);
            dashboard.RequestCharactersInTexture("SLOWJUMPBTHIEDRF", 22, FontStyle.Normal);
            headings = face;
            headings.RequestCharactersInTexture("PLAYER 12WINSDU", 64, FontStyle.Normal);
            headings.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ >", 28, FontStyle.Normal);
        }

        static Texture2D Mask(string name, int width, int height, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[x + y * width] = new Color32(255, 255, 255,
                        (byte)(255 * alpha((x + .5f) / width, (y + .5f) / height)));
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        void OnDestroy()
        {
            if (corner) Destroy(corner);
            if (meter) Destroy(meter);
            if (flags) Destroy(flags);
        }

        void Update()
        {
            if (!race) return;
            if (race.State != last) { last = race.State; choice = 0; }
            if (last != Phase.Paused && last != Phase.Results) return;
            if (Input.GetKeyDown(KeyCode.DownArrow)) choice = (choice + 1) % 3;
            if (Input.GetKeyDown(KeyCode.UpArrow)) choice = (choice + 2) % 3;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Select(choice);
        }

        void Select(int index)
        {
            int current = gameObject.scene.buildIndex;
            if (index == 2) race.Load(0);
            else if (race.State == Phase.Paused && index == 0) race.TogglePause();
            else if (race.State == Phase.Results && index == 1) race.Load(3-current);
            else race.Load(current);
        }

        void OnGUI()
        {
            var e = Event.current;
            if (!race || race.Drivers[0] == null || race.Drivers[1] == null) return;
            bool overlay = race.State == Phase.Results || race.State == Phase.Paused;
            if (e.type != EventType.Repaint && !(overlay && e.type == EventType.MouseDown)) return;
            if (title == null)
            {
                normal = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold, padding = new RectOffset(), margin = new RectOffset(),
                    wordWrap = false, richText = false, clipping = TextClipping.Overflow
                };
                title = new GUIStyle(normal) { font = dashboard ? dashboard : GUI.skin.font,
                    fontStyle = dashboard ? FontStyle.Normal : FontStyle.BoldAndItalic };
                menu = new GUIStyle(title) { font = headings ? headings : title.font };
            }

            var matrix = GUI.matrix;
            var tint = GUI.color;
            // A narrow window always has at least 570 layout units per driver.
            float scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1140f, Screen.height / 800f));
            cx = Screen.width / (2 * scale);
            height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.color = Color.white;
            string time = TimeSpan.FromSeconds(race.Elapsed).ToString(@"mm\:ss\.ff");
            int clicked = -1;
            if (overlay) clicked = Overlay(time, race.State == Phase.Results);
            else
            {
                Box(cx - 1.5f, 0, 3, height, Ink);
                DriverHUD(0);
                DriverHUD(1);
                Timing(time);
                if (race.State == Phase.Ready || race.Elapsed < .7f) Countdown();
            }
            previousPointer = e.mousePosition;
            GUI.matrix = matrix;
            GUI.color = tint;
            if (clicked >= 0) Select(clicked);
        }

        void Timing(string time)
        {
            // The two progress lines share a scale, so even a small lead is visible.
            Darken(cx - 213, 0, 213, 111, true, true);
            Darken(cx, 0, 213, 111, false, true);
            Label(cx - 112, 10, 224, 17, race.TrackName, 13, Ice);
            Label(cx - 112, 23, 224, 39, time, 30, White, title);
            for (int i = 0; i < 2; i++)
            {
                float y = 64 + i * 6;
                Box(cx - 91, y, 182, 3, Line);
                Box(cx - 91, y, Mathf.Max(4f, 182 * race.Progress(race.Drivers[i])), 3, Paint[i]);
            }
        }

        void DriverHUD(int i)
        {
            bool right = i == 1;
            var d = race.Drivers[i];
            var color = Paint[i];
            Darken(right ? 2 * cx - 444 : 0, 0, 444, 143, right, true);
            float x = right ? 2 * cx - 87 : 30;
            Stripe(x, 22, 57, 36, color);
            Stripe(x + (right ? -8 : 61), 22, 4, 36, color);
            Label(x, 19, 57, 39, right ? "P2" : "P1", 28, Ink, title);
            Label(x + (right ? -78 : 76), 18, 60, 40, race.Leads(i) ? "1st" : "2nd", 26, White, title);
            if (previousGate[i] != d.Next || previousLap[i] != d.LapsDone)
            {
                previousGate[i] = d.Next;
                previousLap[i] = d.LapsDone;
                details[i] = "LAP  " + Mathf.Min(race.LapCount, 1 + d.LapsDone) + "/" + race.LapCount
                    + "      GATES  " + d.Next + "/" + race.GateCount;
            }
            Label(right ? x - 267 : x + 143, 21, 180, 37, details[i], 15, Ice, normal,
                right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            if (d.MessageUntil > race.Elapsed)
            {
                float notice = right ? 2 * cx - 265 : 28;
                Stripe(notice, 69, 237, 29, new Color32(3, 9, 22, 222));
                Label(notice, 69, 237, 29, d.Message, 14, color);
            }

            // Keep the central driving line clear, especially on a small split screen.
            Darken(right ? 2 * cx - 355 : 0, height - 182, 355, 182, right, false);
            float sx = right ? 2 * cx - 205 : 28;
            int speed = Mathf.Clamp(Mathf.RoundToInt(d.Car.SpeedKph), 0, speedText.Length - 1);
            if (speedText[speed] == null) speedText[speed] = speed.ToString();
            Label(sx - 2, height - 112, 107, 75, speedText[speed], 53, White, title, TextAnchor.MiddleRight);
            Label(sx + 115, height - 80, 64, 31, "KM/H", 17, color, normal, TextAnchor.MiddleLeft);
            Image(sx, height - 44, 177, 17, meter, Line, new Rect(0,0,1,1));
            float fraction = Mathf.Clamp01(d.Car.SpeedKph / 174f);
            if (fraction > .001f)
                Image(sx, height - 44, 177 * fraction, 17, meter, color, new Rect(0,0,fraction,1));
            string effect = d.Car.EffectLabel;
            if (!string.IsNullOrEmpty(effect))
            {
                float ex = right ? cx + 27 : cx - 145;
                Color tint = effect == "BOOST" ? Boost : effect == "JUMP" ? Jump :
                    effect == "SHIELD" ? Shield : effect == "SLOW" ? Slow : Drift;
                Stripe(ex, height - 74, 118, 40, Ink);
                Label(ex, height - 77, 118, 42, effect, 22, tint, title);
                Box(ex - 4, height - 34, 118, 5, Line);
                Box(ex - 4, height - 34, 118 * d.Car.EffectFraction, 5, tint);
            }
            if (race.State == Phase.Ready)
            {
                float middle = (i + .5f) * cx;
                Stripe(middle - 238, 111, 476, 37, new Color32(3, 9, 22, 224));
                Label(middle - 238, 111, 476, 37, Bindings[i], 15, color);
            }
        }

        void Countdown()
        {
            bool go = race.State == Phase.Racing;
            int count = go ? 0 : Mathf.Clamp(Mathf.CeilToInt(race.Countdown), 1, 3);
            float y = height * .39f;
            float pulse = Mathf.Clamp01(go ? 1 - race.Elapsed / .7f : race.Countdown - count + 1);
            float wing = 9 + 31 * pulse * pulse;
            Stripe(cx - 63, y - 44, 126, 88, go ? Paint[0] : Ink);
            Stripe(cx - 70 - wing, y - 44, wing, 88, Paint[0]);
            Stripe(cx + 70, y - 44, wing, 88, Paint[1]);
            Label(cx - 75, y - 53, 150, 100, Count[count], 70, go ? Ink : White, title);
        }

        int Overlay(string time, bool done)
        {
            var e = Event.current;
            bool moved = (e.mousePosition - previousPointer).sqrMagnitude > .1f;
            float x = cx - 475, y = height * .5f - 124, controls = cx + 108;
            Color accent = done ? Paint[race.Winner - 1] : Paint[0];
            Box(0, 0, 2 * cx, height, new Color32(2, 7, 19, 211));
            Darken(0, 0, 2 * cx, height, false, false);
            if (done)
                Image(x, y - 76, 305, 57, flags, new Color(accent.r, accent.g, accent.b, .42f), new Rect(0,0,1,1));
            else
            {
                Stripe(x + 5, y - 59, 14, 38, accent);
                Stripe(x + 27, y - 59, 14, 38, accent);
            }
            Label(x, y, 540, 27, race.TrackName, 18, accent, normal, TextAnchor.MiddleLeft);
            string heading = done ? "PLAYER " + race.Winner + " WINS" : "PAUSED";
            Label(x - 3, y + 20, 550, 92, heading, 64, White, menu, TextAnchor.MiddleLeft);
            Box(x, y + 124, 469, 1, Line);
            Label(x, y + 143, 170, 40, done ? "FINISH TIME" : "RACE TIME", 16, Ice, normal, TextAnchor.MiddleLeft);
            Label(x + 142, y + 140, 235, 42, time, 30, White, title, TextAnchor.MiddleLeft);
            if (done)
                Label(x, y + 196, 490, 30, "Player " + (3 - race.Winner) + " placed second.", 18, Ice,
                    normal, TextAnchor.MiddleLeft);

            var actions = done ? ResultActions : PauseActions;
            int clicked = -1;
            for (int i = 0; i < actions.Length; i++)
            {
                var r = new Rect(controls, y + i * 84, 358, 70);
                if (r.Contains(e.mousePosition))
                {
                    if (e.type == EventType.MouseDown && e.button == 0) { choice = clicked = i; e.Use(); }
                    else if (moved) choice = i;
                }
            }
            for (int i = 0; i < actions.Length; i++)
            {
                bool active = i == choice;
                float top = y + i * 84;
                Stripe(controls, top, active ? 358 : 341, 70, active ? accent : new Color32(16, 34, 57, 237));
                Stripe(controls, top, 4, 70, active ? White : Line);
                Label(controls + 28, top - 3, 260, 70, actions[i], 28, active ? Ink : White, menu, TextAnchor.MiddleLeft);
                if (active) Label(controls + 290, top - 3, 46, 70, ">>", 28, Ink, menu);
            }
            Box(x, y + 291, 949, 1, Line);
            Label(x, y + 309, 949, 32, done ? "UP / DOWN    Navigate         ENTER    Select" :
                "UP / DOWN    Navigate         ENTER    Select         ESC    Resume", 16, Ice, normal, TextAnchor.MiddleLeft);
            return clicked;
        }

        void Darken(float x, float y, float w, float h, bool right, bool top)
        {
            Image(x, y, w, h, corner, new Color32(2, 7, 20, 226),
                new Rect(right ? 1 : 0, top ? 1 : 0, right ? -1 : 1, top ? -1 : 1));
        }

        static void Image(float x, float y, float w, float h, Texture2D texture, Color c, Rect uv)
        {
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, w, h), texture, uv);
            GUI.color = Color.white;
        }

        static void Box(float x, float y, float w, float h, Color c)
        {
            if (w <= 0) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Stripe(float x, float y, float w, float h, Color color)
        {
            var prior = GUI.matrix;
            var tilt = Matrix4x4.identity;
            tilt.m01 = -.22f;
            tilt.m03 = .22f * (y + h * .5f);
            GUI.matrix = prior * tilt;
            Box(x, y, w, h, color);
            GUI.matrix = prior;
        }

        void Label(float x, float y, float w, float h, string text, int size, Color c, GUIStyle style = null,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            style = style ?? normal;
            style.alignment = alignment;
            style.fontSize = size;
            style.normal.textColor = c;
            content.text = text;
            GUI.Label(new Rect(x, y, w, h), content, style);
        }
    }
}
