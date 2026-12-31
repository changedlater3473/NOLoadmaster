using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Loadmaster
{
    /// <summary>What hangs on one station, by the game's own keys.</summary>
    internal sealed class SavedStation
    {
        internal string Mount = "";
        internal List<string> Units = new List<string>();
        internal List<Box> Boxes = new List<Box>(); // empty: the game packs it
    }

    internal sealed class SavedLoad
    {
        internal string Aircraft = "", Name = "";
        internal float Fuel = 1f;
        internal List<SavedStation> Stations = new List<SavedStation>();
    }

    /// <summary>The named loadouts, one a line. No Unity in here, so it can be tested outside the game.</summary>
    internal sealed class LoadoutFile
    {
        internal const int LongestName = 24;
        private const string Head = "# Loadmaster loadouts 1";

        private readonly string _path;
        private readonly List<string> _unread = new List<string>(); // kept as they are, never thrown away
        internal readonly List<SavedLoad> All = new List<SavedLoad>();

        internal LoadoutFile(string path)
        {
            _path = path;
            if (!File.Exists(path)) return;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (line.Length == 0 || line == Head) continue;
                if (Read(line) is { } load) All.Add(load);
                else _unread.Add(line);
            }
        }

        internal int Unread => _unread.Count;

        internal List<SavedLoad> For(string aircraft) => All.Where(l => l.Aircraft == aircraft).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();

        internal SavedLoad? Find(string aircraft, string name) => All.Find(l => l.Aircraft == aircraft && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

        internal void Put(SavedLoad load)
        {
            All.RemoveAll(l => l.Aircraft == load.Aircraft && string.Equals(l.Name, load.Name, StringComparison.OrdinalIgnoreCase));
            All.Add(load);
            Save();
        }

        internal void Delete(SavedLoad load)
        {
            All.Remove(load);
            Save();
        }

        internal static string CleanName(string name)
        {
            string s = new string(name.Where(c => !char.IsControl(c)).ToArray()).TrimStart();
            return s.Length > LongestName ? s.Substring(0, LongestName) : s;
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string next = _path + ".new";
            File.WriteAllLines(next, new[] { Head }.Concat(All.Select(Write)).Concat(_unread), new UTF8Encoding(false));
            if (File.Exists(_path)) File.Replace(next, _path, _path + ".bak"); // never half a file, and the one before stays
            else File.Move(next, _path);
        }

        private static string N(float f) => f.ToString("R", CultureInfo.InvariantCulture);

        internal static string Write(SavedLoad l)
        {
            var parts = new List<string> { Uri.EscapeDataString(l.Aircraft), Uri.EscapeDataString(l.Name), N(l.Fuel) };
            foreach (SavedStation s in l.Stations)
                parts.Add(string.Join("|", Uri.EscapeDataString(s.Mount), string.Join(",", s.Units.Select(Uri.EscapeDataString)), string.Join(",", s.Boxes.Select(b => string.Join(":", N(b.X), N(b.Z), N(b.W), N(b.L), b.Turned ? "1" : "0")))));
            return string.Join("\t", parts);
        }

        internal static SavedLoad? Read(string line)
        {
            try
            {
                string[] p = line.Split('\t');
                float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
                var l = new SavedLoad { Aircraft = Uri.UnescapeDataString(p[0]), Name = Uri.UnescapeDataString(p[1]), Fuel = Math.Max(Math.Min(F(p[2]), 1f), 0f) };
                if (l.Aircraft == "" || l.Name == "") return null;
                for (int i = 3; i < p.Length; i++)
                {
                    string[] q = p[i].Split('|');
                    var s = new SavedStation { Mount = Uri.UnescapeDataString(q[0]) };
                    if (q[1] != "") s.Units.AddRange(q[1].Split(',').Select(Uri.UnescapeDataString));
                    if (q[2] != "")
                        foreach (string b in q[2].Split(','))
                        {
                            string[] v = b.Split(':');
                            s.Boxes.Add(new Box { X = F(v[0]), Z = F(v[1]), W = F(v[2]), L = F(v[3]), Turned = v[4] == "1" });
                        }
                    l.Stations.Add(s);
                }
                return l;
            }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException)
            {
                return null;
            }
        }
    }
}
