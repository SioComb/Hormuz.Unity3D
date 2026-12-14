using System;
using UnityEngine;

namespace Passage
{
    public sealed partial class Geometry
    {
        const int Concrete = 0x97958a, Girder = 0x344551, Orange = 0xdf6432;
        const int Lamp = Window | 0xffbc66;
        readonly System.Collections.Generic.List<(Vector3 at, float radius, int colour)> lamps = new();
        static readonly int[] Stucco = { 0xe9ceac, 0xd4b699, 0xe7d9c6, 0xaea698, 0xb38362, 0xc7d1d0 };
        static readonly int[] CargoPaint = { Rust, 0x287f83, Gold, 0x5783a1, Ivory, 0xad4a2e };

        public Mesh District(Waterfront.Site site, Func<Vector2, float> sample, int seed)
        {
            var random = new System.Random(seed);
            float Ground(float x, float z) => sample(site.Point(x, z));

            // Rows of low buildings with occasional taller apartment blocks.
            for (int row = 0; row < 7; row++)
                for (int col = -10; col <= 10; col++)
                {
                    if (site.Terminal && col >= -3 && col <= 6 && row < 5) continue;
                    if (site.Cargo && row < 2 && Mathf.Abs(col) < 7) continue;
                    bool outskirts = Mathf.Abs(col) > 8 || row == 6;
                    if (random.Next(outskirts ? 3 : 8) == 0) continue;
                    float x = col * 73 + random.Next(-9, 10);
                    float z = -100 - row * 77 + random.Next(-10, 11);
                    float ground = Ground(x, z);
                    if (ground == 0) continue;
                    float width = random.Next(27, 53), depth = random.Next(28, 53);
                    float floors = random.Next(2, 7);
                    if (!site.Terminal && !outskirts && row > 2 && random.Next(5) == 0) floors += random.Next(6, 18);
                    float roof = ground + 3.7f * floors;
                    int tint = Stucco[random.Next(Stucco.Length)];
                    Box(x, (roof - 4) / 2, z, width, roof + 4, depth, tint | Facade);
                    Box(x, roof, z, width + 2, 1.3f, depth + 2, random.Next(3) == 0 ? Concrete : 0xd9cbb7);
                    Box(x - 4, roof + 2, z, width * .43f, 4, depth * .45f, Concrete);
                    if (floors > 10) Box(x, roof + 5, z, 3, 2, 3, Window | 0xff5427);
                }

            if (site.Terminal)
            {
                for (int row = 0; row < 3; row++)
                    for (int col = -2; col <= 4; col++)
                    {
                        float x = col * 94, z = -103 - row * 102;
                        Tank(x, Ground(x, z), z, 35 + (row % 2) * 4);
                    }
                // An elevated pipe rack and a T-shaped loading jetty.
                for (int i = 0; i < 3; i++)
                {
                    float x = 197 + i * 6;
                    Pipe(new Vector3(x, 12, -86), new Vector3(x, 12, 315), 2, Steel, 6);
                }
                Pier(203, 315, 355);
                for (int i = -2; i <= 2; i++)
                {
                    float x = 203 + i * 59;
                    Box(x, 15, 316, 10, 16, 12, Girder);
                    Pipe(new Vector3(x, 21, 316), new Vector3(x, 47, 305), 2.5f, Orange, 6);
                    Pipe(new Vector3(x, 47, 305), new Vector3(x, 28, 345), 2.2f, Gold, 6);
                }
                // Service quay on the opposite side of the storage yard.
                Pier(-482, 128, 330);
                Crane(-553, 117);
                Crane(-405, 117);
                Stacks(-608, 128, random);
                Stacks(-356, 128, random);
            }
            else if (site.Cargo)
            {
                Pier(0, 140, 798);
                for (int i = -2; i <= 2; i++) Crane(i * 155, 130);
                for (int i = -2; i <= 2; i++)
                {
                    Stacks(i * 155 - 53, 140, random);
                    Stacks(i * 155 + 53, 140, random);
                }
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * 125;
                    float y = Ground(x, -140) + 19;
                    Box(x, (y - 5) / 2, -140, 107, y + 5, 140, Steel);
                    Box(x, y, -140, 110, 2, 144, i % 2 == 0 ? Rust : Ivory);
                    Box(x, y - 6, -69, 92, 4, 3, Window | 0xffde9d);
                }
            }
            // Street lamps trace the shore from the water.
            for (int i = -12; i <= 12; i++)
            {
                float x = i * 62, h = Ground(x, -46);
                if (h > 0) LightPost(x, h, -46);
            }
            return Build(site.Terminal ? "Island terminal" : site.Cargo ? "Cargo waterfront" : "Coastal town");
        }

        // Four vertices per light. The shader expands them in view space for
        // the main camera and for the existing planar reflection camera.
        public Mesh LampMesh()
        {
            var centres = new Vector3[lamps.Count * 4];
            var corners = new Vector3[centres.Length];
            var colours = new Color32[centres.Length];
            var indices = new int[lamps.Count * 6];
            for (int i = 0; i < lamps.Count; i++)
            {
                var light = lamps[i];
                int k = i * 4, j = i * 6;
                for (int c = 0; c < 4; c++)
                {
                    centres[k + c] = light.at;
                    corners[k + c] = new Vector3((c & 1) == 0 ? -1 : 1, c < 2 ? -1 : 1, light.radius);
                    colours[k + c] = Paint(light.colour);
                }
                indices[j] = k; indices[j+1] = k+1; indices[j+2] = k+2;
                indices[j+3] = k+2; indices[j+4] = k+1; indices[j+5] = k+3;
            }
            var mesh = new Mesh { name = "Shore lights", vertices = centres, colors32 = colours, triangles = indices };
            mesh.SetUVs(0, corners);
            var bounds = mesh.bounds;
            bounds.Expand(150);
            mesh.bounds = bounds;
            return mesh;
        }

        void Tank(float x, float ground, float z, float radius)
        {
            var bottom = new Vector3(x, -4, z);
            var top = new Vector3(x, ground + 27, z);
            Pipe(bottom, top, radius, Ivory, 24);
            Pipe(top - Vector3.up * 5, top - Vector3.up * 3, radius + .45f, Rust, 24);
            Pipe(top, top + Vector3.up * 1.6f, radius + 1, Steel, 24);
            Pipe(top + Vector3.up * 1.6f, top + Vector3.up * 2.1f, radius - 3, 0xd7d5ca, 24);
            Box(x, ground + 30, z, 5, 3, 5, Steel);
            lamps.Add((top + Vector3.forward * radius, 14, 0xffb458));
        }

        void Pier(float x, float z, float width)
        {
            Box(x, 6, z, width, 5, 50, Concrete);
            Box(x, 6, z * .5f - 26, 30, 5, z + 52, Concrete);
            Box(x, 6, z + 25, width, 3, 2, Girder);
            for (float p = 0; p < z - 24; p += 32) Box(x, 1, p, 17, 10, 7, Girder);
            int n = Mathf.CeilToInt(width / 32);
            for (int k = 0; k <= n; k++)
            {
                float u = x + (width - 12) * ((float)k / n - .5f);
                Box(u, 1, z, 8, 10, 43, Girder);
                Box(u, 5, z + 26, 5, 10, 3, Dark);
                if (k % 2 == 0) LightPost(u, 8, z - 20);
            }
        }

        void Stacks(float x, float z, System.Random random)
        {
            for (int col = -1; col <= 1; col++)
                for (int row = -1; row <= 1; row++)
                {
                    int count = random.Next(1, 5);
                    for (int layer = 0; layer < count; layer++)
                        Box(x + 13 * col, 10 + layer * 3, z + row * 6, 12, 2.95f, 5.5f,
                            CargoPaint[random.Next(CargoPaint.Length)]);
                }
        }

        void LightPost(float x, float y, float z)
        {
            Box(x, y + 9, z, 1, 21, 1, Girder);
            Box(x, y + 20, z, 4, 2.6f, 4, Lamp);
            lamps.Add((new Vector3(x, y + 20, z), 22, 0xffa94d));
        }

        void Crane(float x, float z)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                float u = x + i * 15;
                Box(u, 10, z, 9, 4, 43, Girder);
                for (int side = -1; side <= 1; side += 2)
                    Pipe(new Vector3(u, 11, z + side * 17), new Vector3(u, 61, z + side * 5), 3, Orange, 5);
                Pipe(new Vector3(u, 59, z), new Vector3(u, 101, z - 6), 2.5f, Orange, 5);
                var peak = new Vector3(u, 101, z - 6);
                Pipe(peak, new Vector3(u, 62, z - 45), 1, Girder, 4);
                Pipe(peak, new Vector3(u, 66, z + 74), 1, Girder, 4);
                Box(u, 63, z + 17, 5, 6, 135, Orange);
                Box(u, 103, z - 6, 3, 3, 3, Window | 0xff491a);
                lamps.Add((new Vector3(u, 103, z - 6), 14, 0xff4311));
            }
            Box(x, 101, z - 6, 35, 4, 5, Orange);
            Box(x, 61, z + 79, 34, 4, 6, Gold);
            Box(x, 66, z - 36, 30, 12, 22, Ivory);
            Box(x, 58, z + 43, 34, 6, 9, Girder);
            Box(x, 53, z + 48, 9, 5, 6, Window | 0xffe6bd);
            lamps.Add((new Vector3(x, 53, z + 48), 28, 0xffdd98));
            for (int i = -1; i <= 1; i += 2)
                Box(x + i * 8, 43, z + 43, .9f, 26, .9f, Girder);
            Box(x, 30, z + 43, 22, 3, 5, Gold);
        }
    }
}
