using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SampCheck
{
    /// <summary>A wav file: mono samples for playback, plus everything its chunks tell us.</summary>
    public class Wave
    {
        public string Path;
        public float[] Data;            // mixed to mono, -1 to 1
        public int Rate;
        public int LoopStart = -1, LoopEnd = -1;   // LoopEnd is inclusive, as in the file
        public double Root = 60;        // MIDI note, with fraction
        public List<KeyValuePair<string, string>> Info = new List<KeyValuePair<string, string>>();

        public bool HasLoop { get { return LoopStart >= 0; } }
        public int LoopLength { get { return LoopEnd - LoopStart + 1; } }

        void Add(string name, string value) { Info.Add(new KeyValuePair<string, string>(name, value)); }

        static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        public static string NoteName(int note)
        {
            return Names[((note % 12) + 12) % 12] + (int)(Math.Floor(note / 12.0) - 1);
        }

        public static Wave Load(string path)
        {
            if (new FileInfo(path).Length > 200L * 1024 * 1024) throw new InvalidDataException("File is over 200 MB.");
            byte[] b = File.ReadAllBytes(path);
            if (b.Length < 12 || Tag(b, 0) != "RIFF" || Tag(b, 8) != "WAVE") throw new InvalidDataException("Not a RIFF/WAVE file.");

            var w = new Wave { Path = path };
            int format = 0, channels = 0, bits = 0, align = 0, dataAt = -1, dataLen = 0, smplAt = -1, smplLen = 0;
            var chunks = new List<string>();
            var tags = new List<KeyValuePair<string, string>>();
            long i = 12;
            while (i + 8 <= b.Length)
            {
                string tag = Tag(b, (int)i);
                long size = BitConverter.ToUInt32(b, (int)i + 4);
                int at = (int)i + 8, len = (int)Math.Min(size, b.Length - at);
                chunks.Add(tag.Trim() + " " + size);
                if (tag == "fmt " && len >= 16)
                {
                    format = BitConverter.ToUInt16(b, at);
                    channels = BitConverter.ToUInt16(b, at + 2);
                    w.Rate = (int)Math.Min(int.MaxValue, BitConverter.ToUInt32(b, at + 4));
                    align = BitConverter.ToUInt16(b, at + 12);
                    bits = BitConverter.ToUInt16(b, at + 14);
                    if (format == 0xFFFE && len >= 26) format = BitConverter.ToUInt16(b, at + 24);
                }
                else if (tag == "data" && dataAt < 0) { dataAt = at; dataLen = len; }
                else if (tag == "smpl" && len >= 36) { smplAt = at; smplLen = len; }
                else if (tag == "LIST" && len >= 4 && Tag(b, at) == "INFO") ReadInfo(b, at + 4, at + len, tags);
                i += 8 + size + (size & 1);
            }
            if (channels == 0 || w.Rate == 0) throw new InvalidDataException("No usable format chunk.");
            if (dataAt < 0) throw new InvalidDataException("No audio data chunk.");
            int bytes = bits / 8;
            bool isFloat = format == 3 && (bits == 32 || bits == 64);
            if (!isFloat && !(format == 1 && bits % 8 == 0 && bits >= 8 && bits <= 32))
                throw new InvalidDataException("Unsupported encoding (format " + format + ", " + bits + "-bit). Only PCM and float are supported.");
            if (align < bytes * channels) align = bytes * channels;

            int n = dataLen / align;
            if (n == 0) throw new InvalidDataException("The file has no samples.");
            w.Data = new float[n];
            for (int s = 0; s < n; s++)
            {
                double sum = 0;
                for (int c = 0; c < channels; c++) sum += Read(b, dataAt + s * align + c * bytes, bits, isFloat);
                sum /= channels;
                w.Data[s] = double.IsNaN(sum) || double.IsInfinity(sum) ? 0f : (float)sum;
            }

            w.Add("File size", b.Length.ToString("N0") + " bytes");
            w.Add("Audio data", dataLen.ToString("N0") + " bytes");
            w.Add("Format", bits + "-bit " + (isFloat ? "float" : "PCM"));
            w.Add("Channels", channels == 1 ? "mono" : channels + " (played as mono)");
            w.Add("Sample rate", w.Rate.ToString("N0") + " Hz");
            w.Add("Samples", n.ToString("N0"));
            double sec = (double)n / w.Rate;
            w.Add("Length", sec < 1 ? (sec * 1000).ToString("0.0") + " ms" : sec.ToString("0.00") + " s");

            if (smplAt >= 0) w.ReadSmpl(b, smplAt, smplLen, n);
            else { w.Add("Root note", "not stored, using C4"); w.Add("Loop", "none"); }
            w.Info.AddRange(tags);
            w.Add("Chunks", string.Join(", ", chunks.ToArray()));
            return w;
        }

        void ReadSmpl(byte[] b, int at, int len, int n)
        {
            uint unity = BitConverter.ToUInt32(b, at + 12), fraction = BitConverter.ToUInt32(b, at + 16), loops = BitConverter.ToUInt32(b, at + 28);
            if (unity <= 127)
            {
                Root = unity + fraction / 4294967296.0;
                Add("Root note", NoteName((int)unity) + " (MIDI " + unity + ")" + (fraction == 0 ? "" : " +" + (fraction / 42949672.96).ToString("0.0") + " cents"));
            }
            else Add("Root note", "invalid, using C4");

            if (loops == 0 || len < 60) { Add("Loop", "none"); return; }
            uint type = BitConverter.ToUInt32(b, at + 40), start = BitConverter.ToUInt32(b, at + 44), end = BitConverter.ToUInt32(b, at + 48), count = BitConverter.ToUInt32(b, at + 56);
            if (start > end || start >= n) { Add("Loop", "invalid (" + start + " to " + end + ")"); return; }
            LoopStart = (int)start;
            LoopEnd = (int)Math.Min(end, (uint)(n - 1));
            Add("Loop", LoopStart.ToString("N0") + " to " + LoopEnd.ToString("N0") + (count == 0 ? ", forever" : ", " + count + " times (played forever)"));
            if (type != 0) Add("Loop type", (type == 1 ? "ping-pong" : type == 2 ? "backward" : "type " + type) + " (played forward)");
            if (loops > 1) Add("Loops stored", loops + " (using the first)");
            Add("Loop length", LoopLength.ToString("N0") + " samples");
            double hz = (double)Rate / LoopLength;
            if (hz >= 16)
            {
                double midi = 69 + 12 * Math.Log(hz / 440, 2);
                int near = (int)Math.Round(midi);
                Add("Loop pitch", hz.ToString("0.000") + " Hz");
                Add("Nearest note", NoteName(near) + " " + ((midi - near) * 100).ToString("+0.0;-0.0;0.0") + " cents");
            }
        }

        static void ReadInfo(byte[] b, int at, int end, List<KeyValuePair<string, string>> tags)
        {
            while (at + 8 <= end)
            {
                string tag = Tag(b, at);
                long size = BitConverter.ToUInt32(b, at + 4);
                int len = (int)Math.Min(size, end - at - 8);
                string text = Encoding.UTF8.GetString(b, at + 8, len).Trim('\0', ' ', '\r', '\n');
                string name = tag == "INAM" ? "Title" : tag == "IART" ? "Artist" : tag == "ICRD" ? "Date" : tag == "ICMT" ? "Comment"
                    : tag == "ICOP" ? "Copyright" : tag == "ISFT" ? "Software" : tag == "IGNR" ? "Genre" : tag;
                if (text.Length > 0) tags.Add(new KeyValuePair<string, string>(name, text));
                long next = at + 8 + size + (size & 1);
                if (next > end) break;
                at = (int)next;
            }
        }

        static string Tag(byte[] b, int at) { return Encoding.ASCII.GetString(b, at, 4); }

        static double Read(byte[] b, int at, int bits, bool isFloat)
        {
            if (isFloat) return bits == 32 ? BitConverter.ToSingle(b, at) : BitConverter.ToDouble(b, at);
            switch (bits)
            {
                case 8: return (b[at] - 128) / 128.0;
                case 16: return BitConverter.ToInt16(b, at) / 32768.0;
                case 24: return ((b[at] << 8 | b[at + 1] << 16 | b[at + 2] << 24) >> 8) / 8388608.0;
                default: return BitConverter.ToInt32(b, at) / 2147483648.0;
            }
        }
    }
}
