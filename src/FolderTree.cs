using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SampCheck
{
    /// <summary>Drives, folders and wav files. Each node's Tag is its full path. Folders are read when opened.</summary>
    public class FolderTree : TreeView
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        public event Action<string> FilePicked;

        public FolderTree()
        {
            BackColor = Theme.Panel; ForeColor = Theme.Text; BorderStyle = BorderStyle.None; Dock = DockStyle.Fill;
            HideSelection = false; ShowLines = false; FullRowSelect = true;
            foreach (DriveInfo d in DriveInfo.GetDrives()) AddFolder(Nodes, d.Name, d.Name);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowTheme(Handle, "DarkMode_Explorer", null); }

        static bool IsWav(string path) { return path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase); }

        static TreeNode AddFolder(TreeNodeCollection nodes, string text, string path)
        {
            var n = new TreeNode(text) { Tag = path };
            n.Nodes.Add("");    // placeholder, so the folder can be opened
            nodes.Add(n);
            return n;
        }

        protected override void OnBeforeExpand(TreeViewCancelEventArgs e) { Fill(e.Node); base.OnBeforeExpand(e); }

        void Fill(TreeNode node)
        {
            node.Nodes.Clear();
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
                    if (IsWav(f.Name)) node.Nodes.Add(new TreeNode(f.Name) { Tag = f.FullName, ForeColor = Theme.Wave });
                if (node.Nodes.Count == 0) node.Nodes.Add(new TreeNode("(no wav files)") { ForeColor = Theme.Dim });
            }
            catch (Exception ex) { node.Nodes.Add(new TreeNode("(" + ex.Message.Trim() + ")") { ForeColor = Theme.Dim }); }
        }

        protected override void OnAfterSelect(TreeViewEventArgs e) { base.OnAfterSelect(e); Pick(e.Node); }

        // Clicking the selected file again reloads it, in case it has changed.
        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            base.OnNodeMouseClick(e);
            if (e.Button == MouseButtons.Left && e.Node == SelectedNode) Pick(e.Node);
        }

        void Pick(TreeNode n)
        {
            var path = n.Tag as string;
            if (path != null && IsWav(path) && File.Exists(path) && FilePicked != null) FilePicked(path);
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
                            else return "Not a wav file: " + path;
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
