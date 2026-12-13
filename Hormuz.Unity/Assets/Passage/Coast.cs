using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    public sealed class Coast
    {
        // Spherical azimuthal equidistant projection centred near the strait, east/north in metres.
        public static Vector2 Project(double lon, double lat)
        {
            const double rad = Math.PI / 180;
            const double phi0 = 26.4 * rad;
            double phi = lat * rad, d = (lon - 56.32) * rad;
            double e = Math.Cos(phi) * Math.Sin(d);
            double n = Math.Cos(phi0) * Math.Sin(phi) - Math.Sin(phi0) * Math.Cos(phi) * Math.Cos(d);
            double sine = Math.Sqrt(e * e + n * n);
            double k = sine < 1e-12 ? 1 : Math.Asin(sine) / sine; // regional data, < 90° from centre
            return new Vector2((float)(6371008.8 * k * e), (float)(6371008.8 * k * n));
        }

        public readonly List<Vector2[]> Rings = new List<Vector2[]>();
        public readonly List<Edge> Edges = new List<Edge>();
        // Both terrain and chart rasterize horizontal rows. Only visit edges
        // overlapping the row's northing band, including negative northings.
        readonly Dictionary<int, List<Edge>> bands = new Dictionary<int, List<Edge>>();
        static int Band(float north) => Mathf.FloorToInt(north / 600f);

        public void Crossings(float north, List<float> result)
        {
            result.Clear();
            if (!bands.TryGetValue(Band(north), out var candidates)) return;
            foreach (var edge in candidates)
                if (edge.Crosses(north)) result.Add(edge.At(north));
            result.Sort();
        }

        public readonly struct Edge
        {
            public readonly Vector2 A, B, Delta, Min, Max;
            readonly float inverse;
            public Edge(Vector2 a, Vector2 b)
            {
                A = a; B = b; Delta = b - a;
                Min = Vector2.Min(a, b); Max = Vector2.Max(a, b);
                inverse = 1f / Mathf.Max(0.0001f, Delta.sqrMagnitude);
            }

            public float DistanceSquared(Vector2 p)
            {
                Vector2 v = p - A;
                return (v - Delta * Mathf.Clamp01(Vector2.Dot(v, Delta) * inverse)).sqrMagnitude;
            }
            public bool Crosses(float y) => Min.y <= y && y < Max.y;
            public float At(float y) => A.x + (y - A.y) * Delta.x / Delta.y;
        }

        public Coast(string json)
        {
            var data = (IDictionary)new JsonParser(json).Parse();
            foreach (IDictionary feature in (IList)data["features"])
            {
                var geometry = (IDictionary)feature["geometry"];
                var contours = (IList)geometry["coordinates"];
                if ((string)geometry["type"] != "Polygon" || contours.Count != 1)
                    throw new FormatException("Expected single-ring Natural Earth land polygons.");
                var coordinates = (IList)contours[0];
                var ring = new Vector2[coordinates.Count];
                for (int i = 0; i < ring.Length; ++i)
                {
                    var pair = (IList)coordinates[i];
                    ring[i] = Project((double)pair[0], (double)pair[1]);
                    if (i > 0) Edges.Add(new Edge(ring[i - 1], ring[i]));
                }
                Rings.Add(ring);
            }
            foreach (var edge in Edges)
                for (int i = Band(edge.Min.y); i <= Band(edge.Max.y); i++)
                {
                    if (!bands.TryGetValue(i, out var band)) bands.Add(i, band = new List<Edge>());
                    band.Add(edge);
                }
        }

        // Closed rings in this data set do not overlap.
        public bool IsLand(Vector2 p, float clearance = 0)
        {
            bool inside = false;
            foreach (var edge in Edges)
            {
                if (p.y < edge.Min.y - clearance || p.y > edge.Max.y + clearance) continue;
                if (edge.Crosses(p.y) && edge.At(p.y) > p.x) inside = !inside;
                if (clearance > 0 && edge.DistanceSquared(p) <= clearance * clearance) return true;
            }
            return inside;
        }
    }
}
