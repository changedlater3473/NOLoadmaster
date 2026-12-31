using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>
    /// Cargo in multiplayer. The game sends only the list of units; every computer packs it by itself and sends out the
    /// unit nearest to the ramp first. So units placed by hand need a list that the game packs into the same drop order:
    /// then the host and the others drop the right units, with or without this mod. Where a unit stands is seen by its owner only.
    /// </summary>
    internal static class Packing
    {
        private const int AllOrders = 5040, MostInserts = 20000;
        private const float Apart = 0.0004f; // enough for a clear drop order, too little to see or to touch

        /// <summary>The order in which the game drops these units, as places in the list, or null if it can not pack them all.</summary>
        internal static int[]? Drops(IReadOnlyList<Vector2> units, float width, float length)
        {
            var packer = new RectPacker(width, length);
            var places = new Rect[units.Count];
            float far = 0f;
            for (int i = 0; i < places.Length; i++)
            {
                Rect? r = packer.Insert(units[i].x, units[i].y);
                if (r == null) return null;
                places[i] = r.Value;
                far = Mathf.Max(far, places[i].yMax);
            }
            float centre = length * 0.5f - Mathf.Lerp(far, 0f, 0.5f);
            return Order(places.Select(p => p.center.y - length * 0.5f + centre).ToArray()); // the game's own sums
        }

        private static int[] Order(float[] z) => Enumerable.Range(0, z.Length).OrderBy(i => z[i]).ToArray(); // level ones: the first in the list goes first, as in the game

        private static int[] Order(IReadOnlyList<Box> boxes, float length) => Order(boxes.Select(b => b.Z + b.L * 0.5f - length * 0.5f).ToArray());

        /// <summary>Whether these places drop the units of this list just as the game's own places do.</summary>
        internal static bool Same(IReadOnlyList<Vector2> units, IReadOnlyList<Box> boxes, float width, float length) =>
            units.Count == boxes.Count && Drops(units, width, length) is { } drops && drops.SequenceEqual(Order(boxes, length));

        /// <summary>
        /// The new list for units placed by hand: for each place in it, which unit of the old one comes there. The boxes are
        /// put in the same order. Null when the game can not pack the units into this drop order.
        /// </summary>
        internal static int[]? Find(IReadOnlyList<int> kinds, IReadOnlyList<Vector2> units, List<Box> boxes, float width, float length)
        {
            int n = kinds.Count;
            var size = new Dictionary<int, Vector2>();
            for (int i = 0; i < n; i++) size[kinds[i]] = units[i];
            int[] hand = Order(boxes, length), want = hand.Select(i => kinds[i]).ToArray();
            int inserts = 0, off = 0;

            // how many of the drops are wrong with this list, counted in drops; 0 is what is looked for
            int[]? Try(int[] list)
            {
                inserts += n;
                int[]? drops = Drops(list.Select(k => size[k]).ToArray(), width, length);
                off = drops == null ? int.MaxValue : Enumerable.Range(0, n).Count(t => list[drops[t]] != want[t]);
                return off == 0 ? drops : null;
            }

            int[] best = want.ToArray();
            int[]? found = null, now = kinds.ToArray();
            if ((found = Try(now)) == null && (found = Try(now = best)) == null)
            {
                if (Orders(want) <= AllOrders)
                {
                    now = want.OrderBy(k => k).ToArray();
                    while ((found = Try(now)) == null && Next(now)) { }
                }
                else
                {
                    var random = new System.Random(1);
                    int least = off, since = 0;
                    while (inserts < MostInserts)
                    {
                        now = best.ToArray();
                        for (int k = random.Next(1, 3); k > 0; k--)
                        {
                            int a = random.Next(n), b = random.Next(n), unit = now[a];
                            if (random.Next(2) == 0) (now[a], now[b]) = (now[b], now[a]);
                            else
                            {
                                List<int> l = now.ToList();
                                l.RemoveAt(a);
                                l.Insert(b, unit);
                                now = l.ToArray();
                            }
                        }
                        if ((found = Try(now)) != null) break;
                        if (off <= least) { if (off < least) since = 0; least = off; best = now; }
                        if (++since > 60 * n) { best = want.OrderBy(_ => random.Next()).ToArray(); least = int.MaxValue; since = 0; }
                    }
                }
            }
            if (found == null) return null;

            var from = new int[n];
            var after = new Box[n];
            float last = float.MinValue;
            for (int t = 0; t < n; t++)
            {
                Box b = boxes[hand[t]];
                float mid = b.Z + b.L * 0.5f;
                if (mid < last + Apart) b.Z += last + Apart - mid;
                last = Math.Max(mid, last + Apart);
                from[found[t]] = hand[t];
                after[found[t]] = b;
            }
            for (int i = 0; i < n; i++) boxes[i] = after[i];
            return from;
        }

        private static double Orders(int[] kinds)
        {
            double all = 1;
            var seen = new Dictionary<int, int>();
            for (int i = 0; i < kinds.Length; i++)
            {
                seen.TryGetValue(kinds[i], out int k);
                all = all * (i + 1) / (seen[kinds[i]] = k + 1);
            }
            return all;
        }

        /// <summary>Steps through every different order of a sorted list.</summary>
        private static bool Next(int[] a)
        {
            int i = a.Length - 2, j = a.Length - 1;
            while (i >= 0 && a[i] >= a[i + 1]) i--;
            if (i < 0) return false;
            while (a[j] <= a[i]) j--;
            (a[i], a[j]) = (a[j], a[i]);
            Array.Reverse(a, i + 1, a.Length - i - 1);
            return true;
        }
    }
}
