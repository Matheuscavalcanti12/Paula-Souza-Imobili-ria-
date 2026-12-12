using System.Buffers.Binary;

namespace PaulaSouza.Services;

// Checagem estrutural preliminar: não substitui decodificação segura e antivírus.
public static class ImageInspection
{
    private const long MaxPixels = 24_000_000;
    private static bool DimensionsOk(uint width, uint height) => width > 0 && height > 0 && width <= 10000 && height <= 10000 && (long)width * height <= MaxPixels;

    public static long PixelCount(byte[] bytes)
    {
        var b = bytes.AsSpan();
        if (b.Length >= 24 && b[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && b.Slice(12, 4).SequenceEqual("IHDR"u8))
            return (long)BinaryPrimitives.ReadUInt32BigEndian(b.Slice(16, 4)) * BinaryPrimitives.ReadUInt32BigEndian(b.Slice(20, 4));

        if (b.Length < 8 || b[0] != 0xff || b[1] != 0xd8) return 0;
        var offset = 2;
        while (offset < b.Length - 2)
        {
            if (b[offset++] != 0xff) return 0;
            while (offset < b.Length && b[offset] == 0xff) offset++;
            if (offset >= b.Length) return 0;
            var marker = b[offset++];
            if (marker == 0xda || marker == 0xd9) return 0;
            if (marker == 0x01 || marker is >= 0xd0 and <= 0xd7) continue;
            if (offset + 2 > b.Length) return 0;
            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset, 2));
            if (segmentLength < 2 || offset + segmentLength > b.Length) return 0;
            if (marker is >= 0xc0 and <= 0xcf && marker is not (0xc4 or 0xc8 or 0xcc) && segmentLength >= 8)
            {
                var height = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset + 3, 2));
                var width = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset + 5, 2));
                return (long)width * height;
            }
            offset += segmentLength;
        }
        return 0;
    }

    public static string? AllowedExtension(byte[] bytes)
    {
        var b = bytes.AsSpan();
        if (b.Length >= 33 && b[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            if (BinaryPrimitives.ReadUInt32BigEndian(b.Slice(8, 4)) != 13 || !b.Slice(12, 4).SequenceEqual("IHDR"u8)) return null;
            if (!DimensionsOk(BinaryPrimitives.ReadUInt32BigEndian(b.Slice(16, 4)), BinaryPrimitives.ReadUInt32BigEndian(b.Slice(20, 4)))) return null;
            var pos = 8; var hasData = false;
            while (pos <= b.Length - 12)
            {
                var length = BinaryPrimitives.ReadUInt32BigEndian(b.Slice(pos, 4));
                if (length > (uint)(b.Length - pos - 12)) return null;
                var type = b.Slice(pos + 4, 4);
                if (type.SequenceEqual("IDAT"u8)) hasData = true;
                var end = pos + 12 + (int)length;
                if (type.SequenceEqual("IEND"u8)) return hasData && length == 0 && end == b.Length ? ".png" : null;
                pos = end;
            }
            return null;
        }

        if (b.Length < 8 || b[0] != 0xff || b[1] != 0xd8 || b[^2] != 0xff || b[^1] != 0xd9) return null;
        var offset = 2; var dimensionsFound = false;
        while (offset < b.Length - 2)
        {
            if (b[offset++] != 0xff) return null;
            while (offset < b.Length && b[offset] == 0xff) offset++;
            if (offset >= b.Length) return null;
            var marker = b[offset++];
            if (marker == 0xda) return dimensionsFound && offset + 2 <= b.Length - 2 ? ".jpg" : null;
            if (marker == 0xd9) return null;
            if (marker == 0x01 || marker is >= 0xd0 and <= 0xd7) continue;
            if (offset + 2 > b.Length) return null;
            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset, 2));
            if (segmentLength < 2 || offset + segmentLength > b.Length) return null;
            if (marker is >= 0xc0 and <= 0xcf && marker is not (0xc4 or 0xc8 or 0xcc))
            {
                if (segmentLength < 8) return null;
                var height = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset + 3, 2));
                var width = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(offset + 5, 2));
                if (!DimensionsOk(width, height)) return null;
                dimensionsFound = true;
            }
            offset += segmentLength;
        }
        return null;
    }
}
