using System;
using System.Collections.Generic;

namespace SampCheck
{
    public enum Join { Smooth, Straight, Steps }

    /// <summary>Section is the loop stored in the file. Without one, the file plays once.</summary>
    public enum LoopMode { Off, Section, Whole }

    /// <summary>Envelope settings. Times are in seconds, sustain is 0 to 1.</summary>
    public class Envelope
    {
        public const double MaxA = 5, MaxD = 20, MaxR = 10;
        public double A = 0, D = 0.3, S = 0.7, R = 0.2;
        public bool Curved;

        /// <summary>Fall from 1 to 0 as t goes 0 to 1. Curved loses 60 dB at a steady rate per second.</summary>
        public double Fall(double t)
        {
            if (t >= 1) return 0;
            const double K = 6.907755, Floor = 0.001;
            return Curved ? (Math.Exp(-K * t) - Floor) / (1 - Floor) : 1 - t;
        }
    }

    /// <summary>Reads between the samples of a wave, following its loop.</summary>
    public static class Reader
    {
        const int Zero = 16, Res = 256;     // sinc half-width in samples, table steps per sample
        static readonly float[] Table = MakeTable();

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

        /// <summary>After reaching wrap, the last len samples before it repeat. If len is 0 it ends there. Position counts up without wrapping. Step is how far it moves per output sample.</summary>
        public static double At(float[] d, int wrap, int len, double pos, double step, Join join)
        {
            double none;
            return At(d, null, wrap, len, pos, step, join, out none);
        }

        /// <summary>The same for both sides of a stereo wave at once, which is quicker than one after the other. The second may be null.</summary>
        public static double At(float[] d, float[] r, int wrap, int len, double pos, double step, Join join, out double right)
        {
            right = 0;
            long i = (long)Math.Floor(pos);
            if (join == Join.Steps)
            {
                if (r != null) right = Get(r, i, wrap, len);
                return Get(d, i, wrap, len);
            }
            if (join == Join.Straight)
            {
                double f = pos - i, a = Get(d, i, wrap, len);
                if (r != null) { double b = Get(r, i, wrap, len); right = b + (Get(r, i + 1, wrap, len) - b) * f; }
                return a + (Get(d, i + 1, wrap, len) - a) * f;
            }
            // Windowed sinc. Going up in pitch lowers the cutoff so that overtones do not fold back.
            double cut = step > 1 ? 1 / Math.Min(step, 16) : 1, half = Zero / cut;
            long first = Math.Max(0, (long)Math.Ceiling(pos - half)), last = (long)Math.Floor(pos + half);
            if (len == 0) last = Math.Min(last, wrap - 1);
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
                    sum += d[at] * weight;
                    if (r != null) other += r[at] * weight;
                }
                if (++at == wrap) at = wrap - len;
            }
            right = other * cut;
            return sum * cut;
        }

        static double Get(float[] d, long i, int wrap, int len)
        {
            if (i < 0) return 0;
            if (i >= wrap)
            {
                if (len == 0) return 0;
                i = wrap - len + (i - wrap) % len;
            }
            return d[i];
        }
    }

    /// <summary>Plays the selected wave. Every public method is safe to call from any thread.</summary>
    public class Engine
    {
        class Voice
        {
            public Wave Wave;
            public bool Pedal;
            public int Wrap, Length;           // the loop, as Reader.At takes it
            public int Note, Stage;             // stages: 0 attack, 1 decay, 2 sustain, 3 release
            public double Pos, Ratio, Gain, Phase, Level, From, ReleaseTime;
            public double Hold = -1;           // seconds until a preview lets go, or negative for a played note
        }

        const int MaxVoices = 32;
        readonly object gate = new object();
        readonly List<Voice> voices = new List<Voice>();
        readonly bool[] down = new bool[128];
        Wave wave;
        bool pedal;

        public readonly Envelope Env = new Envelope();
        public volatile Join Join = Join.Smooth;
        public volatile LoopMode Loop = LoopMode.Section;
        public volatile float Volume = 0.4f;

        public Wave Wave
        {
            get { return wave; }
            set { lock (gate) { AllOff(); wave = value; } }
        }

        public bool IsDown(int note) { return down[note]; }
        public int VoiceCount { get { lock (gate) return voices.Count; } }

        public void NoteOn(int note, double velocity)
        {
            if (note < 0 || note > 127) return;
            lock (gate)
            {
                down[note] = true;
                if (wave == null) return;
                foreach (Voice v in voices) if (v.Note == note || v.Hold >= 0) Release(v, 0.005);
                Start(note, velocity);
            }
        }

        Voice Start(int note, double velocity)
        {
            if (voices.Count >= MaxVoices) voices.RemoveAt(0);
            int start, length;
            wave.LoopRange(Loop, out start, out length);
            var v = new Voice
            {
                Wave = wave, Wrap = length > 0 ? start + length : wave.Data.Length, Length = length, Note = note, Gain = velocity * velocity,
                Ratio = wave.Rate * Math.Pow(2, (note - wave.Root) / 12)
            };
            voices.Add(v);
            return v;
        }

        /// <summary>Plays the wave at its root note, with no key held. A loop lets go after the given time at full level, though a whole file is heard at least once. Anything else plays out. A played note ends it.</summary>
        public void Preview(double seconds)
        {
            lock (gate)
            {
                if (wave == null) return;
                foreach (Voice v in voices) if (v.Hold >= 0) Release(v, 0.005);
                Voice p = Start((int)Math.Round(wave.Root), 1);
                p.Hold = p.Length == 0 ? double.MaxValue : Loop == LoopMode.Whole ? Math.Max(seconds, (double)p.Length / wave.Rate) : seconds;
            }
        }

        public void NoteOff(int note)
        {
            if (note < 0 || note > 127) return;
            lock (gate)
            {
                down[note] = false;
                foreach (Voice v in voices)
                    if (v.Note == note && v.Hold < 0 && v.Stage < 3) { if (pedal) v.Pedal = true; else Release(v, -1); }
            }
        }

        public void Pedal(bool on)
        {
            lock (gate)
            {
                pedal = on;
                if (!on) foreach (Voice v in voices) if (v.Pedal && v.Stage < 3) Release(v, -1);
            }
        }

        public void AllOff()
        {
            lock (gate)
            {
                pedal = false;
                Array.Clear(down, 0, down.Length);
                foreach (Voice v in voices) Release(v, 0.01);
            }
        }

        // A negative time means the envelope's own release.
        static void Release(Voice v, double time)
        {
            if (v.Stage == 3 && time < 0) return;
            v.Stage = 3; v.From = v.Level; v.Phase = 0; v.ReleaseTime = time;
        }

        /// <summary>Fills interleaved stereo.</summary>
        public unsafe void Render(float* output, int frames, int rate)
        {
            for (int i = 0; i < frames * 2; i++) output[i] = 0;
            lock (gate)
            {
                Join join = Join;
                float volume = Volume;
                for (int n = voices.Count - 1; n >= 0; n--)
                {
                    Voice v = voices[n];
                    double step = v.Ratio / rate;
                    bool alive = true;
                    for (int i = 0; i < frames; i++)
                    {
                        if (v.Hold >= 0 && v.Stage > 0 && v.Stage < 3 && (v.Hold -= 1.0 / rate) <= 0) { Release(v, -1); v.Hold = 0; }
                        if (!Advance(v, rate) || (v.Length == 0 && v.Pos > v.Wave.Data.Length + 16)) { alive = false; break; }
                        double right, left = Reader.At(v.Wave.Data, v.Wave.Right, v.Wrap, v.Length, v.Pos, step, join, out right), gain = v.Level * v.Gain * volume;
                        output[i * 2] += (float)(left * gain);
                        output[i * 2 + 1] += (float)((v.Wave.Right == null ? left : right) * gain);
                        v.Pos += step;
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
                else { v.Level = v.Phase; v.Phase += 1 / (Env.A * rate); return true; }
            }
            if (v.Stage == 1)
            {
                if (Env.D <= 0 || v.Phase >= 1) v.Stage = 2;
                else { v.Level = Env.S + (1 - Env.S) * Env.Fall(v.Phase); v.Phase += 1 / (Env.D * rate); return true; }
            }
            if (v.Stage == 2) { v.Level = Env.S; return Env.S > 0; }
            double time = v.ReleaseTime < 0 ? Math.Max(Env.R, 0.002) : v.ReleaseTime;   // never an instant cut, which would click
            if (v.Phase >= 1) return false;
            v.Level = v.From * Env.Fall(v.Phase);
            v.Phase += 1 / (time * rate);
            return true;
        }
    }
}
