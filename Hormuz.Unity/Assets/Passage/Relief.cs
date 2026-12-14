using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Passage
{
    // Fixed world lattice. Every adjacent pair shares its last/first row or column.
    public sealed class Relief
    {
        public const int Cell = 30, Cells = 192, Side = Cells + 1, Span = Cell * Cells;
        readonly Dictionary<Vector2Int, (int offset, int length)> directory = new();
        readonly byte[] archive;
        readonly byte[] buffer = new byte[Side * Side * 2];

        public Relief(TextAsset data)
        {
            archive = data.bytes;
            using var reader = new BinaryReader(new MemoryStream(archive));
            if (reader.ReadUInt32() != 0x314d4544 || reader.ReadInt32() != Cell || reader.ReadInt32() != Cells)
                throw new InvalidDataException("Expected DEM1 relief on the chart lattice.");
            int count = reader.ReadInt32();
            for (int i = 0; i < count; ++i)
            {
                var key = new Vector2Int(reader.ReadInt32(), reader.ReadInt32());
                int length = reader.ReadInt32();
                directory.Add(key, ((int)reader.BaseStream.Position, length));
                reader.BaseStream.Position += length;
            }
        }

        public static Vector2Int Tile(Vector2 world) => Vector2Int.FloorToInt(world / Span);
        public bool Contains(Vector2Int key) => directory.ContainsKey(key);

        // Read a single land tile. The shared scratch buffer stays on the main thread.
        public void Read(Vector2Int key, short[] heights)
        {
            var entry = directory[key];
            using var stream = new MemoryStream(archive, entry.offset, entry.length, false);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            for (int i = 0; i < buffer.Length;)
            {
                int n = gzip.Read(buffer, i, buffer.Length - i);
                if (n == 0) throw new InvalidDataException($"Truncated terrain tile {key}");
                i += n;
            }
            for (int row = 0; row < Side * Side; row += Side)
            {
                int height = 0;
                for (int i = row; i < row + Side; ++i)
                {
                    height += (short)(buffer[i * 2] | buffer[i * 2 + 1] << 8);
                    heights[i] = (short)height;
                }
            }
        }
    }
}
