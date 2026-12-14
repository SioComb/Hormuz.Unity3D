using UnityEngine;

namespace Passage
{
    // Scenery only. Each fictional freighter sails a closed ellipse beside a guide leg.
    public sealed class Merchant
    {
        readonly Vector2 centre, major, minor;
        readonly float phase, angularSpeed;
        public Vector2 Position { get; private set; }
        public float Heading { get; private set; }

        Merchant(int leg, float along, float length, float offset, float start, float speed)
        {
            Vector2 axis = (Voyage.Guide[leg] - Voyage.Guide[leg - 1]).normalized;
            Vector2 side = Vector2.Perpendicular(axis);
            centre = Voyage.Guide[leg - 1] + axis * along + side * offset;
            major = axis * length;
            minor = side * 650;
            phase = start;
            angularSpeed = speed / length;
            Update(0);
        }

        public void Update(double seconds)
        {
            float angle = (float)((phase + seconds * angularSpeed) % (2 * System.Math.PI));
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            Position = centre + major * c + minor * s;
            Heading = Voyage.Bearing((minor * c - major * s) * Mathf.Sign(angularSpeed));
        }

        public static Merchant[] Fleet() => new[]
        {
            new Merchant(1, 5700, 5400, -1100, 3.63f, 7),
            new Merchant(1, 110000, 31000, 1100, .7f, -6),
            new Merchant(2, 65000, 23000, -1200, 2, 8),
            new Merchant(3, 93000, 42000, 1200, 4, -7),
            new Merchant(4, 55000, 21000, -1100, 1, 6),
            new Merchant(5, 29000, 12000, -1050, 2, -7),
            new Merchant(6, 16000, 7000, 1050, 4, 8),
            new Merchant(7, 43000, 17000, 1100, 1, -8),
            new Merchant(8, 50000, 18000, -1100, 2, 6),
            new Merchant(9, 135000, 57000, 1200, 4, 7),
            new Merchant(9, 260000, 38000, -1100, .5f, -8)
        };
    }
}
