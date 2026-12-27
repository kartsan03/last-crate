using System;
using System.Collections.Generic;
using System.Linq;

namespace LastCrate
{
    public sealed class SearchResult
    {
        public readonly IReadOnlyList<MoveAction> Solution;
        public readonly int Visited;
        public readonly IReadOnlyList<string> DeadEnds, Unexpected;
        public MoveAction? Hint => Solution != null && Solution.Count > 0
            ? Solution[0] : (MoveAction?)null;

        internal SearchResult(MoveAction[] path, int visited, string[] dead, bool intentional)
        {
            Solution = path == null ? null : Array.AsReadOnly(path);
            Visited = visited;
            DeadEnds = Array.AsReadOnly(dead);
            Unexpected = intentional ? Array.AsReadOnly(Array.Empty<string>()) : DeadEnds;
        }
    }

    public static class BfsSolver
    {
        static IEnumerable<MoveAction> Candidates(GridState s)
        {
            foreach (var p in s.Level.Pieces)
            {
                if (!s.Position(p.Id).HasValue) continue;
                if (p.Id == s.Level.Order[s.Delivered])
                    yield return new MoveAction(p.Id, ActionType.Lift);
                if (p.Kind != PieceKind.Rail) continue;
                yield return new MoveAction(p.Id, ActionType.Slide, -1);
                yield return new MoveAction(p.Id, ActionType.Slide, 1);
            }
        }

        public static SearchResult Solve(GridState start)
        {
            var queue = new Queue<GridState>();
            var paths = new Dictionary<string, MoveAction[]> { [start.Key] = Array.Empty<MoveAction>() };
            var incoming = new Dictionary<string, List<string>>();
            var goals = new Queue<string>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var s = queue.Dequeue();
                string key = s.Key;
                if (s.Solved) { goals.Enqueue(key); continue; }
                foreach (var m in Candidates(s))
                {
                    var child = s.Clone(false);
                    if (!child.Apply(m).Accepted) continue;
                    string target = child.Key;
                    if (!incoming.TryGetValue(target, out var parents))
                        incoming.Add(target, parents = new List<string>());
                    parents.Add(key);
                    if (paths.ContainsKey(target)) continue;
                    paths.Add(target, paths[key].Concat(new[] { m }).ToArray());
                    queue.Enqueue(child);
                }
            }

            // Reverse reachability catches closed cycles as well as isolated failures.
            var solution = goals.Count == 0 ? null : paths[goals.Peek()];
            var live = new HashSet<string>(goals);
            while (goals.Count > 0)
                if (incoming.TryGetValue(goals.Dequeue(), out var predecessors))
                    foreach (var parent in predecessors)
                        if (live.Add(parent)) goals.Enqueue(parent);
            var dead = paths.Keys.Where(k => !live.Contains(k)).OrderBy(k => k, StringComparer.Ordinal);
            return new SearchResult(solution, paths.Count, dead.ToArray(), start.Level.IntentionalDeadEnds);
        }
    }
}
