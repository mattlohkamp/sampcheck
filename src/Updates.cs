using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace SampCheck
{
    /// <summary>Asks GitHub for the latest release. It sends nothing but the app's name.</summary>
    public class Updates
    {
        const string Repo = "mattlohkamp/sampcheck";
        public const string Page = "https://github.com/" + Repo + "/releases/latest";
        const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
        const string Files = "https://github.com/" + Repo + "/releases/download/";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7D0E5A52-3C0B-4B57-9A54-2C6B1C7F9E13}_is1";

        public string Version, Setup, Hash;     // Setup is null if there is no installer that can be checked

        /// <summary>Such as 1.0.0, or 1.0.0-dev.7 for a build on the way to it. One made with build.cmd alone has no number.</summary>
        public static string Current
        {
            get
            {
                Assembly a = typeof(Updates).Assembly;
                var full = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(a, typeof(AssemblyInformationalVersionAttribute));
                return full != null ? full.InformationalVersion : a.GetName().Version.ToString(3) + "-dev";
            }
        }

        /// <summary>True if a release is newer than this copy. A finished 1.0.0 is newer than 1.0.0-dev.7.</summary>
        public static bool IsNewer(string release, string current)
        {
            Match r = Regex.Match(release ?? "", @"^(\d{1,5}\.\d{1,5}\.\d{1,5})$"), c = Regex.Match(current, @"^(\d+\.\d+\.\d+)(-.+)?$");
            if (!r.Success || !c.Success) return false;
            int order = new Version(r.Groups[1].Value).CompareTo(new Version(c.Groups[1].Value));
            return order > 0 || (order == 0 && c.Groups[2].Success);
        }

        /// <summary>The latest release, or null if there are none yet.</summary>
        public static Updates Latest()
        {
            try { return Read(System.Text.Encoding.UTF8.GetString(Get(Api, 4 << 20, null))); }
            catch (WebException e)
            {
                var r = e.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
        }

        public static Updates Read(string json)
        {
            var release = new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.DeserializeObject(json) as Dictionary<string, object>;
            object tag, assets;
            if (release == null || !release.TryGetValue("tag_name", out tag) || !(tag is string)) throw new InvalidDataException("GitHub gave an answer that makes no sense.");
            var u = new Updates { Version = ((string)tag).TrimStart('v') };
            if (release.TryGetValue("assets", out assets) && assets is object[])
                foreach (object o in (object[])assets)
                {
                    var file = o as Dictionary<string, object>;
                    object url, digest;
                    if (file == null || !file.TryGetValue("browser_download_url", out url) || !file.TryGetValue("digest", out digest)) continue;
                    string at = url as string ?? "", hash = digest as string ?? "";
                    if (!at.StartsWith(Files, StringComparison.Ordinal) || !at.EndsWith("-setup.exe", StringComparison.Ordinal) || !Regex.IsMatch(hash, "^sha256:[0-9a-fA-F]{64}$")) continue;
                    u.Setup = at; u.Hash = hash.Substring(7);
                }
            return u;
        }

        /// <summary>Downloads a file into memory. Progress is given from 0 to 100.</summary>
        public static byte[] Get(string url, int limit, Action<int> progress)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;     // TLS 1.2, which older .NET leaves off
            var ask = (HttpWebRequest)WebRequest.Create(url);
            ask.UserAgent = "SampCheck";
            ask.Timeout = ask.ReadWriteTimeout = 20000;
            using (var answer = (HttpWebResponse)ask.GetResponse())
            using (Stream s = answer.GetResponseStream())
            {
                var all = new MemoryStream();
                var part = new byte[65536];
                for (int n; (n = s.Read(part, 0, part.Length)) > 0; )
                {
                    all.Write(part, 0, n);
                    if (all.Length > limit) throw new InvalidDataException("The download is far too big.");
                    if (progress != null && answer.ContentLength > 0) progress((int)(100 * all.Length / answer.ContentLength));
                }
                if (answer.ContentLength > 0 && all.Length != answer.ContentLength) throw new InvalidDataException("The download was cut short.");
                return all.ToArray();
            }
        }

        public static bool Matches(Stream file, string hash)
        {
            using (var sha = new SHA256CryptoServiceProvider())
                return string.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""), hash, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Fetches the installer, checks it against the fingerprint GitHub gives, and returns where it was saved.</summary>
        public string Download(Action<int> progress)
        {
            CleanUp();
            return Save(Get(Setup, 100 << 20, progress), Hash);
        }

        static FileStream held;

        /// <summary>
        /// Saves an installer, then locks it and checks what was saved, so that no other program can swap it before it runs.
        /// It stays locked until SampCheck closes, by which time the installer is running.
        /// </summary>
        public static string Save(byte[] file, string hash)
        {
            string folder = Path.Combine(Path.GetTempPath(), "SampCheck update " + Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "SampCheck-setup.exe");
            File.WriteAllBytes(path, file);
            held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!Matches(held, hash)) { CleanUp(); throw new InvalidDataException("The download doesn't match what was released, so it wasn't used."); }
            return path;
        }

        /// <summary>Removes installers left from earlier updates.</summary>
        public static void CleanUp()
        {
            if (held != null) { held.Dispose(); held = null; }
            foreach (string folder in Directory.GetDirectories(Path.GetTempPath(), "SampCheck update *"))
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }

        public static bool Installed { get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "unins000.exe")); } }

        /// <summary>Updates this copy, for the same people, then opens it again. The installer closes the app once it is ready.</summary>
        public static string SetupArguments()
        {
            bool mine = false;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(UninstallKey))
                mine = k != null && string.Equals((k.GetValue("InstallLocation") as string ?? "").TrimEnd('\\'), AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            return "/SILENT /SUPPRESSMSGBOXES /NORESTART /CHOICE=update /RELAUNCH=1 " + (mine ? "/CURRENTUSER" : "/ALLUSERS");
        }
    }
}
