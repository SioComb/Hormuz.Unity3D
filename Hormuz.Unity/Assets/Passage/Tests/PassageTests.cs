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
                Assert.That(s.Heading, Is.InRange(90.01f, 96f));
                yield return new WaitForSeconds(5);
                Assert.Greater(s.Heading, 93);
                Press();
                Vector2 before = s.Position;
                yield return new WaitForSeconds(8);
                Assert.Less(s.Speed, cruise);
                Assert.Greater(s.Speed, cruise * .45f);
                Assert.Greater(Vector2.Distance(s.Position, before), 50);
                Debug.Log($"PASSAGE coast {cruise:F2} -> {s.Speed:F2} m/s, heading {s.Heading:F1}, position {s.Position}");
                Assert.AreEqual(Outcome.Sailing, bridge.Run.Status);
                Capture(bridge, "Passage");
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

        [UnityTest]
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
                int ticks = 0;
                while (ticks++ < 7000 && run.Status == Outcome.Sailing)
                {
                    var s = run.Ship;
                    var d = PassageRun.Guide[run.Leg] - s.Position;
                    float desired = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                    float diff = Mathf.DeltaAngle(s.Heading, desired);
                    run.Tick(.1f, 1, Mathf.Clamp((diff - 4.4f * s.Yaw) / 11, -1, 1), 120);
                    if (ticks % 100 == 0) yield return null;
                }
                Debug.Log($"PASSAGE transit ticks={ticks}, leg={run.Leg}, status={run.Status}, at={run.Ship.Position}, remaining={run.DistanceToFinish:F0} m");
                Assert.AreEqual(PassageRun.Guide.Length - 1, run.Leg);
                Assert.AreEqual(Outcome.Arrived, run.Status);
                Vector2 at = run.Ship.Position;
                run.Tick(.1f, 1, 1, 120);
                Assert.AreEqual(at, run.Ship.Position);
                yield return null;
                Capture(bridge, "Arrival");
                bridge.Restart();
                Assert.AreEqual(Outcome.Sailing, bridge.Run.Status);
                Assert.AreEqual(Vector2.zero, bridge.Run.Ship.Position);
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
            for (int i = 0; i < 800; ++i) run.Tick(.02f, 1, 0, 300);
            Assert.AreEqual(Outcome.Aground, run.Status);
        }

        [Test]
        public void SlowAheadFarFromOriginAndReverseBraking()
        {
            var start = new Vector2(450000, -270000);
            var pilot = new Pilot(new Handling(), start, 90);
            for (int i = 0; i < 2000; i++) pilot.Step(.02f, .05f, 0, 1);
            Assert.Greater(pilot.Position.x - start.x, 7);
            Assert.Less(pilot.Speed, .5f);
            pilot.Step(.02f, -1, 0, 1);
            Assert.Greater(pilot.Speed, 0);
            for (int i = 0; i < 1200; i++) pilot.Step(.02f, -1, 0, 1);
            Assert.Less(pilot.Speed, -1);
        }

        [Test]
        public void RudderNeedsFlowAndTime()
        {
            var ship = new Pilot(new Handling(), Vector2.zero, 0);
            for (int i = 0; i < 100; i++) ship.Step(.02f, 0, 1, 30);
            Assert.Zero(ship.Yaw);
            ship.Step(.02f, 1, 1, 30);
            Assert.Less(ship.Yaw, .01f);
            for (int i = 0; i < 800; i++) ship.Step(.02f, 1, 1, 30);
            Assert.Greater(ship.Yaw, 1);
        }
    }
}
