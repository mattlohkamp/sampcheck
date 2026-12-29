using System;
using System.IO;
using System.Text;
using SampCheck;

/// <summary>Writes the wav files the tests play, so that no sound library is needed.</summary>
static class Sounds
{
    public const int LoopStart = 5000, LoopEnd = 5167;

    public static void WriteAll(string dir)
    {
        foreach (int n in new[] { 4, 128 })
        {
            // One cycle, looped, at the rate that makes it a C4.
            int rate = n == 4 ? 1047 : 33488;
            Write(Path.Combine(dir, "sine-" + n + ".wav"), rate, 1, 8, false, Fill(n, i => Math.Sin(2 * Math.PI * i / n)), 0, n - 1);
            Write(Path.Combine(dir, "pulse50-" + n + ".wav"), rate, 1, 8, false, Fill(n, i => i < n / 2 ? 1 : -1), 0, n - 1);
        }
        // A tone that falls in level and then loops: under 0.2 s in all.
        Write(Path.Combine(dir, "attack-loop.wav"), 44100, 1, 16, false,
            Fill(LoopEnd + 1, i => Math.Sin(2 * Math.PI * i / 168) * Math.Max(0.4, 1 - i / 6000.0)), LoopStart, LoopEnd);
    }

    public static double[] Fill(int n, Func<int, double> f) { var d = new double[n]; for (int i = 0; i < n; i++) d[i] = f(i); return d; }

    /// <summary>Samples are interleaved. A negative loop start leaves out the smpl chunk.</summary>
    public static void Write(string path, int rate, int channels, int bits, bool isFloat, double[] samples, int loopStart, int loopEnd)
    {
        int size = samples.Length * bits / 8;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + (loopStart < 0 ? 0 : 68) + size + (size & 1));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)(isFloat ? 3 : 1)); w.Write((short)channels); w.Write(rate);
            w.Write(rate * channels * bits / 8); w.Write((short)(channels * bits / 8)); w.Write((short)bits);
            if (loopStart >= 0)
            {
                w.Write(Encoding.ASCII.GetBytes("smpl")); w.Write(60);
                foreach (int v in new[] { 0, 0, 1000000000 / rate, 60, 0, 0, 0, 1, 0, 0, 0, loopStart, loopEnd, 0, 0 }) w.Write(v);
            }
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size);
            foreach (double s in samples)
            {
                if (isFloat) { if (bits == 32) w.Write((float)s); else w.Write(s); }
                else if (bits == 8) w.Write((byte)(128 + Math.Round(s * 127)));
                else
                {
                    long v = (long)Math.Round(s * ((1L << (bits - 1)) - 1));
                    for (int b = 0; b < bits; b += 8) w.Write((byte)(v >> b));
                }
            }
            if ((size & 1) == 1) w.Write((byte)0);
        }
    }
}
