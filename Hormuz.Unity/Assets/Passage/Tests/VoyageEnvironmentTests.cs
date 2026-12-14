using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class VoyageEnvironmentTests
    {
        Coast chart;

        [OneTimeSetUp]
        public void ReadChart() => chart = new Coast(Resources.Load<TextAsset>("Coastline").text);

        [Test]
        public void ClockFollowsCompletedStepsAcrossMidnight()
        {
            var time = new VoyageTime();
            time.Begin();
            time.Select(3);
            time.Adjust(15);
            time.Select(1);
            time.Adjust(59);
            time.Apply();
            var run = new PassageRun(chart, new Handling());
            for (int i = 0; i < 1000; i++) run.Advance(1, 0);
            run.SetRate(1200);
            run.Advance(1, 0);
            run.Advance(1, 0);
            Assert.AreEqual(time.Departure.Date.AddDays(1).AddSeconds(8), time.At(run.Steps));
            run.Advance(1, -1);
            Assert.AreEqual(time.Departure.AddMilliseconds(68020), time.At(run.Steps));
            Assert.Less(VoyageTime.Sun(time.At(run.Steps)).y, -.5f);
            Assert.Greater(VoyageTime.Sun(time.Departure.Date.AddHours(12)).y, .9f);
        }

        [Test]
        public void OverviewShowsNorthUpAndEndsOnGoal()
        {
            var run = new PassageRun(chart, new Handling());
            Assert.Less(Overview.Plot(Voyage.Start).y, Overview.Plot(Overview.End).y);
            Assert.Less(Overview.Plot(Voyage.Start).x, Overview.Plot(Overview.End).x);
            Assert.True(PassageRun.Crossed(Overview.End - Vector2.right, Overview.End + Vector2.right));
            float initial = Overview.Remaining(run);
            Assert.Greater(initial, run.DistanceToFinish);
            for (int i = 0; i < 3000; i++) run.Advance(1, 0);
            Assert.That(initial - Overview.Remaining(run), Is.EqualTo((run.Ship.Position - Voyage.Start).magnitude).Within(1));
        }

        // Reconstruct the two reported views, nine seconds apart at 18 knots.
        static Vector2 Exit => Voyage.Guide[6] - Pilot.Direction(38) * (.8f * ChartPanel.MetresPerNm);

        PassageRun AtExit(float seconds)
        {
            var p = Exit + Pilot.Direction(166) * (seconds * 18 * Pilot.Knot);
            var run = new PassageRun(chart, new Handling(), p, 166);
            for (int i = 1; i <= 5; i++)
                run.Guide.Advance(Voyage.Guide[i - 1], Voyage.Guide[i]);
            run.Guide.Advance(p - run.Ship.Forward * .18f, p);
            return run;
        }

        [Test]
        public void InsideTurnAtStraitExitPointsDownTheNextLeg()
        {
            var run = AtExit(0);
            var delta = run.Guide.Target - run.Ship.Position;
            Debug.Log($"PASSAGE exit leg={run.Guide.Leg} NEXT={Voyage.Bearing(delta):F1} distance={delta.magnitude / ChartPanel.MetresPerNm:F1} NM");
            var panel = new ChartPanel(chart);
            try
            {
                panel.Render(run);
                Object.Destroy(ChartPanelTests.Read(panel.Image, "StraitNext"));
            }
            finally { panel.Dispose(); }
            Assert.AreEqual(7, run.Guide.Leg);
            Assert.IsFalse(run.Guide.OffCourse);
            Assert.AreEqual(Voyage.Guide[7], run.Guide.Target);
            Assert.Less(Vector2.Angle(run.Ship.Forward, delta), 2);
        }

        [Test]
        public void StraitTrafficSymbolsStayAtSeaWhenCloseToOwnShip()
        {
            var run = AtExit(9);
            var fleet = Merchant.Fleet();
            var clock = new VoyageTime();
            const int seconds = 23 * 3600 + 56 * 60 + 20;
            foreach (var m in fleet)
            {
                m.Update(seconds);
                Assert.IsFalse(chart.IsLand(m.Position, 110));
            }
            var panel = new ChartPanel(chart);
            var map = new Overview(chart);
            Texture2D image = null;
            try
            {
                map.Render(run, fleet, clock.Departure.AddSeconds(seconds), panel);
                image = ChartPanelTests.Read(map.Image, "StraitTraffic");
                var pixels = image.GetPixels32();
                int traffic = 0, ashore = 0;
                for (int y = 2 * Overview.Bar; y < image.height - 2 * Overview.Bar; y++)
                    for (int x = 0; x < image.width; x++)
                    {
                        var c = pixels[y * image.width + x];
                        if (c.r < 240 || c.g < 135 || c.g > 175 || c.b < 110 || c.b > 155) continue;
                        traffic++;
                        var point = new Vector2((x + .5f) / 2, (image.height - y - .5f) / 2 - Overview.Bar);
                        if (chart.IsLand(Overview.Unplot(point)))
                        {
                            if (ashore == 0) Debug.Log($"First traffic pixel on land at {point}");
                            ashore++;
                        }
                    }
                Debug.Log($"PASSAGE strait traffic pixels={traffic} ashore={ashore}");
                Assert.Greater(traffic, 1500);
                Assert.Zero(ashore);
            }
            finally
            {
                Object.Destroy(image);
                map.Dispose();
                panel.Dispose();
            }
        }

        [Test]
        public void MerchantLoopsStayOffLandAndHeadAlongTrack()
        {
            var fleet = Merchant.Fleet();
            for (int i = 0; i < fleet.Length; i++)
            {
                var m = fleet[i];
                var start = m.Position;
                float direction = m.Heading;
                m.Update(1);
                Assert.Less(Vector2.Angle(m.Position - start, Pilot.Direction(direction)), 5);
                // The longest loop takes under 52,000 s. Check every 15 s with
                // clearance for the hull and half a sample at the maximum speed.
                for (int s = 0; s <= 52000; s += 15)
                {
                    m.Update(s);
                    if (chart.IsLand(m.Position, 170))
                        Assert.Fail($"Merchant {i + 1} at {m.Position} too close to land at {s}s");
                }
                m.Update(0);
                Assert.AreEqual(start, m.Position);
            }
        }

        [Test]
        public void WakeRetainsEarlierSternThroughTurnAndFastTravel()
        {
            var run = new PassageRun(chart, new Handling());
            Assert.Zero(run.AheadPower);
            for (int i = 0; i < 3000; i++) run.Advance(1, 0);
            run.SetRate(1200);
            int before = run.Steps;
            run.Advance(1, 0);
            Assert.Greater(run.Trail[10].Step, before);
            var old = run.Trail[0];
            for (int i = 0; i < 800; i++) run.Advance(1, 1);
            Assert.Greater(run.AheadPower, .9f);
            Assert.Greater(Vector2.Angle(run.Ship.Forward, run.Ship.Position - old.Position), 20);
            bool found = false;
            for (int i = 0; i < run.Trail.Count; i++)
                found |= old.Position == run.Trail[i].Position;
            Assert.True(found);
        }
    }
}
