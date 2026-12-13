using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    // Fixed cells keep adjacent tiles coincident even after shifting the render origin.
    public sealed class Headlands
    {
        const int N = 80, Cell = 150, Size = Cell * N, Range = 4;
        readonly Coast coast;
        readonly Transform parent;
        readonly Material material;
        readonly Dictionary<Vector2Int, MeshFilter> tiles = new Dictionary<Vector2Int, MeshFilter>();
        readonly Queue<Vector2Int> pending = new Queue<Vector2Int>();
        Vector2Int centre = new Vector2Int(int.MinValue, 0);

        public Headlands(Coast coast, Transform parent, Material material)
        {
            this.coast = coast;
            this.parent = parent;
            this.material = material;
        }

        public void Refresh(Vector2 position)
        {
            var next = Vector2Int.FloorToInt(position / Size);
            if (next != centre) SelectTiles(next);
            // The new outer row starts at least 48 km away, beyond the 45.7 km haze.
            if (pending.Count > 0)
            {
                var key = pending.Dequeue();
                tiles.Add(key, Build((Vector2)key * Size));
            }
        }

        void SelectTiles(Vector2Int next)
        {
            bool jump = tiles.Count == 0 || (next - centre).sqrMagnitude > 2;
            centre = next;
            pending.Clear();
            var remove = new List<Vector2Int>();
            foreach (var pair in tiles)
            {
                var d = pair.Key - next;
                if (Mathf.Abs(d.x) <= Range && Mathf.Abs(d.y) <= Range) continue;
                if (pair.Value)
                {
                    Object.Destroy(pair.Value.sharedMesh);
                    Object.Destroy(pair.Value.gameObject);
                }
                remove.Add(pair.Key);
            }
            foreach (var key in remove) tiles.Remove(key);
            for (int z = -Range; z <= Range; z++)
                for (int x = -Range; x <= Range; x++)
                {
                    var key = next + new Vector2Int(x, z);
                    if (tiles.ContainsKey(key)) continue;
                    if (jump || (Mathf.Abs(x) < Range && Mathf.Abs(z) < Range))
                        tiles.Add(key, Build((Vector2)key * Size));
                    else pending.Enqueue(key);
                }
        }

        MeshFilter Build(Vector2 origin)
        {
            const float fade = 4200;
            var nearby = new List<Coast.Edge>();
            foreach (var edge in coast.Edges)
                if (edge.Max.x >= origin.x - fade && edge.Min.x <= origin.x + Size + fade &&
                    edge.Max.y >= origin.y - fade && edge.Min.y <= origin.y + Size + fade)
                    nearby.Add(edge);
            if (nearby.Count == 0 && !coast.IsLand(origin)) return null;

            // Horizontal scan-line fill from source rings, then distance to local shoreline.
            const int stride = N + 1;
            var vertices = new Vector3[stride * stride];
            var triangles = new List<int>();
            var crossings = new List<float>();
            for (int z = 0; z <= N; z++)
            {
                float north = origin.y + z * Cell;
                coast.Crossings(north, crossings);
                int count = 0;
                for (int x = 0; x <= N; x++)
                {
                    Vector2 p = new Vector2(origin.x + x * Cell, north);
                    while (count < crossings.Count && crossings[count] <= p.x) count++;
                    float sq = fade * fade;
                    foreach (var e in nearby)
                    {
                        float dx = Mathf.Max(e.Min.x - p.x, p.x - e.Max.x);
                        float dz = Mathf.Max(e.Min.y - p.y, p.y - e.Max.y);
                        if (dx * Mathf.Abs(dx) < sq && dz * Mathf.Abs(dz) < sq)
                            sq = Mathf.Min(sq, e.DistanceSquared(p));
                    }
                    float d = Mathf.Sqrt(sq);
                    float h = (count & 1) == 0 ? -Mathf.Min(110, d * 0.55f) : Relief(p, d);
                    vertices[z * stride + x] = new Vector3(x * Cell, h, z * Cell);
                }
            }
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    int i = z * stride + x, j = i + stride;
                    if (vertices[i].y < 0 && vertices[i + 1].y < 0 && vertices[j].y < 0 && vertices[j + 1].y < 0) continue;
                    triangles.Add(i); triangles.Add(j); triangles.Add(i + 1);
                    triangles.Add(j); triangles.Add(j + 1); triangles.Add(i + 1);
                }
            if (triangles.Count == 0) return null;
            Mesh mesh = new Mesh { name = "Limestone", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            return Geometry.Place("Headland", parent, mesh, material, new Vector3(origin.x, 0, origin.y));
        }

        static float Relief(Vector2 p, float inland)
        {
            // Art-directed folded ridges. Elevation and rock are not measured data.
            float u = (p.x + 0.53f * p.y) * 0.00043f + 207, v = (p.y - 0.43f * p.x) * 0.00025f + 500;
            float fold = Mathf.PerlinNoise(u * 0.5f, v) * 1.8f;
            float ridges = 0, weight = 1;
            for (int i = 0; i < 5; i++)
            {
                float ridge = 1 - Mathf.Abs(2 * Mathf.PerlinNoise(u + fold, v) - 1);
                ridges += ridge * ridge * weight;
                weight *= 0.48f; u = u * 2.09f + 3.2f; v = v * 2.01f + 8.4f;
            }
            float mass = Mathf.PerlinNoise(31 + p.x / 8200, 52 + p.y / 6800);
            return (1 - Mathf.Exp(-inland / 1300)) * (140 + 920 * mass + 470 * ridges)
                 + Mathf.Min(inland * 0.25f, 65) * ridges;
        }

        public void Dispose()
        {
            foreach (var tile in tiles.Values)
                if (tile) Object.Destroy(tile.sharedMesh);
        }
    }
}
