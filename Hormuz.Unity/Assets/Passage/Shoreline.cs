using UnityEngine;

namespace Passage
{
    // A local chart-space distance field for the sea shader. Red = 1 at the
    // waterline, falling to zero 900 m away. This is not bathymetry.
    public sealed class Shoreline
    {
        public const int Resolution = 1024;
        public const float Size = 20480, Reach = 900;
        const float Rebuild = 2040;
        readonly Coast chart;
        readonly Material stamp = new Material(Resources.Load<Shader>("Shoreline"));
        public RenderTexture Field { get; }
        public Vector2 Centre { get; private set; } = Vector2.positiveInfinity;

        public Shoreline(Coast chart)
        {
            this.chart = chart;
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            Field = new RenderTexture(Resolution, Resolution, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "Distance to coast", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
        }

        public Vector2 UV(Vector2 world) => (world - Centre) / Size + Vector2.one * .5f;

        public void Update(Vector2 ship, Material sea, Material land)
        {
            if (!Field.IsCreated() || (ship - Centre).sqrMagnitude >= Rebuild * Rebuild)
            {
                // Keep sample positions fixed across refreshes, including west of the origin.
                const float texel = Size / Resolution;
                Centre = (Vector2)Vector2Int.RoundToInt(ship / texel) * texel;
                Rasterize();
            }
            Vector2 local = ship - Centre;
            var frame = new Vector4(local.x, local.y, 1 / Size, Reach);
            sea.SetTexture("_Coast", Field);
            sea.SetVector("_CoastFrame", frame);
            land.SetTexture("_Coast", Field);
            land.SetVector("_CoastFrame", frame);
        }

        void Rasterize()
        {
            const float half = Size / 2;
            var extent = Vector2.one * (half + Reach);
            var min = Centre - extent;
            var max = Centre + extent;
            var old = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                RenderTexture.active = Field;
                GL.Clear(false, true, Color.black);
                GL.LoadPixelMatrix(-half, half, -half, half);
                stamp.SetPass(0);
                GL.Begin(GL.QUADS);
                foreach (var edge in chart.Edges)
                {
                    if (edge.Min.x > max.x || edge.Min.y > max.y ||
                        edge.Max.x < min.x || edge.Max.y < min.y) continue;
                    float length = edge.Delta.magnitude;
                    if (length < .01f) continue;
                    var along = edge.Delta * (Reach / length);
                    var across = Vector2.Perpendicular(along);
                    var a = edge.A - Centre - along;
                    var b = edge.B - Centre + along;
                    float span = length / Reach;
                    GL.TexCoord3(-1, -1, span); GL.Vertex(a - across);
                    GL.TexCoord3(-1, 1, span); GL.Vertex(a + across);
                    GL.TexCoord3(span + 1, 1, span); GL.Vertex(b + across);
                    GL.TexCoord3(span + 1, -1, span); GL.Vertex(b - across);
                }
                GL.End();
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = old;
            }
        }

        public void Dispose()
        {
            Field.Release();
            Object.Destroy(Field);
            Object.Destroy(stamp);
        }
    }
}
