using System.Buffers.Binary;
using System.Text;

namespace Services.FileUpload
{
    // Reads the length of an MP4 video from its "moov/mvhd" box, without decoding the video.
    public static class VideoInspector
    {
        // An MP4 file starts with a box of type "ftyp" right after the first 4 bytes.
        public static bool IsMp4(byte[] bytes)
        {
            return bytes.Length > 12 && bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p';
        }

        // null when the file has no readable duration.
        public static double? GetMp4DurationSeconds(byte[] bytes)
        {
            var moov = FindBox(bytes, 0, bytes.Length, "moov");
            if (moov == null) return null;

            var mvhd = FindBox(bytes, moov.Value.ContentStart, moov.Value.End, "mvhd");
            if (mvhd == null) return null;

            var position = mvhd.Value.ContentStart;
            var end = mvhd.Value.End;
            if (position + 4 > end) return null;

            var version = bytes[position];
            position += 4; // version + flags

            ulong timescale;
            ulong duration;
            if (version == 1)
            {
                if (position + 28 > end) return null;
                position += 16; // creation and modification times
                timescale = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position, 4));
                duration = BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(position + 4, 8));
            }
            else
            {
                if (position + 16 > end) return null;
                position += 8;
                timescale = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position, 4));
                duration = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position + 4, 4));
            }

            if (timescale == 0) return null;
            return (double)duration / timescale;
        }

        private static (int ContentStart, int End)? FindBox(byte[] bytes, int start, int end, string type)
        {
            var position = start;
            while (position + 8 <= end)
            {
                long size = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position, 4));
                var boxType = Encoding.ASCII.GetString(bytes, position + 4, 4);
                var headerSize = 8;

                if (size == 1)
                {
                    if (position + 16 > end) return null;
                    size = (long)BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(position + 8, 8));
                    headerSize = 16;
                }
                else if (size == 0)
                {
                    size = end - position; // the box runs to the end
                }

                if (size < headerSize || position + size > end) return null;

                if (boxType == type)
                    return (position + headerSize, (int)(position + size));

                position += (int)size;
            }

            return null;
        }
    }
}
