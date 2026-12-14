using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class ShorelineTests
    {
        Coast chart;
        Shoreline shore;
        Material sea, rock;

        [SetUp]
        public void Load()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");
            chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            shore = new Shoreline(chart);
            sea = new Material(Resources.Load<Shader>("Sea"));
            rock = new Material(Resources.Load<Shader>("Solid"));
        }

        [TearDown]
        public void Release()
        {
            shore?.Dispose();
            Object.Destroy(sea);
            Object.Destroy(rock);
        }

        float Distance(Vector2 sample)
        {
            var field = ChartPanelTests.Read(shore.Field);
            try
            {
                Vector2 uv = shore.UV(sample);
                return (1 - field.GetPixelBilinear(uv.x, uv.y).r) * Shoreline.Reach;
            }
            finally { Object.Destroy(field); }
        }

        [Test]
        public void MatchesNearestSegmentInBothRegions()
        {
            foreach (Vector2 area in new[] { Voyage.Start, Voyage.Guide[6] })
            {
                Coast.Edge closest = default;
                float best = float.PositiveInfinity;
                foreach (var edge in chart.Edges)
                {
                    if (edge.Delta.magnitude < 500) continue;
                    float distance = edge.DistanceSquared(area);
                    if (distance >= best) continue;
                    best = distance;
                    closest = edge;
                }
                Vector2 p = (closest.A + closest.B) * .5f;
                Vector2 normal = Vector2.Perpendicular(closest.Delta).normalized;
                if (chart.IsLand(p + normal * 30)) normal = -normal;
                shore.Update(p + new Vector2(2000, 3500), sea, rock);
                foreach (float offset in new[] { 0, 90, 360, 1200 })
                {
                    Vector2 sample = p + normal * offset;
                    float expected = Shoreline.Reach;
                    foreach (var edge in chart.Edges)
                        expected = Mathf.Min(expected, Mathf.Sqrt(edge.DistanceSquared(sample)));
                    Assert.That(Distance(sample), Is.EqualTo(expected).Within(17), sample.ToString());
                }
            }
        }

        [Test]
        public void MeasureFieldRefreshWithReadback()
        {
            if (!Application.isBatchMode) Assert.Ignore("Batch timing sample");
            var saved = RenderTexture.active;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var samples = new double[41];
            var timer = new System.Diagnostics.Stopwatch();
            try
            {
                for (int i = -6; i < samples.Length; i++)
                {
                    Vector2 p = Coast.Project(56.32, 26.3) + Vector2.right * (2400 * (i & 1));
                    timer.Restart();
                    shore.Update(p, sea, rock);
                    RenderTexture.active = shore.Field;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                    RenderTexture.active = saved;
                    timer.Stop();
                    if (i >= 0) samples[i] = timer.Elapsed.TotalMilliseconds;
                }
                System.Array.Sort(samples);
                Debug.Log($"PASSAGE coast field {shore.Field.format} median={samples[20]:F3} p95={samples[38]:F3} ms");
            }
            finally
            {
                RenderTexture.active = saved;
                Object.Destroy(pixel);
            }
        }

        [Test]
        public void TravelAndResetKeepTheSameWorldSamples()
        {
            Vector2 beach = Coast.Project(50.305817, 29.271275);
            shore.Update(Voyage.Start, sea, rock);
            Vector2 origin = shore.Centre;
            float initial = Distance(beach);
            Assert.Less(initial, 20);
            Assert.AreEqual(Shoreline.Reach, Distance(Voyage.Start), 1);
            Vector2 close = Voyage.Start + Vector2.right * 1100;
            shore.Update(close, sea, rock);
            Assert.AreEqual(origin, shore.Centre);
            Vector4 frame = sea.GetVector("_CoastFrame");
            Assert.AreEqual(close.x - origin.x, frame.x);
            shore.Update(Voyage.Start + Vector2.left * 2600, sea, rock);
            Assert.AreNotEqual(origin, shore.Centre);
            Assert.AreEqual(initial, Distance(beach), 1);
            shore.Update(Voyage.Guide[6], sea, rock);
            shore.Update(Voyage.Start, sea, rock);
            Assert.AreEqual(initial, Distance(beach), 1);
            Assert.AreSame(shore.Field, sea.GetTexture("_Coast"));
            Assert.AreSame(shore.Field, rock.GetTexture("_Coast"));
            Assert.AreEqual(sea.GetVector("_CoastFrame"), rock.GetVector("_CoastFrame"));
        }
    }
}
