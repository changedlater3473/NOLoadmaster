using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;

namespace Loadmaster
{
    /// <summary>A release on GitHub, and how its file takes the place of the one in use. Nothing here needs the game.</summary>
    internal sealed class Release
    {
        internal const string Repository = "changedlater3473/NOLoadmaster", FileName = "Loadmaster.dll";
        internal const string Latest = "https://api.github.com/repos/" + Repository + "/releases/latest";
        private const string Downloads = "https://github.com/" + Repository + "/releases/download/";
        private const int Largest = 5 * 1024 * 1024;

        internal Version Version = null!;
        internal string Url = "", Hash = "";
        internal long Size;

        /// <summary>Reads GitHub's answer. Anything unexpected is an error, never a guess.</summary>
        internal static Release Read(string json)
        {
            JObject all = JObject.Parse(json);
            string tag = (string?)all["tag_name"] ?? "";
            if (!Version.TryParse(tag.TrimStart('v'), out Version version)) throw new InvalidDataException($"no version in '{tag}'");
            JToken file = (all["assets"] as JArray)?.FirstOrDefault(a => (string?)a["name"] == FileName) ?? throw new InvalidDataException($"no {FileName} in {tag}");
            string digest = (string?)file["digest"] ?? "";
            var r = new Release { Version = Three(version), Url = (string?)file["browser_download_url"] ?? "", Size = (long?)file["size"] ?? 0 };
            if (!r.Url.StartsWith(Downloads, StringComparison.Ordinal)) throw new InvalidDataException("the file is somewhere else");
            if (!digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 71) throw new InvalidDataException("no fingerprint");
            if (r.Size <= 0 || r.Size > Largest) throw new InvalidDataException($"odd size {r.Size}");
            r.Hash = digest.Substring(7).ToLowerInvariant();
            return r;
        }

        /// <summary>1.8 and 1.8.0.0 are the same version as 1.8.0.</summary>
        internal static Version Three(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));

        /// <summary>
        /// Puts the downloaded file in the place of the one in use. The one in use can not be overwritten while the game
        /// runs, but it can be renamed; the new one counts from the next start of the game.
        /// </summary>
        internal void Install(byte[] data, string dll)
        {
            if (data.Length != Size || HashOf(data) != Hash) throw new InvalidDataException("the download is damaged");
            string next = dll + ".new", old = dll + ".old";
            File.WriteAllBytes(next, data);
            try
            {
                AssemblyName name = AssemblyName.GetAssemblyName(next);
                if (name.Name != "Loadmaster" || Three(name.Version) != Version) throw new InvalidDataException($"the file is {name.Name} {name.Version}, not {Version}");
                File.Delete(old);
                File.Move(dll, old);
                try
                {
                    File.Move(next, dll);
                }
                catch
                {
                    File.Move(old, dll);
                    throw;
                }
            }
            catch
            {
                File.Delete(next);
                throw;
            }
        }

        /// <summary>Clears what the last update left behind.</summary>
        internal static void Tidy(string dll)
        {
            foreach (string left in new[] { dll + ".old", dll + ".new" })
                try
                {
                    File.Delete(left);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // the next start tries again
                }
        }

        private static string HashOf(byte[] data)
        {
            using SHA256 sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2")));
        }
    }
}
