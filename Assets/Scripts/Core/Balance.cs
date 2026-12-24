using System;

namespace Villages
{
    /// <summary>Carried goods. Log, Rods, Clay, Reed and Stone are raw; the others come out of a workplace. Saves count by this order, so new ones go to the end.</summary>
    public enum Item { Log, Post, Rods, Clay, Daub, Reed, Thatch, Stone, Tile }

    /// <summary>One purchasable upgrade, read from balance.json.</summary>
    [Serializable]
    public class UpgradeDef
    {
        public string id, name, text;
        public int max, price, unlock;
        public float step;
    }

    /// <summary>All tuning values. Source: Assets/Resources/balance.json.</summary>
    [Serializable]
    public class Balance
    {
        public int baseCarry, carryPerStrength, carryPerBasket;
        public float walkSpeed, jumpHeight, placeReach, useReach;
        public int chopHits, logsPerTree;
        public float chopSeconds, treeRegrowSeconds, gatherSeconds;
        public float processSeconds, helpFactor;
        public int stationSlots, slotsPerUpgrade;
        public float coldSeconds, nightColdFactor, warmSeconds, warmRadius, daySeconds, autosaveSeconds;
        public float villagerSpeed, villagerGatherSeconds;
        public int villagerCarry, xpPerGather;
        public float epochRewardShare, priceGrowth;
        public int[] milestones, values;
        public UpgradeDef[] upgrades;

        // Both curves come from How they build the pyramids (Balance.cs there).
        /// <summary>Experience needed to leave a strength level.</summary>
        public static int XpForLevel(int level) => (int)Math.Round(100 + 21.545 * level + 0.455 * level * level);
        /// <summary>Shells paid when the number of placed parts reaches a milestone.</summary>
        public static int MilestoneReward(int parts) => (int)Math.Round(16.4 * Math.Pow(parts, 0.371));
    }
}
