using UnityEngine;

namespace Passage
{
    // A north-up chart in the same projection as the simulation. Only rebuild on a grid change.
    public sealed class Instruments
    {
        const int Pixels = 192;
        const int Metres = 600;
        readonly Coast coast;
        readonly Texture2D map = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false);
        readonly Color32[] buffer = new Color32[Pixels * Pixels];
        readonly System.Collections.Generic.List<float> crossings = new System.Collections.Generic.List<float>();
        Vector2 centre = Vector2.positiveInfinity;
        GUIStyle font;
        static readonly Color Ink = new Color(.025f, .085f, .13f, .86f);
        static readonly Color Muted = new Color(.65f, .80f, .82f);
        static readonly Color Gold = new Color(1, .77f, .39f);
        public Instruments(Coast coast) { this.coast = coast; map.wrapMode = TextureWrapMode.Clamp; }
        public void Dispose() => Object.Destroy(map);

        void Chart(Vector2 point)
        {
            if ((centre - point).sqrMagnitude < 4000000) return;
            centre = new Vector2(Mathf.Round(point.x / 1000) * 1000, Mathf.Round(point.y / 1000) * 1000);
            for (int y = 0; y < Pixels; y++)
            {
                float north = centre.y + (y - Pixels / 2) * Metres;
                crossings.Clear();
                foreach (var e in coast.Edges) if (e.Crosses(north)) crossings.Add(e.At(north));
                crossings.Sort();
                int i = 0;
                for (int x = 0; x < Pixels; x++)
                {
                    float east = centre.x + (x - Pixels / 2) * Metres;
                    while (i < crossings.Count && crossings[i] <= east) i++;
                    buffer[y * Pixels + x] = (i & 1) == 1 ? new Color32(181, 150, 111, 255)
                        : (x % 32 == 0 || y % 32 == 0) ? new Color32(37, 77, 89, 255) : new Color32(19, 54, 69, 255);
                }
            }
            map.SetPixels32(buffer);
            map.Apply(false);
        }

        void Label(float x, float y, string value, int size, Color color, float width = 200, TextAnchor align = TextAnchor.MiddleLeft)
        {
            font.fontSize = size; font.alignment = align; font.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, size + 10), value, font);
        }

        static void Panel(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        static void Line(Vector2 a, Vector2 b, float w, Color color)
        {
            var saved = GUI.matrix;
            Vector2 d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Panel(a.x, a.y - w / 2, d.magnitude, w, color);
            GUI.matrix = saved;
        }

        public void Draw(Helm game)
        {
            if (Event.current.type != EventType.Repaint) return;
            font ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
            var save = GUI.matrix;
            float scale = Mathf.Min(Screen.height / 800f, Screen.width / 1140f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var run = game.Run;
            var ship = run.Ship;
            Vector2 target = PassageRun.Guide[run.Leg] - ship.Position;
            float desired = Mathf.Repeat(Mathf.Atan2(target.x, target.y) * Mathf.Rad2Deg, 360);
            Panel(28, 28, 285, 78, Ink);
            Panel(28, 28, 4, 78, Gold);
            Label(48, 37, run.Leg == 1 ? "01    /    STRAIT OF HORMUZ" : run.Leg == 2 ? "02    /    THE NARROWS" : "03    /    GULF OF OMAN", 14, Gold, 260);
            Label(48, 61, $"Arabian Sea   {run.DistanceToFinish / 1000:0.0} km", 21, Color.white, 265);

            float mx = w - 232;
            Panel(mx, 28, 204, 235, Ink);
            Chart(ship.Position);
            GUI.DrawTexture(new Rect(mx + 6, 34, 192, 192), map);
            Vector2 Plot(Vector2 p) => new Vector2(mx + 102, 130) + Vector2.Scale(p - centre, new Vector2(1, -1)) / Metres;
            void PlotLine(Vector2 a, Vector2 b, Color color)
            {
                var start = Plot(a); var end = Plot(b);
                if (!Clip(ref start, ref end, mx + 7)) return;
                Line(start, end, 1.8f, color);
            }
            for (int i = 1; i < PassageRun.Guide.Length; i++)
                PlotLine(PassageRun.Guide[i - 1], PassageRun.Guide[i], new Color(.55f, .92f, .91f, .74f));
            PlotLine(PassageRun.South, PassageRun.North, Gold);
            Vector2 pos = Plot(ship.Position), forward = new Vector2(ship.Forward.x, -ship.Forward.y);
            Line(pos - forward * 7, pos + forward * 8, 5, Gold);
            Line(pos + forward * 8, pos + Vector2.Perpendicular(forward) * 5, 3, Gold);
            Line(pos + forward * 8, pos - Vector2.Perpendicular(forward) * 5, 3, Gold);
            Label(mx + 14, 39, "N", 14, Color.white);
            Label(mx + 14, 232, $"NEXT   {Mathf.RoundToInt(desired) % 360:000}°", 14, Gold);
            Label(mx + 108, 232, $"{target.magnitude / 1000:0} km", 14, Muted, 80, TextAnchor.MiddleRight);

            float y = h - 123;
            Panel(28, y, 525, 93, Ink);
            void Dial(float dx, string title, string value, Color color)
            {
                Label(47 + dx, y + 11, title, 13, Muted);
                Label(47 + dx, y + 36, value, 25, color);
            }
            Dial(0, "SPEED   /   KN", $"{ship.Speed / Pilot.Knot:0.0}", Color.white);
            Dial(102, "HEADING", $"{Mathf.RoundToInt(ship.Heading) % 360:000}°", Color.white);
            Dial(219, "ENGINE", $"{game.Throttle * 100:0}%", Gold);
            Dial(328, "RUDDER", $"{ship.Rudder * 35:+0;-0;0}°", Color.white);
            Dial(427, "TRAVEL", $"{game.Rate:0}x", Gold);
            Panel(47, y + 77, 88, 3, new Color(.28f, .43f, .49f));
            Panel(47, y + 77, 88 * Mathf.Clamp01(Mathf.Abs(ship.Speed) / (18 * Pilot.Knot)), 3, Gold);
            Panel(w - 523, h - 67, 495, 37, Ink);
            Label(w - 510, h - 62, "W/S   Engine      A/D   Helm      SPACE   Idle      1–4   Travel      R   Reset", 14, Muted, 485);
            if (run.Status != Outcome.Sailing)
            {
                Panel(w / 2 - 230, h / 2 - 62, 460, 124, Ink);
                Label(w / 2 - 230, h / 2 - 38, run.Status == Outcome.Arrived ? "Passage complete" : "Aground", 32, Color.white, 460, TextAnchor.MiddleCenter);
                Label(w / 2 - 230, h / 2 + 12, "R   /   Restart voyage", 17, Gold, 460, TextAnchor.MiddleCenter);
            }
            GUI.matrix = save;
        }

        static bool Clip(ref Vector2 a, ref Vector2 b, float left)
        {
            Vector2 delta = b - a;
            float enter = 0, exit = 1;
            for (int i = 0; i < 2; i++)
            {
                float min = i == 0 ? left : 35;
                if (Mathf.Abs(delta[i]) < .001f)
                {
                    if (a[i] < min || a[i] > min + 190) return false;
                    continue;
                }
                float p = (min - a[i]) / delta[i], q = (min + 190 - a[i]) / delta[i];
                enter = Mathf.Max(enter, Mathf.Min(p, q));
                exit = Mathf.Min(exit, Mathf.Max(p, q));
            }
            b = a + delta * exit; a += delta * enter;
            return enter <= exit;
        }
    }
}
