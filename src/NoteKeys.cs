using System;
using System.Runtime.InteropServices;

namespace SampCheck
{
    /// <summary>The computer keyboard as a piano, as in a tracker. Keys go by where they are, not by what is printed on them, so the shape is the same on every keyboard layout.
    /// The comments name the keys as on a US keyboard.</summary>
    public static class NoteKeys
    {
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);

        // Scan codes, a semitone apart. Z is C3 and Q is C4. The rows overlap.
        static readonly int[] Lower = { 0x2C, 0x1F, 0x2D, 0x20, 0x2E, 0x2F, 0x22, 0x30, 0x23, 0x31, 0x24, 0x32, 0x33, 0x26, 0x34, 0x27, 0x35 };     // Z S X D C V G B H N J M , L . ; /
        static readonly int[] Upper = { 0x10, 0x03, 0x11, 0x04, 0x12, 0x13, 0x06, 0x14, 0x07, 0x15, 0x08, 0x16, 0x17, 0x0A, 0x18, 0x0B, 0x19 };     // Q 2 W 3 E R 5 T 6 Y 7 U I 9 O 0 P
        public const int OctaveDown = 0x0C, OctaveUp = 0x0D;      // - and =, right of the 0

        /// <summary>Which key a key message is about. Keys that share a scan code, such as / and the number pad's, are told apart by 0x100.</summary>
        public static int Scan(IntPtr wParam, IntPtr lParam)
        {
            int scan = (int)((long)lParam >> 16) & 0x1FF;
            return scan != 0 ? scan : (int)MapVirtualKey((uint)((long)wParam & 0xFFFF), 0);       // some programs that send keys leave it out
        }

        /// <summary>The MIDI note of a key, or -1 if it has none.</summary>
        public static int Note(int scan)
        {
            int i = Array.IndexOf(Lower, scan), j = Array.IndexOf(Upper, scan);
            return i >= 0 ? 48 + i : j >= 0 ? 60 + j : -1;
        }
    }
}
