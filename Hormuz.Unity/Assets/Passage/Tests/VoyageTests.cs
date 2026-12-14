using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class VoyageTests
    {
        Coast chart;
        static Vector2 Along => (Voyage.Guide[1] - Voyage.Start).normalized;
        static Vector2 Side => Vector2.Perpendicular(Along);

        [OneTimeSetUp]
        public void ReadChart() => chart = new Coast(Resources.Load<TextAsset>("Coastline").text);

        [Test]
        public void WideMissGuidesBackToSameLeg()
        {
            var guide = new Guidance(Voyage.Start);
            var next = guide.Next;
            var miss = next + Side * 40000;
            guide.Advance(miss - Along * 100, miss + Along * 100);
            Assert.IsTrue(guide.OffCourse);
            Assert.AreEqual(1, guide.Leg);
            var outside = miss - Along * 12000;
            guide.Advance(miss, outside);
            Assert.That(Vector2.Distance(guide.Target, next - Along * 12000), Is.LessThan(.15f));
            var back = next - Along * 12000;
            guide.Advance(outside, back);
            Assert.IsFalse(guide.OffCourse);
            Assert.AreEqual(next, guide.Target);
            guide.Advance(back, next - Along * 900);
            Assert.AreEqual(2, guide.Leg);
        }

        [TestCase(4500, 2)]
        [TestCase(6100, 1)]
        [TestCase(40000, 1)]
        public void GateUsesLateralDistance(float lateral, int leg)
        {
            var guide = new Guidance(Voyage.Start);
            var crossing = guide.Next + Side * lateral;
            guide.Advance(crossing - Along * 50, crossing + Along * 50);
            Assert.AreEqual(leg, guide.Leg);
        }

        [Test]
        public void InsideTurnRequiresOutboundMotionWithinCorridor()
        {
            var guide = new Guidance(Voyage.Start);
            for (int i = 1; i <= 5; i++)
                guide.Advance(Voyage.Guide[i - 1], Voyage.Guide[i]);
            var outgoing = (Voyage.Guide[7] - Voyage.Guide[6]).normalized;
            var offset = Pilot.Direction(218);
            var far = Voyage.Guide[6] + offset * 7500;
            guide.Advance(far - outgoing, far);
            Assert.AreEqual(6, guide.Leg);
            Assert.True(guide.OffCourse);
            var p = Voyage.Guide[6] + offset * 1500;
            guide.Advance(p + outgoing, p);
            guide.Advance(p, p);
            guide.Advance(p - offset, p);
            Assert.AreEqual(6, guide.Leg);
            guide.Advance(p, p + outgoing);
            Assert.AreEqual(7, guide.Leg);
            guide.Advance(p + outgoing, p);
            Assert.AreEqual(7, guide.Leg);
        }

        static void StartEngine(PassageRun run)
        {
            for (int i = 0; i < 1000; i++) run.Advance(1, 0);
        }

        [Test]
        public void HelmOrDepartureFromCorridorCancelsWithinBatch()
        {
            var run = new PassageRun(chart, new Handling());
            StartEngine(run);
            run.SetRate(PassageRun.MaxRate);
            Assert.AreEqual(PassageRun.MaxRate, run.Rate);
            run.Advance(1, 1);
            Assert.AreEqual(1001, run.Steps);
            Assert.AreEqual(1, run.Rate);

            var position = Voyage.Start + Along * 70000 + Side * (Guidance.HalfWidth - 19);
            run = new PassageRun(chart, new Handling(), position, Voyage.StartHeading - 8);
            StartEngine(run);
            run.SetRate(PassageRun.MaxRate);
            Assert.Greater(run.Rate, 1);
            while (run.Rate > 1 && run.Steps < 4000) run.Advance(1, 0);
            Assert.AreEqual(Outcome.Sailing, run.Status);
            Assert.IsTrue(run.Guide.OffCourse);
            Assert.AreEqual(1, run.Rate);
            Assert.That((run.Guide.Target - run.Ship.Position).magnitude,
                Is.InRange(Guidance.HalfWidth, Guidance.HalfWidth + .25f));
            run.SetRate(30);
            Assert.AreEqual(1, run.Rate);
        }

        [Test]
        public void WaypointProximityExplainsRefusalAtCruise()
        {
            var run = new PassageRun(chart, new Handling(), Voyage.Guide[1] - Along * 1250, Voyage.StartHeading);
            StartEngine(run);
            Assert.AreEqual(1, run.Guide.Leg);
            Assert.Greater(run.Ship.Speed, .1f);
            run.SetRate(300);
            Assert.AreEqual(1, run.Rate);
            Assert.AreEqual(TravelBlock.NearWaypoint, run.TravelRestriction);
            Assert.AreEqual("案内点に接近中", Instruments.TravelReason(run.TravelRestriction));
        }

        [Test]
        public void UnderPowerRejoinResumesNextWithoutFailure()
        {
            Vector2 position = Voyage.Start + Along * 70000 + Side * (Guidance.HalfWidth + 300);
            var run = new PassageRun(chart, new Handling(), position, Voyage.StartHeading + 90);
            Assert.IsTrue(run.Guide.OffCourse);
            Assert.That(Vector2.Angle(run.Guide.Target - position, run.Ship.Forward), Is.LessThan(.1f));
            run.SetRate(30);
            Assert.AreEqual(1, run.Rate);
            Assert.AreEqual(TravelBlock.OffCourse, run.TravelRestriction);
            for (int i = 0; i < 4000 && run.Guide.OffCourse; ++i) run.Advance(1, 0);
            Assert.IsFalse(run.Guide.OffCourse);
            Assert.AreEqual(1, run.Guide.Leg);
            Assert.AreEqual(Voyage.Guide[1], run.Guide.Target);
            Assert.AreEqual(Outcome.Sailing, run.Status);
            run.SetRate(30);
            Assert.AreEqual(1, run.Rate);
            Assert.AreEqual(TravelBlock.Heading, run.TravelRestriction);

            // Turn back onto the leg, then let the rudder and yaw settle before retrying.
            for (int i = 0; i < 4000 && run.TravelRestriction != TravelBlock.None; i++)
            {
                float error = Mathf.DeltaAngle(run.Ship.Heading, run.Guide.Course);
                float correction = error - 4.4f * run.Ship.Yaw;
                run.Advance(1, Mathf.Abs(correction) < .15f ? 0 : Mathf.Clamp(correction / 11, -1, 1));
            }
            Assert.AreEqual(1, run.Rate);
            Assert.AreEqual(TravelBlock.None, run.TravelRestriction);
            run.SetRate(30);
            run.Advance(1, 0);
            Assert.AreEqual(30, run.Rate);
        }

        [Test]
        public void SameTimedOrdersMatchStoppingDistanceAndTurn()
        {
            var reference = new PassageRun(chart, new Handling());
            var fast = new PassageRun(chart, new Handling());
            StartEngine(reference);
            StartEngine(fast);
            void Compare(int ticks, float engine, float rudder)
            {
                int end = fast.Steps + ticks;
                while (fast.Steps < end)
                {
                    int count = Mathf.Min(300, end - fast.Steps);
                    fast.SetRate(count);
                    int old = fast.Steps;
                    fast.Advance(engine, rudder);
                    Assert.Greater(fast.Steps, old);
                    for (int i = old; i < fast.Steps; i++) reference.Advance(engine, rudder);
                    Assert.AreEqual(reference.Steps, fast.Steps);
                    Assert.That(Vector2.Distance(reference.Ship.Position, fast.Ship.Position), Is.LessThan(.01f));
                    Assert.AreEqual(reference.Ship.Heading, fast.Ship.Heading, .0001f);
                    Assert.AreEqual(reference.Ship.Speed, fast.Ship.Speed, .0001f);
                    Assert.AreEqual(reference.Ship.Yaw, fast.Ship.Yaw, .0001f);
                    Assert.AreEqual(reference.Ship.Rudder, fast.Ship.Rudder, .0001f);
                    Assert.AreEqual(reference.Ship.Engine, fast.Ship.Engine, .0001f);
                }
            }
            Compare(3000, 1, 0);
            Assert.AreEqual(300, fast.Rate);
            var start = fast.Ship.Position;
            Compare(15500, 0, 0);
            Assert.Less(fast.Ship.Speed, .05f);
            Assert.Greater(Vector2.Distance(start, fast.Ship.Position), 400);
            Compare(3100, 1, 0);
            Compare(200, 1, 1);
            Compare(2000, 1, 0);
            Assert.Greater(fast.Ship.Heading, Voyage.StartHeading + 8);
        }

        [TestCase(-1, false, .491f)]
        [TestCase(1, false, .509f)]
        [TestCase(0, true, 0f)]
        public void EngineInputCancelsBeforeFirstStep(float lever, bool idle, float expected)
        {
            var run = new PassageRun(chart, new Handling());
            for (int i = 0; i < 1000; i++) run.Advance(.5f, 0);
            run.SetRate(PassageRun.MaxRate);
            Assert.AreEqual(PassageRun.MaxRate, run.Rate);
            int before = run.Steps;
            run.AdvanceControls(lever, idle, 0);
            Assert.AreEqual(1, run.Rate);
            Assert.AreEqual(before + 1, run.Steps);
            Assert.AreEqual(expected, run.Throttle, .00001f);
            run.AdvanceControls(0, false, 0);
            Assert.AreEqual(before + 2, run.Steps);
            Assert.AreEqual(expected, run.Throttle, .00001f);
        }

        [Test]
        public void MeasureStraightLegCost()
        {
            foreach (int rate in new[] {30, 300, 600, 1200})
            {
                var run = new PassageRun(chart, new Handling());
                StartEngine(run);
                run.SetRate(rate);
                Assert.AreEqual(rate, run.Rate, $"Could not start {rate}x timing run");
                var samples = new double[240];
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < samples.Length; i++)
                {
                    watch.Restart();
                    run.Advance(1, 0);
                    watch.Stop();
                    samples[i] = watch.Elapsed.TotalMilliseconds;
                }
                Assert.AreEqual(1000 + rate * samples.Length, run.Steps);
                System.Array.Sort(samples);
                Debug.Log($"PASSAGE cost {rate}x: p50={samples[120]:F3} p95={samples[227]:F3} max={samples[239]:F3} ms per fixed tick");
            }
        }
    }
}
