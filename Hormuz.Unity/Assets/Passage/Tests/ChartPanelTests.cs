using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class ChartPanelTests
    {
        internal static Texture2D Read(RenderTexture source, string capture = null)
        {
            var old = RenderTexture.active;
            var image = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = source;
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                image.Apply();
                if (capture != null && Application.isBatchMode)
                {
                    string path = Path.GetFullPath(Application.dataPath + "/../../Verification");
                    Directory.CreateDirectory(path);
                    File.WriteAllBytes(Path.Combine(path, capture + ".png"), image.EncodeToPNG());
                }
                return image;
            }
            finally { RenderTexture.active = old; }
        }

        public static void SaveDeparture(RenderTexture source)
        {
            if (Application.isBatchMode) Object.Destroy(Read(source, "KhargChart"));
        }

        internal static Color32[] DeparturePixels(RenderTexture source, string capture = null)
        {
            var image = Read(source, capture);
            try { return image.GetPixels32(); }
            finally { Object.Destroy(image); }
        }

        internal static void CheckDeparture(RenderTexture source, Color32[] expected, string capture)
        {
            var actual = DeparturePixels(source, capture);
            int transparent = 0, changed = 0;
            // Ignore rounded corners. The glyphs can survive a missing chart pass.
            for (int y = 24; y < source.height - 24; y++)
                for (int x = 24; x < source.width - 24; x++)
                {
                    int index = y * source.width + x;
                    var a = actual[index];
                    var b = expected[index];
                    if (a.a < 180) transparent++;
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 12) changed++;
                }
            Debug.Log($"PASSAGE {capture} transparent={transparent} changed={changed}");
            Assert.Zero(transparent, capture);
            Assert.Zero(changed, capture);
        }

#if UNITY_EDITOR
        [Test]
        public void ReloadingChartShaderKeepsTheBackgroundAndScope()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var run = new PassageRun(chart, new Handling());
            var panel = new ChartPanel(chart);
            try
            {
                panel.Render(run);
                var departure = DeparturePixels(panel.Image);
                var path = UnityEditor.AssetDatabase.GetAssetPath(Resources.Load<Shader>("Chart"));
                UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate |
                    UnityEditor.ImportAssetOptions.ForceSynchronousImport);
                panel.Render(run);
                CheckDeparture(panel.Image, departure, "ReloadedChart");
            }
            finally { panel.Dispose(); }
        }
#endif

        [Test]
        public void RangeAndAspectRemainCalibrated()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var panel = new ChartPanel(chart);
            try
            {
                var run = new PassageRun(chart, new Handling());
                panel.Render(run);
                for (int i = 1; i <= 3; i++)
                {
                    var point = Voyage.Start + Vector2.up * (1852 * 10 * i);
                    Assert.That(panel.Offset(point).y, Is.EqualTo(-ChartPanel.Radius * i / 3).Within(.001f));
                }
                foreach (var size in new[] { new Vector2(1920,1080), new Vector2(800,1200), new Vector2(960,540) })
                {
                    float scale = ChartPanel.DisplayScale(size.x, size.y);
                    var frame = ChartPanel.Layout(size.x / scale);
                    Assert.AreEqual(frame.width * scale / panel.Image.width, frame.height * scale / panel.Image.height, .0001f);
                    Assert.LessOrEqual(frame.xMax * scale, size.x);
                    Assert.LessOrEqual(frame.yMax * scale, size.y);
                }
            }
            finally { panel.Dispose(); }
        }

        [Test]
        public void RenderedCoastAndGuideStayStillAcrossCacheRefresh()
        {
            var coast = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var panel = new ChartPanel(coast);
            Texture2D before = null, after = null;
            try
            {
                // Same view position reached with two different cache origins.
                var view = new PassageRun(coast, new Handling(), Voyage.Start, 120);
                void Prime(float east)
                {
                    var p = Voyage.Start + Vector2.right * east;
                    panel.Render(new PassageRun(coast, new Handling(), p, 120));
                    panel.Render(view);
                }
                Prime(-1200);
                before = Read(panel.Image);
                Prime(1400);
                after = Read(panel.Image);
                var a = before.GetPixels32();
                var b = after.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    if (Mathf.Abs(a[i].r - b[i].r) > 3 || Mathf.Abs(a[i].g - b[i].g) > 3)
                        Assert.Fail($"Chart moved at pixel {i}");
                }
            }
            finally
            {
                Object.Destroy(before);
                Object.Destroy(after);
                panel.Dispose();
            }
        }

        [Test]
        public void RenderedChartClipsOverlaysAndKeepsNorthUp()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var panel = new ChartPanel(chart);
            Texture2D start = null, other = null;
            try
            {
                var run = new PassageRun(chart, new Handling());
                panel.Render(run);
                start = Read(panel.Image);
                var position = Voyage.Guide[5] + Vector2.up * 18000;
                panel.Render(new PassageRun(chart, new Handling(), position, 90));
                other = Read(panel.Image, "ReturnChart");
                var a = start.GetPixels32();
                var b = other.GetPixels32();
                int changed = 0;
                for (int y = 0; y < start.height; y++)
                for (int x = 0; x < 516; x++)
                {
                    int index = y * start.width + x;
                    if (a[index].Equals(b[index])) continue;
                    var p = new Vector2((x + .5f) / 2, ChartPanel.Height - (y + .5f) / 2);
                    if (Vector2.Distance(p, ChartPanel.Centre) > ChartPanel.Radius)
                        Assert.Fail($"Outside circular mask: {p}");
                    changed++;
                }
                Assert.Greater(changed, 5000);
                foreach (int degrees in new[] { 0, 90, 180, 270 })
                {
                    var test = new PassageRun(chart, new Handling(), Voyage.Start, degrees);
                    panel.Render(test);
                    var image = Read(panel.Image);
                    Vector2 front = Pilot.Direction(test.Ship.Heading);
                    var centre = new Vector2(ChartPanel.Centre.x, ChartPanel.Height - ChartPanel.Centre.y);
                    var tip = 2 * (centre + front * 8);
                    var tail = 2 * (centre - front * 8);
                    Color gold = image.GetPixel((int)tip.x, (int)tip.y);
                    Color back = image.GetPixel((int)tail.x, (int)tail.y);
                    Object.Destroy(image);
                    Assert.Greater(gold.r - gold.b, .45f, $"heading {degrees}");
                    Assert.Less(back.r - back.b, .45f);
                }
            }
            finally
            {
                Object.Destroy(start);
                Object.Destroy(other);
                panel.Dispose();
            }
        }
    }
}
