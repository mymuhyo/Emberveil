# Emberveil: guide for Claude

Emberveil is a 5v5 arena game for Android phones, made in Unity. One player and nine bots fight on a map that changes between day and night. There is no online play. Bots must never cheat: they know only what their team can see.

Read `README.md` for the game, `Tools/README.md` for the scripts, and `Docs/map-plan/PLAN.md` for why the map and the bots are the way they are. The plan grew step by step, so its later sections replace earlier ones.

## Folders

| Folder | What is inside |
|---|---|
| `Assets/_Game/Sim` | The rules of the game and the bots, in plain C# |
| `Assets/_Game/View`, `Assets/_Game/UI` | Everything you see, hear and touch |
| `Assets/_Game/Editor` | Editor code that builds the scene, the heroes and the settings |
| `Assets/_Game/Tests/Sim`, `Tests/Play` | Tests for the rules, and for a full match |
| `Assets/_Game/Art`, `Resources` | Art, sounds and baked files. Many are made by code |
| `Tools` | `matchlab` (bot matches), `dev` (drives the open Editor), `hero3d` and `world3d` (art) |
| `Docs/map-plan` | The map plan, with measurements and pictures |

- The map comes from `Sim/Nav/MapLayout.cs`. Walking, sight, bots and the 3D world all use it.
- The world in `Arena.unity` is built by `Editor/WorldBuilder*.cs` (menu Emberveil > Build Arena Scene). Change the code and build again. Do not move things by hand.

## Rules

1. **Keep `Assets/_Game/Sim` free of Unity code.** No `UnityEngine` and no `UnityEditor`. `Emberveil.Sim.asmdef` blocks them, so do not change that setting.
2. **Use Unity 6000.7.1f1** for anything you can see or hear. If you cannot run it, say clearly what you did not test. Never write that something looks or sounds right if you did not check it.
3. **Saving performance must not change how the game looks.** If a saving needs a change in the look, stop and ask first.
4. **One small branch for each change**, then a pull request. Run the tests before the merge.
5. **No `Co-authored-by` line for an AI** in commit messages.

Branch names look like `fix/hero-stage`. Commit messages start with `feat:`, `fix:`, `perf:`, `docs:`, `test:` or `chore:`.

## How to test

| Check | How | Needs |
|---|---|---|
| Rules tests | `dotnet test Tools/simtests`, or Unity Test Runner, Edit Mode | The .NET 10 SDK, or Unity. GitHub also runs them on every pull request |
| Play tests | Unity Test Runner, Play Mode, or `Tools/dev/bin/ptest` | Unity. `ptest` also needs the open Editor and the `unity` command |
| Bot matches | `Tools/matchlab/run.sh 60 <name>` | The .NET SDK inside a Unity install in `~/Unity/Hub/Editor`. The Editor can stay closed |

- **A change in `Sim`:** run the rules tests and the play tests. If it touches the bots, the map or the balance, also run `matchlab` before and after, and compare the numbers.
- **A change in `View`, `UI`, `Editor` or the art:** run the play tests, then look at it in a running match, by day and by night.
- **A performance change:** measure before and after in the same run, because the laptop's own power limit changes the times. Compare pictures too.
- Add a test when you fix a bug, if a test can catch it.

In the pull request, write what changed, what you checked, and what you did not test.
