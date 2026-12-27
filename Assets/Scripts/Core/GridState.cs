using System.Collections.Generic;
using System.Linq;

namespace LastCrate
{
    public sealed class GridState
    {
        public LevelSpec Level { get; }
        public int Delivered { get; private set; }
        public bool Solved => Delivered == Level.Order.Count;
        readonly Dictionary<string, Vec3Int> anchors = new Dictionary<string, Vec3Int>();
        readonly string[,,] cells = new string[3,3,3];
        readonly Stack<(string id, Vec3Int origin)> history = new Stack<(string, Vec3Int)>();

        public GridState(LevelSpec level) : this(level, true) { }
        private GridState(LevelSpec level, bool initialize)
        { Level = level; if (initialize) Reset(); }
        public GridState Clone(bool includeHistory = true)
        {
            var copy = new GridState(Level, false) { Delivered = this.Delivered };
            foreach (var p in Level.Pieces) copy.Set(p, Position(p.Id));
            if (includeHistory)
                foreach (var item in history.Reverse()) copy.history.Push(item);
            return copy;
        }

        public Vec3Int? Position(string id) =>
            id != null && anchors.TryGetValue(id, out var a) ? a : (Vec3Int?)null;
        public string Occupant(Vec3Int c) => c.Inside ? cells[c.x,c.y,c.z] : null;
        public string Key => Delivered + "|" + string.Join(",", Level.Pieces.Select(p =>
            anchors.TryGetValue(p.Id, out var a) ? $"{a.x}{a.y}{a.z}" : "-"));

        void Set(PieceSpec p, Vec3Int? next)
        {
            if (anchors.TryGetValue(p.Id, out var old))
                foreach (var c in p.Cells)
                {
                    var v = old+c;
                    cells[v.x,v.y,v.z] = null;
                }
            if (!next.HasValue) { anchors.Remove(p.Id); return; }
            anchors[p.Id] = next.Value;
            foreach (var c in p.Cells)
            {
                var v = next.Value+c;
                cells[v.x,v.y,v.z] = p.Id;
            }
        }

        public void Reset()
        {
            history.Clear();
            Delivered = 0;
            anchors.Clear();
            System.Array.Clear(cells, 0, cells.Length);
            foreach (var p in Level.Pieces) Set(p, p.Origin);
        }

        public bool Undo()
        {
            if (history.Count == 0) return false;
            var item = history.Pop();
            if (!anchors.ContainsKey(item.id)) Delivered--;
            Set(Level.Pieces.First(p => p.Id == item.id), item.origin);
            return true;
        }

        public MoveResult TryLift(string id) => Apply(new MoveAction(id, ActionType.Lift));
        public MoveResult TrySlide(string id, int deltaStep) =>
            Apply(new MoveAction(id, ActionType.Slide, deltaStep));
        public MoveResult Apply(MoveAction m)
        {
            var r = SweptPathChecker.Check(this, m);
            if (!r.Accepted) return r;
            var p = Level.Pieces.First(v => v.Id == m.PieceId);
            history.Push((p.Id, anchors[p.Id]));
            if (m.Type == ActionType.Lift) { Set(p, null); Delivered++; }
            else Set(p, r.FurthestReachableCell);
            return r;
        }
    }
}
