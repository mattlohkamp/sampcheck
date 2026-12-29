using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SampCheck
{
    /// <summary>Explorer's own open window, showing sound files, with a button that picks a folder instead.</summary>
    public static class BrowseDialog
    {
        // Only the methods used have their real parameters. The rest hold their place in the list, which is what counts.
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray)] Filter[] types);
            void SetFileTypeIndex(uint i);
            void GetFileTypeIndex(out uint i);
            void Advise(IEvents events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IItem item);
            void SetFolder(IItem item);
            void GetFolder(out IItem item);
            void GetCurrentSelection(out IItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetResult(out IItem item);
            void AddPlace(IItem item, int where);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
            void Close(int result);
        }

        [ComImport, Guid("e6fdd21a-163f-4975-9c8c-a69f1ba37034"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ICustomize
        {
            void EnableOpenDropDown(uint id);
            void AddMenu(uint id, [MarshalAs(UnmanagedType.LPWStr)] string text);
            void AddPushButton(uint id, [MarshalAs(UnmanagedType.LPWStr)] string text);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid type, out IntPtr result);
            void GetParent(out IItem item);
            void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }

        [ComImport, Guid("973510DB-7D7F-452B-8975-74A85828D354"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IEvents
        {
            [PreserveSig] int OnFileOk(IDialog d);
            [PreserveSig] int OnFolderChanging(IDialog d, IItem folder);
            [PreserveSig] int OnFolderChange(IDialog d);
            [PreserveSig] int OnSelectionChange(IDialog d);
            [PreserveSig] int OnShareViolation(IDialog d, IItem item, IntPtr response);
            [PreserveSig] int OnTypeChange(IDialog d);
            [PreserveSig] int OnOverwrite(IDialog d, IItem item, IntPtr response);
        }

        [ComImport, Guid("36116642-D713-4b97-9B83-7484A9D00433"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IControlEvents
        {
            [PreserveSig] int OnItemSelected(ICustomize d, uint id, uint item);
            [PreserveSig] int OnButtonClicked(ICustomize d, uint id);
            [PreserveSig] int OnCheckButtonToggled(ICustomize d, uint id, bool on);
            [PreserveSig] int OnControlActivating(ICustomize d, uint id);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct Filter { [MarshalAs(UnmanagedType.LPWStr)] public string Name, Pattern; }

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialog { }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr context, [MarshalAs(UnmanagedType.LPStruct)] Guid type, out IItem item);

        const uint FolderButton = 1;

        /// <summary>Returns the sound file or folder that was picked, or null.</summary>
        public static string Show(IntPtr owner, string folder)
        {
            var com = new FileOpenDialog();
            try
            {
                var d = (IDialog)com;
                var events = new Events();
                d.SetTitle("Open a sound, or a folder of them");
                d.SetFileTypes(1, new[] { new Filter { Name = "Sound files", Pattern = "*" + string.Join(";*", Wave.Types) } });
                uint options;
                d.GetOptions(out options);
                d.SetOptions(options | 0x8 | 0x40 | 0x800 | 0x1000);      // keep the current directory, real files only, which must exist
                ((ICustomize)d).AddPushButton(FolderButton, "Open this folder");
                if (Directory.Exists(folder))
                {
                    IItem start;
                    SHCreateItemFromParsingName(folder, IntPtr.Zero, typeof(IItem).GUID, out start);
                    d.SetFolder(start);
                }
                uint cookie;
                d.Advise(events, out cookie);
                int result = d.Show(owner);
                d.Unadvise(cookie);
                if (events.Picked != null) return events.Picked;
                if (result == unchecked((int)0x800704C7)) return null;      // cancelled
                Marshal.ThrowExceptionForHR(result);
                IItem item;
                d.GetResult(out item);
                return PathOf(item);
            }
            finally { Marshal.FinalReleaseComObject(com); }
        }

        static string PathOf(IItem item)
        {
            string path;
            try { item.GetDisplayName(0x80058000, out path); return path; }
            catch (Exception) { return null; }        // such as This PC, which has no path
        }

        class Events : IEvents, IControlEvents
        {
            public string Picked;

            // Takes the folder that is selected, or else the one being shown.
            int IControlEvents.OnButtonClicked(ICustomize c, uint id)
            {
                var d = (IDialog)c;
                IItem item; string path = null;
                try { d.GetCurrentSelection(out item); path = PathOf(item); } catch (Exception) { }
                if (path == null || !Directory.Exists(path))
                    try { d.GetFolder(out item); path = PathOf(item); } catch (Exception) { path = null; }
                if (path == null || !Directory.Exists(path)) return 0;
                Picked = path;
                d.Close(0);
                return 0;
            }
    
            int IControlEvents.OnItemSelected(ICustomize d, uint id, uint item) { return 0; }
            int IControlEvents.OnCheckButtonToggled(ICustomize d, uint id, bool on) { return 0; }
            int IControlEvents.OnControlActivating(ICustomize d, uint id) { return 0; }
            int IEvents.OnFileOk(IDialog d) { return 0; }
            int IEvents.OnFolderChanging(IDialog d, IItem folder) { return 0; }
            int IEvents.OnFolderChange(IDialog d) { return 0; }
            int IEvents.OnSelectionChange(IDialog d) { return 0; }
            int IEvents.OnShareViolation(IDialog d, IItem item, IntPtr response) { return 0; }
            int IEvents.OnTypeChange(IDialog d) { return 0; }
            int IEvents.OnOverwrite(IDialog d, IItem item, IntPtr response) { return 0; }
        }
    }
}
