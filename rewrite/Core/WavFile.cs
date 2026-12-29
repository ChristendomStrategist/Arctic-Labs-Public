using System;
using System.IO;

namespace HearthstoneAccess.Core
{
    // The samples of a WAV file (the mod's sound cues): PCM of 8, 16, 24 or 32 bits, or 32-bit floating point
    public sealed class WavFile
    {
        public int Channels { get; private set; }
        public int SampleRate { get; private set; }
        public float[] Samples { get; private set; }

        private const int Pcm = 1;
        private const int Float = 3;

        public static WavFile Load(string path) => Parse(File.ReadAllBytes(path));

        public static WavFile Parse(byte[] bytes)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (Id(reader) != "RIFF")
                {
                    throw new FormatException("Not a valid WAV file.");
                }
                reader.ReadUInt32(); // the file's size
                if (Id(reader) != "WAVE")
                {
                    throw new FormatException("Not a valid WAV file.");
                }
                var wav = new WavFile();
                int format = 0, bits = 0;
                int start = -1, length = 0;
                while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length && (format == 0 || start < 0))
                {
                    var id = Id(reader);
                    long size = reader.ReadUInt32();
                    var end = reader.BaseStream.Position + size;
                    if (end > reader.BaseStream.Length)
                    {
                        throw new FormatException("Truncated WAV chunk.");
                    }
                    if (id == "fmt ")
                    {
                        if (size < 16)
                        {
                            throw new FormatException("Incomplete WAV format.");
                        }
                        format = reader.ReadUInt16();
                        if (format != Pcm && format != Float)
                        {
                            throw new NotSupportedException("Only PCM and floating point WAV files can be played.");
                        }
                        wav.Channels = reader.ReadUInt16();
                        wav.SampleRate = (int)reader.ReadUInt32();
                        reader.BaseStream.Position += 6; // bytes a second, and bytes a sample
                        bits = reader.ReadUInt16();
                    }
                    else if (id == "data")
                    {
                        start = (int)reader.BaseStream.Position;
                        length = (int)size;
                    }
                    // RIFF stores chunks on even boundaries. The pad byte isn't in the chunk size.
                    reader.BaseStream.Position = end + (size & 1);
                }
                if (format == 0 || start < 0 || length == 0 || wav.Channels < 1 || wav.SampleRate < 1)
                {
                    throw new FormatException("The WAV file has no sound in it.");
                }
                if ((bits != 8 && bits != 16 && bits != 24 && bits != 32) || (format == Float && bits != 32))
                {
                    throw new NotSupportedException($"{bits}-bit WAV files can't be played.");
                }
                int sizeOfSample = bits / 8;
                if (length % (wav.Channels * sizeOfSample) != 0)
                {
                    throw new FormatException("Incomplete WAV frame.");
                }
                wav.Samples = ToFloats(bytes, start, length, format, sizeOfSample);
                return wav;
            }
        }

        private static string Id(BinaryReader reader) => System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));

        private static float[] ToFloats(byte[] data, int start, int length, int format, int size)
        {
            var samples = new float[length / size];
            for (int i = 0; i < samples.Length; i++)
            {
                int at = start + i * size;
                switch (size)
                {
                    case 1: // unsigned
                        samples[i] = (data[at] - 128) / 128f;
                        break;
                    case 2:
                        samples[i] = (short)(data[at] | data[at + 1] << 8) / 32768f;
                        break;
                    case 3:
                        samples[i] = (data[at] | (data[at + 1] << 8) | ((sbyte)data[at + 2] << 16)) / 8388608f;
                        break;
                    default:
                        samples[i] = format == Float ? BitConverter.ToSingle(data, at) : BitConverter.ToInt32(data, at) / 2147483648f;
                        break;
                }
            }
            return samples;
        }
    }
}
