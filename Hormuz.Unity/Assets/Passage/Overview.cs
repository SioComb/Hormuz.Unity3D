using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    // Fixed north-up chart. Positions and distances stay in projected metres until drawing.
    public sealed class Overview
    {
        const int Width = 1024, Height = 552;
        public const int Bar = 48;
        const int FullHeight = Height + Bar * 2;
        const float Scale = 1500;
        static readonly Vector2 Centre = new Vector2(-92000, -40000);
        static readonly Color Ink = new Color(.025f, .08f, .12f);
        static readonly Color Route = new Color(.36f, .94f, .87f);
        static readonly Color Traffic = new Color(1, .60f, .53f);
        static readonly Color Gold = new Color(1, .79f, .37f);
        readonly Coast coast;
        Texture2D land;
        bool[] dry;
        readonly List<Vector2> symbols = new();

        public Overview(Coast coast) => this.coast = coast;
        public RenderTexture Image { get; private set; }
        public static Rect Layout(float w, float h) =>
            new Rect((w - Width) / 2, (h - FullHeight - 108) / 2, Width, FullHeight);
        public void Dispose()
        {
            Object.Destroy(land);
            if (!Image) return;
            Image.Release();
            Object.Destroy(Image);
        }
        public static Vector2 Plot(Vector2 world)
        {
            var delta = (world - Centre) / Scale;
            return new Vector2(Width / 2 + delta.x, Height / 2 - delta.y);
        }
        public static Vector2 Unplot(Vector2 point) =>
            Centre + new Vector2(point.x - Width / 2, Height / 2 - point.y) * Scale;

        // The last guide point lies beyond the finish. Trim the line at the crossing.
        static Vector2 Finish()
        {
            var a = Voyage.Guide[^2];
            var leg = Voyage.Guide[^1] - a;
            var normal = Vector2.Perpendicular(PassageRun.North - PassageRun.South);
            return a + leg * (Vector2.Dot(PassageRun.South - a, normal) / Vector2.Dot(leg, normal));
        }

        public static readonly Vector2 End = Finish();
        static Vector2 Point(int i) => i == Voyage.Guide.Length - 1 ? End : Voyage.Guide[i];
        public static float Remaining(PassageRun run)
        {
            if (run.Status == Outcome.Arrived) return 0;
            int next = run.Guide.Leg;
            float metres = Vector2.Distance(run.Ship.Position, Point(next));
            for (int i = next + 1; i < Voyage.Guide.Length; i++)
                metres += Vector2.Distance(Point(i - 1), Point(i));
            return metres;
        }

        void Bake()
        {
            Image = new RenderTexture(Width * 2, FullHeight * 2, 0, RenderTextureFormat.ARGB32);
            land = new Texture2D(Width, FullHeight, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Width * FullHeight];
            dry = new bool[Width * Height];
            System.Array.Fill(pixels, new Color32(7, 21, 31, 255));
            var hits = new List<float>();
            for (int y = 0; y < Height; y++)
            {
                coast.Crossings(Centre.y + (y + .5f - Height / 2) * Scale, hits);
                int edge = 0;
                for (int x = 0; x < Width; x++)
                {
                    float east = Centre.x + (x + .5f - Width / 2) * Scale;
                    while (edge < hits.Count && hits[edge] <= east) edge++;
                    bool ashore = (edge & 1) != 0;
                    dry[(Height - 1 - y) * Width + x] = ashore;
                    pixels[(y + Bar) * Width + x] = ashore ? new Color32(98, 94, 81, 255)
                        : (x % 64 == 0 || y % 64 == 0) ? new Color32(35, 75, 89, 255)
                        : new Color32(15, 49, 66, 255);
                }
            }
            land.SetPixels32(pixels);
            land.Apply(false, true);
        }

        static void Line(Vector2 a, Vector2 b, Color colour, float width)
        {
            Vector2 side = Vector2.Perpendicular((b - a).normalized) * (width * .5f);
            GL.Color(colour);
            GL.Vertex(a - side); GL.Vertex(a + side);
            GL.Vertex(b + side); GL.Vertex(b - side);
        }

        static void Arrow(Vector2 p, float heading, Color colour, float size)
        {
            var d = Vector2.Scale(Pilot.Direction(heading), new Vector2(1, -1)) * size;
            var wing = Vector2.Perpendicular(d) * .58f;
            void Shape(Vector2 length, Vector2 span, Color fill)
            {
                GL.Color(fill);
                GL.Vertex(p + length);
                GL.Vertex(p - length * .72f + span);
                GL.Vertex(p - length * .4f);
                GL.Vertex(p - length * .72f - span);
            }
            Shape(d * 1.45f, wing * 1.5f, Ink);
            Shape(d, wing, colour);
        }

        // Check the same north-up raster that is visible under the symbols.
        bool Water(Vector2 point, int radius)
        {
            int x = Mathf.FloorToInt(point.x), y = Mathf.FloorToInt(point.y);
            if (x < radius || x >= Width - radius || y < radius || y >= Height - radius) return false;
            for (int j = y - radius; j <= y + radius; j++)
                for (int i = x - radius; i <= x + radius; i++)
                    if (dry[j * Width + i]) return false;
            return true;
        }

        bool Clear(Vector2 point, Vector2 ship)
        {
            if ((point - ship).sqrMagnitude < 28 * 28) return false;
            foreach (var other in symbols)
                if ((point - other).sqrMagnitude < 19 * 19) return false;
            return true;
        }

        Vector2 Label(Vector2 point, Vector2 ship)
        {
            if (Clear(point, ship) && Water(point, 7)) return point;
            // Start in the direction away from own ship. Check both the
            // leader and the arrow footprint before accepting an offset.
            float start = Voyage.Bearing(point - ship);
            for (int distance = 16; distance <= 48; distance += 8)
                for (int i = 0; i < 16; i++)
                {
                    int step = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                    Vector2 axis = Pilot.Direction(start + step * 22.5f);
                    Vector2 candidate = point + axis * distance;
                    if (!Clear(candidate, ship) || !Water(candidate, 10)) continue;
                    bool clear = true;
                    for (int d = 1; d < distance; d++)
                        if (!Water(point + axis * d, 1)) { clear = false; break; }
                    if (clear) return candidate;
                }
            return point;
        }

        public void Render(PassageRun run, Merchant[] fleet, System.DateTime now, ChartPanel chart)
        {
            if (!land) Bake();
            var saved = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                Graphics.Blit(land, Image);
                RenderTexture.active = Image;
                GL.LoadPixelMatrix(0, Width, Height + Bar, -Bar);
                Draw(run, fleet, now, chart);
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = saved;
            }
        }

        void Draw(PassageRun run, Merchant[] fleet, System.DateTime now, ChartPanel chart)
        {
            chart.UseInk(false);
            GL.Begin(GL.QUADS);
            for (int i = 1; i < Voyage.Guide.Length; i++)
                Line(Plot(Point(i - 1)), Plot(Point(i)), i < run.Guide.Leg ? Color.gray : Route, 3);
            Line(Plot(PassageRun.South), Plot(PassageRun.North), Gold, 3);
            Vector2 ship = Plot(run.Ship.Position);
            bool outside = ship.x < 15 || ship.y < 15 || ship.x > Width - 15 || ship.y > Height - 15;
            ship = Vector2.Min(new Vector2(Width - 15, Height - 15), Vector2.Max(Vector2.one * 15, ship));
            symbols.Clear();
            foreach (var m in fleet)
            {
                Vector2 point = Plot(m.Position);
                Vector2 label = Label(point, ship);
                if (label != point)
                {
                    Line(point, label, Traffic, 1.4f);
                    float radius = Water(point, 3) ? 2 : 1;
                    Line(point - Vector2.right * radius, point + Vector2.right * radius, Traffic, 2 * radius);
                }
                symbols.Add(label);
                // Leave the centre fixed and reduce the symbol in narrow water.
                float size = Water(label, 12) ? 8 : Water(label, 9) ? 6 : Water(label, 6) ? 4 : 2;
                Arrow(label, m.Heading, Traffic, size);
            }
            Arrow(ship, run.Ship.Heading, Gold, 14);
            GL.End();
            chart.UseInk(true);
            GL.Begin(GL.QUADS);
            void Text(float x, float y, string label, Color colour) => chart.Text(label, x, y, 16, colour);
            Text(16, -18, "PASSAGE    /    NORTH UP", Route);
            Text(284, -18, "FICTIONAL MERCHANTS", Traffic);
            Text(521, -18, $"{now:yyyy-MM-dd HH:mm:ss}    UTC+04:00", Color.white);
            Text(883, -18, "M    CLOSE", Color.white);
            Text(210, 27, "KHARG ISLAND", Color.white);
            Text(867, 476, "ARABIAN SEA", Color.white);
            var muted = new Color(.76f, .83f, .86f);
            chart.Text("PERSIAN GULF", 244, 251, 12, muted);
            chart.Text("STRAIT OF HORMUZ", 505, 177, 12, muted);
            chart.Text("GULF OF OMAN", 697, 346, 12, muted);
            Text(16, Height + 30, (outside ? "OFF MAP" : "OWN SHIP") +
                $"    /    HDG {Mathf.RoundToInt(run.Ship.Heading) % 360:000}°", Gold);
            Text(344, Height + 30, $"LEG   {run.Guide.Leg:00} / {Voyage.Guide.Length - 1:00}", Route);
            Text(614, Height + 30, System.FormattableString.Invariant($"VIA ROUTE    {Remaining(run) / 1000:0.0} KM REMAINING"), Color.white);
            GL.End();
        }
    }
}
