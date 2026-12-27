"""Reproducible route and warm solve report. Run from root with python3 -m oracle.audit."""
import json
from pathlib import Path
from statistics import median
from time import perf_counter
from oracle.last_crate_core import BfsSolver, GridState, load, ReplayChecker, EndpointOnlyBuggyChecker


def main():
    raw = (Path(__file__).resolve().parents[1]/"levels/puzzles.json").read_text()
    for entry in json.loads(raw)["levels"]:
        label = entry["id"]
        s = GridState(load(raw, label))
        result = BfsSolver.solve(s)
        assert not result.dead_ends and ReplayChecker.replay(raw, label, result.solution)
        times = []
        for _ in range(50):
            start = perf_counter()
            BfsSolver.solve(s)
            times.append((perf_counter()-start)*1000)
        route = " ".join(m.piece_id+{1:"+", -1:"-", 0:""}[m.delta] for m in result.solution)
        print(f"{label}  moves={len(result.solution)} visited={result.visited} dead=0 replay=ok  {route}")
        print(f"  warm 50 runs (ms) median={median(times):.3f} max={max(times):.3f}")
        if label == "L01_hidden_beam":
            print("  deliberately buggy endpoint-only Bird lift:", EndpointOnlyBuggyChecker.can_lift(s, "Bird"))
            print("  swept Bird lift:", s.try_lift("Bird"))


if __name__ == "__main__":
    main()
