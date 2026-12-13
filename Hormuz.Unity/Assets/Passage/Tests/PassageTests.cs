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
            ChartPanelTests.SaveDeparture(bridge.ChartImage);
            Capture(bridge, "Departure");
            var settings = InputSystem.settings;
            var temporary = Object.Instantiate(settings);
            temporary.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            temporary.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            temporary.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = temporary;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            void Press(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.Update();
                keyboard.MakeCurrent();
            }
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
                Debug.Log($"PASSAGE input {Keyboard.current.wKey.isPressed} enabled={keyboard.enabled} current={keyboard == Keyboard.current} active={bridge.isActiveAndEnabled}");
                yield return new WaitForSeconds(4);
                Debug.Log($"PASSAGE lever={bridge.Throttle} key={Keyboard.current.wKey.isPressed} speed={s.Speed} current={keyboard == Keyboard.current}");
                Assert.Greater(bridge.Throttle, .85f);
                Assert.Greater(s.Speed, .06f);
                Assert.Less(s.Speed, 5);
                yield return new WaitForSeconds(10);
                float cruise = s.Speed;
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
            }
            finally
            {
                Time.timeScale = saved;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = settings;
                Object.Destroy(temporary);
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
                int lastFrame = 0;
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
                    }
                }
                Debug.Log($"PASSAGE transit steps={run.Steps}, leg={run.Guide.Leg}, status={run.Status}, at={run.Ship.Position}, remaining={run.DistanceToFinish:F0} m");
                Assert.AreEqual(Voyage.Guide.Length - 1, run.Guide.Leg);
                Assert.AreEqual(Outcome.Arrived, run.Status);
                Vector2 at = run.Ship.Position;
                run.Advance(1, 1);
                Assert.AreEqual(at, run.Ship.Position);
                yield return null;
                Capture(bridge, "Arrival");
                bridge.Restart();
                Assert.AreEqual(Outcome.Sailing, bridge.Run.Status);
                Assert.AreEqual(Voyage.Start, bridge.Run.Ship.Position);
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
