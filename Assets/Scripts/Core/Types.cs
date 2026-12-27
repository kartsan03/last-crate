using System;
using System.Collections.Generic;

namespace LastCrate
{
    [Serializable]
    public struct Vec3Int : IEquatable<Vec3Int>
    {
        public int x, y, z;
        public Vec3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
        public bool Inside => (uint)x < 3 && (uint)y < 3 && (uint)z < 3;
        public static Vec3Int operator +(Vec3Int a, Vec3Int b) =>
            new Vec3Int(a.x+b.x, a.y+b.y, a.z+b.z);
        public bool Equals(Vec3Int v) => x == v.x && y == v.y && z == v.z;
        public override bool Equals(object obj) => obj is Vec3Int v && Equals(v);
        public override int GetHashCode() => (x*7+y)*7+z;
        public override string ToString() => $"({x},{y},{z})";
    }

    public enum RailAxis { None, X, Z }
    public enum PieceKind { Frame, Rail, Exhibit }
    public enum ActionType { Lift, Slide }

    public sealed class PieceSpec
    {
        public readonly string Id;
        public readonly PieceKind Kind;
        public readonly Vec3Int Origin;
        public readonly RailAxis Axis;
        public readonly int Min, Max;
        public readonly IReadOnlyList<Vec3Int> Cells;
        internal PieceSpec(PieceData d, PieceKind kind, RailAxis axis)
        {
            Id = d.id; Kind = kind; Origin = d.origin; Axis = axis;
            Min = d.min; Max = d.max;
            Cells = Array.AsReadOnly((Vec3Int[])d.cells.Clone());
        }
    }

    public sealed class LevelSpec
    {
        public readonly string Id;
        public readonly IReadOnlyList<PieceSpec> Pieces;
        public readonly IReadOnlyList<string> Order;
        public readonly bool IntentionalDeadEnds;
        internal LevelSpec(LevelData data, PieceSpec[] pieces)
        {
            Id = data.id;
            Pieces = Array.AsReadOnly(pieces);
            Order = Array.AsReadOnly((string[])data.order.Clone());
            IntentionalDeadEnds = data.intentionalDeadEnds;
        }
    }

    public readonly struct MoveAction
    {
        public readonly string PieceId;
        public readonly ActionType Type;
        public readonly int Delta;
        public MoveAction(string id, ActionType type, int delta = 0)
        { PieceId = id; Type = type; Delta = delta; }
        public override string ToString() => PieceId + (Type == ActionType.Lift ? "" : Delta > 0 ? "+" : "-");
    }

    public sealed class MoveResult
    {
        public readonly bool Accepted;
        public readonly Vec3Int? FurthestReachableCell, FirstBlockedCell;
        public readonly string BlockingPieceId, Reason;
        public readonly IReadOnlyList<Vec3Int> SweptCells;
        internal MoveResult(string reason, Vec3Int? last, Vec3Int? hit = null,
                            string blocker = null, List<Vec3Int> path = null)
        {
            Accepted = reason == ""; Reason = reason;
            FurthestReachableCell = last; FirstBlockedCell = hit; BlockingPieceId = blocker;
            SweptCells = (path ?? new List<Vec3Int>()).AsReadOnly();
        }
    }
}
