using System;
using System.Collections.Generic;

namespace SampCheck
{
    /// <summary>The sounds that were opened last, newest first.</summary>
    public class Recent
    {
        public const int Most = 20;
        readonly List<string> paths = new List<string>();

        public string[] Paths { get { return paths.ToArray(); } }

        int Find(string path) { return paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)); }

        /// <summary>Puts a file at the top, moving it there if it is in the list already.</summary>
        public void Add(string path)
        {
            Remove(path);
            paths.Insert(0, path);
            if (paths.Count > Most) paths.RemoveAt(Most);
        }

        public void Remove(string path) { int i = Find(path); if (i >= 0) paths.RemoveAt(i); }

        public void Clear() { paths.Clear(); }

        /// <summary>Follows a file, or everything in a folder, to its new name.</summary>
        public void Rename(string from, string to)
        {
            for (int i = 0; i < paths.Count; i++)
                if (string.Equals(paths[i], from, StringComparison.OrdinalIgnoreCase)) paths[i] = to;
                else if (paths[i].StartsWith(from + "\\", StringComparison.OrdinalIgnoreCase)) paths[i] = to + paths[i].Substring(from.Length);
        }
    }
}
