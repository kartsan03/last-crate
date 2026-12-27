using System.Collections.Generic;
using System.Linq;

namespace LastCrate
{
    public static class SweptPathChecker
    {
        public static MoveResult Check(GridState s, MoveAction m)
        {
            var a = s.Position(m.PieceId);
            if (!a.HasValue || s.Solved) return new MoveResult("inactive", a);
            var p = s.Level.Pieces.First(v => v.Id == m.PieceId);
            if (m.Type == ActionType.Lift && m.Delta == 0)
            {
                if (s.Level.Order[s.Delivered] != p.Id) return new MoveResult("order", a);
                return Trace(s, p, new Vec3Int(0,1,0), 3-a.Value.y);
            }
            if (m.Type != ActionType.Slide || p.Kind != PieceKind.Rail ||
                (m.Delta != -1 && m.Delta != 1)) return new MoveResult("action", a);
            bool x = p.Axis == RailAxis.X;
            int dest = (x ? a.Value.x : a.Value.z) + m.Delta;
            if (dest < p.Min || dest > p.Max) return new MoveResult("bounds", a);
            return Trace(s, p, x ? new Vec3Int(m.Delta,0,0) : new Vec3Int(0,0,m.Delta), 1);
        }

        // Geometry only. Keep the requested preview tail even after first contact.
        internal static MoveResult Trace(GridState s, PieceSpec p, Vec3Int step, int count)
        {
            var pos = s.Position(p.Id).Value;
            var last = pos;
            Vec3Int? hit = null;
            string blocker = null;
            var path = new List<Vec3Int>();
            for (int i = 0; i < count; i++)
            {
                pos += step;
                foreach (var offset in p.Cells)
                {
                    var c = pos+offset;
                    path.Add(c);
                    var other = s.Occupant(c);
                    if (hit == null && other != null && other != p.Id)
                    { hit = c; blocker = other; }
                }
                if (hit == null) last = pos;
            }
            return new MoveResult(hit == null ? "" : "blocked", last, hit, blocker, path);
        }
    }
}
