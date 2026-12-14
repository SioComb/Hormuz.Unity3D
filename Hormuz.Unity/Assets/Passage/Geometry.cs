using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    // Bake fittings into a single flat-shaded mesh instead of a hierarchy of primitive renderers.
    public sealed partial class Geometry
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<int> t = new List<int>();
        // A high bit on the paint code marks glazing in the vertex alpha channel.
        const int Window = 1 << 24;
        const int Facade = 1 << 25;
        static Color32 Paint(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex,
            (byte)((hex & Window) != 0 ? 0 : (hex & Facade) != 0 ? 128 : 255));

        public static MeshFilter Place(string name, Transform parent, Mesh mesh, Material mat, Vector3 at)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            var filter = part.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return filter;
        }

        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, int hex)
        {
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            for (int i = 0; i < 4; i++) c.Add(Paint(hex));
            t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
        }

        void Box(float x, float y, float z, float w, float h, float l, int hex)
        {
            Vector3 a = new Vector3(x - w / 2, y - h / 2, z - l / 2);
            Vector3 b = a + Vector3.right * w, d = b + Vector3.forward * l, e = a + Vector3.forward * l, u = Vector3.up * h;
            Quad(a + u, e + u, d + u, b + u, hex); Quad(a, b, d, e, hex);
            Quad(a, a + u, b + u, b, hex); Quad(e, d, d + u, e + u, hex);
            Quad(a, e, e + u, a + u, hex); Quad(b, b + u, d + u, d, hex);
        }

        void Pipe(Vector3 a, Vector3 b, float r, int hex, int sides = 8)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r;
            Vector3 w = Vector3.Cross(dir, u);
            Vector3 last = u;
            for (int i = 1; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                Vector3 next = u * Mathf.Cos(angle) + w * Mathf.Sin(angle);
                Quad(a + last, a + next, b + next, b + last, hex);
                Quad(b, b + last, b + next, b, hex);
                Quad(a, a + next, a + last, a, hex);
                last = next;
            }
        }

        const int Ivory = 0xf7eee0, Steel = 0x849197, Dark = 0x192d38, Gold = 0xffb246, Rust = 0xb44229;
        public Mesh Freighter()
        {
            Box(0, 3, 0, 30, 15, 162, 0x233e54);
            Box(0, 1, 0, 30.2f, 2, 162, Rust);
            for (int i = 0; i < 5; i++) Box(0, 4, 83 + 4 * i, 28 - 5 * i, 14, 4, 0x233e54);
            Box(0, 19, -63, 23, 18, 18, Ivory);
            Box(0, 28, -63, 28, 3, 13, Dark | Window);
            Box(0, 30, -63, 28, 1, 14, Ivory);
            Box(0, 23, -76, 7, 25, 7, Rust);
            int[] colours = { Rust, 0x287f83, 0xd6a254, 0x5783a1 };
            for (int row = 0; row < 9; row++)
                for (int col = 0; col < 5; col++)
                    Box(5.5f * (col - 2), 15, row * 14 - 43, 5.2f, 10 + row % 3 * 3, 13, colours[(row + col) % 4]);
            return Build("Coastal freighter");
        }

        public Mesh Tanker()
        {
            float[] z = { -150, -147, -137, -116, 98, 118, 133, 144, 150 };
            float[] w = { 11, 19, 23.5f, 25, 25, 23, 17, 9, 0.65f };
            float[] y = { -9, 2.8f, 3.2f, 10.8f, 11.6f, 12 };
            int[] paint = { 0xab2e1b, 0xde6540, 0x16303d, 0xf4e7ca, 0x273c46 };
            for (int i = 1; i < z.Length; i++)
            {
                for (int j = 1; j < y.Length; j++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 a = new Vector3(side * w[i - 1], y[j - 1], z[i - 1]), b = new Vector3(side * w[i], y[j - 1], z[i]);
                        Vector3 up = Vector3.up * (y[j] - y[j - 1]);
                        if (side > 0) Quad(a, a + up, b + up, b, paint[j - 1]);
                        else Quad(b, b + up, a + up, a, paint[j - 1]);
                    }
                    if (i == 1 || i == z.Length - 1)
                    {
                        int end = i == 1 ? 0 : i;
                        Box(0, (y[j] + y[j - 1]) / 2, z[end], 2 * w[end], y[j] - y[j - 1], 0.1f, paint[j - 1]);
                    }
                }
                Vector3 left = new Vector3(-w[i - 1], 12, z[i - 1]), right = new Vector3(w[i - 1], 12, z[i - 1]);
                Quad(left, new Vector3(-w[i], 12, z[i]), new Vector3(w[i], 12, z[i]), right, 0xae4932);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 1; i < z.Length; i++)
                    Pipe(new Vector3(side * (w[i - 1] - 0.6f), 13.3f, z[i - 1]), new Vector3(side * (w[i] - 0.6f), 13.3f, z[i]), 0.16f, Ivory, 5);
                for (int i = -114; i <= 96; i += 7) Box(side * 24.4f, 12.65f, i, 0.22f, 1.3f, 0.22f, Ivory);
                Box(side * 22.5f, 12.09f, 0, 1.7f, 0.16f, 223, 0xd08b59);
                for (int i = -80; i < 116; i += 22)
                {
                    Box(side * 14, 12.25f, i, 13.8f, 0.45f, 19.8f, Rust);
                    Pipe(new Vector3(side * 13, 12.5f, i), new Vector3(side * 13, 13.4f, i), 2.7f, 0x81332a, 12);
                    Box(side * 13, 13.5f, i, 4, 0.2f, 0.45f, Gold);
                    Pipe(new Vector3(side * 4, 14.2f, i - 6), new Vector3(side * 18, 14.2f, i - 6), 0.46f, 0xd4c6ac);
                    Box(side * 18, 13.2f, i - 6, 1.4f, 2, 1.4f, Steel);
                }
                Box(side * 18.7f, 19, -118, 3.5f, 3.4f, 10, 0xff641c);
                for (int j = -1; j <= 1; j++) Box(side * 17, 20, -118 + j * 4, 0.55f, 6, 0.65f, Ivory);
            }
            for (int i = -90; i <= 110; i += 8) Box(0, 13, i, 12, 1.9f, 0.85f, 0x6f3930);
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 1.55f;
                Pipe(new Vector3(x, 14, -92), new Vector3(x, 14, 122), 0.64f, i % 2 == 0 ? Ivory : Steel);
                for (int j = -76; j <= 110; j += 32)
                    Pipe(new Vector3(x, 14, j), new Vector3(x, 14, j + 0.6f), 0.82f, Dark);
            }
            Box(0, 15.2f, 14, 2.4f, 0.45f, 218, 0xe2b169);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(i * 11, 15, 7, 3, 6, 3, Ivory);
                Box(i * 14, 18.2f, 7, 9, 0.9f, 1.4f, Gold);
            }

            // Aft accommodation block with recessed windows, overhanging bridge and funnel.
            Box(0, 20.5f, -114, 30, 17, 24, 0xe4ddd1);
            for (int floor = 0; floor < 4; floor++)
            {
                float h = 15 + floor * 3.8f;
                Box(0, h + 1.4f, -114, 31, 0.42f, 25, Ivory);
                for (int i = -4; i <= 4; i++) Box(i * 3, h, -126.1f, 1.5f, 1.3f, 0.3f, Dark | Window);
                for (int side = -1; side <= 1; side += 2)
                    for (int i = -3; i <= 3; i++) Box(side * 15.1f, h, -114 + i * 3, 0.35f, 1.5f, 1.45f, Dark | Window);
            }
            Box(0, 29.4f, -107, 46, 1.6f, 14, Ivory);
            Box(0, 31.6f, -107, 37, 3.2f, 11, 0x244354 | Window);
            for (int i = -6; i <= 6; i++) Box(i * 3, 31.6f, -107, 0.32f, 3.4f, 11.6f, Ivory);
            Box(0, 33.7f, -107, 39, 1, 13, Ivory);
            Box(0, 34.3f, -107, 34, 0.3f, 10, 0x497674);
            Box(0, 21, -134, 11, 18, 10, 0xc94225);
            Box(0, 30, -134, 11.3f, 3, 10.3f, Ivory);
            Box(0, 33, -134, 11.5f, 3, 10.5f, Dark);
            for (int i = -1; i <= 1; i++) Pipe(new Vector3(3 * i, 34, -134), new Vector3(3 * i, 36, -134), 1.2f, Dark);
            for (int i = -1; i <= 1; i++) Box(i * 12, 36, -108, 0.36f, 7, 0.36f, Ivory);
            Box(0, 41, -107, 1, 15, 1, Ivory);
            Box(0, 42, -107, 13, 0.6f, 0.65f, Ivory);
            Box(0, 46, -107, 7, 0.65f, 0.65f, Dark);
            Box(0, 18.5f, 134, 0.8f, 13, 0.8f, Ivory);
            Box(0, 23, 134, 8, 0.5f, 0.4f, Ivory);
            for (int i = -1; i <= 1; i += 2) Box(8 * i, 13, 127, 5, 2, 4, Steel);
            return Build("300 m product tanker");
        }

        Mesh Build(string label)
        {
            Mesh mesh = new Mesh { name = label };
            mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
