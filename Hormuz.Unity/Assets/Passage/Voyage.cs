using UnityEngine;

namespace Passage
{
    // Fictional game guide, not a shipping lane. X east and Y north, in metres.
    public static class Voyage
    {
        public static readonly Vector2[] Guide = {
            Coast.Project(50.345, 29.304), Coast.Project(51.4, 27.7),
            Coast.Project(52.4, 26.7), Coast.Project(54.35, 26.1),
            Coast.Project(55.65, 26.47), Coast.Project(56.32, 26.45),
            Coast.Project(56.64, 26.40), Coast.Project(56.85, 25.6),
            Coast.Project(57.70, 24.95), Coast.Project(61.36, 23.72)
        };
        public static Vector2 Start => Guide[0];
        public static float StartHeading => Bearing(Guide[1] - Start);
        public static float Bearing(Vector2 delta) =>
            Mathf.Repeat(Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 360);

        public static string Region(int leg) => leg == 1 ? "KHARG ISLAND" :
            leg <= 4 ? "PERSIAN GULF" : leg <= 7 ? "STRAIT OF HORMUZ" : "GULF OF OMAN";
    }

    public sealed class Guidance
    {
        public const float HalfWidth = 6000f;
        public const float ArrivalRadius = 1000f;
        public int Leg { get; private set; } = 1;
        public bool OffCourse { get; private set; }
        public Vector2 Next => Voyage.Guide[Leg];
        public Vector2 Target { get; private set; }
        public float Course { get; private set; }
        Vector2 direction;
        Vector2 outgoing;
        float length;

        public Guidance(Vector2 start)
        {
            SelectLeg();
            Locate(start);
        }

        void SelectLeg()
        {
            var segment = Next - Voyage.Guide[Leg - 1];
            length = segment.magnitude;
            direction = segment / length;
            outgoing = Leg + 1 < Voyage.Guide.Length
                ? (Voyage.Guide[Leg + 1] - Next).normalized : Vector2.zero;
            Course = Voyage.Bearing(direction);
        }

        void Locate(Vector2 position)
        {
            var origin = Voyage.Guide[Leg - 1];
            float along = Mathf.Clamp(Vector2.Dot(position - origin, direction), 0, length);
            var closest = origin + direction * along;
            OffCourse = (position - closest).sqrMagnitude > HalfWidth * HalfWidth;
            Target = OffCourse ? closest : Next;
        }

        public void Advance(Vector2 previous, Vector2 position)
        {
            if (Leg < Voyage.Guide.Length - 1 && Passed(previous - Next, position - Next))
            {
                Leg++;
                SelectLeg();
            }
            Locate(position);
        }

        bool Passed(Vector2 a, Vector2 b)
        {
            // Evaluate the swept segment, including a crossing between two samples.
            var travel = b - a;
            float t = Mathf.Clamp01(-Vector2.Dot(a, travel) / Mathf.Max(travel.sqrMagnitude, 1e-8f));
            if ((a + t * travel).sqrMagnitude <= ArrivalRadius * ArrivalRadius) return true;
            float before = Vector2.Dot(a, direction), after = Vector2.Dot(b, direction);
            // An inside turn can miss both the arrival circle and the incoming
            // gate. Hand over only within the corner, on the outgoing side of
            // the angle bisector and moving away along the next leg (within 30°).
            if (after < 0)
            {
                return b.sqrMagnitude <= HalfWidth * HalfWidth &&
                    Vector2.Dot(b, outgoing) > -after &&
                    Vector2.Dot(b, travel) > 0 &&
                    Vector2.Dot(travel, outgoing) > .8660254f * travel.magnitude;
            }
            if (before >= 0) return false;
            var crossing = a + travel * (-before / (after - before));
            return crossing.sqrMagnitude <= HalfWidth * HalfWidth;
        }
    }
}
