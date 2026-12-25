using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PetModATT.Client
{
    // Plain managed data, safe to read on a worker thread. Tools/petexport.py writes this format.
    internal sealed class PetClip
    {
        public string Name;
        public int Frames;
        public float Seconds, Stride;
        public float[] Rotation, Position, Scale;
    }

    // A square picture with every smaller version already made, so distant pets stay smooth.
    internal sealed class PetPicture
    {
        public int Size;
        public byte[] Pixels;

        public static PetPicture Load(string name)
        {
            using var raw = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(PetData.Resource(name)), CompressionMode.Decompress)) zip.CopyTo(raw);
            var bytes = raw.GetBuffer();
            int size = BitConverter.ToInt32(bytes, 0), total = 0;
            // A negative size marks a picture with see-through parts.
            int colors = size < 0 ? 4 : 3;
            size = Math.Abs(size);
            if (raw.Length != 4 + size * size * colors || (size & size - 1) != 0) throw new InvalidDataException("Picture size.");
            for (int s = size; s > 0; s /= 2) total += s * s * 4;
            var pixels = new byte[total];
            for (int i = 0; i < size * size; i++)
            {
                for (int k = 0; k < 3; k++) pixels[i * 4 + k] = bytes[4 + i * colors + k];
                pixels[i * 4 + 3] = colors == 4 ? bytes[4 + i * 4 + 3] : (byte)255;
            }
            int from = 0;
            for (int s = size / 2; s > 0; s /= 2)
            {
                int wide = s * 2, to = from + wide * wide * 4;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                        for (int k = 0; k < 4; k++)
                        {
                            int a = from + (y * 2 * wide + x * 2) * 4 + k, b = a + wide * 4;
                            pixels[to + (y * s + x) * 4 + k] = (byte)((pixels[a] + pixels[a + 4] + pixels[b] + pixels[b + 4] + 2) / 4);
                        }
                from = to;
            }
            return new PetPicture { Size = size, Pixels = pixels };
        }
    }

    internal sealed class PetData
    {
        public string[] Bones;
        public int[] Parents;
        public PetClip[] Clips;
        public int VertexCount;
        public float[] Vertices, Normals, Uv, Weights, BindPoses;
        public int[] BoneIndices, Triangles;

        public static byte[] Resource(string name)
        {
            using var stream = typeof(PetData).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException("Missing embedded file " + name);
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }

        public static PetData Load(string name)
        {
            using var raw = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(Resource(name)), CompressionMode.Decompress)) zip.CopyTo(raw);
            raw.Position = 0;
            using var r = new BinaryReader(raw);
            if (r.ReadInt32() != 0x31544550) throw new InvalidDataException("Unknown pet format.");
            string Text() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));

            int count = r.ReadInt32();
            var data = new PetData { Bones = new string[count], Parents = new int[count] };
            for (int i = 0; i < count; i++)
            {
                data.Bones[i] = Text();
                data.Parents[i] = r.ReadInt16();
                if (data.Parents[i] >= i) throw new InvalidDataException("Bone order.");
            }

            data.Clips = new PetClip[r.ReadInt32()];
            for (int c = 0; c < data.Clips.Length; c++)
            {
                var clip = data.Clips[c] = new PetClip { Name = Text(), Frames = r.ReadInt32(), Seconds = r.ReadSingle(), Stride = r.ReadSingle() };
                int total = clip.Frames * count;
                clip.Rotation = new float[total * 4];
                clip.Position = new float[total * 3];
                clip.Scale = new float[total * 3];
                for (int i = 0; i < total; i++)
                {
                    for (int k = 0; k < 4; k++) clip.Rotation[i * 4 + k] = r.ReadInt16() / 32767f;
                    for (int k = 0; k < 3; k++) clip.Position[i * 3 + k] = r.ReadInt16() / 4096f;
                    for (int k = 0; k < 3; k++) clip.Scale[i * 3 + k] = r.ReadInt16() / 4096f;
                }
            }

            int vertices = data.VertexCount = r.ReadInt32();
            int indices = r.ReadInt32();
            data.Vertices = new float[vertices * 3];
            data.Normals = new float[vertices * 3];
            data.Uv = new float[vertices * 2];
            data.BoneIndices = new int[vertices * 4];
            data.Weights = new float[vertices * 4];
            for (int i = 0; i < vertices; i++)
            {
                for (int k = 0; k < 3; k++) data.Vertices[i * 3 + k] = r.ReadSingle();
                for (int k = 0; k < 3; k++) data.Normals[i * 3 + k] = r.ReadSingle();
                for (int k = 0; k < 2; k++) data.Uv[i * 2 + k] = r.ReadSingle();
                for (int k = 0; k < 4; k++)
                {
                    data.BoneIndices[i * 4 + k] = r.ReadByte();
                    data.Weights[i * 4 + k] = r.ReadSingle();
                }
            }
            data.Triangles = new int[indices];
            for (int i = 0; i < indices; i++) data.Triangles[i] = r.ReadUInt16();
            // Stored by row. Unity keeps matrices by column.
            data.BindPoses = new float[count * 16];
            for (int b = 0; b < count; b++)
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 4; column++)
                        data.BindPoses[b * 16 + column * 4 + row] = r.ReadSingle();
            if (raw.Position != raw.Length) throw new InvalidDataException("Unread pet data.");
            return data;
        }
    }
}
