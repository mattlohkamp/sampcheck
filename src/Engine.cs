using System;
using System.Collections.Generic;

namespace SampCheck
{
    /// <summary>
    /// How to get from one sample to the next. Cosine and Cubic are curves through the samples. Gaussian blends four of them, much as the SNES did, which dulls the sound.
    /// CleanSteps are steps without the overtones that are too high to play and would come out off key. Amiga is the same through a soft lowpass filter, like the one in an Amiga 500.
    /// </summary>
    public enum Join { Smooth, Straight, Steps, Cosine, Cubic, Gaussian, CleanSteps, Amiga }

    /// <summary>Section is the loop stored in the file. Without one, the file plays once.</summary>
    public enum LoopMode { Off, Section, Whole }

    /// <summary>Which way a loop goes round. Saved is what the file says. Ping-pong goes back and forth. Backward plays up to the end of the loop, then the loop in reverse, over and over.</summary>
    public enum LoopWay { Saved, Forward, PingPong, Backward }

    /// <summary>How one line of the envelope gets from one level to the next. Tension bends it: 0 is straight, above it starts fast and ends slowly, and below it is the other way round.</summary>
    public class Curve
    {
        public const double Max = 10;
        double tension;
        public double Tension { get { return tension; } set { tension = Math.Abs(value) < .001 ? 0 : Math.Max(-Max, Math.Min(Max, value)); } }

        /// <summary>How far along it is halfway through, from 0 to 1. Setting it bends the line through there, as far as it goes.</summary>
        public double Middle
        {
            get { return 1 / (1 + Math.Exp(-tension / 2)); }
            set { double m = Math.Max(.001, Math.Min(.999, value)); Tension = 2 * Math.Log(m / (1 - m)); }
        }

        /// <summary>From 0 to 1 as t goes 0 to 1. What is left shrinks at a steady rate, as it does in a real decay.</summary>
        public double Rise(double t)
        {
            if (t >= 1) return 1;
            double k = tension;     // once, as it can change while the sound reads it
            return t <= 0 ? 0 : k == 0 ? t : (1 - Math.Exp(-k * t)) / (1 - Math.Exp(-k));
        }
        public double Fall(double t) { return 1 - Rise(t); }
    }

    /// <summary>Envelope settings. Times are in seconds, sustain is 0 to 1.</summary>
    public class Envelope
    {
        public const double MaxA = 5, MaxD = 20, MaxR = 10;
        public double A = 0, D = 0.3, S = 0.7, R = 0.2;
        public readonly Curve Attack = new Curve(), Decay = new Curve(), Release = new Curve();     // sustain is always level
    }

    /// <summary>Reads between the samples of a wave, following its loop.</summary>
    public static class Reader
    {
        const int Zero = 16, Res = 256;     // sinc half-width in samples, table steps per sample
        static readonly float[] Table = MakeTable();

        static readonly float[] Sums = MakeSums();

        static double Bessel(double x)
        {
            double sum = 1, term = 1;
            for (int k = 1; k < 30; k++) { term *= x / (2 * k) * (x / (2 * k)); sum += term; }
            return sum;
        }

        static float[] MakeTable()
        {
            var t = new float[Zero * Res + 2];
            t[0] = 1;
            for (int i = 1; i < Zero * Res; i++)
            {
                double x = (double)i / Res, r = x / Zero;
                t[i] = (float)(Math.Sin(Math.PI * x) / (Math.PI * x) * Bessel(8 * Math.Sqrt(1 - r * r)) / Bessel(8));
            }
            return t;
        }

        // The area under the sinc up to each point, from 0 on its far left to 1 on its far right.
        static float[] MakeSums()
        {
            var t = new float[2 * Zero * Res + 2];
            double sum = 0;
            for (int i = 1; i < t.Length; i++) { sum += (Table[Math.Min(Zero * Res, Math.Abs(i - 1 - Zero * Res))] + Table[Math.Min(Zero * Res, Math.Abs(i - Zero * Res))]) / 2.0; t[i] = (float)sum; }
            for (int i = 0; i < t.Length; i++) t[i] = (float)(t[i] / sum);
            return t;
        }

        static double Sum(double x)
        {
            x = (x + Zero) * Res;
            if (x <= 0) return 0;
            if (x >= 2 * Zero * Res) return 1;
            int i = (int)x;
            return Sums[i] + (Sums[i + 1] - Sums[i]) * (x - i);
        }

        // Steps with everything above the highest note that can be played filtered out: each sample counts for as much of the filter as its step covers.
        static double Clean(float[] d, float[] r, int wrap, int len, double pos, double step, out double right, int turn, long stop)
        {
            right = 0;
            double wide = Math.Min(step, 16), half = Zero * wide;
            long first = Math.Max(0, (long)Math.Floor(pos - half)), last = (long)Math.Floor(pos + half);
            if (len == 0) last = Math.Min(last, wrap - 1);
            else if (stop < long.MaxValue) last = Math.Min(last, stop + d.Length - turn - 1);
            if (first > last) return 0;
            long at = first < wrap ? first : wrap - len + (first - wrap) % len;
            double sum = 0, other = 0, before = Sum((first - pos) / wide);
            for (long k = first; k <= last; k++)
            {
                double after = Sum((k + 1 - pos) / wide), weight = after - before;
                before = after;
                long from = k >= stop ? turn + (k - stop) : at < turn ? at : 2L * turn - 1 - at;
                sum += d[from] * weight;
                if (r != null) other += r[from] * weight;
                if (++at == wrap) at = wrap - len;
            }
            right = other;
            return sum;
        }

        public const int Reach = Zero;

        /// <summary>The same for the latest samples of an endless wave, in a list that starts over when it is full.</summary>
        internal static double Held(float[] ring, double pos, double wide)
        {
            long first = Math.Max(0, (long)Math.Floor(pos - Zero * wide)), last = (long)Math.Floor(pos + Zero * wide);
            double sum = 0, before = Sum((first - pos) / wide);
            for (long k = first; k <= last; k++)
            {
                double after = Sum((k + 1 - pos) / wide);
                sum += ring[k % ring.Length] * (after - before);
                before = after;
            }
            return sum;
        }

        // The weights of the samples before, at, after and two after a position, which is f past the second.
        static void Four(Join join, double f, out double a, out double b, out double c, out double e)
        {
            if (join == Join.Cubic)
            {
                a = f * (-.5 + f * (1 - .5 * f)); b = 1 + f * f * (1.5 * f - 2.5);
                c = f * (.5 + f * (2 - 1.5 * f)); e = f * f * (.5 * f - .5);
                return;
            }
            const double Narrow = 1.26;     // about as wide as the one in the SNES
            a = Math.Exp(-Narrow * (1 + f) * (1 + f)); b = Math.Exp(-Narrow * f * f); c = Math.Exp(-Narrow * (1 - f) * (1 - f)); e = Math.Exp(-Narrow * (2 - f) * (2 - f));
            double all = a + b + c + e;
            a /= all; b /= all; c /= all; e /= all;
        }

        /// <summary>After reaching wrap, the last len samples before it repeat. If len is 0 it ends there. Position counts up without wrapping. Step is how far it moves per output sample.
        /// From turn on, if there is one, it reads back through the samples before turn. See Wave.Unfold.
        /// At stop, if there is one, the loop is over, and the samples after it follow. That needs turn, which is also where the loop ends in the file.</summary>
        public static double At(float[] d, int wrap, int len, double pos, double step, Join join, int turn = int.MaxValue, long stop = long.MaxValue)
        {
            double none;
            return At(d, null, wrap, len, pos, step, join, out none, turn, stop);
        }

        /// <summary>The same for both sides of a stereo wave at once, which is quicker than one after the other. The second may be null.</summary>
        public static double At(float[] d, float[] r, int wrap, int len, double pos, double step, Join join, out double right, int turn = int.MaxValue, long stop = long.MaxValue)
        {
            right = 0;
            long i = (long)Math.Floor(pos);
            if (join == Join.Steps)
            {
                if (r != null) right = Get(r, i, wrap, len, turn, stop);
                return Get(d, i, wrap, len, turn, stop);
            }
            if (join == Join.CleanSteps || join == Join.Amiga) return Clean(d, r, wrap, len, pos, step, out right, turn, stop);
            if (join == Join.Cubic || join == Join.Gaussian)
            {
                double a, b, c, e;
                Four(join, pos - i, out a, out b, out c, out e);
                if (r != null) right = Get(r, i - 1, wrap, len, turn, stop) * a + Get(r, i, wrap, len, turn, stop) * b + Get(r, i + 1, wrap, len, turn, stop) * c + Get(r, i + 2, wrap, len, turn, stop) * e;
                return Get(d, i - 1, wrap, len, turn, stop) * a + Get(d, i, wrap, len, turn, stop) * b + Get(d, i + 1, wrap, len, turn, stop) * c + Get(d, i + 2, wrap, len, turn, stop) * e;
            }
            if (join == Join.Straight || join == Join.Cosine)
            {
                double f = join == Join.Cosine ? (1 - Math.Cos(Math.PI * (pos - i))) / 2 : pos - i, a = Get(d, i, wrap, len, turn, stop);
                if (r != null) { double b = Get(r, i, wrap, len, turn, stop); right = b + (Get(r, i + 1, wrap, len, turn, stop) - b) * f; }
                return a + (Get(d, i + 1, wrap, len, turn, stop) - a) * f;
            }
            // Windowed sinc. Going up in pitch lowers the cutoff so that overtones do not fold back.
            double cut = step > 1 ? 1 / Math.Min(step, 16) : 1, half = Zero / cut;
            long first = Math.Max(0, (long)Math.Ceiling(pos - half)), last = (long)Math.Floor(pos + half);
            if (len == 0) last = Math.Min(last, wrap - 1);
            else if (stop < long.MaxValue) last = Math.Min(last, stop + d.Length - turn - 1);
            if (first > last) return 0;
            long at = first < wrap ? first : wrap - len + (first - wrap) % len;
            double sum = 0, other = 0;
            for (long k = first; k <= last; k++)
            {
                double x = Math.Abs(pos - k) * cut * Res;
                int xi = (int)x;
                if (xi < Zero * Res)
                {
                    double weight = Table[xi] + (Table[xi + 1] - Table[xi]) * (x - xi);
                    long from = k >= stop ? turn + (k - stop) : at < turn ? at : 2L * turn - 1 - at;
                    sum += d[from] * weight;
                    if (r != null) other += r[from] * weight;
                }
                if (++at == wrap) at = wrap - len;
            }
            right = other * cut;
            return sum * cut;
        }

        /// <summary>The filter's weight this many samples from its middle.</summary>
        public static double Weight(double x) { return x >= Zero ? 0 : Table[(int)Math.Round(x * Res)]; }

        /// <summary>Smooth interpolation from every gap-th sample only, for Thin. The first lead samples come before position 0.</summary>
        internal static double Every(float[] d, float[] r, int lead, int wrap, int len, int gap, double pos, double step, out double right)
        {
            right = 0;
            double cut = 1 / Math.Min(step, 16), half = Zero / cut;
            long first = (long)Math.Ceiling(Math.Max(pos - half, -lead) / gap) * gap, last = (long)Math.Floor(pos + half);
            if (len == 0) last = Math.Min(last, wrap - 1);
            if (first > last) return 0;
            long at = first < wrap ? first : wrap - len + (first - wrap) % len;
            double sum = 0, other = 0;
            for (long k = first; k <= last; k += gap)
            {
                double x = Math.Abs(pos - k) * cut * Res;
                int xi = (int)x;
                if (xi < Zero * Res)
                {
                    double weight = Table[xi] + (Table[xi + 1] - Table[xi]) * (x - xi);
                    sum += d[at + lead] * weight;
                    if (r != null) other += r[at + lead] * weight;
                }
                at += gap;
                if (at >= wrap && len > 0) at = wrap - len + (at - wrap) % len;
            }
            right = other * cut * gap;
            return sum * cut * gap;
        }

        static double Get(float[] d, long i, int wrap, int len, int turn, long stop)
        {
            if (i < 0) return 0;
            if (i >= stop) { i = turn + (i - stop); return i < d.Length ? d[i] : 0; }
            if (i >= wrap)
            {
                if (len == 0) return 0;
                i = wrap - len + (i - wrap) % len;
            }
            return d[i < turn ? i : 2L * turn - 1 - i];
        }
    }

    /// <summary>Where a note is in the wave, in samples, and how loud it is, from 0 to 1.</summary>
    public struct Head { public double Pos, Level; }

    /// <summary>Plays the selected wave. Every public method is safe to call from any thread.</summary>
    public class Engine
    {
        class Voice
        {
            public Wave Home, Wave;             // the one that is shown, and what plays, which is another if it has a bank
            public double Scale = 1;            // from a position in what plays to one in what is shown
            public Thin Thin;                   // null if the loop has a play count, which it can't do
            public Nes.Baker Baker;             // if it has a bank
            public double Leave = double.PositiveInfinity;      // where it has to let go, to be done by its end
            public bool Quick;                  // it is only cut off, which is no part of the envelope
            public bool Pedal;
            public int Wrap, Length, Turn;     // the loop, as Reader.At takes it
            public long Stop;                   // where the loop is over
            public double End;                  // where the sound is over, or infinity
            public int Note, Stage;             // stages: 0 attack, 1 decay, 2 sustain, 3 release
            public double Pos, Ratio, Gain, Phase, Level, From, ReleaseTime;
            public double Low, LowRight;        // what the Amiga's filter has let through so far
            public double Target, Bend, Sliding;       // the ratio it slides to, how fast its logarithm changes, and the seconds left
            public double Hold = -1;           // seconds until a preview lets go, or negative for a played note
        }

        const int MaxVoices = 32;
        readonly object gate = new object();
        readonly List<Voice> voices = new List<Voice>();
        readonly bool[] down = new bool[128];
        readonly List<int> keys = new List<int>();          // the ones that are down, the latest last
        readonly double[] struck = new double[128];         // and how hard
        Wave wave;
        Thin thin;              // for the wave with the loop that was last played
        bool pedal;

        public readonly Envelope Env = new Envelope();
        public volatile Join Join = Join.Smooth;
        public volatile LoopMode Loop = LoopMode.Section;
        public volatile LoopWay Way = LoopWay.Saved;
        public volatile float Volume = 0.4f;
        public volatile bool Mono;          // one note at a time, the latest
        public volatile float Glide;        // seconds that one note takes to slide to the next while Mono, or 0 to start each afresh
        public volatile bool Light;         // play high notes from smoothed copies, which is quicker. See Thin.

        public Wave Wave
        {
            get { return wave; }
            set { lock (gate) { AllOff(); if (thin != null) thin.Drop(); thin = null; wave = value; } }
        }

        public bool IsDown(int note) { return down[note]; }
        public int VoiceCount { get { lock (gate) return voices.Count; } }

        /// <summary>Where each note that is sounding has got to. A looping one stays within its loop.</summary>
        public List<Head> Heads()
        {
            var heads = new List<Head>();
            lock (gate)
                foreach (Voice v in voices)
                {
                    if (v.Home != wave) continue;
                    if (wave.Bank != null)
                    {
                        double shown = v.Pos * v.Scale;
                        if (wave.Bank.Round > 0 && shown >= wave.Bank.Start) shown = wave.Bank.Start + (shown - wave.Bank.Start) % wave.Bank.Round / wave.Bank.Round * wave.LoopLength;
                        if (shown < wave.Data.Length) heads.Add(new Head { Pos = shown, Level = v.Level });
                        continue;
                    }
                    double at = v.Length > 0 && v.Pos >= v.Wrap ? v.Wrap - v.Length + (v.Pos - v.Wrap) % v.Length : v.Pos;
                    if (v.Pos >= v.Stop) at = v.Turn + (v.Pos - v.Stop);
                    else if (at >= v.Turn && v.Length > 0) at = Math.Max(2.0 * v.Turn - v.Wrap, 2.0 * v.Turn - 1 - at);      // on its way back
                    if (at < wave.Data.Length) heads.Add(new Head { Pos = at, Level = v.Level });
                }
            return heads;
        }

        public void NoteOn(int note, double velocity)
        {
            if (note < 0 || note > 127) return;
            Wave now = wave;
            if (now != null && now.Bank != null) now.Bank.Get(note);        // it may have to be made, which should hold nothing up
            lock (gate)
            {
                down[note] = true;
                keys.Remove(note); keys.Add(note); struck[note] = velocity;
                if (wave == null) return;
                if (Mono) { MoveTo(note); return; }
                foreach (Voice v in voices) if (v.Note == note || v.Hold >= 0) Release(v, 0.005);
                Start(note, velocity);
            }
        }

        // The played note that is held, or the latest of them.
        Voice Current() { return voices.FindLast(v => v.Hold < 0 && v.Stage < 3); }

        // Slides the note that is held to this one, or starts it if there is none to slide from.
        void MoveTo(int note)
        {
            Voice on = Current();
            bool slides = on != null && Glide > 0 && on.Note != note && on.Pos < on.End && wave.Bank == null;
            foreach (Voice v in voices) if (v != on || !slides) Release(v, 0.005);
            if (!slides) { Start(note, struck[note]); return; }
            on.Note = note; on.Pedal = false;
            on.Target = Ratio(note); on.Sliding = Glide; on.Bend = Math.Log(on.Target / on.Ratio) / on.Sliding;
        }

        double Ratio(int note) { return wave.Rate * Math.Pow(2, (note - wave.Root) / 12); }

        Voice Start(int note, double velocity)
        {
            if (voices.Count >= MaxVoices) voices.RemoveAt(0);
            int wrap, length, turn;
            Bank bank = wave.Bank;
            if (bank != null)
            {
                Bank.Part made = bank.Get(note);
                Wave part = made.Wave;
                part.Unfold(LoopMode.Section, LoopWay.Saved, out wrap, out length, out turn);
                var b = new Voice
                {
                    Home = wave, Wave = part, Scale = made.Scale, Wrap = wrap, Length = length, Turn = turn, Stop = long.MaxValue,
                    End = length == 0 ? part.Data.Length : double.PositiveInfinity, Note = note, Gain = velocity * velocity, Ratio = made.Rate, Baker = new Nes.Baker()
                };
                if (bank.Once) b.Leave = Math.Max(Nes.Most * 4, Nes.Most * 8 - Env.R * made.Rate);       // at the latest halfway, however long the release is
                voices.Add(b);
                return b;
            }
            wave.Unfold(Loop, Way, out wrap, out length, out turn);
            long stop = wave.LoopStop(Loop, Way);
            if (thin == null || !thin.Fits(wrap, length, turn))
            {
                if (thin != null) thin.Drop();
                thin = new Thin(wave, wrap, length, turn);
            }
            var v = new Voice
            {
                Home = wave, Wave = wave, Thin = stop == long.MaxValue ? thin : null, Wrap = wrap, Length = length, Turn = turn, Stop = stop,
                End = length == 0 ? wave.Data.Length : stop == long.MaxValue ? double.PositiveInfinity : (double)stop + wave.Data.Length - turn,
                Note = note, Gain = velocity * velocity,
                Ratio = Ratio(note)
            };
            voices.Add(v);
            return v;
        }

        /// <summary>Plays the wave at its root note, with no key held. A loop lets go after the given time at full level, though a whole file is heard at least once. Anything that ends by itself plays out, unless its loop would take over a minute. A played note ends it.</summary>
        public void Preview(double seconds)
        {
            lock (gate)
            {
                if (wave == null) return;
                foreach (Voice v in voices) if (v.Hold >= 0) Release(v, 0.005);
                Voice p = Start((int)Math.Round(wave.Root), 1);
                p.Hold = p.Length == 0 || p.End <= 60.0 * wave.Rate ? double.MaxValue : Loop == LoopMode.Whole && wave.Bank == null ? Math.Max(seconds, (double)p.Length / wave.Rate) : seconds;
            }
        }

        public void NoteOff(int note)
        {
            if (note < 0 || note > 127) return;
            lock (gate)
            {
                down[note] = false;
                keys.Remove(note);
                Voice on = Mono && !pedal && keys.Count > 0 ? Current() : null;
                bool back = on != null && on.Note == note;       // to a key that is still down
                foreach (Voice v in voices)
                    if (v.Note == note && v.Hold < 0 && v.Stage < 3 && !(back && v == on)) { if (pedal) v.Pedal = true; else Release(v, -1); }
                if (back) MoveTo(keys[keys.Count - 1]);
            }
        }

        public void Pedal(bool on)
        {
            lock (gate)
            {
                pedal = on;
                if (on) return;
                Voice last = Mono && keys.Count > 0 ? Current() : null;
                bool back = last != null && last.Pedal;
                foreach (Voice v in voices) if (v.Pedal && v.Stage < 3 && !(back && v == last)) Release(v, -1);
                if (back) MoveTo(keys[keys.Count - 1]);
            }
        }

        public void AllOff()
        {
            lock (gate)
            {
                pedal = false;
                Array.Clear(down, 0, down.Length);
                keys.Clear();
                foreach (Voice v in voices) Release(v, 0.01);
            }
        }

        // A negative time means the envelope's own release.
        static void Release(Voice v, double time)
        {
            if (v.Stage == 3 && time < 0) return;
            v.Stage = 3; v.From = v.Level; v.Phase = 0; v.ReleaseTime = time; v.Quick = time >= 0;
        }

        /// <summary>Fills interleaved stereo.</summary>
        public unsafe void Render(float* output, int frames, int rate)
        {
            for (int i = 0; i < frames * 2; i++) output[i] = 0;
            lock (gate)
            {
                Join join = Join;
                float volume = Volume;
                double pass = 1 - Math.Exp(-2 * Math.PI * 4400 / rate);
                for (int n = voices.Count - 1; n >= 0; n--)
                {
                    Voice v = voices[n];
                    double step = v.Ratio / rate;
                    bool alive = true;
                    int level = Light && join == Join.Smooth && v.Thin != null ? Thin.LevelFor(v.Sliding > 0 ? Math.Min(step, v.Target / rate) : step) : 0;
                    double bend = v.Sliding > 0 ? Math.Exp(v.Bend / rate) : 1;
                    if (level > 0) level = v.Thin.Want(level);
                    for (int i = 0; i < frames; i++)
                    {
                        if (v.Hold >= 0 && v.Stage > 0 && v.Stage < 3 && (v.Hold -= 1.0 / rate) <= 0) { Release(v, -1); v.Hold = 0; }
                        if (v.Pos >= v.Leave && v.Stage < 3) { Release(v, Math.Max(.002, (Nes.Most * 8 - v.Pos) / v.Ratio)); v.Quick = false; }
                        if (!Advance(v, rate) || v.Pos > v.End + 16) { alive = false; break; }
                        if (v.Baker != null)
                        {
                            double loud = v.Quick ? v.From : v.Level;
                            float one = (float)(v.Baker.At(v.Wave.Data, v.Wrap, v.Length, v.Pos, step, loud * v.Gain) * (v.Quick && loud > 0 ? v.Level / loud : 1) * volume);
                            output[i * 2] += one; output[i * 2 + 1] += one;
                            v.Pos += step;
                            continue;
                        }
                        double right, left = level > 0 ? v.Thin.At(level, v.Pos, step, out right) : Reader.At(v.Wave.Data, v.Wave.Right, v.Wrap, v.Length, v.Pos, step, join, out right, v.Turn, v.Stop), gain = v.Level * v.Gain * volume;
                        if (join == Join.Amiga) { left = v.Low += (left - v.Low) * pass; right = v.LowRight += (right - v.LowRight) * pass; }
                        output[i * 2] += (float)(left * gain);
                        output[i * 2 + 1] += (float)((v.Wave.Right == null ? left : right) * gain);
                        v.Pos += step;
                        if (v.Sliding > 0) { v.Ratio = (v.Sliding -= 1.0 / rate) > 0 ? v.Ratio * bend : v.Target; step = v.Ratio / rate; }
                    }
                    if (!alive) voices.RemoveAt(n);
                }
            }
            for (int i = 0; i < frames * 2; i++) output[i] = Math.Max(-1f, Math.Min(1f, output[i]));
        }

        bool Advance(Voice v, int rate)
        {
            if (v.Stage == 0)
            {
                if (Env.A <= 0 || v.Phase >= 1) { v.Stage = 1; v.Phase = 0; }
                else { v.Level = Env.Attack.Rise(v.Phase); v.Phase += 1 / (Env.A * rate); return true; }
            }
            if (v.Stage == 1)
            {
                if (Env.D <= 0 || v.Phase >= 1) v.Stage = 2;
                else { v.Level = Env.S + (1 - Env.S) * Env.Decay.Fall(v.Phase); v.Phase += 1 / (Env.D * rate); return true; }
            }
            if (v.Stage == 2) { v.Level = Env.S; return Env.S > 0; }
            double time = v.ReleaseTime < 0 ? Math.Max(Env.R, 0.002) : v.ReleaseTime;   // never an instant cut, which would click
            if (v.Phase >= 1) return false;
            v.Level = v.From * (time < .02 ? 1 - v.Phase : Env.Release.Fall(v.Phase));       // a bend in so short a fade is only a click
            v.Phase += 1 / (time * rate);
            return true;
        }
    }
}
