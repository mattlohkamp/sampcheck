using System;
using System.Threading;

namespace SampCheck
{
    /// <summary>
    /// Smoothed copies of a wave that make high notes cheaper. A high note is read through a wide filter, which takes many samples for each one it puts out.
    /// The copies have the highest overtones removed already, so that reading every 2nd, 4th or 8th sample is enough, and sounds the same.
    /// They keep every sample in its place, so that a loop of any length still fits exactly. Each is made in the background when a note first needs it.
    /// </summary>
    public class Thin
    {
        public const int MaxSamples = 10000000;     // a longer wave goes without, as the copies would take too much memory
        const int Levels = 3, Reach = 31;           // how far the filter from one copy to the next reaches, in samples of the first

        class Copy { public float[] Left, Right; public int Lead, Wrap; }     // Lead samples come before the start. Wrap is as in Reader.At.

        static readonly float[] Weights = MakeWeights();
        readonly Wave wave;
        readonly int wrap, length, turn;            // the loop, as Reader.At takes it
        readonly object gate = new object();
        readonly Copy[] copies = new Copy[Levels + 1];
        volatile int ready;                         // copies 1 to this one can be used
        int wanted;
        volatile bool dropped;

        public Thin(Wave wave, int wrap, int length, int turn) { this.wave = wave; this.wrap = wrap; this.length = length; this.turn = turn; }

        public int Ready { get { return ready; } }
        public bool Fits(int wrap, int length, int turn) { return !dropped && this.wrap == wrap && this.length == length && this.turn == turn; }
        /// <summary>Stops making copies. The ones that are ready still work.</summary>
        public void Drop() { dropped = true; }

        /// <summary>The copy that suits a step, or 0 for the wave itself. Copy n is read at every 2^n-th sample, which has to be at most half a step.</summary>
        public static int LevelFor(double step) { return step >= 16 ? 3 : step >= 8 ? 2 : step >= 4 ? 1 : 0; }

        /// <summary>Asks for copies up to this one, and returns at once with the best that is ready.</summary>
        public int Want(int level)
        {
            if (level > wanted && !dropped && wave.Data.Length <= MaxSamples)
            {
                wanted = level;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    ThreadPriority before = Thread.CurrentThread.Priority;
                    try { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; Make(level); }
                    catch (OutOfMemoryException) { Drop(); }        // the notes play on without
                    finally { Thread.CurrentThread.Priority = before; }
                });
            }
            return Math.Min(level, ready);
        }

        /// <summary>Makes the copies up to this one, unless they are there.</summary>
        public void Make(int level)
        {
            lock (gate)
                while (ready < level && !dropped)
                {
                    int next = ready + 1, lead = Reach * ((1 << next) - 1);
                    // The first time through a loop follows what is before it, and later times follow its end. So the copy goes on past the end for
                    // as far as the filter reaches. From there on it repeats.
                    var c = new Copy { Lead = lead, Wrap = wrap + lead };
                    c.Left = Smooth(next, c, false);
                    if (wave.Right != null) c.Right = Smooth(next, c, true);
                    if (dropped) return;
                    copies[next] = c;
                    ready = next;
                }
        }

        // A windowed sinc that halves the bandwidth. Every other weight is 0, so only the odd ones are kept.
        static float[] MakeWeights()
        {
            var w = new float[(Reach + 1) / 2];
            for (int i = 0; i < w.Length; i++) w[i] = (float)(Reader.Weight((2 * i + 1) / 2.0) / 2);
            return w;
        }

        float[] Smooth(int level, Copy to, bool right)
        {
            const int Block = 4096;
            Copy from = copies[level - 1];
            float[] source = from != null ? (right ? from.Right : from.Left) : right ? wave.Right : wave.Data;
            int gap = 1 << (level - 1), side = Reach * gap, lead = from != null ? from.Lead : 0, end = from != null ? from.Wrap : wrap;
            var result = new float[to.Lead + to.Wrap];
            var part = new float[Block + 2 * side];
            for (int at = 0; at < result.Length && !dropped; at += Block)
            {
                int count = Math.Min(Block, result.Length - at);
                for (int i = 0; i < count + 2 * side; i++)
                {
                    long k = (long)at - to.Lead - side + i;
                    if (k >= end) k = length == 0 ? long.MinValue : end - length + (k - end) % length;
                    if (from == null && k >= turn) k = 2L * turn - 1 - k;       // on its way back
                    part[i] = k < -lead ? 0 : source[k + lead];
                }
                for (int i = 0; i < count; i++)
                {
                    int mid = i + side;
                    float sum = part[mid] * .5f;
                    for (int w = 0, off = gap; w < Weights.Length; w++, off += 2 * gap) sum += (part[mid - off] + part[mid + off]) * Weights[w];
                    result[at + i] = sum;
                }
            }
            return result;
        }

        /// <summary>The same as Reader.At with smooth interpolation, from a copy that is ready.</summary>
        public double At(int level, double pos, double step, out double right)
        {
            Copy c = copies[level];
            return Reader.Every(c.Left, c.Right, c.Lead, c.Wrap, length, 1 << level, pos, step, out right);
        }
    }
}
