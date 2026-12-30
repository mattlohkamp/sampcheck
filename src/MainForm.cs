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
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
// Windows' own DLLs come only from Windows' own folder, never from beside the app, which may be somewhere like Downloads.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace SampCheck
{
    public class MainForm : Form, IMessageFilter
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(IntPtr none);
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(int places);
        [DllImport("user32.dll")] static extern IntPtr LoadImage(IntPtr module, IntPtr id, int type, int width, int height, int flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        // Computer keyboard, as in a tracker: Z is C3 and Q is C4. The rows overlap.
        static readonly Keys[] Lower = { Keys.Z, Keys.S, Keys.X, Keys.D, Keys.C, Keys.V, Keys.G, Keys.B, Keys.H, Keys.N, Keys.J, Keys.M, Keys.Oemcomma, Keys.L, Keys.OemPeriod, Keys.OemSemicolon, Keys.OemQuestion };
        static readonly Keys[] Upper = { Keys.Q, Keys.D2, Keys.W, Keys.D3, Keys.E, Keys.R, Keys.D5, Keys.T, Keys.D6, Keys.Y, Keys.D7, Keys.U, Keys.I, Keys.D9, Keys.O, Keys.D0, Keys.P };

        class Slider { public TrackBar Bar; public NumericUpDown Box; public double Max; public Func<double> Get; public Action<double> Set; }

        readonly Engine engine = new Engine();
        readonly AudioOut audio;
        readonly MidiIn midi;
        readonly Dictionary<Keys, int> held = new Dictionary<Keys, int>();
        readonly List<Slider> sliders = new List<Slider>();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15 };
        readonly string settingsPath = SettingsPath();

        readonly TextBox pathBox = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
        readonly FolderTree tree = new FolderTree();
        readonly WaveView waveView = new WaveView();
        readonly EnvelopeView envView;
        readonly Piano piano;
        readonly TextBox info = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, TabStop = false };
        readonly Label title = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label playback = new Label { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(12, 0, 0, 0) };
        readonly LinkLabel updateLink = new LinkLabel { Text = "Update available", AutoSize = true, Anchor = AnchorStyles.Left, Visible = false, TabStop = false, LinkColor = Theme.Env, ActiveLinkColor = Color.White, Margin = new Padding(12, 0, 6, 0) };
        readonly ComboBox joinBox = Combo(190, "Smooth curve", "Straight lines", "Hard steps");
        readonly ComboBox viewBox = Combo(110, "Whole file", "Loop only"), loopBox = Combo(125, "No loop", "Loop section", "Loop whole file"), wayBox = Combo(95, "As saved", "Forward", "Ping-pong", "Backward");
        readonly ComboBox deviceBox = Combo(165), channelBox = Combo(60), octaveBox = Combo(50, "-5", "-4", "-3", "-2", "-1", "0", "+1", "+2", "+3", "+4", "+5");
        readonly CheckBox curveCheck = Check("Curved fades"), velocityCheck = Check("Velocity"), previewCheck = Check("Play when picked"), midiCheck = Check("MIDI in");
        readonly Label channelLabel = Text_("Channel");
        readonly NumericUpDown transposeBox = Number(-48, 48, 0, 55);
        readonly TrackBar volume = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Width = 130, AutoSize = false, Height = 24, Anchor = AnchorStyles.Left };
        string lastFile = "", error = "", wantedDevice = "";
        bool loading = true;
        const double PreviewTime = 2;
        bool useMidi, replaceC4, showHeads;
        int shift;                          // semitones added to the notes from MIDI and the computer keyboard
        bool checkDaily; DateTime lastCheck; string newest = "";
        volatile int wanted;                // counts picks, so that a load can tell when it is no longer the latest
        readonly object loadGate = new object();
        int pickedAt; bool waiting, quiet, reloaded;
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
            BackColor = Theme.Back; ForeColor = Theme.Text;
            ClientSize = new Size(1120, 760);
            MinimumSize = new Size(1000, 640);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            envView = new EnvelopeView(engine.Env);
            piano = new Piano(engine) { Margin = new Padding(0, 6, 0, 0) };
            midi = new MidiIn(engine);
            Build();
            Colour(this);
            title.Font = new Font("Segoe UI Semibold", 11f);
            info.Font = new Font("Consolas", 9f);
            status.ForeColor = playback.ForeColor = Theme.Dim;
            ResumeLayout(true);

            Wire();
            Dictionary<string, string> saved = ReadSettings();
            RefreshDevices();
            loading = false;
            Apply();
            audio = new AudioOut(engine);
            timer.Start();
            Application.AddMessageFilter(this);

            string start = open, last;
            if (start == null && saved.TryGetValue("path", out last)) start = last;
            Shown += delegate { quiet = open == null; if (open != null) Go(open); else if (!string.IsNullOrEmpty(start)) Return(start); quiet = false; tree.Focus();
                ShowUpdate();
                if (checkDaily && Math.Abs((DateTime.UtcNow - lastCheck).TotalHours) >= 24) CheckForUpdates();
            };
        }

        static ComboBox Combo(int width, params string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = width, Anchor = AnchorStyles.Left };
            c.Items.AddRange(items);
            return c;
        }
        static CheckBox Check(string text) { return new DarkCheck { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(10, 3, 3, 3) }; }
        static NumericUpDown Number(decimal min, decimal max, int places, int width)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = places, Width = width, BorderStyle = BorderStyle.FixedSingle, Anchor = AnchorStyles.Left };
        }
        static Label Text_(string text) { return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(10, 0, 3, 0) }; }
        static Button Push(string text, EventHandler click)
        {
            Button b = Theme.Button(text);
            b.Click += click;
            return b;
        }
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
            var top = Table(3, 1);
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.Controls.Add(Text_("Folder"), 0, 0);
            pathBox.Anchor = AnchorStyles.Left | AnchorStyles.Right; pathBox.Dock = DockStyle.None;
            top.Controls.Add(pathBox, 1, 0);
            top.Controls.Add(Row_(Push("Go", delegate { Go(pathBox.Text); }), Push("Browse...", delegate { Browse(); }), updateLink, Push("Options", (o, e) => ShowOptions((Control)o))), 2, 0);

            var header = Table(2, 1);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(title, 0, 0);
            header.Controls.Add(Row_(Text_("View"), viewBox, Text_("Between samples"), joinBox), 1, 0);

            var waveRow = Table(2, 1);
            waveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
            waveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            waveView.Margin = new Padding(0, 0, 6, 0); info.Margin = new Padding(0);
            waveRow.Controls.Add(waveView, 0, 0);
            waveRow.Controls.Add(info, 1, 0);

            var env = Table(4, 1);
            for (int i = 0; i < 4; i++) env.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            env.Controls.Add(MakeSlider("Attack (ms)", Envelope.MaxA, () => engine.Env.A, v => engine.Env.A = v), 0, 0);
            env.Controls.Add(MakeSlider("Decay (ms)", Envelope.MaxD, () => engine.Env.D, v => engine.Env.D = v), 1, 0);
            env.Controls.Add(MakeSlider("Sustain (%)", 0, () => engine.Env.S, v => engine.Env.S = v), 2, 0);
            env.Controls.Add(MakeSlider("Release (ms)", Envelope.MaxR, () => engine.Env.R, v => engine.Env.R = v), 3, 0);

            var right = Table(1, 7);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            envView.Margin = new Padding(0);
            channelBox.Items.Add("All");
            for (int i = 1; i <= 16; i++) channelBox.Items.Add(i.ToString());
            right.Controls.Add(header, 0, 0);
            right.Controls.Add(waveRow, 0, 1);
            right.Controls.Add(Row(Text_("Envelope"), curveCheck, loopBox, wayBox, Text_("Volume"), volume), 0, 2);
            right.Controls.Add(envView, 0, 3);
            right.Controls.Add(env, 0, 4);
            // What is right of the line works for the computer keyboard too. The device list gives way when the window is narrow.
            var line = new Panel { Width = 1, Height = 22, BackColor = Theme.Dim, Anchor = AnchorStyles.Left, Margin = new Padding(10, 0, 0, 0) };
            var midiRow = Table(3, 1);
            midiRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            midiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            midiRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            deviceBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            midiRow.Controls.Add(midiCheck, 0, 0);
            midiRow.Controls.Add(deviceBox, 1, 0);
            midiRow.Controls.Add(Row_(Push("Refresh", delegate { RefreshDevices(); }), channelLabel, channelBox, velocityCheck, line, Text_("Transpose"), transposeBox, Text_("Octave"), octaveBox), 2, 0);
            right.Controls.Add(midiRow, 0, 5);
            right.Controls.Add(piano, 0, 6);

            var split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(1100, 600), Margin = new Padding(0), FixedPanel = FixedPanel.Panel1 };
            split.SplitterDistance = 270; split.SplitterWidth = 6; split.TabStop = false;
            split.Panel1MinSize = 215;
            var left = Table(1, 2);
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            FlowLayoutPanel listBox = Row(previewCheck, Push("Collapse all", delegate { tree.CloseFolders(); tree.Focus(); }));
            listBox.BackColor = Theme.Panel; listBox.Margin = new Padding(0, 6, 0, 0); listBox.Padding = new Padding(0, 3, 0, 0);
            tree.Margin = new Padding(0);
            left.Controls.Add(tree, 0, 0);
            left.Controls.Add(listBox, 0, 1);
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);

            var main = Table(1, 3);
            main.Padding = new Padding(8, 6, 8, 4);
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            main.Controls.Add(top, 0, 0);
            main.Controls.Add(split, 0, 1);
            var foot = Table(2, 1);
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foot.Controls.Add(status, 0, 0);
            foot.Controls.Add(playback, 1, 0);
            main.Controls.Add(foot, 0, 2);
            Controls.Add(main);
        }

        static FlowLayoutPanel Row_(params Control[] items)
        {
            FlowLayoutPanel f = Row(items);
            f.AutoSize = true; f.AutoSizeMode = AutoSizeMode.GrowAndShrink; f.Dock = DockStyle.None; f.Anchor = AnchorStyles.Right;
            return f;
        }

        Control MakeSlider(string name, double max, Func<double> get, Action<double> set)
        {
            var s = new Slider { Max = max, Get = get, Set = set };
            s.Bar = new TrackBar { Minimum = 0, Maximum = 1000, TickStyle = TickStyle.None, SmallChange = 10, LargeChange = 50, Dock = DockStyle.Fill, AutoSize = false, Margin = new Padding(0) };
            s.Box = Number(0, max > 0 ? (decimal)(max * 1000) : 100, 0, 70);
            s.Box.Anchor = AnchorStyles.Right;
            s.Bar.Scroll += delegate { set(max > 0 ? EnvelopeView.FromScale(s.Bar.Value / 1000.0, max) : Math.Round(s.Bar.Value / 1000.0, 2)); ShowEnvelope(); };
            s.Box.ValueChanged += delegate { if (loading) return; set((double)s.Box.Value / (max > 0 ? 1000 : 100)); ShowEnvelope(); };
            sliders.Add(s);
            var t = Table(2, 2);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.Controls.Add(Text_(name), 0, 0);
            t.Controls.Add(s.Box, 1, 0);
            t.Controls.Add(s.Bar, 0, 1);
            t.SetColumnSpan(s.Bar, 2);
            return t;
        }

        static void Colour(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TextBox || c is NumericUpDown || c is ComboBox || c is Button) { c.BackColor = Theme.Field; c.ForeColor = Theme.Text; }
                else if (c is TrackBar) c.BackColor = Theme.Back;
                if (!(c is NumericUpDown)) Colour(c);
            }
        }

        void Wire()
        {
            tree.FilePicked += LoadFile;
            tree.FileChanged += path => { bool was = quiet; quiet = true; LoadFile(path); quiet = was; reloaded = true; };       // nobody picked it, so it is not played
            tree.Keys = this;
            updateLink.LinkClicked += delegate { ShowUpdateDialog(); };
            tree.Failed += message => error = message;
            tree.Renamed += (from, to) =>
            {
                if (lastFile == from) { lastFile = to; title.Text = Path.GetFileName(to); }
                else if (lastFile.StartsWith(from + "\\")) lastFile = to + lastFile.Substring(from.Length);
                if (lastFile != "") tree.Watch(lastFile);
                if (tree.SelectedNode != null && tree.SelectedNode.Tag is string) pathBox.Text = (string)tree.SelectedNode.Tag;
            };
            tree.AfterSelect += delegate { var p = tree.SelectedNode.Tag as string; if (p != null) pathBox.Text = p; };
            pathBox.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(pathBox.Text); } };
            pathBox.Enter += delegate { BeginInvoke((Action)pathBox.SelectAll); };
            envView.Edited += delegate { ShowEnvelope(); };
            EventHandler apply = delegate { Apply(); };
            joinBox.SelectedIndexChanged += apply; viewBox.SelectedIndexChanged += apply; channelBox.SelectedIndexChanged += apply;
            loopBox.SelectedIndexChanged += apply; wayBox.SelectedIndexChanged += apply;
            // Back to the list, so that the arrow keys go on browsing.
            previewCheck.Click += delegate { tree.Focus(); };
            foreach (ComboBox c in new[] { joinBox, viewBox, loopBox, wayBox, octaveBox }) c.DropDownClosed += delegate { tree.Focus(); };
            curveCheck.CheckedChanged += apply; velocityCheck.CheckedChanged += apply;
            octaveBox.SelectedIndexChanged += apply;
            transposeBox.ValueChanged += apply; volume.ValueChanged += apply;
            deviceBox.SelectedIndexChanged += delegate { if (!loading) { wantedDevice = (string)deviceBox.SelectedItem; OpenDevice(); } };
            midiCheck.CheckedChanged += delegate { if (!loading) { useMidi = midiCheck.Checked; OpenDevice(); } };
            timer.Tick += delegate
            {
                piano.Poll();
                waveView.ShowHeads(showHeads ? engine.Heads() : new List<Head>());
                if (waiting && Environment.TickCount - pickedAt > 150 && engine.Wave == null) { waiting = false; info.Text = ""; waveView.Message = "Loading..."; ShowWave(); }
                string s = StatusText(), p = (midi.Last == "" ? "" : "MIDI: " + midi.Last + "     ") + audio.Status;
                if (status.Text != s) status.Text = s;
                if (playback.Text != p) playback.Text = p;
            };
            Deactivate += delegate { ReleaseKeys(); };
            FormClosing += delegate { WriteSettings(); };
            FormClosed += delegate { timer.Stop(); midi.Dispose(); audio.Dispose(); };
        }

        /// <summary>What the app is doing, or what went wrong. How it is playing is shown on the right instead.</summary>
        string StatusText()
        {
            if (waiting && Environment.TickCount - pickedAt > 150) return "Loading " + title.Text + "...";
            if (error != "") return error;
            if (audio.Problem != "") return "No sound: " + audio.Problem;
            if (checking) return "Checking for updates...";
            if (engine.Wave == null) return "Ready";
            return reloaded ? "Reloaded " + title.Text + ", which changed on disk" : "Loaded " + title.Text;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitle(this);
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
            menu.Items.Add(new ToolStripSeparator());
            var detect = new ToolStripMenuItem("Use the detected note when the saved root is C4 and sounds wrong") { Checked = replaceC4 };
            detect.Click += delegate
            {
                replaceC4 = !replaceC4;
                Wave w = engine.Wave;
                if (w == null) return;
                engine.AllOff();
                w.ChooseRoot(replaceC4);
                ShowInfo(w);
            };
            menu.Items.Insert(menu.Items.Count - 1, detect);
            var playhead = new ToolStripMenuItem("Show the playhead in the waveform") { Checked = showHeads };
            playhead.Click += delegate { showHeads = !showHeads; };
            menu.Items.Insert(menu.Items.Count - 1, playhead);
            var daily = new ToolStripMenuItem("Check for updates every day") { Checked = checkDaily };
            daily.Click += delegate { checkDaily = !checkDaily; };
            menu.Items.Add(daily);
            menu.Items.Add(new ToolStripMenuItem("Check for updates...", null, delegate { ShowUpdateDialog(); }));
            menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            menu.Show(button, 0, button.Height);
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

        /// <summary>Reads the file in the background. Picking another one first abandons this one.</summary>
        void LoadFile(string path)
        {
            lastFile = path;
            tree.Watch(path);
            title.Text = Path.GetFileName(path);
            held.Clear();
            engine.Wave = null;
            pickedAt = Environment.TickCount; waiting = true; reloaded = false;
            int id = ++wanted;
            bool play = previewCheck.Checked && !quiet;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Wave w = null; string problem = null;
                try
                {
                    // One at a time, so that running down a folder of big files does not load them all at once.
                    lock (loadGate)
                    {
                        if (id != wanted) return;
                        w = Wave.Load(path, () => id != wanted);
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception e) { problem = e.Message.Trim(); }
                try { BeginInvoke((Action)(() => { if (id == wanted) Loaded(w, problem, play); })); }
                catch (InvalidOperationException) { }       // the window has closed
            });
        }

        void ShowInfo(Wave w)
        {
            var s = new StringBuilder();
            foreach (KeyValuePair<string, string> k in w.Info) s.AppendLine(k.Key.PadRight(14) + k.Value);
            info.Text = s.ToString();
            piano.Root = (int)Math.Round(w.Root);
            piano.Invalidate();
        }

        void Loaded(Wave w, string problem, bool play)
        {
            waiting = false;
            if (w != null) w.ChooseRoot(replaceC4);
            engine.Wave = w;
            if (w != null)
            {
                if (play) engine.Preview(PreviewTime);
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
            ShowWave();
        }

        void ShowWave() { waveView.Show(engine.Wave, engine.Join, viewBox.SelectedIndex == 1, engine.Loop, engine.Way); }

        void Apply()
        {
            if (loading) return;
            engine.Join = (Join)joinBox.SelectedIndex;
            engine.Loop = (LoopMode)loopBox.SelectedIndex;
            engine.Way = (LoopWay)wayBox.SelectedIndex;
            wayBox.Enabled = engine.Loop != LoopMode.Off;
            engine.Env.Curved = curveCheck.Checked;
            engine.Volume = (float)Math.Pow(volume.Value / 100.0, 2);
            int channel = channelBox.SelectedIndex, was = shift;
            shift = (int)transposeBox.Value + 12 * (octaveBox.SelectedIndex - 5);
            if (channel != midi.Channel || shift != was) { ReleaseKeys(); engine.AllOff(); }     // or their note-offs would be missed
            midi.Channel = channel; midi.Transpose = shift;
            midi.Velocity = velocityCheck.Checked;
            ShowWave();
            ShowEnvelope();
        }

        void ShowEnvelope()
        {
            bool was = loading;
            loading = true;
            foreach (Slider s in sliders)
            {
                double v = s.Get();
                s.Bar.Value = (int)Math.Round(1000 * (s.Max > 0 ? EnvelopeView.ToScale(v, s.Max) : v));
                s.Box.Value = Math.Max(s.Box.Minimum, Math.Min(s.Box.Maximum, (decimal)Math.Round(v * (s.Max > 0 ? 1000 : 100))));
            }
            loading = was;
            envView.Invalidate();
        }

        void RefreshDevices()
        {
            bool was = loading;
            loading = true;
            List<string> found = MidiIn.Devices();
            deviceBox.Items.Clear();
            deviceBox.Items.AddRange(found.ToArray());
            bool any = found.Count > 0;
            if (!any) deviceBox.Items.Add("No devices found");
            // If the one used before is missing, the first stands in for it.
            deviceBox.SelectedIndex = Math.Max(0, found.IndexOf(wantedDevice));
            midiCheck.Enabled = any;
            midiCheck.Checked = any && useMidi;
            loading = was;
            OpenDevice();
        }

        void OpenDevice()
        {
            bool on = midiCheck.Checked;
            deviceBox.Enabled = channelBox.Enabled = velocityCheck.Enabled = on;
            channelLabel.ForeColor = on ? Theme.Text : Theme.Off;
            string problem = midi.Open(on ? deviceBox.SelectedIndex : -1);
            error = problem == null ? "" : "MIDI input " + deviceBox.SelectedItem + ": " + problem;
        }

        void ReleaseKeys()
        {
            foreach (int note in held.Values) engine.NoteOff(note);
            held.Clear();
        }

        /// <summary>Plays notes from the computer keyboard, whichever control has focus, except while typing.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x100 && m.Msg != 0x101) return false;
            var key = (Keys)(int)((long)m.WParam & 0xFFFF);
            int note;
            if (m.Msg == 0x101)
            {
                if (!held.TryGetValue(key, out note)) return false;
                held.Remove(key);
                if (!held.ContainsValue(note)) engine.NoteOff(note);
                return true;
            }
            if (ActiveForm != this || (ModifierKeys & (Keys.Control | Keys.Alt)) != 0) return false;
            Control focus = Control.FromChildHandle(m.HWnd);
            if (focus == pathBox || tree.Renaming) return false;
            bool number = focus is NumericUpDown || (focus != null && focus.Parent is NumericUpDown);
            if (number && key == Keys.Enter) { tree.Focus(); return true; }     // leaving the box applies the value
            if (number && ((key >= Keys.D0 && key <= Keys.D9) || key == Keys.OemMinus || key == Keys.OemPeriod)) return false;

            if (key == Keys.Escape) { engine.AllOff(); return true; }
            if (key == Keys.OemMinus || key == Keys.Oemplus) { octaveBox.SelectedIndex = Math.Max(0, Math.Min(10, octaveBox.SelectedIndex + (key == Keys.Oemplus ? 1 : -1))); return true; }
            int i = Array.IndexOf(Lower, key), j = Array.IndexOf(Upper, key);
            if (i < 0 && j < 0) return false;
            // A key still down from before the last file change stays silent until it is pressed again.
            bool repeat = ((long)m.LParam & 0x40000000) != 0;
            if (!repeat && !held.ContainsKey(key))
            {
                note = (i >= 0 ? 48 + i : 60 + j) + shift;
                held[key] = note;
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

        Dictionary<string, string> ReadSettings()
        {
            var s = new Dictionary<string, string>();
            try { foreach (string line in File.ReadAllLines(settingsPath)) { int i = line.IndexOf('='); if (i > 0) s[line.Substring(0, i)] = line.Substring(i + 1); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Envelope e = engine.Env;
            e.A = Num(s, "attack", e.A, 0, Envelope.MaxA); e.D = Num(s, "decay", e.D, 0, Envelope.MaxD);
            e.S = Num(s, "sustain", e.S, 0, 1); e.R = Num(s, "release", e.R, 0, Envelope.MaxR);
            joinBox.SelectedIndex = (int)Num(s, "join", 0, 0, 2);
            viewBox.SelectedIndex = (int)Num(s, "view", 0, 0, 1);
            channelBox.SelectedIndex = (int)Num(s, "channel", 0, 0, 16);
            transposeBox.Value = (decimal)Math.Round(Num(s, "transpose", 0, -48, 48));
            volume.Value = (int)Num(s, "volume", 60, 0, 100);
            octaveBox.SelectedIndex = 5 + (int)Num(s, "octave", 0, -5, 5);
            loopBox.SelectedIndex = (int)Num(s, "loop", 1, 0, 2);
            wayBox.SelectedIndex = (int)Num(s, "looptype", 0, 0, 3);
            previewCheck.Checked = Num(s, "preview", 1, 0, 1) == 1;
            curveCheck.Checked = Num(s, "curved", 0, 0, 1) == 1;
            velocityCheck.Checked = Num(s, "velocity", 1, 0, 1) == 1;
            tree.Editable = Num(s, "editing", 1, 0, 1) == 1;
            showHeads = Num(s, "playhead", 1, 0, 1) == 1;
            replaceC4 = Num(s, "replacec4", 0, 0, 1) == 1;
            checkDaily = Num(s, "updates", 1, 0, 1) == 1;
            lastCheck = DateTime.MinValue.AddHours(Num(s, "checked", 0, 0, 50000000));      // whole hours
            s.TryGetValue("newest", out newest);
            newest = newest ?? "";
            s.TryGetValue("midi", out wantedDevice);
            wantedDevice = wantedDevice ?? "";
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
            put("curved", curveCheck.Checked ? 1 : 0); put("loop", loopBox.SelectedIndex); put("looptype", wayBox.SelectedIndex);
            put("join", joinBox.SelectedIndex); put("view", viewBox.SelectedIndex); put("volume", volume.Value); put("octave", octaveBox.SelectedIndex - 5);
            put("usemidi", useMidi ? 1 : 0); put("midi", wantedDevice); put("channel", channelBox.SelectedIndex); put("transpose", transposeBox.Value); put("velocity", velocityCheck.Checked ? 1 : 0);
            put("editing", tree.Editable ? 1 : 0);
            put("playhead", showHeads ? 1 : 0);
            put("replacec4", replaceC4 ? 1 : 0);
            put("updates", checkDaily ? 1 : 0); put("checked", lastCheck.Ticks / TimeSpan.TicksPerHour); put("newest", newest);
            put("preview", previewCheck.Checked ? 1 : 0);
            try { Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)); File.WriteAllLines(settingsPath, lines.ToArray()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
