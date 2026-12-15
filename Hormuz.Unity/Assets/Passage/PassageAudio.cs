using UnityEngine;
using UnityEngine.InputSystem;

namespace Passage
{
    public sealed class PassageAudio : MonoBehaviour
    {
        Helm helm;
        AudioSource spray, engine, horn;

        public void Initialize(Helm owner)
        {
            helm = owner;
            Source("Sea", .29f);
            spray = Source("Spray", 0);
            engine = Source("Engine", .045f);
            horn = Source("Horn", .7f, false);
        }

        AudioSource Source(string sound, float volume, bool loop = true)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = loop;
            source.volume = volume;
            source.clip = Resources.Load<AudioClip>("Hormuz" + sound);
            if (!source.clip) Debug.LogWarning("Missing Hormuz" + sound, this);
            else if (loop) source.Play();
            return source;
        }

        void Update()
        {
            if (!helm || helm.Run == null) return;
            var ship = helm.Run.Ship;
            bool sailing = helm.Run.Status == Outcome.Sailing && !helm.EditingTime;
            float speed = sailing ? Mathf.Clamp01(Mathf.Abs(ship.Speed) / (18 * Pilot.Knot)) : 0;
            float power = sailing ? Mathf.Clamp01(Mathf.Abs(ship.Engine)) : 0;
            // Use real time even when the voyage is accelerated.
            float blend = 1 - Mathf.Exp(-3 * Time.unscaledDeltaTime);
            spray.volume = Mathf.Lerp(spray.volume, .42f * Mathf.Sqrt(speed), blend);
            engine.volume = Mathf.Lerp(engine.volume, .045f + .16f * power, blend);
            engine.pitch = Mathf.Lerp(engine.pitch, .84f + .44f * power, blend);

            var keys = Keyboard.current;
            if (sailing && keys != null && keys.hKey.wasPressedThisFrame && horn.clip && !horn.isPlaying)
                horn.Play();
        }
    }
}
