using System;
using UnityEngine;

namespace Passage
{
    [Serializable]
    public sealed class Handling
    {
        [Min(1)] public float topKnots = 18;
        [Min(1)] public float engineSeconds = 3.8f;
        [Min(1)] public float accelerationSeconds = 13f;
        [Min(1)] public float coastSeconds = 55f;
        [Min(1)] public float brakingSeconds = 6f;
        [Min(0.1f)] public float rudderSeconds = 1.9f;
        [Min(0.1f)] public float yawSeconds = 3.2f;
        [Min(0.1f)] public float turnDegreesPerSecond = 3.4f;
    }

    // Heading in degrees clockwise from north. Response time is in player seconds;
    // passage rate compresses the travel distance only, never the steering delay.
    public sealed class Pilot
    {
        public const float Knot = 1852f / 3600;
        // A 20 ms interval at low speed can be smaller than one float increment offshore.
        double east, north;
        public Vector2 Position => new Vector2((float)east, (float)north);
        public float Heading { get; private set; }
        public float Speed { get; private set; }
        public float Rudder { get; private set; }
        public float Yaw { get; private set; }
        public float Engine { get; private set; }
        public Vector2 Forward => Direction(Heading);
        readonly Handling tune;
        public Pilot(Handling settings, Vector2 start, float heading)
        {
            tune = settings; east = start.x; north = start.y; Heading = heading;
        }
        public static Vector2 Direction(float degrees) =>
            new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));

        static float Lag(float v, float target, float dt, float seconds) =>
            Mathf.Lerp(v, target, 1f - Mathf.Exp(-dt / seconds));

        public void Step(float dt, float telegraph, float helm, float rate)
        {
            Engine = Lag(Engine, Mathf.Clamp(telegraph, -1, 1), dt, tune.engineSeconds);
            float top = tune.topKnots * Knot;
            float demand = Engine * top * (Engine >= 0 ? 1f : 0.36f);
            float response = Speed * demand < 0 ? tune.brakingSeconds :
                Mathf.Abs(demand) > Mathf.Abs(Speed) ? tune.accelerationSeconds : tune.coastSeconds;
            Speed = Lag(Speed, demand, dt, response);
            Rudder = Lag(Rudder, Mathf.Clamp(helm, -1, 1), dt, tune.rudderSeconds);
            float flow = Speed / top;
            float authority = flow / (0.3f + Mathf.Abs(flow)) * (1.7f - 0.55f * Mathf.Abs(flow));
            Yaw = Lag(Yaw, Rudder * authority * tune.turnDegreesPerSecond, dt, tune.yawSeconds);
            Heading = Mathf.Repeat(Heading + Yaw * dt, 360);
            Vector2 travel = Forward * (Speed * rate * dt);
            east += travel.x;
            north += travel.y;
        }
    }

    public enum Outcome { Sailing, Arrived, Aground }

    public sealed class PassageRun
    {
        public static readonly Vector2 South = Coast.Project(59.795, 22.5372);
        public static readonly Vector2 North = Coast.Project(61.7425, 25.05);
        public static readonly Vector2[] Guide = {
            Vector2.zero, Coast.Project(56.64,26.40), Coast.Project(56.85,25.6),
            Coast.Project(57.70,24.95), Coast.Project(61.36,23.72)
        };
        readonly Coast coast;
        public Pilot Ship { get; }
        public Outcome Status { get; private set; }
        public int Leg { get; private set; } = 1;

        public PassageRun(Coast chart, Handling tune, Vector2 start, float heading)
        {
            coast = chart;
            Ship = new Pilot(tune, start, heading);
        }

        public static bool Crossed(Vector2 a, Vector2 b)
        {
            Vector2 line = North - South;
            Vector2 normal = new Vector2(line.y, -line.x);
            float before = Vector2.Dot(a - South, normal), after = Vector2.Dot(b - South, normal);
            if (before >= 0 || after < 0) return false;
            Vector2 cut = Vector2.Lerp(a, b, before / (before - after));
            float t = Vector2.Dot(cut - South, line) / line.sqrMagnitude;
            return t >= 0 && t <= 1;
        }

        public float DistanceToFinish
        {
            get
            {
                Vector2 line = North - South;
                return Vector2.Distance(Ship.Position, South + line * Mathf.Clamp01(Vector2.Dot(Ship.Position - South, line) / line.sqrMagnitude));
            }
        }

        public void Tick(float dt, float throttle, float helm, float rate)
        {
            if (Status != Outcome.Sailing) return;
            Vector2 last = Ship.Position;
            Ship.Step(dt, throttle, helm, rate);
            Vector2 p = Ship.Position;
            // Overlapping circles cover a 300 x 50 m hull. Substep even when time is compressed.
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(p, last) / 30));
            for (int i = 1; i <= steps; ++i)
            {
                Vector2 sample = Vector2.Lerp(last, p, (float)i / steps);
                if (coast.IsLand(sample, 160))
                {
                    for (int j = -3; j <= 3; ++j)
                        if (coast.IsLand(sample + Ship.Forward * (42 * j), 33))
                        {
                            Status = Outcome.Aground;
                            return;
                        }
                }
            }
            if (Crossed(last, p)) Status = Outcome.Arrived;
            while (Leg < Guide.Length - 1 &&
                  ((p - Guide[Leg]).sqrMagnitude < 5000f * 5000f ||
                   Vector2.Dot(p - Guide[Leg], Guide[Leg] - Guide[Leg - 1]) > 0)) Leg++;
        }
    }
}
