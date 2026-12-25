using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Villages
{
    /// <summary>Everything that can change the village. The order is part of the network protocol.</summary>
    public enum Deed { Part, Found, Raze, Gather, Put, Take, Help, Ready, Drop, Buy, Job, Wish, Give, Grant, Fade, Greet, Say, Fell, Join, Wave, Stroke, Rain, Throw, Tag, Lift, Reap, Stoke, Bake, Eat }

    /// <summary>What is in the right hand. The names are those of the models, the order is part of the network protocol.</summary>
    public enum Gear : byte { None, Axe, Sickle, Knife, Spade, Pick, Mallet }

    /// <summary>One change. Every change of the village goes through one, so that all players of a village see the same: the host applies it and sends it on.</summary>
    public struct Op
    {
        public Deed what;
        /// <summary>The player who does it, or -1 for a villager or the village itself.</summary>
        public int who;
        public int a, b, c;
        public float x, z, yaw;
        public string text;

        public void Write(BinaryWriter w) { w.Write((byte)what); w.Write((sbyte)who); w.Write(a); w.Write(b); w.Write(c); w.Write(x); w.Write(z); w.Write(yaw); w.Write(text ?? ""); }
        public static Op Read(BinaryReader r) => new Op { what = (Deed)r.ReadByte(), who = r.ReadSByte(), a = r.ReadInt32(), b = r.ReadInt32(), c = r.ReadInt32(), x = r.ReadSingle(), z = r.ReadSingle(), yaw = r.ReadSingle(), text = r.ReadString() };
    }

    /// <summary>What belongs to one player. Shells, upgrades and buildings belong to all.</summary>
    [Serializable]
    public class Hero
    {
        public string id = "", name = "";
        public int strength = 1, xp;
        public int[] carry = new int[Village.Goods];
        public float cold;
        public Vector3 at;
        public int Carried { get { int n = 0; foreach (int c in carry) n += c; return n; } }
    }

    /// <summary>Goods that a player has put on the ground. They lie there until somebody picks them up.</summary>
    [Serializable]
    public class Heap
    {
        public int id;
        public int[] goods = new int[Village.Goods];
        public float x, z;
        public Vector3 Place => new Vector3(x, 0, z);
        public int Count { get { int n = 0; foreach (int g in goods) n += g; return n; } }
    }

    public enum Wish { None, Build, Bring, Work, Rest, Fire, Walk }

    /// <summary>One villager with a home, a task, a mood and sometimes a wish.</summary>
    [Serializable]
    public class Person
    {
        /// <summary>Number in the order of moving in. Look and name follow from it.</summary>
        public int n;
        public int home, job = -1;
        /// <summary>Seconds until they are hungry again.</summary>
        public float full;
        /// <summary>0 grumpy to 1 cheerful. Cheerful people work faster.</summary>
        public float mood = 0.6f;
        public Wish wish;
        /// <summary>What is wished for: building in the catalogue, good, task or place, how much of it, and how much is there.</summary>
        public int thing, need, have;
        /// <summary>Seconds until the wish is given up, or until the next one may come. Only the host counts.</summary>
        public float left;
        /// <summary>How often each player has done them a favour.</summary>
        public List<int> bond = new List<int>();

        static readonly string[] Women = "Ada Runa Hilde Frida Alva Edda Gerda Ida Linde Mila Oda Tilda Ulla Wilma Yrsa Asta Bruna Dagny Elke Fenja Greta Helga Inga Jorun Karla Liv Maren Nela Ragna Berta".Split(' ');
        static readonly string[] Men = "Arn Bero Dag Egon Falk Gero Hagen Ivo Jorn Knut Lars Odo Rolf Sven Till Udo Veit Wido Bodo Eike Finn Gunnar Harm Kuno Leif Nils Otto Ralf Torge Wolf".Split(' ');
        public string Name => n % 2 == 0 ? Women[n / 2 % Women.Length] : Men[n / 2 % Men.Length];
        public int Bond(int hero) => hero >= 0 && hero < bond.Count ? bond[hero] : 0;
    }
}
