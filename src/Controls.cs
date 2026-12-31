using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SampCheck
{
    public class Canvas : Control, IThemed
    {
        protected float Px;     // one design pixel at the current display scale
        public Canvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Dock = DockStyle.Fill;
            BackColor = Theme.Panel; ForeColor = Theme.Dim;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Px = g.DpiX / 96f;
        }

        public virtual void ApplyTheme() { BackColor = Theme.Panel; ForeColor = Theme.Dim; foreach (Control c in Controls) c.ForeColor = Theme.Text; Invalidate(); }

        /// <summary>Puts something over a corner of the picture, where there is seldom much to see.</summary>
        public void Inset(Control row, bool bottom = false, bool left = false)
        {
            row.Anchor = AnchorStyles.None; row.Cursor = Cursors.Default;
            Controls.Add(row);
            EventHandler place = delegate { int gap = (int)(3 * Px); row.Location = new Point(left ? gap : Width - row.Width - gap, bottom ? Height - row.Height - gap : gap); };
            SizeChanged += place;
            row.SizeChanged += place;
            if (row is Panel) row.Layout += delegate { Trim(row); };
        }

        // Cuts a row down to the controls in it, so that the picture shows between them and past a button's round corners.
        void Trim(Control row)
        {
            using (var shape = new GraphicsPath { FillMode = FillMode.Winding })
            {
                foreach (Control c in row.Controls)
                {
                    if (!c.Visible) continue;
                    Rectangle r = c.Bounds;
                    if (!(c is Button)) { shape.AddRectangle(r); continue; }
                    r.Inflate(-1, -1);      // Windows leaves the outermost pixels of a button empty
                    int d = (int)(8 * Px);
                    shape.AddArc(r.Left, r.Top, d, d, 180, 90); shape.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                    shape.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); shape.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                    shape.CloseFigure();
                }
                Region old = row.Region;
                row.Region = new Region(shape);
                if (old != null) old.Dispose();
            }
        }
    }

    /// <summary>A block with what the console calls its samples in pixel letters: DPCM for the NES, and BRR with a note for the SNES, which is shaded. It hops from side to side while something plays.</summary>
    public class Hopper : Canvas
    {
        const int Side = 13;        // four letters of 5 by 5, with a dot around each
        static readonly string[]
            Dpcm = { "####. ####.", "#...# #...#", "#...# ####.", "#...# #....", "####. #....", "", ".#### #...#", "#.... ##.##", "#.... #.#.#", "#.... #...#", ".#### #...#" },
            Brr = { "####. ####.", "#...# #...#", "####. ####.", "#...# #..#.", "####. #...#", "", "####. ..##.", "#...# ..#.#", "####. ..#..", "#..#. ###..", "#...# ###.." };
        static readonly int[] Across = { 0, -1, -2, -1, 0, 1, 2, 1 }, Up = { 0, 2, 3, 2, 0, 2, 3, 2 };
        bool shaded; int step;
        public Hopper() { Dock = DockStyle.None; Anchor = AnchorStyles.Left; Margin = new Padding(3, 0, 3, 0); Size = new Size(30, 29); }

        public bool Shaded { set { if (shaded != value) { shaded = value; Invalidate(); } } }

        /// <summary>Time is in milliseconds.</summary>
        public void Hop(bool playing, int time)
        {
            int now = playing ? (time & int.MaxValue) / 80 % Up.Length : 0;
            if (now != step) { step = now; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int dot = Math.Max(1, Math.Min(Width * 2 / 30, Height * 2 / 29)), unit = Math.Max(1, dot / 2), all = Side * dot;
            int x = (Width - all) / 2 + Across[step] * unit, y = Height - all - Up[step] * unit;
            string[] text = shaded ? Brr : Dpcm;
            Color body = shaded ? Color.FromArgb(112, 90, 182) : Color.FromArgb(200, 56, 44);
            using (var fill = new SolidBrush(body))
            using (var light = new SolidBrush(Color.FromArgb(166, 148, 222)))
            using (var dark = new SolidBrush(Color.FromArgb(76, 58, 136)))
            using (var ink = new SolidBrush(Color.FromArgb(255, 244, 224)))
            {
                // without its corners
                e.Graphics.FillRectangle(fill, x + dot, y, all - 2 * dot, all);
                e.Graphics.FillRectangle(fill, x, y + dot, all, all - 2 * dot);
                if (shaded) { e.Graphics.FillRectangle(light, x + dot, y, all - 2 * dot, dot); e.Graphics.FillRectangle(dark, x + dot, y + all - dot, all - 2 * dot, dot); }
                for (int r = 0; r < text.Length; r++)
                    for (int c = 0; c < text[r].Length; c++)
                        if (text[r][c] == '#') e.Graphics.FillRectangle(ink, x + (c + 1) * dot, y + (r + 1) * dot, dot, dot);
            }
        }
    }

    /// <summary>Draws the wave the way the chosen playback mode would join its samples.</summary>
    public class WaveView : Canvas
    {
        Wave wave; Join join; LoopMode mode; LoopWay way;
        public string Message = "Pick a sound file on the left";

        public override void ApplyTheme() { Forget(); base.ApplyTheme(); }

        /// <summary>A different file is shown whole again. The same one, loaded again, stays where it was.</summary>
        public void Show(Wave w, Join j, LoopMode m, LoopWay l = LoopWay.Saved)
        {
            if (j == Join.CleanSteps || j == Join.Amiga) j = Join.Steps;        // drawn as what they start from
            if (w != null && w != wave)
            {
                if (w.Path != lastPath) { zoom = 1; left = 0; }
                lastPath = w.Path;
                FindPeaks(w);
            }
            wave = w; mode = m; way = l; join = j;
            if (w != null) zoom = Math.Max(1, Math.Min(zoom, MaxZoom));      // the file may be shorter than it was
            Moved();
        }

        string lastPath;
        double zoom = 1, left;      // 1 shows the whole file. Left is the sample at the left edge. Neither counts while the loop is fitted.
        bool fitLoop;
        public event Action ViewChanged;

        /// <summary>The sample at the left edge, as Keep takes it.</summary>
        public double Start { get { return left; } }

        /// <summary>Has a file that isn't loaded yet open zoomed in, as it was before.</summary>
        public void Keep(string path, double zoom, double left) { lastPath = path; this.zoom = zoom; this.left = left; }

        void Moved() { Forget(); Invalidate(); if (ViewChanged != null) ViewChanged(); }

        bool Works { get { return mode != LoopMode.Off && !wave.LoopFails; } }

        LoopMode Shown { get { return mode == LoopMode.Whole ? mode : LoopMode.Section; } }     // with looping off, a stored loop is still shown

        /// <summary>The part in view, in samples.</summary>
        public void Range(out double start, out double count)
        {
            int loopStart, loopLength;
            wave.LoopRange(Shown, out loopStart, out loopLength);
            if (fitLoop && loopLength > 0) { start = loopStart; count = loopLength; return; }
            count = wave.Data.Length / zoom;
            start = Math.Max(0, Math.Min(wave.Data.Length - count, left));
            // Whole pixels at a time, or the peaks would flicker as they move.
            double per = count / Math.Max(1, ClientSize.Width);
            if (per > 2) start = Math.Min(Math.Round(start / per) * per, wave.Data.Length - count);
        }

        /// <summary>Whether the loop fills the view, if the file has one.</summary>
        public bool FitLoop { get { return fitLoop; } set { fitLoop = value; zoom = 1; left = 0; Moved(); } }

        /// <summary>1 is the whole file.</summary>
        public double Zoom
        {
            get { double start, count; if (wave == null) return zoom; Range(out start, out count); return wave.Data.Length / count; }
        }

        // Until samples are 40 pixels apart, and always at least 8 times.
        double MaxZoom { get { return Math.Max(8, wave.Data.Length * 40.0 * Px / Math.Max(1, ClientSize.Width)); } }

        /// <summary>Zooms, keeping the sample at this pixel where it is.</summary>
        public void ZoomTo(double to, double x)
        {
            if (wave == null) return;
            double start, count, now = Zoom;
            if (to > now && now >= MaxZoom) return;
            Range(out start, out count);
            double at = start + x * count / Math.Max(1, ClientSize.Width);
            fitLoop = false;
            zoom = to < 1.01 ? 1 : Math.Min(MaxZoom, to);
            count = wave.Data.Length / zoom;
            left = Math.Max(0, Math.Min(wave.Data.Length - count, at - x * count / Math.Max(1, ClientSize.Width)));
            Moved();
        }

        /// <summary>Puts this sample at the left edge, or as near as it goes.</summary>
        public void PanTo(double start)
        {
            if (wave == null || Zoom <= 1 || (fitLoop && Zoom != zoom)) return;
            left = Math.Max(0, Math.Min(wave.Data.Length - wave.Data.Length / zoom, start));
            Moved();
        }

        /// <summary>The mouse wheel: up and down zooms, sideways pans. A notch is 120.</summary>
        public void Wheel(int delta, int x, bool sideways)
        {
            if (wave == null) return;
            double start, count;
            Range(out start, out count);
            if (sideways) PanTo(start + count * delta / 1200); else ZoomTo(Zoom * Math.Pow(1.25, delta / 120.0), x);
        }

        int dragFrom = -1; double dragStart;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (wave == null || (e.Button != MouseButtons.Left && e.Button != MouseButtons.Middle)) return;
            double count;
            Range(out dragStart, out count);
            dragFrom = e.X;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = wave != null && !fitLoop && Zoom > 1 ? Cursors.SizeWE : Cursors.Default;
            if (dragFrom >= 0 && wave != null) PanTo(dragStart - (e.X - dragFrom) * (wave.Data.Length / Zoom) / Math.Max(1, ClientSize.Width));
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragFrom = -1; }

        // The lowest and highest of every 256 samples, so that a long file does not have to be read through each time the view moves.
        const int Block = 256;
        float[][] lows, highs;

        void FindPeaks(Wave w)
        {
            float[][] sides = w.Right == null ? new[] { w.Data } : new[] { w.Data, w.Right };
            lows = new float[sides.Length][]; highs = new float[sides.Length][];
            for (int c = 0; c < sides.Length; c++)
            {
                float[] data = sides[c], lo = lows[c] = new float[data.Length / Block], hi = highs[c] = new float[data.Length / Block];
                for (int b = 0; b < lo.Length; b++)
                {
                    float min = data[b * Block], max = min;
                    for (int i = b * Block + 1; i < (b + 1) * Block; i++) { float v = data[i]; if (v < min) min = v; if (v > max) max = v; }
                    lo[b] = min; hi[b] = max;
                }
            }
        }

        // From a up to but not including b.
        void Peaks(float[] data, int side, int a, int b, out double min, out double max)
        {
            min = double.MaxValue; max = double.MinValue;
            for (int i = a; i < b; )
                if (i % Block == 0 && i + Block <= b)
                {
                    min = Math.Min(min, lows[side][i / Block]); max = Math.Max(max, highs[side][i / Block]);
                    i += Block;
                }
                else { double v = data[i++]; if (v < min) min = v; if (v > max) max = v; }
            if (a >= b) min = max = 0;
        }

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
                    using (var pen = new Pen(Color.FromArgb(90 + (int)(165 * Math.Max(0, Math.Min(1, h.Level))), Theme.Strong), 1.5f * Px)) e.Graphics.DrawLine(pen, x, 0, x, ClientSize.Height);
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
            int loopStart, loopLength;
            wave.LoopRange(Shown, out loopStart, out loopLength);
            bool loopView = fitLoop && loopLength > 0;
            double start, count;
            Range(out start, out count);
            double per = count / Math.Max(1, width);
            first = start; perPixel = per;
            // Show a loop as it sounds once it is going round, not its first pass, if there is nothing else in view.
            bool cyclic = loopLength > 0 && (loopView || loopLength == wave.Data.Length);
            int end = loopView ? loopStart + loopLength : wave.Data.Length;
            // Ping-pong meets itself at the ends. Forward and backward both join one end to the other, so they look the same.
            int wrap = end, repeat = 0, turn = end;
            if (cyclic)
            {
                wave.Unfold(Shown, way, out wrap, out repeat, out turn);
                if (repeat == loopLength) wrap = turn;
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
                        int a = (int)(start + x * per), b = Math.Min(end, (int)(start + (x + 1) * per) + 1);
                        Peaks(data, c, a, b, out lo[x], out hi[x]);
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
                // Its ends can be far outside the view.
                float a = (float)Math.Max(-9, Math.Min(width + 9, (loopStart - start) / per)), b = (float)Math.Max(-9, Math.Min(width + 9, (loopStart + loopLength - start) / per));
                Color ink = Works ? Theme.Loop : Theme.Dim;      // green is only for a loop that is heard
                using (var fill = new SolidBrush(Color.FromArgb(Works ? 28 : 14, ink))) g.FillRectangle(fill, a, 0, Math.Max(1, b - a), height);
                using (var pen = new Pen(ink, Px) { DashStyle = Works ? DashStyle.Solid : DashStyle.Dash }) { g.DrawLine(pen, a, 0, a, height); g.DrawLine(pen, b - Px, 0, b - Px, height); }
            }
            for (int c = 0; c < sides.Length; c++) DrawSide(g, sides[c], start, Math.Min(end, (int)Math.Ceiling(start + count) + 1), per, low[c], high[c], lane * (c + .5f), scale);
            if (wave.HasLoop && wave.LoopCount > 0 && mode != LoopMode.Whole)
            {
                double from = (loopStart - start) / per, to = (loopStart + loopLength - start) / per;
                if (from < width && to > 0) DrawCount(g, (float)Math.Min(to, width));
            }
        }

        /// <summary>A bubble with how many times the file says to play the loop, ending at this pixel, halfway up, since the corners have buttons. It is only an outline while the loop is set to do something else.</summary>
        void DrawCount(Graphics g, float right)
        {
            string text = "\u00D7" + wave.LoopCount.ToString("N0");
            bool used = Works && mode == LoopMode.Section && way == LoopWay.Saved;
            SizeF size = g.MeasureString(text, Font);
            float high = size.Height + 2 * Px, wide = Math.Max(high, size.Width + 6 * Px), x = Math.Max(1, right - wide - 4 * Px), y = (ClientSize.Height - high) / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = new GraphicsPath())
            using (var fill = new SolidBrush(used ? Theme.Loop : Theme.Panel))
            using (var edge = new Pen(Works ? Theme.Loop : Theme.Dim, Px))
            using (var ink = new SolidBrush(used ? Theme.Panel : Works ? Theme.Loop : Theme.Dim))
            using (var middle = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                shape.AddArc(x, y, high, high, 90, 180);
                shape.AddArc(x + wide - high, y, high, high, 270, 180);
                shape.CloseFigure();
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
                g.DrawString(text, Font, ink, new RectangleF(x, y, wide, high), middle);
            }
        }

        void DrawSide(Graphics g, float[] data, double start, int end, double per, double[] lo, double[] hi, float mid, float scale)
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
                using (var dot = new SolidBrush(Theme.Strong))
                    for (int i = (int)start; i < end; i++)
                        g.FillEllipse(dot, (float)((i - start) / per) - r, mid - data[i] * scale - r, 2 * r, 2 * r);
            }
        }
    }

    /// <summary>The envelope as five points joined by four segments. Three of the points can be dragged freely, the hold point only up and down. The hollow dots bend the lines, and a right click straightens one again.</summary>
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
        /// <summary>The volume, from 0 to 1. It is how high the attack goes, and the rest goes down from there.</summary>
        public double Volume = 1;

        float Y(double level) { return (float)(Pad + (1 - level) * (ClientSize.Height - 2 * Pad)); }

        PointF[] Points()
        {
            float x0 = Pad, x1 = x0 + (float)(Inner * .25 * ToScale(env.A, Envelope.MaxA)), x2 = x1 + (float)(Inner * .32 * ToScale(env.D, Envelope.MaxD)),
                x3 = x2 + Inner * .13f, x4 = x3 + (float)(Inner * .30 * ToScale(env.R, Envelope.MaxR));
            return new[] { new PointF(x0, Y(0)), new PointF(x1, Y(Volume)), new PointF(x2, Y(Volume * env.S)), new PointF(x3, Y(Volume * env.S)), new PointF(x4, Y(0)) };
        }

        struct Line { public Curve Curve; public PointF A, B; public double From, To; }

        // The three lines that can bend, by number: attack, decay and release.
        Line[] Lines(PointF[] p)
        {
            return new[]
            {
                new Line { Curve = env.Attack, A = p[0], B = p[1], From = 0, To = 1 },
                new Line { Curve = env.Decay, A = p[1], B = p[2], From = 1, To = env.S },
                new Line { Curve = env.Release, A = p[3], B = p[4], From = env.S, To = 0 }
            };
        }

        // The dot in the middle of a line, which bends it.
        PointF Dot(Line l) { return new PointF((l.A.X + l.B.X) / 2, l.A.Y + (l.B.Y - l.A.Y) * (float)l.Curve.Middle); }

        // Not on a line that takes no time, is nearly level, or has no room between its points. A quick attack is narrow but tall, so it has one.
        bool HasDot(Line l)
        {
            float wide = l.B.X - l.A.X, high = Math.Abs(l.B.Y - l.A.Y);
            return wide > 2 * Px && high > 8 * Px && wide * wide + high * high > 400 * Px * Px;
        }

        // The points are 1 to 4. The dots are 10 for the attack, 11 for the decay and 12 for the release.
        int Hit(Point m, bool dotsOnly = false)
        {
            PointF[] p = Points();
            int best = -1; double near = 14 * Px;
            Action<int, PointF> look = (i, at) =>
            {
                double d = Math.Sqrt((at.X - m.X) * (at.X - m.X) + (at.Y - m.Y) * (at.Y - m.Y));
                if (d < near) { near = d; best = i; }
            };
            for (int i = 4; i > 0 && !dotsOnly; i--) look(i, p[i]);
            Line[] lines = Lines(p);
            for (int i = 0; i < 3; i++) if (HasDot(lines[i])) look(10 + i, Dot(lines[i]));
            return best;
        }

        float grab, grabX;      // how far down and right of the mouse the point or dot is that it took hold of, so that it doesn't jump
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int hit = Hit(e.Location, e.Button == MouseButtons.Right);      // a dot can be right beside a point, which has no use for that button
            if (e.Button == MouseButtons.Left)
            {
                drag = hit;
                PointF[] p = Points();
                if (hit > 0) { PointF at = hit >= 10 ? Dot(Lines(p)[hit - 10]) : p[hit]; grab = at.Y - e.Y; grabX = at.X - e.X; }
            }
            if (e.Button == MouseButtons.Right && hit >= 10 && drag < 0)
            {
                Lines(Points())[hit - 10].Curve.Tension = 0;
                if (Edited != null) Edited(this, EventArgs.Empty);
            }
            Invalidate();
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { drag = -1; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag < 0)
            {
                int h = Hit(e.Location);
                if (h != hover) { hover = h; Cursor = h < 0 ? Cursors.Default : h == 3 || h >= 10 ? Cursors.SizeNS : h <= 2 ? Cursors.SizeAll : Cursors.SizeWE; Invalidate(); }
                return;
            }
            PointF[] p = Points();
            double level = 1 - (e.Y + grab - Pad) / (ClientSize.Height - 2 * Pad);
            level = Math.Max(0, Math.Min(1, level));
            if (drag == 1) { env.A = FromScale((e.X + grabX - p[0].X) / (Inner * .25), Envelope.MaxA); Volume = Math.Round(level, 2); }
            if (drag == 2) env.D = FromScale((e.X + grabX - p[1].X) / (Inner * .32), Envelope.MaxD);
            if ((drag == 2 || drag == 3) && Volume > 0) env.S = Math.Round(Math.Min(1, level / Volume), 2);
            if (drag == 4) env.R = FromScale((e.X + grabX - p[3].X) / (Inner * .30), Envelope.MaxR);
            if (drag >= 10)
            {
                Line l = Lines(p)[drag - 10];
                if (HasDot(l)) l.Curve.Middle = (e.Y + grab - l.A.Y) / (l.B.Y - l.A.Y);
            }
            Invalidate();
            if (Edited != null) Edited(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] p = Points();
            using (var grid = new Pen(Theme.Grid)) { g.DrawLine(grid, Pad, Y(0), Pad + Inner, Y(0)); g.DrawLine(grid, Pad, Y(1), Pad + Inner, Y(1)); }
            Line[] lines = Lines(p);
            using (var line = new GraphicsPath())
            {
                foreach (Line l in lines)       // the path joins them itself, which draws the sustain
                {
                    int steps = l.Curve.Tension == 0 ? 1 : Math.Max(1, (int)(l.B.X - l.A.X));
                    var at = new PointF[steps + 1];
                    for (int i = 0; i <= steps; i++) at[i] = new PointF(l.A.X + (l.B.X - l.A.X) * i / steps, l.A.Y + (l.B.Y - l.A.Y) * (float)l.Curve.Rise((double)i / steps));
                    line.AddLines(at);
                }
                using (var fill = new SolidBrush(Color.FromArgb(30, Theme.Env))) g.FillPath(fill, line);
                using (var pen = new Pen(Theme.Env, 2 * Px) { LineJoin = LineJoin.Round }) g.DrawPath(pen, line);
            }
            for (int i = 0; i < 3; i++)
            {
                if (!HasDot(lines[i])) continue;
                PointF at = Dot(lines[i]);
                bool lit = drag == 10 + i || hover == 10 + i;
                float r = (lit ? 5 : 4) * Px;
                using (var fill = new SolidBrush(lit ? Theme.Strong : Theme.Panel)) g.FillEllipse(fill, at.X - r, at.Y - r, 2 * r, 2 * r);
                using (var edge = new Pen(Theme.Env, 1.5f * Px)) g.DrawEllipse(edge, at.X - r, at.Y - r, 2 * r, 2 * r);
            }
            for (int i = 0; i < 5; i++)
            {
                float r = (i == 0 ? 3 : i == drag || i == hover ? 7 : 5) * Px;
                using (var b = new SolidBrush(i == drag || i == hover ? Theme.Strong : Theme.Env)) g.FillEllipse(b, p[i].X - r, p[i].Y - r, 2 * r, 2 * r);
            }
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
            int was = mouse;
            mouse = n;
            if (n >= 0) engine.NoteOn(n, 1);        // before the other ends, so that it can slide
            if (was >= 0) engine.NoteOff(was);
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
            using (var white = new SolidBrush(Theme.Dark ? Color.FromArgb(215, 215, 215) : Color.White))       // it is a piano, whatever the theme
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
