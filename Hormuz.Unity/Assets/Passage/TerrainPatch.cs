using System.Collections.Generic;
using UnityEngine;
using static Passage.Relief;

namespace Passage
{
    // Reuse geometry staging buffers for all tiles and detail levels.
    public sealed class TerrainPatch
    {
        public readonly short[] Heights = new short[Side * Side];
        readonly List<Vector3> vertices = new(Side * Side);
        readonly List<int> indices = new(Cells * Cells * 6);
        readonly List<float> crossings = new();
        readonly int[] lookup = new int[Side * Side];

        public void FlatCoast(Coast coast, Vector2 origin)
        {
            for (int z = 0; z <= Cells; z++)
            {
                coast.Crossings(origin.y + z * Cell, crossings);
                int j = 0;
                for (int x = 0; x <= Cells; x++)
                {
                    while (j < crossings.Count && crossings[j] <= origin.x + x * Cell) j++;
                    Heights[z * Side + x] = (short)(j & 1);
                }
            }
        }

        int Vertex(int x, int z)
        {
            int i = x + z * Side;
            if (lookup[i] == 0)
            {
                float h = Heights[i];
                vertices.Add(new Vector3(x * Cell, h == 0 ? -6 : h, z * Cell));
                lookup[i] = vertices.Count;
            }
            return lookup[i] - 1;
        }

        void Triangle(int a, int b, int c)
        {
            if (vertices[a].y < 0 && vertices[b].y < 0 && vertices[c].y < 0) return;
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        // Always use 30 m samples along the four borders, even at 240 m LOD.
        // Triangulating the perimeter around the centre also handles corner cells.
        void Edge(int centre, int x, int z, int dx, int dz, int step, bool border)
        {
            int stride = border ? 1 : step;
            int prev = Vertex(x, z);
            for (int i = stride; i <= step; i += stride)
            {
                int next = Vertex(x + dx * i, z + dz * i);
                Triangle(centre, prev, next);
                prev = next;
            }
        }

        public void Fill(Mesh mesh, int step)
        {
            System.Array.Clear(lookup, 0, lookup.Length);
            vertices.Clear();
            indices.Clear();
            for (int z = 0; z < Cells; z += step)
                for (int x = 0; x < Cells; x += step)
                {
                    int r = x + step, t = z + step;
                    if (step > 1 && (x == 0 || z == 0 || r == Cells || t == Cells))
                    {
                        int centre = Vertex(x + step / 2, z + step / 2);
                        Edge(centre, x, z, 0, 1, step, x == 0);
                        Edge(centre, x, t, 1, 0, step, t == Cells);
                        Edge(centre, r, t, 0, -1, step, r == Cells);
                        Edge(centre, r, z, -1, 0, step, z == 0);
                    }
                    else
                    {
                        int a = Vertex(x, z), b = Vertex(x, t), c = Vertex(r, z), d = Vertex(r, t);
                        Triangle(a, b, c);
                        Triangle(b, d, c);
                    }
                }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
        }
    }
}
