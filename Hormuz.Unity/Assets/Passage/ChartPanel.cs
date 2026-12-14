using UnityEngine;

namespace Passage
{
    // One render target for both Game view and the Play Mode screenshot.
    public sealed class ChartPanel
    {
        public const int Width = 436, Height = 272;
        public const float RangeNm = 30, Radius = 110, MetresPerNm = 1852;
        public static readonly Vector2 Centre = new Vector2(131, 140);
        public static float RadiusForNm(float nm) => Radius * nm / RangeNm;
        const float Scale = Radius * NorthUpMap.MetresPerPixel / (RangeNm * MetresPerNm);
        const int FontPixels = 88;
        const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ /°.-:+コース外";
        static readonly Color Aqua = new Color(.42f, .94f, .86f);
        static readonly Color Gold = new Color(1, .76f, .33f);
        static readonly Color Muted = new Color(.64f, .78f, .8f);
        readonly NorthUpMap map;
        readonly Material material;
        readonly Vector4[] lines = new Vector4[16];
        readonly Font font;
        public RenderTexture Image { get; }
        public static float DisplayScale(float width, float height) => Mathf.Min(height / 800f, width / 1140f);
        public static Rect Layout(float width) => new Rect(width - Width - 28, 28, Width, Height);

        public ChartPanel(Coast coast)
        {
            map = new NorthUpMap(coast);
            material = new Material(Resources.Load<Shader>("Chart"));
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, FontPixels);
            Image = new RenderTexture(Width * 2, Height * 2, 0, RenderTextureFormat.ARGB32)
            {
                name = "North up chart", filterMode = FilterMode.Bilinear
            };
        }

        public void Dispose()
        {
            map.Dispose();
            Image.Release();
            Object.Destroy(Image);
            Object.Destroy(font);
            Object.Destroy(material);
        }

        public Vector2 Offset(Vector2 world) => (map.Plot(world) - map.ShipPosition) * Scale;
        Vector4 Segment(Vector2 from, Vector2 to)
        {
            var a = Offset(from);
            var b = Offset(to);
            return new Vector4(a.x, a.y, b.x, b.y);
        }

        public void Render(PassageRun run)
        {
            var ship = run.Ship;
            var guide = run.Guide;
            map.Update(ship, Vector2.zero);
            var crop = map.SourceUV;
            // Shader reimport clears non-serialized uniforms on an existing material.
            // Bind the full layout with the crop, or the background pass gets zero dimensions.
            material.SetVector("_Frame", new Vector4(Width, Height, 0, 0));
            material.SetVector("_Scope", new Vector4(Centre.x, Centre.y, Radius, 1 / (Scale * NorthUpMap.Size)));
            material.SetVector("_Crop", new Vector4(crop.x, crop.y, crop.width, crop.height));
            Vector2 forward = (map.ArrowTip - map.ShipPosition).normalized;
            material.SetVector("_Arrow", new Vector4(forward.x, forward.y, 0, 0));
            for (int i = 1; i < Voyage.Guide.Length; i++)
                lines[i - 1] = Segment(Voyage.Guide[i - 1], Voyage.Guide[i]);
            material.SetVectorArray("_Lines", lines);
            material.SetInt("_Count", Voyage.Guide.Length - 1);
            material.SetVector("_Finish", Segment(PassageRun.South, PassageRun.North));
            material.SetFloat("_Lost", guide.OffCourse ? 1 : 0);
            material.SetVector("_Return", Segment(ship.Position, guide.Target));
            var saved = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                Graphics.Blit(map.Texture, Image, material, 0);
                RenderTexture.active = Image;
                GL.LoadPixelMatrix(0, Width, Height, 0);
                UseInk(true);
                GL.Begin(GL.QUADS);
                DrawLabels(ship, guide);
                GL.End();
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = saved;
            }
        }

        void DrawLabels(Pilot ship, Guidance guide)
        {
            Text("N", Centre.x, 19, 15, Aqua, true);
            for (int i = 1; i <= 2; i++)
                Text($"{i * 10} NM", Centre.x, Centre.y + RadiusForNm(i * 10) - 3, 10, Color.white, true);
            Text("30 NM", Centre.x, 264, 10, Muted, true);
            Text("NORTH UP", 277, 35, 14, Aqua);
            Text($"{guide.Leg:00} / {Voyage.Guide.Length - 1:00}", 369, 35, 13, Muted);
            var delta = guide.Target - ship.Position;
            string label = guide.OffCourse ? "コース外" : "NEXT";
            Text(label, 264, 78, 15, guide.OffCourse ? Gold : Muted);
            if (guide.OffCourse) Text("RETURN", 348, 78, 13, Gold);
            Text($"{Mathf.RoundToInt(Voyage.Bearing(delta)) % 360:000}°", 262, 125, 44,
                guide.OffCourse ? Gold : Color.white);
            Text(guide.OffCourse ? "REJOIN" : "DISTANCE", 264, 164, 13, Muted);
            Text(System.FormattableString.Invariant($"{delta.magnitude / MetresPerNm:0.0} NM"), 263, 193, 25, Color.white);
            Text("HEADING", 264, 239, 13, Muted);
            Text($"{Mathf.RoundToInt(ship.Heading) % 360:000}°", 349, 241, 23, Gold);
        }

        internal void UseInk(bool glyphs)
        {
            if (glyphs) font.RequestCharactersInTexture(Alphabet, FontPixels);
            material.SetTexture("_Glyphs", glyphs ? font.material.mainTexture : Texture2D.whiteTexture);
            material.SetPass(1);
        }

        internal void Text(string label, float x, float baseline, float size, Color color, bool centred = false)
        {
            float scale = size / FontPixels;
            if (centred)
                foreach (char c in label)
                    if (font.GetCharacterInfo(c, out var info, FontPixels)) x -= info.advance * scale / 2;
            GL.Color(color);
            foreach (char c in label)
            {
                if (!font.GetCharacterInfo(c, out var glyph, FontPixels)) continue;
                float left = x + glyph.minX * scale, right = x + glyph.maxX * scale;
                float top = baseline - glyph.maxY * scale, bottom = baseline - glyph.minY * scale;
                GL.TexCoord(glyph.uvBottomLeft); GL.Vertex3(left, bottom, 0);
                GL.TexCoord(glyph.uvTopLeft); GL.Vertex3(left, top, 0);
                GL.TexCoord(glyph.uvTopRight); GL.Vertex3(right, top, 0);
                GL.TexCoord(glyph.uvBottomRight); GL.Vertex3(right, bottom, 0);
                x += glyph.advance * scale;
            }
        }
    }
}
