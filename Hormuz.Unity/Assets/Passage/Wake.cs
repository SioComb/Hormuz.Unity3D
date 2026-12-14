using UnityEngine;

namespace Passage
{
    // Sample the moving stern in chart coordinates, including intermediate TRAVEL ticks.
    public sealed class Wake
    {
        public const int Capacity = 96;
        public readonly struct Sample
        {
            public readonly Vector2 Position;
            public readonly float Power;
            public readonly int Step;

            public Sample(Pilot ship, float power, int step)
            {
                Position = ship.Position - ship.Forward * 143;
                Power = power;
                Step = step;
            }
        }

        readonly Sample[] history = new Sample[Capacity];
        int head;
        public int Count { get; private set; }
        public Sample this[int age] => history[(head + Capacity - age) % Capacity];

        public void Record(Pilot ship, int step, float power)
        {
            var sample = new Sample(ship, power, step);
            if (Count > 0 && (sample.Position - history[head].Position).sqrMagnitude < 81) return;
            head = (head + 1) % Capacity;
            history[head] = sample;
            Count = Mathf.Min(Count + 1, Capacity);
        }
    }

    public sealed class WakeRenderer
    {
        readonly Mesh mesh = new Mesh { name = "Stern trail" };
        readonly Material foam = new Material(Resources.Load<Shader>("Foam"));
        readonly Material spray;
        readonly Vector3[] vertices = new Vector3[2 * (Wake.Capacity + 1)];
        readonly Vector3[] uv = new Vector3[2 * (Wake.Capacity + 1)];
        readonly int[] indices = new int[6 * Wake.Capacity];
        readonly ParticleSystem[] jets = new ParticleSystem[2];

        public WakeRenderer(Transform root, Transform tanker)
        {
            spray = new Material(foam);
            spray.SetFloat("_Spray", 1);
            mesh.MarkDynamic();
            Geometry.Place("Stern wake", root, mesh, foam, Vector3.zero).gameObject.layer = 4;
            for (int i = 0; i < Wake.Capacity; i++)
            {
                int v = i * 2, k = i * 6;
                indices[k] = v; indices[k + 1] = v + 1; indices[k + 2] = v + 2;
                indices[k + 3] = v + 2; indices[k + 4] = v + 1; indices[k + 5] = v + 3;
            }

            for (int i = 0; i < jets.Length; i++)
            {
                int side = i * 2 - 1;
                var go = new GameObject("Bow spray") { layer = 4 };
                go.transform.SetParent(tanker, false);
                go.transform.localPosition = new Vector3(10 * side, 1, 144);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(side, 1, -1.05f));
                var jet = jets[i] = go.AddComponent<ParticleSystem>();
                jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = jet.main;
                main.maxParticles = 256;
                main.gravityModifier = 1.6f;
                var shape = jet.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 21;
                shape.radius = 1.3f;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = spray;
                renderer.maxParticleSize = .05f;
            }
        }

        public void Clear()
        {
            foreach (var jet in jets) jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            mesh.Clear();
        }

        public void Render(PassageRun run, Vector3 sun)
        {
            foam.SetVector("_Sun", sun);
            spray.SetVector("_Sun", sun);
            float power = run.Status == Outcome.Sailing ? run.AheadPower : 0;
            foreach (var jet in jets)
            {
                if (power < .04f)
                {
                    if (jet.isPlaying) jet.Stop();
                    continue;
                }
                var main = jet.main;
                main.startSize = new ParticleSystem.MinMaxCurve(.35f, 1 + 3 * power);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4 + 6 * power, 5 + 17 * power);
                main.startLifetime = .3f + .93f * power;
                var emission = jet.emission;
                emission.rateOverTime = 180 * power;
                if (!jet.isPlaying) jet.Play();
            }

            var trail = run.Trail;
            var ship = run.Ship;
            Vector2 previous = ship.Position - ship.Forward * 143;
            float distance = 0;
            int rows = 0;
            for (int i = -1; i < trail.Count; i++)
            {
                var sample = i < 0 ? new Wake.Sample(ship, power, run.Steps) : trail[i];
                Vector2 p = sample.Position;
                float age = (run.Steps - sample.Step) * PassageRun.StepSeconds;
                if (age >= 120) break;
                distance += Vector2.Distance(previous, p);
                Vector2 next = i + 1 < trail.Count ? trail[i + 1].Position : p;
                Vector2 across = Vector2.Perpendicular((previous - next).normalized);
                float fade = Mathf.Clamp01(1 - age / 120) * Mathf.Clamp01(1 - (distance - 620) / 200);
                float width = 29 + Mathf.Min(distance * .18f, 95);
                for (int j = 0; j < 2; j++)
                {
                    int side = 2 * j - 1, k = rows * 2 + j;
                    Vector2 v = (p - ship.Position) + across * (side * width);
                    vertices[k] = new Vector3(v.x, .09f, v.y);
                    uv[k] = new Vector3(side, distance, sample.Power * fade);
                }
                previous = p;
                rows++;
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0, 6 * Mathf.Max(0, rows - 1), 0);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(foam);
            Object.Destroy(spray);
        }
    }
}
