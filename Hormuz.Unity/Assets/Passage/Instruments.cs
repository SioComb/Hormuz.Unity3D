using UnityEngine;

namespace Passage
{
    public sealed class Instruments
    {
        public ChartPanel Chart { get; }
        GUIStyle font;
        readonly Font noticeFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 17);
        GUIStyle noticeStyle;
        static readonly Color Ink = new Color(.025f, .085f, .13f, .86f);
        static readonly Color Muted = new Color(.65f, .80f, .82f);
        static readonly Color Gold = new Color(1, .77f, .39f);
        public Overview Route { get; }
        public Instruments(Coast coast)
        {
            Chart = new ChartPanel(coast);
            Route = new Overview(coast);
        }
        public void Dispose()
        {
            Object.Destroy(noticeFont);
            Chart.Dispose();
            Route.Dispose();
        }

        public static string TravelReason(TravelBlock reason) => reason switch
        {
            TravelBlock.EngineInput => "機関操作中",
            TravelBlock.Turning => "旋回中",
            TravelBlock.OffCourse => "コース外",
            TravelBlock.NearWaypoint => "案内点に接近中",
            TravelBlock.NotAhead => "前進速度が不足",
            TravelBlock.Heading => "航路との方位差が10°以上",
            _ => null
        };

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

        public void Draw(Helm game)
        {
            if (Event.current.type != EventType.Repaint) return;
            font ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
            var save = GUI.matrix;
            float scale = ChartPanel.DisplayScale(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var run = game.Run;
            var ship = run.Ship;
            if (game.ShowMap && Route.Image) GUI.DrawTexture(Overview.Layout(w, h), Route.Image);
            else
            {
                Panel(28, 28, 285, 137, Ink);
                Panel(28, 28, 4, 137, Gold);
                Label(48, 37, $"{run.Guide.Leg:00}    /    {Voyage.Region(run.Guide.Leg)}", 14, Gold, 260);
                Label(48, 61, $"Arabian Sea   {run.DistanceToFinish / 1000:0.0} km", 21, Color.white, 265);
                Label(48, 99, $"{game.Now:yyyy-MM-dd HH:mm:ss}   UTC+04:00", 15, Color.white, 260);
                Label(48, 128, "M  Map     T  Departure     H  Horn", 14, Muted, 260);
                GUI.DrawTexture(ChartPanel.Layout(w), Chart.Image);
            }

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
            Dial(427, "TRAVEL", $"{game.Rate}x", Gold);
            string reason = TravelReason(game.TravelNotice);
            if (run.Status == Outcome.Sailing && reason != null)
            {
                noticeStyle ??= new GUIStyle(font)
                {
                    font = noticeFont, fontSize = 17, alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Gold }
                };
                var notice = game.ShowMap ? new Rect(w - 523, y + 6, 340, 40) : new Rect(213, y - 46, 340, 40);
                Panel(notice.x, notice.y, notice.width, notice.height, Ink);
                GUI.Label(notice, "早送り不可　" + reason, noticeStyle);
            }
            Panel(47, y + 77, 88, 3, new Color(.28f, .43f, .49f));
            Panel(47, y + 77, 88 * Mathf.Clamp01(Mathf.Abs(ship.Speed) / (18 * Pilot.Knot)), 3, Gold);
            Panel(w - 523, h - 67, 495, 37, Ink);
            Label(w - 510, h - 62, "W/S   Engine      A/D   Helm      SPACE   Idle      1–4   Time      R   Reset", 14, Muted, 485);
            if (run.Status != Outcome.Sailing)
            {
                Panel(w / 2 - 230, h / 2 - 62, 460, 124, Ink);
                Label(w / 2 - 230, h / 2 - 38, run.Status == Outcome.Arrived ? "Passage complete" : "Aground", 32, Color.white, 460, TextAnchor.MiddleCenter);
                Label(w / 2 - 230, h / 2 + 12, "R   /   Restart voyage", 17, Gold, 460, TextAnchor.MiddleCenter);
            }
            if (game.EditingTime)
            {
                float x = w / 2 - 262, top = h / 2 - 108;
                Panel(x, top, 524, 216, new Color(.022f, .078f, .12f, .98f));
                Label(x + 28, top + 18, "DEPARTURE     /     UTC+04:00     /     PAUSED", 17, Gold, 475);
                var draft = game.Clock.Draft;
                string[] values = { $"{draft.Year:0000}", $"{draft.Month:00}", $"{draft.Day:00}", $"{draft.Hour:00}", $"{draft.Minute:00}" };
                string[] fields = { "YEAR", "MONTH", "DAY", "HOUR", "MIN" };
                for (int i = 0; i < values.Length; i++)
                {
                    float left = x + 28 + i * 95;
                    Label(left, top + 60, fields[i], 13, Muted);
                    Label(left, top + 82, values[i], 28, game.Clock.Field == i ? Gold : Color.white);
                    if (game.Clock.Field == i) Panel(left, top + 125, 69, 3, Gold);
                }
                Label(x + 28, top + 144, "Left / Right   Select field        Up / Down   Change", 15, Muted, 480);
                Label(x + 28, top + 174, "Enter   Restart voyage at this time        Esc   Cancel", 16, Color.white, 480);
            }
            GUI.matrix = save;
        }
    }
}
