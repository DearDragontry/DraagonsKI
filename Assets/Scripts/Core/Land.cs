using System;
using UnityEngine;

namespace Villages
{
    /// <summary>The shape of the valley without any scene objects: hills, lake, river, brook and forest pond, and where one may build.</summary>
    public static class Land
    {
        /// <summary>Height of all still and flowing water.</summary>
        public const float Water = -0.18f;
        /// <summary>Mean shore of the lake in the south, and how far players may go from the middle of the valley.</summary>
        public const float ShoreZ = -33f, Border = 122f;
        /// <summary>Middle of the valley, not of the first camp, which lies at the origin.</summary>
        public static readonly Vector3 Middle = new Vector3(14, 0, 46);
        /// <summary>Radius around the middle inside which the ground is flat enough to build.</summary>
        public const float BuildRadius = 96f;
        public const float RiverHalf = 4.6f, BrookHalf = 1.5f;
        /// <summary>The pond in the forest, where the brook comes from. y is its radius.</summary>
        public static readonly Vector3 Pond = new Vector3(-88, 11, 76);

        /// <summary>Workplaces, in the order of Village.stations, and the clay pit. They keep their places.</summary>
        public static readonly Vector3[] Stations = { new Vector3(-9, 0, -16), new Vector3(15, 0, -6.5f), new Vector3(2, 0, -18), new Vector3(21.5f, 0, 1.1f), new Vector3(-2.5f, 0, -24.5f) };
        public static readonly Vector3 ClayPit = new Vector3(15, 0, -13);

        /// <summary>The shore of the lake at x: small bays instead of a ruler line.</summary>
        public static float Shore(float x) => ShoreZ + 1.4f * Mathf.Sin(x * 0.11f) * Mathf.Sin(x * 0.043f + 0.6f);

        /// <summary>Middle of the river at z.</summary>
        public static float RiverX(float z) => 60 + 9 * Mathf.Sin(z * 0.034f) + 3.5f * Mathf.Sin(z * 0.083f + 1);
        /// <summary>Middle of the brook at z, from the pond down to the lake.</summary>
        public static float BrookX(float z) => Mathf.Lerp(-45, Pond.x + 3, Mathf.InverseLerp(ShoreZ, Pond.z, z)) + 4.5f * Mathf.Sin(z * 0.09f) * Mathf.Clamp01((Pond.z - z) / 25);

        static float Aside(Func<float, float> line, float x, float z) { float slope = line(z + 0.5f) - line(z - 0.5f); return Mathf.Abs(x - line(z)) / Mathf.Sqrt(1 + slope * slope); }
        /// <summary>Metres from the bank of the river, negative on the water.</summary>
        public static float FromRiver(float x, float z) => Aside(RiverX, x, z) - RiverHalf - 0.8f * Mathf.Sin(z * 0.21f);
        /// <summary>Metres from the bank of the brook or the pond, negative on the water.</summary>
        public static float FromBrook(float x, float z)
        {
            float pond = new Vector2(x - Pond.x, z - Pond.z).magnitude - Pond.y * (1 + 0.12f * Mathf.Sin(3 * Mathf.Atan2(z - Pond.z, x - Pond.x)));
            return z > Pond.z ? pond : Mathf.Min(pond, Aside(BrookX, x, z) - BrookHalf);
        }
        /// <summary>Metres from any water, negative on it.</summary>
        public static float FromWater(float x, float z) => Mathf.Min(z - Shore(x), Mathf.Min(FromRiver(x, z), FromBrook(x, z)));

        /// <summary>The bed below a bank: s metres from the water line, down to depth.</summary>
        static float Bed(float s, float depth) => s > 1.4f ? 0 : s > 0 ? Mathf.Lerp(Water, 0, Mathf.SmoothStep(0, 1, s / 1.4f)) : Mathf.Lerp(Water, -depth, Mathf.SmoothStep(0, 1, -s / (depth * 1.7f)));

        /// <summary>Height of the ground, without the small bumps that only the shader shows.</summary>
        public static float Height(float x, float z)
        {
            float d = new Vector2(x - Middle.x, z - Middle.z).magnitude, river = FromRiver(x, z), brook = FromBrook(x, z), lake = z - Shore(x);
            float k = Mathf.Clamp01((d - BuildRadius - 4) / 44) * Mathf.Clamp01((z + 26) / 25) * Mathf.SmoothStep(0, 1, (river - 3) / 32) * Mathf.SmoothStep(0, 1, (brook - 2) / 16);
            float h = k * k * (1 + 6 * Mathf.PerlinNoise(x * 0.045f + 50, z * 0.045f + 50));
            return h + Mathf.Min(Bed(lake, 1.6f), Mathf.Min(Bed(river, 1.15f), Bed(brook, brook < -3 ? 1.3f : 0.5f)));
        }

        /// <summary>True where the ground lies dry and level enough for a building.</summary>
        public static bool Level(Vector3 p) => new Vector2(p.x - Middle.x, p.z - Middle.z).magnitude < BuildRadius && FromWater(p.x, p.z) > 1.5f && p.z > ShoreZ + 5;

        /// <summary>1 in the thick of the forest in the west and north, 0 on the open meadow.</summary>
        public static float Forest(float x, float z)
        {
            float west = Mathf.InverseLerp(-46, -66, x), d = new Vector2(x - Middle.x, z - Middle.z).magnitude;
            return Mathf.Max(west, Mathf.InverseLerp(66, 92, d)) * (0.55f + 0.45f * Mathf.SmoothStep(0, 1, (Mathf.PerlinNoise(x * 0.05f + 7, z * 0.05f + 3) - 0.3f) * 4));
        }
    }
}
