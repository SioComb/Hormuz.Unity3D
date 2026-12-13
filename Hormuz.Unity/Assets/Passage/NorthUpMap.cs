using System.Collections.Generic;
using UnityEngine;

namespace Passage
{
    public sealed class NorthUpMap
    {
        public const int Size = 192;
        public const int MetresPerPixel = 600;
        const int RebuildDistance = 2000;
        // Keep at least one extra texel for bilinear filtering at the viewport edges.
        const int Margin = (RebuildDistance + MetresPerPixel - 1) / MetresPerPixel + 1;
        const int Side = Size + 2 * Margin;

        readonly Coast coast;
        readonly List<float> crossings = new List<float>();
        readonly Color32[] pixels = new Color32[Side * Side];
        Vector2 cacheCentre = Vector2.positiveInfinity;
        Vector2 viewCentre;

        public Texture2D Texture { get; } = new Texture2D(Side, Side, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        public Rect Bounds { get; private set; }
        public Rect SourceUV { get; private set; }
        public Vector2 ShipPosition { get; private set; }
        public Vector2 ArrowTip { get; private set; }

        public NorthUpMap(Coast coast) => this.coast = coast;
        public void Dispose() => Object.Destroy(Texture);

        // East/north metres -> right/down GUI units. Only this transform flips north.
        static Vector2 ToGui(Vector2 delta) => new Vector2(delta.x, -delta.y) / MetresPerPixel;
        public Vector2 Plot(Vector2 world) => Bounds.center + ToGui(world - viewCentre);

        public void Update(Pilot ship, Vector2 topLeft)
        {
            Bounds = new Rect(topLeft.x, topLeft.y, Size, Size);
            viewCentre = ship.Position;
            ShipPosition = Plot(ship.Position);
            ArrowTip = ShipPosition + ToGui(ship.Forward).normalized * 8;

            if ((viewCentre - cacheCentre).sqrMagnitude >= RebuildDistance * RebuildDistance)
                Rebuild(Vector2Int.RoundToInt(viewCentre / MetresPerPixel));

            // UVs start at the bottom left. Crop the padded texture around the exact
            // ship position, even on the frame where the cached region changes.
            Vector2 centre = Plot(cacheCentre);
            SourceUV = new Rect((Side * .5f + Bounds.xMin - centre.x) / Side,
                                (Side * .5f + centre.y - Bounds.yMax) / Side,
                                (float)Size / Side, (float)Size / Side);
        }

        void Rebuild(Vector2Int cell)
        {
            // Both the coastline samples and grid stay on the same world lattice.
            cacheCentre = (Vector2)cell * MetresPerPixel;
            for (int y = 0; y < Side; y++)
            {
                int row = cell.y + y - Side / 2;
                float north = (row + .5f) * MetresPerPixel;
                crossings.Clear();
                foreach (var edge in coast.Edges)
                    if (edge.Crosses(north)) crossings.Add(edge.At(north));
                crossings.Sort();
                int i = 0;
                for (int x = 0; x < Side; x++)
                {
                    int column = cell.x + x - Side / 2;
                    float east = (column + .5f) * MetresPerPixel;
                    while (i < crossings.Count && crossings[i] <= east) i++;
                    pixels[y * Side + x] = (i & 1) == 1 ? new Color32(181, 150, 111, 255)
                        : (column % 32 == 0 || row % 32 == 0) ? new Color32(37, 77, 89, 255)
                        : new Color32(19, 54, 69, 255);
                }
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }
    }
}
