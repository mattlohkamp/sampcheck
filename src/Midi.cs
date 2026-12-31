using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SampCheck
{
    /// <summary>One MIDI input, sent straight to the engine.</summary>
    public class MidiIn : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Caps
        {
            public ushort Mid, Pid;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            public uint Support;
        }

        delegate void Callback(IntPtr handle, uint message, IntPtr instance, IntPtr p1, IntPtr p2);

        [DllImport("winmm.dll")] static extern uint midiInGetNumDevs();
        [DllImport("winmm.dll", EntryPoint = "midiInGetDevCapsW", CharSet = CharSet.Unicode)] static extern uint midiInGetDevCaps(IntPtr id, out Caps caps, int size);
        [DllImport("winmm.dll")] static extern uint midiInMessage(IntPtr id, uint message, out uint size, IntPtr none);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint midiInMessage(IntPtr id, uint message, StringBuilder text, IntPtr size);
        [DllImport("winmm.dll")] static extern uint midiInOpen(out IntPtr handle, uint id, Callback callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] static extern uint midiInStart(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint midiInReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint midiInClose(IntPtr handle);

        readonly Engine engine;
        readonly Callback callback;     // kept in a field so it is not collected while Windows holds it
        IntPtr handle;
        readonly bool[] held = new bool[128];       // the notes it has started

        public bool IsOpen { get { return handle != IntPtr.Zero; } }
        public volatile int Channel = 0;        // 0 = all, otherwise 1 to 16
        public volatile int Transpose = 0;
        public volatile bool Velocity = true;
        public volatile string Last = "";

        public MidiIn(Engine engine) { this.engine = engine; callback = OnMessage; }

        public static List<MidiDevice> Devices()
        {
            var list = new List<MidiDevice>();
            uint n = midiInGetNumDevs();
            for (uint i = 0; i < n; i++)
            {
                Caps caps;
                string name = midiInGetDevCaps((IntPtr)i, out caps, Marshal.SizeOf(typeof(Caps))) == 0 ? caps.Name : "Device " + (i + 1);
                list.Add(new MidiDevice { Name = name, Better = MidiNames.Better(name, PathOf(i)) });
            }
            return list;
        }

        // What Windows opens the device by, or nothing if it won't say.
        static string PathOf(uint device)
        {
            const uint Ask = 0x80C, AskSize = 0x80D;
            uint size;
            if (midiInMessage((IntPtr)device, AskSize, out size, IntPtr.Zero) != 0 || size < 2 || size > 4096) return "";
            var path = new StringBuilder((int)size);
            return midiInMessage((IntPtr)device, Ask, path, (IntPtr)size) == 0 ? path.ToString() : "";
        }

        /// <summary>Returns null, or a reason it could not open.</summary>
        public string Open(int device)
        {
            Close();
            if (device < 0) return null;
            uint error = midiInOpen(out handle, (uint)device, callback, IntPtr.Zero, 0x30000);
            if (error != 0)
            {
                handle = IntPtr.Zero;
                return error == 4 ? "in use by another program" : "error " + error;
            }
            midiInStart(handle);
            return null;
        }

        public void Close()
        {
            if (handle == IntPtr.Zero) return;
            midiInReset(handle);
            midiInClose(handle);
            handle = IntPtr.Zero;
            Release();
        }

        /// <summary>Lets go of its own notes and pedal. Anything else that sounds goes on.</summary>
        public void Release()
        {
            Last = "";
            engine.Pedal(false);
            for (int i = 0; i < held.Length; i++) if (held[i]) { held[i] = false; engine.NoteOff(i); }
        }

        public void Dispose() { Close(); }

        void OnMessage(IntPtr h, uint message, IntPtr instance, IntPtr p1, IntPtr p2)
        {
            if (message == 0x3C3) Handle((int)(p1.ToInt64() & 0xFFFFFF));
        }

        public void Handle(int data)
        {
            int status = data & 0xF0, channel = (data & 0x0F) + 1, a = (data >> 8) & 0x7F, b = (data >> 16) & 0x7F;
            if (status >= 0xF0 || (Channel != 0 && channel != Channel)) return;
            int note = a + Transpose;
            if (status == 0x90 && b > 0)
            {
                if (note >= 0 && note < 128) held[note] = true;
                engine.NoteOn(note, Velocity ? b / 127.0 : 1);
                Last = Wave.NoteName(note) + ", velocity " + b + ", channel " + channel;
            }
            else if (status == 0x80 || status == 0x90) { if (note >= 0 && note < 128) held[note] = false; engine.NoteOff(note); }
            else if (status == 0xB0 && a == 64) engine.Pedal(b >= 64);
            else if (status == 0xB0 && (a == 120 || a == 123)) engine.AllOff();
        }
    }

    /// <summary>
    /// Settles which SampCheck window has a MIDI device when several are open: the one that was used last.
    /// They tell each other with window messages, which a window of its own receives, so that they need not know of each other.
    /// </summary>
    public class MidiTurn : NativeWindow, IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr from, IntPtr used);

        readonly Action take, give;
        readonly int given = RegisterWindowMessage("SampCheck MIDI given");
        int mine, free;         // the messages for this device: it is mine now, and nobody has it any more
        string device;
        int used = Environment.TickCount;

        /// <summary>Whether another window has the device.</summary>
        public bool Waiting { get; private set; }

        /// <summary>Take is called when the device may have come free, and give when another window wants it.</summary>
        public MidiTurn(Action take, Action give)
        {
            this.take = take; this.give = give;
            CreateHandle(new CreateParams { Caption = "SampCheck MIDI" });
        }

        static void Tell(IntPtr window, int message, IntPtr from, int used) { PostMessage(window, message, from, (IntPtr)used); }
        void TellAll(int message) { Tell((IntPtr)0xFFFF, message, Handle, used); }

        /// <summary>Which device this window wants from now on, or null for none.</summary>
        public void Want(string name)
        {
            if (device != null && device != name && !Waiting) TellAll(free);
            device = name;
            Waiting = false;
            if (name == null) return;
            mine = RegisterWindowMessage("SampCheck MIDI mine: " + name);
            free = RegisterWindowMessage("SampCheck MIDI free: " + name);
            TellAll(mine);
        }

        /// <summary>The user has gone to this window, so it comes before the others.</summary>
        public void Use()
        {
            used = Environment.TickCount;
            if (device == null) return;
            Waiting = false;
            TellAll(mine);
            take();
        }

        protected override void WndProc(ref Message m)
        {
            if (device != null && m.WParam != Handle)
            {
                if (m.Msg == mine)
                {
                    int later = (int)m.LParam.ToInt64() - used;
                    if (later > 0 || (later == 0 && m.WParam.ToInt64() > Handle.ToInt64()))
                    {
                        Waiting = true;
                        give();
                        Tell(m.WParam, given, Handle, used);
                    }
                    else Tell(m.WParam, mine, Handle, used);       // that one was used before this one
                    return;
                }
                if (m.Msg == free && Waiting) { Waiting = false; TellAll(mine); take(); return; }
                if (m.Msg == given && !Waiting) { take(); return; }
            }
            base.WndProc(ref m);
        }

        public void Dispose() { Want(null); DestroyHandle(); }
    }
}
