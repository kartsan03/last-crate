using System;
using System.Collections.Generic;
using System.Linq;

namespace LastCrate
{
    [Serializable] public sealed class PuzzlePack { public LevelData[] levels; }
    [Serializable] public sealed class LevelData
    {
        public string id;
        public string[] order;
        public PieceData[] pieces;
        public bool intentionalDeadEnds;
    }
    [Serializable] public sealed class PieceData
    {
        public string id, kind, axis;
        public Vec3Int origin;
        public Vec3Int[] cells;
        public int min, max;
    }

    public static class LevelLoader
    {
        public static LevelSpec Load(string raw, string id, Func<string, PuzzlePack> parse) =>
            Load(parse(raw), id);

        public static LevelSpec Load(PuzzlePack pack, string id)
        {
            var l = pack.levels.Single(v => v.id == id);
            var pieces = new List<PieceSpec>();
            var taken = new HashSet<Vec3Int>();
            var ids = new HashSet<string>();
            foreach (var d in l.pieces)
            {
                if (string.IsNullOrEmpty(d.id) || !ids.Add(d.id) ||
                    d.id.Any(c => !"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_".Contains(c)) ||
                    !d.origin.Inside || d.cells == null || !d.cells.Contains(default(Vec3Int)))
                    throw new ArgumentException("Invalid id or anchor");
                PieceKind kind;
                var axis = RailAxis.None;
                switch (d.kind)
                {
                    case "Frame": kind = PieceKind.Frame; break;
                    case "Exhibit": kind = PieceKind.Exhibit; break;
                    case "Rail":
                        kind = PieceKind.Rail;
                        axis = d.axis == "X" ? RailAxis.X : d.axis == "Z" ? RailAxis.Z :
                            throw new ArgumentException("Invalid axis");
                        int start = axis == RailAxis.X ? d.origin.x : d.origin.z;
                        if (d.min < 0 || d.min > start || start > d.max || d.max > 2)
                            throw new ArgumentException("Invalid bounds");
                        break;
                    default: throw new ArgumentException("Invalid kind");
                }
                if (kind != PieceKind.Rail && !string.IsNullOrEmpty(d.axis))
                    throw new ArgumentException("Unexpected axis");
                foreach (var c in d.cells)
                    if (!c.Inside || !(c+d.origin).Inside || !taken.Add(c+d.origin) ||
                        (axis == RailAxis.X && c.x+d.max > 2) ||
                        (axis == RailAxis.Z && c.z+d.max > 2))
                        throw new ArgumentException("Invalid footprint or overlap");
                pieces.Add(new PieceSpec(d, kind, axis));
            }
            if (l.order == null || l.order.Length == 0 || l.order.Distinct().Count() != l.order.Length ||
                l.order.Any(i => !pieces.Any(p => p.Id == i && p.Kind != PieceKind.Frame)))
                throw new ArgumentException("Invalid order");
            return new LevelSpec(l, pieces.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray());
        }
    }
}
