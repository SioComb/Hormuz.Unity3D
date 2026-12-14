using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class ReliefTests
    {
        Relief data;
        readonly short[] heights = new short[Relief.Side * Relief.Side];

        [OneTimeSetUp]
        public void Load() => data = new Relief(Resources.Load<TextAsset>("Relief"));

        int Height(double lon, double lat)
        {
            Vector2 position = Coast.Project(lon, lat);
            var key = Relief.Tile(position);
            if (!data.Contains(key)) return 0;
            data.Read(key, heights);
            var sample = Vector2Int.RoundToInt((position - (Vector2)key * Relief.Span) / Relief.Cell);
            return heights[sample.y * Relief.Side + sample.x];
        }

        // Nearest source pixels from an independent TIFF reader. The game
        // resamples at the nearest projected lattice point, then rounds to metres.
        [TestCase(50.31, 29.23, 67)]
        [TestCase(50.32, 29.26, 4)]
        [TestCase(56.30, 26.15, 111)]
        [TestCase(56.25, 26.10, 89)]
        public void MatchesGlo30LandSamples(double lon, double lat, int metres)
        {
            Assert.That(Height(lon, lat), Is.EqualTo(metres).Within(2));
        }

        [Test]
        public void CoastalDisagreementKeepsChartLandAboveWater()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            Assert.IsTrue(chart.IsLand(Coast.Project(56.25, 26.2)));
            Assert.AreEqual(1, Height(56.25, 26.2));
            Assert.Zero(Height(50.345, 29.304));
            Assert.Zero(Height(56.32, 26.45));
        }

        [Test]
        public void PassageIsWet()
        {
            foreach (var p in Voyage.Guide)
            {
                var tile = Relief.Tile(p);
                if (!data.Contains(tile)) continue;
                data.Read(tile, heights);
                var cell = Vector2Int.RoundToInt((p - (Vector2)tile * Relief.Span) / Relief.Cell);
                Assert.Zero(heights[cell.y * Relief.Side + cell.x], p.ToString());
            }
        }

        [Test]
        public void DifferentDetailLevelsShareTheSameBorder()
        {
            var left = new Mesh();
            var right = new Mesh();
            var patch = new TerrainPatch();
            try
            {
                var tile = Relief.Tile(Coast.Project(56.25, 26.1));
                data.Read(tile, patch.Heights);
                patch.Fill(left, 1);
                data.Read(tile + Vector2Int.right, patch.Heights);
                patch.Fill(right, 8);
                var border = new Dictionary<float, float>();
                foreach (var v in left.vertices)
                    if (v.x == Relief.Span) border.Add(v.z, v.y);
                Assert.AreEqual(Relief.Side, border.Count);
                foreach (var v in right.vertices)
                    if (v.x == 0)
                    {
                        Assert.AreEqual(border[v.z], v.y);
                        border.Remove(v.z);
                    }
                Assert.Zero(border.Count);
                Assert.Less(right.vertexCount, left.vertexCount / 10);
                Assert.Greater(right.triangles.Length, 0);
            }
            finally
            {
                Object.Destroy(left);
                Object.Destroy(right);
            }
        }

        [Test]
        public void TravelLoadsAheadAndKeepsExistingTilesDuringTransitions()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var root = new GameObject("Terrain streaming test");
            var stone = new Material(Resources.Load<Shader>("Solid"));
            var terrain = new Headlands(chart, root.transform, stone);
            try
            {
                var run = new PassageRun(chart, new Handling());
                for (int i = 0; i < 3000; i++) run.Advance(1, 0);
                terrain.Refresh(run.Ship.Position, Vector2.zero);
                Assert.Greater(terrain.Loaded, 0);
                Assert.Zero(terrain.Pending);
                run.SetRate(PassageRun.MaxRate);
                var lead = Headlands.LookAhead(run.Ship, run.Rate);
                Assert.That(lead.magnitude, Is.EqualTo(Relief.Span).Within(1));
                Assert.Greater(Vector2.Dot(lead, run.Ship.Forward), 0);
                var watch = new System.Diagnostics.Stopwatch();
                var samples = new double[200];
                int queued = 0;
                for (int i = 0; i < samples.Length; i++)
                {
                    run.Advance(1, 0);
                    watch.Restart();
                    terrain.Refresh(run.Ship.Position, lead);
                    watch.Stop();
                    samples[i] = watch.Elapsed.TotalMilliseconds;
                    queued = Mathf.Max(queued, terrain.Pending);
                }
                Assert.Greater(queued, 0);
                Assert.AreEqual(PassageRun.MaxRate, run.Rate);
                System.Array.Sort(samples);
                Debug.Log($"PASSAGE terrain 1200x p50={samples[99]:F3} p95={samples[189]:F3} max={samples[199]:F3} ms; queue={queued}");
                for (int i = 0; i < 100; i++) terrain.Refresh(run.Ship.Position, Vector2.zero);
                Assert.Zero(terrain.Pending);
                terrain.Refresh(Voyage.Start, Vector2.zero);
                Assert.Greater(terrain.Loaded, 0);
                Assert.Zero(terrain.Pending);
            }
            finally
            {
                terrain.Dispose();
                Object.Destroy(root);
                Object.Destroy(stone);
            }
        }
    }
}
