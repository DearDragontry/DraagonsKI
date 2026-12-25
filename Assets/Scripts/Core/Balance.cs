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
        public int villagerCarry, xpPerGather, xpBase, xpStep, milestoneBase, milestoneStep;
        public int maxSites, maxFolk, wishShells, wishMost;
        public float wishSeconds, wishPause, moodGain, moodLoss, moodGreet, moodPace;
        public float epochRewardShare, priceGrowth;
        public int[] milestones, values;
        public UpgradeDef[] upgrades;

        // Both grow in even steps, so that the next goal can be reckoned in the head: every level takes a few blows more, every milestone pays a few shells more.
        /// <summary>Experience needed to leave a strength level.</summary>
        public int XpForLevel(int level) => xpBase + xpStep * level;
        /// <summary>Shells paid for the milestone with this number, counted from 0.</summary>
        public int MilestoneReward(int number) => milestoneBase + milestoneStep * number;
    }
}
