using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>
    /// What goes on in the heads of the villagers. The host asks it now and then; the answers are changes like any other. A wish always comes from
    /// how things are: what the village lacks, what the villager does all day, the time of day.
    /// </summary>
    public static class Folk
    {
        /// <summary>Places a villager may want to be shown, with a little room around.</summary>
        public static readonly (string name, Vector3 at)[] Places = { ("the lake", new Vector3(-6, 0, -29)), ("the river", new Vector3(52, 0, 24)), ("the old forest", new Vector3(-24, 0, 104)), ("the brook", new Vector3(-50, 0, 14)) };

        /// <summary>The next wish of a villager as a change, or null when they are content.</summary>
        public static Op? Think(Village v, Person p, System.Random luck, float night)
        {
            int open = 0; foreach (var one in v.folk) if (one.wish != Wish.None) open++;
            if (p.wish != Wish.None || open >= Mathf.Min(v.B.wishMost, 1 + v.folk.Count / 4)) return null;
            var all = new List<(float weight, Wish wish, int thing, int need)>(); float sum = 0;
            void Add(float weight, Wish wish, int thing, int need = 1)
            {
                if (v.folk.Exists(o => o.wish == wish && (wish == Wish.Rest || o.thing == thing))) return;   // somebody else has said so already
                all.Add((weight, wish, thing, need)); sum += weight;
            }
            if (!v.Won) foreach (var g in Plans.Goals[v.Epoch]) if (v.Count(g.id) < g.count) Add(1.5f, Wish.Build, Plans.Catalog.FindIndex(c => c.id == g.id));
            for (int i = 0; i < Plans.Catalog.Count; i++)
            {
                var c = Plans.Catalog[i];
                int enough = c.id switch { "bench" => 2 + v.folk.Count / 10, "torch" => 2 + v.folk.Count / 8, "pots" => 1 + v.folk.Count / 10, "banner" => v.folk.Count / 12, "field" => 1 + v.folk.Count / 12, "oven" => 1 + v.folk.Count / 20, "well" => 1 + v.folk.Count / 20, "fence" => 2, "pen" => 1, _ => 0 };
                if (c.epoch <= v.Epoch && v.Count(c.id) < enough) Add(0.8f, Wish.Build, i);
            }
            foreach (var item in new[] { Item.Log, Item.Rods, Item.Reed, Item.Clay, Item.Stone, Item.Ore })
                if (v.Epoch >= Plans.From(item)) Add(1, Wish.Bring, (int)item, luck.Next(2, 1 + v.B.baseCarry));
            if (p.job < 0) { for (int j = 0; j < v.jobs.Length; j++) if (Village.JobRaw[j] switch { Item.Log => true, Item.Stone => v.Epoch >= 4, Item.Ore => v.Epoch >= Plans.From(Item.Ore), Item.Grain => v.Farms, _ => v.Epoch > 0 }) Add(1.2f, Wish.Work, j); }
            else Add(1.5f, Wish.Rest, p.job);
            if (night > 0.3f) Add(7, Wish.Fire, 0); else if (night <= 0) for (int i = 0; i < Places.Length; i++) Add(0.9f, Wish.Walk, i);
            float pick = (float)luck.NextDouble() * sum;
            foreach (var one in all) if ((pick -= one.weight) <= 0) return new Op { what = Deed.Wish, who = -1, a = p.n, b = (int)one.wish, c = one.thing, x = one.need };
            return null;
        }
    }

    /// <summary>What villagers say. English lines; {0} is the thing, {1} the player's name. Every line has its German in de.txt.</summary>
    public static class Talk
    {
        static readonly string[] Build = { "Wouldn't it be grand to have this here: {0}?", "There is something I keep dreaming of. {0}: that is what we need!", "My neighbour says I dream too much. But look, there is room for it: {0}.", "If you find the time: {0}. It would make me so happy." };
        static readonly string[] Bring = { "Could you bring me {0}? My back is not what it was.", "I am making something. All I still need is {0}.", "You always carry so much. Would you spare me {0}?" };
        static readonly string[] Work = { "I am tired of standing around. Let me do this: {0}!", "My hands want something to do. {0}, that would suit me.", "Give me a task! I am good at this: {0}." };
        static readonly string[] Rest = { "Day in, day out the same work. May I rest for a while?", "My arms are sore. A quiet afternoon would do me good.", "I would like to sit in the sun and do nothing. Just once." };
        static readonly string[] Fire = { "The evening is mild. Will you sit by the fire with me?", "I know a good story. Come to the fire, I will tell it.", "It is dark and I don't like to be alone. Keep me company by the fire?" };
        static readonly string[] Walk = { "I have not left the village for ages. Take me to this place: {0}!", "Is it true what they say about {0}? Show me, I will follow you.", "I would so love to see {0}. Will you walk ahead?" };
        public static readonly string[] Thanks = { "Thank you, {1}! I won't forget that.", "You are a good soul, {1}.", "Oh! For me? You have made my day.", "That is what I call a neighbour. Thank you!", "Look at that! The whole village will hear about it." };
        public static readonly string[] Sulk = { "Never mind. I will manage on my own.", "Forget it, it was only a thought.", "Nobody listens to me." };
        public static readonly string[] Hello = { "Good day, {1}!", "Ah, {1}! Good to see you.", "Hello there!", "Fine weather for thatching, isn't it?", "Mind the mud, {1}." };
        public static readonly string[] Friend = { "{1}! Come, come!", "There you are, {1}! I was just talking about you.", "{1}! I have saved you a place by the fire." };
        public static readonly string[] Night = { "Still awake, {1}?", "Listen. The owl.", "Come closer to the fire, it is getting cold.", "The stars are bright tonight." };
        public static readonly string[] Heavy = { "That looks heavy, {1}!", "Careful with your back!", "You carry like an ox." };
        public static readonly string[] Cold = { "You are shivering, {1}! Off to the fire with you.", "Your lips are blue. Warm yourself!" };
        public static readonly string[] Tree = { "Timber! Did you see that?", "That was a mighty one!", "Whoa, watch where it falls!" };
        public static readonly string[] Two = { "Two at once! Then nothing can go wrong today.", "You two are always together.", "Many hands, quick end. Good that you are all here!" };
        public static readonly string[] Built = { "It is finished! Look at it!", "Our village is growing.", "My grandmother would not believe this." };
        public static readonly string[] Animal = { "Shh. A deer, over there.", "Did you see the fox?", "The hares are bold this year.", "The dog likes you, {1}." };

        public static readonly string[] Tame = { "It lets you stroke it! I have never seen that.", "You have a way with animals, {1}.", "Look, it is not afraid at all!" };

        public static readonly string[] Sit = { "Room for one more? Always!", "Rest your legs, {1}.", "Sit, sit. The work won't run away." };
        public static readonly string[] Rain = { "Quick, under a roof!", "The fields will be glad of the rain.", "You are getting soaked, {1}!", "A good roof is worth all the work now." };
        public static readonly string[] Bow = { "Look up! A rainbow!", "A rainbow! That brings luck.", "Smell that? The earth after the rain." };
        /// <summary>Chats of two villagers, always a line and its answer. The first two are about rain, from the third on they fit any time, the third also at night.</summary>
        public static readonly string[] Gossip =
        {
            "Rain again.", "My roof holds. Yours too?",
            "The old ones say it never rains twice from one cloud.", "The old ones never lived by a lake.",
            "I heard the owl last night.", "It hears you too. Every night.",
            "Have you seen what {1} has built?", "Seen it? I carried half of it!",
            "I dreamed of a house with two floors.", "And who sweeps the stairs?",
            "My bread did not rise today.", "Then we call it flat bread.",
            "The goats got out again.", "I know. They are in my beans.",
            "{1} never seems to sit down.", "Somebody has to work around here.",
            "Did a fish jump, or was that you?", "I was only washing my feet.",
            "Do you believe in the ghost by the waterfall?", "No. But I greet it, to be safe.",
            "We should have a feast.", "We had one yesterday.",
            "How many logs does a house need?", "One more than you have."
        };
        public static readonly string[][] All = { Build, Bring, Work, Rest, Fire, Walk, Thanks, Sulk, Hello, Friend, Night, Heavy, Cold, Tree, Two, Built, Animal, Tame, Sit, Rain, Bow, Gossip };

        /// <summary>How a villager puts their wish. The same words for every player.</summary>
        public static string Of(Person p)
        {
            var from = p.wish switch { Wish.Build => Build, Wish.Bring => Bring, Wish.Work => Work, Wish.Rest => Rest, Wish.Fire => Fire, _ => Walk };
            return from[(p.n + p.thing) % from.Length];
        }
    }
}
