using System;

namespace SampCheck
{
    /// <summary>
    /// Works out the pitch of a short loop. A loop that joins up cleanly holds a whole number of cycles,
    /// so all its sound sits at multiples of that number, counted in cycles per loop.
    /// </summary>
    public static class Pitch
    {
        public const int Longest = 16384;
        const int Bins = 1024, OneCycle = 2048, Harmonics = 8;
        const double Lowest = 20, Highest = 5000;

        /// <summary>Returns the pitch in Hz, or 0 if it can't tell. A part that is not marked as a loop has to look like one.</summary>
        public static double Detect(float[] data, int start, int length, int rate, bool marked)
        {
            if (length < 4 || length > Longest || start < 0 || start + length > data.Length || rate <= 0) return 0;
            double mean = 0, total = 0;
            for (int i = 0; i < length; i++) mean += data[start + i];
            mean /= length;
            var quarter = new double[4];
            for (int i = 0; i < length; i++) { double v = data[start + i] - mean; total += v * v; quarter[(int)(4L * i / length)] += v * v; }
            if (total / length < 1e-8) return 0;        // silence

            // The energy at each whole number of cycles.
            int bins = Math.Min(Bins, length / 2);
            var energy = new double[bins + 1];
            var cos = new double[length]; var sin = new double[length];
            for (int i = 0; i < length; i++) { cos[i] = Math.Cos(2 * Math.PI * i / length); sin[i] = Math.Sin(2 * Math.PI * i / length); }
            double seen = 0;
            for (int m = 1; m <= bins; m++)
            {
                double re = 0, im = 0;
                for (int i = 0, at = 0; i < length; i++)
                {
                    double v = data[start + i];
                    re += v * cos[at]; im += v * sin[at];
                    at += m; if (at >= length) at -= length;
                }
                energy[m] = (re * re + im * im) * (2 * m == length ? 1 : 2) / length;
                seen += energy[m];
            }
            if (seen < total / 2) return 0;             // mostly hiss, or too high to tell

            int cycles = 0;
            for (int k = bins; k >= 1 && cycles == 0; k--)
                if (Share(energy, k) >= 0.97 * seen) cycles = k;
            double hz = (double)cycles * rate / length;
            if (hz < Lowest || hz > Highest) return 0;
            // Anything repeats if you loop it, even a drum. A note has most of its sound in its first few harmonics.
            double low = 0;
            for (int m = cycles; m <= Math.Min(bins, Harmonics * cycles); m += cycles) low += energy[m];
            if (low < seen / 2) return 0;
            if (!marked)
            {
                // Short hits die away. A handful of samples is too few to say.
                if (length >= 32) foreach (double q in quarter) if (q < 0.02 * total) return 0;
                if (cycles == 1 && length > OneCycle) return 0;
            }
            return hz;
        }

        static double Share(double[] energy, int k)
        {
            double sum = 0;
            for (int m = k; m < energy.Length; m += k) sum += energy[m];
            return sum;
        }
    }
}
