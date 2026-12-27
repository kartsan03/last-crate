using System;
using System.Collections.Generic;
using System.Linq;

namespace LastCrate
{
    public static class ReplayChecker
    {
        // Null means illegal or (when requested) incomplete. No GridState or sweep calls.
        public static string Replay(string raw, string levelId, Func<string, PuzzlePack> parse,
                                    IEnumerable<MoveAction> moves, bool requireWin = true)
        {
            var level = LevelLoader.Load(raw, levelId, parse);
            var pieces = level.Pieces.ToDictionary(p => p.Id);
            var anchors = level.Pieces.ToDictionary(p => p.Id, p => p.Origin);
            var blocks = level.Pieces.ToDictionary(p => p.Id,
                p => p.Cells.Select(c => p.Origin+c).ToArray());
            int n = 0;
            foreach (var m in moves)
            {
                string id = m.PieceId;
                if (id == null || !blocks.ContainsKey(id) || n == level.Order.Count) return null;
                var others = blocks.Where(b => b.Key != id).SelectMany(b => b.Value).ToArray();
                var p = pieces[id];
                if (m.Type == ActionType.Lift && m.Delta == 0 && level.Order[n] == id)
                {
                    // Column inequality is equivalent to checking each ascending voxel.
                    foreach (var c in blocks[id])
                        if (others.Any(v => v.x == c.x && v.z == c.z && v.y > c.y))
                            return null;
                    blocks.Remove(id);
                    anchors.Remove(id);
                    n++;
                }
                else if (m.Type == ActionType.Slide && p.Kind == PieceKind.Rail &&
                         (m.Delta == -1 || m.Delta == 1))
                {
                    bool x = p.Axis == RailAxis.X;
                    var shift = x ? new Vec3Int(m.Delta,0,0) : new Vec3Int(0,0,m.Delta);
                    var next = anchors[id]+shift;
                    int detent = x ? next.x : next.z;
                    var moved = blocks[id].Select(c => c+shift).ToArray();
                    if (detent < p.Min || detent > p.Max || moved.Intersect(others).Any()) return null;
                    anchors[id] = next;
                    blocks[id] = moved;
                }
                else return null;
            }
            if (requireWin && n != level.Order.Count) return null;
            return n + "|" + string.Join(",", level.Pieces.Select(p =>
                anchors.TryGetValue(p.Id, out var a) ? $"{a.x}{a.y}{a.z}" : "-"));
        }
    }
}
