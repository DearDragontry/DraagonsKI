using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Villages.Tests
{
    public class OptionsTests
    {
        [Test] public void TakenKeySwaps()
        {
            var o = new Options(); int forward = o.keys[(int)Act.Forward], drop = o.keys[(int)Act.Drop];
            o.Bind(Act.Forward, drop);
            Assert.AreEqual(drop, o.keys[(int)Act.Forward]);
            Assert.AreEqual(forward, o.keys[(int)Act.Drop]);
        }

        [Test] public void KeysSurviveSaving()
        {
            var o = new Options(); o.Bind(Act.Use, Options.Mouse0 + 2);
            var back = JsonUtility.FromJson<Options>(JsonUtility.ToJson(o)); back.Check();
            CollectionAssert.AreEqual(o.keys, back.keys);
        }

        [Test] public void OlderFileKeepsNewSwitchesOn()
        {
            var o = new Options(); JsonUtility.FromJsonOverwrite("{\"quality\":1,\"vsync\":false}", o); o.Check();
            Assert.AreEqual(1, o.quality); Assert.IsFalse(o.vsync); Assert.IsTrue(o.clouds && o.bounce && o.film);
        }

        [Test] public void BrokenFileFallsBack()
        {
            var o = new Options { keys = new[] { 1, 1 }, quality = 99, music = -3, sensitivity = 0 }; o.Check();
            CollectionAssert.AreEqual(new Options().keys, o.keys);
            Assert.AreEqual(Options.Qualities.Length - 1, o.quality);
            Assert.AreEqual(0, o.music);
            Assert.Greater(o.sensitivity, 0);
            Assert.AreEqual(o.keys.Length, o.keys.Distinct().Count());
        }
    }
}
