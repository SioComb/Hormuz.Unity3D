using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Passage.Tests
{
    public class RenderCostTests
    {
        [UnityTest]
        public IEnumerator UnderwayCameraCost()
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device in batch mode.");
            yield return SceneManager.LoadSceneAsync("Hormuz3D");
            var bridge = Object.FindAnyObjectByType<Helm>();
            for (int i = 0; i < 3200; i++) bridge.Run.Advance(1, i >= 2900 ? .65f : 0);
            for (int i = 0; i < 30; i++) yield return null;

            Measure(bridge.View, "camera");
        }

        // A one-pixel readback includes the GPU fence. Compare like-for-like, not FPS.
        public static void Measure(Camera camera, string label)
        {
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(1440, 810, 24);
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            var samples = new double[61];
            var watch = new System.Diagnostics.Stopwatch();
            try
            {
                camera.targetTexture = target;
                for (int i = -10; i < samples.Length; i++)
                {
                    watch.Restart();
                    camera.Render();
                    RenderTexture.active = target;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                    watch.Stop();
                    if (i >= 0) samples[i] = watch.Elapsed.TotalMilliseconds;
                }
                System.Array.Sort(samples);
                Debug.Log($"PASSAGE {label} {SystemInfo.graphicsDeviceName} 1440x810 median={samples[30]:F2}ms p95={samples[57]:F2}ms");
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixel);
            }
        }
    }
}
