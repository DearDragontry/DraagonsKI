using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Villages.Tests
{
    public class LangTests
    {
        static string Unescape(string s) => Regex.Unescape(s);

        /// <summary>Every English line that the player can see: all T("...") in the code, and the data that is translated where it is shown.</summary>
        static HashSet<string> Lines()
        {
            var all = new HashSet<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "\\bT\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) all.Add(Unescape(m.Groups[1].Value));
            var b = JsonUtility.FromJson<Balance>(Resources.Load<TextAsset>("balance").text);
            foreach (var u in b.upgrades) { all.Add(u.name); all.Add(u.text); }
            foreach (var p in Plans.All()) { all.Add(p.name); all.UnionWith(p.phases); }
            foreach (var list in new[] { Plans.EpochNames, Plans.EpochYears, Plans.EpochFacts, Options.ActNames, Options.Qualities }) all.UnionWith(list);
            return all;
        }

        [Test] public void EveryLineHasItsGerman()
        {
            var missing = new List<string>();
            foreach (string line in Lines()) if (!Lang.Table.ContainsKey(line)) missing.Add(line);
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }

        [Test] public void TranslationsTakeTheSameNumbers()
        {
            foreach (var pair in Lang.Table)
                for (int i = 0; i < 4; i++) Assert.AreEqual(pair.Key.Contains("{" + i + "}"), pair.Value.Contains("{" + i + "}"), pair.Key);
        }

        [Test] public void SavesMoveToTheNewNameOnceAndTheOldFolderStays()
        {
            string root = Path.Combine(Path.GetTempPath(), "thatchfolk-test"); if (Directory.Exists(root)) Directory.Delete(root, true);
            string old = Path.Combine(root, "Old"), now = Path.Combine(root, "New"); Directory.CreateDirectory(old); File.WriteAllText(Path.Combine(old, "dorf.json"), "a");
            try
            {
                Game.Inherit(now, "Old"); Assert.AreEqual("a", File.ReadAllText(Path.Combine(now, "dorf.json"))); Assert.IsTrue(File.Exists(Path.Combine(old, "dorf.json")));
                File.WriteAllText(Path.Combine(now, "dorf.json"), "b"); Game.Inherit(now, "Old"); Assert.AreEqual("b", File.ReadAllText(Path.Combine(now, "dorf.json")));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
