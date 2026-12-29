// Draws src\SampCheck.ico: a sample with a short hit and then a loop, and an envelope over it.
// Only needed when the drawing changes. From the repo folder:
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /out:%TEMP%\icon.exe tools\Icon.cs
//   %TEMP%\icon.exe src\SampCheck.ico
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class IconMaker
{
    static readonly Color Back = Color.FromArgb(24, 25, 29), LoopBack = Color.FromArgb(40, 66, 54),
        Wave = Color.FromArgb(94, 178, 232), Env = Color.FromArgb(255, 176, 80);

    const double LoopAt = 0.38;     // where the hit ends and the loop starts, across the picture

    // Height of the wave, as a share of the picture. The small sizes get fewer, wider cycles.
    static double Height(double x, int size)
    {
        bool small = size < 32;
        if (x >= LoopAt)
        {
            double t = (x - LoopAt) / (1 - LoopAt) * (small ? 2 : 3) * 2 * Math.PI;
            return 0.17 * Math.Sin(t) + (small ? 0 : 0.04 * Math.Sin(2 * t));
        }
        double p = (x - 0.10) / (LoopAt - 0.10);
        return p < 0 ? 0 : Math.Sin(p * (small ? 1 : size < 48 ? 2 : 3) * 2 * Math.PI) * (small ? 0.36 : 0.40 - 0.18 * p);
    }

    static Bitmap Draw(int size)
    {
        const int Over = 8;         // drawn large, then averaged down
        int n = size * Over;
        bool small = size < 32;
        using (var big = new Bitmap(n, n, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(big))
            {
                g.Clear(Back);
                float edge = (float)(Math.Round(LoopAt * size) * Over), mid = (float)(Math.Round(size * 0.60) * Over);
                using (var b = new SolidBrush(LoopBack)) g.FillRectangle(b, edge, 0, n - edge, n);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                var wave = new List<PointF> { new PointF(0, mid) };
                for (int i = 0; i <= n; i++) wave.Add(new PointF(i, mid - (float)Height((double)i / n, size) * n));
                wave.Add(new PointF(n, mid));
                using (var b = new SolidBrush(Wave)) g.FillPolygon(b, wave.ToArray());

                // Attack over the hit, then decay, sustain and release over the loop.
                float w = Math.Max(2, (float)Math.Round(size * 0.055)) * Over;
                Func<double, float> snap = v => (float)Math.Round((v * n - w / 2) / Over) * Over + w / 2;    // whole pixels keep the flat part sharp
                float level = snap(0.31), floor = n + w;
                PointF[] env = { new PointF(n * 0.03f, floor), new PointF(n * 0.12f, snap(0.11)), new PointF(n * 0.44f, level), new PointF(n * 0.76f, level), new PointF(n * 0.97f, floor) };
                using (var p = new Pen(Back, w * 1.7f) { LineJoin = LineJoin.Miter }) if (!small) g.DrawLines(p, env);
                using (var p = new Pen(Env, w) { LineJoin = LineJoin.Miter }) g.DrawLines(p, env);
            }
            var icon = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int r = 0, gr = 0, bl = 0;
                    for (int j = 0; j < Over; j++) for (int i = 0; i < Over; i++) { Color c = big.GetPixel(x * Over + i, y * Over + j); r += c.R; gr += c.G; bl += c.B; }
                    int q = Over * Over;
                    icon.SetPixel(x, y, Color.FromArgb(r / q, gr / q, bl / q));
                }
            return icon;
        }
    }

    // Plain pixels for the small sizes, which everything can read, and PNG for the rest, which is far smaller.
    static byte[] Pack(Bitmap b)
    {
        var m = new MemoryStream();
        if (b.Width > 32) { b.Save(m, ImageFormat.Png); return m.ToArray(); }
        var w = new BinaryWriter(m);
        int n = b.Width;
        w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(new byte[24]);
        for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(b.GetPixel(x, y).ToArgb());
        w.Write(new byte[(n + 31) / 32 * 4 * n]);
        return m.ToArray();
    }

    static void Main(string[] args)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        var images = new List<byte[]>();
        foreach (int s in sizes) using (Bitmap b = Draw(s)) images.Add(Pack(b));
        using (var w = new BinaryWriter(File.Create(args[0])))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(at);
                at += images[i].Length;
            }
            foreach (byte[] b in images) w.Write(b);
        }
        if (args.Length < 2) return;
        // A second file name asks for a preview: every size, and the small ones enlarged.
        using (var sheet = new Bitmap(1000, 560))
        {
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.White); g.FillRectangle(Brushes.Black, 0, 280, 1000, 280);
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                for (int row = 0; row < 2; row++)
                {
                    int x = 10, y = 10 + row * 280;
                    foreach (int s in new[] { 256, 64, 48, 32, 24, 16 }) using (Bitmap b = Draw(s)) { g.DrawImage(b, x, y, s, s); x += s + 14; }
                    x = 290; foreach (int s in new[] { 16, 24, 32, 48 }) using (Bitmap b = Draw(s)) { g.DrawImage(b, x, y + 90, 165, 165); x += 175; }
                }
            }
            sheet.Save(args[1]);
        }
    }
}
