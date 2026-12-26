using System;

namespace Villages
{
    /// <summary>Carried goods. Log, Rods, Clay, Reed, Stone, Grain and Ore are raw; the others come out of a workplace. Saves count by this order, so new ones go to the end.</summary>
    public enum Item { Log, Post, Rods, Clay, Daub, Reed, Thatch, Stone, Tile, Grain, Ore, Metal }

    /// <summary>One purchasable upgrade, read from balance.json.</summary>
    [Serializable]
    public class UpgradeDef
    {
        public string id, name, text;
        public int max, price, unlock;
        public float step;
    }

    /// <summary>A kind of wild animal, read from balance.json: how many, how fast (m/s) and how shy (m). See Game/Wild.cs.</summary>
    [Serializable]
    public class Beast
    {
        public string id, name;
        public int packs, count;
        /// <summary>Line of Talk.Animal that villagers say about it, -1 for none.</summary>
        public int words;
        /// <summary>alert and flee are the distances at which it looks up and runs (0 never flees and lives in the village), shy the seconds beside a calm player until it trusts them fully.</summary>
        public float walk, run, alert, flee, range, space, shy;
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
        /// <summary>A shower lasts about rainSeconds, about rainPause seconds lie between two.</summary>
        public float rainPause, rainSeconds;
        /// <summary>How far a stick flies, how fast the children run and how close they have to be to catch somebody, in metres.</summary>
        public float throwFar, kidRun, tagReach;
        /// <summary>One child for every kidsPer villagers, but never more than kidsMost.</summary>
        public int kidsMost, kidsPer;
        public int villagerCarry, xpPerGather, xpBase, xpStep, milestoneBase, milestoneStep;
        /// <summary>Goods that one part of a building takes.</summary>
        public int partCost;
        /// <summary>A field ripens in fieldSeconds and gives fieldGrain. An oven holds ovenGrain and makes a loaf of loafGrain in bakeSeconds, with a mill in the village millBread loaves.</summary>
        public float fieldSeconds, bakeSeconds;
        /// <summary>What later buildings bring: with foundry and smithy everybody harvests faster by the share metalPace each, with a smokehouse a meal lasts smokedMeal times as long, with a bathhouse it cheers bathMood times as much.</summary>
        public float metalPace, smokedMeal, bathMood;
        public int fieldGrain, ovenGrain, loafGrain, millBread, farmerCarry;
        /// <summary>A loaf lasts mealSeconds. So long somebody works faster by the share fedPace.</summary>
        public float mealSeconds, fedPace, moodMeal;
        /// <summary>Shells for the first and the second loft room of a house.</summary>
        public int[] loftShells;
        /// <summary>How much faster everybody is on a way, as a share.</summary>
        public float roadPace;
        public int maxSites, maxFolk, wishShells, wishMost;
        public float wishSeconds, wishPause, moodGain, moodLoss, moodGreet, moodPace;
        /// <summary>How many heaps may lie on the ground, and within how many metres a new one joins another.</summary>
        public int maxHeaps;
        public float heapNear;
        public float epochRewardShare, priceGrowth;
        public int[] milestones, values;
        public UpgradeDef[] upgrades;
        public Beast[] beasts;

        // Both grow in even steps, so that the next goal can be reckoned in the head: every level takes a few blows more, every milestone pays a few shells more.
        /// <summary>Experience needed to leave a strength level.</summary>
        public int XpForLevel(int level) => xpBase + xpStep * level;
        /// <summary>Shells paid for the milestone with this number, counted from 0.</summary>
        public int MilestoneReward(int number) => milestoneBase + milestoneStep * number;
    }
}
