using System;
using System.IO;
using System.Text;

namespace SampCheck
{
    /// <summary>Finds out whether a file stores a root note and a loop, by reading only its headers.</summary>
    public struct Marks
    {
        public int Root;            // MIDI note, or -1
        public bool Loop;

        public static Marks Read(string path)
        {
            var m = new Marks { Root = -1 };
            // Reading a cloud file that is not on this PC would download it.
            if (((int)File.GetAttributes(path) & 0x401000) != 0) return m;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] head = Take(f, 12);
                string kind = Text(head, 0);
                if (kind == "RIFF" && Text(head, 8) == "WAVE") m.Wav(f);
                else if (kind == "FORM") m.Aiff(f);
                else if (kind == "OggS")
                {
                    f.Position = 0;
                    string s = Encoding.ASCII.GetString(Take(f, 16384)).ToUpperInvariant().Replace("_", "");
                    m.Loop = s.Contains("LOOPSTART=") && (s.Contains("LOOPLENGTH=") || s.Contains("LOOPEND="));
                }
            }
            return m;
        }

        static byte[] Take(Stream f, long n)
        {
            var b = new byte[Math.Max(0, Math.Min(n, f.Length - f.Position))];
            int got = 0, r;
            while (got < b.Length && (r = f.Read(b, got, b.Length - got)) > 0) got += r;
            return b;
        }

        static string Text(byte[] b, int at) { return b.Length < at + 4 ? "" : Encoding.ASCII.GetString(b, at, 4); }
        static uint Big(byte[] b, int at) { return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]); }
        static int Big16(byte[] b, int at) { return (short)(b[at] << 8 | b[at + 1]); }

        void Wav(Stream f)
        {
            byte[] smpl = null; long data = -1; int frame = 1;
            while (f.Position + 8 <= f.Length)
            {
                byte[] h = Take(f, 8);
                long size = BitConverter.ToUInt32(h, 4), at = f.Position;
                string tag = Text(h, 0);
                if (tag == "fmt " && size >= 16)
                {
                    byte[] b = Take(f, 16);
                    if (b.Length == 16) frame = Math.Max(1, Math.Max(BitConverter.ToUInt16(b, 12), BitConverter.ToUInt16(b, 2) * (BitConverter.ToUInt16(b, 14) / 8)));
                }
                else if (tag == "data" && data < 0) data = Math.Min(size, f.Length - at);
                else if (tag == "smpl" && Math.Min(size, f.Length - at) >= 36) smpl = Take(f, Math.Min(size, 60));
                f.Position = Math.Min(f.Length, at + size + (size & 1));
            }
            if (smpl == null) return;
            uint note = BitConverter.ToUInt32(smpl, 12);
            if (note <= 127) Root = (int)note;
            if (smpl.Length < 60 || BitConverter.ToUInt32(smpl, 28) == 0) return;
            uint start = BitConverter.ToUInt32(smpl, 44);
            Loop = start <= BitConverter.ToUInt32(smpl, 48) && start < data / frame;
        }

        void Aiff(Stream f)
        {
            byte[] inst = null, mark = null; long data = -1; int frame = 1;
            while (f.Position + 8 <= f.Length)
            {
                byte[] h = Take(f, 8);
                long size = Big(h, 4), at = f.Position;
                string tag = Text(h, 0);
                if (tag == "COMM" && size >= 18) { byte[] b = Take(f, 18); if (b.Length == 18) frame = Math.Max(1, (Big16(b, 6) + 7) / 8 * Big16(b, 0)); }
                else if (tag == "SSND" && size >= 8 && data < 0) { byte[] b = Take(f, 4); if (b.Length == 4) data = Math.Min(size, f.Length - at) - 8 - Big(b, 0); }
                else if (tag == "INST" && size >= 20) inst = Take(f, 20);
                else if (tag == "MARK" && size < 1 << 20) mark = Take(f, size);
                f.Position = Math.Min(f.Length, at + size + (size & 1));
            }
            if (inst == null || inst.Length < 20) return;
            if (inst[0] <= 127) Root = inst[0];
            if (mark == null || Big16(inst, 8) == 0) return;
            long start = -1, end = -1;
            for (int m = 2; m + 7 <= mark.Length; m += 6 + (mark[m + 6] + 2) / 2 * 2)
            {
                if (Big16(mark, m) == Big16(inst, 10)) start = Big(mark, m + 2);
                if (Big16(mark, m) == Big16(inst, 12)) end = Big(mark, m + 2);
            }
            Loop = start >= 0 && start < end && start < data / frame;
        }
    }
}
