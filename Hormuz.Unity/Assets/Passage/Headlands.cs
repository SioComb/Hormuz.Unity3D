using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    public sealed class Headlands
    {
        const int Radius = 10;
        const float Visible = 48000, Replan = 1200;
        readonly Coast coast;
        readonly Transform parent;
        readonly Material material;
        readonly Relief data;
        internal Relief Elevation => data;
        readonly TerrainPatch patch = new();
        readonly Dictionary<Vector2Int, (MeshFilter obj, int step)> tiles = new();
        readonly List<(Vector2Int key, int step, float priority)> pending = new();
        readonly List<Vector2Int> retired = new();
        Vector2 last, lead;
        bool started;
        public int Pending => pending.Count;
        public int Loaded => tiles.Count;

        public Headlands(Coast coast, Transform parent, Material material)
        {
            this.coast = coast;
            this.parent = parent;
            this.material = material;
            data = new Relief(Resources.Load<TextAsset>("Relief"));
        }

        // Use the nearer of the current and predicted positions. Don't unload
        // terrain behind the player when fast travel starts or stops.
        public static int Stride(float metres) => metres < 5000 ? 1 : metres < 15000 ? 2 : metres < 30000 ? 4 : 8;
        public static Vector2 LookAhead(Pilot ship, int rate) =>
            ship.Forward * Mathf.Clamp(ship.Speed * rate * .65f, 0, Relief.Span);

        public void Refresh(Vector2 position, Vector2 forecast)
        {
            float moved = (position - last).sqrMagnitude;
            bool jump = !started || moved > Relief.Span * Relief.Span * 4;
            if (jump || moved >= Replan * Replan || (forecast - lead).sqrMagnitude > Replan * Replan)
            {
                last = position;
                lead = forecast;
                started = true;
                Plan();
            }

            // Fill the initial view after loading or teleporting. Otherwise amortise rebuilds.
            int budget = jump ? pending.Count : 2;
            while (pending.Count > 0 && budget-- > 0)
            {
                var request = pending[^1];
                pending.RemoveAt(pending.Count - 1);
                Build(request.key, request.step);
            }
        }

        static float Distance(Vector2 offset)
        {
            float dx = Mathf.Max(0, Mathf.Abs(offset.x) - Relief.Span / 2);
            float dz = Mathf.Max(0, Mathf.Abs(offset.y) - Relief.Span / 2);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void Plan()
        {
            var centre = Relief.Tile(last);
            retired.Clear();
            foreach (var tile in tiles)
            {
                Vector2 delta = Centre(tile.Key) - last;
                if (Mathf.Min(Distance(delta), Distance(delta - lead)) > Visible + Replan)
                    retired.Add(tile.Key);
            }
            foreach (var key in retired)
            {
                Remove(tiles[key].obj);
                tiles.Remove(key);
            }

            pending.Clear();
            for (int z = -Radius; z <= Radius; z++)
                for (int x = -Radius; x <= Radius; x++)
                {
                    Vector2Int key = centre + new Vector2Int(x, z);
                    Vector2 point = Centre(key), delta = point - last;
                    float near = Mathf.Min(Distance(delta), Distance(delta - lead));
                    if (near > Visible) continue;
                    int step = Stride(near);
                    if (tiles.TryGetValue(key, out var current))
                    {
                        if (step == current.step || (step > current.step && Stride(near - Replan) <= current.step)) continue;
                    }
                    else if (!data.Contains(key) && InCorridor(point)) continue;

                    pending.Add((key, step, near));
                }
            pending.Sort((a, b) => b.priority.CompareTo(a.priority));
        }

        static Vector2 Centre(Vector2Int key) => ((Vector2)key + Vector2.one * .5f) * Relief.Span;

        // The converter includes all cells intersecting the 60 km route buffer.
        // Missing records there are sea. Outside it retain the chart's land mask.
        static bool InCorridor(Vector2 point)
        {
            for (int i = 1; i < Voyage.Guide.Length; i++)
                if (new Coast.Edge(Voyage.Guide[i - 1], Voyage.Guide[i]).DistanceSquared(point) <= 60000f * 60000f)
                    return true;
            return false;
        }

        void Build(Vector2Int key, int step)
        {
            Vector2 origin = (Vector2)key * Relief.Span;
            if (data.Contains(key)) data.Read(key, patch.Heights);
            else patch.FlatCoast(coast, origin);
            if (!tiles.TryGetValue(key, out var current) || !current.obj)
            {
                var mesh = new Mesh { name = "Coastal relief" };
                current.obj = Geometry.Place("Headland", parent, mesh, material, new Vector3(origin.x, 0, origin.y));
            }
            patch.Fill(current.obj.sharedMesh, step);
            tiles[key] = (current.obj, step);
        }

        static void Remove(MeshFilter obj)
        {
            Object.Destroy(obj.sharedMesh);
            Object.Destroy(obj.gameObject);
        }

        public void Dispose()
        {
            foreach (var tile in tiles.Values) Remove(tile.obj);
            tiles.Clear();
        }
    }
}
