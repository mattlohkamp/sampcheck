using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SampCheck
{
    /// <summary>What can be done to files from the folder list. Windows does the copying and deleting, with its own progress and questions.</summary>
    public static class FileActions
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Operation
        {
            public IntPtr Window; public int What;
            public string From, To;
            public short Flags; public bool Aborted; public IntPtr Names; public string Title;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Operation o);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool SHObjectProperties(IntPtr window, int type, string path, string page);

        const int Move = 1, CopyFiles = 2, Delete = 3;
        const short KeepBoth = 0x8, NoConfirm = 0x10, AllowUndo = 0x40, WarnIfPermanent = 0x4000;

        static void Run(IntPtr window, int what, string from, string to, short flags)
        {
            // Lists of paths end with an extra null.
            var o = new Operation { Window = window, What = what, From = from + "\0", To = to == null ? null : to + "\0", Flags = flags };
            int error = SHFileOperation(ref o);
            if (error != 0 && !o.Aborted && error != 1223) throw new IOException("Windows couldn't finish (error " + error + ").");
        }

        public static void Recycle(IntPtr window, string path) { Run(window, Delete, path, null, AllowUndo | NoConfirm | WarnIfPermanent); }

        public static DataObject Data(string path)
        {
            var d = new DataObject();
            d.SetFileDropList(new StringCollection { path });
            return d;
        }

        public static bool CanPaste() { try { return Clipboard.ContainsFileDropList(); } catch (ExternalException) { return false; } }

        /// <summary>Pastes files copied or cut anywhere. A copy into the folder it came from gets a new name.</summary>
        public static void Paste(IntPtr window, string folder)
        {
            IDataObject data = Clipboard.GetDataObject();
            var files = data == null ? null : data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            var effect = data.GetData("Preferred DropEffect") as MemoryStream;
            bool cut = effect != null && effect.Length > 0 && (effect.ToArray()[0] & 2) != 0;
            Put(window, files, folder, cut);
            if (cut) Clipboard.Clear();
        }

        public static void Put(IntPtr window, string[] files, string folder, bool move)
        {
            bool same = string.Equals(Path.GetDirectoryName(files[0]), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (move && same) return;
            Run(window, move ? Move : CopyFiles, string.Join("\0", files), folder, (short)(AllowUndo | (same ? KeepBoth : 0)));
        }

        /// <summary>Renames a file or folder and returns its new path. A file keeps its extension, whatever was typed.</summary>
        public static string Rename(string path, string name)
        {
            name = name.Trim();
            bool folder = Directory.Exists(path);
            string extension = folder ? "" : Path.GetExtension(path);
            if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name += extension;
            if (name.Length == extension.Length || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new IOException("That name can't be used.");
            string to = Path.Combine(Path.GetDirectoryName(path), name);
            if (to == path) return path;
            if (!string.Equals(to, path, StringComparison.OrdinalIgnoreCase) && (File.Exists(to) || Directory.Exists(to))) throw new IOException("There is already a \"" + name + "\" here.");
            // The app itself may be reading it in the background for a moment.
            for (int tries = 0; ; tries++)
                try
                {
                    if (folder) Directory.Move(path, to); else File.Move(path, to);
                    return to;
                }
                catch (IOException) { if (tries == 10) throw; Thread.Sleep(50); }
        }

        public static void ShowInExplorer(string path) { Process.Start("explorer.exe", "/select,\"" + path + "\""); }
        public static void Properties(IntPtr window, string path) { SHObjectProperties(window, 2, path, null); }
    }
}
