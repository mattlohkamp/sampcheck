using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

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
        [DllImport("winmm.dll")] static extern uint midiInOpen(out IntPtr handle, uint id, Callback callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] static extern uint midiInStart(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint midiInReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern uint midiInClose(IntPtr handle);

        readonly Engine engine;
        readonly Callback callback;     // kept in a field so it is not collected while Windows holds it
        IntPtr handle;

        public volatile int Channel = 0;        // 0 = all, otherwise 1 to 16
        public volatile int Transpose = 0;
        public volatile bool Velocity = true;
        public volatile string Last = "";

        public MidiIn(Engine engine) { this.engine = engine; callback = OnMessage; }

        public static List<string> Devices()
        {
            var list = new List<string>();
            uint n = midiInGetNumDevs();
            for (uint i = 0; i < n; i++)
            {
                Caps caps;
                list.Add(midiInGetDevCaps((IntPtr)i, out caps, Marshal.SizeOf(typeof(Caps))) == 0 ? caps.Name : "Device " + (i + 1));
            }
            return list;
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
            Last = "";
            engine.AllOff();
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
                engine.NoteOn(note, Velocity ? b / 127.0 : 1);
                Last = Wave.NoteName(note) + ", velocity " + b + ", channel " + channel;
            }
            else if (status == 0x80 || status == 0x90) engine.NoteOff(note);
            else if (status == 0xB0 && a == 64) engine.Pedal(b >= 64);
            else if (status == 0xB0 && (a == 120 || a == 123)) engine.AllOff();
        }
    }
}
