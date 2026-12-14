using UnityEngine;

namespace Passage
{
    // Scenic sites selected on the game coastline. Local +Z faces the water.
    public sealed class Waterfront
    {
        public readonly struct Site
        {
            public readonly Vector2 Position;
            public readonly float Bearing;
            public readonly bool Terminal;
            public readonly bool Cargo;

            public Site(double lon, double lat, float bearing, bool terminal = false, bool cargo = false)
            {
                Position = Coast.Project(lon, lat);
                Bearing = bearing;
                Terminal = terminal;
                Cargo = cargo;
            }

            public Vector2 Point(float x, float z)
            {
                Vector2 sea = Pilot.Direction(Bearing);
                return Position + z * sea - x * Vector2.Perpendicular(sea);
            }
        }

        public static readonly Site[] Sites = {
            new Site(50.32023, 29.26497, 29.4f, terminal: true),
            new Site(50.33156, 29.2327, 84.5f, cargo: true),
            new Site(51.63429, 27.83995, -165.7f),
            new Site(53.93926, 26.49956, -153.2f, cargo: true),
            new Site(54.50929, 26.25534, -156.6f),
            new Site(55.86126, 26.61703, -150.7f, cargo: true),
            new Site(56.49041, 26.35529, -19.9f)
        };

        readonly MeshFilter[] districts = new MeshFilter[Sites.Length];
        readonly Material walls = new Material(Resources.Load<Shader>("Waterfront"));
        readonly Material glow = new Material(Resources.Load<Shader>("HarbourLights"));
        readonly MeshFilter[] lamps = new MeshFilter[Sites.Length];
        readonly Material terrain;
        readonly Vector4[] streets = new Vector4[8]; // Matches Solid.shader
        int visibleSites = -1;

        public Waterfront(Transform land, Relief data, Material terrain)
        {
            // Use the same lattice as the 30 m terrain. Only keep decoded heights
            // during construction. Extend each foundation down into the hillside.
            var cache = new System.Collections.Generic.Dictionary<Vector2Int, short[]>();
            float Sample(Vector2 p)
            {
                var key = Relief.Tile(p);
                if (!data.Contains(key)) return 0;
                if (!cache.TryGetValue(key, out var heights))
                {
                    heights = new short[Relief.Side * Relief.Side];
                    data.Read(key, heights);
                    cache.Add(key, heights);
                }
                var cell = Vector2Int.RoundToInt((p - (Vector2)key * Relief.Span) / Relief.Cell);
                return heights[cell.y * Relief.Side + cell.x];
            }
            this.terrain = terrain;
            for (int i = 0; i < Sites.Length; i++)
            {
                var site = Sites[i];
                var builder = new Geometry();
                var mesh = builder.District(site, Sample, 173 + i);
                var origin = new Vector3(site.Position.x, 0, site.Position.y);
                var part = Geometry.Place($"Waterfront {i + 1:00}", land, mesh, walls, origin);
                part.transform.localRotation = Quaternion.Euler(0, site.Bearing, 0);
                districts[i] = part;
                lamps[i] = Geometry.Place("Shore lights", part.transform, builder.LampMesh(), glow, Vector3.zero);
            }
        }

        public void Refresh(Vector2 position, Vector3 sun)
        {
            walls.SetVector("_Sun", sun);
            glow.SetVector("_Sun", sun);
            int mask = 0;
            for (int i = 0; i < Sites.Length; i++)
            {
                bool visible = (position - Sites[i].Position).sqrMagnitude < 34000f * 34000f;
                if (visible) mask |= 1 << i;
                var district = districts[i].gameObject;
                if (visible != district.activeSelf) district.SetActive(visible);
                var lights = lamps[i].gameObject;
                if (lights.activeSelf != (sun.y < .06f)) lights.SetActive(sun.y < .06f);
            }
            // Avoid a per-pixel search through distant districts on open-water legs.
            if (mask == visibleSites) return;
            visibleSites = mask;
            int count = 0;
            for (int i = 0; i < Sites.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var site = Sites[i];
                var axis = Pilot.Direction(site.Bearing);
                streets[count++] = new Vector4(site.Position.x, site.Position.y, axis.x, axis.y);
            }
            terrain.SetVectorArray("_Streets", streets);
            terrain.SetInt("_DistrictCount", count);
        }

        public void Dispose()
        {
            foreach (var district in districts) Object.Destroy(district.sharedMesh);
            foreach (var lamp in lamps) Object.Destroy(lamp.sharedMesh);
            Object.Destroy(walls);
            Object.Destroy(glow);
        }
    }
}
