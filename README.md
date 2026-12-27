# LAST CRATE

A spatial extraction puzzle built for **PICO OS 6** (Unity 6 + PICO Unity SDK, Unity OpenXR).

From above, every crate in a cutaway museum freight carriage looks neatly packed. When you try to lift the target exhibit straight out, it stops in mid-air against a hidden overhead rail. Rotating the carriage 90 degrees reveals the blocking trolley; sliding it one detent along its rail clears the vertical lift path.

## Why swept-path checking matters

Packing puzzles usually check only whether the destination cell is free. Here, every rail slide and vertical lift checks **every voxel crossed along the full swept path** on an authoritative integer `3 × 3 × 3` grid (`y` up). When a move hits an obstacle, the core returns the exact furthest safe anchor and the exact first struck voxel so the Unity presenter draws a striped collision plane right at contact.

## Verified levels

All four level fixtures in `levels/puzzles.json` (mirrored in `Assets/Levels/puzzles.json` for Unity `JsonUtility`) are verified offline by a deterministic BFS shortest-path solver and an independent replay checker with zero dead ends across all 50 reachable states:

| Level | Optimal moves | Reachable states | Dead ends | Shortest route |
|---|---:|---:|---:|---|
| `L01_hidden_beam` | 2 | 3 | 0 | `Top+ Bird` |
| `L02_order_swap` | 3 | 7 | 0 | `Top Valve- Bird` |
| `L03_coupled_tracks` | 5 | 6 | 0 | `Blue- Amber+ Amber+ Blue+ Wing` |
| `L04_grand_carriage` | 8 | 34 | 0 | `Blue+ Amber+ Amber+ Gate+ Blue+ Wing Amber- Bell` |

- `L01_hidden_beam`: opening hook. Overhead view hides `Top` above `Bird`; lifting `Bird` hits `(1, 2, 1)` until `Top` slides `+1`.
- `L02_order_swap`: keeps the same opening footprint and adds `Valve`, requiring `Top` to deliver first so sequence order drives the solution.
- `L03_coupled_tracks`: two perpendicular overhead rails with a single unique winning path through depth 5.
- `L04_grand_carriage`: two ordered deliverables across coupled rails (8 optimal moves, solved in ~3.3 ms in the Python oracle).

## Repository layout

- `Assets/Scripts/Core/`: engine-independent C# core (`Types.cs`, `GridState.cs`, `SweptPathChecker.cs`, `BfsSolver.cs`, `ReplayChecker.cs`, `LevelLoader.cs`, `LastCrate.Core.asmdef`).
- `Assets/Scripts/Unity/`: Unity OpenXR presenter and controller input bridge (`CarriagePresenter.cs`, `EmulatorInputController.cs`).
- `Assets/Shaders/`: striped contact-plane shader (`Contact.shader`).
- `Assets/Editor/ProjectSetup.cs`: reproducible Android, URP and OpenXR configuration.
- `Packages/manifest.json`: pinned packages, including the PICO Unity SDK (`com.bytedance.pico.xr`, tag `6.3.0`) from PICO's public Git repository.
- `Assets/Tests/EditMode/`: Unity Test Framework EditMode test suite (`LastCrateCoreTests.cs`, `LastCrate.Tests.asmdef`).
- `Assets/Levels/puzzles.json` & `levels/puzzles.json`: level definitions parsed directly by `UnityEngine.JsonUtility`.
- `oracle/`: Python 3 standard-library reference implementation, full transition/reachability tests, and solver benchmark (`last_crate_core.py`, `test_last_crate.py`, `audit.py`).

## Verification

Run the offline verification suite and solver audit from the repository root (Python 3, standard library only):

```bash
python3 -B -m unittest -v
python3 -B -m oracle.audit
```

## Unity 6 + PICO OS 6 Emulator setup

1. Open the repository in **Unity 6000.3.25f1** with Android Build Support. The project targets Android ARM64, IL2CPP, Vulkan and `.NET Standard 2.1`, and uses the PICO Unity SDK in **Unity OpenXR** mode with single-pass instanced stereo.
2. Run **Window → General → Test Runner → EditMode → Run All** to execute `LastCrateCoreTests`.
3. Attach `CarriagePresenter` to an empty carriage root (~1 m ahead, slightly below eye height), assign `Assets/Levels/puzzles.json`, a Lit material, and a material using `LastCrate/Contact`.
4. Attach `EmulatorInputController` with `Board` and the right controller aim transform (or use primary/secondary focus cycling without ray aim):
   - **Right ray + trigger:** hover, lock, lift
   - **Right primary / secondary:** cycle focus
   - **Right grip:** cancel focus
   - **Right stick up / down:** slide rail crate `+1` / `-1`
   - **Right stick left / right:** quarter-turn carriage `90°`
   - **Left primary / secondary:** undo / reset

## Current status

- Completed: deterministic C# puzzle core, BFS solver, independent replay checker, four verified level fixtures, Unity OpenXR presenter/input scripts, contact shader, EditMode tests, and Python verification oracle (9/9 tests passing, 0 dead ends).
- Next: Unity 6 Android APK build and controller/reset capture on the Windows PICO OS 6 Emulator, followed by gallery art and final exhibit unfold polish.

## License

MIT (see [LICENSE](LICENSE)).
