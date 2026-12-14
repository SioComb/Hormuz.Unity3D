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

    // Heading clockwise from north. One step always uses simulated seconds.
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

        public void Step(float dt, float telegraph, float helm)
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
            Vector2 travel = Forward * (Speed * dt);
            east += travel.x;
            north += travel.y;
        }
    }

    public enum Outcome { Sailing, Arrived, Aground }
    public enum TravelBlock { None, Ended, EngineInput, Turning, OffCourse, NearWaypoint, NotAhead, Heading }

    public sealed class PassageRun
    {
        public static readonly Vector2 South = Coast.Project(59.795, 22.5372);
        public static readonly Vector2 North = Coast.Project(61.7425, 25.05);
        public const int MaxRate = 1200;
        public const int StepsPerSecond = 50;
        public const float StepSeconds = 1f / StepsPerSecond;
        public double ElapsedSeconds => (double)Steps / StepsPerSecond;
        public Wake Trail { get; } = new Wake();
        public float AheadPower => Mathf.Clamp01(Ship.Speed / (tuning.topKnots * Pilot.Knot));
        readonly Handling tuning;
        readonly Coast coast;
        Vector2 clearCentre = Vector2.positiveInfinity;
        float clearRadius;
        public Pilot Ship { get; }
        public Outcome Status { get; private set; }
        public Guidance Guide { get; }
        public int Rate { get; private set; } = 1;
        public int Steps { get; private set; }
        public float Throttle { get; private set; }
        public PassageRun(Coast chart, Handling tune)
            : this(chart, tune, Voyage.Start, Voyage.StartHeading) { }

        public PassageRun(Coast chart, Handling tune, Vector2 start, float heading)
        {
            coast = chart;
            tuning = tune;
            Ship = new Pilot(tune, start, heading);
            Trail.Record(Ship, 0, 0);
            Guide = new Guidance(start);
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

        public void SetRate(int rate)
        {
            Rate = rate > 1 && TravelRestriction == TravelBlock.None ? Mathf.Min(rate, MaxRate) : 1;
        }

        public TravelBlock TravelRestriction
        {
            get
            {
                if (Status != Outcome.Sailing) return TravelBlock.Ended;
                if (Guide.OffCourse) return TravelBlock.OffCourse;
                if ((Guide.Next - Ship.Position).sqrMagnitude <= 1300f * 1300f) return TravelBlock.NearWaypoint;
                if (Ship.Speed <= .1f) return TravelBlock.NotAhead;
                if (Mathf.Abs(Ship.Rudder) >= .01f || Mathf.Abs(Ship.Yaw) >= .05f) return TravelBlock.Turning;
                if (Mathf.Abs(Mathf.DeltaAngle(Ship.Heading, Guide.Course)) >= 10) return TravelBlock.Heading;
                return TravelBlock.None;
            }
        }

        // A direct telegraph order, used by the scripted voyage.
        public void Advance(float throttle, float helm)
        {
            Throttle = throttle;
            AdvanceControls(0, false, helm);
        }

        // A manual order must cancel fast travel before the first simulation step.
        public void AdvanceControls(float lever, bool idle, float helm)
        {
            if (Status != Outcome.Sailing) return;
            if (lever != 0 || idle || helm != 0) Rate = 1;
            for (int i = 0; i < Rate; ++i)
            {
                Vector2 last = Ship.Position;
                Throttle = idle ? 0 : Mathf.Clamp(Throttle + lever * .45f * StepSeconds, -1, 1);
                Ship.Step(StepSeconds, Throttle, helm);
                Steps++;
                if (Steps % 10 == 0) Trail.Record(Ship, Steps, AheadPower);
                Vector2 p = Ship.Position;
                int leg = Guide.Leg;
                if (Grounded(p)) Status = Outcome.Aground;
                else if (Crossed(last, p)) Status = Outcome.Arrived;
                else Guide.Advance(last, p);
                if (Status != Outcome.Sailing || (Rate > 1 && (leg != Guide.Leg || TravelRestriction != TravelBlock.None)))
                {
                    Rate = 1;
                    break;
                }
            }
        }

        bool Grounded(Vector2 p)
        {
            // A cached disk is safe for every orientation of the entire 160 m hull envelope.
            // Check inclusion on every substep. Near land keep the original circle tests.
            if ((p - clearCentre).sqrMagnitude < clearRadius * clearRadius) return false;
            clearCentre = p;
            clearRadius = 1000;
            while (clearRadius >= 1)
            {
                if (!coast.IsLand(p, 160 + clearRadius)) return false;
                clearRadius *= .25f;
            }
            clearRadius = 0;
            for (int j = -3; j <= 3; ++j)
                if (coast.IsLand(p + Ship.Forward * (42 * j), 33)) return true;
            return false;
        }
    }
}
