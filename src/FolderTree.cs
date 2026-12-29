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
    /// <summary>Drives, folders and sound files. Each node's Tag is its full path. Folders are read when opened.</summary>
    public class FolderTree : TreeView
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        public event Action<string> FilePicked;
        public event Action<string> Failed;
        public event Action<string, string> Renamed;        // old path, new path
        public IMessageFilter Keys;
        public bool Renaming { get; private set; }
        public bool Editable = true;        // whether files can be renamed, deleted or pasted here
        bool quiet;         // while the list is being rebuilt, selecting a file does not play it

        // While a mouse button is down, Windows handles this list's messages itself, past the form's key filter. So offer it the keys again here.
        // Typed letters are always dropped: they are notes, and the list would jump to the next name starting with that letter.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x102 || ((m.Msg == 0x100 || m.Msg == 0x101) && Keys != null && Keys.PreFilterMessage(ref m))) return;
            base.WndProc(ref m);
        }

        public FolderTree()
        {
            BackColor = Theme.Panel; ForeColor = Theme.Text; BorderStyle = BorderStyle.None; Dock = DockStyle.Fill;
            HideSelection = false; ShowLines = false; FullRowSelect = true;
            StateImageList = MarkImages(); ShowNodeToolTips = true;
            foreach (DriveInfo d in DriveInfo.GetDrives()) AddFolder(Nodes, d.Name, d.Name);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowTheme(Handle, "DarkMode_Explorer", null); }

        static TreeNode AddFolder(TreeNodeCollection nodes, string text, string path)
        {
            var n = new TreeNode(text) { Tag = path };
            n.Nodes.Add("");    // placeholder, so the folder can be opened
            nodes.Add(n);
            return n;
        }

        protected override void OnBeforeExpand(TreeViewCancelEventArgs e) { Fill(e.Node); base.OnBeforeExpand(e); }
        protected override void OnAfterCollapse(TreeViewEventArgs e) { StopScan(e.Node); base.OnAfterCollapse(e); }

        // Four pictures: nothing, root note, loop, both. The colours are the ones the piano and waveform use.
        static ImageList MarkImages()
        {
            Size size = SystemInformation.SmallIconSize;
            var list = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = size };
            float u = size.Width / 16f;
            for (int i = 0; i < 4; i++)
            {
                var b = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    if ((i & 1) != 0)
                        using (var fill = new SolidBrush(Theme.Env))
                        using (var stem = new Pen(Theme.Env, 1.4f * u)) { g.FillEllipse(fill, .3f * u, 8.5f * u, 5 * u, 4 * u); g.DrawLine(stem, 4.6f * u, 10.5f * u, 4.6f * u, 3 * u); }
                    if ((i & 2) != 0) using (var ring = new Pen(Theme.Loop, 1.7f * u)) g.DrawEllipse(ring, 8.2f * u, 5 * u, 6.4f * u, 6.4f * u);
                }
                // The list handles soft edges badly, so blend them into the background here.
                for (int y = 0; y < b.Height; y++)
                    for (int x = 0; x < b.Width; x++)
                    {
                        Color c = b.GetPixel(x, y), p = Theme.Panel;
                        if (c.A < 24) b.SetPixel(x, y, Color.Transparent);
                        else b.SetPixel(x, y, Color.FromArgb(p.R + (c.R - p.R) * c.A / 255, p.G + (c.G - p.G) * c.A / 255, p.B + (c.B - p.B) * c.A / 255));
                    }
                list.Images.Add(b);
            }
            return list;
        }

        class Scan { public volatile bool Stop; }
        readonly Dictionary<TreeNode, Scan> scans = new Dictionary<TreeNode, Scan>();

        void StopScan(TreeNode folder) { Scan s; if (scans.TryGetValue(folder, out s)) { s.Stop = true; scans.Remove(folder); } }

        /// <summary>Marks the files that store a root note or a loop, in the background.</summary>
        void StartScan(TreeNode folder, List<TreeNode> nodes)
        {
            StopScan(folder);
            if (nodes.Count == 0) return;
            var scan = scans[folder] = new Scan();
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
            node.Nodes.Clear();
            var marked = new List<TreeNode>();
            try
            {
                var dir = new DirectoryInfo((string)node.Tag);
                var folders = new List<DirectoryInfo>(dir.GetDirectories());
                var files = new List<FileInfo>(dir.GetFiles());
                folders.Sort((a, b) => StrCmpLogicalW(a.Name, b.Name));
                files.Sort((a, b) => StrCmpLogicalW(a.Name, b.Name));
                foreach (DirectoryInfo d in folders)
                    if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0) AddFolder(node.Nodes, d.Name, d.FullName);
                foreach (FileInfo f in files)
                    if (Wave.IsSound(f.Name))
                    {
                        var n = new TreeNode(f.Name) { Tag = f.FullName, ForeColor = Theme.Wave, StateImageIndex = 0 };
                        node.Nodes.Add(n); marked.Add(n);
                    }
                StartScan(node, marked);
                if (node.Nodes.Count == 0) node.Nodes.Add(new TreeNode("(no sound files)") { ForeColor = Theme.Dim });
            }
            catch (Exception ex) { node.Nodes.Add(new TreeNode("(" + ex.Message.Trim() + ")") { ForeColor = Theme.Dim }); }
        }

        protected override void OnAfterSelect(TreeViewEventArgs e) { base.OnAfterSelect(e); Pick(e.Node); }

        // Clicking the selected file again reloads it, in case it has changed.
        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            base.OnNodeMouseClick(e);
            if (e.Button == MouseButtons.Left && e.Node == SelectedNode) Pick(e.Node);
            if (e.Button == MouseButtons.Right) ShowMenu(e.Node, e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right && GetNodeAt(e.Location) == null) ShowMenu(null, e.Location);
        }

        /// <summary>Closes every folder. What is playing goes on.</summary>
        public void CloseFolders()
        {
            quiet = true;
            BeginUpdate();
            try { CollapseAll(); if (Nodes.Count > 0) TopNode = Nodes[0]; }
            finally { EndUpdate(); quiet = false; }
        }

        // The full path, or null for a line that only says something, such as "(no sound files)".
        static string PathOf(TreeNode n) { return n == null ? null : n.Tag as string; }
        // Drives can be opened and pasted into, but not dragged, renamed or deleted.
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
            add("Collapse all", "", true, CloseFolders);
            menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)menu.Dispose); };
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
            if (!File.Exists(path) && !Directory.Exists(path)) { StopScan(n); n.Remove(); }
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

        /// <summary>Opens a folder, or selects a file. Returns null, or what went wrong.</summary>
        public string Go(string path)
        {
            try
            {
                path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
                bool file = File.Exists(path);
                if (!file && !Directory.Exists(path)) return "Not found: " + path;
                string root = Path.GetPathRoot(path);
                TreeNode node = Find(Nodes, root) ?? AddFolder(Nodes, root, root);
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
                            if (Directory.Exists(at)) next = AddFolder(node.Nodes, part, at);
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
