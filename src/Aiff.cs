using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SampCheck
{
    /// <summary>Reads AIFF and uncompressed AIFF-C, including the loop and root note.</summary>
    static class Aiff
    {
        static int I16(byte[] b, int at) { return (short)(b[at] << 8 | b[at + 1]); }
        static uint U32(byte[] b, int at) { return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]); }

        public static void Read(Wave w, byte[] b)
        {
            string kind = Encoding.ASCII.GetString(b, 8, 4), packing = "NONE";
            if (kind != "AIFF" && kind != "AIFC") throw new InvalidDataException("Not an AIFF file.");
            int channels = 0, bits = 0, dataAt = -1, dataLen = 0, instAt = -1;
            var marks = new Dictionary<int, long>();
            var tags = new List<KeyValuePair<string, string>>();
            long i = 12;
            while (i + 8 <= b.Length)
            {
                string tag = Encoding.ASCII.GetString(b, (int)i, 4);
                long size = U32(b, (int)i + 4);
                int at = (int)i + 8, len = (int)Math.Min(size, b.Length - at);
                if (tag == "COMM" && len >= 18)
                {
                    channels = I16(b, at); bits = I16(b, at + 6);
                    double rate = U32(b, at + 10) * Math.Pow(2, ((b[at + 8] & 0x7F) << 8 | b[at + 9]) - 16383 - 31);
                    w.Rate = rate >= 1 && rate < int.MaxValue ? (int)Math.Round(rate) : 0;
                    if (kind == "AIFC" && len >= 22) packing = Encoding.ASCII.GetString(b, at + 18, 4);
                }
                else if (tag == "SSND" && len >= 8 && dataAt < 0)
                {
                    long skip = 8 + (long)U32(b, at);
                    if (skip < len) { dataAt = at + (int)skip; dataLen = len - (int)skip; }
                }
                else if (tag == "INST" && len >= 20) instAt = at;
                else if (tag == "MARK" && len >= 2)
                    for (int m = at + 2; m + 7 <= at + len; m += 6 + (b[m + 6] + 2) / 2 * 2) marks[I16(b, m)] = U32(b, m + 2);
                else if (tag == "NAME" || tag == "AUTH" || tag == "(c) " || tag == "ANNO")
                {
                    string text = Encoding.UTF8.GetString(b, at, len).Trim('\0', ' ', '\r', '\n');
                    if (text != "") tags.Add(new KeyValuePair<string, string>(tag == "NAME" ? "Title" : tag == "AUTH" ? "Artist" : tag == "ANNO" ? "Comment" : "Copyright", text));
                }
                i += 8 + size + (size & 1);
            }
            if (channels < 1 || w.Rate == 0) throw new InvalidDataException("No usable format chunk.");
            if (dataAt < 0) throw new InvalidDataException("No audio data chunk.");
            bool isFloat = packing == "fl32" || packing == "FL32" || packing == "fl64" || packing == "FL64", little = packing == "sowt";
            if (isFloat) bits = packing.EndsWith("64") ? 64 : 32;
            else if ((packing != "NONE" && packing != "twos" && !little) || bits < 1 || bits > 32)
                throw new InvalidDataException("Unsupported encoding (" + packing.Trim() + ", " + bits + "-bit).");

            int bytes = (bits + 7) / 8, frame = bytes * channels, n = dataLen / frame;
            if (n == 0) throw new InvalidDataException("The file has no samples.");
            if (n > Wave.MaxSamples) throw new InvalidDataException(Wave.TooLong);
            w.Data = new float[n];
            if (channels == 2) w.Right = new float[n];
            var word = new byte[8];
            for (int s = 0; s < n; s++)
            {
                double sum = 0, right = 0;
                for (int c = 0; c < channels; c++)
                {
                    int at = dataAt + s * frame + c * bytes;
                    double value;
                    if (isFloat)
                    {
                        for (int k = 0; k < bytes; k++) word[k] = b[at + bytes - 1 - k];
                        value = bits == 32 ? BitConverter.ToSingle(word, 0) : BitConverter.ToDouble(word, 0);
                    }
                    else
                    {
                        int v = 0;
                        for (int k = 0; k < bytes; k++) v |= b[at + (little ? bytes - 1 - k : k)] << 24 - 8 * k;
                        value = v / 2147483648.0;
                    }
                    if (channels == 2 && c == 1) right = value; else sum += value;
                }
                w.Data[s] = Wave.Clean(channels == 2 ? sum : sum / channels);
                if (channels == 2) w.Right[s] = Wave.Clean(right);
            }
            w.Describe(b.Length, bits + "-bit " + (isFloat ? "float" : "PCM") + " AIFF", channels);

            if (instAt < 0) { w.NoRoot(); w.NoLoop(); }
            else
            {
                w.SetRoot(b[instAt], -(sbyte)b[instAt + 1]);
                long start, end;
                int mode = I16(b, instAt + 8);
                // Markers sit between samples, so the loop ends just before the second one.
                if (mode == 0 || !marks.TryGetValue(I16(b, instAt + 10), out start) || !marks.TryGetValue(I16(b, instAt + 12), out end)) w.NoLoop();
                else w.SetLoop(start, end - 1, 0, mode == 2 ? 1u : 0u, 1);
            }
            w.Info.AddRange(tags);
        }
    }
}
