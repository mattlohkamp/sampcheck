using System;
using System.Drawing;
using System.Globalization;

namespace SampCheck
{
    /// <summary>Where the window was, as text for the settings, and whether it can go back there.</summary>
    public static class Place
    {
        public static string Write(Rectangle r) { return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}", r.X, r.Y, r.Width, r.Height); }

        /// <summary>Reads a place and makes it no bigger than its screen. False if it isn't one, or if too little of the title bar would show to drag it by, such as when that screen is gone.</summary>
        public static bool Read(string text, Rectangle[] screens, out Rectangle place)
        {
            place = Rectangle.Empty;
            string[] part = (text ?? "").Split(',');
            var n = new int[4];
            if (part.Length != 4) return false;
            for (int i = 0; i < 4; i++) if (!int.TryParse(part[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i]) || Math.Abs((long)n[i]) > 100000) return false;
            if (n[2] <= 0 || n[3] <= 0) return false;
            var title = new Rectangle(n[0], n[1], n[2], 30);
            foreach (Rectangle s in screens)
            {
                Rectangle seen = Rectangle.Intersect(s, title);
                if (seen.Width < 150 || seen.Height < 15) continue;
                place = new Rectangle(n[0], n[1], Math.Min(n[2], s.Width), Math.Min(n[3], s.Height));
                return true;
            }
            return false;
        }
    }
}
