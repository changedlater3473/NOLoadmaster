using System;
using System.Collections.Generic;
using System.Linq;

namespace Loadmaster
{
    internal enum Role { Air, Ground, Mixed, Ship, Cruise, Cluster, Radar }

    internal enum Kind { Other, Air, Ground, Ship, Cruise, Cluster, Radar, Gun, Jammer, Gear }

    /// <summary>One thing a station offers, with the game's own ratings of it.</summary>
    internal sealed class Offer
    {
        internal string Key = "", Type = "";
        internal Kind Kind;
        internal float VsAir, VsGround, VsRadar, Damage, Cost, RangeKm;
        internal int Count = 1;
        internal bool Far; // flies to targets beyond the horizon by itself
    }

    internal sealed class Post
    {
        internal int Points = 1; // hardpoints that carry the same
        internal List<int> Not = new List<int>(); // stations that must be empty for this one
        internal List<Offer> Offers = new List<Offer>();
    }

    /// <summary>
    /// Ready-made loadouts for any aircraft, picked from what its stations offer here and now. No nuclear weapons,
    /// no ballistic missiles, no cargo. No Unity in here, so it can be tested outside the game.
    /// </summary>
    internal static class Packages
    {
        internal const float LongKm = 30f;

        private const float MostExtra = 3f, MostRound = 1f; // million: an extra or a ground weapon that costs more is the pilot's own choice

        /// <param name="type">The game's own name of the weapon data, the only place that tells such weapons apart.</param>
        /// <param name="round">What one round costs, in millions; mount: what the thing itself costs.</param>
        internal static Kind KindOf(string type, bool missile, bool gun, bool jammer, bool laser, bool hook, bool far, bool never, float vsAir, float vsGround, float vsRadar, float round, float mount)
        {
            if (never) return Kind.Other;
            if (gun) return mount <= MostExtra ? Kind.Gun : Kind.Other;
            if (jammer) return mount <= MostExtra ? Kind.Jammer : Kind.Other;
            if (hook || laser) return mount <= MostExtra ? Kind.Gear : Kind.Other;
            if (missile && vsAir >= 0.75f && vsGround < 0.1f) return Kind.Air;
            if (type.Contains("AShM")) return Kind.Ship;
            if (type.Contains("CruiseMissile")) return Kind.Cruise;
            if (type.Contains("bomb_500_glide")) return Kind.Cluster;
            if (missile && vsRadar >= 0.9f) return Kind.Radar;
            return !far && vsGround >= 0.4f && round <= MostRound ? Kind.Ground : Kind.Other;
        }

        internal static string Name(Role role) => role switch
        {
            Role.Air => "Air to air",
            Role.Ground => "Air to ground",
            Role.Mixed => "Mixed",
            Role.Ship => "Anti-ship",
            Role.Cruise => "Cruise missiles",
            Role.Cluster => "Submunitions",
            _ => "Anti-radar",
        };

        /// <summary>Whether a role is about this weapon, besides missiles against aircraft. Most anti-ship missiles are cruise missiles too.</summary>
        private static bool Suits(Role role, Offer o) => role switch
        {
            Role.Ship => o.Kind == Kind.Ship,
            Role.Cruise => o.Kind == Kind.Cruise || o.Kind == Kind.Ship && o.Far,
            Role.Cluster => o.Kind == Kind.Cluster,
            Role.Radar => o.Kind == Kind.Radar,
            _ => o.Kind == Kind.Ground,
        };

        /// <summary>The ones that make sense for this aircraft, by name.</summary>
        internal static List<(string Name, Offer?[] Picks)> All(List<Post> posts)
        {
            var all = new List<(string Name, Offer?[] Picks)>();
            foreach (Role role in Enum.GetValues(typeof(Role)))
            {
                if (!(Pick(posts, role) is { } p)) continue;
                int same = all.FindIndex(a => a.Picks.Select(o => o?.Key).SequenceEqual(p.Select(o => o?.Key)));
                if (same < 0) all.Add((Name(role), p));
                else if (role == Role.Cruise) all[same] = (all[same].Name + " / cruise", p); // so that it is found under both names
            }
            return all;
        }

        /// <returns>What to hang on each station, null for nothing; or null when the aircraft has no weapons for this.</returns>
        internal static Offer?[]? Pick(List<Post> posts, Role role)
        {
            // Two stations that rule each other out: the better one stays, for this role.
            var open = Enumerable.Range(0, posts.Count).ToList();
            foreach (int i in Enumerable.Range(0, posts.Count).OrderByDescending(i => posts[i].Not.Count))
            {
                List<int> not = posts[i].Not.Where(n => open.Contains(n) && n != i).ToList();
                if (not.Count == 0 || !open.Contains(i)) continue;
                if (Worth(posts[i], role) > not.Sum(n => Worth(posts[n], role))) open.RemoveAll(not.Contains);
                else open.Remove(i);
            }

            List<int> air = open.Where(i => posts[i].Offers.Any(o => o.Kind == Kind.Air)).ToList();
            List<int> ground = open.Where(i => posts[i].Offers.Any(o => Suits(role, o))).ToList();
            List<int> either = air.Intersect(ground).ToList();
            if ((role == Role.Air || role == Role.Mixed) && air.Count == 0 || role != Role.Air && ground.Count == 0) return null;

            // From the outside in: missiles against aircraft for all, for half, or for one pair that is left for
            // self-defence. A station that takes nothing for the ground gets them anyway.
            int wanted = role == Role.Air ? either.Count : role == Role.Mixed ? (either.Count + 1) / 2 : air.Count > either.Count ? 0 : 1;
            var picks = new Offer?[posts.Count];
            var used = new Dictionary<string, int>();
            int shorts = 0, longs = 0;
            foreach (int i in Enumerable.Reverse(air))
            {
                if (picks[i] != null) continue;
                bool shared = either.Contains(i);
                if (shared && (wanted <= 0 || !Spare(i))) continue;
                bool near = role == Role.Ground || shorts * 2 <= longs; // a third of them for close in
                Offer pick = posts[i].Offers.Where(o => o.Kind == Kind.Air).OrderByDescending(o => o.RangeKm < LongKm == near).ThenByDescending(Value).First();
                Fire(i, pick);
                if (shared) wanted--;
                if (!(Twin(posts, i) is int twin) || !open.Contains(twin) || picks[twin] != null || shared && !Spare(twin)) continue;
                Fire(twin, pick);
                if (shared && role == Role.Mixed) wanted--;
            }
            if ((role == Role.Air || role == Role.Mixed) && picks.All(p => p == null)) return null;
            if (role != Role.Air)
                foreach (int i in ground)
                {
                    if (picks[i] != null) continue;
                    // A second kind of weapon is worth a little more than still more of the first.
                    Offer pick = posts[i].Offers.Where(o => Suits(role, o)).OrderByDescending(o => role == Role.Cruise && o.Kind == Kind.Cruise).ThenByDescending(o => Value(o) * (used.TryGetValue(o.Type, out int n) ? (float)Math.Pow(0.85, n) : 1f)).First();
                    Take(i, pick);
                    if (Twin(posts, i) is int twin && open.Contains(twin) && picks[twin] == null) Take(twin, pick);
                }
            // What is left: guns, jammers, radars and hooks.
            foreach (int i in open)
                if (picks[i] == null)
                    picks[i] = posts[i].Offers.Where(o => o.Kind == Kind.Jammer || o.Kind == Kind.Gear || o.Kind == Kind.Gun && (role == Role.Air ? o.VsAir : o.VsGround) >= 0.12f)
                        .OrderByDescending(o => o.Kind == Kind.Jammer ? 2f : o.Kind == Kind.Gun ? role == Role.Air ? o.VsAir : o.VsGround : 1f).FirstOrDefault();
            return picks;

            // Whether a station for ground weapons is left without this one.
            bool Spare(int i) => role == Role.Air || ground.Any(g => g != i && picks[g] == null);

            void Fire(int i, Offer pick)
            {
                Take(i, pick);
                if (pick.RangeKm < LongKm) shorts += pick.Count * posts[i].Points;
                else longs += pick.Count * posts[i].Points;
            }

            void Take(int i, Offer pick)
            {
                picks[i] = posts[i].Offers.First(o => o.Key == pick.Key);
                used[pick.Type] = used.TryGetValue(pick.Type, out int n) ? n + 1 : 1;
            }
        }

        /// <summary>The other wing's station: a neighbour with one point and the same choices.</summary>
        private static int? Twin(List<Post> posts, int i)
        {
            if (posts[i].Points != 1) return null;
            foreach (int k in new[] { i - 1, i + 1 })
                if (k >= 0 && k < posts.Count && posts[k].Points == 1 && !posts[k].Not.Contains(i) && posts[k].Offers.Count > 1 && posts[k].Offers.Select(o => o.Key).SequenceEqual(posts[i].Offers.Select(o => o.Key))) return k;
            return null;
        }

        /// <summary>More of them is better, but less so with each one; what they cost counts against them.</summary>
        internal static float Value(Offer o)
        {
            float rating = o.Kind == Kind.Air ? o.VsAir : o.Kind == Kind.Radar ? o.VsRadar : o.VsGround * Math.Min(o.Damage / 1.5f, 1f) * (o.RangeKm >= 8f ? 1.15f : 1f);
            return rating * (float)Math.Pow(Math.Min(o.Count, 10), 0.6) - 0.1f * o.Cost * (float)Math.Pow(o.Count, 0.6);
        }

        private static float Worth(Post p, Role role)
        {
            float best = 0f;
            foreach (Offer o in p.Offers)
            {
                float v = o.Kind == Kind.Air && (role == Role.Air || role == Role.Mixed) || Suits(role, o) && role != Role.Air ? Value(o) : o.Kind == Kind.Gun ? 0.3f * (role == Role.Air ? o.VsAir : o.VsGround) : 0f;
                best = Math.Max(best, v);
            }
            return best * p.Points;
        }
    }
}
