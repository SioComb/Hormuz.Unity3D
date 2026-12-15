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
        public VoyageTime Clock { get; } = new VoyageTime();
        public System.DateTime Now => Clock.At(Run.Steps);
        public bool EditingTime { get; private set; }
        public bool ShowMap { get; private set; }
        public Merchant[] Fleet { get; } = Merchant.Fleet();
        Transform[] merchants;
        Mesh freighter;
        WakeRenderer wake;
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
        Waterfront waterfront;
        Shoreline shoreline;
        Instruments display;
        public RenderTexture ChartImage => display.Chart.Image;
        public RenderTexture RouteImage => display.Route.Image;

        static Material Load(string resource) => new Material(Resources.Load<Shader>(resource));

        void Awake()
        {
            Chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            paint = Load("Solid");
            stone = Load("Solid");
            stone.SetFloat("_Rock", 1);
            sea = Load("Sea");
            shoreline = new Shoreline(Chart);
            air = Load("Atmosphere");

            land = new GameObject("Coast / local origin").transform;
            land.SetParent(transform, false);
            headlands = new Headlands(Chart, land, stone);
            waterfront = new Waterfront(land, headlands.Elevation, stone);
            hull = new Geometry().Tanker();
            tanker = Geometry.Place("Civilian tanker", transform, hull, paint, Vector3.zero).transform;
            freighter = new Geometry().Freighter();
            merchants = new Transform[Fleet.Length];
            for (int i = 0; i < Fleet.Length; i++)
                merchants[i] = Geometry.Place($"Merchant {i + 1:00}", transform, freighter, paint, Vector3.zero).transform;
            wake = new WakeRenderer(transform, tanker);
            Primitive("Gulf", PrimitiveType.Plane, sea, 13000);
            Primitive("Sky", PrimitiveType.Cube, air, 100000);

            View = new GameObject("Chase camera", typeof(Camera)).GetComponent<Camera>();
            View.tag = "MainCamera";
            View.gameObject.AddComponent<AudioListener>();
            View.gameObject.AddComponent<PassageAudio>().Initialize(this);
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
            reflected = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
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
            ShowMap = EditingTime = false;
            wake.Clear();
            foreach (var merchant in Fleet) merchant.Update(0);
            Run = new PassageRun(Chart, handling);
            helm = lever = 0;
            idle = false;
            TravelNotice = TravelBlock.None;
            noticeUntil = 0;
            orbit = 31; elevation = 11; distance = 430;
            rippleOffset = Vector2.zero;
            previous = Run.Ship.Position;
        }

        void Update()
        {
            var key = Keyboard.current;
            if (EditingTime)
            {
                if (key == null) return;
                if (key.escapeKey.wasPressedThisFrame) EditingTime = false;
                else if (key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame)
                {
                    Clock.Apply();
                    Restart();
                }
                else if (key.leftArrowKey.wasPressedThisFrame) Clock.Select(-1);
                else if (key.rightArrowKey.wasPressedThisFrame) Clock.Select(1);
                else if (key.upArrowKey.wasPressedThisFrame) Clock.Adjust(1);
                else if (key.downArrowKey.wasPressedThisFrame) Clock.Adjust(-1);
                return;
            }
            if (key != null)
            {
                if (key.tKey.wasPressedThisFrame)
                {
                    ShowMap = false;
                    EditingTime = true;
                    Clock.Begin();
                    lever = helm = 0;
                    idle = false;
                    return;
                }
                if (key.mKey.wasPressedThisFrame) ShowMap = !ShowMap;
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
            if (EditingTime) return;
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
            if (!ShowMap) display.Chart.Render(Run);
            Pilot s = Run.Ship;
            Vector2 p = s.Position;
            var sun = VoyageTime.Sun(Now);
            air.SetVector("_Sun", sun);
            stone.SetVector("_Sun", sun);
            paint.SetVector("_Sun", sun);
            sea.SetVector("_Sun", sun);
            wake.Render(Run, sun);
            for (int i = 0; i < Fleet.Length; i++)
            {
                var m = Fleet[i];
                m.Update(Run.ElapsedSeconds);
                Vector2 offset = m.Position - p;
                bool visible = offset.sqrMagnitude < 30000f * 30000f;
                var model = merchants[i];
                if (visible != model.gameObject.activeSelf) model.gameObject.SetActive(visible);
                if (visible) model.SetLocalPositionAndRotation(new Vector3(offset.x, 0, offset.y), Quaternion.Euler(0, m.Heading, 0));
            }
            if (ShowMap) display.Route.Render(Run, Fleet, Now, display.Chart);
            headlands.Refresh(p, Headlands.LookAhead(s, Rate));
            waterfront.Refresh(p, sun);
            shoreline.Update(p, sea, stone);
            land.localPosition = new Vector3(-p.x, 0, -p.y);
            float t = Time.time;
            tanker.localPosition = Vector3.up * (.22f * Mathf.Sin(t * .69f));
            tanker.localRotation = Quaternion.Euler(.18f * Mathf.Sin(t * .53f), s.Heading,
                .48f * Mathf.Sin(t * .55f) + s.Yaw * .38f);
            var origin = new Vector4(p.x, p.y, 0, 0);
            stone.SetVector("_EastNorth", origin);
            sea.SetVector("_ChartOrigin", origin);
            sea.SetVector("_EastNorth", new Vector4(rippleOffset.x, rippleOffset.y, 0, 0));
            sea.SetVector("_Ship", new Vector4(s.Forward.x, s.Forward.y,
                Run.Status == Outcome.Sailing ? Run.AheadPower : 0, 0));
            Quaternion aim = Quaternion.Euler(elevation, s.Heading + orbit, 0);
            Vector3 eye = Vector3.up * 36 - aim * Vector3.forward * distance;
            View.transform.SetPositionAndRotation(eye, aim);
        }
        void OnEnable() => Camera.onPreCull += Reflect;
        void OnDisable() => Camera.onPreCull -= Reflect;

        void Reflect(Camera source)
        {
            // Match the destination aspect even for a resized Game view or an offscreen capture.
            if (source != View || !reflection) return;
            var cameraTransform = source.transform;
            Vector3 Mirror(Vector3 v) => new Vector3(v.x, -v.y, v.z);
            reflection.transform.SetPositionAndRotation(Mirror(cameraTransform.position),
                Quaternion.LookRotation(Mirror(cameraTransform.forward), -Mirror(cameraTransform.up)));
            reflection.aspect = source.aspect;
            reflection.fieldOfView = source.fieldOfView;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                reflection.Render();
        }

        void OnGUI() => display?.Draw(this);
        void OnDestroy()
        {
            if (reflection) reflection.targetTexture = null;
            if (reflected) { reflected.Release(); Destroy(reflected); }
            headlands?.Dispose();
            waterfront?.Dispose();
            shoreline?.Dispose();
            wake?.Dispose();
            Destroy(freighter);
            display?.Dispose();
            Destroy(hull); Destroy(stone); Destroy(paint); Destroy(sea); Destroy(air);
        }
    }
}
