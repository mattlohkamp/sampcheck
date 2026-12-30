using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SampCheck
{
    public static class Theme
    {
        public static readonly Color Back = Color.FromArgb(30, 30, 32), Panel = Color.FromArgb(22, 22, 24), Field = Color.FromArgb(44, 44, 48),
            Text = Color.FromArgb(225, 225, 225), Dim = Color.FromArgb(150, 150, 155), Off = Color.FromArgb(105, 105, 110), Grid = Color.FromArgb(52, 52, 56),
            Wave = Color.FromArgb(110, 200, 255), Env = Color.FromArgb(255, 180, 90), Loop = Color.FromArgb(120, 220, 140);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        public static void DarkTitle(Form f) { int dark = 1; DwmSetWindowAttribute(f.Handle, 20, ref dark, 4); }

        public static Button Button(string text)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Left, Margin = new Padding(4, 1, 0, 1), TabStop = false };
            b.FlatAppearance.BorderColor = Grid;
            return b;
        }
    }

    /// <summary>A checkbox whose text can still be read on a dark background when it is switched off.</summary>
    public class DarkCheck : CheckBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Enabled) return;
            int left = CheckBoxRenderer.GetGlyphSize(e.Graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedDisabled).Width + 1;
            var area = new Rectangle(left, 0, Width - left, Height);
            using (var back = new SolidBrush(BackColor)) e.Graphics.FillRectangle(back, area);
            TextRenderer.DrawText(e.Graphics, Text, Font, area, Theme.Off, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }

    public class Canvas : Control
    {
        protected float Px;     // one design pixel at the current display scale
        public Canvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Theme.Panel; ForeColor = Theme.Dim; Dock = DockStyle.Fill;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Px = g.DpiX / 96f;
        }
    }

    /// <summary>Draws the wave the way the chosen playback mode would join its samples.</summary>
    public class WaveView : Canvas
    {
        Wave wave; Join join; bool loopOnly; LoopMode mode; LoopWay way;
        public string Message = "Pick a sound file on the left";

        public void Show(Wave w, Join j, bool loop, LoopMode m, LoopWay l = LoopWay.Saved) { wave = w; mode = m; way = l; join = j; loopOnly = loop; Forget(); Invalidate(); }

        // The wave is drawn once and kept, because the playheads move over it many times a second.
        Bitmap picture;
        double first, perPixel;     // the sample at the left edge, and how many there are to a pixel
        List<Head> heads = new List<Head>();

        void Forget() { if (picture != null) picture.Dispose(); picture = null; }
        protected override void Dispose(bool disposing) { if (disposing) Forget(); base.Dispose(disposing); }

        float HeadX(Head h) { return (float)((h.Pos - first) / perPixel); }

        /// <summary>Moves the playheads, repainting only where they were and are.</summary>
        public void ShowHeads(List<Head> now)
        {
            if (now.Count == 0 && heads.Count == 0) return;
            InvalidateHeads();
            heads = now;
            InvalidateHeads();
        }

        void InvalidateHeads()
        {
            if (picture == null) return;
            int wide = (int)Math.Ceiling(2 * Px) + 2;
            foreach (Head h in heads)
            {
                float x = HeadX(h);
                if (x >= 0 && x < ClientSize.Width) Invalidate(new Rectangle((int)x - wide, 0, 2 * wide, ClientSize.Height));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (wave == null || ClientSize.Width == 0 || ClientSize.Height == 0) { Draw(e.Graphics); return; }
            if (picture == null || picture.Size != ClientSize)
            {
                Forget();
                picture = new Bitmap(ClientSize.Width, ClientSize.Height, e.Graphics);
                using (Graphics g = Graphics.FromImage(picture)) { g.Clear(BackColor); Draw(g); }
            }
            e.Graphics.DrawImage(picture, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            foreach (Head h in heads)
            {
                float x = HeadX(h);
                // Fades with the note, but never so far that it can't be seen.
                if (x >= 0 && x < ClientSize.Width)
                    using (var pen = new Pen(Color.FromArgb(90 + (int)(165 * Math.Max(0, Math.Min(1, h.Level))), Color.White), 1.5f * Px)) e.Graphics.DrawLine(pen, x, 0, x, ClientSize.Height);
            }
        }

        void Draw(Graphics g)
        {
            int width = ClientSize.Width, height = ClientSize.Height;
            if (wave == null)
            {
                TextRenderer.DrawText(g, Message, Font, ClientRectangle, Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            // With looping off, a stored loop is still shown.
            int loopStart, loopLength;
            LoopMode shown = mode == LoopMode.Whole ? mode : LoopMode.Section;
            wave.LoopRange(shown, out loopStart, out loopLength);
            bool loopView = loopOnly && loopLength > 0;
            int start = loopView ? loopStart : 0, count = loopView ? loopLength : wave.Data.Length;
            double per = (double)count / Math.Max(1, width);
            first = start; perPixel = per;
            // Show a loop as it sounds once it is going round, not its first pass.
            bool cyclic = loopLength > 0 && start == loopStart && count == loopLength;
            // Ping-pong meets itself at the ends. Forward and backward both join one end to the other, so they look the same.
            int wrap = start + count, repeat = 0, turn = wrap;
            if (cyclic)
            {
                wave.Unfold(shown, way, out wrap, out repeat, out turn);
                if (repeat == count) wrap = turn;
            }
            double offset = cyclic ? repeat * Math.Ceiling(32.0 / repeat) : 0;

            // Stereo gets two lanes, left above right, at the same scale.
            float[][] sides = wave.Right == null ? new[] { wave.Data } : new[] { wave.Data, wave.Right };
            var low = new double[sides.Length][]; var high = new double[sides.Length][];
            double top = 1;
            for (int c = 0; c < sides.Length; c++)
            {
                float[] data = sides[c];
                double[] lo = low[c] = new double[width], hi = high[c] = new double[width];
                for (int x = 0; x < width; x++)
                {
                    if (per > 2)
                    {
                        int a = start + (int)(x * per), b = Math.Min(start + count, start + (int)((x + 1) * per) + 1);
                        lo[x] = double.MaxValue; hi[x] = double.MinValue;
                        for (int i = a; i < b; i++) { double v = data[i]; if (v < lo[x]) lo[x] = v; if (v > hi[x]) hi[x] = v; }
                        if (a >= b) lo[x] = hi[x] = 0;
                    }
                    else lo[x] = hi[x] = Reader.At(data, wrap, repeat, start + x * per + offset, 1, join, turn);
                    top = Math.Max(top, Math.Max(Math.Abs(lo[x]), Math.Abs(hi[x])));
                }
            }

            float lane = (float)height / sides.Length, scale = (float)((lane / 2 - (sides.Length == 1 ? 10 : 6) * Px) / top);
            using (var grid = new Pen(Theme.Grid))
            using (var dashed = new Pen(Theme.Grid) { DashStyle = DashStyle.Dash })
                for (int c = 0; c < sides.Length; c++)
                {
                    float mid = lane * (c + .5f);
                    g.DrawLine(grid, 0, mid, width, mid);
                    g.DrawLine(dashed, 0, mid - scale, width, mid - scale);
                    g.DrawLine(dashed, 0, mid + scale, width, mid + scale);
                }
            if (loopLength > 0 && !loopView)
            {
                float a = (float)((loopStart - start) / per), b = (float)((loopStart + loopLength - start) / per);
                using (var fill = new SolidBrush(Color.FromArgb(28, Theme.Loop))) g.FillRectangle(fill, a, 0, Math.Max(1, b - a), height);
                using (var pen = new Pen(Theme.Loop, Px)) { g.DrawLine(pen, a, 0, a, height); g.DrawLine(pen, b - Px, 0, b - Px, height); }
            }
            for (int c = 0; c < sides.Length; c++) DrawSide(g, sides[c], start, count, per, low[c], high[c], lane * (c + .5f), scale);
        }

        void DrawSide(Graphics g, float[] data, int start, int count, double per, double[] lo, double[] hi, float mid, float scale)
        {
            int width = lo.Length;
            g.SmoothingMode = SmoothingMode.None;
            using (var pen = new Pen(Theme.Wave, 1.5f * Px))
            {
                if (per > 2)
                {
                    for (int x = 0; x < width; x++) g.DrawLine(pen, x, mid - (float)hi[x] * scale, x, mid - (float)lo[x] * scale + 1);
                }
                else if (width > 1)
                {
                    if (join != Join.Steps) g.SmoothingMode = SmoothingMode.AntiAlias;
                    var points = new List<PointF>();
                    for (int x = 0; x < width; x++)
                    {
                        // A step has to be drawn as a vertical edge, not a slope to the next pixel.
                        if (join == Join.Steps && x > 0 && hi[x] != hi[x - 1]) points.Add(new PointF(x, mid - (float)hi[x - 1] * scale));
                        points.Add(new PointF(x, mid - (float)hi[x] * scale));
                    }
                    g.DrawLines(pen, points.ToArray());
                }
            }
            if (1 / per >= 5 * Px)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float r = 2.5f * Px;
                using (var dot = new SolidBrush(Color.White))
                    for (int i = 0; i < count; i++)
                        g.FillEllipse(dot, (float)(i / per) - r, mid - data[start + i] * scale - r, 2 * r, 2 * r);
            }
        }
    }

    /// <summary>The envelope as five points joined by four segments. Three of the points can be dragged freely, the hold point only up and down.</summary>
    public class EnvelopeView : Canvas
    {
        readonly Envelope env;
        int drag = -1, hover = -1;
        public event EventHandler Edited;

        public EnvelopeView(Envelope env) { this.env = env; }

        // Times use a cube scale, so that both 5 ms and 10 s are easy to set.
        public static double ToScale(double time, double max) { return Math.Pow(Math.Max(0, Math.Min(1, time / max)), 1 / 3.0); }
        public static double FromScale(double x, double max) { x = Math.Max(0, Math.Min(1, x)); return Math.Round(x * x * x * max, 3); }

        float Pad { get { return 14 * Px; } }
        float Inner { get { return ClientSize.Width - 2 * Pad; } }
        float Y(double level) { return (float)(Pad + (1 - level) * (ClientSize.Height - 2 * Pad)); }

        PointF[] Points()
        {
            float x0 = Pad, x1 = x0 + (float)(Inner * .25 * ToScale(env.A, Envelope.MaxA)), x2 = x1 + (float)(Inner * .32 * ToScale(env.D, Envelope.MaxD)),
                x3 = x2 + Inner * .13f, x4 = x3 + (float)(Inner * .30 * ToScale(env.R, Envelope.MaxR));
            return new[] { new PointF(x0, Y(0)), new PointF(x1, Y(1)), new PointF(x2, Y(env.S)), new PointF(x3, Y(env.S)), new PointF(x4, Y(0)) };
        }

        int Hit(Point m)
        {
            PointF[] p = Points();
            int best = -1; double near = 14 * Px;
            for (int i = 1; i < 5; i++)
            {
                double d = Math.Sqrt((p[i].X - m.X) * (p[i].X - m.X) + (p[i].Y - m.Y) * (p[i].Y - m.Y));
                if (d <= near) { near = d; best = i; }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) drag = Hit(e.Location); Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = -1; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag < 0)
            {
                int h = Hit(e.Location);
                if (h != hover) { hover = h; Cursor = h < 0 ? Cursors.Default : h == 3 ? Cursors.SizeNS : h == 2 ? Cursors.SizeAll : Cursors.SizeWE; Invalidate(); }
                return;
            }
            PointF[] p = Points();
            double level = 1 - (e.Y - Pad) / (ClientSize.Height - 2 * Pad);
            if (drag == 1) env.A = FromScale((e.X - p[0].X) / (Inner * .25), Envelope.MaxA);
            if (drag == 2) env.D = FromScale((e.X - p[1].X) / (Inner * .32), Envelope.MaxD);
            if (drag == 2 || drag == 3) env.S = Math.Round(Math.Max(0, Math.Min(1, level)), 2);
            if (drag == 4) env.R = FromScale((e.X - p[3].X) / (Inner * .30), Envelope.MaxR);
            Invalidate();
            if (Edited != null) Edited(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] p = Points();
            using (var grid = new Pen(Theme.Grid)) { g.DrawLine(grid, Pad, Y(0), Pad + Inner, Y(0)); g.DrawLine(grid, Pad, Y(1), Pad + Inner, Y(1)); }
            var line = new List<PointF> { p[0], p[1] };
            AddFall(line, p[1], p[2], 1, env.S);
            line.Add(p[3]);
            AddFall(line, p[3], p[4], env.S, 0);
            using (var fill = new SolidBrush(Color.FromArgb(30, Theme.Env))) g.FillPolygon(fill, line.ToArray());
            using (var pen = new Pen(Theme.Env, 2 * Px) { LineJoin = LineJoin.Round }) g.DrawLines(pen, line.ToArray());
            for (int i = 0; i < 5; i++)
            {
                float r = (i == 0 ? 3 : i == drag || i == hover ? 7 : 5) * Px;
                using (var b = new SolidBrush(i == drag || i == hover ? Color.White : Theme.Env)) g.FillEllipse(b, p[i].X - r, p[i].Y - r, 2 * r, 2 * r);
            }
        }

        void AddFall(List<PointF> line, PointF a, PointF b, double from, double to)
        {
            if (env.Curved)
                for (int i = 1; i < 40; i++)
                {
                    double t = i / 40.0;
                    line.Add(new PointF(a.X + (b.X - a.X) * (float)t, Y(to + (from - to) * env.Fall(t))));
                }
            line.Add(b);
        }
    }

    /// <summary>Small on-screen piano that also shows what is being played.</summary>
    public class Piano : Canvas
    {
        const int Low = 36, High = 96;
        readonly Engine engine;
        readonly bool[] shown = new bool[128];
        int mouse = -1;
        public int Root = 60;

        public Piano(Engine engine) { this.engine = engine; }

        static bool Black(int n) { n %= 12; return n == 1 || n == 3 || n == 6 || n == 8 || n == 10; }
        static int Whites(int n) { int c = 0; for (int i = Low; i < n; i++) if (!Black(i)) c++; return c; }

        RectangleF Key(int n)
        {
            float w = (float)ClientSize.Width / Whites(High + 1), x = Whites(n) * w;
            return Black(n) ? new RectangleF(x - w * .3f, 0, w * .6f, ClientSize.Height * .6f) : new RectangleF(x, 0, w, ClientSize.Height);
        }

        int At(Point p)
        {
            for (int n = Low; n <= High; n++) if (Black(n) && Key(n).Contains(p)) return n;
            for (int n = Low; n <= High; n++) if (!Black(n) && Key(n).Contains(p)) return n;
            return -1;
        }

        void Play(int n)
        {
            if (n == mouse) return;
            if (mouse >= 0) engine.NoteOff(mouse);
            mouse = n;
            if (n >= 0) engine.NoteOn(n, 1);
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Play(At(e.Location)); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (mouse >= 0) Play(At(e.Location)); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Play(-1); base.OnMouseUp(e); }

        public void Poll()
        {
            bool changed = false;
            for (int n = Low; n <= High; n++) if (shown[n] != engine.IsDown(n)) { shown[n] = !shown[n]; changed = true; }
            if (changed) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var edge = new Pen(Color.FromArgb(90, 90, 95)))
            using (var white = new SolidBrush(Color.FromArgb(215, 215, 215)))
            using (var black = new SolidBrush(Color.FromArgb(25, 25, 27)))
            using (var lit = new SolidBrush(Theme.Wave))
            using (var root = new SolidBrush(Theme.Env))
                for (int pass = 0; pass < 2; pass++)
                    for (int n = Low; n <= High; n++)
                    {
                        if (Black(n) != (pass == 1)) continue;
                        RectangleF r = Key(n);
                        g.FillRectangle(shown[n] ? lit : pass == 1 ? black : white, r);
                        if (pass == 0) g.DrawRectangle(edge, r.X, r.Y, r.Width, r.Height - 1);
                        if (n % 12 == 0)
                            TextRenderer.DrawText(g, Wave.NoteName(n), Font, new Rectangle((int)r.X - 10, (int)(r.Bottom - Font.Height - 2), (int)r.Width + 20, Font.Height), Color.FromArgb(60, 60, 60), TextFormatFlags.HorizontalCenter);
                        if (n == Root) g.FillRectangle(root, r.X + 2, r.Bottom - 3 * Px, r.Width - 3, 3 * Px);
                    }
        }
    }
}
