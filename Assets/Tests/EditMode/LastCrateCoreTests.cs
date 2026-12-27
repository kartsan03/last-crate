using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LastCrate.Tests
{
    public sealed class LastCrateCoreTests
    {
        string raw;
        const string Hook = "L01_hidden_beam", Swap = "L02_order_swap",
                     Tracks = "L03_coupled_tracks", Grand = "L04_grand_carriage";

        [SetUp]
        public void ReadFixture() => raw = File.ReadAllText(Path.Combine(Application.dataPath, "Levels/puzzles.json"));
        PuzzlePack Parse(string text) => JsonUtility.FromJson<PuzzlePack>(text);
        GridState State(string id) => new GridState(LevelLoader.Load(raw, id, Parse));

        [TestCase(Hook, 3, "Top+ Bird")]
        [TestCase(Swap, 7, "Top Valve- Bird")]
        [TestCase(Tracks, 6, "Blue- Amber+ Amber+ Blue+ Wing")]
        [TestCase(Grand, 34, "Blue+ Amber+ Amber+ Gate+ Blue+ Wing Amber- Bell")]
        public void OptimalAndReversible(string id, int count, string expected)
        {
            var s = State(id);
            var initial = s.Key;
            var result = BfsSolver.Solve(s);
            Assert.AreEqual(count, result.Visited);
            Assert.IsEmpty(result.DeadEnds);
            Assert.AreEqual(expected, string.Join(" ", result.Solution));
            var keys = new Stack<string>();
            foreach (var m in result.Solution)
            {
                keys.Push(s.Key);
                Assert.AreEqual(m, BfsSolver.Solve(s).Hint.Value);
                Assert.IsTrue(s.Apply(m).Accepted);
            }
            Assert.IsTrue(s.Solved);
            Assert.AreEqual(s.Key, ReplayChecker.Replay(raw, id, Parse, result.Solution));
            Assert.IsNull(ReplayChecker.Replay(raw, id, Parse, result.Solution.Take(result.Solution.Count-1)));
            var copy = s.Clone();
            while (keys.Count > 0)
            {
                Assert.IsTrue(copy.Undo());
                Assert.AreEqual(keys.Pop(), copy.Key);
            }
            Assert.IsFalse(copy.Undo());
            Assert.IsTrue(s.Solved);
            for (int i = 0; i < 2; i++)
            {
                s.Reset();
                Assert.AreEqual(initial, s.Key);
                Assert.IsFalse(s.Undo());
            }
        }

        [TestCase(Hook, 3, 2)]
        [TestCase(Swap, 7, 3)]
        [TestCase(Tracks, 6, 5)]
        [TestCase(Grand, 34, 8)]
        public void AllTransitions(string id, int count, int depth)
        {
            var initial = State(id);
            var queue = new Queue<(GridState state, MoveAction[] path)>();
            queue.Enqueue((initial, Array.Empty<MoveAction>()));
            var seen = new HashSet<string> { initial.Key };
            int best = int.MaxValue;
            while (queue.Count != 0)
            {
                var (s, path) = queue.Dequeue();
                if (s.Solved) best = Math.Min(best, path.Length);
                var solution = BfsSolver.Solve(s).Solution;
                Assert.NotNull(solution);
                Assert.NotNull(ReplayChecker.Replay(raw, id, Parse, path.Concat(solution)));
                foreach (var p in s.Level.Pieces)
                foreach (int d in new[] { 0, -1, 1 })
                {
                    var m = new MoveAction(p.Id, d == 0 ? ActionType.Lift : ActionType.Slide, d);
                    var next = path.Concat(new[] { m }).ToArray();
                    var key = ReplayChecker.Replay(raw, id, Parse, next, false);
                    var child = s.Clone();
                    Assert.AreEqual(key != null, child.Apply(m).Accepted);
                    Assert.AreEqual(key ?? s.Key, child.Key);
                    if (key == null) continue;
                    if (seen.Add(key)) queue.Enqueue((child.Clone(), next));
                    Assert.IsTrue(child.Undo());
                    Assert.AreEqual(s.Key, child.Key);
                }
            }
            Assert.AreEqual(count, seen.Count);
            Assert.AreEqual(depth, best);
        }

        [Test]
        public void EndpointOnlyRegression()
        {
            var s = State(Hook);
            Assert.IsNull(s.Occupant(new Vec3Int(1,3,1)));
            var r = s.TryLift("Bird");
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(new Vec3Int(1,1,1), r.FurthestReachableCell);
            Assert.AreEqual(new Vec3Int(1,2,1), r.FirstBlockedCell);
            Assert.AreEqual("Top", r.BlockingPieceId);
            CollectionAssert.AreEqual(new[] { new Vec3Int(1,1,1), new Vec3Int(1,2,1),
                new Vec3Int(1,3,1) }, r.SweptCells);
            Assert.IsFalse(s.Undo());
            Assert.IsNull(ReplayChecker.Replay(raw, Hook, Parse,
                new[] { new MoveAction("Bird", ActionType.Lift) }));
        }

        [Test]
        public void IntermediateAndOffAnchor()
        {
            var s = State(Tracks);
            var p = s.Level.Pieces.Single(v => v.Id == "Amber");
            var trace = SweptPathChecker.Trace(s, p, new Vec3Int(1,0,0), 2);
            Assert.AreEqual("Blue", trace.BlockingPieceId);
            Assert.AreEqual(new Vec3Int(1,2,1), trace.FirstBlockedCell);
            Assert.AreEqual(2, trace.SweptCells.Count);
            Assert.IsTrue(s.TrySlide("Blue", -1).Accepted);
            Assert.IsTrue(s.TrySlide("Amber", 1).Accepted);
            Assert.IsTrue(s.TrySlide("Amber", 1).Accepted);
            var r = s.TryLift("Wing");
            Assert.AreEqual(9, r.SweptCells.Count);
            Assert.AreEqual(new Vec3Int(1,2,0), r.FirstBlockedCell);
            Assert.AreEqual(new Vec3Int(0,1,0), r.FurthestReachableCell);
        }

        [Test]
        public void LongRailSelfOverlapAndLeadingEdge()
        {
            var pack = Parse(raw);
            var pieces = pack.levels[0].pieces;
            var top = pieces.Single(p => p.id == "Top");
            top.origin.x = top.min = 0;
            top.max = 1;
            top.cells = new[] { default(Vec3Int), new Vec3Int(1,0,0) };
            var s = new GridState(LevelLoader.Load(pack, Hook));
            Assert.IsTrue(s.TrySlide("Top", 1).Accepted);
            Assert.AreEqual(s.Key, ReplayChecker.Replay(JsonUtility.ToJson(pack), Hook, Parse,
                new[] { new MoveAction("Top", ActionType.Slide, 1) }, false));
            Assert.IsTrue(s.Undo());
            pieces.Single(p => p.id == "Frame").origin = new Vec3Int(2,0,1);
            s = new GridState(LevelLoader.Load(pack, Hook));
            var r = s.TrySlide("Top", 1);
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual("Frame", r.BlockingPieceId);
            Assert.AreEqual(new Vec3Int(2,2,1), r.FirstBlockedCell);
            Assert.AreEqual(new Vec3Int(0,2,1), r.FurthestReachableCell);
            Assert.AreEqual(1, BfsSolver.Solve(s).Unexpected.Count);
        }

        [Test]
        public void InvalidCommands()
        {
            var s = State(Swap);
            foreach (var d in new[] { -2,-1,0,2,int.MaxValue })
                Assert.IsFalse(s.TrySlide("Top", d).Accepted);
            Assert.AreEqual("order", s.TryLift("Bird").Reason);
            Assert.IsFalse(s.TryLift("missing").Accepted);
            Assert.IsFalse(s.TrySlide("Frame", 1).Accepted);
            Assert.IsFalse(s.Undo());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DeadComponent(bool intentional)
        {
            var pack = Parse(raw);
            var l = pack.levels[0];
            l.pieces.Single(p => p.id == "Top").max = 1;
            l.intentionalDeadEnds = intentional;
            var s = new GridState(LevelLoader.Load(pack, Hook));
            var r = BfsSolver.Solve(s);
            Assert.IsNull(r.Solution);
            CollectionAssert.AreEqual(new[] { s.Key }, r.DeadEnds);
            Assert.AreEqual(intentional, r.Unexpected.Count == 0);
        }

        [Test]
        public void InvalidFixtures()
        {
            foreach (Action<PieceData> corrupt in new Action<PieceData>[] {
                p => p.id = "Bird", p => p.axis = "Y", p => p.max = 3,
                p => p.cells = Array.Empty<Vec3Int>(), p => p.origin = new Vec3Int(1,0,1) })
            {
                var pack = Parse(raw);
                corrupt(pack.levels[0].pieces.Single(p => p.id == "Top"));
                Assert.Throws<ArgumentException>(() => LevelLoader.Load(pack, Hook));
            }
        }

        [Test]
        public void UniqueCoupledRoute()
        {
            int CountWins(GridState s, int remaining)
            {
                if (s.Solved) return 1;
                if (remaining == 0) return 0;
                int total = 0;
                foreach (var p in s.Level.Pieces)
                foreach (int d in new[] { 0, -1, 1 })
                {
                    var child = s.Clone();
                    var m = new MoveAction(p.Id, d == 0 ? ActionType.Lift : ActionType.Slide, d);
                    if (child.Apply(m).Accepted) total += CountWins(child, remaining-1);
                }
                return total;
            }
            Assert.AreEqual(1, CountWins(State(Tracks), 5));
        }

        [Test]
        public void WarmGrandSolve()
        {
            var s = State(Grand);
            BfsSolver.Solve(s);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) BfsSolver.Solve(s);
            watch.Stop();
            double ms = watch.Elapsed.TotalMilliseconds/20;
            TestContext.WriteLine($"Warm mean {ms:F3} ms");
            Assert.Less(ms, 50);
        }
    }
}
