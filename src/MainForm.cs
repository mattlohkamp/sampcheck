using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("SampCheck")]
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
// Windows' own DLLs come only from Windows' own folder, never from beside the app, which may be somewhere like Downloads.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace SampCheck
{
    public class MainForm : Form, IMessageFilter, IThemed
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(IntPtr none);
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(int places);
        [DllImport("user32.dll")] static extern IntPtr LoadImage(IntPtr module, IntPtr id, int type, int width, int height, int flags);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        class Amount { public NumericUpDown Box; public double Max; public Func<double> Get; }

        readonly Engine engine = new Engine();
        readonly AudioOut audio;
        readonly MidiTurn midiTurn;
        readonly MidiIn midi;
        readonly Dictionary<int, int> held = new Dictionary<int, int>();     // from scan code to note
        readonly List<Amount> amounts = new List<Amount>();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15 };
        readonly string settingsPath = SettingsPath();

        readonly TextBox pathBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
        readonly Label pathClear = new Label { Text = "\uE8BB", TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand, Visible = false };      // an x
        readonly FolderTree tree = new FolderTree();
        readonly WaveView waveView = new WaveView();
        static readonly string[] ZoomLevels = { "Fit", "Fit loop", "125%", "150%", "175%", "200%", "400%", "800%" };
        readonly HScrollBar waveBar = new HScrollBar { Anchor = AnchorStyles.Left | AnchorStyles.Right, TabStop = false, Visible = false };
        readonly Button zoomButton, loopButton, resetButton;
        bool loopOpen;                      // the loop settings show. While they don't, the loop is the file's own.
        Panel line, listBox;
        TableLayoutPanel pane;
        SplitContainer split;               // the folder list, and everything else
        bool maximized;                     // or was before it was minimized
        readonly EnvelopeView envView;
        readonly Piano piano;
        readonly TextBox info = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, TabStop = false };
        readonly Button playButton;
        readonly Label title = new Label { UseMnemonic = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label status = new Label { UseMnemonic = false, Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label played = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(12, 0, 0, 0) };       // the last MIDI note
        readonly Label playback = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(8, 0, 0, 0) };
        readonly LinkLabel updateLink = new LinkLabel { Text = "Update available", AutoSize = true, Anchor = AnchorStyles.Left, Visible = false, TabStop = false, Margin = new Padding(12, 0, 6, 0) };
        enum Chip { None, Snes, Nes }       // whose own samples to turn the sound into. The numbers are saved.
        class Kind
        {
            public readonly Join Join; public readonly bool Heavy; public readonly Chip Chip; readonly string name;
            public Kind(Join join, string name, bool heavy = false, Chip chip = Chip.None) { Join = join; this.name = name; Heavy = heavy; Chip = chip; }
            public override string ToString() { return Heavy ? name + " (extra CPU)" : name; }
        }
        // From the softest to the crunchiest, by ear
        static readonly Kind[] Kinds =
        {
            new Kind(Join.Smooth, "Smooth interpolation"), new Kind(Join.Gaussian, "Gaussian"), new Kind(Join.Gaussian, "Gaussian (SNES BRR)", false, Chip.Snes), new Kind(Join.Cubic, "Cubic interpolation"),
            new Kind(Join.Cosine, "Cosine interpolation"), new Kind(Join.Straight, "Straight interpolation"),
            new Kind(Join.Amiga, "Amiga style", true), new Kind(Join.CleanSteps, "Clean steps", true), new Kind(Join.Steps, "Hard steps"),
            new Kind(Join.CleanSteps, "NES DPCM", false, Chip.Nes)      // never plays above its own rate, so this takes little work
        };
        bool mono;                          // as chosen, whatever the NES makes of it
        bool heavyKinds;                    // whether the ones that take extra processing are listed
        readonly ComboBox joinBox = Combo(155);
        Wave picked;                        // the file as it is. The engine may have it as a console would.
        Chip chip;                          // which one
        bool nesMono = true;                // one note at a time for the NES, as it has one channel for samples
        NesLoop nesLoop;                    // what to make of loops for the NES
        readonly Label nesNote = new Label { UseMnemonic = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Left, Visible = false };       // beside the loop button
        readonly ChipIcon chipIcon = new ChipIcon { Visible = false };
        readonly ComboBox loopBox = Combo(105, "Loop none", "Loop section", "Loop all"), wayBox = Combo(95);
        readonly ComboBox deviceBox = Combo(165), channelBox = Combo(60), outputBox = Combo(330);
        readonly CheckBox velocityCheck = Check("Velocity"), previewCheck = Check("Play when picked"), midiCheck = Check("MIDI in");
        readonly Label channelLabel = Text_("Channel");
        readonly NumericUpDown transposeBox = Number(-48, 48, 0, 55), octaveBox = Number(-9, 9, 0, 45), glideBox = Number(0, 5000, 0, 52);
        readonly ComboBox modeBox = Combo(60, "Poly", "Mono");
        readonly Label glideLabel = Text_("Glide (ms)");
        static readonly string[] Ways = { "As saved", "Forward", "Ping-pong", "Backward" };      // as in LoopWay
        LoopWay sectionWay, wholeWay;       // the whole file has no saved way, so each keeps its own
        double volume;                      // 0 to 1, as its box shows it
        readonly ToolTip tips = Theme.Tips();
        readonly Recent recent = new Recent();
        int history = 2;                    // whether to list what was played: 0 never, 1 until the window closes, 2 always
        string lastFile = "", error = "", wantedDevice = "", outputId = "", outputName = "", outputsShown = "";
        bool loading = true;
        const double PreviewTime = 2;
        const string PlayPicture = "\uE768", StopPicture = "\uE71A";
        bool betterNames;                   // show the brand and model of MIDI devices
        bool useMidi, replaceC4, showHeads;
        int shift;                          // semitones added to the notes from MIDI and the computer keyboard
        bool checkDaily; DateTime lastCheck; string newest = "";
        volatile int wanted;                // counts picks, so that a load can tell when it is no longer the latest
        readonly object loadGate = new object();
        int pickedAt, heardAt, flashedAt; bool flashing; bool waiting, converting, quiet, reloaded, playLoaded, sounding;
        volatile bool checking;

        [STAThread]
        static void Main(string[] args)
        {
            SetDefaultDllDirectories(0x800);        // the same for the DLLs that .NET and Windows load by themselves
            // Windows keeps the current folder in use, and "SampCheck Here" starts the app in the folder it opens. So move out of it.
            string open = args.Length > 0 ? args[0] : null;
            try { if (open != null) open = Path.GetFullPath(open); } catch (Exception) { }      // the list says what is wrong with it
            Environment.CurrentDirectory = Environment.SystemDirectory;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(open));
        }

        MainForm(string open)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f);
            Text = "SampCheck";
            ClientSize = new Size(1120, 760);
            MinimumSize = new Size(1000, 640);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            envView = new EnvelopeView(engine.Env);
            piano = new Piano(engine) { Margin = new Padding(0, 6, 0, 0) };
            midi = new MidiIn(engine);
            midiTurn = new MidiTurn(delegate { if (!midi.IsOpen) TakeDevice(); }, delegate { midi.Open(-1); ClearMidiError(); });
            playButton = Icon_(PlayPicture, "Play", delegate { if (sounding) StopAll(); else engine.Preview(double.MaxValue); tree.Focus(); });
            zoomButton = Icon_("\uE71E", "Zoom", delegate { ShowZoomMenu(); });       // a magnifying glass
            loopButton = Icon_("\uE8EE", "Loop it another way", delegate
            {
                if (chip != Chip.Nes) { loopOpen = true; ShowWays(); }
                else if (engine.Wave != null && engine.Wave.Bank != null && engine.Wave.Bank.Loops) 
                {
                    // Without an attack, just the loop is the same as holding.
                    nesLoop = nesLoop == NesLoop.Once ? (engine.Wave.Bank.Attack ? NesLoop.Only : NesLoop.Hold) : nesLoop == NesLoop.Only && engine.Wave.Bank.Attack ? NesLoop.Hold : NesLoop.Once;
                    HearAs();
                }
                tree.Focus();
            });      // arrows going round
            resetButton = Icon_("\uE711", "Back to the file's own loop", delegate { ResetLoop(); tree.Focus(); });            // a cross
            playButton.Margin = new Padding(0, 1, 0, 1); playButton.Enabled = false;
            Build();
            title.Font = new Font("Segoe UI Semibold", 11f);
            title.Text = NoSample;
            title.Padding = new Padding(0, 0, Arrow, 0);
            tree.Samples = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SampCheckSamples");
            info.Font = new Font("Consolas", 9f);
            ResumeLayout(true);

            Wire();
            Dictionary<string, string> saved = ReadSettings();
            PutBack(saved);
            Theme.Apply(this);
            SystemEvents.UserPreferenceChanged += WindowsChanged;
            RefreshDevices();
            loading = false;
            Apply();
            audio = new AudioOut(engine) { Pick = outputId };
            audio.Start();
            timer.Start();
            Application.AddMessageFilter(this);

            string start = open, last;
            if (start == null && saved.TryGetValue("path", out last)) start = last;
            Shown += delegate { quiet = open == null; if (open != null) Go(open); else if (!string.IsNullOrEmpty(start)) { Return(start); PutBackViews(saved); } else if (Directory.Exists(tree.Samples)) Go(tree.Samples); quiet = false; tree.Focus();
                ShowUpdate();
                if (checkDaily && Math.Abs((DateTime.UtcNow - lastCheck).TotalHours) >= 24) CheckForUpdates();
            };
        }

        static ComboBox Combo(int width, params string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Anchor = AnchorStyles.Left };
            c.Items.AddRange(items);
            return c;
        }
        static CheckBox Check(string text) { return new ThemedCheck { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(10, 3, 3, 3) }; }
        static NumericUpDown Number(decimal min, decimal max, int places, int width)
        {
            var n = new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = places, Width = width, BorderStyle = BorderStyle.FixedSingle, Anchor = AnchorStyles.Left };
            // Tabbing to it selects the number, ready to type another. This waits until the box that was left has applied its own. A click puts the cursor where it lands.
            n.Enter += delegate { if (MouseButtons == MouseButtons.None) n.BeginInvoke((Action)(() => n.Select(0, n.Text.Length))); };
            return n;
        }
        static Label Text_(string text) { return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(10, 0, 3, 0) }; }
        static Button Push(string text, EventHandler click)
        {
            Button b = Theme.Button(text);
            b.Click += click;
            return b;
        }
        // A picture from the icon font that comes with Windows 10 and 11. The name shows when the mouse is over it.
        Button Icon_(string picture, string name, EventHandler click)
        {
            Button b = Push(picture, click);
            b.Font = new Font("Segoe MDL2 Assets", 10.5f);
            Name_(b, name);
            return b;
        }
        void Name_(Control c, string name) { c.AccessibleName = name; tips.SetToolTip(c, name); }
        static TableLayoutPanel Table(int columns, int rows)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Margin = new Padding(0) };
            if (columns == 1) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));   // or it would not shrink with the window
            return t;
        }
        static FlowLayoutPanel Row(params Control[] items)
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            f.Controls.AddRange(items);
            return f;
        }

        void Build()
        {
            Button browse = Icon_("\uED25", "Browse for a sound or folder", delegate { Browse(); });      // an open folder
            Button options = Icon_("\uE713", "Options", (o, e) => ShowOptions((Control)o));               // a gear
            var top = Table(2, 1);
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathBox.AccessibleName = "Path"; pathBox.Margin = new Padding(0, 3, 3, 3);
            pathBox.Anchor = AnchorStyles.Left | AnchorStyles.Right; pathBox.Dock = DockStyle.None;
            pathBox.ContextMenuStrip = new ContextMenuStrip();
            pathBox.ContextMenuStrip.Opening += (o, e) => { FillPathMenu((ContextMenuStrip)o); e.Cancel = false; };
            pathClear.Font = new Font("Segoe MDL2 Assets", 7.5f);
            Name_(pathClear, "Clear the path");
            pathBox.Controls.Add(pathClear);
            // Within the border, which the box draws itself.
            pathBox.SizeChanged += delegate { int wide = (int)(24 * Unit); pathClear.Bounds = new Rectangle(pathBox.Width - wide - 1, 1, wide, pathBox.Height - 2); };
            top.Controls.Add(pathBox, 0, 0);
            top.Controls.Add(Row_(browse, updateLink, options), 1, 0);

            // The waveform, its details and the envelope are one pane.
            var waveRow = Table(2, 1);
            waveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            waveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            waveView.Margin = new Padding(0); waveBar.Margin = new Padding(0, 2, 0, 0); info.Margin = new Padding(10, 10, 2, 4);
            var waveBox = Table(1, 2);
            waveBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            waveBox.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // nothing while the bar is hidden
            waveBox.Controls.Add(waveView, 0, 0);
            waveBox.Controls.Add(waveBar, 0, 1);
            waveRow.Controls.Add(waveBox, 0, 0);
            waveRow.Controls.Add(info, 1, 0);

            var env = Table(5, 1);
            for (int i = 0; i < 5; i++) env.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            env.RowStyles.Add(new RowStyle(SizeType.Percent, 100));     // or it would be taller than its place
            env.Controls.Add(MakeAmount("Attack (ms)", Envelope.MaxA, () => engine.Env.A, v => engine.Env.A = v), 0, 0);
            env.Controls.Add(MakeAmount("Decay (ms)", Envelope.MaxD, () => engine.Env.D, v => engine.Env.D = v), 1, 0);
            env.Controls.Add(MakeAmount("Sustain (%)", 0, () => engine.Env.S, v => engine.Env.S = v), 2, 0);
            env.Controls.Add(MakeAmount("Release (ms)", Envelope.MaxR, () => engine.Env.R, v => engine.Env.R = v), 3, 0);
            env.Controls.Add(MakeAmount("Volume (%)", 0, () => volume, SetVolume), 4, 0);

            var right = Table(1, 4);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));       // as high as the row above the folder list, which it lines up with
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            env.Margin = new Padding(0, 8, 0, 0);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            envView.Margin = new Padding(0);
            channelBox.Items.Add("All");
            for (int i = 1; i <= 16; i++) channelBox.Items.Add(i.ToString());
            pane = Table(1, 3);
            pane.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));        // controls go above what they are for
            pane.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            pane.Controls.Add(waveRow, 0, 0);
            pane.Controls.Add(env, 0, 1);
            pane.Controls.Add(envView, 0, 2);
            right.Controls.Add(top, 0, 0);
            right.Controls.Add(pane, 0, 1);
            Name_(loopBox, "What repeats while a note is held: nothing, the loop saved in the file, or the whole file"); Name_(wayBox, "Which way the loop goes");
            Name_(joinBox, "How the samples are joined. SNES BRR and NES DPCM also turn the sound into what the console would play. The file stays the same.");
            Name_(modeBox, "Poly plays every note you hold. Mono plays one at a time."); Name_(glideBox, "How long a note takes to slide to the next while you hold both. 0 starts each one afresh.");
            FlowLayoutPanel join = Row_(chipIcon, joinBox);
            waveView.Inset(title, false, true);
            waveView.Inset(join);
            waveView.Inset(Row_(playButton, loopButton, nesNote, loopBox, wayBox, resetButton), true, true);
            waveView.SizeChanged += delegate { FitNote(); };
            waveView.Inset(Row_(zoomButton), true);
            // The title covers no more of the waveform than it needs, and stops short of the list.
            EventHandler fit = delegate { title.Size = new Size(Math.Max(0, Math.Min(TextRenderer.MeasureText(title.Text, title.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 8 + Arrow, waveView.Width - join.Width - 12)), title.Text == "" ? 0 : join.Height); };
            title.TextChanged += fit; title.FontChanged += fit; waveView.SizeChanged += fit; join.SizeChanged += fit;
            // What is right of the line works for the computer keyboard too. The device list gives way when the window is narrow.
            line = new Panel { Width = 1, Height = 22, Anchor = AnchorStyles.Left, Margin = new Padding(3, 0, 11, 0) };      // looks as far from what is on either side
            var device = Table(3, 1);
            device.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            device.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));       // see FitDevices
            device.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            deviceBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            FlowLayoutPanel channel = Row_(Icon_("\uE72C", "Look for MIDI devices again", delegate { RefreshDevices(); }), channelLabel, channelBox, velocityCheck);
            channel.Anchor = AnchorStyles.Left;
            device.SizeChanged += delegate { FitDevices(); };
            device.Controls.Add(midiCheck, 0, 0);
            device.Controls.Add(deviceBox, 1, 0);
            device.Controls.Add(channel, 2, 0);
            FlowLayoutPanel notes = Row_(line, modeBox, glideLabel, glideBox, Text_("Transpose"), transposeBox, Text_("Octave"), octaveBox);
            var midiRow = Table(2, 2);
            midiRow.Margin = new Padding(0, 8, 0, 0);
            midiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            midiRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            midiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            midiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 0));
            midiRow.Controls.Add(device, 0, 0);
            midiRow.Controls.Add(notes, 1, 0);
            // Where they don't fit beside the MIDI settings, the ones for every note go below them.
            bool below = false;
            Padding gap = line.Margin;
            EventHandler place = delegate
            {
                if (midiRow.Width == 0) return;
                bool now = midiRow.Width < midiCheck.PreferredSize.Width + channel.PreferredSize.Width + notes.PreferredSize.Width + (below ? 1 + gap.Horizontal : 0) + 120 * Unit;
                if (now == below) return;
                below = now;
                midiRow.SuspendLayout();
                if (below) gap = line.Margin;       // as Windows has scaled it
                line.Width = below ? 0 : 1; line.Margin = below ? Padding.Empty : gap;
                midiRow.SetCellPosition(notes, new TableLayoutPanelCellPosition(below ? 0 : 1, below ? 1 : 0));
                notes.Anchor = below ? AnchorStyles.Left : AnchorStyles.Right;
                midiRow.RowStyles[0].Height = below ? 50 : 100; midiRow.RowStyles[1].Height = below ? 50 : 0;
                right.RowStyles[2].Height *= below ? 1.85f : 1 / 1.85f;
                midiRow.ResumeLayout();
                if (IsHandleCreated) BeginInvoke((Action)(() => { right.PerformLayout(); midiRow.PerformLayout(); }));      // Windows may be in the middle of placing them
            };
            midiRow.SizeChanged += place; notes.SizeChanged += place;
            right.Controls.Add(midiRow, 0, 2);
            right.Controls.Add(piano, 0, 3);

            split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(1100, 600), Margin = new Padding(0), FixedPanel = FixedPanel.Panel1 };
            split.SplitterDistance = 270; split.SplitterWidth = 6; split.TabStop = false;
            split.Panel1MinSize = 215;
            var left = Table(1, 2);
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Button collapse = Push("Collapse", delegate { tree.CloseFolders(); tree.Focus(); });
            collapse.Image = FolderTree.FolderImage(false, SystemInformation.SmallIconSize); collapse.TextImageRelation = TextImageRelation.ImageBeforeText;
            Name_(collapse, "Close all folders except the ones that lead to the loaded sound");
            collapse.AccessibleName = "Collapse";
            collapse.Anchor = AnchorStyles.Left; collapse.Margin = new Padding(8, 3, 3, 3);
            previewCheck.Anchor = AnchorStyles.Right; previewCheck.Margin = new Padding(3, 3, 8, 3);
            var listRow = Table(2, 1);
            listRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            listRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            listRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            listRow.Controls.Add(collapse, 0, 0);
            listRow.Controls.Add(previewCheck, 1, 0);
            listBox = listRow;
            tree.Margin = new Padding(0);
            left.Controls.Add(tree, 0, 1);
            left.Controls.Add(listBox, 0, 0);
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);

            var main = Table(1, 2);
            main.Padding = new Padding(8, 8, 8, 4);
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            main.Controls.Add(split, 0, 0);
            var foot = Table(4, 1);
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Controls.Add(status, 0, 0);
            foot.Controls.Add(played, 1, 0);
            foot.Controls.Add(outputBox, 2, 0);
            foot.Controls.Add(playback, 3, 0);
            outputBox.Margin = new Padding(8, 0, 0, 0); outputBox.Anchor = AnchorStyles.Right;
            Name_(outputBox, "What the sound comes out of");
            main.Controls.Add(foot, 0, 1);
            Controls.Add(main);
        }

        static FlowLayoutPanel Row_(params Control[] items)
        {
            FlowLayoutPanel f = Row(items);
            f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink; f.Dock = DockStyle.None; f.Anchor = AnchorStyles.Right;
            return f;
        }

        Control MakeAmount(string name, double max, Func<double> get, Action<double> set)
        {
            var a = new Amount { Max = max, Get = get };
            a.Box = Number(0, max > 0 ? (decimal)(max * 1000) : 100, 0, 50);
            a.Box.Anchor = AnchorStyles.Left;
            a.Box.ValueChanged += delegate { if (loading) return; set((double)a.Box.Value / (max > 0 ? 1000 : 100)); ShowEnvelope(); };
            amounts.Add(a);
            var t = Table(2, 1);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Label label = Text_(name);
            label.Margin = new Padding(3, 0, 0, 0);     // five of these have to fit in the narrowest window
            t.Controls.Add(label, 0, 0);
            t.Controls.Add(a.Box, 1, 0);
            return t;
        }

        /// <summary>The colours that the controls don't get by themselves.</summary>
        public void ApplyTheme()
        {
            status.ForeColor = played.ForeColor = playback.ForeColor = line.BackColor = Theme.Dim;
            listBox.BackColor = pane.BackColor = info.BackColor = Theme.Panel;
            updateLink.LinkColor = Theme.Env; updateLink.ActiveLinkColor = Theme.Strong;
            pathClear.ForeColor = Theme.Dim;
            playButton.ForeColor = sounding ? Theme.Env : Theme.Text;
            channelLabel.ForeColor = channelBox.Enabled ? Theme.Text : Theme.Off;
        }

        // Windows has gone light or dark, or changed its colours.
        void WindowsChanged(object sender, UserPreferenceChangedEventArgs e) { SetTheme(Theme.Choice); }

        void SetTheme(Look look)
        {
            if (!Theme.Set(look)) return;
            foreach (Form f in new System.Collections.ArrayList(Application.OpenForms)) Theme.Apply(f);
        }

        void Wire()
        {
            tree.FilePicked += LoadFile;
            title.Paint += (o, e) => PaintArrow(e.Graphics);
            title.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) ShowRecent(); };
            tree.FileChanged += path => { bool was = quiet; quiet = true; LoadFile(path); quiet = was; reloaded = true; };       // nobody picked it, so it is not played
            tree.Keys = this;
            updateLink.LinkClicked += delegate { ShowUpdateDialog(); };
            tree.Failed += message => error = message;
            tree.Renamed += (from, to) =>
            {
                recent.Rename(from, to);
                if (lastFile == from) { lastFile = to; title.Text = Path.GetFileName(to); }
                else if (lastFile.StartsWith(from + "\\")) lastFile = to + lastFile.Substring(from.Length);
                if (lastFile != "") tree.Watch(lastFile);
                if (tree.SelectedNode != null && tree.SelectedNode.Tag is string) pathBox.Text = (string)tree.SelectedNode.Tag;
            };
            tree.AfterSelect += delegate { var p = tree.SelectedNode.Tag as string; if (p != null) pathBox.Text = p; };
            pathBox.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GoTyped(pathBox.Text); } };
            pathBox.TextChanged += delegate { pathClear.Visible = pathBox.TextLength > 0; };
            // Keeps the text clear of the x. Windows forgets that when the font or the theme changes.
            EventHandler margin = delegate { if (pathBox.IsHandleCreated) SendMessage(pathBox.Handle, 0xD3, (IntPtr)2, (IntPtr)(pathClear.Width << 16)); };
            pathBox.HandleCreated += margin; pathBox.FontChanged += margin; pathClear.SizeChanged += margin; pathClear.VisibleChanged += margin;
            pathClear.MouseEnter += delegate { pathClear.ForeColor = Theme.Strong; };
            pathClear.MouseLeave += delegate { pathClear.ForeColor = Theme.Dim; };
            pathClear.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) { pathBox.Focus(); pathBox.SelectAll(); pathBox.Paste(""); } };       // Ctrl+Z brings it back
            pathBox.Enter += delegate { BeginInvoke((Action)pathBox.SelectAll); };
            envView.Edited += delegate { SetVolume(envView.Volume); ShowEnvelope(); };
            EventHandler apply = delegate { Apply(); };
            joinBox.SelectedIndexChanged += delegate
            {
                if (loading) return;
                Chip now = ((Kind)joinBox.SelectedItem).Chip;
                bool other = now != chip;
                if (other) { chip = now; ShowChip(); ShowWays(); ShowMode(); }
                Apply();
                if (other) HearAs();
            };
            channelBox.SelectedIndexChanged += apply;
            waveView.ViewChanged += ShowZoom;
            info.TextChanged += delegate { FitInfo(); };
            info.SizeChanged += delegate { FitInfo(); };
            waveBar.Scroll += (o, e) => waveView.PanTo(e.NewValue / BarScale());
            loopBox.SelectedIndexChanged += delegate { ShowWays(); Apply(); };
            wayBox.SelectedIndexChanged += delegate
            {
                if (loading) return;
                var way = (LoopWay)Array.IndexOf(Ways, (string)wayBox.SelectedItem);
                if (loopBox.SelectedIndex == (int)LoopMode.Whole) wholeWay = way; else sectionWay = way;
                Apply();
            };
            // Back to the list, so that the arrow keys go on browsing.
            previewCheck.Click += delegate { tree.Focus(); };
            foreach (ComboBox c in new[] { joinBox, loopBox, wayBox, modeBox, outputBox }) c.DropDownClosed += delegate { tree.Focus(); };
            velocityCheck.CheckedChanged += apply;
            octaveBox.ValueChanged += apply; transposeBox.ValueChanged += apply; glideBox.ValueChanged += apply;
            modeBox.SelectedIndexChanged += delegate { if (loading) return; mono = modeBox.SelectedIndex == 1; ShowMode(); Apply(); };
            outputBox.SelectedIndexChanged += delegate
            {
                var o = outputBox.SelectedItem as Output;
                if (loading || o == null || o.Id == outputId) return;
                audio.Pick = outputId = o.Id; outputName = o.Id == "" ? "" : o.Name;
            };
            deviceBox.SelectedIndexChanged += delegate { if (!loading) { wantedDevice = Device; OpenDevice(); } };
            midiCheck.CheckedChanged += delegate { if (!loading) { useMidi = midiCheck.Checked; OpenDevice(); } };
            timer.Tick += delegate
            {
                piano.Poll();
                ShowPlay();
                ShowFlash();
                waveView.ShowHeads(showHeads ? engine.Heads() : new List<Head>());
                if (waiting && Environment.TickCount - pickedAt > 150 && engine.Wave == null) { waiting = false; info.Text = ""; waveView.Message = "Loading..."; ShowWave(); }
                string s = StatusText(), n = midiTurn.Waiting ? "MIDI: in another SampCheck window" : midi.Last == "" ? "" : "MIDI: " + midi.Last, p = audio.Status;
                if (status.Text != s) status.Text = s;
                if (played.Text != n) played.Text = n;
                if (playback.Text != p) playback.Text = p;
                ShowOutputs();
            };
            Activated += delegate { midiTurn.Use(); };
            Deactivate += delegate { ReleaseKeys(); };
            FormClosing += delegate { WriteSettings(); };
            FormClosed += delegate { SystemEvents.UserPreferenceChanged -= WindowsChanged; timer.Stop(); midi.Dispose(); midiTurn.Dispose(); audio.Dispose(); };
        }

        /// <summary>Silences every note, whatever is playing it, and a file that is still loading won't play by itself.</summary>
        void StopAll() { playLoaded = false; engine.AllOff(); }

        /// <summary>The button stops while anything sounds, and plays otherwise. It stays a stop button for a moment after the end, so that a late click never starts a sound.</summary>
        void ShowPlay()
        {
            if (engine.VoiceCount > 0) heardAt = Environment.TickCount;
            bool was = sounding;
            sounding = engine.VoiceCount > 0 || (was && Environment.TickCount - heardAt < 300);
            if (sounding != was)
            {
                playButton.Text = sounding ? StopPicture : PlayPicture;
                playButton.ForeColor = sounding ? Theme.Env : Theme.Text;
                playButton.AccessibleName = sounding ? "Stop all sound (Esc)" : "Play";
                tips.SetToolTip(playButton, playButton.AccessibleName);
            }
            bool can = sounding || engine.Wave != null;
            if (playButton.Enabled != can) playButton.Enabled = can;
        }

        /// <summary>What the app is doing, or what went wrong. How it is playing is shown on the right instead.</summary>
        string StatusText()
        {
            if (waiting && Environment.TickCount - pickedAt > 150) return "Loading " + title.Text + "...";
            if (converting) return "Converting " + title.Text + " for the " + (chip == Chip.Nes ? "NES" : "SNES") + "...";
            if (error != "") return error;
            if (audio.Problem != "") return "No sound: " + audio.Problem;
            if (checking) return "Checking for updates...";
            if (engine.Wave == null) return "Ready";
            return reloaded ? "Reloaded " + title.Text + ", which changed on disk" : "Loaded " + title.Text;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.Apply(this);
        }

        // The exe's own icon (32512 is the number the compiler gives it), at the exact sizes Windows wants for the title bar and taskbar.
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            for (int big = 0; big < 2; big++)
            {
                Size s = big == 1 ? SystemInformation.IconSize : SystemInformation.SmallIconSize;
                IntPtr icon = LoadImage(GetModuleHandle(IntPtr.Zero), (IntPtr)32512, 1, s.Width, s.Height, 0);
                if (icon != IntPtr.Zero) SendMessage(Handle, 0x80, (IntPtr)big, icon);
            }
        }

        /// <summary>Goes back to where the app was last time, or as near to it as still exists.</summary>
        void Return(string path)
        {
            string near = FolderTree.Nearest(path);
            Go(near ?? path);
            if (near != null && error == "" && !File.Exists(near) && !string.Equals(near.TrimEnd('\\'), path.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) error = "No longer there: " + path;
        }

        // Windows' own menu for text boxes can't be added to, so this has its usual commands and Paste and go.
        void FillPathMenu(ContextMenuStrip menu)
        {
            if (!pathBox.Focused) { pathBox.Focus(); pathBox.SelectAll(); }
            menu.Items.Clear();
            bool some = pathBox.SelectionLength > 0;
            string copied = CopiedPath();
            Action<string, string, bool, Action> add = (text, keys, on, action) =>
                menu.Items.Add(new ToolStripMenuItem(text, null, delegate { action(); }) { ShortcutKeyDisplayString = keys, Enabled = on });
            add("Undo", "Ctrl+Z", pathBox.CanUndo, pathBox.Undo);
            menu.Items.Add(new ToolStripSeparator());
            add("Cut", "Ctrl+X", some, pathBox.Cut);
            add("Copy", "Ctrl+C", some, pathBox.Copy);
            add("Paste", "Ctrl+V", copied != "", () => pathBox.Paste(copied));
            add("Paste and go", "", copied != "", () => { pathBox.Text = copied; GoTyped(copied); });
            add("Delete", "Del", some, () => pathBox.Paste(""));
            menu.Items.Add(new ToolStripSeparator());
            add("Select all", "Ctrl+A", pathBox.TextLength > 0, pathBox.SelectAll);
        }

        /// <summary>The text on the clipboard, or the path of a file or folder that was copied in Explorer. Empty if there is neither.</summary>
        static string CopiedPath()
        {
            try
            {
                if (Clipboard.ContainsFileDropList()) return Clipboard.GetFileDropList()[0];
                return Clipboard.GetText().Trim().Split('\r', '\n')[0];
            }
            catch (ExternalException) { return ""; }        // another program is using the clipboard
        }

        void Go(string path)
        {
            error = tree.Go(path) ?? "";
            if (error == "") tree.Focus();
        }

        /// <summary>The daily look for a newer release. It only shows a link and that it is looking, and says nothing if it can't tell.</summary>
        void CheckForUpdates()
        {
            checking = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Updates u;
                try { u = Updates.Latest(); }
                catch (Exception) { return; }
                finally { checking = false; }
                try { BeginInvoke((Action)(() => Checked(u))); }
                catch (InvalidOperationException) { }       // the window has closed
            });
        }

        void Checked(Updates u) { lastCheck = DateTime.UtcNow; newest = u == null ? "" : u.Version; ShowUpdate(); }

        void ShowUpdate() { updateLink.Visible = Updates.IsNewer(newest, Updates.Current); }

        void ShowUpdateDialog()
        {
            using (var d = new UpdateDialog()) { d.Checked += Checked; d.ShowDialog(this); }
            tree.Focus();
        }

        void ShowOptions(Control button)
        {
            string exe = Application.ExecutablePath;
            bool on = ExplorerMenu.IsOn(Registry.ClassesRoot, exe);
            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("SampCheck " + Updates.Current) { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            var item = new ToolStripMenuItem("Add \"SampCheck Here\" to Explorer's right-click menu") { Checked = on };
            item.Click += delegate
            {
                try
                {
                    using (RegistryKey classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes")) ExplorerMenu.Set(classes, exe, !on);
                    ExplorerMenu.Refresh();
                    error = on && ExplorerMenu.IsOn(Registry.ClassesRoot, exe) ? "\"SampCheck Here\" was installed for everyone on this PC, so only the uninstaller can remove it" : "";
                }
                catch (Exception e) { error = "Can't change Explorer's menu: " + e.Message.Trim(); }
            };
            menu.Items.Add(item);
            var edit = new ToolStripMenuItem("Allow file editing (rename, delete and paste in the list)") { Checked = tree.Editable };
            edit.Click += delegate { tree.Editable = !tree.Editable; };
            menu.Items.Add(edit);
            var hidden = new ToolStripMenuItem("Show hidden and system folders") { Checked = tree.ShowHidden };
            hidden.Click += delegate { tree.ShowHidden = !tree.ShowHidden; };
            menu.Items.Add(hidden);
            menu.Items.Add(new ToolStripSeparator());
            var detect = new ToolStripMenuItem("Use the detected note when the saved root is C4 and sounds wrong (experimental)") { Checked = replaceC4 };
            detect.Click += delegate
            {
                replaceC4 = !replaceC4;
                if (picked == null) return;
                engine.AllOff();
                picked.ChooseRoot(replaceC4);
                if (chip == Chip.None) ShowInfo(picked); else HearAs();
            };
            menu.Items.Insert(menu.Items.Count - 1, detect);
            var playhead = new ToolStripMenuItem("Show the playhead in the waveform") { Checked = showHeads };
            playhead.Click += delegate { showHeads = !showHeads; };
            menu.Items.Insert(menu.Items.Count - 1, playhead);
            var heavy = new ToolStripMenuItem("Show interpolation that takes extra processing (Amiga style, Clean steps)") { Checked = heavyKinds };
            heavy.Click += delegate { heavyKinds = !heavyKinds; ShowKinds(engine.Join); Apply(); };
            menu.Items.Insert(menu.Items.Count - 1, heavy);
            var single = new ToolStripMenuItem("Lock NES DPCM to mono, like the real thing") { Checked = nesMono };
            single.Click += delegate { nesMono = !nesMono; ShowMode(); Apply(); };
            menu.Items.Insert(menu.Items.Count - 1, single);
            var light = new ToolStripMenuItem("Dynamic sample rate, for when high notes crackle (experimental)") { Checked = engine.Light };
            light.Click += delegate { engine.Light = !engine.Light; };
            menu.Items.Insert(menu.Items.Count - 1, light);
            var now = deviceBox.SelectedItem as MidiDevice;
            var better = new ToolStripMenuItem("Use better MIDI device names (experimental)" + (now == null || now.Better == now.Name ? "" : ", such as \"" + now.Better.Replace("&", "&&") + "\"")) { Checked = betterNames };
            better.Click += delegate { BetterNames(!betterNames); };
            menu.Items.Insert(menu.Items.Count - 1, better);
            var played = new ToolStripMenuItem("Recently played sounds");
            string[] keeps = { "Don't keep a list", "Forget the list on close", "Remember the list" };
            for (int i = keeps.Length - 1; i >= 0; i--)
            {
                int keep = i;
                played.DropDownItems.Add(new ToolStripMenuItem(keeps[i], null, delegate { KeepRecent(keep); }) { Checked = history == keep });
            }
            menu.Items.Insert(menu.Items.Count - 1, played);
            var theme = new ToolStripMenuItem("Theme");
            string[] looks = { "Same as Windows", "Light", "Dark" };
            for (int i = 0; i < looks.Length; i++)
            {
                var look = (Look)i;
                theme.DropDownItems.Add(new ToolStripMenuItem(looks[i], null, delegate { SetTheme(look); }) { Checked = Theme.Choice == look });
            }
            menu.Items.Insert(menu.Items.Count - 1, theme);
            var daily = new ToolStripMenuItem("Check for updates every day") { Checked = checkDaily };
            daily.Click += delegate { checkDaily = !checkDaily; };
            menu.Items.Add(daily);
            menu.Items.Add(new ToolStripMenuItem("Check for updates...", null, delegate { ShowUpdateDialog(); }));
            menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            menu.Show(button, 0, button.Height);
        }

        static readonly float Unit = SystemInformation.SmallIconSize.Width / 16f;      // one design pixel at the current display scale
        // How much room the title leaves for the arrow that shows it opens a list.
        static readonly int Arrow = (int)(16 * Unit);

        void PaintArrow(Graphics g)
        {
            if (recent.Paths.Length == 0 && lastFile == "") return;
            float u = Unit, x = title.Width - 10 * u, y = title.Height / 2f;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.Dim, 1.5f * u)) g.DrawLines(pen, new[] { new PointF(x - 4 * u, y - 1.5f * u), new PointF(x, y + 2.5f * u), new PointF(x + 4 * u, y - 1.5f * u) });
        }

        const string NoSample = "<no sample>";

        /// <summary>The sounds that were opened last, each with the folder it is in, and a way to close the one that is open.</summary>
        void ShowRecent()
        {
            string[] paths = recent.Paths;
            if (paths.Length == 0 && lastFile == "") return;
            var menu = new ContextMenuStrip();
            foreach (string p in paths)
            {
                string path = p;
                menu.Items.Add(new ToolStripMenuItem(Path.GetFileName(path).Replace("&", "&&"), null, delegate { OpenRecent(path); })
                    { ShortcutKeyDisplayString = Path.GetFileName(Path.GetDirectoryName(path)), ToolTipText = path, Checked = string.Equals(path, lastFile, StringComparison.OrdinalIgnoreCase) });
            }
            if (paths.Length > 0)
            {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(new ToolStripMenuItem("Clear this list", null, delegate { recent.Clear(); title.Invalidate(); }));
            }
            menu.Items.Add(new ToolStripMenuItem(NoSample, null, delegate { CloseFile(); }) { Checked = lastFile == "" });
            menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            menu.Show(title, 0, title.Height);
        }

        /// <summary>Whether to list what was played. Applies at once, to the saved list too.</summary>
        void KeepRecent(int keep)
        {
            history = keep;
            if (keep == 0) recent.Clear();
            else if (engine.Wave != null) recent.Add(lastFile);
            ShowHistory();
            WriteSettings();
        }

        void ShowHistory()
        {
            title.Cursor = Cursors.Hand;
            tips.SetToolTip(title, history == 0 ? "" : "Recently played");
            title.Invalidate();
        }

        void OpenRecent(string path)
        {
            Go(path);
            if (error != "" && !File.Exists(path)) recent.Remove(path);
        }

        /// <summary>Goes to a path that was typed or pasted. The box turns red for a moment if that can't be done.</summary>
        void GoTyped(string path)
        {
            if (path.Trim() == "") return;
            Go(path);
            if (error != "") { flashing = true; flashedAt = Environment.TickCount; ShowFlash(); }
        }

        // One slow fade, as blinking is hard on some people.
        void ShowFlash()
        {
            if (!flashing) return;
            double left = 1 - (Environment.TickCount - flashedAt) / 900.0;
            if (left <= 0) { flashing = false; pathBox.BackColor = Theme.Field; return; }
            Color red = Theme.Dark ? Color.FromArgb(176, 36, 36) : Color.FromArgb(255, 120, 110), to = Theme.Field;
            Func<int, int, int> mix = (a, b) => (int)(b + (a - b) * left);
            pathBox.BackColor = Color.FromArgb(mix(red.R, to.R), mix(red.G, to.G), mix(red.B, to.B));
        }

        void Browse()
        {
            string at = File.Exists(pathBox.Text) ? Path.GetDirectoryName(pathBox.Text) : pathBox.Text;
            try
            {
                string path = BrowseDialog.Show(Handle, at);
                if (path != null) Go(path);
            }
            catch (Exception e) { error = "Can't browse: " + e.Message.Trim(); }
        }

        /// <summary>Goes back to having no sound open.</summary>
        void CloseFile()
        {
            wanted++;       // drops one that is still loading
            lastFile = error = info.Text = "";
            tree.Watch("");
            held.Clear();
            engine.Wave = picked = null;
            waiting = converting = reloaded = playLoaded = false;
            title.Text = NoSample; title.Invalidate();
            waveView.Message = WaveView.PickOne;
            ShowWays();
            ShowWave();
            // Its folder takes over in the list, so that the same file can be picked again, and isn't opened again next time.
            TreeNode n = tree.SelectedNode;
            if (n != null && n.Parent != null && n.Tag is string && Wave.IsSound((string)n.Tag)) tree.SelectedNode = n.Parent;
            else if (Wave.IsSound(pathBox.Text)) pathBox.Text = "";
            tree.Focus();
        }

        /// <summary>Reads the file in the background. Picking another one first abandons this one.</summary>
        void LoadFile(string path)
        {
            lastFile = path;
            tree.Watch(path);
            title.Text = Path.GetFileName(path);
            held.Clear();
            engine.Wave = picked = null;
            pickedAt = Environment.TickCount; waiting = true; reloaded = false;
            int id = ++wanted;
            playLoaded = previewCheck.Checked && !quiet;
            converting = false;
            Chip pack = chip;
            NesLoop loop = nesLoop;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Wave w = null, made = null; string problem = null;
                try
                {
                    // One at a time, so that running down a folder of big files does not load them all at once.
                    lock (loadGate)
                    {
                        if (id != wanted) return;
                        w = Wave.Load(path, () => id != wanted);
                        w.ChooseRoot(replaceC4);
                        made = Pack(pack, loop, w, () => id != wanted);
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception e) { problem = e.Message.Trim(); }
                try { BeginInvoke((Action)(() => { if (id == wanted) Loaded(w, made, problem); })); }
                catch (InvalidOperationException) { }       // the window has closed
            });
        }

        void ShowInfo(Wave w)
        {
            var s = new StringBuilder();
            foreach (KeyValuePair<string, string> k in w.Info) s.AppendLine(k.Key.PadRight(14) + k.Value);
            if (w.Notes.Count > 0) s.AppendLine().AppendLine("---");
            foreach (KeyValuePair<string, string> k in w.Notes) if (k.Key != "") s.AppendLine(k.Key.PadRight(14) + k.Value); else s.AppendLine("(" + k.Value + ")");
            info.Text = s.ToString();
            piano.Root = (int)Math.Round(w.Root);
            piano.Invalidate();
        }

        // Gets the other keys ready while the sound is in use.
        void Fill(Wave w)
        {
            int id = wanted;
            if (w != null && w.Bank != null) w.Bank.Fill((int)Math.Round(w.Root), () => id != wanted);
        }

        /// <summary>The sound as a console would have it, or null for none.</summary>
        static Wave Pack(Chip chip, NesLoop loop, Wave w, Func<bool> cancelled) { return chip == Chip.Snes ? Brr.Convert(w, cancelled) : chip == Chip.Nes ? Nes.Convert(w, loop) : null; }

        void ShowChip()
        {
            chipIcon.Shaded = chip == Chip.Snes; chipIcon.Visible = chip != Chip.None;
            Name_(chipIcon, chip == Chip.Nes ? "Ricoh 2A03, the chip that makes the sound in the NES" : chip == Chip.Snes ? "Sony S-DSP, the chip that makes the sound in the SNES" : "");
        }

        /// <summary>Changes between the file as it is and as a console would have it.</summary>
        void HearAs()
        {
            if (picked == null) { if (lastFile != "" && error == "") LoadFile(lastFile); return; }       // still loading, as the other
            int id = ++wanted;
            Wave from = picked;
            if (chip == Chip.None) { Swap(from); return; }
            Chip pack = chip;
            NesLoop loop = nesLoop;
            converting = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Wave made = null; string problem = null;
                try { lock (loadGate) made = Pack(pack, loop, from, () => id != wanted); }
                catch (Exception e) { problem = e.Message.Trim(); }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (id != wanted) return;
                        converting = false;
                        if (made != null) Swap(made);
                        else error = "Can't convert " + title.Text + ": " + problem;
                    }));
                }
                catch (InvalidOperationException) { }       // the window has closed
            });
        }

        // The other version of the same sound, played like one that was picked.
        void Swap(Wave w)
        {
            converting = false;
            if (engine.Wave == w) return;
            engine.Wave = w;
            Fill(w);
            ShowInfo(w);
            ShowWays();
            ShowWave();
            if (previewCheck.Checked) engine.Preview(PreviewTime);
        }

        void Loaded(Wave w, Wave made, string problem)
        {
            waiting = false;
            picked = w;
            engine.Wave = w = made ?? w;
            Fill(w);
            if (w != null)
            {
                if (history > 0) { recent.Add(lastFile); title.Invalidate(); }
                if (playLoaded) engine.Preview(PreviewTime);
                ShowInfo(w);
                error = "";
            }
            else
            {
                info.Text = "";
                error = "Can't read " + title.Text + ": " + problem;
                waveView.Message = problem;
            }
            piano.Invalidate();
            ShowWays();
            ShowWave();
        }

        void ShowWave()
        {
            bool nes = engine.Wave != null && engine.Wave.Bank != null;
            waveView.Show(engine.Wave, engine.Join, nes ? LoopMode.Section : engine.Loop, nes ? LoopWay.Saved : engine.Way);
        }

        // The scroll bar counts in whole numbers, so a short file needs finer steps than its samples.
        double BarScale() { return Math.Max(1, Math.Min(1000, 1000000000 / engine.Wave.Data.Length)); }

        string ZoomLevel()
        {
            double zoom = waveView.Zoom;
            return waveView.FitLoop ? "Fit loop" : zoom <= 1 ? "Fit" : Math.Round(zoom * 100).ToString("#,0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>The levels to pick from. One that the mouse wheel stopped at is added at the end.</summary>
        void ShowZoomMenu()
        {
            var menu = new ContextMenuStrip();
            string now = ZoomLevel();
            var levels = new List<string>(ZoomLevels);
            if (!levels.Contains(now)) levels.Add(now);
            foreach (string l in levels)
            {
                string level = l;
                menu.Items.Add(new ToolStripMenuItem(level, null, delegate
                {
                    if (level.StartsWith("Fit")) waveView.FitLoop = level != "Fit";
                    else if (level != now) waveView.ZoomTo(double.Parse(level.TrimEnd('%'), CultureInfo.InvariantCulture) / 100, waveView.Width / 2.0);
                }) { Checked = level == now });
            }
            menu.Closed += delegate { tree.Focus(); if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            menu.Show(zoomButton, new Point(zoomButton.Width, 0), ToolStripDropDownDirection.AboveLeft);
        }

        /// <summary>Makes the zoom button's tip and the scroll bar say what the waveform shows.</summary>
        void ShowZoom()
        {
            double zoom = waveView.Zoom;
            Name_(zoomButton, "Zoom (" + ZoomLevel() + ")");
            bool pans = engine.Wave != null && zoom > 1 && !waveView.FitLoop;
            if (!pans) { waveBar.Visible = false; return; }
            double start, count, scale = BarScale();
            waveView.Range(out start, out count);
            waveBar.Maximum = (int)(engine.Wave.Data.Length * scale);
            waveBar.LargeChange = Math.Max(1, (int)(count * scale));
            waveBar.SmallChange = Math.Max(1, (int)(count * scale / 20));
            waveBar.Value = Math.Max(0, Math.Min(waveBar.Maximum, (int)(start * scale)));
            waveBar.Visible = true;
        }

        // Gives the details a scroll bar only when they don't fit.
        void FitInfo()
        {
            Size need = TextRenderer.MeasureText(info.Text.TrimEnd(), info.Font, new Size(info.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            ScrollBars bars = need.Height > info.Height ? ScrollBars.Vertical : ScrollBars.None;
            if (info.ScrollBars != bars) info.ScrollBars = bars;
        }

        /// <summary>Lists the kinds of interpolation that are turned on, and picks one. Hard steps stand in for the other steps while those are turned off.</summary>
        void ShowKinds(Join pick)
        {
            bool was = loading;
            loading = true;
            Kind[] shown = Array.FindAll(Kinds, k => heavyKinds || !k.Heavy);
            joinBox.Items.Clear();
            joinBox.Items.AddRange(shown);
            int i = Array.FindIndex(shown, k => k.Join == pick && k.Chip == chip);
            joinBox.SelectedIndex = i >= 0 ? i : Array.FindIndex(shown, k => k.Join == Join.Steps);
            loading = was;
        }

        void Apply()
        {
            if (loading) return;
            engine.Join = ((Kind)joinBox.SelectedItem).Join;
            engine.Loop = (LoopMode)loopBox.SelectedIndex;
            engine.Way = engine.Loop == LoopMode.Whole ? wholeWay : sectionWay;
            SetVolume(volume);
            int channel = channelBox.SelectedIndex, was = shift;
            shift = (int)transposeBox.Value + 12 * (int)octaveBox.Value;
            if (channel != midi.Channel || shift != was) { ReleaseKeys(); engine.AllOff(); }     // or their note-offs would be missed
            midi.Channel = channel; midi.Transpose = shift;
            midi.Velocity = velocityCheck.Checked;
            engine.Mono = mono || chip == Chip.Nes && nesMono; engine.Glide = (float)glideBox.Value / 1000;
            ShowWave();
            ShowEnvelope();
        }

        // Stops short of the zoom button.
        void FitNote()
        {
            int room = waveView.Width - playButton.Width - loopButton.Width - zoomButton.Width - 40;
            nesNote.Size = new Size(Math.Max(0, Math.Min(room, TextRenderer.MeasureText(nesNote.Text, nesNote.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 6)), loopButton.Height);
            nesNote.Visible = nesNote.Text != "" && room > 60;
        }

        /// <summary>Shows the loop settings or the button for them, and lists the ways that the chosen loop can go. "As saved" is only about the loop in the file.</summary>
        void ShowWays()
        {
            bool was = loading, whole = loopBox.SelectedIndex == (int)LoopMode.Whole;
            loading = true;
            wayBox.Items.Clear();
            foreach (string way in Ways) if (!whole || way != Ways[0]) wayBox.Items.Add(way);
            wayBox.SelectedItem = Ways[(int)(whole ? wholeWay : sectionWay)];
            // For the NES the button changes between a loop and one sample. Without a loop it only says so, and has to stay enabled, or Windows wouldn't show that.
            bool nes = chip == Chip.Nes, open = loopOpen && !nes;
            Bank bank = engine.Wave == null ? null : engine.Wave.Bank;
            ((ThemedButton)loopButton).Faded = nes && (bank == null || !bank.Loops);
            loopButton.Text = !nes || bank == null || !bank.Loops ? "\uE8EE" : bank.Once ? "\uE8ED" : nesLoop == NesLoop.Only && bank.Attack ? "\uE72C" : "\uE8EE";      // with a 1 in it for one sample, and a single arrow for just the loop
            Name_(loopButton, !nes ? "Loop it another way" : bank == null ? "In NES mode the loop is always the file's own" : bank.LoopNote);
            nesNote.Text = nes && bank != null ? bank.Made : "";
            FitNote();
            loopButton.Visible = !open;
            loopBox.Visible = resetButton.Visible = open;
            wayBox.Visible = open && loopBox.SelectedIndex != (int)LoopMode.Off;
            loading = was;
        }

        void ResetLoop()
        {
            loopOpen = false;
            sectionWay = LoopWay.Saved; wholeWay = LoopWay.Forward;
            loopBox.SelectedIndex = (int)LoopMode.Section;
            ShowWays();
            Apply();
        }

        /// <summary>Shows Poly or Mono, and the glide if there can be one, which the NES never has. It can be locked to mono too, which the row says when pointed at, as a box that is off can't.</summary>
        void ShowMode()
        {
            bool was = loading, nes = chip == Chip.Nes, only = nes && nesMono;
            loading = true;
            modeBox.SelectedIndex = mono || only ? 1 : 0;
            loading = was;
            modeBox.Enabled = !only;
            tips.SetToolTip(modeBox.Parent, only ? "The NES plays one sample at a time, so this is locked to mono. Options can unlock it" : "");
            glideLabel.Visible = glideBox.Visible = mono && !nes;
            Control.ControlCollection row = modeBox.Parent.Controls;        // Windows can swap the two the first time they show
            row.SetChildIndex(glideLabel, row.GetChildIndex(modeBox) + 1);
            row.SetChildIndex(glideBox, row.GetChildIndex(glideLabel) + 1);
        }

        void SetVolume(double v) { volume = envView.Volume = v; engine.Volume = (float)(v * v); }

        void ShowEnvelope()
        {
            bool was = loading;
            loading = true;
            foreach (Amount s in amounts)
            {
                double v = s.Get();
                s.Box.Value = Math.Max(s.Box.Minimum, Math.Min(s.Box.Maximum, (decimal)Math.Round(v * (s.Max > 0 ? 1000 : 100))));
            }
            loading = was;
            envView.Invalidate();
        }

        // The playback devices, as they come and go. One that was picked and is gone stays in the list, as it is used again once it is back.
        void ShowOutputs()
        {
            if (outputBox.DroppedDown) return;
            var list = new List<Output>();
            bool here = outputId == "";
            string normal = "";
            foreach (Output o in audio.Outputs)
            {
                if (o.Id == audio.Default) normal = o.Name;
                if (o.Id == outputId) { here = true; outputName = o.Name; }
                list.Add(o);
            }
            list.Insert(0, new Output { Id = "", Name = normal == "" ? "Windows default" : "Default: " + normal });
            if (!here) list.Add(new Output { Id = outputId, Name = (outputName == "" ? "Picked device" : outputName) + " (not connected)" });
            string all = outputId;
            foreach (Output o in list) all += "\n" + o.Id + "\t" + o.Name;
            if (all == outputsShown) return;
            outputsShown = all;
            bool was = loading;
            loading = true;
            outputBox.Items.Clear();
            outputBox.Items.AddRange(list.ToArray());
            outputBox.SelectedIndex = list.FindIndex(o => o.Id == outputId);
            int wide = outputBox.Width;
            foreach (Output o in list) wide = Math.Max(wide, TextRenderer.MeasureText(o.Name, outputBox.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 24);
            outputBox.DropDownWidth = wide;     // the whole names, even if the box itself cuts them off
            loading = was;
        }

        void RefreshDevices()
        {
            bool was = loading;
            loading = true;
            List<MidiDevice> found = MidiIn.Devices();
            foreach (MidiDevice d in found) d.Best = betterNames;
            deviceBox.Items.Clear();
            deviceBox.Items.AddRange(found.ToArray());
            bool any = found.Count > 0;
            if (!any) deviceBox.Items.Add("No devices found");
            // If the one used before is missing, the first stands in for it.
            deviceBox.SelectedIndex = Math.Max(0, found.FindIndex(d => d.Name == wantedDevice));
            FitDevices();
            midiCheck.Enabled = any;
            midiCheck.Checked = any && useMidi;
            loading = was;
            OpenDevice();
        }

        string Device { get { var d = deviceBox.SelectedItem as MidiDevice; return d == null ? "" : d.Name; } }

        // As wide as the longest name needs, within reason, and never wider than there is room for.
        void FitDevices()
        {
            int text = 0;
            foreach (object d in deviceBox.Items) text = Math.Max(text, TextRenderer.MeasureText(d.ToString(), deviceBox.Font, Size.Empty, TextFormatFlags.NoPrefix).Width);
            var row = (TableLayoutPanel)deviceBox.Parent;
            int want = text + (int)(28 * Unit), room = row.Width - row.GetControlFromPosition(0, 0).PreferredSize.Width - row.GetControlFromPosition(2, 0).PreferredSize.Width - midiCheck.Margin.Horizontal;
            deviceBox.DropDownWidth = Math.Max(want, 1);
            row.ColumnStyles[1].Width = Math.Max(60 * Unit, Math.Min(room, Math.Max(120 * Unit, Math.Min(340 * Unit, want)) + deviceBox.Margin.Horizontal));
        }

        void BetterNames(bool on)
        {
            betterNames = on;
            bool was = loading;
            loading = true;
            for (int i = 0; i < deviceBox.Items.Count; i++)
            {
                var d = deviceBox.Items[i] as MidiDevice;
                if (d == null) continue;
                d.Best = on;
                deviceBox.Items[i] = d;     // or it wouldn't look again
            }
            loading = was;
            FitDevices();
        }

        void OpenDevice()
        {
            bool on = midiCheck.Checked;
            deviceBox.Enabled = channelBox.Enabled = velocityCheck.Enabled = on;
            channelLabel.ForeColor = on ? Theme.Text : Theme.Off;
            midi.Open(-1);
            midiTurn.Want(on ? Device : null);
            if (on) TakeDevice(); else ClearMidiError();
        }

        void TakeDevice()
        {
            string problem = midi.Open(deviceBox.SelectedIndex);
            if (problem == null) ClearMidiError(); else error = MidiError + deviceBox.SelectedItem + ": " + problem;
        }

        const string MidiError = "MIDI input ";
        void ClearMidiError() { if (error.StartsWith(MidiError)) error = ""; }

        void ReleaseKeys()
        {
            foreach (int note in held.Values) engine.NoteOff(note);
            held.Clear();
        }

        /// <summary>Plays notes from the computer keyboard, whichever control has focus, except while typing.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == 0x20A || m.Msg == 0x20E)       // the wheel, up and down or sideways, wherever the focus is
            {
                var at = new Point((short)(long)m.LParam, (short)((long)m.LParam >> 16));
                if (!waveView.IsHandleCreated || WindowFromPoint(at) != waveView.Handle) return false;
                int delta = (short)((long)m.WParam >> 16);
                bool shift = m.Msg == 0x20A && (ModifierKeys & Keys.Shift) != 0;
                waveView.Wheel(shift ? -delta : delta, waveView.PointToClient(at).X, shift || m.Msg == 0x20E);
                return true;
            }
            if (m.Msg != 0x100 && m.Msg != 0x101) return false;
            var key = (Keys)(int)((long)m.WParam & 0xFFFF);
            int note, scan = NoteKeys.Scan(m.WParam, m.LParam);
            if (m.Msg == 0x101)
            {
                if (!held.TryGetValue(scan, out note)) return false;
                held.Remove(scan);
                if (!held.ContainsValue(note)) engine.NoteOff(note);
                return true;
            }
            if (ActiveForm != this || (ModifierKeys & (Keys.Control | Keys.Alt)) != 0) return false;
            Control focus = Control.FromChildHandle(m.HWnd);
            if (focus == pathBox || tree.Renaming) return false;
            bool number = focus is NumericUpDown || (focus != null && focus.Parent is NumericUpDown);
            if (number && key == Keys.Enter) { tree.Focus(); return true; }     // leaving the box applies the value
            if (number && ((key >= Keys.D0 && key <= Keys.D9) || key == Keys.OemMinus || key == Keys.OemPeriod)) return false;

            if (key == Keys.Escape) { if (!tree.StopPan()) StopAll(); return true; }
            if (scan == NoteKeys.OctaveDown || scan == NoteKeys.OctaveUp) { if (scan == NoteKeys.OctaveUp) octaveBox.UpButton(); else octaveBox.DownButton(); return true; }
            note = NoteKeys.Note(scan);
            if (note < 0) return false;
            // A key still down from before the last file change stays silent until it is pressed again.
            bool repeat = ((long)m.LParam & 0x40000000) != 0;
            if (!repeat && !held.ContainsKey(scan))
            {
                note += shift;
                held[scan] = note;
                engine.NoteOn(note, 1);
            }
            return true;
        }

        /// <summary>Beside the exe for the standalone version. In the user's AppData if it was installed, or its own folder is read-only.</summary>
        static string SettingsPath()
        {
            string home = AppDomain.CurrentDomain.BaseDirectory;
            if (!File.Exists(Path.Combine(home, "unins000.exe")))
                try
                {
                    string probe = Path.Combine(home, Path.GetRandomFileName());
                    using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                    return Path.Combine(home, "settings.txt");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SampCheck", "settings.txt");
        }

        /// <summary>Puts the window and the folder list's edge where they were last time.</summary>
        void PutBack(Dictionary<string, string> s)
        {
            string text; Rectangle place;
            s.TryGetValue("window", out text);
            if (Place.Read(text, Array.ConvertAll(Screen.AllScreens, x => x.WorkingArea), out place)) { StartPosition = FormStartPosition.Manual; Bounds = place; }
            int most = split.Width - split.SplitterWidth - split.Panel1MinSize;        // leaves some of the right side, whatever was saved
            split.SplitterDistance = (int)Num(s, "sidebar", split.SplitterDistance, split.Panel1MinSize, Math.Max(split.Panel1MinSize, most));
            maximized = Num(s, "maximized", 0, 0, 1) == 1;
            if (maximized) WindowState = FormWindowState.Maximized;
            SizeChanged += delegate { if (WindowState != FormWindowState.Minimized) maximized = WindowState == FormWindowState.Maximized; };
        }

        /// <summary>Opens the same folders as last time, scrolls back to where the list was, and has the waveform open zoomed as it was. The file itself is still loading.</summary>
        void PutBackViews(Dictionary<string, string> s)
        {
            var open = new List<string>();
            string path, top;
            for (int i = 0; s.TryGetValue("open" + i, out path); i++) open.Add(path);
            s.TryGetValue("top", out top);
            tree.PutBack(open.ToArray(), top);
            if (s.TryGetValue("path", out path) && path == lastFile && engine.Wave == null) waveView.Keep(path, Num(s, "zoom", 1, 1, 1e9), Num(s, "left", 0, 0, Wave.MaxSamples));
        }

        Dictionary<string, string> ReadSettings()
        {
            var s = new Dictionary<string, string>();
            try { foreach (string line in File.ReadAllLines(settingsPath)) { int i = line.IndexOf('='); if (i > 0) s[line.Substring(0, i)] = line.Substring(i + 1); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Envelope e = engine.Env;
            e.A = Num(s, "attack", e.A, 0, Envelope.MaxA); e.D = Num(s, "decay", e.D, 0, Envelope.MaxD);
            e.S = Num(s, "sustain", e.S, 0, 1); e.R = Num(s, "release", e.R, 0, Envelope.MaxR);
            heavyKinds = Num(s, "heavykinds", 0, 0, 1) == 1;
            nesMono = Num(s, "nesmono", 1, 0, 1) == 1;
            var join = (Join)(int)Num(s, "join", 0, 0, (int)Join.Amiga);
            chip = (Chip)(int)Num(s, "chip", 0, 0, 2); nesLoop = (NesLoop)(int)Num(s, "nesloop", 0, 0, 2);
            if (!Array.Exists(Kinds, k => k.Join == join && k.Chip == chip)) chip = Chip.None;
            ShowChip();
            ShowKinds(join);
            waveView.FitLoop = Num(s, "view", 0, 0, 1) == 1;
            channelBox.SelectedIndex = (int)Num(s, "channel", 0, 0, 16);
            transposeBox.Value = (decimal)Math.Round(Num(s, "transpose", 0, -48, 48));
            volume = Num(s, "volume", 60, 0, 100) / 100;
            octaveBox.Value = (int)Num(s, "octave", 0, -9, 9);
            mono = Num(s, "mono", 0, 0, 1) == 1; glideBox.Value = (decimal)Math.Round(Num(s, "glide", 100, 0, 5000)); ShowMode();
            loopBox.SelectedIndex = (int)Num(s, "loop", 1, 0, 2);
            sectionWay = (LoopWay)(int)Num(s, "looptype", 0, 0, 3);
            wholeWay = (LoopWay)(int)Num(s, "looptypeall", 1, 1, 3);
            loopOpen = loopBox.SelectedIndex != (int)LoopMode.Section || sectionWay != LoopWay.Saved;
            ShowWays();
            previewCheck.Checked = Num(s, "preview", 1, 0, 1) == 1;
            bool curved = Num(s, "curved", 0, 0, 1) == 1;       // before 1.2 decay and release were both curved or both straight
            e.Attack.Tension = Num(s, "attacktension", 0, -Curve.Max, Curve.Max);
            e.Decay.Tension = Num(s, "decaytension", curved ? 6.907755 : 0, -Curve.Max, Curve.Max);
            e.Release.Tension = Num(s, "releasetension", curved ? 6.907755 : 0, -Curve.Max, Curve.Max);
            velocityCheck.Checked = Num(s, "velocity", 1, 0, 1) == 1;
            tree.Editable = Num(s, "editing", 1, 0, 1) == 1;
            tree.ShowHidden = Num(s, "hidden", 0, 0, 1) == 1;
            Theme.Set((Look)(int)Num(s, "theme", 0, 0, 2));
            showHeads = Num(s, "playhead", 1, 0, 1) == 1;
            replaceC4 = Num(s, "replacec4", 0, 0, 1) == 1;
            betterNames = Num(s, "betternames", 0, 0, 1) == 1;
            engine.Light = Num(s, "dynamicrate", 0, 0, 1) == 1;
            checkDaily = Num(s, "updates", 1, 0, 1) == 1;
            lastCheck = DateTime.MinValue.AddHours(Num(s, "checked", 0, 0, 50000000));      // whole hours
            history = (int)Num(s, "history", 2, 0, 2);
            ShowHistory();
            for (int i = Recent.Most - 1; i >= 0 && history == 2; i--) { string path; if (s.TryGetValue("recent" + i, out path) && path != "") recent.Add(path); }
            s.TryGetValue("newest", out newest);
            newest = newest ?? "";
            s.TryGetValue("midi", out wantedDevice);
            wantedDevice = wantedDevice ?? "";
            s.TryGetValue("output", out outputId); s.TryGetValue("outputname", out outputName);
            outputId = outputId ?? ""; outputName = outputName ?? "";
            useMidi = Num(s, "usemidi", wantedDevice == "(none)" ? 0 : 1, 0, 1) == 1;        // 1.0 had "(none)" in the list instead
            return s;
        }

        static double Num(Dictionary<string, string> s, string key, double fallback, double min, double max)
        {
            string t; double v;
            if (!s.TryGetValue(key, out t) || !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v)) return fallback;
            return Math.Max(min, Math.Min(max, v));
        }

        void WriteSettings()
        {
            Envelope e = engine.Env;
            var lines = new List<string>();
            Action<string, object> put = (k, v) => lines.Add(k + "=" + Convert.ToString(v, CultureInfo.InvariantCulture));
            put("path", File.Exists(lastFile) ? lastFile : pathBox.Text);
            put("attack", e.A); put("decay", e.D); put("sustain", e.S); put("release", e.R);
            put("attacktension", e.Attack.Tension); put("decaytension", e.Decay.Tension); put("releasetension", e.Release.Tension);
            put("loop", loopBox.SelectedIndex); put("looptype", (int)sectionWay); put("looptypeall", (int)wholeWay);
            put("chip", (int)chip); put("nesloop", (int)nesLoop);
            put("join", (int)engine.Join); put("heavykinds", heavyKinds ? 1 : 0); put("view", waveView.FitLoop ? 1 : 0); put("volume", Math.Round(volume * 100)); put("octave", octaveBox.Value);
            put("usemidi", useMidi ? 1 : 0); put("midi", wantedDevice); put("channel", channelBox.SelectedIndex); put("transpose", transposeBox.Value); put("mono", mono ? 1 : 0); put("glide", glideBox.Value); put("velocity", velocityCheck.Checked ? 1 : 0);
            put("output", outputId); put("outputname", outputName);
            put("editing", tree.Editable ? 1 : 0);
            put("hidden", tree.ShowHidden ? 1 : 0);
            put("theme", (int)Theme.Choice);
            put("playhead", showHeads ? 1 : 0);
            put("betternames", betterNames ? 1 : 0);
            put("replacec4", replaceC4 ? 1 : 0);
            put("nesmono", nesMono ? 1 : 0);
            put("dynamicrate", engine.Light ? 1 : 0);
            put("updates", checkDaily ? 1 : 0); put("checked", lastCheck.Ticks / TimeSpan.TicksPerHour); put("newest", newest);
            put("preview", previewCheck.Checked ? 1 : 0);
            if (engine.Wave != null) { put("zoom", waveView.FitLoop ? 1 : waveView.Zoom); put("left", waveView.Start); }
            string[] open = tree.OpenFolders;
            for (int i = 0; i < Math.Min(open.Length, 100); i++) put("open" + i, open[i]);
            put("top", tree.TopPath);
            put("window", Place.Write(WindowState == FormWindowState.Normal ? Bounds : RestoreBounds)); put("maximized", maximized ? 1 : 0); put("sidebar", split.SplitterDistance);
            put("history", history);
            string[] paths = recent.Paths;
            for (int i = 0; i < paths.Length && history == 2; i++) put("recent" + i, paths[i]);
            try { Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)); File.WriteAllLines(settingsPath, lines.ToArray()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
