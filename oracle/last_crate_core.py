"""One detent per action. Footprints are ordered offsets from the bottom anchor."""
from collections import defaultdict, deque
from dataclasses import dataclass
import json
import re


def vec(v):
    a = tuple(v[k] for k in "xyz")
    if any(type(n) is not int or not 0 <= n <= 2 for n in a):
        raise ValueError("invalid vector")
    return a


def add(a, b):
    return tuple(i+j for i, j in zip(a, b))


@dataclass(frozen=True)
class PieceSpec:
    id: str
    kind: str
    origin: tuple
    axis: str
    low: int
    high: int
    cells: tuple


@dataclass(frozen=True)
class LevelSpec:
    id: str
    pieces: tuple
    order: tuple
    intentional_dead_ends: bool = False


def load(raw, level_id):
    levels = json.loads(raw)["levels"]
    entry, = [l for l in levels if l["id"] == level_id]
    pieces = []
    occupied = set()
    for p in entry["pieces"]:
        s = PieceSpec(p["id"], p["kind"], vec(p["origin"]), p["axis"],
                      p["min"], p["max"], tuple(map(vec, p["cells"])))
        if not re.fullmatch('[A-Za-z0-9_]+', s.id) or (0, 0, 0) not in s.cells:
            raise ValueError("invalid anchor or id")
        if s.kind == "Rail":
            if s.axis not in ("X", "Z"):
                raise ValueError("axis")
            i = 0 if s.axis == "X" else 2
            if not (type(s.low) is type(s.high) is int and
                    0 <= s.low <= s.origin[i] <= s.high <= 2 and
                    all(s.high+c[i] <= 2 for c in s.cells)):
                raise ValueError("rail")
        elif s.kind not in ("Frame", "Exhibit") or s.axis:
            raise ValueError("kind")
        for c in s.cells:
            q = add(c, s.origin)
            if max(q) > 2 or q in occupied:
                raise ValueError("occupancy")
            occupied.add(q)
        pieces.append(s)
    order = tuple(entry["order"])
    if (len(set(s.id for s in pieces)) != len(pieces) or not order or
            len(set(order)) != len(order) or
            not set(order) <= {s.id for s in pieces if s.kind != "Frame"}):
        raise ValueError("ids or order")
    return LevelSpec(level_id, tuple(sorted(pieces, key=lambda s: s.id)), order,
                     entry.get("intentionalDeadEnds", False))


@dataclass(frozen=True, order=True)
class MoveAction:
    piece_id: str
    action: str
    delta: int = 0


@dataclass(frozen=True)
class MoveResult:
    accepted: bool
    furthest_reachable_cell: tuple = None
    first_blocked_cell: tuple = None
    blocking_piece_id: str = None
    swept_cells: tuple = ()
    reason: str = ""


class SweptPathChecker:
    @staticmethod
    def check(state, move):
        pid = move.piece_id
        a = state.positions.get(pid)
        if a is None or state.solved:
            return MoveResult(False, a, reason="inactive")
        p = state.specs[pid]
        if move.action == "Lift" and type(move.delta) is int and move.delta == 0:
            if state.level.order[state.delivered] != pid:
                return MoveResult(False, a, reason="order")
            step, count = (0, 1, 0), 3-a[1]
        elif (move.action == "Slide" and p.kind == "Rail" and
              type(move.delta) is int and move.delta in (-1, 1)):
            i = 0 if p.axis == "X" else 2
            if not p.low <= a[i]+move.delta <= p.high:
                return MoveResult(False, a, reason="bounds")
            step, count = ((move.delta, 0, 0) if i == 0 else (0, 0, move.delta)), 1
        else:
            return MoveResult(False, a, reason="action")
        return SweptPathChecker.trace(state, pid, step, count)

    @staticmethod
    def trace(state, pid, step, count):
        """Geometry only. Include the requested tail beyond first contact."""
        occupancy = state.occupancy
        a = last = state.positions[pid]
        path, hit, blocker = [], None, None
        for _ in range(count):
            a = add(a, step)
            for offset in state.specs[pid].cells:
                cell = add(a, offset)
                path.append(cell)
                other = occupancy.get(cell)
                if hit is None and other is not None and other != pid:
                    hit, blocker = cell, other
            if hit is None:
                last = a
        return MoveResult(hit is None, last, hit, blocker, tuple(path),
                          "blocked" if hit else "")


class GridState:
    def __init__(self, level):
        self.level = level
        self.specs = {s.id: s for s in level.pieces}
        self.reset()

    def reset(self):
        self.positions = {s.id: s.origin for s in self.level.pieces}
        self.delivered, self.history = 0, []

    @property
    def occupancy(self):
        return {add(a, c): pid for pid, a in self.positions.items()
                for c in self.specs[pid].cells}

    @property
    def solved(self):
        return self.delivered == len(self.level.order)

    @property
    def key(self):
        return str(self.delivered)+'|'+','.join(
            ''.join(map(str, self.positions[p.id])) if p.id in self.positions else '-'
            for p in self.level.pieces)

    def clone(self):
        other = GridState(self.level)
        other.positions, other.delivered = self.positions.copy(), self.delivered
        other.history = [(a.copy(), n) for a, n in self.history]
        return other

    def apply(self, move):
        r = SweptPathChecker.check(self, move)
        if r.accepted:
            self.history.append((self.positions.copy(), self.delivered))
            if move.action == "Lift":
                del self.positions[move.piece_id]
                self.delivered += 1
            else:
                self.positions[move.piece_id] = r.furthest_reachable_cell
        return r

    def try_slide(self, pid, delta):
        return self.apply(MoveAction(pid, "Slide", delta))

    def try_lift(self, pid):
        return self.apply(MoveAction(pid, "Lift"))

    def undo(self):
        if not self.history:
            return False
        self.positions, self.delivered = self.history.pop()
        return True

    def candidates(self):
        for p in self.level.pieces:
            if p.id in self.positions:
                yield MoveAction(p.id, "Lift")
                if p.kind == "Rail":
                    for d in (-1, 1):
                        yield MoveAction(p.id, "Slide", d)


@dataclass(frozen=True)
class SearchResult:
    solution: tuple
    visited: int
    dead_ends: tuple
    unexpected: tuple

    @property
    def hint(self):
        return self.solution[0] if self.solution else None


class BfsSolver:
    @staticmethod
    def solve(start):
        paths = {start.key: ()}
        queue = deque([start])
        incoming = defaultdict(list)
        goals = []
        while queue:
            s = queue.popleft()
            k = s.key
            if s.solved:
                goals.append(k)
                continue
            for m in s.candidates():
                child = s.clone()
                if child.apply(m).accepted:
                    target = child.key
                    incoming[target].append(k)
                    if target not in paths:
                        paths[target] = paths[k]+(m,)
                        queue.append(child)
        live = set(goals)
        queue.extend(goals)
        while queue:
            for parent in incoming[queue.popleft()]:
                if parent not in live:
                    live.add(parent)
                    queue.append(parent)
        dead = tuple(sorted(paths.keys()-live))
        return SearchResult(paths[goals[0]] if goals else None, len(paths), dead,
                            () if start.level.intentional_dead_ends else dead)


class ReplayChecker:
    @staticmethod
    def replay(raw, level_id, moves, require_win=True):
        # Validate input schema, then independently simulate absolute voxel sets.
        load(raw, level_id)
        l, = [v for v in json.loads(raw)["levels"] if v["id"] == level_id]
        pieces = {p["id"]: p for p in l["pieces"]}
        anchors = {i: vec(p["origin"]) for i, p in pieces.items()}
        blocks = {i: {tuple(c[k]+p["origin"][k] for k in "xyz") for c in p["cells"]}
                  for i, p in pieces.items()}
        n = 0
        for m in moves:
            i = m.piece_id
            if i not in blocks or n == len(l["order"]) or type(m.delta) is not int:
                return None
            p = pieces[i]
            others = set().union(*(b for j, b in blocks.items() if j != i))
            if m.action == "Lift" and m.delta == 0 and i == l["order"][n]:
                if any(x == u and z == w and y < v
                       for x, y, z in blocks[i] for u, v, w in others):
                    return None
                del blocks[i], anchors[i]
                n += 1
            elif m.action == "Slide" and p["kind"] == "Rail" and m.delta in (-1, 1):
                axis = "XYZ".index(p["axis"])
                def shifted(c):
                    return tuple(v + (m.delta if j == axis else 0) for j, v in enumerate(c))
                anchors[i] = shifted(anchors[i])
                blocks[i] = set(map(shifted, blocks[i]))
                if not p["min"] <= anchors[i][axis] <= p["max"] or blocks[i] & others:
                    return None
            else:
                return None
        if require_win and n != len(l["order"]):
            return None
        return str(n)+'|'+','.join(''.join(map(str, anchors[i])) if i in anchors else '-'
                                  for i in sorted(pieces))


class EndpointOnlyBuggyChecker:
    @staticmethod
    def can_lift(state, pid):
        x, _, z = state.positions[pid]
        return all(add((x, 3, z), c) not in state.occupancy for c in state.specs[pid].cells)
