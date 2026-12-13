using UnityEngine;
using UnityEngine.InputSystem;

namespace Passage
{
    public sealed class Helm : MonoBehaviour
    {
        [SerializeField] Handling handling = new Handling();
        public PassageRun Run { get; private set; }
        public Coast Chart { get; private set; }
        public Camera View { get; private set; }
        public float Throttle => Run.Throttle;
        public int Rate => Run.Rate;
        public TravelBlock TravelNotice { get; private set; }
        float noticeUntil;
        float orbit = 31, elevation = 11, distance = 430;
        Camera reflection;
        RenderTexture reflected;
        Vector2 rippleOffset;
        Vector2 previous;
        float helm, lever;
        bool idle;
        Transform tanker, land;
        Mesh hull;
        Material stone, paint, sea, air;
        Headlands headlands;
        Instruments display;
        public RenderTexture ChartImage => display.Chart.Image;

        static Material Load(string resource) => new Material(Resources.Load<Shader>(resource));

        void Awake()
        {
            Chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            paint = Load("Solid");
            stone = Load("Solid");
            stone.SetFloat("_Rock", 1);
            sea = Load("Sea");
            air = Load("Atmosphere");

            land = new GameObject("Coast / local origin").transform;
            land.SetParent(transform, false);
            headlands = new Headlands(Chart, land, stone);
            hull = new Geometry().Tanker();
            tanker = Geometry.Place("Civilian tanker", transform, hull, paint, Vector3.zero).transform;
            Primitive("Gulf", PrimitiveType.Plane, sea, 13000);
            Primitive("Sky", PrimitiveType.Cube, air, 100000);

            View = new GameObject("Chase camera", typeof(Camera)).GetComponent<Camera>();
            View.tag = "MainCamera";
            View.transform.SetParent(transform, false);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.nearClipPlane = 1;
            View.farClipPlane = 100000;
            View.fieldOfView = 43;
            reflection = new GameObject("Sea reflection", typeof(Camera)).GetComponent<Camera>();
            reflection.transform.SetParent(transform, false);
            reflection.enabled = false;
            reflection.clearFlags = CameraClearFlags.SolidColor;
            reflection.backgroundColor = Color.clear;
            reflection.cullingMask = ~(1 << 4);
            reflection.nearClipPlane = View.nearClipPlane;
            reflection.farClipPlane = View.farClipPlane;
            reflection.fieldOfView = View.fieldOfView;
            reflected = new RenderTexture(800, 450, 24, RenderTextureFormat.ARGB32);
            reflected.wrapMode = TextureWrapMode.Clamp;
            reflection.targetTexture = reflected;
            sea.SetTexture("_Reflection", reflected);
            display = new Instruments(Chart);
            Restart();
            Present();
        }

        void Primitive(string label, PrimitiveType type, Material mat, float size)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = label;
            obj.layer = 4; // Exclude the ocean and sky from the planar reflection.
            obj.transform.SetParent(transform, false);
            obj.transform.localScale = Vector3.one * size;
            Destroy(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public void Restart()
        {
            Run = new PassageRun(Chart, handling);
            helm = lever = 0;
            idle = false;
            TravelNotice = TravelBlock.None;
            orbit = 31; elevation = 11; distance = 430;
            rippleOffset = Vector2.zero;
            previous = Run.Ship.Position;
        }

        void Update()
        {
            var key = Keyboard.current;
            if (key != null)
            {
                if (key.rKey.wasPressedThisFrame) { Restart(); return; }
                if (Run.Status != Outcome.Sailing) return;
                bool ahead = key.wKey.isPressed || key.upArrowKey.isPressed;
                bool astern = key.sKey.isPressed || key.downArrowKey.isPressed;
                lever = (ahead ? 1 : 0) - (astern ? 1 : 0);
                idle = key.spaceKey.isPressed;
                helm = (key.dKey.isPressed || key.rightArrowKey.isPressed ? 1 : 0)
                     - (key.aKey.isPressed || key.leftArrowKey.isPressed ? 1 : 0);
                int requested = key.digit1Key.wasPressedThisFrame ? 1 :
                    key.digit2Key.wasPressedThisFrame ? 30 :
                    key.digit3Key.wasPressedThisFrame ? 300 :
                    key.digit4Key.wasPressedThisFrame ? PassageRun.MaxRate : 0;
                UpdateTravel(requested, ahead || astern || idle);
                if (key.cKey.wasPressedThisFrame) { orbit = 0; elevation = 15; distance = 448; }
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 drag = mouse.delta.ReadValue();
                    orbit += drag.x * .19f;
                    elevation = Mathf.Clamp(elevation - drag.y * .14f, 4, 65);
                }
                float scroll = mouse.scroll.ReadValue().y;
                distance = Mathf.Clamp(distance * Mathf.Exp(-Mathf.Clamp(scroll, -1, 1) * .12f), 245, 1600);
            }
        }

        void UpdateTravel(int requested, bool engineInput)
        {
            if (engineInput || helm != 0) Run.SetRate(1);
            else if (requested != 0) Run.SetRate(requested);

            // Show only rejected requests. Never queue an automatic retry.
            if (requested > 1 && Rate == 1) noticeUntil = Time.unscaledTime + 3f;
            else if (requested != 0 || TravelNotice == TravelBlock.None) noticeUntil = 0;
            TravelNotice = Time.unscaledTime >= noticeUntil ? TravelBlock.None :
                engineInput ? TravelBlock.EngineInput :
                helm != 0 ? TravelBlock.Turning : Run.TravelRestriction;
        }

        void FixedUpdate()
        {
            int before = Run.Steps;
            Run.AdvanceControls(lever, idle, helm);
            // Use the actual batch length when a turn or course exit interrupts a batch.
            Vector2 p = Run.Ship.Position;
            rippleOffset += (p - previous) / Mathf.Max(1, Run.Steps - before);
            previous = p;
        }
        void LateUpdate() => Present();

        void Present()
        {
            display.Chart.Render(Run);
            Pilot s = Run.Ship;
            Vector2 p = s.Position;
            headlands.Refresh(p);
            land.localPosition = new Vector3(-p.x, 0, -p.y);
            float t = Time.time;
            tanker.localPosition = Vector3.up * (.22f * Mathf.Sin(t * .69f));
            tanker.localRotation = Quaternion.Euler(.18f * Mathf.Sin(t * .53f), s.Heading,
                .48f * Mathf.Sin(t * .55f) + s.Yaw * .38f);
            var origin = new Vector4(p.x, p.y, 0, 0);
            stone.SetVector("_EastNorth", origin);
            sea.SetVector("_EastNorth", new Vector4(rippleOffset.x, rippleOffset.y, 0, 0));
            sea.SetVector("_Ship", new Vector4(s.Forward.x, s.Forward.y,
                Run.Status == Outcome.Sailing ? s.Speed / (handling.topKnots * Pilot.Knot) : 0, s.Yaw / 4));
            Quaternion aim = Quaternion.Euler(elevation, s.Heading + orbit, 0);
            Vector3 eye = Vector3.up * 36 - aim * Vector3.forward * distance;
            View.transform.SetPositionAndRotation(eye, aim);
            eye.y = -eye.y;
            reflection.transform.SetPositionAndRotation(eye, Quaternion.Euler(-elevation, s.Heading + orbit, 0));
        }
        void OnEnable() => Camera.onPreCull += Reflect;
        void OnDisable() => Camera.onPreCull -= Reflect;

        void Reflect(Camera source)
        {
            // Match the destination aspect even for a resized Game view or an offscreen capture.
            if (source != View || !reflection) return;
            reflection.aspect = source.aspect;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                reflection.Render();
        }

        void OnGUI() => display?.Draw(this);
        void OnDestroy()
        {
            if (reflection) reflection.targetTexture = null;
            if (reflected) { reflected.Release(); Destroy(reflected); }
            headlands?.Dispose();
            display?.Dispose();
            Destroy(hull); Destroy(stone); Destroy(paint); Destroy(sea); Destroy(air);
        }
    }
}
