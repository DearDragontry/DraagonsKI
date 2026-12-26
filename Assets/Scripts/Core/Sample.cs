using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>A village laid out by hand, epoch by epoch: a street from the fire to the market, farms on the brook, a mill on the river, piles by the lake and the towns of later people around it. For tests and the picture run.</summary>
    public static class Sample
    {
        static readonly (string id, float x, float z, float yaw)[][] places =
        {
            new[] { ("hut", -7.5f, -7f, 40f), ("hut", 8f, -7f, -40f), ("bench", 5f, 4.5f, 230f), ("hut", -11.5f, 2f, 100f) },
            new[] { ("house4", -13f, 13f, 90f), ("house4", 13f, 13f, -90f), ("oven", 5.5f, 7.5f, 200f), ("footbridge", -50f, 8f, 0f), ("torch", -3.6f, 8f, 0f), ("torch", 3.6f, 14f, 0f), ("pots", -4.6f, 16.5f, 30f), ("fence", -30f, 1f, 0f), ("fence", -33f, 1f, 0f), ("fence", -36f, 1f, 0f) },
            new[] { ("house5", -14.5f, 24f, 90f), ("house5", 14.5f, 24f, -90f), ("well", 0f, 19f, 0f), ("field", -34f, 6f, 0f), ("field", -34f, 13f, 0f), ("field", -34f, 20f, 0f), ("house5", -14.5f, 35f, 90f), ("banner", 4.4f, 19f, -90f), ("pots", 5.2f, 28.5f, 10f), ("bench", -4f, 30f, 90f), ("torch", -3.6f, 29.5f, 0f), ("torch", 3.6f, 40f, 0f) },
            new[] { ("house9", 22f, 36f, -90f), ("gate", 0f, 88f, 0f), ("wall", 7.4f, 88f, 0f), ("wall", 16.8f, 87.5f, 8f), ("wall", 26f, 85f, 20f), ("wall", 34.5f, 81f, 30f), ("wall", -7.4f, 88f, 0f), ("wall", -16.8f, 87.5f, -8f), ("wall", -26f, 85f, -20f), ("wall", -34.5f, 81f, -30f), ("banner", -3.4f, 85f, 180f), ("banner", 3.4f, 85f, 180f) },
            new[] { ("granary", -26f, 28f, 90f), ("pen", -27f, 39f, 0f), ("workshop", 22f, -12f, -60f), ("hall", -17f, 47f, 110f), ("bridge", 62f, 44f, 0f), ("house5", -36f, 30f, 180f), ("torch", 45f, 44f, 0f), ("fence", 30f, 27f, 0f) },
            new[] { ("pile", 31f, -20f, 180f), ("pile", 40f, -19f, 180f), ("pile", -27f, -17f, 180f), ("jetty", 34f, -33f, 0f), ("smokehouse", -20f, -23f, 0f) },
            new[] { ("stall", -36f, 52f, 90f), ("stall", -36f, 66f, 90f), ("foundry", -50f, 58f, 0f), ("barrow", -55f, 42f, 0f) },
            new[] { ("loghouse", -50f, 72f, 0f), ("loghouse", -48f, 84f, 0f), ("smithy", -62f, 64f, 0f), ("store", -58f, 54f, 0f), ("mudwall", -33f, 104f, 0f), ("mudwall", -23.56f, 104f, 0f), ("mudwall", -14.12f, 104f, 0f), ("mudwall", 14.12f, 104f, 0f) },
            new[] { ("striphouse", 30f, 100f, 180f), ("striphouse", 40f, 100f, 180f), ("villa", 22f, 122f, 180f), ("bath", 40f, 118f, 180f), ("watchtower", 0f, 112f, 180f) },
            new[] { ("motte", -24f, 120f, 180f), ("church", -40f, 112f, 180f), ("pithouse", -8f, 122f, 180f), ("pithouse", -10f, 130f, 180f) },
            new[] { ("timber", 14f, 47f, -90f), ("timber", 15f, 59f, -90f), ("well", 0f, 74f, 0f), ("timber", -14f, 59f, 90f), ("bench", 5f, 50f, -90f), ("pots", 6.5f, 53f, 80f) },
            new[] { ("timber", -14f, 71f, 90f), ("timber", 15f, 71f, -90f), ("market", 0f, 57f, 0f), ("mill", 60f, 26f, 0f), ("tower", 34f, 62f, 180f), ("timber", 30f, 52f, -90f), ("timber", 82f, 46f, -90f), ("house4", 84f, 60f, 200f), ("field", 80f, 30f, 0f), ("field", 88f, 30f, 0f), ("torch", -4.8f, 64f, 0f), ("torch", 4.8f, 50f, 0f), ("banner", 5f, 64f, 90f), ("banner", -5f, 50f, 90f) },
            new[] { ("townhall", 84f, 74f, 180f), ("stonechurch", 98f, 50f, -90f), ("printing", 96f, 68f, 180f), ("postmill", 92f, 14f, 0f), ("fountain", 92f, 62f, 0f) }
        };

        /// <summary>Founds what belongs to an epoch and builds it up to a share of its parts. What does not fit moves aside a little.</summary>
        public static List<Site> Build(Village v, int epoch, float share = 1)
        {
            var laid = new List<Site>();
            foreach (var (id, x, z, yaw) in places[epoch])
            {
                var kind = Plans.Find(id); int before = v.sites.Count;
                for (int i = 0; i < 400 && v.sites.Count == before; i++)
                {
                    float a = i * 2.4f, r = 0.55f * Mathf.Sqrt(i); var p = v.Snap(kind.At(new Vector3(x + r * Mathf.Cos(a), 0, z + r * Mathf.Sin(a)), yaw));
                    if (v.Refuses(p) == null) v.Found(id, p.pos, p.yaw, -1, p.cut);
                }
                if (v.sites.Count > before) laid.Add(v.sites[v.sites.Count - 1]);
            }
            foreach (var s in laid) Raise(v, s, Mathf.RoundToInt(s.done.Length * share));
            return laid;
        }

        /// <summary>Sets the next parts of a building without asking for the material.</summary>
        public static void Raise(Village v, Site s, int parts = 9999)
        {
            for (int left = parts, i = 0; left > 0 && !s.Complete; i = (i + 1) % s.done.Length) if (v.Place(s, i)) left--;
        }

        /// <summary>How many buildings an epoch should get, to notice when one found no place.</summary>
        public static int Planned(int epoch) => places[epoch].Length;
    }
}
