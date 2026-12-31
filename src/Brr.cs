using System;
using System.Collections.Generic;

namespace SampCheck
{
    /// <summary>
    /// What a sound is like after the SNES's own compression. Every 16 samples become a block of 9 bytes: 16 steps of 4 bits, all at one size, added to one of four guesses from the two samples before.
    /// A loop goes back to the start of a block, and always from the end of the sound. It never goes backward, and never stops.
    /// </summary>
    public static class Brr
    {
        public const int Block = 16, Bytes = 9, Memory = 65536;

        /// <summary>The wave as the SNES would have it. Null if cancelled.</summary>
        public static Wave Convert(Wave w, Func<bool> cancelled = null)
        {
            int wrap, length, turn;
            w.Unfold(LoopMode.Section, LoopWay.Saved, out wrap, out length, out turn);
            int start = wrap - length, from = length > 0 ? start / Block * Block : -1;
            int count = (int)Math.Min(int.MaxValue / Block * (long)Block, ((long)wrap + Block - 1) / Block * Block);
            var made = new Wave { Path = w.Path, Rate = w.Rate, LoopStart = from, LoopEnd = from < 0 ? -1 : count - 1 };
            for (int side = 0; side < (w.Right == null ? 1 : 2); side++)
            {
                float[] d = side == 0 ? w.Data : w.Right;
                byte[] coded = Encode(i =>
                {
                    if (i >= wrap) { if (length == 0) return 0; i = start + (i - wrap) % length; }     // the last block is filled up from the loop, or with silence
                    return d[i < turn ? i : 2 * turn - 1 - i];
                }, count, from, cancelled);
                if (coded == null) return null;
                if (side == 0) made.Data = Decode(coded); else made.Right = Decode(coded);
            }
            Describe(w, made);
            return made;
        }

        /// <summary>Gives a converted wave the details of the one it was made from, and adds what became of it.</summary>
        public static void Describe(Wave w, Wave made)
        {
            made.Root = w.Root;
            made.Info = new List<KeyValuePair<string, string>>(w.Info);
            int row = 0;        // first, as they are what one listens for
            Action<string, string> add = (k, v) => made.Info.Insert(row++, new KeyValuePair<string, string>(k, v));
            long size = (long)made.Data.Length / Block * Bytes * (made.Right == null ? 1 : 2);
            add("SNES size", size.ToString("N0") + " bytes" + (size > Memory ? ", too big for its 64 KB" : ""));
            if (!w.HasLoop) return;
            int wrap, length, turn;
            w.Unfold(LoopMode.Section, LoopWay.Saved, out wrap, out length, out turn);
            bool starts = (wrap - length) % Block == 0, fits = length % Block == 0;
            if (starts && fits) add("SNES loop", "fits");
            else
            {
                double cents = 1200 * Math.Log((double)length / made.LoopLength, 2);
                add("SNES loop", "doesn't fit: " + (starts ? "" : "start " + (wrap - length).ToString("N0") + (fits ? "" : " and ")) + (fits ? "" : "length " + length.ToString("N0")) + (!starts && !fits ? " aren't multiples of 16" : " isn't a multiple of 16"));
                // Only a loop short enough to be heard as a note goes out of tune. A longer one clicks or drifts.
                if (length < w.Rate / 20 && Math.Abs(cents) >= .5) add("SNES tuning", cents.ToString("+0;-0") + " cents in the loop");
            }
            if (w.Data.Length > turn) add("SNES cuts", (w.Data.Length - turn).ToString("N0") + " samples after the loop");
        }

        /// <summary>Packs count samples, a multiple of 16. Tries every guess and size for each block, and keeps the closest. The first block and the one a loop starts with guess nothing, so that every time round is the same.</summary>
        public static byte[] Encode(Func<int, float> sample, int count, int loop, Func<bool> cancelled = null)
        {
            var coded = new byte[count / Block * Bytes];
            var want = new int[Block];
            int[] steps = new int[Block], best = new int[Block];
            int last = 0, before = 0;
            for (int at = 0, to = 0; at < count; at += Block, to += Bytes)
            {
                if (at % 65536 == 0 && cancelled != null && cancelled()) return null;
                for (int i = 0; i < Block; i++) want[i] = (int)Math.Round(Math.Max(-1f, Math.Min(1f, sample(at + i))) * 32767);
                long least = long.MaxValue;
                int bestGuess = 0, bestSize = 0, bestLast = 0, bestBefore = 0;
                for (int guess = 0; guess < (at == 0 || at == loop ? 1 : 4); guess++)
                    for (int size = 0; size <= 12; size++)
                    {
                        long error = 0;
                        int one = last, two = before;
                        for (int i = 0; i < Block && error < least; i++)
                        {
                            int low = (want[i] - 2 * Guess(guess, one, two)) >> size, near = 0, step = 0;
                            long off = long.MaxValue;
                            for (int k = 0; k < 2; k++)
                            {
                                int s = Math.Max(-8, Math.Min(7, low + k)), got = Next(s, size, guess, one, two);
                                long e = (long)(got - want[i]) * (got - want[i]);
                                if (e < off) { off = e; near = got; step = s; }
                            }
                            error += off; steps[i] = step;
                            two = one; one = near;
                        }
                        if (error >= least) continue;
                        least = error; bestGuess = guess; bestSize = size; bestLast = one; bestBefore = two;
                        Array.Copy(steps, best, Block);
                    }
                last = bestLast; before = bestBefore;
                coded[to] = (byte)(bestSize << 4 | bestGuess << 2 | (at + Block >= count ? (loop >= 0 ? 3 : 1) : 0));
                for (int i = 0; i < Block; i += 2) coded[to + 1 + i / 2] = (byte)((best[i] & 15) << 4 | best[i + 1] & 15);
            }
            return coded;
        }

        public static float[] Decode(byte[] coded)
        {
            var d = new float[coded.Length / Bytes * Block];
            int last = 0, before = 0;
            for (int i = 0; i < d.Length; i++)
            {
                int block = i / Block * Bytes, head = coded[block], pair = coded[block + 1 + i % Block / 2];
                int step = (sbyte)(i % 2 == 0 ? pair & 0xF0 : pair << 4) >> 4, next = Next(step, head >> 4, head >> 2 & 3, last, before);
                before = last; last = next;
                d[i] = next / 32768f;
            }
            return d;
        }

        // The sums of the real chip, which works with half values and rounds them its own way.
        static int Guess(int guess, int last, int before)
        {
            int b = before >> 1;
            return guess == 0 ? 0 : guess == 1 ? (last >> 1) + (-last >> 5) : guess == 2 ? last - b + (b >> 4) + (last * -3 >> 6) : last - b + (last * -13 >> 7) + (b * 3 >> 4);
        }

        static int Next(int step, int size, int guess, int last, int before)
        {
            int s = (step << size >> 1) + Guess(guess, last, before);
            return (short)(Math.Max(-32768, Math.Min(32767, s)) * 2);      // too loud wraps round, as it does there
        }
    }
}
