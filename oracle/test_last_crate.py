import json
from pathlib import Path
import unittest
from collections import deque
from oracle.last_crate_core import (GridState, SweptPathChecker, MoveAction, load,
                                    ReplayChecker, BfsSolver, EndpointOnlyBuggyChecker)

RAW = (Path(__file__).resolve().parents[1]/"levels/puzzles.json").read_text()
IDS = [l["id"] for l in json.loads(RAW)["levels"]]
EXPECTED = [
    ("Top+ Bird", 3),
    ("Top Valve- Bird", 7),
    ("Blue- Amber+ Amber+ Blue+ Wing", 6),
    ("Blue+ Amber+ Amber+ Gate+ Blue+ Wing Amber- Bell", 34),
    ("Bolt- Latch+ Latch Relic", 6),
    ("Pin- Skid+ Arch+ Skid+ Pin+ Idol", 9),
    ("Stop- Hood+ Beam+ Totem Beam- Cross- Crown", 25),
    ("Slip+ Pin- Lower+ Lower+ Upper+ Upper+ Pin+ Harp", 18),
    ("Twin- Bar- Lock- Lock- Bar+ Post+ Twin+ Twin+ Bust", 24),
    ("South- East- North+ West+ Orb West- North- East+ South+ Urn", 11),
    ("Bolt- Skid+ Arch+ Skid+ Bolt+ Key+ Key Arch- Bolt- Skid- Skid- Loom", 26),
    ("Cross- Gate+ Pin- Sled+ Seal+ Top+ Seal Sled- Top- Pin+ Gate- Spire Cross+ Plug+ Atlas", 85),
]


def state(i=0):
    return GridState(load(RAW, IDS[i]))


def token(m):
    return m.piece_id + {0: "", 1: "+", -1: "-"}[m.delta]


class Verification(unittest.TestCase):
    def test_shortest_and_history(self):
        self.assertEqual(len(IDS), 12)
        self.assertEqual(len(EXPECTED), len(IDS))
        self.assertEqual(RAW, (Path(__file__).resolve().parents[1]/"Assets/Levels/puzzles.json").read_text())
        for i, (solution, visited) in enumerate(EXPECTED):
            s = state(i)
            result = BfsSolver.solve(s)
            self.assertEqual(result.visited, visited)
            self.assertEqual(result.dead_ends, ())
            self.assertEqual(" ".join(map(token, result.solution)), solution)
            keys = []
            for m in result.solution:
                keys.append(s.key)
                self.assertEqual(BfsSolver.solve(s).hint, m)
                self.assertTrue(s.apply(m).accepted)
            self.assertTrue(s.solved)
            self.assertEqual(s.key, ReplayChecker.replay(RAW, IDS[i], result.solution))
            self.assertIsNone(ReplayChecker.replay(RAW, IDS[i], result.solution[:-1]))
            copy = s.clone()
            for k in reversed(keys):
                self.assertTrue(copy.undo())
                self.assertEqual(copy.key, k)
            self.assertFalse(copy.undo())
            self.assertTrue(s.solved)
            for _ in range(2):
                s.reset()
                self.assertEqual(s.key, keys[0])
                self.assertFalse(s.undo())

    def test_all_transitions_and_independent_distance(self):
        for i, (_, count) in enumerate(EXPECTED):
            s = state(i)
            # Discover states through replay only, including invalid action probes.
            queue = deque([(s, ())])
            known = {s.key}
            depths = []
            actions = [MoveAction(p.id, action, d) for p in s.level.pieces
                       for action, d in (("Lift", 0), ("Slide", -1), ("Slide", 1))]
            while queue:
                s, path = queue.popleft()
                if s.solved:
                    depths.append(len(path))
                r = BfsSolver.solve(s)
                self.assertIsNotNone(r.solution)
                self.assertIsNotNone(ReplayChecker.replay(RAW, IDS[i], path+r.solution))
                for m in actions:
                    child = s.clone()
                    new = path+(m,)
                    key = ReplayChecker.replay(RAW, IDS[i], new, False)
                    result = child.apply(m)
                    self.assertEqual(result.accepted, key is not None, new)
                    self.assertEqual(child.key, key or s.key)
                    if key and key not in known:
                        known.add(key)
                        queue.append((child.clone(), new))
                    if key:
                        self.assertTrue(child.undo())
                        self.assertEqual(child.key, s.key)
            self.assertEqual(len(known), count)
            self.assertEqual(min(depths), len(EXPECTED[i][0].split()))

    def test_endpoint_regression(self):
        s = state()
        self.assertTrue(EndpointOnlyBuggyChecker.can_lift(s, "Bird"))
        r = s.try_lift("Bird")
        self.assertFalse(r.accepted)
        self.assertEqual(r.furthest_reachable_cell, (1, 1, 1))
        self.assertEqual((r.first_blocked_cell, r.blocking_piece_id), ((1, 2, 1), "Top"))
        self.assertEqual(r.swept_cells, ((1, 1, 1), (1, 2, 1), (1, 3, 1)))
        self.assertFalse(s.undo())
        self.assertIsNone(ReplayChecker.replay(RAW, IDS[0], [MoveAction("Bird", "Lift")]))

    def test_sweep_intermediate_and_off_anchor(self):
        s = state(2)
        r = SweptPathChecker.trace(s, "Amber", (1, 0, 0), 2)
        self.assertEqual(r.swept_cells, ((1, 2, 1), (2, 2, 1)))
        self.assertEqual(r.blocking_piece_id, "Blue")
        self.assertTrue(s.try_slide("Blue", -1).accepted)
        self.assertTrue(s.try_slide("Amber", 1).accepted)
        self.assertTrue(s.try_slide("Amber", 1).accepted)
        r = s.try_lift("Wing")
        self.assertEqual(len(r.swept_cells), 9)
        self.assertEqual(r.first_blocked_cell, (1, 2, 0))
        self.assertEqual(r.furthest_reachable_cell, (0, 1, 0))

    def test_rejections(self):
        s = state(1)
        for d in (-2, -1, 0, 2, 999):
            self.assertFalse(s.try_slide("Top", d).accepted)
        self.assertEqual(s.try_lift("Bird").reason, "order")
        self.assertFalse(s.try_lift("missing").accepted)
        self.assertFalse(s.try_slide("Frame", 1).accepted)
        self.assertFalse(s.undo())

    def test_dead_component(self):
        pack = json.loads(RAW)
        l = pack["levels"][0]
        l["pieces"][-1]["max"] = 1
        for intentional in (False, True):
            l["intentionalDeadEnds"] = intentional
            s = GridState(load(json.dumps(pack), IDS[0]))
            r = BfsSolver.solve(s)
            self.assertIsNone(r.solution)
            self.assertEqual(r.dead_ends, (s.key,))
            self.assertEqual(bool(r.unexpected), not intentional)

    def test_invalid_fixtures(self):
        for field, value in (("id", "Bird"), ("axis", "Y"), ("max", 3),
                             ("cells", []), ("origin", dict(x=1, y=0, z=1))):
            pack = json.loads(RAW)
            pack["levels"][0]["pieces"][-1][field] = value
            with self.assertRaises(ValueError):
                load(json.dumps(pack), IDS[0])

    def test_long_rail_self_overlap_and_leading_edge(self):
        pack = json.loads(RAW)
        l = pack["levels"][0]
        top = l["pieces"][-1]
        top["origin"]["x"] = top["min"] = 0
        top["max"] = 1
        top["cells"].append(dict(x=1, y=0, z=0))
        raw = json.dumps(pack)
        s = GridState(load(raw, IDS[0]))
        self.assertTrue(s.try_slide("Top", 1).accepted)
        self.assertEqual(s.key, ReplayChecker.replay(raw, IDS[0], [MoveAction("Top", "Slide", 1)], False))
        self.assertTrue(s.undo())
        l["pieces"][0]["origin"] = dict(x=2, y=0, z=1)
        s = GridState(load(json.dumps(pack), IDS[0]))
        r = s.try_slide("Top", 1)
        self.assertFalse(r.accepted)
        self.assertEqual(r.first_blocked_cell, (2, 2, 1))
        self.assertEqual(r.blocking_piece_id, "Frame")
        self.assertEqual(r.furthest_reachable_cell, (0, 2, 1))
        self.assertEqual(len(BfsSolver.solve(s).unexpected), 1)

    def test_unique_coupled_route(self):
        # Keep distinct paths even when they converge to the same position.
        wins = []
        def walk(s, path):
            if s.solved:
                wins.append(path)
            elif len(path) < 5:
                for m in s.candidates():
                    child = s.clone()
                    if child.apply(m).accepted:
                        walk(child, path+[token(m)])
        walk(state(2), [])
        self.assertEqual(wins, [EXPECTED[2][0].split()])
