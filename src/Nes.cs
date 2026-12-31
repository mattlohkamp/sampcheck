using System;
using System.Collections.Generic;
using System.Threading;

namespace SampCheck
{
    /// <summary>What to make of a loop. Hold plays what is before it and then the loop, as two samples. Once writes both out into one, for notes that needn't last longer than that. Only leaves out what is before the loop.</summary>
    public enum NesLoop { Hold, Once, Only }

    /// <summary>A sound as a sample for each key. They are made when they are first needed, or before that in the background.</summary>
    public class Bank
    {
        /// <summary>Rate is in samples per second. Scale is how far one of its samples is in the wave that is shown.</summary>
        public class Part { public Wave Wave; public double Rate, Scale; }

        readonly Part[] parts = new Part[128];
        readonly object[] gates = Array.ConvertAll(new object[128], o => new object());
        readonly Func<int, Part> make;
        public string LoopNote, Made = "";          // what became of the loop, and what it takes in samples, to show beside the button
        public double Round;                        // how long the loop is in the wave that is shown, before rounding, or 0 without one
        public int Start;                           // and where it starts there
        public bool Loops, Attack, Once;            // whether the file has a loop, and something before it, and whether they are written out into one sample

        public Bank(Func<int, Part> make) { this.make = make; }

        public Part Get(int key)
        {
            key = Math.Max(0, Math.Min(127, key));
            if (parts[key] == null) lock (gates[key]) if (parts[key] == null) parts[key] = make(key);
            return parts[key];
        }

        /// <summary>Makes the rest, starting with the keys closest to this one, until told to stop.</summary>
        public void Fill(int from, Func<bool> cancelled)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                ThreadPriority before = Thread.CurrentThread.Priority;
                try
                {
                    Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                    for (int off = 0; off < 128; off++)
                        foreach (int key in new[] { from + off, from - off })
                        {
                            if (cancelled()) return;
                            if (key >= 0 && key < 128) Get(key);
                        }
                }
                catch (OutOfMemoryException) { }        // keys that are played still try
                finally { Thread.CurrentThread.Priority = before; }
            });
        }
    }

    /// <summary>
    /// What a sound is like as a FamiTracker instrument, on the NES's sample channel. Every sample becomes one bit, which moves the level one step up or down out of 64.
    /// This is the best it can be: every key has samples of its own, at the fastest speed. A real game has no room for that, and shares them between keys at the 16 speeds there are, which dulls most of them.
    /// FamiTracker can only loop a sample as a whole. So a sound with something before its loop is two samples, one after the other. Only one plays at a time.
    /// </summary>
    public static class Nes
    {
        const double Clock = 1789773, Best = Clock / 54;
        static readonly int[] Periods = { 54, 72, 84, 106, 128, 142, 160, 190, 214, 226, 254, 286, 320, 340, 380, 428 };      // from the fastest, which FamiTracker calls 15, to the slowest, 0
        public const int Most = 4081;               // bytes in one sample
        const int Middle = 32, Top = 63, Fade = 330, Slowest = 6;       // the slowest speed to use at the root note, so that a long loop fits. It is a third of the fastest.

        /// <summary>The sound this many semitones above its root, as the NES holds it.</summary>
        class Cut
        {
            public readonly int Packed, Bytes;      // of the sample that loops, or of the only one. The bytes after the packed ones have no sound in them.
            public readonly int First;              // bytes in the one that plays before the loop
            public readonly int Times;              // how often the loop goes round in its sample, or 0 if it doesn't loop
            public readonly double Step, Rate = Best, Start;       // Start is where the loop starts, in the NES's samples
            public readonly bool Short;             // what is before the loop doesn't fit
            readonly double stretched, from;        // the step within the loop, and where its sample starts in the sound
            readonly int wrap, length, turn;

            public Cut(Wave w, double root, int up, bool once = false)
            {
                w.Unfold(LoopMode.Section, LoopWay.Saved, out wrap, out length, out turn);
                double speed = w.Rate * Math.Pow(2, (up + Math.Round(root) - root) / 12);
                if (length > 0 && !once)
                {
                    // A loop gets longer further down, so if it goes on at the root it does there too, however slow that is.
                    int slowest = up < 0 && new Cut(w, root, 0).Times > 0 ? Periods.Length - 1 : Slowest;
                    for (int i = 0; i <= slowest && Times == 0; i++) { Rate = Clock / Periods[i]; Fit(length * Rate / speed, out Times, out Bytes); }
                    if (Times == 0) Rate = Best;
                }
                Step = speed / Rate;
                if (Times > 0)
                {
                    int start = wrap - length;
                    Packed = Bytes; stretched = (double)Times * length / (Bytes * 8);
                    Start = start / Step;
                    if (start > 0)
                    {
                        // It goes on into the loop until its size is right, and the loop's sample takes over from there.
                        First = (int)Math.Min(Most, Math.Ceiling(Math.Max(0, Start / 8 - 1) / 16) * 16 + 1);
                        Short = First * 8 < Start;
                    }
                    from = Short ? start : First * 8 * Step;
                    return;
                }
                if (once && length > 0) { Packed = Bytes = Most; Short = (wrap - length) / Step >= Most * 8; return; }      // the loop goes round until it is full
                wrap = turn = w.Data.Length; length = 0;        // the whole file, once
                Packed = (int)Math.Min(Most, Math.Floor(wrap / Step + 1e-9) / 8);
                Bytes = Math.Min(Most, (Packed + 14) / 16 * 16 + 1);
            }

            // A sample is always one byte more than a multiple of 16. So a loop goes round as often as it takes to come out in tune, and is stretched over what is left.
            static void Fit(double round, out int times, out int bytes)
            {
                times = bytes = 0;
                double least = 35;      // cents
                for (int n = 1; n <= 200 && n * round < Most * 8 * 1.03 && least > 3; n++)
                {
                    int size = (int)Math.Max(1, Math.Min(Most / 16, Math.Round((n * round / 8 - 1) / 16))) * 16 + 1;
                    double off = Math.Abs(1200 * Math.Log(size * 8 / (n * round), 2));
                    if (off < least) { least = off; times = n; bytes = size; }
                }
            }

            public double At(float[] d, int i)
            {
                if (Times == 0 || i < First * 8) return Reader.At(d, wrap, length, i * Step, Step, Join.Smooth, turn);
                double before = Math.Ceiling(16 * Math.Max(1, stretched) / length) * length;       // as if it had gone round already
                return Reader.At(d, wrap, length, from + (i - First * 8) * stretched + before, stretched, Join.Smooth, turn);
            }

            /// <summary>How far into the loop its sample starts, in the NES's samples.</summary>
            public double Into { get { return (from - (wrap - length)) / stretched; } }
        }

        /// <summary>The wave as the NES would play it at its root note, with a bank for all the keys.</summary>
        public static Wave Convert(Wave file, NesLoop how = NesLoop.Hold)
        {
            double root = file.Root;       // it may be changed later
            bool once = how == NesLoop.Once && file.HasLoop, attack = file.HasLoop && file.LoopStart > 0;
            Wave w = how == NesLoop.Only && attack ? Loop(file) : file;
            var own = new Cut(w, root, 0, once);
            Wave shown = Make(w, own);
            var bank = shown.Bank = new Bank(key =>
            {
                var cut = new Cut(w, root, key - (int)Math.Round(root), once);
                return new Bank.Part { Wave = Make(w, cut), Rate = cut.Rate, Scale = once ? 1 : cut.Step / own.Step };
            });
            bank.Loops = file.HasLoop; bank.Attack = attack; bank.Once = once;
            if (own.Times > 0)
            {
                // The loop itself is shown once, as it is after it has settled. How often it goes round to fit, and what the level does at first, is no part of the sound.
                bank.Round = own.Bytes * 8.0 / own.Times;
                bank.Start = own.Short ? own.First * 8 : (int)own.Start;
                int round = Math.Max(1, (int)Math.Round(bank.Round)), all = own.Bytes * 8;
                var d = new float[bank.Start + round];
                Array.Copy(shown.Data, d, bank.Start);
                double into = own.Into % bank.Round;
                int skip = into <= 0 ? 0 : (int)Math.Round(bank.Round - into);
                for (int i = 0; i < round; i++) d[bank.Start + i] = shown.Data[shown.LoopStart + (skip + i) % all];
                shown.Data = d; shown.LoopStart = bank.Start; shown.LoopEnd = d.Length - 1;
            }
            else if (w.HasLoop && !once)
            {
                // Where the loop would be, only to be shown.
                int start = (int)Math.Round(w.LoopStart / own.Step), end = (int)Math.Min(own.Packed * 8, Math.Round((w.LoopEnd + 1) / own.Step));
                if (start < end) { shown.LoopStart = start; shown.LoopEnd = end - 1; shown.LoopFails = true; }
            }
            Describe(file, own, shown, once, w != file);
            return shown;
        }

        // Only the loop of a wave.
        static Wave Loop(Wave w)
        {
            Func<float[], float[]> cut = d => { if (d == null) return null; var part = new float[w.LoopLength]; Array.Copy(d, w.LoopStart, part, 0, part.Length); return part; };
            return new Wave { Path = w.Path, Rate = w.Rate, Data = cut(w.Data), Right = cut(w.Right), LoopStart = 0, LoopEnd = w.LoopLength - 1, Way = w.Way, Root = w.Root };
        }

        static Wave Make(Wave w, Cut cut)
        {
            byte[] coded = Encode(i => w.Right == null ? cut.At(w.Data, i) : (cut.At(w.Data, i) + cut.At(w.Right, i)) / 2, cut.First + cut.Packed, cut.First + cut.Bytes);
            int loop;
            float[] d = Decode(coded, cut.Times > 0 ? cut.First * 8 : -1, out loop);
            return new Wave { Path = w.Path, Rate = (int)Math.Round(cut.Rate), Data = d, LoopStart = loop, LoopEnd = loop < 0 ? -1 : d.Length - 1 };
        }

        // Gives a converted wave the details of the one it was made from, and says what became of it.
        static void Describe(Wave w, Cut cut, Wave made, bool once, bool only)
        {
            made.Root = w.Root;
            made.Info = w.Info;
            Action<string, string> add = (k, v) => made.Notes.Add(new KeyValuePair<string, string>(k, v));
            string second = (Most * 8 / Best).ToString("0.00") + " s";
            add("NES size", (cut.First > 0 ? cut.First.ToString("N0") + " + " : "") + cut.Bytes.ToString("N0") + " bytes");
            add("NES speed", cut.Rate.ToString("N0") + " Hz");
            if (cut.Times > 1) add("NES loop", "baked to fit: " + cut.Times + "x");       // one round would seldom be in tune at a size there is
            if (cut.Short) add("", "attack cut short to fit");
            if (cut.Times > 0 && cut.Rate < Best - 1) add("", "slower and duller, to fit the loop");
            if (once) made.Bank.Made = "1 second DPCM sample with " + (cut.Short ? "attack and" : w.LoopStart > 0 ? "attack, loop, and" : "loop and") + " envelope baked in";
            else if (w.HasLoop && cut.Times == 0) add("", "loop too long, plays once");
            if (cut.Times == 0 && !once && w.Data.Length / cut.Step >= (Most + 1) * 8) add("", "cut to the first " + second);
            if ((cut.Times > 0 || once) && w.Data.Length > w.LoopEnd + 1) add("", "end after the loop left out");
            if (only) made.Bank.Made = (cut.Times > 0 ? "looped, " : "") + "attack section discarded";
            if (cut.First > 0) made.Bank.Made = "split into 2 DPCM samples: attack, and loop";
            string next = " Click for one sample of up to " + second;
            made.Bank.LoopNote = !w.HasLoop ? "This sound has no loop"
                : once ? "One sample, with the loop written out. Click " + (w.LoopStart > 0 ? "for just the loop" : "to hold notes for as long as you like")
                : cut.Times == 0 ? "The loop is too long for the NES, so this plays once." + (only ? " Click to hear the attack too" : next)
                : only ? "Just the loop. Click to hear the attack too"
                : "Notes hold, as the loop is a sample of its own." + next;
        }

        /// <summary>One bit for each sample: up if the sound is at least as high as the level so far. The space that is left goes up and down in place.</summary>
        public static byte[] Encode(Func<int, double> sample, int packed, int bytes)
        {
            var coded = new byte[bytes];
            int level = Middle;
            for (int i = 0; i < packed * 8; i++)
            {
                bool up = (int)(sample(i) * 32) + Middle >= level;
                if (up) coded[i / 8] |= (byte)(1 << i % 8);
                level = Move(level, up);
            }
            for (int i = packed; i < bytes; i++) coded[i] = 0x55;
            return coded;
        }

        static int Move(int level, bool up) { return up ? Math.Min(Top, level + 1) : Math.Max(0, level - 1); }

        /// <summary>Plays it once if start is negative. Otherwise it goes on from start to the end until it comes round to the same level. Nothing puts the level back, so a loop can wander at first. The last time round starts at loop.</summary>
        public static float[] Decode(byte[] coded, int start, out int loop)
        {
            const int Enough = 100000;      // 3 seconds, after which a long loop jumps back by a step or two
            var d = new List<float>();
            int level = Middle, before, i = 0;
            for (; i < start; i++) d.Add(Out(level = Move(level, Bit(coded, i))));
            do
            {
                loop = start < 0 ? -1 : d.Count;
                before = level;
                for (i = Math.Max(0, start); i < coded.Length * 8; i++) d.Add(Out(level = Move(level, Bit(coded, i))));
            }
            while (start >= 0 && level != before && d.Count < Enough);
            // The NES stays at the last level. That is silent, but stopping there would click.
            if (start < 0) for (i = 1; i <= Fade; i++) d.Add(Out(level) * (1 - (float)i / Fade));
            return d.ToArray();
        }

        static bool Bit(byte[] coded, int i) { return (coded[i / 8] >> i % 8 & 1) == 1; }

        /// <summary>The level that a decoded sample stands for.</summary>
        static int Level(float x) { return (int)Math.Round(22638 / (1 / (x * Volts(127) / 2 + Volts(Middle * 2)) - 100) / 2); }

        /// <summary>What one note plays, with its loudness baked in: it is encoded again, so quiet parts have only a few levels to move between. At full loudness that changes nothing.</summary>
        public class Baker
        {
            const int Size = 1024;
            readonly float[] made = new float[Size];
            long count;
            int level = Middle;

            /// <summary>The same as Join.CleanSteps does with a wave. The position can only go up.</summary>
            public double At(float[] d, int wrap, int length, double pos, double step, double gain)
            {
                double wide = Math.Min(step, 16);
                for (long last = (long)Math.Floor(pos + Reader.Reach * wide); count <= last; count++)
                {
                    long i = count < wrap ? count : length > 0 ? wrap - length + (count - wrap) % length : -1;
                    if (i < 0) { made[count % Size] = 0; continue; }
                    double to = Middle + (Level(d[i]) - Middle) * gain;
                    level = Move(level, to > level || to == level && level > 0);
                    made[count % Size] = Out(level);
                }
                return Reader.Held(made, pos, wide);
            }
        }

        // The chip is a little louder for the lower levels than for the higher ones.
        static float Out(int level) { return (float)(2 * (Volts(level * 2) - Volts(Middle * 2)) / Volts(127)); }
        static double Volts(int level) { return level == 0 ? 0 : 1 / (100 + 22638.0 / level); }
    }
}
