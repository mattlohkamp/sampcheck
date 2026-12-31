using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SampCheck
{
    /// <summary>A sound file: its samples for playback, plus everything the file tells us about itself.</summary>
    public class Wave
    {
        public string Path;
        public float[] Data;            // -1 to 1. The left side of a stereo file. More than two channels are mixed to mono.
        public float[] Right;           // null unless the file is stereo
        public int Rate;
        public int LoopStart = -1, LoopEnd = -1;   // LoopEnd is inclusive, as in the file
        public LoopWay Way = LoopWay.Forward;      // what the file says its loop does
        public uint LoopCount;          // how many times the file says to play it, or 0 for forever
        public double Root = 60;        // MIDI note, with fraction
        public Bank Bank;               // what to play for each key instead, or null. The wave is then only what is shown.
        /// <summary>What a console made of it, to show below the details. A note without a key is a remark.</summary>
        public List<KeyValuePair<string, string>> Notes = new List<KeyValuePair<string, string>>();
        public bool LoopFails;          // the loop is shown, but what plays the sound can't do it
        string savedRoot = "not stored, using C4";
        double saved = -1, detected = -1;       // MIDI notes, or -1
        public List<KeyValuePair<string, string>> Info = new List<KeyValuePair<string, string>>();

        public bool HasLoop { get { return LoopStart >= 0; } }
        public int LoopLength { get { return LoopEnd - LoopStart + 1; } }

        public const int MaxSamples = 100000000;    // 400 MB in memory for each side, or over half an hour
        public const string TooLong = "The file is too long: over 100 million samples.";

        public static readonly string[] Types = { ".wav", ".aif", ".aiff", ".aifc", ".flac", ".ogg", ".oga", ".mp3", ".m4a", ".aac", ".wma" };
        public static bool IsSound(string path) { return Array.IndexOf(Types, System.IO.Path.GetExtension(path).ToLowerInvariant()) >= 0; }

        /// <summary>The part to repeat: where it starts, and its length, or 0 if nothing repeats.</summary>
        public void LoopRange(LoopMode mode, out int start, out int length)
        {
            start = mode == LoopMode.Section && HasLoop ? LoopStart : 0;
            length = mode == LoopMode.Whole ? Data.Length : mode == LoopMode.Section && HasLoop ? LoopLength : 0;
        }

        /// <summary>
        /// The same as Reader.At takes it, for a loop that goes any way. A way back is treated as more samples after the loop, which mirror it:
        /// ping-pong repeats both, and backward only the mirrored part. Turn is where they start.
        /// </summary>
        public void Unfold(LoopMode mode, LoopWay way, out int wrap, out int length, out int turn)
        {
            int start;
            LoopRange(mode, out start, out length);
            turn = wrap = length > 0 ? start + length : Data.Length;
            if (way == LoopWay.Saved) way = mode == LoopMode.Section ? Way : LoopWay.Forward;       // the file only speaks for its own loop
            if (length == 0 || way == LoopWay.Forward) return;
            wrap += length;
            if (way == LoopWay.PingPong) length *= 2;
        }

        /// <summary>
        /// Where a loop with a play count is over, on the scale of Unfold, or long.MaxValue if it goes on forever. The first time through counts,
        /// so a count of 1 repeats nothing. For ping-pong, each further time is back and forth again, so that it ends going on to the rest of the file.
        /// Choosing a way by hand loops forever.
        /// </summary>
        public long LoopStop(LoopMode mode, LoopWay way)
        {
            if (mode != LoopMode.Section || way != LoopWay.Saved || !HasLoop || LoopCount == 0) return long.MaxValue;
            return LoopEnd + 1 + (LoopCount - 1L) * LoopLength * (Way == LoopWay.PingPong ? 2 : 1);
        }

        void Add(string name, string value) { Info.Add(new KeyValuePair<string, string>(name, value)); }

        static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        public static string NoteName(int note)
        {
            return Names[((note % 12) + 12) % 12] + (int)(Math.Floor(note / 12.0) - 1);
        }

        /// <summary>Goes by what is in the file, not its extension. When cancelled turns true it gives up with OperationCanceledException.</summary>
        public static Wave Load(string path, Func<bool> cancelled = null)
        {
            if (new FileInfo(path).Length > 200L * 1024 * 1024) throw new InvalidDataException("File is over 200 MB.");
            byte[] b = ReadAll(path);
            var w = new Wave { Path = path };
            if (b.Length >= 12 && Tag(b, 0) == "RIFF" && Tag(b, 8) == "WAVE") w.ReadWav(b);
            else if (b.Length >= 12 && Tag(b, 0) == "FORM") Aiff.Read(w, b);
            else if (Vorbis.Is(b)) w.ReadVorbis(b, cancelled);
            else if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Not a RIFF/WAVE file.");
            else
            {
                int channels;
                w.Data = MediaFile.Decode(b, path, cancelled, out w.Right, out w.Rate, out channels);
                w.Describe(b.Length, System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant(), channels);
                w.NoRoot(); w.NoLoop();
            }
            w.FindPitch();
            return w;
        }

        // Lets other programs go on writing, renaming or deleting the file meanwhile, which File.ReadAllBytes would not.
        static byte[] ReadAll(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var b = new byte[f.Length];
                int got = 0, r;
                while (got < b.Length && (r = f.Read(b, got, b.Length - got)) > 0) got += r;
                if (got < b.Length) Array.Resize(ref b, got);
                return b;
            }
        }

        /// <summary>Works out the note of a short loop, or of a short file that repeats evenly.</summary>
        void FindPitch()
        {
            int start = HasLoop ? LoopStart : 0, length = HasLoop ? LoopLength : Data.Length;
            if (length > Pitch.Longest) return;
            var part = new float[length];
            for (int i = 0; i < length; i++) part[i] = Right == null ? Data[start + i] : (Data[start + i] + Right[start + i]) / 2;
            if (HasLoop && Way == LoopWay.PingPong)     // what repeats is the way there and back
            {
                Array.Resize(ref part, length * 2);
                Array.Copy(part, 0, part, length, length);
                Array.Reverse(part, length, length);
                length *= 2;
            }
            double hz = Pitch.Detect(part, 0, length, Rate, HasLoop);
            if (hz > 0) detected = 69 + 12 * Math.Log(hz / 440, 2);
            ChooseRoot(false);
        }

        /// <summary>
        /// Settles which note the file plays at. A detected note stands in when none is saved. If asked, it also replaces a saved C4 that
        /// it disagrees with: many programs save C4 when nobody has set a root note.
        /// </summary>
        public void ChooseRoot(bool replaceC4)
        {
            if (detected < 0) return;
            bool replace = replaceC4 && saved == 60 && Math.Abs(detected - 60) >= 0.5;
            Root = saved < 0 || replace ? detected : saved;
            int near = (int)Math.Round(detected);
            string note = NoteName(near) + " " + ((detected - near) * 100).ToString("+0.0;-0.0;0.0") + " cents";
            Info.RemoveAll(i => i.Key == "Detected note" || i.Key == "Saved root");
            int at = Info.FindIndex(i => i.Key == "Root note");
            Info[at] = new KeyValuePair<string, string>("Root note", saved < 0 || replace ? note + " (detected)" : savedRoot);
            if (saved >= 0) Info.Insert(at + 1, replace ? new KeyValuePair<string, string>("Saved root", savedRoot + ", not used") : new KeyValuePair<string, string>("Detected note", note));
        }

        /// <summary>Adds the facts that every format has.</summary>
        internal void Describe(long bytes, string format, int channels)
        {
            if (Data.Length == 0) throw new InvalidDataException("The file has no samples.");
            bool same = Right != null;
            for (int i = 0; same && i < Data.Length; i++) same = Data[i] == Right[i];
            if (same) Right = null;     // two identical sides are mono, and cheaper to play that way
            Add("File size", bytes.ToString("N0") + " bytes");
            Add("Format", format);
            Add("Channels", channels == 1 ? "mono" : channels == 2 ? (same ? "stereo, both sides the same" : "stereo") : channels + " (played as mono)");
            Add("Sample rate", Rate.ToString("N0") + " Hz");
            Add("Samples", Data.Length.ToString("N0"));
            double sec = (double)Data.Length / Rate;
            Add("Length", sec < 1 ? (sec * 1000).ToString("0.0") + " ms" : sec.ToString("0.00") + " s");
        }

        internal void NoRoot() { Add("Root note", savedRoot); }
        internal void NoLoop() { Add("Loop", "none"); }

        void ReadVorbis(byte[] b, Func<bool> cancelled)
        {
            Vorbis v = Vorbis.Decode(b, cancelled);
            Data = v.Data; Right = v.Right; Rate = v.Rate;
            Describe(b.Length, "Ogg Vorbis", v.Channels);
            NoRoot();
            // Ogg has no loop points of its own, but game music often keeps them in these tags.
            long start = -1, end = -1, length = -1, t;
            foreach (KeyValuePair<string, string> c in v.Comments)
                if (long.TryParse(c.Value, out t) && t >= 0 && t < int.MaxValue)
                    switch (c.Key.ToUpperInvariant().Replace("_", ""))
                    {
                        case "LOOPSTART": start = t; break;
                        case "LOOPEND": end = t; break;
                        case "LOOPLENGTH": length = t; break;
                    }
            if (start >= 0 && (length > 0 || end > start)) SetLoop(start, length > 0 ? start + length - 1 : end, 0, 0, 1);
            else NoLoop();
            foreach (KeyValuePair<string, string> c in v.Comments)
                if (c.Value.Length > 0 && c.Value.Length < 500) Add(c.Key.Length < 2 ? c.Key : char.ToUpper(c.Key[0]) + c.Key.Substring(1).ToLower(), c.Value);
        }

        void ReadWav(byte[] b)
        {
            Wave w = this;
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
            if (channels == 2) w.Right = new float[n];
            for (int s = 0; s < n; s++)
            {
                int at = dataAt + s * align;
                double sum = Read(b, at, bits, isFloat);
                if (w.Right != null) w.Right[s] = Clean(Read(b, at + bytes, bits, isFloat));
                else for (int c = 1; c < channels; c++) sum += Read(b, at + c * bytes, bits, isFloat);
                w.Data[s] = Clean(w.Right != null ? sum : sum / channels);
            }

            w.Describe(b.Length, bits + "-bit " + (isFloat ? "float" : "PCM") + " WAV", channels);
            if (smplAt >= 0) w.ReadSmpl(b, smplAt, smplLen);
            else { w.NoRoot(); w.NoLoop(); }
            w.Info.AddRange(tags);
            w.Add("Chunks", string.Join(", ", chunks.ToArray()));
        }

        internal static float Clean(double v) { return double.IsNaN(v) || double.IsInfinity(v) ? 0f : (float)v; }

        void ReadSmpl(byte[] b, int at, int len)
        {
            uint unity = BitConverter.ToUInt32(b, at + 12), fraction = BitConverter.ToUInt32(b, at + 16), loops = BitConverter.ToUInt32(b, at + 28);
            SetRoot(unity, fraction / 42949672.96);
            if (loops == 0 || len < 60) { NoLoop(); return; }
            uint type = BitConverter.ToUInt32(b, at + 40), start = BitConverter.ToUInt32(b, at + 44), end = BitConverter.ToUInt32(b, at + 48), count = BitConverter.ToUInt32(b, at + 56);
            SetLoop(start, end, count, type, loops);
        }

        internal void SetRoot(uint note, double cents)
        {
            if (note > 127) savedRoot = "invalid, using C4";
            else
            {
                Root = saved = note + cents / 100;
                savedRoot = NoteName((int)note) + " (MIDI " + note + ")" + (cents == 0 ? "" : " " + cents.ToString("+0.0;-0.0") + " cents");
            }
            Add("Root note", savedRoot);
        }

        /// <summary>End is inclusive. A count of 0 means forever, and type is as in a wav file: 0 forward, 1 ping-pong, 2 backward.</summary>
        internal void SetLoop(long start, long end, uint count, uint type, uint loops)
        {
            int n = Data.Length;
            if (start < 0 || start > end || start >= n) { Add("Loop", "invalid (" + start + " to " + end + ")"); return; }
            LoopStart = (int)start;
            LoopEnd = (int)Math.Min(end, n - 1);
            Add("Loop", LoopStart.ToString("N0") + " to " + LoopEnd.ToString("N0") + (count == 0 ? ", forever" : count == 1 ? ", once" : ", " + count.ToString("N0") + " times"));
            LoopCount = count;
            Way = type == 1 ? LoopWay.PingPong : type == 2 ? LoopWay.Backward : LoopWay.Forward;
            Add("Loop type", type == 0 ? "forward" : type == 1 ? "ping-pong" : type == 2 ? "backward" : "unknown (" + type + "), played forward");
            if (loops > 1) Add("Loops stored", loops + " (using the first)");
            Add("Loop length", LoopLength.ToString("N0") + " samples");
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
