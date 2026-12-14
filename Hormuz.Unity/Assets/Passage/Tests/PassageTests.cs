using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Passage.Tests
{
    public class PassageTests
    {
        // Drive keys explicitly even in a background batch-mode editor.
        sealed class TestKeyboard : System.IDisposable
        {
            readonly InputSettings saved = InputSystem.settings;
            readonly InputSettings temporary;
            readonly Keyboard keyboard;

            public TestKeyboard()
            {
                temporary = Object.Instantiate(saved);
                temporary.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                temporary.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
                temporary.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
                InputSystem.settings = temporary;
                keyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(keyboard);
            }

            public void Press(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.Update();
                keyboard.MakeCurrent();
            }

            public void Dispose()
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = saved;
                Object.Destroy(temporary);
            }
        }

        [UnityTest]
        public IEnumerator BridgeControlsAndRenderedScene()
        {
            yield return SceneManager.LoadSceneAsync("Hormuz3D");
            yield return null;
            var bridge = Object.FindAnyObjectByType<Helm>();
            Assert.IsNotNull(bridge);
            Assert.AreEqual(256, bridge.Chart.Rings.Count);
            Assert.IsFalse(bridge.Chart.IsLand(Vector2.zero, 155));
            var sea = bridge.transform.Find("Gulf").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual(Vector4.zero, sea.GetVector("_EastNorth"));
            var jets = bridge.GetComponentsInChildren<ParticleSystem>();
            Assert.AreEqual(2, jets.Length);
            Assert.IsFalse(jets[0].isPlaying);
            ChartPanelTests.SaveDeparture(bridge.ChartImage);
            Capture(bridge, "Departure");
            if (Application.isBatchMode)
            {
                var camera = bridge.View.transform;
                camera.GetPositionAndRotation(out var eye, out var aim);
                Vector2 offset = Coast.Project(50.318, 29.276) - Voyage.Start;
                camera.SetPositionAndRotation(new Vector3(offset.x, 345, offset.y), Quaternion.Euler(22, 190, 0));
                Capture(bridge, "KhargBeach");
                var port = Waterfront.Sites[1];
                var from = port.Point(470, 1260) - Voyage.Start;
                var at = port.Position - Voyage.Start;
                camera.position = new Vector3(from.x, 186, from.y);
                camera.LookAt(new Vector3(at.x, 26, at.y));
                Capture(bridge, "CargoHarbour");
                camera.SetPositionAndRotation(eye, aim);
            }
            using var input = new TestKeyboard();
            void Press(params Key[] keys) => input.Press(keys);
            float saved = Time.timeScale;
            try
            {
                Time.timeScale = 3;
                var s = bridge.Run.Ship;
                Press(Key.Digit2);
                yield return null;
                Assert.AreEqual(1, bridge.Rate);
                Assert.AreEqual(TravelBlock.NotAhead, bridge.TravelNotice);
                Press();
                yield return new WaitForSecondsRealtime(3.1f);
                Assert.AreEqual(TravelBlock.None, bridge.TravelNotice);
                Assert.AreEqual(1, bridge.Rate);
                Press(Key.W);
                Debug.Log($"PASSAGE input {Keyboard.current.wKey.isPressed} active={bridge.isActiveAndEnabled}");
                yield return new WaitForSeconds(4);
                Debug.Log($"PASSAGE lever={bridge.Throttle} key={Keyboard.current.wKey.isPressed} speed={s.Speed}");
                Assert.Greater(bridge.Throttle, .85f);
                Assert.Greater(s.Speed, .06f);
                Assert.Less(s.Speed, 5);
                yield return new WaitForSeconds(10);
                float cruise = s.Speed;
                Assert.IsTrue(jets[0].isPlaying);
                float sprayRate = jets[0].emission.rateOverTime.constant;
                Assert.Greater(sprayRate, 0);
                Press(Key.Space, Key.D);
                yield return new WaitForSeconds(2);
                Assert.AreEqual(0, bridge.Throttle);
                Assert.That(Mathf.DeltaAngle(Voyage.StartHeading, s.Heading), Is.InRange(.01f, 6f));
                yield return new WaitForSeconds(5);
                Assert.Greater(Mathf.DeltaAngle(Voyage.StartHeading, s.Heading), 3);
                Press();
                Vector2 before = s.Position;
                yield return new WaitForSeconds(8);
                Assert.Less(s.Speed, cruise);
                Assert.Greater(s.Speed, cruise * .45f);
                Assert.Greater(Vector2.Distance(s.Position, before), 25);
                Debug.Log($"PASSAGE coast {cruise:F2} -> {s.Speed:F2} m/s, heading {s.Heading:F1}, position {s.Position}");
                Assert.AreEqual(Outcome.Sailing, bridge.Run.Status);
                Capture(bridge, "Passage");
                Press(Key.R);
                yield return null;
                yield return null;
                Assert.AreEqual(Voyage.Start, bridge.Run.Ship.Position);
                Assert.AreEqual(Voyage.StartHeading, bridge.Run.Ship.Heading);
                Assert.Zero(bridge.Throttle);
                Assert.Zero(bridge.Run.Ship.Engine);
                Assert.AreEqual(1, bridge.Run.Guide.Leg);
                Assert.AreEqual(1, bridge.Rate);
                Assert.AreEqual(Vector4.zero, sea.GetVector("_EastNorth"));
                Press(Key.W);
                yield return new WaitForSeconds(4);
                // Pause fixed ticks to verify Update alone cancels before applying input.
                Time.timeScale = 0;
                foreach (var key in new[] { Key.W, Key.S, Key.UpArrow, Key.DownArrow, Key.Space })
                {
                    // Release the previous chord so Digit4 has a fresh press edge.
                    Press();
                    yield return null;
                    Press(Key.Digit4);
                    yield return null;
                    Assert.AreEqual(PassageRun.MaxRate, bridge.Rate, $"Before {key}");
                    Assert.AreEqual(TravelBlock.None, bridge.TravelNotice);
                    Press();
                    yield return null;
                    Press(key, Key.Digit4);
                    yield return null;
                    Assert.AreEqual(1, bridge.Rate, key.ToString());
                    Assert.AreEqual(TravelBlock.EngineInput, bridge.TravelNotice);
                }
                Press();
                yield return null;
                Time.timeScale = 3;
                Press(Key.Digit4);
                yield return new WaitForSeconds(.1f);
                Assert.AreEqual(PassageRun.MaxRate, bridge.Rate);
                Press(Key.A);
                yield return new WaitForSeconds(.1f);
                Assert.AreEqual(1, bridge.Rate);
                Time.timeScale = 0;
                // Keep the turn small enough to remain aligned with this leg.
                for (int i = 0; i < 20; i++) bridge.Run.Advance(1, -1);
                Press(Key.Digit3);
                yield return null;
                Assert.AreEqual(1, bridge.Rate);
                Assert.AreEqual("旋回中", Instruments.TravelReason(bridge.TravelNotice));
                Press();
                for (int i = 0; i < 1500; i++) bridge.Run.Advance(1, 0);
                yield return null;
                Assert.AreEqual(1, bridge.Rate);
                Assert.AreEqual(TravelBlock.None, bridge.TravelNotice);
                Press(Key.Digit3);
                yield return null;
                Assert.AreEqual(300, bridge.Rate);
                Assert.AreEqual(TravelBlock.None, bridge.TravelNotice);

                Press(Key.M);
                yield return null;
                Assert.IsTrue(bridge.ShowMap);
                Press();
                yield return null;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    var route = ChartPanelTests.Read(bridge.RouteImage, "Route");
                    try
                    {
                        var p = Overview.Plot(bridge.Run.Ship.Position);
                        Color Symbol(Vector2 at) => route.GetPixel(Mathf.RoundToInt(at.x * 2),
                            route.height - Mathf.RoundToInt((at.y + Overview.Bar) * 2));
                        Color arrow = Symbol(p);
                        Assert.Greater(arrow.r, arrow.b);
                        var target = Overview.Plot(bridge.Fleet[2].Position);
                        Color merchant = Symbol(target);
                        Assert.Greater(merchant.r, merchant.g);
                    }
                    finally { Object.Destroy(route); }
                }
                Press(Key.T);
                yield return null;
                Assert.IsTrue(bridge.EditingTime);
                Assert.IsFalse(bridge.ShowMap);
                int paused = bridge.Run.Steps;
                Time.timeScale = 1;
                Press(Key.Escape);
                yield return null;
                Assert.AreEqual(paused, bridge.Run.Steps);
                Assert.IsFalse(bridge.EditingTime);
                Time.timeScale = 0;
                Press(Key.T);
                yield return null;
                Press(Key.LeftArrow);
                yield return null;
                Press();
                yield return null;
                Press(Key.LeftArrow);
                yield return null;
                Assert.AreEqual(3, bridge.Clock.Field);
                for (int hour = 0; hour < 8; hour++)
                {
                    Press(Key.DownArrow);
                    yield return null;
                    Press();
                    yield return null;
                }
                Press(Key.Enter);
                yield return null;
                yield return null;
                Assert.AreEqual(0, bridge.Now.Hour);
                Assert.AreEqual(0, bridge.Run.Steps);
                Assert.Less(sea.GetVector("_Sun").y, -.5f);
                Capture(bridge, "Midnight");
                if (Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    var harbour = Waterfront.Sites[0].Position - Voyage.Start;
                    var quayside = new Vector3(harbour.x, 0, harbour.y);
                    var view = bridge.View.transform;
                    view.GetPositionAndRotation(out var eye, out var rotation);
                    var portAngle = Quaternion.Euler(12, 205, 0);
                    view.SetPositionAndRotation(quayside + Vector3.up * 26 - portAngle * Vector3.forward * 1350, portAngle);
                    Capture(bridge, "HarbourNight");
                    RenderCostTests.Measure(bridge.View, "harbour night");
                    view.SetPositionAndRotation(eye, rotation);
                }
                Vector2 initial = bridge.Fleet[0].Position;
                var voyage = bridge.Run;
                for (int i = 0; i < 3000; i++) voyage.Advance(1, 0);
                voyage.SetRate(1200);
                for (int i = 0; i < 900; i++) voyage.Advance(1, 0);
                yield return null;
                Assert.AreEqual(6, bridge.Now.Hour);
                Assert.Greater(sea.GetVector("_Sun").y, 0);
                Assert.Greater((bridge.Fleet[0].Position - initial).magnitude, 100);
                Capture(bridge, "Morning");
                for (int i = 0; i < 850; i++) voyage.Advance(1, .88f);
                yield return null;
                Assert.AreEqual(1, bridge.Rate);
                Assert.Greater(voyage.Trail.Count, 50);
                Assert.Greater(jets[0].emission.rateOverTime.constant, sprayRate);
                foreach (var jet in jets)
                {
                    jet.Simulate(1f);
                    Assert.Greater(jet.particleCount, 0);
                }
                var camera = bridge.View.transform;
                Vector3 forward = new Vector3(voyage.Ship.Forward.x, 0, voyage.Ship.Forward.y);
                camera.SetPositionAndRotation(Vector3.up * 1010 - forward * 180, Quaternion.LookRotation(Vector3.down, forward));
                Capture(bridge, "Turning");
                Press(Key.R);
                yield return null;
                Assert.AreEqual(bridge.Clock.Departure, bridge.Now);
                Assert.AreEqual(1, bridge.Run.Trail.Count);
                Assert.Zero(jets[0].particleCount);
                Assert.AreEqual(initial, bridge.Fleet[0].Position);
            }
            finally
            {
                Time.timeScale = saved;
            }
        }

        static void Capture(Helm bridge, string name)
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var rt = RenderTexture.GetTemporary(1440, 810, 24);
            var aspect = bridge.View.aspect;
            bridge.View.aspect = 1440f / 810;
            var old = RenderTexture.active;
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                bridge.View.targetTexture = rt;
                bridge.View.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                image.Apply();
                var dir = System.IO.Path.GetFullPath(Application.dataPath + "/../../Verification");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                bridge.View.targetTexture = null;
                bridge.View.aspect = aspect;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator ApproachKhargCoast()
        {
            yield return SceneManager.LoadSceneAsync("Hormuz3D");
            yield return null;
            var bridge = Object.FindAnyObjectByType<Helm>();
            var run = bridge.Run;
            var ship = run.Ship;
            var target = Coast.Project(50.321, 29.264);
            var saved = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                for (int i = 0; i < 35000 && (target - ship.Position).magnitude > 650; i++)
                {
                    float bearing = Voyage.Bearing(target - ship.Position);
                    float turn = Mathf.DeltaAngle(ship.Heading, bearing) - ship.Yaw * 4.4f;
                    run.Advance(1, Mathf.Clamp(turn / 11, -1, 1));
                }
                Assert.AreEqual(Outcome.Sailing, run.Status);
                Assert.Less((target - ship.Position).magnitude, 651);
                for (int i = 0; i < 12; i++) yield return null;
                Capture(bridge, "Approach");
                bridge.Restart();
                yield return null;
                Assert.AreEqual(Voyage.Start, bridge.Run.Ship.Position);
                var sea = bridge.transform.Find("Gulf").GetComponent<Renderer>().sharedMaterial;
                var origin = sea.GetVector("_ChartOrigin");
                Assert.AreEqual(Voyage.Start, new Vector2(origin.x, origin.y));
            }
            finally { Time.timeScale = saved; }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FullTransitUnderPower()
        {
            yield return SceneManager.LoadSceneAsync("Hormuz3D");
            yield return null;
            var bridge = Object.FindAnyObjectByType<Helm>();
            var run = bridge.Run;
            float time = Time.timeScale;
            Time.timeScale = 0;
            try
            {
                Assert.AreEqual(Voyage.Start, run.Ship.Position);
                Assert.False(bridge.Chart.IsLand(run.Ship.Position, 160));
                Assert.Zero(run.Ship.Speed);
                Assert.AreEqual(Voyage.Bearing(Voyage.Guide[1] - Voyage.Start), run.Ship.Heading);
                var departure = ChartPanelTests.DeparturePixels(bridge.ChartImage);
                int lastFrame = 0;
                bool capturedStrait = false;
                while (run.Steps < 8500000 && run.Status == Outcome.Sailing)
                {
                    var s = run.Ship;
                    float desired = Voyage.Bearing(run.Guide.Target - s.Position);
                    float diff = Mathf.DeltaAngle(s.Heading, desired);
                    float correction = diff - 4.4f * s.Yaw;
                    float helm = Mathf.Abs(correction) < .15f ? 0 : Mathf.Clamp(correction / 11, -1, 1);
                    if (helm == 0) run.SetRate(PassageRun.MaxRate);
                    run.Advance(1, helm);
                    if (run.Steps - lastFrame > 100000)
                    {
                        lastFrame = run.Steps;
                        yield return null;
                        if (!capturedStrait && run.Guide.Leg == 6)
                        {
                            capturedStrait = true;
                            // Present the new position before looking toward Musandam.
                            yield return null;
                            var aim = Quaternion.Euler(8, 195, 0);
                            bridge.View.transform.SetPositionAndRotation(Vector3.up * 36 - aim * Vector3.forward * 540, aim);
                            Capture(bridge, "Musandam");
                        }
                    }
                }
                Debug.Log($"PASSAGE transit steps={run.Steps}, leg={run.Guide.Leg}, status={run.Status}, at={run.Ship.Position}, remaining={run.DistanceToFinish:F0} m");
                Assert.AreEqual(Voyage.Guide.Length - 1, run.Guide.Leg);
                Assert.AreEqual(Outcome.Arrived, run.Status);
                Assert.Zero(Overview.Remaining(run));
                Vector2 at = run.Ship.Position;
                run.Advance(1, 1);
                Assert.AreEqual(at, run.Ship.Position);
                yield return null;
                Capture(bridge, "Arrival");
                using var input = new TestKeyboard();
                input.Press(Key.R);
                yield return null;
                Assert.AreEqual(Outcome.Sailing, bridge.Run.Status);
                Assert.AreEqual(Voyage.Start, bridge.Run.Ship.Position);
                input.Press();
                yield return null; // LateUpdate has presented the new run.
                ChartPanelTests.CheckDeparture(bridge.ChartImage, departure, "RestartChart");
                for (int i = 0; i < 4 * PassageRun.StepsPerSecond; i++) bridge.Run.Advance(0, 0);
                yield return null;
                ChartPanelTests.CheckDeparture(bridge.ChartImage, departure, "RestartChart4s");
            }
            finally { Time.timeScale = time; }
        }

        [Test]
        public void GoalIsDirectionalAndFinite()
        {
            Vector2 mid = (PassageRun.North + PassageRun.South) * .5f;
            Vector2 off = PassageRun.North + Vector2.up * 10000;
            Assert.True(PassageRun.Crossed(mid - Vector2.right, mid + Vector2.right));
            Assert.False(PassageRun.Crossed(mid + Vector2.right, mid - Vector2.right));
            Assert.False(PassageRun.Crossed(off - Vector2.right, off + Vector2.right));
        }

        [Test]
        public void CoastBlocksPassage()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            var run = new PassageRun(chart, new Handling(), Coast.Project(56.365, 26.40), 180);
            for (int i = 0; i < 25000 && run.Status == Outcome.Sailing; ++i) run.Advance(1, 0);
            Assert.AreEqual(Outcome.Aground, run.Status);
        }

        [Test]
        public void SlowAheadFarFromOriginAndReverseBraking()
        {
            var start = new Vector2(450000, -270000);
            var pilot = new Pilot(new Handling(), start, 90);
            for (int i = 0; i < 2000; i++) pilot.Step(.02f, .05f, 0);
            Assert.Greater(pilot.Position.x - start.x, 7);
            Assert.Less(pilot.Speed, .5f);
            pilot.Step(.02f, -1, 0);
            Assert.Greater(pilot.Speed, 0);
            for (int i = 0; i < 1200; i++) pilot.Step(.02f, -1, 0);
            Assert.Less(pilot.Speed, -1);
        }

        [Test]
        public void RudderNeedsFlowAndTime()
        {
            var ship = new Pilot(new Handling(), Vector2.zero, 0);
            for (int i = 0; i < 100; i++) ship.Step(.02f, 0, 1);
            Assert.Zero(ship.Yaw);
            ship.Step(.02f, 1, 1);
            Assert.Less(ship.Yaw, .01f);
            for (int i = 0; i < 800; i++) ship.Step(.02f, 1, 1);
            Assert.Greater(ship.Yaw, 1);
        }
    }
}
