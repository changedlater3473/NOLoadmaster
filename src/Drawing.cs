using System;
using System.Collections.Generic;

namespace Loadmaster
{
    /// <summary>Where things go on the silhouette. No Unity in here, so it can be tested outside the game.</summary>
    internal static class Drawing
    {
        /// <summary>From aircraft metres (x right, z to the nose) to the picture: X = Cx + S x, Y = Cy + S z.</summary>
        internal struct Fit { internal float S, Cx, Cy; }

        /// <summary>One scale and shift that lays the real parts over the parts of the picture, or null when they do not match.</summary>
        internal static Fit? Match(IReadOnlyList<(float x, float z, float px, float py)> pairs)
        {
            if (pairs.Count < 4) return null;
            double mx = 0, mz = 0, mpx = 0, mpy = 0;
            foreach ((float x, float z, float px, float py) in pairs) { mx += x; mz += z; mpx += px; mpy += py; }
            int n = pairs.Count;
            mx /= n; mz /= n; mpx /= n; mpy /= n;
            double across = 0, real = 0, drawn = 0;
            foreach ((float x, float z, float px, float py) in pairs)
            {
                across += (x - mx) * (px - mpx) + (z - mz) * (py - mpy);
                real += (x - mx) * (x - mx) + (z - mz) * (z - mz);
                drawn += (px - mpx) * (px - mpx) + (py - mpy) * (py - mpy);
            }
            if (real < 1e-3 || drawn < 1e-3 || across <= 0 || across * across / (real * drawn) < 0.9) return null; // other view, or all parts in one spot
            double s = across / real;
            return new Fit { S = (float)s, Cx = (float)(mpx - s * mx), Cy = (float)(mpy - s * mz) };
        }

        /// <summary>
        /// Dots that can all be clicked: those of one station that lie on each other become one, those of different stations
        /// move apart, mirrored ones alike. Each is (station, x, y); N: how many became one.
        /// </summary>
        internal static List<(int Of, float X, float Y, int N)> Spread(List<(int Of, float X, float Y)> dots, float apart, float x0, float y0, float x1, float y1)
        {
            var d = new List<(int Of, float X, float Y, int N)>();
            foreach (var p in dots)
            {
                int i = d.FindIndex(q => q.Of == p.Of && Math.Abs(q.X - p.X) < apart && Math.Abs(q.Y - p.Y) < apart);
                if (i < 0) d.Add((p.Of, p.X, p.Y, 1));
                else d[i] = (p.Of, (d[i].X * d[i].N + p.X) / (d[i].N + 1), (d[i].Y * d[i].N + p.Y) / (d[i].N + 1), d[i].N + 1);
            }
            var move = new (float X, float Y)[d.Count];
            for (int round = 0; round < 400; round++)
            {
                bool moved = false;
                Array.Clear(move, 0, move.Length);
                for (int i = 0; i < d.Count; i++)
                    for (int j = i + 1; j < d.Count; j++)
                    {
                        float x = d[j].X - d[i].X, y = d[j].Y - d[i].Y, far = (float)Math.Sqrt(x * x + y * y);
                        if (far >= apart) continue;
                        moved = true;
                        float push = ((apart - far) / 2f + 0.05f) * 0.6f;
                        if (far < 0.01f) (x, y, far) = (0f, 1f, 1f); // one on the other: along the aircraft
                        float by = push / far;
                        move[i].X -= x * by; move[i].Y -= y * by;
                        move[j].X += x * by; move[j].Y += y * by;
                    }
                for (int i = 0; i < d.Count; i++)
                    d[i] = (d[i].Of, Math.Min(Math.Max(d[i].X + move[i].X, x0), x1), Math.Min(Math.Max(d[i].Y + move[i].Y, y0), y1), d[i].N);
                if (!moved) break;
            }
            return d;
        }

        /// <summary>
        /// The upper left corner of a box for every dot that has something to hang: under it, or where that is taken above it
        /// or a little to the side, whatever covers the least.
        /// </summary>
        internal static List<(float X, float Y)> Hang(List<(float X, float Y, bool Has)> dots, float dot, float wide, float high, float x0, float y0, float x1, float y1)
        {
            var at = new List<(float X, float Y)>();
            float mid = (x0 + x1) / 2f, gap = dot / 2f + 1f;
            for (int i = 0; i < dots.Count; i++)
            {
                (float x, float y, bool has) = dots[i];
                if (!has) { at.Add((x, y)); continue; }
                float side = x < mid ? -1f : 1f;
                (float X, float Y) best = default;
                float least = float.MaxValue, dearer = 0f;
                foreach (float shift in new[] { 0f, 0.5f, 1f, -0.5f, -1f })
                    foreach (bool under in new[] { true, false })
                    {
                        float bx = Math.Min(Math.Max(x + side * shift * wide - wide / 2f, x0), x1 - wide), by = Math.Min(Math.Max(under ? y + gap : y - gap - high, y0), y1 - high);
                        float cost = dearer;
                        dearer += 2f; // the earlier the better, if equally free
                        for (int j = 0; j < dots.Count; j++)
                        {
                            cost += 2f * Cover(bx, by, wide, high, dots[j].X - dot / 2f, dots[j].Y - dot / 2f, dot, dot);
                            if (j < i && dots[j].Has) cost += Cover(bx, by, wide, high, at[j].X, at[j].Y, wide, high);
                        }
                        if (cost >= least) continue;
                        least = cost;
                        best = (bx, by);
                    }
                at.Add(best);
            }
            return at;
        }

        /// <summary>The short name of a weapon for its flag: AGM-48, 27mm gun.</summary>
        internal static string Designation(string? mount, string? brief, bool gun)
        {
            const int most = 12;
            string name = System.Text.RegularExpressions.Regex.Replace(mount ?? "", @"\s*(\(.*|x\s?\d+)\s*$", "").Trim(), first = name.Split(' ')[0];
            bool number = false;
            foreach (char c in first) number |= char.IsDigit(c);
            if (number && gun && first.Length <= 8) return first + " gun";
            if (number && first.IndexOf('-') > 0) return first;
            if (name != "" && name.Length <= most) return name;
            brief = (brief ?? "").Trim();
            if (brief != "" && brief.Length <= most) return brief;
            string fits = first;
            foreach (string word in name.Substring(first.Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (fits.Length + 1 + word.Length > most) break;
                fits += " " + word;
            }
            return fits;
        }

        /// <summary>
        /// Where the flags stand, one for each station: left or right of the aircraft, at the height of its dot as far as there
        /// is room, and so that no two lines on one side cross. Y is the middle of the flag, To the dot its line goes to.
        /// </summary>
        internal static List<(bool Left, float Y, float ToX, float ToY)> Flags(List<List<(float X, float Y)>> stations, float left, float right, float top, float bottom, float step)
        {
            float mid = (left + right) / 2f;
            var flags = new (bool Left, float Y, float ToX, float ToY)[stations.Count];
            var sides = new[] { new List<int>(), new List<int>() };
            var free = new List<int>();
            for (int i = 0; i < stations.Count; i++)
            {
                bool l = stations[i].Exists(p => p.X < mid - 2f), r = stations[i].Exists(p => p.X > mid + 2f);
                if (l == r) free.Add(i);
                else sides[l ? 0 : 1].Add(i);
            }
            free.Sort((a, b) => stations[a][0].Y.CompareTo(stations[b][0].Y));
            foreach (int i in free) sides[sides[1].Count < sides[0].Count ? 1 : 0].Add(i);

            for (int side = 0; side < 2; side++)
            {
                List<int> on = sides[side];
                if (on.Count == 0) continue;
                float from = side == 0 ? left : right;
                foreach (int i in on)
                {
                    (float X, float Y) to = stations[i][0]; // the dot nearest to this side
                    foreach (var p in stations[i]) if (Math.Abs(p.X - from) < Math.Abs(to.X - from)) to = p;
                    flags[i] = (side == 0, to.Y, to.X, to.Y);
                }
                on.Sort((a, b) => flags[a].ToY.CompareTo(flags[b].ToY));
                float apart = Math.Min(step, on.Count > 1 ? (bottom - top) / (on.Count - 1) : step);
                var y = new float[on.Count];
                for (int k = 0; k < y.Length; k++) y[k] = Math.Max(flags[on[k]].ToY, k == 0 ? top : y[k - 1] + apart);
                for (int k = y.Length - 1; k >= 0; k--) y[k] = Math.Min(y[k], k == y.Length - 1 ? bottom : y[k + 1] - apart);
                for (int round = 0; round < 200; round++)
                {
                    bool swapped = false;
                    for (int a = 0; a < on.Count; a++)
                        for (int b = a + 1; b < on.Count; b++)
                            if (Cross(from, y[a], flags[on[a]].ToX, flags[on[a]].ToY, from, y[b], flags[on[b]].ToX, flags[on[b]].ToY))
                            {
                                (on[a], on[b]) = (on[b], on[a]);
                                swapped = true;
                            }
                    if (!swapped) break;
                }
                for (int k = 0; k < y.Length; k++) flags[on[k]].Y = y[k];
            }
            return new List<(bool, float, float, float)>(flags);
        }

        internal static bool Cross(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            float Turn(float px, float py, float qx, float qy, float rx, float ry) => (qx - px) * (ry - py) - (qy - py) * (rx - px);
            return Turn(ax, ay, bx, by, cx, cy) * Turn(ax, ay, bx, by, dx, dy) < 0f && Turn(cx, cy, dx, dy, ax, ay) * Turn(cx, cy, dx, dy, bx, by) < 0f;
        }

        /// <summary>
        /// A thin side view, nose left, as a solid shape with the nose up: from the first to the last ink in every column.
        /// White is the shape, Alpha the shape and its rim; first row at the bottom.
        /// </summary>
        internal static (int W, int H, byte[] White, byte[] Alpha)? Solid(bool[] ink, int w, int h, float wide, float high, float fine)
        {
            int x0 = w, x1 = -1, y0 = h, y1 = -1;
            var from = new int[w];
            var to = new int[w];
            for (int x = 0; x < w; x++)
            {
                from[x] = h;
                to[x] = -1;
                for (int y = 0; y < h; y++)
                {
                    if (!ink[y * w + x]) continue;
                    from[x] = Math.Min(from[x], y);
                    to[x] = y;
                }
                if (to[x] < 0) continue;
                x0 = Math.Min(x0, x); x1 = x;
                y0 = Math.Min(y0, from[x]); y1 = Math.Max(y1, to[x]);
            }
            if (x1 - x0 < 4 || y1 - y0 < 1) return null;

            const int rim = 4, sub = 4;
            float room = high * fine - 2 * rim, across = wide * fine - 2 * rim, k = Math.Min(room / (x1 - x0 + 1), across / (y1 - y0 + 1));
            int lengthways = Math.Max(3, (int)Math.Round(k * (x1 - x0 + 1)));
            int thick = (int)Math.Max(Math.Round(k * (y1 - y0 + 1)), Math.Min(across, 0.2f * room)); // thin ones a little thicker, else they are only a line
            int tw = thick + 2 * rim, th = lengthways + 2 * rim;
            var white = new byte[tw * th];
            var alpha = new byte[tw * th];
            for (int ty = 0; ty < lengthways; ty++)
                for (int tx = 0; tx < thick; tx++)
                {
                    int hit = 0;
                    for (int a = 0; a < sub * sub; a++)
                    {
                        int x = x0 + (int)((1f - (ty + (a / sub + 0.5f) / sub) / lengthways) * (x1 - x0 + 1)), y = y0 + (int)((tx + (a % sub + 0.5f) / sub) / thick * (y1 - y0 + 1));
                        if (y >= from[x] && y <= to[x]) hit++;
                    }
                    white[(ty + rim) * tw + tx + rim] = (byte)(255 * hit / (sub * sub));
                }
            for (int ty = 0; ty < th; ty++)
                for (int tx = 0; tx < tw; tx++)
                    for (int dy = -rim; dy <= rim; dy++)
                        for (int dx = -rim; dx <= rim; dx++)
                        {
                            int x = tx + dx, y = ty + dy;
                            if (dx * dx + dy * dy <= rim * rim && x >= 0 && y >= 0 && x < tw && y < th) alpha[ty * tw + tx] = Math.Max(alpha[ty * tw + tx], white[y * tw + x]);
                        }
            return (tw, th, white, alpha);
        }

        private static float Cover(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh) =>
            Math.Max(0f, Math.Min(ax + aw, bx + bw) - Math.Max(ax, bx)) * Math.Max(0f, Math.Min(ay + ah, by + bh) - Math.Max(ay, by));
    }
}
