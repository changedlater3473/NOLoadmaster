using System;
using System.Collections.Generic;

namespace Loadmaster
{
    /// <summary>A unit on the cargo floor, in metres. X from the left wall, Z from the ramp, W and L as it stands.</summary>
    internal struct Box
    {
        internal float X, Z, W, L;
        internal bool Turned;

        internal float MidX => X + W / 2f;
        internal float MidZ => Z + L / 2f;

        internal Box At(float x, float z) { Box b = this; b.X = x; b.Z = z; return b; }

        /// <summary>A quarter turn around its middle.</summary>
        internal Box Turn() => new Box { X = MidX - L / 2f, Z = MidZ - W / 2f, W = L, L = W, Turned = !Turned };
    }

    /// <summary>The cargo floor: what fits where. No Unity in here, so it can be tested outside the game.</summary>
    internal static class Bay
    {
        private const float Slack = 0.002f;

        internal static bool Free(Box b, IReadOnlyList<Box> all, int skip, float width, float length, int skip2 = -1)
        {
            if (b.X < -Slack || b.Z < -Slack || b.X + b.W > width + Slack || b.Z + b.L > length + Slack) return false;
            for (int i = 0; i < all.Count; i++)
            {
                if (i == skip || i == skip2) continue;
                Box o = all[i];
                if (b.X < o.X + o.W - Slack && b.X + b.W > o.X + Slack && b.Z < o.Z + o.L - Slack && b.Z + b.L > o.Z + Slack) return false;
            }
            return true;
        }

        /// <summary>The free place nearest to where the unit is held, or null when there is none.</summary>
        internal static Box? Nearest(Box want, IReadOnlyList<Box> all, int skip, float width, float length, int skip2 = -1)
        {
            if (want.W > width + Slack || want.L > length + Slack) return null;
            float x = Math.Max(Math.Min(want.X, width - want.W), 0f), z = Math.Max(Math.Min(want.Z, length - want.L), 0f);
            (List<float> xs, List<float> zs) = Edges(want, all, skip, skip2, width, length);
            xs.Add(x);
            zs.Add(z);
            Box? best = null;
            float bestSq = float.MaxValue;
            foreach (float cx in xs)
                foreach (float cz in zs)
                {
                    float sq = (cx - want.X) * (cx - want.X) + (cz - want.Z) * (cz - want.Z);
                    if (sq >= bestSq || !Free(want.At(cx, cz), all, skip, width, length, skip2)) continue;
                    bestSq = sq;
                    best = want.At(cx, cz);
                }
            return best;
        }

        /// <summary>Puts unit i where it is held: into a free place there, or in exchange with the unit it is held over.</summary>
        internal static bool Place(IList<Box> all, int i, Box want, float width, float length)
        {
            var now = (IReadOnlyList<Box>)all;
            for (int k = 0; k < all.Count; k++)
            {
                Box o = all[k];
                if (k == i || want.MidX <= o.X || want.MidX >= o.X + o.W || want.MidZ <= o.Z || want.MidZ >= o.Z + o.L) continue;
                Box home = all[i];
                Box? there = Nearest(want.At(o.MidX - want.W / 2f, o.MidZ - want.L / 2f), now, i, width, length, k);
                if (there == null) return Slide(all, i, k, want, width, length);
                var moved = new List<Box>(all) { [i] = there.Value };
                Box? back = Nearest(o.At(home.MidX - o.W / 2f, home.MidZ - o.L / 2f), moved, k, width, length);
                // an exchange, not a unit thrown to the other end of the bay
                bool same = Math.Abs(home.MidZ - o.MidZ) > 0.05f && back != null && (home.MidZ < o.MidZ) == (there.Value.MidZ < back.Value.MidZ);
                if (back == null || same || Math.Abs(back.Value.MidZ - home.MidZ) > Math.Max(home.L, o.L) || Math.Abs(there.Value.MidZ - o.MidZ) > Math.Max(want.L, o.L)) return Slide(all, i, k, want, width, length);
                all[i] = there.Value;
                all[k] = back.Value;
                return true;
            }
            return Drop(all, i, want, width, length);
        }

        private static bool Drop(IList<Box> all, int i, Box want, float width, float length)
        {
            Box? free = Nearest(want, (IReadOnlyList<Box>)all, i, width, length);
            if (free == null) return false;
            all[i] = free.Value;
            return true;
        }

        /// <summary>No plain exchange: the unit goes in behind or before unit k, and the others slide along the floor to make room.</summary>
        private static bool Slide(IList<Box> all, int i, int k, Box want, float width, float length)
        {
            var line = new List<int>();
            for (int n = 0; n < all.Count; n++) if (n != i) line.Add(n);
            line.Sort((p, q) => all[p].MidZ != all[q].MidZ ? all[p].MidZ.CompareTo(all[q].MidZ) : p.CompareTo(q));
            line.Insert(line.IndexOf(k) + (all[i].MidZ < all[k].MidZ ? 1 : 0), i);
            var to = new List<Box>(all) { [i] = want.At(Math.Max(Math.Min(want.X, width - want.W), 0f), want.Z) };
            bool Beside(Box p, Box q) => p.X >= q.X + q.W - Slack || q.X >= p.X + p.W - Slack;
            for (int n = 0; n < line.Count; n++)
            {
                Box b = to[line[n]];
                float z = Math.Max(b.Z, 0f);
                for (int m = 0; m < n; m++) if (!Beside(b, to[line[m]])) z = Math.Max(z, to[line[m]].Z + to[line[m]].L);
                to[line[n]] = b.At(b.X, z);
            }
            for (int n = line.Count - 1; n >= 0; n--)
            {
                Box b = to[line[n]];
                float z = Math.Min(b.Z, length - b.L);
                for (int m = n + 1; m < line.Count; m++) if (!Beside(b, to[line[m]])) z = Math.Min(z, to[line[m]].Z - b.L);
                to[line[n]] = b.At(b.X, z);
            }
            for (int n = 0; n < to.Count; n++) if (!Free(to[n], to, n, width, length)) return Drop(all, i, want, width, length);
            for (int n = 0; n < to.Count; n++) all[n] = to[n];
            return true;
        }

        /// <summary>A place for one more unit: as far to the front as it goes, turned only when it does not fit straight.</summary>
        internal static Box? Spot(float unitWidth, float unitLength, IReadOnlyList<Box> all, float width, float length)
        {
            var unit = new Box { W = unitWidth, L = unitLength };
            foreach (Box b in new[] { unit, unit.Turn() })
            {
                (List<float> xs, List<float> zs) = Edges(b, all, -1, -1, width, length);
                xs.Sort();
                zs.Sort((p, q) => q.CompareTo(p));
                foreach (float z in zs)
                    foreach (float x in xs)
                        if (Free(b.At(x, z), all, -1, width, length)) return b.At(x, z);
            }
            return null;
        }

        /// <summary>For each unit its number in the drop: the game sends out the one with its middle nearest to the ramp.</summary>
        internal static int[] DropOrder(IReadOnlyList<Box> all)
        {
            var order = new int[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                order[i] = 1;
                for (int k = 0; k < all.Count; k++)
                    if (all[k].MidZ < all[i].MidZ || (all[k].MidZ == all[i].MidZ && k < i)) order[i]++;
            }
            return order;
        }

        private static (List<float>, List<float>) Edges(Box b, IReadOnlyList<Box> all, int skip, int skip2, float width, float length)
        {
            var xs = new List<float> { 0f, width - b.W };
            var zs = new List<float> { 0f, length - b.L };
            for (int i = 0; i < all.Count; i++)
            {
                if (i == skip || i == skip2) continue;
                Box o = all[i];
                xs.Add(o.X + o.W);
                xs.Add(o.X - b.W);
                zs.Add(o.Z + o.L);
                zs.Add(o.Z - b.L);
            }
            return (xs, zs);
        }
    }
}
