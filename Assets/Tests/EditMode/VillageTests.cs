using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Villages.Tests
{
    public class VillageTests
    {
        static Balance LoadBalance() => JsonUtility.FromJson<Balance>(Resources.Load<TextAsset>("balance").text);
        static Village New() => new Village(LoadBalance());

        static void Finish(Village v, int epoch)
        {
            foreach (var s in v.sites)
                if (s.plan.epoch == epoch)
                    for (int phase = 0; phase < s.plan.phases.Length; phase++)
                        for (int i = 0; i < s.done.Length; i++)
                            if (s.plan.slots[i].phase == phase) Assert.IsTrue(v.Place(s, i), s.plan.id + " " + i);
        }

        [Test] public void EveryPhaseHasParts()
        {
            foreach (var s in New().sites)
                for (int phase = 0; phase < s.plan.phases.Length; phase++)
                    Assert.IsTrue(s.plan.slots.Exists(x => x.phase == phase), s.plan.id);
        }

        [Test] public void EveryPartHasItsModelAndOldSavesStillFit()
        {
            var v = New();
            Assert.AreEqual(1206, v.Total);   // a save holds one tick per part, in this order
            Assert.AreEqual("hut1 hut2 house1 oven house2 house3 well house4 palisade granary pen workshop hall timber", string.Join(" ", v.sites.ConvertAll(s => s.plan.id)));
            foreach (var s in v.sites) foreach (var slot in s.plan.slots)
            {
                var go = Art.Make(slot.model, null, Vector3.zero);
                try { Assert.IsNotNull(go.GetComponent<MeshFilter>(), slot.model); Assert.IsNotNull(go.GetComponent<MeshFilter>().sharedMesh, slot.model); }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }

        [Test] public void GroundIsFlatUnderEverythingThatStands()
        {
            foreach (var s in New().sites)
                foreach (var slot in s.plan.slots) { var p = s.ToWorld(slot.pos); if (slot.pos.y < 0.5f) Assert.AreEqual(0, World.Relief(p.x, p.z), 1e-5f, s.plan.id); }
            foreach (var p in World.StationPos) Assert.AreEqual(0, World.Relief(p.x, p.z), 1e-5f);
            for (int i = 0; i < Plans.GateAngles.Length; i++) for (float t = 0; t <= 1; t += 0.05f) { var p = Plans.GatePoint(i) * t; Assert.AreEqual(0, World.Relief(p.x, p.z), 1e-5f); }
            float most = 0;
            for (float x = -20; x <= 20; x++) for (float z = -18; z <= 30; z++) { float h = World.Relief(x, z); Assert.GreaterOrEqual(h, 0); most = Mathf.Max(most, h); }
            Assert.That(most, Is.InRange(0.1f, 0.15f));
        }

        [Test] public void FeetStandOnTheGroundTheShaderDraws()
        {
            var v = New(); var world = new GameObject().AddComponent<World>();
            try
            {
                world.Build(v);
                var ground = world.transform.Find("Boden").GetComponent<Renderer>().sharedMaterial;
                var map = (Texture2D)ground.GetTexture("_HeightMap"); var area = ground.GetVector("_HeightArea");
                var mesh = world.transform.Find("Boden").GetComponent<MeshFilter>().sharedMesh.vertices;
                int seen = 0; float most = 0;
                foreach (var p in mesh)
                {
                    if (new Vector2(p.x, p.z).magnitude > World.Border || p.z < World.ShoreZ) continue;
                    float lift = map.GetPixelBilinear((p.x - area.x) * area.z, (p.z - area.y) * area.z).r;
                    Assert.AreEqual(p.y + lift, world.Seen(p.x, p.z), 2e-3f, p.ToString());
                    seen++; most = Mathf.Max(most, lift);
                }
                Assert.Greater(seen, 10000); Assert.Greater(most, 0.6f);
                float worst = 0; string where = "";
                void Flat(string what, Vector3 p, float up) { float h = Mathf.Abs(world.Seen(p.x, p.z) - up); if (h > worst) { worst = h; where = what + " " + p; } }
                foreach (var t in world.trees) Flat("Baum", t.transform.position, t.transform.position.y);
                foreach (var g in world.gathers) if (g.item != Item.Reed) Flat("Strauch", g.transform.position, 0);
                foreach (var p in World.StationPos) Flat("Werkplatz", p, 0);
                foreach (var s in v.sites) foreach (var slot in s.plan.slots) if (slot.pos.y < 0.5f) Flat(s.plan.id, s.ToWorld(slot.pos), 0);
                Assert.Less(worst, 0.03f, where);
            }
            finally { UnityEngine.Object.DestroyImmediate(world.gameObject); }
        }

        [Test] public void TheCurrentRunsAlongTheBankAndAroundRocks()
        {
            const int w = Flow.Width, d = Flow.Depth; const float t = Flow.Texel;
            var world = new GameObject().AddComponent<World>(); Color[] map;
            try { world.Build(New()); map = ((Texture2D)world.transform.Find("See").GetComponent<Renderer>().sharedMaterial.GetTexture("_FlowMap")).GetPixels(); }
            finally { UnityEngine.Object.DestroyImmediate(world.gameObject); }
            int wet = 0, open = 0, east = 0; float most = 0, into = 0, leak = 0; var fast = Vector2.zero;
            for (int k = 1; k < d - 1; k++)
                for (int i = 1; i < w - 1; i++)
                {
                    Color c = map[k * w + i], l = map[k * w + i - 1], r = map[k * w + i + 1], b = map[(k - 1) * w + i], u = map[(k + 1) * w + i];
                    foreach (float x in new[] { c.r, c.g, c.b, c.a }) Assert.IsTrue(!float.IsNaN(x) && !float.IsInfinity(x));
                    if (c.b <= 0) { Assert.AreEqual(0, new Vector2(c.r, c.g).magnitude, "Strömung auf dem Land"); continue; }
                    wet++; float x0 = Flow.Corner.x + i * t; if (x0 > -35 && x0 < 55) { open++; if (c.r > 0) east++; }   // behind the cliffs at both ends the water turns back
                    if (new Vector2(c.r, c.g).magnitude > most) { most = new Vector2(c.r, c.g).magnitude; fast = Flow.Corner + new Vector2(i, k) * t; }
                    if (Mathf.Min(l.b, r.b, b.b, u.b) <= 0) { into = Mathf.Max(into, Vector2.Dot(new Vector2(c.r, c.g), -new Vector2(r.b - l.b, u.b - b.b).normalized)); continue; }
                    if (c.b > 1) leak = Mathf.Max(leak, Mathf.Abs(r.r - l.r + u.g - b.g) / (2 * t));
                }
            Assert.Greater(wet, 50000); Assert.Greater(open, 30000); Assert.Greater(east, open * 0.95f, "Richtung");
            Assert.That(most, Is.InRange(0.3f, 1f), "am schnellsten bei " + fast); Assert.Less(into, 0.05f, "ins Ufer"); Assert.Less(leak, 0.02f, "Quellen");

            // one rock in a straight lake: still inside, faster beside it, water turning back behind it
            var rock = new List<Flow.Thing> { new Flow.Thing { at = new Vector2(0, -40), radius = 1, hold = 1 } };
            var one = Flow.Map((x, z) => z < -31 ? -1 : 0, rock); var none = Flow.Map((x, z) => z < -31 ? -1 : 0, new List<Flow.Thing>());
            Color At(Color[] m, float x, float z) => m[(int)((z - Flow.Corner.y) / t) * w + (int)((x - Flow.Corner.x) / t)];
            Assert.Less(Mathf.Abs(At(one, 0, -40).r), 0.02f); Assert.Greater(At(one, 0, -41.5f).r, At(none, 0, -41.5f).r * 1.2f);
            Assert.Less(At(one, 1.9f, -40).r, At(none, 1.9f, -40).r * 0.5f);
        }

        [Test] public void LakeFlowsAroundTheCliffAndFoamsUnderTheFall()
        {
            var world = new GameObject().AddComponent<World>();
            try
            {
                world.Build(New());
                var flow = (Texture2D)world.transform.Find("See").GetComponent<Renderer>().sharedMaterial.GetTexture("_FlowMap");
                Color At(Vector3 p) => flow.GetPixelBilinear((p.x - Flow.Corner.x) / (Flow.Width * Flow.Texel), (p.z - Flow.Corner.y) / (Flow.Depth * Flow.Texel));
                Assert.Less(At(World.FallAt).b, 0, "Fels"); Assert.Greater(At(World.FallFoot()).b, 0, "Fuß des Falls"); Assert.Greater(At(World.FallFoot()).a, 0.8f, "Schaum");
            }
            finally { UnityEngine.Object.DestroyImmediate(world.gameObject); }
        }

        [Test] public void ParticlesKeepTheirLimits()
        {
            var fx = Fx.Create();
            try
            {
                foreach (Fx.Kind kind in Enum.GetValues(typeof(Fx.Kind)))
                {
                    var r = fx.transform.Find(kind.ToString()).GetComponent<ParticleSystemRenderer>();
                    Assert.AreEqual("Villages/Particle", r.sharedMaterial.shader.name); Assert.AreEqual(1, r.mesh.bounds.size.z, 0.15f, kind.ToString());
                    r.GetComponent<ParticleSystem>().Play();   // outside the game it does not start by itself
                    Fx.Burst(kind, Vector3.zero, 3, Color.white, Color.white, 0, Vector3.zero, 0, 1, 1, 1, 1, false);
                    Assert.AreEqual(3, fx.Count(kind), kind.ToString());
                    Fx.Burst(kind, Vector3.zero, 1000, Color.white, Color.white, 0, Vector3.zero, 0, 1, 1, 1, 1, false);
                    Assert.AreEqual(Fx.Limits[(int)kind], fx.Count(kind), kind.ToString());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(fx.gameObject); }
        }

        [Test] public void MasksKeepTheirAreaInTheDistance()
        {
            foreach (string name in new[] { "broad", "needle", "tuft", "wheat", "blade" })
            {
                var mask = Masks.Get(name); float first = 0;
                for (int level = 0; level < Masks.Levels; level++)
                {
                    float share = Masks.Share(Array.ConvertAll(mask.GetPixels(level), c => c.r), 0.5f);
                    if (level == 0) { first = share; Assert.That(share, Is.InRange(0.15f, 0.75f), name); }
                    Assert.AreEqual(first, share, 0.08f, name + " " + level);
                }
            }
        }

        [Test] public void GrassKeepsOffBareGround()
        {
            var world = new GameObject().AddComponent<World>();
            try
            {
                world.Build(New()); int tufts = 0, chunks = 0;
                foreach (var f in world.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh.name != "Gras") continue;
                    var v = f.sharedMesh.vertices; tufts += v.Length / 8; chunks++;
                    for (int i = 0; i < v.Length; i += 4)
                    {
                        var p = (v[i] + v[i + 1]) / 2; p.y = 0;
                        Assert.Greater(p.z, World.ShoreZ + 3); Assert.Greater(World.Free(p), 0.19f, p.ToString());
                    }
                }
                Assert.That(tufts, Is.InRange(12000, 40000)); Assert.Less(chunks, 200);
            }
            finally { UnityEngine.Object.DestroyImmediate(world.gameObject); }
        }

        [Test] public void EveryTreeShapeKeepsItsHeightAndBudget()
        {
            foreach (var (model, height) in new[] { ("tree1", 5.5f), ("tree2", 5.7f), ("pine", 5.75f), ("hazel", 2.5f) })
                for (int i = 0; i < 3; i++)
                {
                    var go = Art.Make(Art.Variant(model, i), null, Vector3.zero);
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh; int corners = 0;
                    for (int s = 0; s < mesh.subMeshCount; s++) corners += (int)mesh.GetIndexCount(s);
                    Assert.AreEqual(height, go.GetComponent<Renderer>().bounds.max.y, 0.02f, go.name);
                    Assert.That(corners / 3, Is.InRange(1000, 3000), go.name);
                    UnityEngine.Object.DestroyImmediate(go);
                }
        }

        [Test] public void PartsFollowBuildingOrder()
        {
            var v = New(); var hut = v.sites[0];
            int cover = hut.plan.slots.FindIndex(s => s.phase == 1);
            Assert.IsFalse(v.Place(hut, cover));
            Assert.IsTrue(v.Place(hut, 0));
            Assert.IsFalse(v.Place(hut, 0));
            Assert.AreEqual(1, v.Placed);
        }

        [Test] public void LaterEpochIsLocked() { var v = New(); Assert.IsFalse(v.Place(v.sites[2], 0)); }

        [Test] public void WholeVillageCanBeBuilt()
        {
            var v = New();
            for (int e = 0; e < Plans.EpochNames.Length; e++) { Assert.AreEqual(e, v.Epoch); Finish(v, e); }
            Assert.IsTrue(v.Won);
            Assert.AreEqual(v.Total, v.Placed);
        }

        [Test] public void HousesBringVillagers()
        {
            var v = New();
            Assert.IsFalse(v.Assign(0, 1));
            Finish(v, 0);
            Assert.AreEqual(4, v.Population);
            Assert.IsTrue(v.Assign(0, 4));
            Assert.IsFalse(v.Assign(1, 1));
            Assert.IsFalse(v.Assign(1, -1));
        }

        [Test] public void StationProcessesAndLimits()
        {
            var v = New(); var s = v.stations[0];
            for (int i = 0; i < v.StationSlots; i++) Assert.IsTrue(s.Put());
            Assert.IsFalse(s.Put());
            s.Tick(v.B.processSeconds * 0.5f); Assert.IsFalse(s.Take());
            s.Tick(v.B.processSeconds * 0.6f); Assert.IsTrue(s.Take());
            Assert.IsTrue(s.Put());
        }

        [Test] public void CarryIsLimitedAndStrengthGrows()
        {
            var v = New();
            v.Gather(Item.Log, 99);
            Assert.AreEqual(v.B.baseCarry, v.Carried);
            while (v.Strength == 1) v.Gather(Item.Log, 1);
            Assert.AreEqual(v.B.baseCarry + v.B.carryPerStrength, v.Capacity);
        }

        [Test] public void UpgradesCostShells()
        {
            var v = New();
            Assert.IsFalse(v.Buy(1));
            Finish(v, 0);
            int before = v.Shells, price = v.Price(1), cap = v.Capacity;
            Assert.IsTrue(v.Buy(1));
            Assert.AreEqual(before - price, v.Shells);
            Assert.Greater(v.Capacity, cap);
            Assert.Greater(v.Price(1), price);
        }

        [Test] public void SaveRoundTrip()
        {
            var v = New(); Finish(v, 0); v.Assign(2, 3); v.Gather(Item.Reed, 2); v.stations[1].Put();
            var w = New(); w.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(v.Save())));
            Assert.AreEqual(v.Placed, w.Placed); Assert.AreEqual(v.Shells, w.Shells); Assert.AreEqual(1, w.Epoch);
            Assert.AreEqual(3, w.jobs[2]); Assert.AreEqual(2, w.carry[(int)Item.Reed]); Assert.AreEqual(1, w.stations[1].data.working.Count);
        }

        [Test] public void SaveFromBeforeTheLastEpochsGoesOn()
        {
            var v = New(); for (int e = 0; e < 4; e++) Finish(v, e);
            v.Gather(Item.Reed, 2); v.stations[2].Put(); v.Assign(3, 5);
            var d = v.Save(); Array.Resize(ref d.buildings, 9); Array.Resize(ref d.carry, 7); Array.Resize(ref d.jobs, 4); Array.Resize(ref d.stations, 3);   // as the version with four epochs wrote it
            var w = New(); w.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d)));
            Assert.AreEqual(776, w.Placed); Assert.AreEqual(4, w.Epoch); Assert.IsFalse(w.Won); Assert.AreEqual(v.Shells, w.Shells);
            Assert.AreEqual(2, w.carry[(int)Item.Reed]); Assert.AreEqual(0, w.carry[(int)Item.Tile]); Assert.AreEqual(5, w.jobs[3]); Assert.AreEqual(1, w.stations[2].data.working.Count); Assert.AreEqual(0, w.stations[3].data.ready);
            Finish(w, 4); Finish(w, 5); Assert.IsTrue(w.Won);
        }

        [Test] public void ClayGoesWhereItIsNeeded()
        {
            var v = New(); Assert.AreEqual(Item.Daub, v.StationFor(Item.Clay).product);
            for (int e = 0; e < 5; e++) Finish(v, e);
            var timber = v.sites.Find(s => s.plan.id == "timber");
            while (timber.Phase < 3) for (int i = 0; i < timber.done.Length; i++) if (timber.plan.slots[i].phase < 3) v.Place(timber, i);
            Assert.AreEqual(Item.Daub, v.StationFor(Item.Clay).product);
            for (int i = 0; i < timber.done.Length; i++) if (timber.plan.slots[i].phase == 3) v.Place(timber, i);
            Assert.AreEqual(Item.Tile, v.StationFor(Item.Clay).product); Assert.IsNull(v.StationFor(Item.Stone));
        }

        [Test] public void EveryGoodHasItsNumbersAndPictures()
        {
            var v = New();
            foreach (Item item in Enum.GetValues(typeof(Item))) { Assert.Greater(v.B.values[(int)item], 0); Assert.IsNotEmpty(Names.Of(item)); Assert.IsNotNull(Resources.Load<GameObject>("Models/" + Names.Model(item)), item.ToString()); }
            Assert.AreEqual(v.stations.Length, World.StationPos.Length); Assert.AreEqual(Plans.EpochNames.Length, Plans.EpochYears.Length); Assert.AreEqual(Plans.EpochNames.Length, Plans.EpochFacts.Length);
        }

        [Test] public void BrokenSaveIsRejectedUntouched()
        {
            var v = New(); var d = New().Save(); d.buildings[1] = "1";
            Assert.Throws<FormatException>(() => v.Load(d));
            Assert.AreEqual(0, v.Placed);
        }

        [Test] public void RoutesAvoidHouses()
        {
            var all = Plans.All().FindAll(p => p.half.x > 0);
            var a = new Vector3(-30, 0, 6); var b = new Vector3(0, 0, 4);
            var path = Route.Find(a, b, all, false);
            Assert.AreEqual(b, path[path.Count - 1]);
            Assert.Greater(path.Count, 1);
            var prev = a;
            foreach (var q in path)
            {
                for (float t = 0; t <= 1; t += 0.02f)
                    foreach (var o in all)
                    {
                        var l = Quaternion.Euler(0, -o.yaw, 0) * (Vector3.Lerp(prev, q, t) - o.pos);
                        Assert.IsFalse(Mathf.Abs(l.x) < o.half.x - 0.01f && Mathf.Abs(l.z) < o.half.y - 0.01f, o.id);
                    }
                prev = q;
            }
        }

        [Test] public void RoutesAvoidFireAndSeats()
        {
            var all = new List<Plan>(Plans.FirePlace); all.AddRange(Plans.All().FindAll(p => p.half.x > 0));
            var ends = new List<Vector3>();
            for (int i = 0; i < 12; i++) ends.Add(Quaternion.Euler(0, i * 30 + 7, 0) * Vector3.forward * (i % 2 == 0 ? 4.6f : 15.5f));
            foreach (var log in Plans.FirePlace) if (log.id == "seat") ends.Add(log.pos * 0.76f);   // in front of a log
            ends.RemoveAll(p => all.Exists(o => o.Covers(p)));
            Assert.Greater(ends.Count, 10);
            foreach (var a in ends)
                foreach (var b in ends)
                {
                    var prev = a;
                    foreach (var q in Route.Find(a, b, all, false))
                    {
                        for (float t = 0; t <= 1; t += 0.02f) foreach (var o in all) Assert.IsFalse(o.Covers(Vector3.Lerp(prev, q, t) * 0.9999f), o.id + " " + a + " " + b);
                        prev = q;
                    }
                }
        }

        [Test] public void PalisadeRouteUsesGate()
        {
            var path = Route.Find(new Vector3(-38, 0, 20), Vector3.zero, new List<Plan>(), true);
            Assert.AreEqual(Plans.GatePoint(0), path[0]);
        }

        [Test] public void MusicStaysInScaleAndGrows()
        {
            int Voices(int epoch, bool night)
            {
                var voices = new HashSet<string>();
                foreach (var n in Tones.Compose(new System.Random(3), epoch, night))
                {
                    voices.Add(n.voice);
                    Assert.Contains((n.pitch % 12 + 12) % 12, Tones.Scale);
                    Assert.That(n.time, Is.InRange(0f, 90f));
                }
                return voices.Count;
            }
            Assert.Less(Voices(0, false), Voices(1, false));
            Assert.Less(Voices(1, false), Voices(2, false));
            Assert.AreEqual(Voices(0, true), Voices(3, true));
        }

        [Test] public void SoundsAreCleanAndNotTooLoud()
        {
            foreach (var s in Tones.All())
            {
                float peak = 0; foreach (float v in s.Value) { Assert.IsFalse(float.IsNaN(v), s.Key); peak = Mathf.Max(peak, Mathf.Abs(v)); }
                Assert.That(peak, Is.InRange(0.05f, 1f), s.Key);
            }
        }

        [Test] public void EverySoundFileIsThere()
        {
            var clips = Sfx.Recorded();
            foreach (var name in "chop cut wood soft step creak fall buy done horn bird owl goat fire wind water cricket pluck drum stone".Split(' '))
            {
                Assert.IsTrue(clips.ContainsKey(name), name);
                foreach (var c in clips[name]) Assert.AreEqual(1, c.channels, c.name + " must be mono to have a place in the world");
            }
        }
    }
}
