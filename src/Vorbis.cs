using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SampCheck
{
    /// <summary>Decodes Ogg Vorbis, following the Vorbis I specification. Floor type 0, which encoders stopped using before 1.0, is left out.</summary>
    public class Vorbis
    {
        public int Rate, Channels;
        public float[] Data, Right;         // left and right if there are two channels, otherwise mixed to mono, with no right
        public readonly List<KeyValuePair<string, string>> Comments = new List<KeyValuePair<string, string>>();

        static InvalidDataException Bad(string what) { return new InvalidDataException("Damaged Ogg Vorbis file (" + what + ")."); }

        /// <summary>Reads bits, lowest first. Past the end it gives zeros and sets End.</summary>
        class Bits
        {
            readonly byte[] b; int at;
            public bool End;
            public Bits(byte[] data) { b = data; }
            public long Left { get { return b.Length * 8L - at; } }
            public int Bit()
            {
                if (at >= b.Length * 8) { End = true; return 0; }
                int v = b[at >> 3] >> (at & 7) & 1;
                at++;
                return v;
            }
            public uint Get(int n) { uint v = 0; for (int i = 0; i < n; i++) v |= (uint)Bit() << i; return v; }
            public int Int(int n) { return (int)Get(n); }
        }

        class Book
        {
            public int Dims, Entries;
            public float[] Vectors;             // null if the book only holds numbers
            int[] zero, one; int nodes = 1, only = -1, used;    // tree links: 0 none, positive a node, negative an entry

            public Book(Bits b)
            {
                if (b.Get(24) != 0x564342) throw Bad("codebook");
                Dims = b.Int(16); Entries = b.Int(24);
                if (Entries > 1 << 20 || Dims == 0) throw Bad("codebook size");
                var lengths = new int[Entries];
                if (b.Bit() == 1)
                {
                    int length = b.Int(5) + 1;
                    for (int i = 0; i < Entries; length++)
                    {
                        int n = b.Int(Log(Entries - i));
                        if (length > 32 || n > Entries - i || b.End) throw Bad("codebook lengths");
                        while (n-- > 0) lengths[i++] = length;
                    }
                }
                else
                {
                    bool sparse = b.Bit() == 1;
                    for (int i = 0; i < Entries && !b.End; i++) lengths[i] = sparse && b.Bit() == 0 ? 0 : b.Int(5) + 1;
                }
                if (b.End) throw Bad("codebook");
                MakeTree(lengths);

                int type = b.Int(4);
                if (type == 0) return;
                if (type > 2) throw Bad("codebook type");
                float min = Float(b.Get(32)), delta = Float(b.Get(32));
                int bits = b.Int(4) + 1; bool sequence = b.Bit() == 1;
                long total = (long)Entries * Dims;
                if (total > 1 << 22) throw Bad("codebook size");
                int count = (int)total;
                if (type == 1) { count = 0; while (Power(count + 1, Dims) <= Entries) count++; }
                if ((long)count * bits > b.Left) throw Bad("codebook");
                var values = new float[count];
                for (int i = 0; i < count; i++) values[i] = b.Get(bits) * delta + min;
                Vectors = new float[total];
                for (int e = 0; e < Entries; e++)
                {
                    float last = 0; long div = 1;
                    for (int d = 0; d < Dims; d++)
                    {
                        float v = values[type == 1 ? (int)(e / div % count) : e * Dims + d] + last;
                        Vectors[e * Dims + d] = v;
                        if (sequence) last = v;
                        if (type == 1 && div <= Entries) div *= count;
                    }
                }
            }

            static long Power(long x, int n) { long r = 1; while (n-- > 0 && r <= 1 << 24 && x > 1) r *= x; return r; }
            static float Float(uint x) { double m = x & 0x1FFFFF; return (float)((x >> 31 == 1 ? -m : m) * Math.Pow(2, (int)(x >> 21 & 0x3FF) - 788)); }

            // Each entry takes the leftmost free place at its depth.
            void MakeTree(int[] lengths)
            {
                foreach (int l in lengths) if (l > 0) used++;
                zero = new int[Math.Max(16, used * 2)]; one = new int[zero.Length];
                var next = new uint[33];
                for (int i = 0; i < lengths.Length; i++)
                {
                    int n = lengths[i];
                    if (n == 0) continue;
                    only = i;
                    uint word = next[n];
                    if (n < 32 && word >> n != 0) throw Bad("codebook tree");
                    for (int j = n; j > 0; j--)
                    {
                        if ((next[j] & 1) == 1) { if (j == 1) next[1]++; else next[j] = next[j - 1] << 1; break; }
                        next[j]++;
                    }
                    uint w = word;
                    for (int j = n + 1; j < 33 && next[j] >> 1 == w; j++) { w = next[j]; next[j] = next[j - 1] << 1; }

                    int at = 0;
                    for (int bit = n - 1; bit >= 0; bit--)
                    {
                        int[] side = (word >> bit & 1) == 0 ? zero : one;
                        if (bit == 0) { side[at] = -1 - i; break; }
                        if (side[at] < 0) throw Bad("codebook tree");
                        if (side[at] == 0)
                        {
                            if (nodes == zero.Length)
                            {
                                bool left = side == zero;
                                Array.Resize(ref zero, nodes * 2); Array.Resize(ref one, nodes * 2);
                                side = left ? zero : one;
                            }
                            side[at] = nodes++;
                        }
                        at = side[at];
                    }
                }
            }

            /// <summary>The next entry, or -1 if the packet has run out or makes no sense.</summary>
            public int Next(Bits b)
            {
                if (used == 1) { b.Bit(); return b.End ? -1 : only; }
                int at = 0;
                do { at = b.Bit() == 0 ? zero[at] : one[at]; } while (at > 0 && !b.End);
                if (at >= 0 || b.End) { b.End = true; return -1; }
                return -1 - at;
            }
        }

        class Floor
        {
            public int[] Parts, Dims, Subs, Master, X, Order, Low, High;
            public int[][] Books;
            public int Multiplier;
        }
        class Residue { public int Type, Begin, End, Size, Classes; public Book ClassBook; public int[,] Books; }
        class Mapping { public int[] Mag, Ang, Mux, Floors, Residues; }
        class Mode { public bool Long; public Mapping Map; }

        static readonly int[] Ranges = { 256, 128, 86, 64 };
        static readonly float[] Levels = MakeLevels();
        static float[] MakeLevels() { var t = new float[256]; for (int i = 0; i < 256; i++) t[i] = (float)Math.Pow(10, 7 * (i + 1) / 256.0 - 7); return t; }

        static int Log(int x) { int n = 0; while (x > 0) { n++; x >>= 1; } return n; }

        readonly int[] sizes = new int[2];
        Book[] books; Floor[] floors; Residue[] residues; Mapping[] mappings; Mode[] modes;
        readonly Mdct[] mdct = new Mdct[2];
        readonly float[][] slopes = new float[2][];

        float[] left = new float[1 << 16], other;
        int length;
        float[][] tail;                     // the second half of the previous block, already windowed
        int tailSize;

        /// <summary>True if the file is Ogg with a Vorbis stream first.</summary>
        public static bool Is(byte[] b)
        {
            if (b.Length < 28 || Encoding.ASCII.GetString(b, 0, 4) != "OggS") return false;
            int at = 27 + b[26];
            return at + 7 <= b.Length && Encoding.ASCII.GetString(b, at, 7) == "\x01vorbis";
        }

        public static Vorbis Decode(byte[] file, Func<bool> cancelled)
        {
            var v = new Vorbis();
            try { v.Run(file, cancelled); }
            catch (IndexOutOfRangeException) { throw Bad("unexpected values"); }
            return v;
        }

        void Run(byte[] b, Func<bool> cancelled)
        {
            uint serial = BitConverter.ToUInt32(b, 14);
            var packet = new MemoryStream();
            int count = 0, at = 0;
            long end = -1;
            while (at + 27 <= b.Length)
            {
                if (b[at] != 'O' || b[at + 1] != 'g' || b[at + 2] != 'g' || b[at + 3] != 'S') { at++; continue; }
                int segments = b[at + 26], body = at + 27 + segments;
                if (body > b.Length) break;
                int flags = b[at + 5];
                bool mine = BitConverter.ToUInt32(b, at + 14) == serial;
                if (mine && (flags & 1) == 0) packet.SetLength(0);
                for (int s = 0; s < segments; s++)
                {
                    int size = Math.Min(b[at + 27 + s], b.Length - body);
                    if (mine)
                    {
                        packet.Write(b, body, size);
                        if (b[at + 27 + s] < 255)
                        {
                            if (cancelled != null && cancelled()) throw new OperationCanceledException();
                            Packet(packet.ToArray(), count++);
                            packet.SetLength(0);
                        }
                    }
                    body += size;
                }
                if (mine)
                {
                    long granule = BitConverter.ToInt64(b, at + 6);
                    if (granule >= 0) end = granule;
                    if ((flags & 4) != 0) break;
                }
                at = body;
            }
            if (count < 3) throw Bad("headers missing");
            if (end > 0 && end < length) length = (int)end;     // the last block is usually longer than the sound
            Data = left;
            Array.Resize(ref Data, length);
            Right = other;
            if (Right != null) Array.Resize(ref Right, length);
        }

        void Packet(byte[] p, int index)
        {
            if (index > 2) { if (p.Length > 0) Audio(new Bits(p)); return; }
            if (p.Length < 7 || p[0] != index * 2 + 1 || Encoding.ASCII.GetString(p, 1, 6) != "vorbis") throw Bad("header");
            var b = new Bits(p);
            b.Get(32); b.Get(24);
            if (index == 0)
            {
                if (b.Get(32) != 0) throw Bad("version");
                Channels = b.Int(8); Rate = b.Int(32);
                b.Get(32); b.Get(32); b.Get(32);
                sizes[0] = 1 << b.Int(4); sizes[1] = 1 << b.Int(4);
                if (Channels < 1 || Channels > 16 || Rate < 1 || sizes[0] < 64 || sizes[1] > 8192 || sizes[0] > sizes[1]) throw Bad("header");
                tail = new float[Channels][];
                for (int c = 0; c < Channels; c++) tail[c] = new float[sizes[1] / 2];
                for (int i = 0; i < 2; i++)
                {
                    int n = sizes[i] / 2;
                    mdct[i] = new Mdct(n);
                    slopes[i] = new float[n];
                    for (int k = 0; k < n; k++) { double s = Math.Sin(Math.PI / 2 * (k + .5) / n); slopes[i][k] = (float)Math.Sin(Math.PI / 2 * s * s); }
                }
            }
            else if (index == 1) ReadComments(p);
            else Setup(b);
        }

        void ReadComments(byte[] p)
        {
            int at = 7;
            Func<string> text = () =>
            {
                if (at + 4 > p.Length) return null;
                uint n = BitConverter.ToUInt32(p, at);
                if (n > p.Length - at - 4) return null;
                at += 4 + (int)n;
                return Encoding.UTF8.GetString(p, at - (int)n, (int)n);
            };
            if (text() == null) return;
            at += 4;
            string s;
            while (Comments.Count < 100 && (s = text()) != null)
            {
                int i = s.IndexOf('=');
                if (i > 0) Comments.Add(new KeyValuePair<string, string>(s.Substring(0, i), s.Substring(i + 1).Trim()));
            }
        }

        static T[] Many<T>(int n, Func<T> make) { var a = new T[n]; for (int i = 0; i < n; i++) a[i] = make(); return a; }

        void Setup(Bits b)
        {
            books = Many(b.Int(8) + 1, () => new Book(b));
            Many(b.Int(6) + 1, () => b.Int(16));
            floors = Many(b.Int(6) + 1, () => ReadFloor(b));
            residues = Many(b.Int(6) + 1, () => ReadResidue(b));
            mappings = Many(b.Int(6) + 1, () => ReadMapping(b));
            modes = Many(b.Int(6) + 1, () =>
            {
                var m = new Mode { Long = b.Bit() == 1 };
                if (b.Get(32) != 0) throw Bad("mode");
                m.Map = mappings[b.Int(8)];
                return m;
            });
            if (b.Bit() == 0) throw Bad("setup");
        }

        Floor ReadFloor(Bits b)
        {
            int type = b.Int(16);
            if (type == 0) throw new InvalidDataException("This Ogg file comes from a very early encoder, which isn't supported.");
            if (type != 1) throw Bad("floor");
            var f = new Floor { Parts = Many(b.Int(5), () => b.Int(4)) };
            int classes = 0;
            foreach (int c in f.Parts) classes = Math.Max(classes, c + 1);
            f.Dims = new int[classes]; f.Subs = new int[classes]; f.Master = new int[classes]; f.Books = new int[classes][];
            for (int c = 0; c < classes; c++)
            {
                f.Dims[c] = b.Int(3) + 1; f.Subs[c] = b.Int(2);
                if (f.Subs[c] > 0) f.Master[c] = CheckBook(b.Int(8));
                f.Books[c] = Many(1 << f.Subs[c], () => { int k = b.Int(8) - 1; return k < 0 ? k : CheckBook(k); });
            }
            f.Multiplier = b.Int(2) + 1;
            int bits = b.Int(4);
            var x = new List<int> { 0, 1 << bits };
            foreach (int c in f.Parts) for (int i = 0; i < f.Dims[c]; i++) x.Add(b.Int(bits));
            f.X = x.ToArray();
            int n = f.X.Length;
            f.Order = new int[n]; f.Low = new int[n]; f.High = new int[n];
            for (int i = 0; i < n; i++)
            {
                f.Order[i] = i;
                f.High[i] = 1;
                for (int j = 0; j < i; j++)
                {
                    if (f.X[j] == f.X[i]) throw Bad("floor");
                    if (f.X[j] < f.X[i] && f.X[j] > f.X[f.Low[i]]) f.Low[i] = j;
                    if (f.X[j] > f.X[i] && f.X[j] < f.X[f.High[i]]) f.High[i] = j;
                }
            }
            Array.Sort(f.Order, (p, q) => f.X[p].CompareTo(f.X[q]));
            return f;
        }

        int CheckBook(int i) { if (i >= books.Length) throw Bad("book number"); return i; }

        Residue ReadResidue(Bits b)
        {
            var r = new Residue { Type = b.Int(16), Begin = b.Int(24), End = b.Int(24), Size = b.Int(24) + 1, Classes = b.Int(6) + 1 };
            r.ClassBook = books[CheckBook(b.Int(8))];
            if (r.Type > 2 || r.End < r.Begin) throw Bad("residue");
            int[] cascade = Many(r.Classes, () => { int low = b.Int(3); return b.Bit() == 1 ? b.Int(5) << 3 | low : low; });
            r.Books = new int[r.Classes, 8];
            for (int c = 0; c < r.Classes; c++)
                for (int k = 0; k < 8; k++)
                {
                    r.Books[c, k] = (cascade[c] >> k & 1) == 0 ? -1 : CheckBook(b.Int(8));
                    if (r.Books[c, k] >= 0 && books[r.Books[c, k]].Vectors == null) throw Bad("residue book");
                }
            return r;
        }

        Mapping ReadMapping(Bits b)
        {
            if (b.Get(16) != 0) throw Bad("mapping");
            int submaps = b.Bit() == 1 ? b.Int(4) + 1 : 1, steps = b.Bit() == 1 ? b.Int(8) + 1 : 0, bits = Log(Channels - 1);
            var m = new Mapping { Mag = new int[steps], Ang = new int[steps], Mux = new int[Channels], Floors = new int[submaps], Residues = new int[submaps] };
            for (int i = 0; i < steps; i++)
            {
                m.Mag[i] = b.Int(bits); m.Ang[i] = b.Int(bits);
                if (m.Mag[i] == m.Ang[i] || m.Mag[i] >= Channels || m.Ang[i] >= Channels) throw Bad("coupling");
            }
            if (b.Get(2) != 0) throw Bad("mapping");
            if (submaps > 1) for (int c = 0; c < Channels; c++) if ((m.Mux[c] = b.Int(4)) >= submaps) throw Bad("mapping");
            for (int i = 0; i < submaps; i++)
            {
                b.Get(8);
                m.Floors[i] = b.Int(8); m.Residues[i] = b.Int(8);
                if (m.Floors[i] >= floors.Length || m.Residues[i] >= residues.Length) throw Bad("mapping");
            }
            return m;
        }

        void Audio(Bits b)
        {
            if (b.Bit() != 0) return;
            int number = b.Int(Log(modes.Length - 1));
            if (number >= modes.Length) return;
            Mode mode = modes[number];
            Mapping map = mode.Map;
            int size = sizes[mode.Long ? 1 : 0], half = size / 2;
            bool longBefore = mode.Long && b.Bit() == 1, longAfter = mode.Long && b.Bit() == 1;
            if (b.End) return;

            var curves = new float[Channels][]; var spectra = new float[Channels][]; var needed = new bool[Channels];
            for (int c = 0; c < Channels; c++)
            {
                spectra[c] = new float[half];
                curves[c] = Curve(floors[map.Floors[map.Mux[c]]], b, half);
                needed[c] = curves[c] != null;
            }
            for (int i = 0; i < map.Mag.Length; i++)
                if (needed[map.Mag[i]] || needed[map.Ang[i]]) needed[map.Mag[i]] = needed[map.Ang[i]] = true;
            for (int s = 0; s < map.Residues.Length; s++)
            {
                var group = new List<float[]>(); var wanted = new List<bool>();
                for (int c = 0; c < Channels; c++) if (map.Mux[c] == s) { group.Add(spectra[c]); wanted.Add(needed[c]); }
                if (group.Count > 0) Spread(residues[map.Residues[s]], b, group, wanted, half);
            }
            for (int i = map.Mag.Length - 1; i >= 0; i--)
            {
                float[] mag = spectra[map.Mag[i]], ang = spectra[map.Ang[i]];
                for (int k = 0; k < half; k++)
                {
                    float m = mag[k], a = ang[k];
                    if (m > 0) { if (a > 0) ang[k] = m - a; else { ang[k] = m; mag[k] = m + a; } }
                    else if (a > 0) ang[k] = m + a;
                    else { ang[k] = m; mag[k] = m - a; }
                }
            }

            // Overlap this block with the tail of the last one, centre to centre.
            int made = tailSize == 0 ? 0 : tailSize / 2 + half / 2, shift = made - half;
            if (length + (long)made > Wave.MaxSamples) throw new InvalidDataException(Wave.TooLong);
            while (left.Length < length + made) Array.Resize(ref left, left.Length * 2);
            if (Channels == 2 && (other == null || other.Length < left.Length)) Array.Resize(ref other, left.Length);
            float[] rise = slopes[longBefore ? 1 : 0], fall = slopes[longAfter ? 1 : 0];
            for (int c = 0; c < Channels; c++)
            {
                var y = new float[size];
                if (curves[c] != null)
                {
                    for (int k = 0; k < half; k++) spectra[c][k] *= curves[c][k];
                    mdct[mode.Long ? 1 : 0].Inverse(spectra[c], y);
                    int from = (half - rise.Length) / 2;
                    for (int k = 0; k < half; k++) y[k] *= k < from ? 0 : k < from + rise.Length ? rise[k - from] : 1;
                    from = (half - fall.Length) / 2;
                    for (int k = 0; k < half; k++) y[half + k] *= k < from ? 1 : k < from + fall.Length ? fall[fall.Length - 1 - k + from] : 0;
                }
                float[] into = Channels == 2 && c == 1 ? other : left;
                int share = Channels == 2 ? 1 : Channels;
                for (int k = 0; k < made; k++)
                {
                    float v = k < tailSize ? tail[c][k] : 0;
                    if (k >= shift) v += y[k - shift];
                    into[length + k] += v / share;
                }
                Array.Copy(y, half, tail[c], 0, half);
            }
            length += made;
            tailSize = half;
        }

        // The rough shape of the spectrum. Null means the channel is silent.
        float[] Curve(Floor f, Bits b, int half)
        {
            if (b.Bit() == 0) return null;
            int range = Ranges[f.Multiplier - 1], bits = Log(range - 1), n = f.X.Length, at = 2;
            var y = new int[n];
            y[0] = b.Int(bits); y[1] = b.Int(bits);
            foreach (int c in f.Parts)
            {
                int sub = f.Subs[c], value = sub > 0 ? books[f.Master[c]].Next(b) : 0;
                if (value < 0) return null;
                for (int i = 0; i < f.Dims[c]; i++)
                {
                    int book = f.Books[c][value & (1 << sub) - 1];
                    value >>= sub;
                    y[at++] = book < 0 ? 0 : books[book].Next(b);
                }
            }
            if (b.End) return null;

            var on = new bool[n];
            on[0] = on[1] = true;
            for (int i = 2; i < n; i++)
            {
                int lo = f.Low[i], hi = f.High[i], v = y[i];
                int dy = y[hi] - y[lo], off = Math.Abs(dy) * (f.X[i] - f.X[lo]) / (f.X[hi] - f.X[lo]);
                int guess = dy < 0 ? y[lo] - off : y[lo] + off;
                if (v == 0) { y[i] = guess; continue; }
                on[lo] = on[hi] = on[i] = true;
                int above = range - guess, room = 2 * Math.Min(above, guess);
                if (v >= room) y[i] = above > guess ? v : range - 1 - v;
                else y[i] = (v & 1) == 1 ? guess - (v + 1) / 2 : guess + v / 2;
            }

            var curve = new float[half];
            int x0 = 0, y0 = y[0] * f.Multiplier;
            for (int i = 1; i < n; i++)
            {
                int k = f.Order[i];
                if (!on[k]) continue;
                Line(curve, x0, y0, f.X[k], y[k] * f.Multiplier);
                x0 = f.X[k]; y0 = y[k] * f.Multiplier;
            }
            if (x0 < half) Line(curve, x0, y0, half, y0);
            return curve;
        }

        static void Line(float[] curve, int x0, int y0, int x1, int y1)
        {
            int dy = y1 - y0, dx = x1 - x0, step = dy / dx, sign = dy < 0 ? -1 : 1, rest = Math.Abs(dy) - Math.Abs(step) * dx, error = 0, y = y0;
            for (int x = x0; x < x1 && x < curve.Length; x++)
            {
                curve[x] = Levels[Math.Max(0, Math.Min(255, y))];
                y += step; error += rest;
                if (error >= dx) { error -= dx; y += sign; }
            }
        }

        // The fine detail of the spectrum, added up over as many as eight passes.
        void Spread(Residue r, Bits b, List<float[]> group, List<bool> wanted, int half)
        {
            int weave = 1;
            var parts = new List<float[]>();
            if (r.Type == 2)
            {
                if (!wanted.Contains(true)) return;
                weave = group.Count;
                parts.Add(weave == 1 ? group[0] : new float[half * weave]);
            }
            else for (int i = 0; i < group.Count; i++) if (wanted[i]) parts.Add(group[i]);
            Fill(r, b, parts, half * weave);
            if (weave > 1) for (int i = 0; i < half * weave; i++) group[i % weave][i / weave] = parts[0][i];
        }

        void Fill(Residue r, Bits b, List<float[]> parts, int size)
        {
            int begin = Math.Min(r.Begin, size), count = (Math.Min(r.End, size) - begin) / r.Size, words = r.ClassBook.Dims;
            var classes = new int[parts.Count, count + words];
            for (int pass = 0; pass < 8; pass++)
                for (int p = 0; p < count; )
                {
                    if (pass == 0)
                        for (int c = 0; c < parts.Count; c++)
                        {
                            int value = r.ClassBook.Next(b);
                            if (value < 0) return;
                            for (int i = words - 1; i >= 0; i--) { classes[c, p + i] = value % r.Classes; value /= r.Classes; }
                        }
                    for (int i = 0; i < words && p < count; i++, p++)
                        for (int c = 0; c < parts.Count; c++)
                        {
                            int k = r.Books[classes[c, p], pass];
                            if (k < 0) continue;
                            Book book = books[k];
                            float[] to = parts[c], from = book.Vectors;
                            int at = begin + p * r.Size, dims = book.Dims, steps = r.Size / dims;
                            for (int s = 0; s < steps; s++)
                            {
                                int e = book.Next(b);
                                if (e < 0) return;
                                for (int d = 0; d < dims; d++) to[r.Type == 0 ? at + s + d * steps : at + s * dims + d] += from[e * dims + d];
                            }
                        }
                }
        }

        /// <summary>Turns n frequencies into 2n samples, by way of a DCT-IV and an FFT of n/2 points.</summary>
        public class Mdct
        {
            readonly int n, m;
            readonly double[] twistRe, twistIm, re, im, cos, sin;
            readonly int[] swap;

            public Mdct(int n)
            {
                this.n = n; m = n / 2;
                twistRe = new double[m]; twistIm = new double[m]; re = new double[m]; im = new double[m];
                cos = new double[m / 2]; sin = new double[m / 2]; swap = new int[m];
                for (int i = 0; i < m; i++)
                {
                    double a = -Math.PI * (8 * i + 1) / (8 * n);
                    twistRe[i] = Math.Cos(a); twistIm[i] = Math.Sin(a);
                    for (int bit = 1, r = i; bit < m; bit <<= 1, r >>= 1) swap[i] = swap[i] << 1 | r & 1;
                }
                for (int i = 0; i < m / 2; i++) { cos[i] = Math.Cos(2 * Math.PI * i / m); sin[i] = -Math.Sin(2 * Math.PI * i / m); }
            }

            public void Inverse(float[] x, float[] y)
            {
                for (int i = 0; i < m; i++)
                {
                    double a = x[2 * i], b = x[n - 1 - 2 * i];
                    re[swap[i]] = a * twistRe[i] - b * twistIm[i];
                    im[swap[i]] = a * twistIm[i] + b * twistRe[i];
                }
                for (int size = 2; size <= m; size *= 2)
                    for (int start = 0, half = size / 2, step = m / size; start < m; start += size)
                        for (int k = 0; k < half; k++)
                        {
                            int p = start + k, q = p + half;
                            double c = cos[k * step], s = sin[k * step], r = re[q] * c - im[q] * s, j = re[q] * s + im[q] * c;
                            re[q] = re[p] - r; im[q] = im[p] - j;
                            re[p] += r; im[p] += j;
                        }
                // The output is the DCT-IV, shifted by a quarter and mirrored.
                for (int i = 0; i < m; i++)
                {
                    Put(y, 2 * i, (float)(re[i] * twistRe[i] - im[i] * twistIm[i]));
                    Put(y, n - 1 - 2 * i, (float)-(re[i] * twistIm[i] + im[i] * twistRe[i]));
                }
            }

            void Put(float[] y, int k, float v)
            {
                if (k >= m) { y[k - m] = v; y[n + m - 1 - k] = -v; }
                else { y[n + m - 1 - k] = -v; y[n + m + k] = -v; }
            }
        }
    }
}
