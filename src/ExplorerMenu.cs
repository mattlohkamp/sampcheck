using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SampCheck
{
    /// <summary>The optional "SampCheck Here" item in Explorer's right-click menu for folders and drives. The installer can add the same one.</summary>
    public static class ExplorerMenu
    {
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, int flags, IntPtr a, IntPtr b);

        /// <summary>Tells Explorer to look again. Otherwise it can keep showing an old icon.</summary>
        public static void Refresh() { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); }

        static readonly string[] Places = { @"Directory\shell\SampCheck", @"Directory\Background\shell\SampCheck", @"Drive\shell\SampCheck" };

        // The \. at the end is for drives: "C:\" would otherwise swallow the closing quote.
        static string Command(string exe) { return "\"" + exe + "\" \"%V\\.\""; }

        /// <summary>True if the menu item is there and opens this copy of the app.</summary>
        public static bool IsOn(RegistryKey classes, string exe)
        {
            foreach (string place in Places)
                using (RegistryKey k = classes.OpenSubKey(place + @"\command"))
                    if (k == null || !string.Equals(k.GetValue(null) as string, Command(exe), StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        public static void Set(RegistryKey classes, string exe, bool on)
        {
            foreach (string place in Places)
            {
                if (!on) { classes.DeleteSubKeyTree(place, false); continue; }
                using (RegistryKey k = classes.CreateSubKey(place))
                {
                    k.SetValue(null, "SampCheck Here");
                    k.SetValue("Icon", "\"" + exe + "\"");
                    using (RegistryKey c = k.CreateSubKey("command")) c.SetValue(null, Command(exe));
                }
            }
        }
    }
}
