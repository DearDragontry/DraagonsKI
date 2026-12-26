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

        static void Finish(Village v, int epoch) => Sample.Build(v, epoch);
        /// <summary>The fixed village of the versions before free building, finished up to an epoch.</summary>
        static void Old(Village v) { foreach (var p in Plans.First()) v.Lay(p); }
        static Site Place(Village v, string kind, float x, float z, float yaw = 0) => v.Found(kind, new Vector3(x, 0, z), yaw) ? v.sites[v.sites.Count - 1] : null;

        [Test] public void EveryPhaseHasPartsAndEveryPartItsModel()
        {
            var seen = new HashSet<string>();
            foreach (var p in Plans.Catalog)
            {
                for (int phase = 0; phase < p.phases.Length; phase++) Assert.IsTrue(p.slots.Exists(x => x.phase == phase), p.id);
                foreach (var slot in p.slots) seen.Add(slot.model);
            }
            foreach (string model in seen)
            {
                var go = Art.Make(model, null, Vector3.zero);
                try { Assert.IsNotNull(go.GetComponent<MeshFilter>(), model); Assert.IsNotNull(go.GetComponent<MeshFilter>().sharedMesh, model); }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
        }

        // ---------- free building ----------
        [Test] public void EveryGoalCanBeReachedFromTheCampToTheFreeCity()
        {
            var v = New();
            for (int e = 0; e < Plans.EpochNames.Length; e++)
            {
                Assert.AreEqual(e, v.Epoch); Assert.AreEqual(0, v.Progress, 0.99f);
                Assert.AreEqual(Sample.Planned(e), Sample.Build(v, e).Count, "epoch " + e);
            }
            Assert.IsTrue(v.Won); Assert.AreEqual(1, v.Progress); Assert.Greater(v.Placed, 3000); Assert.LessOrEqual(v.Population, v.B.maxFolk);
        }

        [Test] public void ABuildingNeedsItsPlace()
        {
            var v = New();
            string Why(string id, float x, float z, float yaw = 0) => v.Refuses(Plans.Find(id).At(new Vector3(x, 0, z), yaw));
            Assert.IsNull(Why("hut", 10, 12)); Assert.AreEqual("This comes in a later epoch", Why("house4", 10, 12));
            Assert.AreEqual("The fire needs its place", Why("hut", 1, 1)); Assert.AreEqual("Workplaces stand here", Why("hut", -9, -15));
            Assert.AreEqual("Too close to the water", Why("hut", 10, Land.ShoreZ + 1)); Assert.AreEqual("The ground is not level here", Why("hut", 14, 46 + 99));
            Assert.IsNotNull(Place(v, "hut", 10, 12)); Assert.AreEqual("Something stands here already", Why("hut", 11, 13)); Assert.IsNull(Place(v, "hut", 11, 13)); Assert.AreEqual(1, v.sites.Count);
        }

        [Test] public void BridgesCrossTheWaterAndTheMillReachesTheRiver()
        {
            var v = New(); for (int e = 0; e <= Plans.Find("mill").epoch; e++) Finish(v, e);
            foreach (var (id, x) in new[] { ("bridge", Land.RiverX(80) + 2), ("footbridge", Land.BrookX(20) - 1), ("mill", Land.RiverX(70) - 7) })
            {
                float z = id == "bridge" ? 80 : id == "mill" ? 70 : 20; var p = v.Snap(Plans.Find(id).At(new Vector3(x, 0, z), 33));
                Assert.IsNull(v.Refuses(p), id); Assert.IsNotNull(v.Refuses(Plans.Find(id).At(new Vector3(-24, 0, 60), 0)), id + " on the meadow");
            }
        }

        [Test] public void PalisadesLineUp()
        {
            var v = New(); for (int e = 0; e < 3; e++) Finish(v, e);
            var one = Place(v, "wall", 0, 95); var next = v.Snap(Plans.Find("wall").At(new Vector3(9, 0, 95.8f), 0));
            Assert.AreEqual(2 * one.plan.half.x, (next.pos - one.plan.pos).magnitude, 0.01f); Assert.IsNull(v.Refuses(next));
        }

        [Test] public void AFenceClosesAroundAnyYard()
        {
            foreach (int corners in new[] { 5, 6, 7 })
            {
                var v = New(); Finish(v, 0); int before = v.sites.Count; float r = 1.7f / Mathf.Sin(Mathf.PI / corners); var middle = new Vector3(10, 0, 30);
                Vector3 On(float i) => middle + Quaternion.Euler(0, i * 360f / corners, 0) * Vector3.forward * r;
                // the way a player does it: piece after piece, turned in steps of 15 degrees, always aiming at the end of the last one
                for (int i = 0; i < 12; i++)
                {
                    var last = v.sites.Count > before ? v.sites[v.sites.Count - 1].plan : null; float yaw = Mathf.Round((i * 360f / corners + 180f / corners) / 15) * 15; var along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                    var p = v.Snap(Plans.Find("fence").At(last == null ? On(0) + along * 1.5f : last.pos + Quaternion.Euler(0, last.yaw, 0) * Vector3.right * 1.5f + along * 1.5f, yaw));
                    Assert.IsNull(v.Refuses(p)); Assert.IsTrue(v.Found("fence", p.pos, p.yaw, -1, p.cut)); if (p.cut > 0) break;
                }
                var ends = new List<Vector3>(); for (int i = before; i < v.sites.Count; i++) foreach (int e in new[] { -1, 1 }) { var q = v.sites[i].plan; ends.Add(q.pos + Quaternion.Euler(0, q.yaw, 0) * Vector3.right * (q.half.x - 0.1f) * e); }
                foreach (var e in ends) Assert.AreEqual(2, ends.FindAll(o => (o - e).magnitude < 0.03f).Count, corners + " corners, an end stays open at " + e);
                Assert.Greater(v.sites[v.sites.Count - 1].plan.cut, 0); string text = JsonUtility.ToJson(v.Save()); var w = New(); w.Load(JsonUtility.FromJson<SaveData>(text)); Assert.AreEqual(text, JsonUtility.ToJson(w.Save()));
            }
        }

        [Test] public void ABridgeIsAsLongAsTheWaterIsWide()
        {
            var v = New(); Finish(v, 0);
            for (float z = -20; z <= 110; z += 5)
                foreach (bool river in new[] { true, false })
                {
                    if (!river && z > 55) continue;   // there the brook leaves the ground that can be built on
                    var p = v.Snap(Plans.Find("footbridge").At(new Vector3((river ? Land.RiverX(z) : Land.BrookX(z)) + 1.5f, 0, z), 45)); if ((p.pos - Land.Middle).magnitude > Land.BuildRadius) continue;
                    Assert.IsNull(v.Refuses(p), (river ? "river" : "brook") + " at " + z + ", " + p.cut + " cm"); Assert.That(p.cut, river ? Is.InRange(1000, 1900) : Is.InRange(500, 1000));
                    // the same wherever one aims, also at the very middle
                    foreach (float aside in new[] { 0, 0.05f, -0.3f }) { var o = v.Snap(Plans.Find("footbridge").At(new Vector3((river ? Land.RiverX(z) : Land.BrookX(z)) + aside, 0, z), 0)); Assert.IsNull(v.Refuses(o), "middle " + z + " " + aside + ", " + o.cut + " cm"); Assert.Less(Mathf.Abs(o.cut - p.cut), 250); }
                    for (int phase = 0; phase < p.phases.Length; phase++) Assert.IsTrue(p.slots.Exists(s => s.phase == phase));
                }
            Assert.AreEqual("The water is too wide here", v.Refuses(v.Snap(Plans.Find("footbridge").At(Land.Pond, 0))) ?? "");
        }

        [Test] public void NothingIsOfferedThatLacksItsMaterial()
        {
            foreach (var p in Plans.Catalog) foreach (var s in p.slots) Assert.LessOrEqual(Plans.From(s.item), p.epoch, p.id + " needs " + s.item);
        }

        [Test] public void OnlyHomesWithPeopleStay()
        {
            var v = New(); var hut = Place(v, "hut", 10, 12); Sample.Raise(v, hut, 5); int shells = v.Shells;
            Assert.Greater(shells, 0); Assert.IsTrue(v.Raze(hut)); Assert.AreEqual(0, v.Shells); Assert.AreEqual(0, v.Placed);   // no shells for building and tearing down
            var home = Place(v, "hut", 10, 12); Sample.Raise(v, home); Assert.IsFalse(v.Raze(home));
        }

        [Test] public void PartsFollowBuildingOrderAndCostWhatIsCarried()
        {
            var v = New(); var hut = Place(v, "hut", 10, 12); int cover = hut.plan.slots.FindIndex(s => s.phase == 1);
            Assert.IsFalse(v.Place(hut, cover)); Assert.IsFalse(v.Place(hut, 0, 0), "empty hands"); v.Gather(Item.Log, v.B.partCost - 1); Assert.IsFalse(v.Place(hut, 0, 0), "not enough for a part"); v.Gather(Item.Log, 1);
            Assert.AreEqual(hut.Needs(Item.Log) * v.B.partCost, v.Needs(Item.Log)); Assert.AreEqual(0, v.B.villagerCarry % v.B.partCost, "nobody carries half a part");
            Assert.IsTrue(v.Place(hut, 0, 0)); Assert.AreEqual(0, v.Carried); Assert.IsFalse(v.Place(hut, 0)); Assert.AreEqual(1, v.Placed);
        }

        [Test] public void BothFormulasGrowInEvenSteps()
        {
            var b = LoadBalance();
            for (int i = 1; i < 20; i++)
            {
                Assert.AreEqual(b.xpStep, b.XpForLevel(i + 1) - b.XpForLevel(i)); Assert.AreEqual(b.milestoneStep, b.MilestoneReward(i + 1) - b.MilestoneReward(i));
            }
            var v = New(); int paid = 0; v.Milestone += (n, reward) => { Assert.AreEqual(b.milestones[paid], n); Assert.AreEqual(b.MilestoneReward(paid++), reward); };
            Finish(v, 0); Finish(v, 1); Assert.AreEqual(Array.FindAll(b.milestones, m => m <= v.Placed).Length, paid);
        }

        // ---------- villagers ----------
        [Test] public void HousesBringVillagersWhoTakeTasks()
        {
            var v = New(); Assert.IsFalse(v.Assign(0, 1));
            Finish(v, 0); Assert.AreEqual(3, v.Population); Assert.IsTrue(v.Assign(0, 3)); Assert.IsFalse(v.Assign(1, 1)); Assert.IsFalse(v.Assign(1, -1));
            Assert.AreEqual(3, v.folk.FindAll(p => p.job == 0).Count); v.Assign(v.folk[2], -1); Assert.AreEqual(-1, v.folk[2].job); Assert.AreEqual(2, v.jobs[0]);
            var names = new HashSet<string>(); foreach (var p in v.folk) names.Add(p.Name); Assert.AreEqual(3, names.Count);
        }

        static bool Want(Village v, int n, Wish wish, int thing, int need = 1) => v.Do(new Op { what = Deed.Wish, who = -1, a = n, b = (int)wish, c = thing, x = need });

        [Test] public void EveryWishCanBeGrantedAndIsRemembered()
        {
            var v = New(); Finish(v, 0); int granted = 0; v.Granted += (p, who) => { granted++; Assert.AreEqual(0, who); }; var one = v.folk[0]; float mood = one.mood; int shells = v.Shells;
            Assert.IsTrue(Want(v, 0, Wish.Bring, (int)Item.Reed, 2)); Assert.IsFalse(Want(v, 0, Wish.Fire, 0), "one wish at a time");
            v.Gather(Item.Reed, 1); Assert.IsTrue(v.Do(new Op { what = Deed.Give, a = 0 })); Assert.AreEqual(1, one.have); Assert.AreEqual(Wish.Bring, one.wish);
            v.Gather(Item.Reed, 1); v.Do(new Op { what = Deed.Give, a = 0 }); Assert.AreEqual(Wish.None, one.wish); Assert.AreEqual(1, one.Bond(0)); Assert.Greater(one.mood, mood); Assert.AreEqual(shells + v.B.wishShells, v.Shells);
            Want(v, 1, Wish.Work, 0); v.Assign(0, 1); Assert.AreEqual(0, v.folk[1].job, "the one who wishes for it gets the task");
            Want(v, 1, Wish.Rest, 0); v.Assign(0, -1); Want(v, 2, Wish.Build, Plans.Catalog.FindIndex(p => p.id == "bench"));
            var bench = Place(v, "bench", 20, 20); v.Gather(Item.Log, v.B.partCost); v.Place(bench, 0, 0); Assert.AreEqual(4, granted); Assert.AreEqual(1, v.folk[2].Bond(0));
        }

        [Test] public void WishesComeByThemselvesFitTheVillageAndFade()
        {
            var v = New(); var luck = new System.Random(5); Assert.AreEqual(0, v.Population); Finish(v, 0); Finish(v, 1); var kinds = new HashSet<Wish>();
            for (int i = 0; i < 400; i++)
            {
                var p = v.folk[i % v.folk.Count]; var op = Folk.Think(v, p, luck, i % 3 == 0 ? 1 : 0); if (op == null) { foreach (var o in v.folk) if (o.wish != Wish.None) v.Do(new Op { what = Deed.Fade, who = -1, a = o.n }); continue; }
                Assert.IsTrue(v.Do(op.Value)); kinds.Add(p.wish); Assert.IsNotEmpty(Talk.Of(p));
                if (p.wish == Wish.Build) Assert.LessOrEqual(Plans.Catalog[p.thing].epoch, v.Epoch, "nothing that cannot be built yet");
                Assert.LessOrEqual(v.folk.FindAll(o => o.wish != Wish.None).Count, v.B.wishMost);
                if (i % 5 == 0) v.Assign(p, p.job < 0 ? 0 : -1);
            }
            Assert.AreEqual(6, kinds.Count, string.Join(" ", kinds)); foreach (var p in v.folk) Assert.That(p.mood, Is.InRange(0f, 1f));
        }

        // ---------- several players ----------
        [Test] public void GuestsSeeTheSameVillage()
        {
            var host = New(); var guest = New(); var sent = new List<Op>(); host.Applied += sent.Add; guest.Ask = _ => { };
            Assert.IsTrue(host.Do(new Op { what = Deed.Join, who = -1, text = "friend" })); Assert.AreEqual(2, host.heroes.Count);
            Finish(host, 0); Finish(host, 1); host.Do(new Op { what = Deed.Gather, who = 1, a = 0, b = 2 }); Want(host, 1, Wish.Bring, 0, 1); host.Do(new Op { what = Deed.Give, who = 1, a = 1 }); host.Assign(2, 3); host.stations[0].Put(); host.Buy(1);
            Assert.IsFalse(guest.Do(sent[0]), "a guest asks first");
            var stream = new System.IO.MemoryStream(); var w = new System.IO.BinaryWriter(stream); foreach (var op in sent) op.Write(w); stream.Position = 0; var r = new System.IO.BinaryReader(stream);
            for (int i = 0; i < sent.Count; i++) Assert.IsTrue(guest.Apply(Op.Read(r)), sent[i].what + " " + i);
            foreach (var p in host.folk) p.left = 0; foreach (var p in guest.folk) p.left = 0;   // only the host counts these
            Assert.AreEqual(JsonUtility.ToJson(host.Save()), JsonUtility.ToJson(guest.Save())); Assert.AreEqual(1, guest.folk[1].Bond(1)); Assert.AreEqual(1, guest.heroes[1].Carried);
        }

        // ---------- bread ----------
        /// <summary>A village with a finished field and oven, the wheat is ripe.</summary>
        static (Village v, Site field, Site oven) Farmland()
        {
            var v = New(); for (int e = 0; e < 3; e++) Finish(v, e);
            v.Farm(v.B.fieldSeconds); return (v, v.sites.Find(s => s.plan.id == "field"), v.sites.Find(s => s.plan.id == "oven"));
        }

        [Test] public void WheatRipensIsReapedAndGrowsAgain()
        {
            var (v, field, oven) = Farmland(); var b = v.B; Assert.IsTrue(v.Farms); Assert.AreEqual(b.fieldGrain, v.Ripe(field)); Assert.AreEqual(0, v.Ripe(oven)); Assert.AreSame(field, v.Nearest(v.Ripe, field.plan.pos));
            Assert.IsTrue(v.Reap(field, 99, 0)); int mine = Mathf.Min(b.fieldGrain, b.baseCarry); Assert.AreEqual(mine, v.carry[(int)Item.Grain], "a player reaps what they can carry"); Assert.AreEqual(b.fieldGrain - mine, v.Ripe(field));
            Assert.IsTrue(v.Reap(field, 99)); Assert.AreEqual(0, v.Ripe(field)); Assert.AreEqual(0, field.grown); Assert.IsFalse(v.Reap(field, 1)); Assert.IsFalse(v.Reap(oven, 1));
            v.Farm(b.fieldSeconds / 2); Assert.AreEqual(0, v.Ripe(field)); v.Farm(b.fieldSeconds / 2); Assert.AreEqual(b.fieldGrain, v.Ripe(field));
            Assert.IsTrue(v.Stoke(oven, 99, 0)); Assert.AreEqual(0, v.Carried); Assert.AreEqual(mine, oven.grain); Assert.IsFalse(v.Stoke(oven, 1, 0), "empty hands");
            Assert.IsTrue(v.Stoke(oven, 99)); Assert.AreEqual(0, v.OvenRoom(oven)); Assert.IsFalse(v.Stoke(oven, 1), "the oven is full"); Assert.IsFalse(v.Stoke(field, 1));
        }

        [Test] public void BreadIsBakedAndEatenAndMillsAndSmokedFishMakeMoreOfIt()
        {
            var (v, _, oven) = Farmland(); var b = v.B; v.Stoke(oven, b.loafGrain * 2); foreach (var p in v.folk) p.full = 9999; var one = v.folk[1]; one.full = 0; float mood = one.mood;
            v.Farm(b.bakeSeconds / 2); Assert.AreEqual(0, v.Bread); v.Farm(b.bakeSeconds / 2); Assert.AreEqual(0, v.Bread, "eaten at once"); Assert.AreEqual(b.mealSeconds, one.full); Assert.Greater(one.mood, mood); Assert.AreEqual(b.loafGrain, oven.grain);
            for (int e = 3; e < Plans.EpochNames.Length; e++) Finish(v, e); int loaves = 1 + 2 * (b.millBread - 1); Assert.AreEqual(1, v.Count("mill")); Assert.AreEqual(1, v.Count("postmill")); Assert.AreEqual(1, v.Count("smokehouse")); foreach (var p in v.folk) if (p != one) p.full = 9999;
            v.Farm(b.bakeSeconds); Assert.AreEqual(loaves, v.Bread); Assert.AreEqual(0, oven.grain); v.Farm(b.bakeSeconds * 9); Assert.AreEqual(loaves, v.Bread, "no bread without grain");
            v.Farm(b.mealSeconds); Assert.AreEqual(loaves - 1, v.Bread, "one was hungry again"); Assert.AreEqual(b.mealSeconds * b.smokedMeal, one.full);
        }

        [Test] public void BreadIsSavedAndGuestsBakeAlong()
        {
            var (v, field, oven) = Farmland(); v.Reap(field, 3); v.Stoke(oven, 5); v.Farm(v.B.bakeSeconds); v.Farm(1);
            string text = JsonUtility.ToJson(v.Save()); var guest = New(); guest.Load(JsonUtility.FromJson<SaveData>(text)); Assert.AreEqual(text, JsonUtility.ToJson(guest.Save())); Assert.AreEqual(v.B.fieldGrain - 3, guest.Ripe(guest.Find(field.id)));
            guest.Ask = _ => { }; v.Applied += op => Assert.IsTrue(guest.Apply(op), op.what.ToString()); int grain = guest.Find(oven.id).grain;
            guest.Farm(v.B.bakeSeconds); Assert.AreEqual(grain, guest.Find(oven.id).grain, "only the host bakes"); v.Farm(v.B.bakeSeconds); Assert.Less(guest.Find(oven.id).grain, grain);
            v.Reap(field, 99); v.Farm(v.B.fieldSeconds); Assert.IsTrue(v.Reap(field, 2)); Assert.AreEqual(v.Ripe(field), guest.Ripe(guest.Find(field.id)), "ripe on the host is ripe for all"); Assert.AreEqual(v.Bread, guest.Bread);
            var old = v.Save(); foreach (var s in old.sites) { s.grown = 0; s.grain = -5; } var w = New(); w.Load(old); Assert.IsTrue(w.sites.TrueForAll(s => s.grain == 0));
        }

        // ---------- loft rooms ----------
        [Test] public void AHouseGetsTwoLoftRoomsForShellsAndGoods()
        {
            foreach (var kind in Plans.Catalog.FindAll(p => Plans.Find(p.id + "+1") != null))
            {
                var v = New(); for (int e = 0; e < Plans.EpochNames.Length; e++) Finish(v, e);
                var home = v.sites.Find(s => s.plan.id == kind.id); int before = v.Population, houses = v.Count(kind.id), sum = v.B.loftShells[0] + v.B.loftShells[1];
                for (int stage = 1; stage <= 2; stage++)
                {
                    int shells = v.Shells; Assert.GreaterOrEqual(shells, sum); Assert.IsTrue(v.Extend(home), kind.id); var loft = v.sites[v.sites.Count - 1]; Assert.AreEqual(shells - v.B.loftShells[stage - 1], v.Shells); Assert.AreEqual(home.plan.pos, loft.plan.pos);
                    Assert.IsFalse(v.Extend(home), "one after the other"); Assert.IsFalse(v.CanRaze(loft)); Assert.AreEqual(before + stage - 1, v.Population);
                    foreach (var part in loft.plan.slots) { var at = part.Center; Assert.IsTrue(Mathf.Abs(at.x) < home.plan.half.x && Mathf.Abs(at.z) < home.plan.half.y, "inside the footprint: " + part.model); }
                    Assert.IsFalse(v.Place(loft, 0, 0), "costs goods"); Sample.Raise(v, loft); Assert.AreEqual(before + stage, v.Population);
                }
                Assert.IsFalse(v.Extend(home), "two are enough"); Assert.AreEqual(houses, v.Count(kind.id)); Assert.IsFalse(v.CanRaze(home));
                string text = JsonUtility.ToJson(v.Save()); var w = New(); w.Load(JsonUtility.FromJson<SaveData>(text)); Assert.AreEqual(text, JsonUtility.ToJson(w.Save())); Assert.IsNull(w.NextLoft(w.Find(home.id)));
            }
        }

        [Test] public void ALoftRoomNeedsAFinishedHouseAndShells()
        {
            var v = New(); var hut = Place(v, "hut", 10, 12); Sample.Raise(v, hut, 5); Assert.IsFalse(v.Extend(hut)); Sample.Raise(v, hut); Assert.IsFalse(v.Extend(hut), "not in the first epoch");
            Finish(v, 0); while (v.Shells >= v.B.loftShells[0] && v.Buy(0)) { } if (v.Shells < v.B.loftShells[0]) Assert.IsFalse(v.Extend(hut), "too few shells");
            Assert.IsFalse(v.Found("hut+1", new Vector3(30, 0, 30), 0), "not without a house"); Assert.IsFalse(v.Found("hut+2", hut.plan.pos, hut.plan.yaw), "not the second before the first");
            Finish(v, 1); var house = v.sites.Find(s => s.plan.id == "house4"); var door = house.plan.Door(); Assert.IsTrue(v.Extend(house)); Sample.Raise(v, v.sites[v.sites.Count - 1]); var middle = house.plan.pos;
            var way = v.paths.Find(door + Vector3.up * 0, middle); Assert.Less((way[way.Count - 1] - middle).magnitude, 1.5f, "still in by the door");
        }

        // ---------- goods on the ground ----------
        [Test] public void LoadOnTheGroundCanBePickedUpAgain()
        {
            var v = New(); v.LayDown(Vector3.one); Assert.IsEmpty(v.heaps, "nothing in the hands");
            v.Gather(Item.Log, 3); v.Gather(Item.Clay, 1); v.LayDown(new Vector3(5, 0, 7)); Assert.AreEqual(0, v.Carried); Assert.AreEqual(4, v.heaps[0].Count);
            v.Gather(Item.Log, 2); v.LayDown(new Vector3(5 + v.B.heapNear * 0.9f, 0, 7)); Assert.AreEqual(1, v.heaps.Count, "joins the heap close by"); Assert.AreEqual(6, v.heaps[0].Count);
            v.Gather(Item.Reed, 1); v.LayDown(new Vector3(5 + v.B.heapNear * 1.1f, 0, 7)); Assert.AreEqual(2, v.heaps.Count);

            var first = v.heaps[0]; int room = v.Capacity; Assert.Less(room, 6); v.Lift(first);
            Assert.AreEqual(room, v.carry[(int)Item.Log], "as much as the hands can hold"); Assert.AreEqual(6 - room, first.Count); Assert.IsFalse(v.Do(new Op { what = Deed.Lift, who = 0, a = first.id }), "full hands");
            v.DropAll(); Assert.AreEqual(2, v.heaps.Count, "what is lost lies nowhere"); v.Lift(first); Assert.AreEqual(1, v.heaps.Count); Assert.AreEqual(1, v.carry[(int)Item.Clay]);
            Assert.IsFalse(v.Do(new Op { what = Deed.Lift, who = 0, a = first.id }), "it is gone"); Assert.IsFalse(v.Do(new Op { what = Deed.Drop, who = 0, b = 1, x = float.NaN })); Assert.AreEqual(6 - room, v.Carried);
        }

        [Test] public void FullGroundLeavesTheLoadInTheHands()
        {
            var v = New(); for (int i = 0; i <= v.B.maxHeaps; i++) { v.Gather(Item.Log, 1); v.LayDown(new Vector3(i * 2 - 100, 0, 0)); }
            Assert.AreEqual(v.B.maxHeaps, v.heaps.Count); Assert.AreEqual(1, v.Carried); Assert.AreEqual(v.B.maxHeaps, new HashSet<int>(v.heaps.ConvertAll(h => h.id)).Count);
        }

        // ---------- saves ----------
        [Test] public void SaveRoundTrip()
        {
            var v = New(); Finish(v, 0); v.Assign(2, 3); v.Gather(Item.Reed, 2); v.stations[1].Put(); Want(v, 1, Wish.Walk, 2); v.LayDown(new Vector3(3, 0, 4)); v.Gather(Item.Reed, 2);
            string text = JsonUtility.ToJson(v.Save()); var w = New(); w.Load(JsonUtility.FromJson<SaveData>(text)); Assert.AreEqual(text, JsonUtility.ToJson(w.Save()));
            Assert.AreEqual(v.Placed, w.Placed); Assert.AreEqual(1, w.Epoch); Assert.AreEqual(3, w.jobs[2]); Assert.AreEqual(2, w.carry[(int)Item.Reed]); Assert.AreEqual(1, w.stations[1].data.working.Count);
            Assert.AreEqual(2, w.heaps[0].goods[(int)Item.Reed]); Assert.AreEqual(4, w.heaps[0].z);
            var old = v.Save(); old.heaps = null; w = New(); w.Load(old); Assert.IsEmpty(w.heaps, "saves from before had none");
            Finish(w, 1); Assert.AreEqual(2, w.Epoch);
        }

        [Test] public void SavesOfTheFixedVillageGoOn()
        {
            foreach (int count in new[] { 9, 14 })   // as the versions with four and with six epochs wrote it
            {
                var first = Plans.First(); var d = new SaveData { version = 1, buildings = new string[count], strength = 3, xp = 5, shells = 700, jobs = new int[count == 9 ? 4 : 5], carry = new int[count == 9 ? 7 : 9], upgrades = new int[New().upgrades.Length], cold = 0.2f, player = new Vector3(4, 0, 5) };
                d.stations = new StationData[count == 9 ? 3 : 4]; for (int i = 0; i < d.stations.Length; i++) d.stations[i] = new StationData(); d.jobs[3] = 5; d.carry[(int)Item.Reed] = 2;
                for (int i = 0; i < count; i++) d.buildings[i] = new string(i < 9 ? '1' : '0', first[i].slots.Count);
                var w = New(); w.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d)));
                Assert.AreEqual(776, w.Placed); Assert.AreEqual(4, w.Epoch); Assert.AreEqual(700, w.Shells); Assert.AreEqual(3, w.Strength); Assert.AreEqual(5, w.jobs[3]); Assert.AreEqual(2, w.carry[(int)Item.Reed]); Assert.AreEqual(9, w.sites.Count); Assert.Greater(w.Population, 15);
                w.Milestone += (n, reward) => Assert.Greater(n, 776, "no reward twice");
                Sample.Raise(w, Place(w, "well", 40, 40)); Assert.AreEqual(2, w.Count("well"));
            }
        }

        [Test] public void SavesFromBeforeTheNewEpochsKeepTheirPlace()
        {
            foreach (var (before, now) in new[] { (3, 3), (5, 10), (6, 11), (7, 12) })
            {
                var d = New().Save(); d.version = 2; d.epoch = before; d.stations = d.stations[..4]; var w = New(); w.Load(d); Assert.AreEqual(now, w.Epoch);
                var again = New(); again.Load(w.Save()); Assert.AreEqual(now, again.Epoch, "only once");
            }
        }

        [Test] public void OreBecomesMetalAndMetalToolsAreFaster()
        {
            var v = New(); float bare = v.GatherSpeed; var smelter = v.StationFor(Item.Ore); Assert.AreEqual(Item.Metal, smelter.product);
            v.Gather(Item.Ore, 1); Assert.IsTrue(smelter.Put(0)); smelter.Tick(v.B.processSeconds * 1.1f); Assert.IsTrue(smelter.Take(0)); Assert.AreEqual(1, v.carry[(int)Item.Metal]);
            for (int e = 0; e < 6; e++) Finish(v, e); Assert.AreEqual(1, v.MetalPace);
            Finish(v, 6); Assert.AreEqual(1 + v.B.metalPace, v.MetalPace, 1e-4f); Finish(v, 7); Assert.AreEqual(1 + 2 * v.B.metalPace, v.MetalPace, 1e-4f); Assert.AreEqual(bare * v.MetalPace, v.GatherSpeed, 1e-4f);
            var w = New(); w.Load(v.Save()); Assert.AreEqual(v.MetalPace, w.MetalPace);
        }

        [Test] public void TheLandingStageLeadsFromTheShoreIntoTheLake()
        {
            var v = New(); for (int e = 0; e < 5; e++) Finish(v, e); var jetty = Plans.Find("jetty"); int fits = 0;
            for (float x = -40; x <= 40; x += 2)
            {
                var p = v.Snap(jetty.At(new Vector3(x, 0, Land.ShoreZ + 3), 77)); if (v.Refuses(p) != null) continue;
                fits++; var turn = Quaternion.Euler(0, p.yaw, 0); Vector3 foot = p.pos + turn * Vector3.back * p.half.y, end = p.pos + turn * Vector3.forward * p.half.y;
                Assert.Greater(Land.FromWater(foot.x, foot.z), 0.4f); Assert.Less(end.z, Land.Shore(end.x) - 6);
            }
            Assert.Greater(fits, 25); Assert.IsNotNull(v.Refuses(jetty.At(new Vector3(20, 0, 20), 0)), "on the meadow"); Assert.IsNotNull(v.Refuses(jetty.At(new Vector3(20, 0, -60), 0)), "out in the lake");
            var s = Place(v, "jetty", v.Snap(jetty.At(new Vector3(34, 0, -32), 0)).pos.x, v.Snap(jetty.At(new Vector3(34, 0, -32), 0)).pos.z, v.Snap(jetty.At(new Vector3(34, 0, -32), 0)).yaw); Sample.Raise(v, s);
            Vector3 On(float z) => s.plan.pos + Quaternion.Euler(0, s.plan.yaw, 0) * new Vector3(0, 0, z);
            Assert.AreEqual(s.plan.deck, v.Deck(On(5).x, On(5).z), 1e-3f, "no ramp at the end"); Assert.Less(v.Deck(On(-5).x, On(-5).z), 0.2f, "a step from the shore");
            Assert.AreEqual(On(4.5f), v.paths.Find(new Vector3(30, 0, -22), On(4.5f))[^1]);
        }

        [Test] public void BrokenSaveIsRejectedUntouched()
        {
            var v = New(); var full = New(); Finish(full, 0); var d = full.Save(); d.sites[1].done = "1";
            Assert.Throws<FormatException>(() => v.Load(d)); Assert.AreEqual(0, v.Placed); Assert.AreEqual(0, v.sites.Count);
        }

        [Test] public void ClayGoesWhereItIsNeeded()
        {
            var v = New(); Assert.AreEqual(Item.Daub, v.StationFor(Item.Clay).product);
            for (int e = 0; e < Plans.Find("timber").epoch; e++) Finish(v, e);
            var timber = Place(v, "timber", 14, 47, -90);
            while (timber.Phase < 3) Sample.Raise(v, timber, 1);
            Assert.AreEqual(Item.Daub, v.StationFor(Item.Clay).product);
            while (timber.Phase < 4) Sample.Raise(v, timber, 1);
            Assert.AreEqual(Item.Tile, v.StationFor(Item.Clay).product); Assert.IsNull(v.StationFor(Item.Stone));
        }

        // ---------- ways ----------
        [Test] public void WaysAvoidHousesFireAndSeats()
        {
            var v = New(); for (int e = 0; e < 3; e++) Finish(v, e);
            var all = new List<Plan>(Plans.FirePlace); foreach (var s in v.sites) if (s.plan.deck <= 0 && s.plan.id != "field") all.Add(s.plan);
            var luck = new System.Random(3); var ends = new List<Vector3>(); while (ends.Count < 14) { var p = new Vector3(luck.Next(-40, 40), 0, luck.Next(-20, 50)); if (v.paths.Open(p)) ends.Add(p); }
            int inside = 0, steps = 0;
            foreach (var a in ends)
                foreach (var b in ends)
                {
                    var prev = a; var path = v.paths.Find(a, b); Assert.AreEqual(b, path[path.Count - 1]);
                    foreach (var q in path) { for (float t = 0; t <= 1; t += 0.05f) { steps++; foreach (var o in all) if (o.Covers(Vector3.Lerp(prev, q, t))) { inside++; break; } } prev = q; }
                }
            Assert.Less(inside, steps * 0.01f);   // the grid has cells of a metre, so a corner may be cut
        }

        [Test] public void NobodyWalksWithTheHeadInTheThatch()
        {
            var v = New(); for (int e = 0; e < 3; e++) Finish(v, e);
            foreach (var s in v.sites.FindAll(s => s.plan.villagers > 0))
            {
                Vector3 Beside(float x, float away) => s.plan.pos + Quaternion.Euler(0, s.plan.yaw, 0) * new Vector3(x, 0, s.plan.half.y + away);
                for (float x = -s.plan.half.x; x <= s.plan.half.x; x += 0.5f) Assert.IsFalse(v.paths.Open(Beside(x, 0.25f)), s.plan.id);
            }
            var luck = new System.Random(5); var ends = new List<Vector3>(); while (ends.Count < 14) { var p = new Vector3(luck.Next(-40, 40), 0, luck.Next(-20, 50)); if (v.paths.Open(p)) ends.Add(p); }
            var roofs = v.sites.FindAll(s => s.plan.villagers > 0).ConvertAll(s => { var p = s.plan.At(s.plan.pos, s.plan.yaw); p.half += Vector2.one * 0.25f; return p; }); int under = 0, steps = 0;
            foreach (var a in ends) foreach (var b in ends) { var prev = a; foreach (var q in v.paths.Find(a, b)) { for (float t = 0; t <= 1; t += 0.05f) { steps++; if (roofs.Exists(r => r.Covers(Vector3.Lerp(prev, q, t)))) under++; } prev = q; } }
            Assert.Less(under, steps * 0.01f);
        }

        [Test] public void InAndOutOfAHouseByTheDoor()
        {
            foreach (string kind in new[] { "hut", "house4", "house9" })
                foreach (float yaw in new[] { 0f, 20, 45, 90, 200 })
                {
                    var v = New(); v.Lay(Plans.Find(kind).At(new Vector3(-20.3f, 0, 20.6f), yaw)); Sample.Raise(v, v.sites[0]); var p = v.sites[0].plan; var prev = p.pos; bool inside = true;
                    foreach (var q in v.paths.Find(prev, p.pos + (p.pos - p.Door()) * 2))
                        for (float t = 0; t <= 1; t += 0.02f)
                        {
                            var at = Vector3.Lerp(prev, q, t); if (t == 1) prev = q;
                            if (!inside || p.Covers(at)) continue;
                            inside = false; Assert.Less((at - p.Door(0)).magnitude, 1.6f, kind + " " + yaw);
                        }
                    Assert.IsFalse(inside, kind + " " + yaw);
                }
        }

        [Test] public void WaysLeadAroundWorkplacesOnceTheyAreThere()
        {
            var v = New(); var pit = Land.ClayPit; Assert.IsTrue(v.paths.Open(pit)); Finish(v, 0); Assert.AreEqual(1, v.Epoch);
            foreach (var w in Plans.Workplaces) Assert.AreEqual(w.epoch > 1, v.paths.Open(w.pos), w.pos.ToString());
            var prev = pit + Vector3.left * 6; foreach (var q in v.paths.Find(prev, pit + Vector3.right * 6)) { for (float t = 0; t < 1; t += 0.05f) Assert.Greater((Vector3.Lerp(prev, q, t) - pit).magnitude, 1.9f); prev = q; }
        }

        [Test] public void EverybodyTakesTheLaidWayAndIsFasterOnIt()
        {
            var v = New(); Finish(v, 0); Assert.AreEqual(0.25f, 1 - 1 / (1 + v.B.roadPace), 0.02f, "a way costs three quarters in Paths, as much as the time on it");
            Vector3 a = new Vector3(-30, 0, 30), b = new Vector3(18, 0, 30); float Bend(List<Vector3> way) { float most = 0; foreach (var p in way) most = Mathf.Max(most, Mathf.Abs(p.z - 30)); return most; }
            Assert.Less(Bend(v.paths.Find(a, b)), 1); Site last = null; float x = -24;
            for (int i = 0; i < 12; i++, x += 3) { var p = v.Snap(Plans.Find("path").At(new Vector3(x + 0.3f, 0, 33.2f), 0)); if (last != null) p = v.Snap(Plans.Find("path").At(last.plan.pos + Vector3.right * 3.4f, 0)); Assert.IsNull(v.Refuses(p)); last = Place(v, "path", p.pos.x, p.pos.z, p.yaw); Sample.Raise(v, last); }
            Assert.AreEqual(33, last.plan.pos.x - v.sites[v.sites.Count - 12].plan.pos.x, 0.01f, "piece to piece without a gap"); Assert.IsNotNull(v.Refuses(Plans.Find("path").At(last.plan.pos, 0)));
            var way = v.paths.Find(a, b); Assert.Greater(Bend(way), 2, "the way is worth it"); Assert.Less(way.Count, 14, "straight, not from cell to cell"); foreach (var p in way) Assert.IsTrue(v.paths.Open(p));
            Assert.AreEqual(1 + v.B.roadPace, v.RoadPace(last.plan.pos)); Assert.AreEqual(1, v.RoadPace(last.plan.pos + Vector3.forward * 4)); Assert.Less(Bend(v.paths.Find(new Vector3(-10, 0, 28), new Vector3(-6, 0, 28))), 3.1f);
            var cross = Place(v, "planks", 0, 33.2f, 90); Assert.IsNotNull(cross, "ways may cross"); Assert.IsNull(Place(v, "hut", 0, 33.2f), "but nothing is built on them");
        }

        [Test] public void WaysCrossTheRiverOnTheBridge()
        {
            var v = New(); for (int e = 0; e < 5; e++) Finish(v, e);
            var bridge = v.sites.Find(s => s.plan.id == "bridge").plan; var path = v.paths.Find(new Vector3(20, 0, 44), new Vector3(90, 0, 44)); path.Insert(0, new Vector3(20, 0, 44)); float wet = 0;
            for (int i = 1; i < path.Count; i++) for (float t = 0; t < 1; t += 0.02f) { var p = Vector3.Lerp(path[i - 1], path[i], t); if (Land.FromRiver(p.x, p.z) < 0 && !bridge.Covers(p)) wet += (path[i] - path[i - 1]).magnitude * 0.02f; }
            Assert.Less(wet, 1.5f);
        }

        // ---------- the land ----------
        [Test] public void TheGroundIsLevelWhereItIsBuiltOnAndDryWhereOneStarts()
        {
            var v = New(); for (int e = 0; e < Plans.EpochNames.Length; e++) Finish(v, e);
            foreach (var s in v.sites) if (s.plan.deck <= 0 && s.plan.id != "mill") for (int i = 0; i < 4; i++) { var c = s.plan.Corner(i); Assert.AreEqual(0, Land.Height(c.x, c.z), 0.02f, s.plan.id); }
            foreach (var p in Land.Stations) Assert.AreEqual(0, Land.Height(p.x, p.z), 1e-3f);
            for (float z = -30; z < 120; z += 5) { Assert.Less(Land.Height(Land.RiverX(z), z), Land.Water - 0.4f); if (z < Land.Pond.z) Assert.Less(Land.Height(Land.BrookX(z), z), Land.Water); }
        }

        [Test] public void WorldStandsGrowsAndMakesRoom()
        {
            var v = New(); var world = new GameObject().AddComponent<World>();
            try
            {
                world.Build(v); Assert.Greater(world.trees.Count, 400); int wet = 0; float worst = 0;
                foreach (var t in world.trees) { var p = t.transform.position; if (Land.FromWater(p.x, p.z) < 0) wet++; worst = Mathf.Max(worst, Mathf.Abs(world.Seen(p.x, p.z) - p.y)); }
                Assert.AreEqual(0, wet, "trees in the water"); Assert.Less(worst, 0.35f, "trees in the air");
                for (int e = 0; e < Plans.EpochNames.Length; e++) Finish(v, e); world.Settle(v.sites);
                foreach (var s in v.sites)
                    if (s.plan.deck <= 0) foreach (var t in world.trees) if (t.gameObject.activeSelf) Assert.IsFalse(s.plan.Covers(t.transform.position), "tree in " + s.plan.id);
                foreach (var s in v.sites) if (s.plan.deck <= 0 && s.plan.id != "mill") Assert.AreEqual(0, world.Seen(s.plan.pos.x, s.plan.pos.z), 0.03f, s.plan.id);
                foreach (string name in new[] { "_FlowMap", "_StreamMap" })
                {
                    var map = ((Texture2D)world.transform.Find("See").GetComponent<Renderer>().sharedMaterial.GetTexture(name)).GetPixels(); float most = 0; int moving = 0;
                    foreach (var c in map) { Assert.IsFalse(float.IsNaN(c.r) || float.IsNaN(c.g) || float.IsInfinity(c.r) || float.IsInfinity(c.g), name); float speed = new Vector2(c.r, c.g).magnitude; if (c.b <= 0) Assert.AreEqual(0, speed, 1e-4f, "current on land"); else if (speed > 0.05f) moving++; most = Mathf.Max(most, speed); }
                    Assert.Greater(moving, 5000, name); Assert.Less(most, 1.6f, name);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(world.gameObject); }
        }

        [Test] public void TheRiverRunsAroundItsStones()
        {
            var at = new Vector2(Land.RiverX(20), 20); var stone = new Flow.Thing { at = at, radius = 0.6f, hold = 1 };
            var free = Flow.Stream(new List<Flow.Thing>()); var led = Flow.Stream(new List<Flow.Thing> { stone });
            Color See(Color[] map, Vector2 p) { var q = (p - Flow.StreamCorner) / Flow.StreamTexel; return map[(int)q.y * Flow.StreamWidth + (int)q.x]; }
            Vector2 Way(Color c) => new Vector2(c.r, c.g);
            Assert.Less(Way(See(led, at)).magnitude, 0.01f, "through the stone");
            var before = at + new Vector2(0, 0.8f); var beside = at + new Vector2(0.8f, 0);
            Assert.Less(Way(See(led, before)).magnitude, 0.7f * Way(See(free, before)).magnitude, "against the stone"); Assert.Greater(Way(See(led, beside)).magnitude, 1.1f * Way(See(free, beside)).magnitude, "beside the stone");
            Assert.AreEqual(See(free, at + Vector2.up * 6), See(led, at + Vector2.up * 6)); Assert.Greater(See(led, before).a, 0.5f);

            // drawing only the part around the stone gives the same picture
            var area = Flow.Reach(stone); var part = new Color[area.width * area.height];
            for (int k = 0; k < area.height; k++) Array.Copy(free, (area.y + k) * Flow.StreamWidth + area.x, part, k * area.width, area.width);
            Flow.Stand(part, area, stone);
            for (int k = 0; k < area.height; k++) for (int i = 0; i < area.width; i++) Assert.AreEqual(led[(area.y + k) * Flow.StreamWidth + area.x + i], part[k * area.width + i]);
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
                    Fx.Burst(kind, Vector3.zero, Fx.Limits[(int)kind], Color.white, Color.white, 0, Vector3.zero, 0, 1, 1, 1, 1, false);
                    Assert.AreEqual(Fx.Limits[(int)kind], fx.Count(kind), kind.ToString());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(fx.gameObject); }
        }

        [Test] public void MasksKeepTheirAreaInTheDistance()
        {
            foreach (string name in new[] { "broad", "needle", "tuft", "clump", "wheat", "blade" })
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
            Finish(v, 0); Finish(v, 1);
            int before = v.Shells, price = v.Price(1), cap = v.Capacity;
            Assert.IsTrue(v.Buy(1));
            Assert.AreEqual(before - price, v.Shells);
            Assert.Greater(v.Capacity, cap);
            Assert.Greater(v.Price(1), price);
        }

        [Test] public void EveryGoodHasItsNumbersAndPictures()
        {
            var v = New();
            foreach (Item item in Enum.GetValues(typeof(Item))) { Assert.Greater(v.B.values[(int)item], 0); Assert.IsNotEmpty(Names.Of(item)); Assert.IsNotNull(Resources.Load<GameObject>("Models/" + Names.Model(item)), item.ToString()); }
            foreach (var p in Plans.Catalog) if (p.group != null) Assert.IsNotNull(Resources.Load<Texture2D>("Previews/" + p.id), "picture for the build window: " + p.id);
            Assert.AreEqual(v.stations.Length, World.StationPos.Length); Assert.AreEqual(Plans.EpochNames.Length, Plans.EpochYears.Length); Assert.AreEqual(Plans.EpochNames.Length, Plans.EpochFacts.Length);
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

        [Test] public void EveryBeastIsShyButCanBeApproached()
        {
            foreach (var b in LoadBalance().beasts)
            {
                foreach (var part in new[] { "", "_head", "_leg", "_tail" })   // the editor reads every mesh, a build only those that say so
                {
                    string meta = "Assets/Resources/Models/" + b.id + part + ".obj.meta";
                    if (System.IO.File.Exists(meta)) StringAssert.Contains("isReadable: 1", System.IO.File.ReadAllText(meta), b.id + part);
                }
                Assert.Less(b.words, Talk.Animal.Length, b.id); Assert.Greater(b.run, b.walk, b.id); if (b.flee == 0) continue;   // the village dog
                Assert.Greater(b.alert, b.flee, b.id);
                Assert.Less(b.flee * 0.45f, 7, b.id + ": somebody creeping gets close enough to see it well");
            }
        }

        [Test] public void FriendsBuildTheSameVillageOverTheNetwork()
        {
            const int port = 27419; var home = New(); home.heroes[0].id = "host";
            Party Host() { var p = new Party(new DirectLink(port), "host", "Adrian") { Pack = () => JsonUtility.ToJson(home.Save()) }; p.Enter(home); return p; }
            using var host = Host(); var guests = new List<(Party party, Village v)>();
            void Pump(Func<bool> until) { for (int i = 0; i < 600 && !until(); i++) { host.Pump(); foreach (var g in guests) g.party.Pump(); System.Threading.Thread.Sleep(5); } Assert.IsTrue(until()); }
            void Join(string id)
            {
                var v = New(); var p = new Party(new DirectLink("127.0.0.1", port), id, id); guests.Add((p, v));
                p.Welcomed = (seat, save) => { v.Load(JsonUtility.FromJson<SaveData>(save)); v.me = seat; p.Enter(v); };
                Pump(() => p.Inside);
            }
            home.Found("hut", new Vector3(20, 0, 20), 0); Join("mia"); Join("mia"); Join("tom");
            Assert.AreEqual(4, home.heroes.Count); Assert.AreEqual(3, host.others.Count);
            string why = null; var fifth = new Party(new DirectLink("127.0.0.1", port), "zoe", "zoe") { Lost = w => why = w }; Pump(() => { fifth.Pump(); return why != null; }); Assert.AreEqual("The village is full", why);

            var (_, mia) = guests[0]; mia.Found("hut", new Vector3(-20, 0, 20), 30, mia.me); Pump(() => home.sites.Count == 2);
            var item = home.sites[1].plan.slots[0].item; mia.Gather(item, 3); Pump(() => mia.Carried == 3);
            mia.Place(mia.sites[1], 0, mia.me); mia.Assign(0, 1); mia.Do(new Op { what = Deed.Buy, who = 0, a = 99 }); mia.Do(new Op { what = Deed.Ready, who = -1 });
            Pump(() => home.Placed == 1); home.Do(new Op { what = Deed.Drop, who = 0 }); Pump(() => guests.TrueForAll(g => g.v.Placed == 1));
            int left = mia.Carried; Assert.Greater(left, 0); mia.LayDown(new Vector3(8, 0, 8)); Pump(() => guests.TrueForAll(g => g.v.heaps.Count == 1)); var tom = guests[guests.Count - 1].v; tom.Lift(tom.heaps[0]); Pump(() => home.heaps.Count == 0 && mia.heaps.Count == 0 && tom.Carried == left);
            foreach (var (_, v) in guests) Assert.AreEqual(JsonUtility.ToJson(home.Save()), JsonUtility.ToJson(v.Save()));

            int waved = -1, stroked = -1; guests[1].v.Waved += who => waved = who; home.Stroked += (n, who) => stroked = n;   // everybody sees it, also the other guests
            mia.Do(new Op { what = Deed.Wave, who = mia.me }); mia.Do(new Op { what = Deed.Stroke, who = mia.me, a = 5 }); Pump(() => waved == mia.me && stroked == 5);
            float flew = 0; int caught = -1; guests[1].v.Thrown += (who, to) => flew = to.x; guests[1].v.Tagged += (who, hero, what) => { if (who < 0) caught = hero; };
            home.Tagged += (who, hero, what) => { if (who >= 0) home.Do(new Op { what = Deed.Tag, who = -1, a = who }); };   // the host answers whoever joins the game
            mia.Do(new Op { what = Deed.Throw, who = mia.me, x = 7 }); mia.Do(new Op { what = Deed.Tag, who = -1, a = mia.me }); Pump(() => flew == 7 && caught == mia.me);

            var me = new Someone { hero = 0, at = new Vector3(1, 2, 3), speed = new Vector3(2, 0, 0), count = 4, look = 3 }; float heard = 0; host.Tell = w => w.Write(0.7f); foreach (var g in guests) g.party.Hear = r => heard = r.ReadSingle();
            guests[2].party.Share(new Someone { at = new Vector3(9, 0, 9) }); Pump(() => host.others.Exists(o => o.at.x == 9)); host.Share(me); Pump(() => heard == 0.7f && guests[0].party.others.Count == 3);
            Assert.AreEqual(new Vector3(1, 2, 3), guests[0].party.others[0].at); Assert.AreEqual(3, guests[0].party.others[0].look);
            me.look = 6; Pump(() => { host.Share(me); return guests[0].party.others[0].look == 6; });   // also when they change it later Assert.AreEqual(9, guests[0].party.others.Find(o => o.name == "tom").at.x);

            guests[2].party.Dispose(); guests.RemoveAt(2); Pump(() => host.others.Count == 2);
            string end = null; guests[0].party.Lost = w => end = w; host.Dispose(); for (int i = 0; i < 400 && end == null; i++) { guests[0].party.Pump(); System.Threading.Thread.Sleep(5); } Assert.AreEqual("The village was closed", end);
            foreach (var g in guests) g.party.Dispose();
        }
    }
}
