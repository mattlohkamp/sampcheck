using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SampCheck
{
    /// <summary>Drives, folders and sound files. Each node's Tag is its full path. Folders are read when opened, and kept up to date while open.</summary>
    public class FolderTree : TreeView, IThemed
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        public event Action<string> FilePicked;
        public event Action<string> Failed;
        public event Action<string, string> Renamed;        // old path, new path
        public event Action<string> FileChanged;            // the watched file has new contents
        public IMessageFilter Keys;
        public bool Renaming { get; private set; }
        public bool Editable = true;        // whether files can be renamed, deleted or pasted here
        /// <summary>A file or folder in the list, with what tells whether it has changed since.</summary>
        class Entry : TreeNode
        {
            public long Size; public DateTime Written;
            public bool Missing;        // it was gone at the last look
            public bool File;
            public bool Hidden;         // a hidden or system folder
            public bool Pinned;         // the samples that come with the app, above the drives
            public bool Loose;          // left out of the list but opened by its path, so it is not in order
            public Entry(string text, string path) : base(text) { Tag = path; }
        }

        /// <summary>The drives there are now, such as "C:\". This does not wake them up. A test can put its own in.</summary>
        public Func<string[]> Drives = () => Array.ConvertAll(DriveInfo.GetDrives(), d => d.Name);

        readonly System.Windows.Forms.Timer look = new System.Windows.Forms.Timer { Interval = 500 };
        bool looking, menuOpen;
        int version;        // counts the app's own changes to the list, so that an older look at the disk is not applied over them
        bool quiet;         // while the list is being rebuilt, selecting a file does not play it

        // While a mouse button is down, Windows handles this list's messages itself, past the form's key filter. So offer it the keys again here.
        // Typed letters are always dropped: they are notes, and the list would jump to the next name starting with that letter.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x102 || ((m.Msg == 0x100 || m.Msg == 0x101) && Keys != null && Keys.PreFilterMessage(ref m))) return;
            if (PanMessage(ref m)) return;
            base.WndProc(ref m);
        }

        string samples;

        /// <summary>A folder that is always at the top of the list, above the drives, for as long as it exists.</summary>
        public string Samples
        {
            get { return samples; }
            set { samples = value; ShowSamples(value != null && Directory.Exists(value)); }
        }

        void ShowSamples(bool there)
        {
            var top = Nodes.Count > 0 ? (Entry)Nodes[0] : null;
            bool shown = top != null && top.Pinned;
            if (shown == there) return;
            bool was = quiet;
            quiet = true;
            try
            {
                if (there) { Entry n = FolderNode(Path.GetFileName(samples), samples); n.Pinned = true; Nodes.Insert(0, n); }
                else { StopScans(top); top.Remove(); }
            }
            finally { quiet = was; }
        }

        // Scrolling with the middle button, as browsers do it: the further the mouse is from where it was pressed, the faster.
        // Holding it scrolls until it is let go. A click without moving goes on until the next click.
        [DllImport("user32.dll")] static extern int GetScrollPos(IntPtr h, int bar);
        readonly System.Windows.Forms.Timer panTimer = new System.Windows.Forms.Timer { Interval = 15 };
        readonly System.Diagnostics.Stopwatch panClock = new System.Diagnostics.Stopwatch();
        /// <summary>Where the mouse is. A test can put its own in.</summary>
        public Func<Point> Mouse = () => MousePosition;
        Point panFrom;
        bool panHeld, panMoved;
        double panX, panY;      // what is left to scroll, in pixels
        int panEat;             // the release of the button that ended it, which must not click anything

        public bool Panning { get { return panTimer.Enabled; } }

        bool PanMessage(ref Message m)
        {
            if (m.Msg == panEat) { panEat = 0; return true; }
            if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x207 || m.Msg == 0x209)       // left, right or middle goes down
            {
                panEat = 0;
                if (Panning) { StopPan(); panEat = m.Msg == 0x209 ? 0x208 : m.Msg + 1; return true; }
                if (m.Msg < 0x207) return false;
                if (Renaming) return true;
                panFrom = Mouse(); panHeld = true; panMoved = false; panX = panY = 0;
                Focus();
                Capture = true;
                panClock.Restart(); panTimer.Start();
                Pan();
                return true;
            }
            if (m.Msg == 0x208) { panHeld = false; if (panMoved) StopPan(); return true; }
            if (Panning && (m.Msg == 0x215 || m.Msg == 0x20A)) StopPan();       // something else took the mouse, or the wheel was turned
            return false;
        }

        /// <summary>Returns whether it was scrolling.</summary>
        public bool StopPan()
        {
            if (!Panning) return false;
            panTimer.Stop();
            Capture = false;
            Cursor.Current = Cursor;
            return true;
        }

        void Pan()
        {
            if (!panHeld && Form.ActiveForm == null) { StopPan(); return; }
            double time = Math.Min(.1, panClock.Elapsed.TotalSeconds);
            panClock.Restart();
            Point at = Mouse();
            double x = PanSpeed(at.X - panFrom.X), y = PanSpeed(at.Y - panFrom.Y);
            panMoved |= x != 0 || y != 0;
            Cursor.Current = y < 0 ? (x < 0 ? Cursors.PanNW : x > 0 ? Cursors.PanNE : Cursors.PanNorth)
                : y > 0 ? (x < 0 ? Cursors.PanSW : x > 0 ? Cursors.PanSE : Cursors.PanSouth)
                : x < 0 ? Cursors.PanWest : x > 0 ? Cursors.PanEast : Cursors.NoMove2D;
            panX = x == 0 ? 0 : panX + x * time; panY = y == 0 ? 0 : panY + y * time;
            // The list only scrolls up and down by whole lines.
            for (; Math.Abs(panY) >= ItemHeight; panY -= Math.Sign(panY) * ItemHeight) SendMessage(Handle, 0x115, (IntPtr)(panY < 0 ? 0 : 1), IntPtr.Zero);
            int across = (int)panX, was = GetScrollPos(Handle, 0);
            panX -= across;
            if (across != 0) SendMessage(Handle, 0x114, (IntPtr)((Math.Max(0, Math.Min(0x7FFF, was + across)) << 16) | 4), IntPtr.Zero);
        }

        // In pixels a second. Nothing happens close to where it began.
        static double PanSpeed(int distance)
        {
            double d = Math.Abs(distance) * 16.0 / SystemInformation.SmallIconSize.Width - 10;
            return d <= 0 ? 0 : Math.Sign(distance) * 6 * Math.Pow(d, 1.15);
        }

        public FolderTree()
        {
            BorderStyle = BorderStyle.None; Dock = DockStyle.Fill;
            HideSelection = false; ShowLines = false; FullRowSelect = true;
            ShowPlusMinus = false; ShowRootLines = false;       // the folder icons show what is open
            ShowNodeToolTips = true;
            ApplyTheme();
            foreach (string d in Drives()) AddFolder(Nodes, d, d);
            look.Tick += delegate { Look(); };
            panTimer.Tick += delegate { Pan(); };
        }

        protected override void Dispose(bool disposing) { if (disposing) { look.Dispose(); panTimer.Dispose(); } base.Dispose(disposing); if (disposing) marks.Dispose(); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ShowMarkImages(); look.Start(); }

        public void ApplyTheme()
        {
            BackColor = Theme.Panel; ForeColor = Theme.Text;
            Bitmap[] pictures = MarkImages();
            ImageList old = marks;
            marks = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = pictures[0].Size };
            marks.Images.Add(pictures[0]);      // Windows counts from 1
            marks.Images.AddRange(pictures);
            if (StateImageList == null) { StateImageList = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = pictures[0].Size }; StateImageList.Images.AddRange(pictures); }
            if (IsHandleCreated) ShowMarkImages();
            if (old != null) old.Dispose();
            BeginUpdate();
            foreach (TreeNode n in Nodes) Tint(n);
            EndUpdate();
        }

        // .NET builds the whole list again for a new StateImageList, closing folders. So that one stays, and Windows is given the new pictures directly.
        ImageList marks;
        void ShowMarkImages() { SendMessage(Handle, 0x1109, (IntPtr)2, marks.Handle); }

        // Files are in the colour of the waveform. Hidden folders and notes such as "(no sound files)" are dim. Other folders have the list's own colour.
        static void Tint(TreeNode n)
        {
            var e = n as Entry;
            if (e == null || e.Hidden) n.ForeColor = Theme.Dim;
            else if (e.File) n.ForeColor = Theme.Wave;
            foreach (TreeNode child in n.Nodes) Tint(child);
        }

        static Entry FolderNode(string text, string path)
        {
            var n = new Entry(text, path) { StateImageIndex = Closed };
            n.Nodes.Add("");    // placeholder, so the folder can be opened
            return n;
        }

        static Entry FolderNode(FileSystemInfo i)
        {
            Entry n = FolderNode(i.Name, i.FullName);
            n.Hidden = IsHidden(i);
            if (n.Hidden) n.ForeColor = Theme.Dim;
            return n;
        }

        bool showHidden;

        /// <summary>Whether hidden and system folders are listed. They can always be opened by typing their path.</summary>
        public bool ShowHidden
        {
            get { return showHidden; }
            set
            {
                if (showHidden == value) return;
                showHidden = value;
                version++;      // the next look adds them
                if (value) return;
                quiet = true;
                BeginUpdate();
                try { foreach (TreeNode drive in Nodes) RemoveHidden(drive); }
                finally { EndUpdate(); quiet = false; }
            }
        }

        // Leaves the ones that lead to the selected file or folder.
        void RemoveHidden(TreeNode folder)
        {
            var drop = new List<Entry>();
            foreach (TreeNode n in folder.Nodes)
            {
                var e = n as Entry;
                bool used = false;
                for (TreeNode s = SelectedNode; s != null; s = s.Parent) used |= s == n;
                if (e != null && e.Hidden && !used) drop.Add(e); else RemoveHidden(n);
            }
            if (drop.Count > 0 && drop.Count == folder.Nodes.Count) folder.Nodes.Add(Note("no sound files"));      // or the folder would close
            foreach (Entry e in drop) { StopScans(e); e.Remove(); }
        }

        static Entry AddFolder(TreeNodeCollection nodes, string text, string path)
        {
            Entry n = FolderNode(text, path);
            nodes.Add(n);
            return n;
        }

        static Entry FileNode(FileInfo f)
        {
            return new Entry(f.Name, f.FullName) { File = true, ForeColor = Theme.Wave, StateImageIndex = 0, Size = f.Length, Written = f.LastWriteTimeUtc };
        }

        static TreeNode Note(string text) { return new TreeNode("(" + text + ")") { ForeColor = Theme.Dim, StateImageIndex = 0 }; }

        protected override void OnBeforeExpand(TreeViewCancelEventArgs e) { Fill(e.Node); base.OnBeforeExpand(e); }
        protected override void OnAfterCollapse(TreeViewEventArgs e) { StopScan(e.Node); e.Node.StateImageIndex = Closed; base.OnAfterCollapse(e); }
        protected override void OnAfterExpand(TreeViewEventArgs e) { e.Node.StateImageIndex = Opened; base.OnAfterExpand(e); }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct StockIcon { public int Size; public IntPtr Icon; public int A, B; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path; }
        [DllImport("shell32.dll")] static extern int SHGetStockIconInfo(int id, int flags, ref StockIcon info);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

        // Windows' own small icon: 3 is a closed folder and 4 an open one.
        static Bitmap Stock(int id, Size size)
        {
            var b = new Bitmap(size.Width, size.Height);
            var s = new StockIcon { Size = Marshal.SizeOf(typeof(StockIcon)) };
            if (SHGetStockIconInfo(id, 0x101, ref s) != 0) return b;
            using (Icon icon = Icon.FromHandle(s.Icon))
            using (Bitmap from = icon.ToBitmap())
            using (Graphics g = Graphics.FromImage(b)) g.DrawImage(from, new Rectangle(Point.Empty, size));
            DestroyIcon(s.Icon);
            return b;
        }

        public static Bitmap FolderImage(bool open, Size size)
        {
            Bitmap closed = Stock(3, size);
            if (!open) return closed;
            Bitmap b = Stock(4, size);
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (b.GetPixel(x, y) != closed.GetPixel(x, y)) { closed.Dispose(); return b; }
            // Windows 11 has the same picture for both. So open the closed one: a darker back, with the front leaning out of it.
            float u = size.Width / 16f;
            using (closed)
            using (Graphics g = Graphics.FromImage(b))
            using (var dark = new System.Drawing.Imaging.ImageAttributes())
            {
                dark.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix00 = .68f, Matrix11 = .68f, Matrix22 = .68f });
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawImage(closed, new Rectangle(0, 0, (int)Math.Round(13 * u), size.Height), 0, 0, size.Width, size.Height, GraphicsUnit.Pixel, dark);
                g.DrawImage(closed, new[] { new PointF(3.6f * u, 6.5f * u), new PointF(16 * u, 6.5f * u), new PointF(0, 14 * u) }, new RectangleF(0, 5 * u, size.Width, 9 * u), GraphicsUnit.Pixel);
            }
            return b;
        }

        const int Closed = 4, Opened = 5;

        // Four pictures for files: nothing, root note, loop, both. The colours are the ones the piano and waveform use. Then the closed and the open folder.
        static Bitmap[] MarkImages()
        {
            Size size = SystemInformation.SmallIconSize;
            var list = new Bitmap[6];
            float u = size.Width / 16f;
            for (int i = 0; i < list.Length; i++)
            {
                var b = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    if (i >= Closed) using (Bitmap folder = FolderImage(i == Opened, size)) g.DrawImageUnscaled(folder, 0, 0);
                    else if ((i & 1) != 0)
                        using (var fill = new SolidBrush(Theme.Env))
                        using (var stem = new Pen(Theme.Env, 1.4f * u)) { g.FillEllipse(fill, .3f * u, 8.5f * u, 5 * u, 4 * u); g.DrawLine(stem, 4.6f * u, 10.5f * u, 4.6f * u, 3 * u); }
                    if (i < Closed && (i & 2) != 0) using (var ring = new Pen(Theme.Loop, 1.7f * u)) g.DrawEllipse(ring, 8.2f * u, 5 * u, 6.4f * u, 6.4f * u);
                }
                // The list handles soft edges badly, so blend them into the background here.
                for (int y = 0; y < b.Height; y++)
                    for (int x = 0; x < b.Width; x++)
                    {
                        Color c = b.GetPixel(x, y), p = Theme.Panel;
                        if (c.A < 24) b.SetPixel(x, y, Color.Transparent);
                        else b.SetPixel(x, y, Color.FromArgb(p.R + (c.R - p.R) * c.A / 255, p.G + (c.G - p.G) * c.A / 255, p.B + (c.B - p.B) * c.A / 255));
                    }
                list[i] = b;
            }
            return list;
        }

        class Scan { public volatile bool Stop; }
        readonly Dictionary<TreeNode, Scan> scans = new Dictionary<TreeNode, Scan>();

        void StopScan(TreeNode folder) { Scan s; if (scans.TryGetValue(folder, out s)) { s.Stop = true; scans.Remove(folder); } }

        void StopScans(TreeNode n) { StopScan(n); foreach (TreeNode child in n.Nodes) StopScans(child); }

        /// <summary>Marks the files that store a root note or a loop, in the background. An earlier scan of the same folder goes on.</summary>
        void StartScan(TreeNode folder, List<TreeNode> nodes)
        {
            if (nodes.Count == 0) return;
            Scan scan;
            if (!scans.TryGetValue(folder, out scan)) scans[folder] = scan = new Scan();
            var paths = nodes.ConvertAll(n => (string)n.Tag);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var found = new List<KeyValuePair<TreeNode, Marks>>();
                int shown = Environment.TickCount;
                for (int i = 0; i < paths.Count && !scan.Stop; i++)
                {
                    try
                    {
                        Marks m = Marks.Read(paths[i]);
                        if (m.Root >= 0 || m.Loop) found.Add(new KeyValuePair<TreeNode, Marks>(nodes[i], m));
                    }
                    catch (Exception) { }       // it just goes unmarked; picking the file says what is wrong
                    if (found.Count == 0 || (i < paths.Count - 1 && Environment.TickCount - shown < 100)) continue;
                    var batch = found;
                    found = new List<KeyValuePair<TreeNode, Marks>>();
                    shown = Environment.TickCount;
                    try { BeginInvoke((Action)(() => { if (!scan.Stop) ShowMarks(batch); })); }
                    catch (InvalidOperationException) { return; }       // the window has closed
                }
            });
        }

        void ShowMarks(List<KeyValuePair<TreeNode, Marks>> batch)
        {
            BeginUpdate();
            foreach (KeyValuePair<TreeNode, Marks> k in batch)
            {
                Marks m = k.Value;
                k.Key.StateImageIndex = (m.Root >= 0 ? 1 : 0) + (m.Loop ? 2 : 0);
                k.Key.ToolTipText = m.Root < 0 ? "Has a loop" : "Root note " + Wave.NoteName(m.Root) + (m.Loop ? ", has a loop" : "");
            }
            EndUpdate();
        }

        void Fill(TreeNode node)
        {
            version++;
            StopScan(node);
            node.Nodes.Clear();
            var marked = new List<TreeNode>();
            string problem;
            foreach (FileSystemInfo i in Read((string)node.Tag, out problem))
            {
                var f = i as FileInfo;
                if (f != null) { Entry n = FileNode(f); node.Nodes.Add(n); marked.Add(n); }
                else if (showHidden || !IsHidden(i)) node.Nodes.Add(FolderNode(i));
            }
            StartScan(node, marked);
            if (node.Nodes.Count == 0) node.Nodes.Add(Note(problem ?? "no sound files"));
        }

        static bool IsHidden(FileSystemInfo i) { return (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0; }

        /// <summary>The folders and then the sound files in a folder, in order. If it can't be read there are none, and problem says why.</summary>
        static List<FileSystemInfo> Read(string path, out string problem)
        {
            var found = new List<FileSystemInfo>();
            problem = null;
            try
            {
                foreach (FileSystemInfo i in new DirectoryInfo(path).GetFileSystemInfos())
                    if (i is DirectoryInfo || Wave.IsSound(i.Name)) found.Add(i);
                found.Sort((a, b) => a is DirectoryInfo == b is DirectoryInfo ? StrCmpLogicalW(a.Name, b.Name) : a is DirectoryInfo ? -1 : 1);
            }
            catch (Exception e) { found.Clear(); problem = e.Message.Trim(); }
            return found;
        }

        class Listing { public TreeNode Folder; public string Path, Problem; public List<FileSystemInfo> Items; }

        static void AddOpen(TreeNodeCollection nodes, List<Listing> open)
        {
            foreach (TreeNode n in nodes)
                if (n.IsExpanded && PathOf(n) != null) { open.Add(new Listing { Folder = n, Path = PathOf(n) }); AddOpen(n.Nodes, open); }
        }

        string watched, watchedStamp, lastStamp;

        /// <summary>Reports when this file changes from what it is now, even if its folder is closed.</summary>
        public void Watch(string path) { watched = path; watchedStamp = lastStamp = Stamp(path); }

        // Null if the file isn't there. This only asks Windows about the file, without reading it.
        static string Stamp(string path)
        {
            try { var f = new FileInfo(path); return f.Exists ? f.Length + " " + f.LastWriteTimeUtc.Ticks : null; }
            catch (Exception) { return null; }
        }

        // Waits until two looks agree, so that a file is not loaded half written.
        void CheckWatched(string stamp)
        {
            bool settled = stamp == lastStamp;
            lastStamp = stamp;
            if (!settled || stamp == null || stamp == watchedStamp) return;
            watchedStamp = stamp;
            if (FileChanged != null) FileChanged(watched);
        }

        // Reads the open folders again in the background. Windows can report changes instead, but that keeps the folders in use,
        // so that no other program could rename the folder they are in.
        void Look()
        {
            Form form = FindForm();
            if (looking || Renaming || menuOpen) return;
            var open = new List<Listing>();
            if (form == null || form.WindowState != FormWindowState.Minimized) AddOpen(Nodes, open);
            string file = watched;      // looked at even when minimized, because MIDI can still play it
            looking = true;
            int at = version;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int start = Environment.TickCount;
                foreach (Listing l in open) l.Items = Read(l.Path, out l.Problem);
                string[] drives = null;
                try { drives = Drives(); } catch (Exception) { }
                bool there = samples != null && Directory.Exists(samples);
                string stamp = file == null ? null : Stamp(file);
                int took = Environment.TickCount - start;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        looking = false;
                        look.Interval = Math.Max(500, Math.Min(30000, took * 10));      // go easy on slow drives
                        if (Renaming || menuOpen) return;
                        if (at == version) ShowSamples(there);
                        if (drives != null && at == version) MergeDrives(drives);
                        foreach (Listing l in open) if (at == version && l.Folder.TreeView == this && l.Folder.IsExpanded) Merge(l);
                        if (file != null && file == watched) CheckWatched(stamp);
                    }));
                }
                catch (InvalidOperationException) { }       // the window has closed
            });
        }

        void MergeDrives(string[] now)
        {
            var added = new List<string>(now);
            var gone = new List<TreeNode>();
            foreach (Entry n in Nodes)
                if (added.RemoveAll(d => string.Equals(d, PathOf(n), StringComparison.OrdinalIgnoreCase)) == 0 && !n.Loose && !n.Pinned) gone.Add(n);
            if (added.Count == 0 && gone.Count == 0) return;
            bool was = quiet;
            quiet = true;
            BeginUpdate();
            try
            {
                foreach (string d in added)
                {
                    int at = 0;
                    while (at < Nodes.Count && (((Entry)Nodes[at]).Pinned || (!((Entry)Nodes[at]).Loose && string.Compare(Nodes[at].Text, d, StringComparison.OrdinalIgnoreCase) < 0))) at++;
                    Nodes.Insert(at, FolderNode(d, d));
                }
                foreach (TreeNode n in gone) { StopScans(n); n.Remove(); }
            }
            finally { EndUpdate(); quiet = was; }
        }

        /// <summary>Brings an open folder up to date, leaving alone what has not changed. What is playing goes on.</summary>
        void Merge(Listing now)
        {
            TreeNodeCollection nodes = now.Folder.Nodes;
            var shown = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            TreeNode note = null;
            foreach (TreeNode n in nodes) { var e = n as Entry; if (e != null) shown[PathOf(e)] = e; else note = n; }

            var added = new List<KeyValuePair<Entry, Entry>>();     // each with the one it goes after, or null
            var marked = new List<TreeNode>();
            Entry last = null;
            foreach (FileSystemInfo i in now.Items)
            {
                Entry n; var f = i as FileInfo;
                if (shown.TryGetValue(i.FullName, out n))
                {
                    shown.Remove(i.FullName);
                    n.Missing = false;
                    if (n.Text != i.Name) { n.Text = i.Name; n.Tag = i.FullName; }
                    if (f != null && (n.Size != f.Length || n.Written != f.LastWriteTimeUtc))
                    {
                        n.Size = f.Length; n.Written = f.LastWriteTimeUtc;
                        n.StateImageIndex = 0; n.ToolTipText = "";
                        marked.Add(n);
                    }
                    if (n.Loose) continue;
                }
                else
                {
                    if (f == null && !showHidden && IsHidden(i)) continue;
                    n = f == null ? FolderNode(i) : FileNode(f);
                    added.Add(new KeyValuePair<Entry, Entry>(n, last));
                    if (f != null) marked.Add(n);
                }
                last = n;
            }

            // Some programs save by deleting a file and writing it again, so it has to be gone twice in a row.
            var gone = new List<Entry>();
            foreach (Entry n in shown.Values) if (n.Missing) gone.Add(n); else n.Missing = true;

            int left = nodes.Count - (note == null ? 0 : 1) + added.Count - gone.Count;
            string says = "(" + (now.Problem ?? "no sound files") + ")";
            if (left == 0 && note != null && note.Text != says) note.Text = says;
            if (added.Count > 0 || gone.Count > 0 || (note != null && left > 0))
            {
                TreeNode top = TopNode;
                bool was = quiet;
                quiet = true;
                BeginUpdate();
                try
                {
                    // Adding comes first, because a folder that is empty for a moment closes.
                    foreach (KeyValuePair<Entry, Entry> a in added) nodes.Insert(a.Value == null ? 0 : a.Value.Index + 1, a.Key);
                    if (left == 0 && note == null) nodes.Add(Note(now.Problem ?? "no sound files"));
                    if (left > 0 && note != null) note.Remove();
                    foreach (Entry n in gone) { StopScans(n); n.Remove(); }
                    if (top != null && top.TreeView == this) TopNode = top;
                }
                finally { EndUpdate(); quiet = was; }
            }
            StartScan(now.Folder, marked);
        }

        protected override void OnAfterSelect(TreeViewEventArgs e) { base.OnAfterSelect(e); Pick(e.Node); }

        // Clicking the selected file again reloads it, in case it has changed.
        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            base.OnNodeMouseClick(e);
            if (e.Button == MouseButtons.Left && e.Node.Nodes.Count > 0 && HitTest(e.Location).Location == TreeViewHitTestLocations.StateImage) e.Node.Toggle();
            if (e.Button == MouseButtons.Left && e.Node == SelectedNode) Pick(e.Node);
            if (e.Button == MouseButtons.Right) ShowMenu(e.Node, e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right && GetNodeAt(e.Location) == null) ShowMenu(null, e.Location);
        }

        /// <summary>Closes every folder except the ones that lead to the loaded file. What is playing goes on.</summary>
        public void CloseFolders()
        {
            quiet = true;
            BeginUpdate();
            try
            {
                TreeNode file = CloseOthers(Nodes);
                if (Nodes.Count > 0) TopNode = Nodes[0];
                if (file != null) file.EnsureVisible();
            }
            finally { EndUpdate(); quiet = false; }
        }

        // Returns the loaded file, or null if it isn't in an open folder.
        TreeNode CloseOthers(TreeNodeCollection nodes)
        {
            TreeNode file = null;
            foreach (TreeNode n in nodes)
            {
                string path = PathOf(n);
                if (watched == null || path == null) continue;
                if (string.Equals(path, watched, StringComparison.OrdinalIgnoreCase)) file = n;
                else if (n.Nodes.Count > 0 && watched.StartsWith(path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { TreeNode inside = CloseOthers(n.Nodes); if (n.IsExpanded) file = inside ?? file; }
                else n.Collapse();
            }
            if (watched == null) foreach (TreeNode n in nodes) n.Collapse();
            return file;
        }

        /// <summary>The folders that are open, each after the one it is in.</summary>
        public string[] OpenFolders { get { var open = new List<Listing>(); AddOpen(Nodes, open); return open.ConvertAll(l => l.Path).ToArray(); } }

        /// <summary>The first line in view.</summary>
        public string TopPath { get { return PathOf(TopNode); } }

        /// <summary>Opens these folders again and scrolls back, as far as things are still there. Network folders stay closed, because one that is gone would hold everything up.</summary>
        public void PutBack(string[] open, string top)
        {
            bool was = quiet;
            quiet = true;
            BeginUpdate();
            try
            {
                foreach (string path in open)
                {
                    if (IsRemote(path)) continue;
                    TreeNode n = Listed(path), above = n == null ? Listed(Path.GetDirectoryName(path) ?? "") : null;
                    if (above != null && above.IsExpanded && Directory.Exists(path))       // a hidden folder that was opened by its path
                    {
                        Entry loose = AddFolder(above.Nodes, Path.GetFileName(path), path);
                        loose.Loose = true;
                        n = loose;
                    }
                    if (n != null && !n.IsExpanded && n.Nodes.Count > 0) n.Expand();
                }
            }
            finally { EndUpdate(); quiet = was; }
            TreeNode first = top == null ? null : Listed(top);
            if (first != null) TopNode = first;
        }

        static bool IsRemote(string path)
        {
            try { return path.StartsWith("\\\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network; }
            catch (ArgumentException) { return true; }
        }

        // The line for a path, if the folders above it are open. The samples folder comes first, so what is in it is found there.
        TreeNode Listed(string path)
        {
            TreeNodeCollection nodes = Nodes;
            while (true)
            {
                TreeNode under = null;
                foreach (TreeNode n in nodes)
                {
                    string at = PathOf(n);
                    if (at == null) continue;
                    at = at.TrimEnd('\\');
                    if (string.Equals(at, path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return n;
                    if (path.StartsWith(at + "\\", StringComparison.OrdinalIgnoreCase)) { under = n; break; }
                }
                if (under == null || !under.IsExpanded) return null;
                nodes = under.Nodes;
            }
        }

        // The full path, or null for a line that only says something, such as "(no sound files)".
        static string PathOf(TreeNode n) { return n == null ? null : n.Tag as string; }
        // Drives and the samples folder can be opened and pasted into, but not dragged, renamed or deleted.
        static bool IsItem(TreeNode n) { return PathOf(n) != null && n.Parent != null; }

        void Try(Action action)
        {
            try { action(); }
            catch (Exception e) { if (Failed != null) Failed(e.Message.Trim()); }
        }

        // Only ever offers a copy, so that a slip of the mouse can't move a sample out of its folder.
        protected override void OnItemDrag(ItemDragEventArgs e)
        {
            base.OnItemDrag(e);
            var n = (TreeNode)e.Item;
            if (e.Button == MouseButtons.Left && IsItem(n)) Try(() => DoDragDrop(FileActions.Data(PathOf(n)), DragDropEffects.Copy));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            TreeNode n = SelectedNode;
            if (Renaming || PathOf(n) == null) return;
            e.Handled = true;
            if (e.KeyData == (System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.C)) CopyNode(n);
            else if (e.KeyData == (System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.V)) PasteAt(n);
            else if (e.KeyData == System.Windows.Forms.Keys.F2) StartRename(n);
            else if (e.KeyData == System.Windows.Forms.Keys.Delete) DeleteNode(n);
            else if (e.KeyData == System.Windows.Forms.Keys.F5) Reload(FolderOf(n));
            else if (e.KeyData == System.Windows.Forms.Keys.Apps || e.KeyData == (System.Windows.Forms.Keys.Shift | System.Windows.Forms.Keys.F10)) ShowMenu(n, new Point(n.Bounds.Left, n.Bounds.Bottom));
            else e.Handled = false;
        }

        void ShowMenu(TreeNode n, Point at)
        {
            string path = PathOf(n);
            bool file = path != null && Wave.IsSound(path) && File.Exists(path), item = IsItem(n);
            var menu = new ContextMenuStrip();
            Action<string, string, bool, Action> add = (text, keys, on, action) =>
                menu.Items.Add(new ToolStripMenuItem(text, null, delegate { action(); }) { ShortcutKeyDisplayString = keys, Enabled = on });
            if (path != null)
            {
                if (file) { add("Play", "", true, () => { if (SelectedNode == n) Pick(n); else SelectedNode = n; }); menu.Items.Add(new ToolStripSeparator()); }
                add("Copy", "Ctrl+C", item, () => CopyNode(n));
                add("Copy as path", "", true, () => Try(() => Clipboard.SetText("\"" + path + "\"")));
                add("Paste", "Ctrl+V", Editable && FileActions.CanPaste(), () => PasteAt(n));
                menu.Items.Add(new ToolStripSeparator());
                add("Rename", "F2", item && Editable, () => StartRename(n));
                add("Delete", "Del", item && Editable, () => DeleteNode(n));
                menu.Items.Add(new ToolStripSeparator());
                add("Show in Explorer", "", true, () => Try(() => FileActions.ShowInExplorer(path)));
                add("Refresh", "F5", true, () => Reload(FolderOf(n)));
                add("Properties", "", true, () => Try(() => FileActions.Properties(Handle, path)));
                menu.Items.Add(new ToolStripSeparator());
            }
            add("Collapse", "", true, CloseFolders);
            menuOpen = true;
            menu.Closed += delegate { menuOpen = false; if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
            menu.Show(this, at);
        }

        static TreeNode FolderOf(TreeNode n) { return Directory.Exists(PathOf(n)) ? n : n.Parent; }

        void CopyNode(TreeNode n) { if (IsItem(n)) Try(() => Clipboard.SetDataObject(FileActions.Data(PathOf(n)), true)); }

        void PasteAt(TreeNode n)
        {
            TreeNode folder = FolderOf(n);
            if (folder == null || !Editable) return;
            Try(() => FileActions.Paste(FindForm().Handle, PathOf(folder)));
            Reload(folder);
        }

        void DeleteNode(TreeNode n)
        {
            if (!IsItem(n) || !Editable) return;
            string path = PathOf(n);
            string what = Directory.Exists(path) ? "the folder \"" + n.Text + "\" and everything in it" : "\"" + n.Text + "\"";
            if (MessageBox.Show(FindForm(), "Move " + what + " to the Recycle Bin?", "Delete", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Try(() => FileActions.Recycle(FindForm().Handle, path));
            if (!File.Exists(path) && !Directory.Exists(path)) { version++; StopScans(n); if (n.TreeView != null) n.Remove(); }
        }

        /// <summary>Reads a folder again, keeping the selection and what is playing.</summary>
        public void Reload(TreeNode folder)
        {
            if (folder == null || PathOf(folder) == null) return;
            string selected = PathOf(SelectedNode);
            quiet = true;
            BeginUpdate();
            try
            {
                Open(folder);
                TreeNode again = selected == null ? null : Find(folder.Nodes, selected);
                if (again != null) SelectedNode = again;
            }
            finally { EndUpdate(); quiet = false; }
        }

        // Clicking a name twice plays it again, so unlike Explorer it takes F2 or the menu to rename.
        void StartRename(TreeNode n)
        {
            if (!IsItem(n) || !Editable) return;
            LabelEdit = true; Renaming = true;
            n.BeginEdit();
            IntPtr box = SendMessage(Handle, 0x110F, IntPtr.Zero, IntPtr.Zero);
            if (box == IntPtr.Zero) { LabelEdit = false; Renaming = false; return; }
            // Selects the name without its extension.
            if (!Directory.Exists(PathOf(n))) SendMessage(box, 0xB1, IntPtr.Zero, (IntPtr)Path.GetFileNameWithoutExtension(n.Text).Length);
        }

        protected override void OnAfterLabelEdit(NodeLabelEditEventArgs e)
        {
            base.OnAfterLabelEdit(e);
            e.CancelEdit = true;        // the name shown is set below, once the file really has it
            TreeNode n = e.Node; string label = e.Label;
            BeginInvoke((Action)(() => { LabelEdit = false; Renaming = false; if (label != null) Rename(n, label); }));
        }

        public void Rename(TreeNode n, string name)
        {
            Try(() =>
            {
                StopScan(n);
                string from = PathOf(n), to = FileActions.Rename(from, name);
                version++;
                if (to == from) return;
                n.Tag = to; n.Text = Path.GetFileName(to);
                if (Directory.Exists(to)) { bool open = n.IsExpanded; n.Collapse(); n.Nodes.Clear(); n.Nodes.Add(""); if (open) n.Expand(); }
                if (Renamed != null) Renamed(from, to);
            });
        }

        void Pick(TreeNode n)
        {
            var path = n.Tag as string;
            if (!quiet && path != null && Wave.IsSound(path) && File.Exists(path) && FilePicked != null) FilePicked(path);
        }

        /// <summary>The path itself if it is still there, or else the nearest folder above it that is. Null if there is none, such as when its drive is gone.</summary>
        public static string Nearest(string path)
        {
            try
            {
                path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
                if (!Path.IsPathRooted(path)) return null;
                path = Path.GetFullPath(path);
                while (path != null && !File.Exists(path) && !Directory.Exists(path)) path = Path.GetDirectoryName(path);
                return path;
            }
            catch (Exception) { return null; }      // not a path at all
        }

        /// <summary>Opens a folder, or selects a file. Returns null, or what went wrong.</summary>
        public string Go(string path)
        {
            try
            {
                path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
                bool file = File.Exists(path);
                if (!file && !Directory.Exists(path)) return "Not found: " + path;
                string root = Path.GetPathRoot(path);
                if (samples != null && (path.TrimEnd('\\') + "\\").StartsWith(samples + "\\", StringComparison.OrdinalIgnoreCase) && Find(Nodes, samples) != null) root = samples;
                TreeNode node = Find(Nodes, root);
                if (node == null) { Entry added = AddFolder(Nodes, root, root); added.Loose = root.StartsWith("\\\\"); node = added; }      // a network share is not a drive
                BeginUpdate();
                try
                {
                    Open(node);
                    string at = root;
                    foreach (string part in path.Substring(root.Length).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        at = Path.Combine(at, part);
                        TreeNode next = Find(node.Nodes, at);
                        if (next == null)
                        {
                            // Hidden folders and other file types are left out of the list, but a typed path still works.
                            if (Directory.Exists(at)) { Entry loose = AddFolder(node.Nodes, part, at); loose.Loose = true; next = loose; }
                            else return "Not a sound file: " + path;
                        }
                        node = next;
                        if (Directory.Exists(at)) Open(node);
                    }
                }
                finally { EndUpdate(); }
                SelectedNode = node;
                if (node.Nodes.Count > 0) node.Nodes[Math.Min(node.Nodes.Count - 1, 12)].EnsureVisible();
                node.EnsureVisible();
                return null;
            }
            catch (Exception e) { return e.Message.Trim(); }
        }

        static void Open(TreeNode n) { if (n.IsExpanded) n.Collapse(true); n.Expand(); }

        static TreeNode Find(TreeNodeCollection nodes, string path)
        {
            foreach (TreeNode n in nodes)
                if (string.Equals(((string)n.Tag ?? "").TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return n;
            return null;
        }
    }
}
