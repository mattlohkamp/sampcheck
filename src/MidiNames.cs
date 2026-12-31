using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace SampCheck
{
    /// <summary>A MIDI input. Name is what Windows calls it, and Better adds the brand and the model where they are known.</summary>
    public class MidiDevice
    {
        public string Name, Better;
        public bool Best;       // which one to show
        public override string ToString() { return Best ? Better : Name; }
    }

    /// <summary>Works out what a MIDI device is from its USB numbers, as some only call themselves something like "USB O2".</summary>
    public static class MidiNames
    {
        static readonly Dictionary<string, string> Brands = new Dictionary<string, string>(), Models = new Dictionary<string, string>();

        static MidiNames()
        {
            string brand = "";
            foreach (string line in MidiList.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                if (line[0] != ' ') { brand = line.Substring(0, 4); Brands[brand] = line.Substring(5); }
                else Models[brand + line.Substring(1, 4)] = line.Substring(6);
        }

        /// <summary>The path is the one that Windows opens the device by. It has the numbers in it, if it is a USB device.</summary>
        public static string Better(string name, string path)
        {
            Match m = Regex.Match(path ?? "", @"vid_([0-9a-f]{4})&pid_([0-9a-f]{4})", RegexOptions.IgnoreCase);
            string brand, model;
            if (!m.Success || !Brands.TryGetValue(m.Groups[1].Value.ToLowerInvariant(), out brand)) return name;
            Models.TryGetValue((m.Groups[1].Value + m.Groups[2].Value).ToLowerInvariant(), out model);
            if (brand == "?")       // two brands with one number, so each model says which it is
            {
                if (model == null) return name;
                brand = model.Split('|')[0]; model = model.Split('|')[1];
            }
            string known = Plain(name);
            bool branded = known.Contains(Plain(brand));
            if (model == null) return branded ? name : brand + " " + name;
            // Whichever of the two says it all is enough.
            if (known.Contains(Plain(model))) return branded ? name : brand + " " + Regex.Replace(name, "^USB ", "");
            if (Plain(brand + model).Contains(known)) return brand + " " + model;
            return brand + " " + model + " (" + name + ")";
        }

        // Only the letters and digits, all small.
        static string Plain(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }
    }
}
