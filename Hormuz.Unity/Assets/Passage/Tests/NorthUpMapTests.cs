using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class NorthUpMapTests
    {
        static readonly Vector2 TopLeft = new Vector2(913.25f, 34);
        Coast coast;
        NorthUpMap map;

        [OneTimeSetUp]
        public void ReadChart() => coast = new Coast(Resources.Load<TextAsset>("Coastline").text);

        [SetUp]
        public void SetUp() => map = new NorthUpMap(coast);

        [TearDown]
        public void TearDown() => map.Dispose();

        [Test]
        public void IndexedCoastMatchesFullScanAtTerrainAndChartRows()
        {
            var expected = new System.Collections.Generic.List<float>();
            var actual = new System.Collections.Generic.List<float>();
            foreach (var point in Voyage.Guide)
            {
                int row = Mathf.FloorToInt(point.y / 600f);
                for (int offset = -600; offset <= 600; offset += 150)
                {
                    float north = row * 600f + offset;
                    expected.Clear();
                    foreach (var edge in coast.Edges)
                        if (edge.Crosses(north)) expected.Add(edge.At(north));
                    expected.Sort();
                    coast.Crossings(north, actual);
                    CollectionAssert.AreEqual(expected, actual, $"Northing {north}");
                }
            }
        }

        [TestCase(0, 0, -1)]
        [TestCase(90, 1, 0)]
        [TestCase(180, 0, 1)]
        [TestCase(270, -1, 0)]
        public void ArrowMatchesHeadingOnNorthUpChart(int degrees, int x, int y)
        {
            var pilot = new Pilot(new Handling(), new Vector2(457123, -263456), degrees);
            map.Update(pilot, TopLeft);
            Vector2 delta = map.ArrowTip - map.ShipPosition;
            Assert.That(Vector2.Distance(delta, new Vector2(x, y) * 8), Is.LessThan(.001f));
            float shown = Mathf.Repeat(Mathf.Atan2(delta.x, -delta.y) * Mathf.Rad2Deg, 360);
            Assert.AreEqual(Mathf.RoundToInt(pilot.Heading) % 360, Mathf.RoundToInt(shown) % 360);
            Assert.AreEqual(map.Bounds.center, map.ShipPosition);
            Assert.AreEqual(map.ShipPosition + Vector2.down, map.Plot(pilot.Position + Vector2.up * 600));
            Assert.AreEqual(map.ShipPosition + Vector2.right, map.Plot(pilot.Position + Vector2.right * 600));
        }

        [TestCase(1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(-.6f, .8f)]
        public void RebuildPreservesCoastGridAndOverlayAlignment(float east, float north)
        {
            var axis = new Vector2(east, north);
            var landmark = Coast.Project(56.365, 26.38);
            void Move(float metres) => map.Update(new Pilot(new Handling(), axis * metres, 90), TopLeft);
            Move(0);
            Move(1999);
            var before = map.SourceUV;
            var samples = map.Texture.GetPixels32();
            var start = map.Plot(landmark);
            var arrow = map.ArrowTip;
            var ship = map.ShipPosition;
            Move(2001);
            var after = map.SourceUV;
            Assert.AreEqual(ship, map.ShipPosition);
            Assert.AreEqual(arrow, map.ArrowTip);
            var expected = new Vector2(-east, north) * (2f / 600);
            Assert.That(Vector2.Distance(map.Plot(landmark) - start, expected), Is.LessThan(.0002f));

            // Determine how many whole texels moved into the new cache, independent
            // of the projection code. The residual UV motion must be exactly 2 metres.
            int side = map.Texture.width;
            Vector2 offset = (before.position - after.position) * side;
            Vector2Int shift = Vector2Int.RoundToInt(offset);
            Assert.AreNotEqual(Vector2Int.zero, shift, "Test must cross a cache boundary");
            Assert.That(Vector2.Distance((Vector2)shift - offset, axis * (2f / 600)), Is.LessThan(.0002f));

            // Every overlapping texel, including coastal edges and grid lines, must agree.
            var updated = map.Texture.GetPixels32();
            int land = 0, water = 0;
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int oldX = x + shift.x, oldY = y + shift.y;
                if (oldX < 0 || oldY < 0 || oldX >= side || oldY >= side) continue;
                Color32 pixel = updated[y * side + x];
                if (!pixel.Equals(samples[oldY * side + oldX])) Assert.Fail($"Changed texel at {x},{y}");
                if (pixel.r > pixel.b) land++; else water++;
            }
            Assert.Greater(land, 0);
            Assert.Greater(water, 0);

            // Check the actual texture orientation against the source coastline.
            foreach (var point in new[] { new Vector2(4500, -8100), new Vector2(4500, 8100) })
            {
                var screen = Rect.PointToNormalized(map.Bounds, map.Plot(point));
                var uv = Rect.NormalizedToPoint(after, new Vector2(screen.x, 1 - screen.y));
                var color = map.Texture.GetPixelBilinear(uv.x, uv.y);
                Assert.AreEqual(coast.IsLand(point), color.r > color.b);
            }
        }
    }
}
