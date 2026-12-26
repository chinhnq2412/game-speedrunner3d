# DevTools

Checks that run without Unity, and what lane A found out about the Unity runs. This folder lies outside `Assets`, so Unity ignores it.

| Command, from any folder | Does | Good result |
| --- | --- | --- |
| `DevTools/compile.sh [output folder]` | Compiles the kit and then all 14 assemblies with the Editor's own compiler, once for the Editor and once for a player. Does not check shaders, imports or references inside scenes | `assemblies 14, compiles ok 23/23, errors 0` and exit code 0 |
| `DevTools/domain_tests.sh [filter] [assembly]` | Compiles, then runs `[Test]` and `[TestCase]` methods under the Editor's Mono. Default assembly `SpeedRunner.Tests.Domain` | `pass N fail 0 skip N`, exit code 0. No test at all is a failure |
| `DevTools/crew_report.sh [runs]` | Compiles, plays the game without Unity and writes `DevTools/reports/crew_report.md`: the motor table of plan 3.3, 20 watched runs, 1,000 seeded runs, the crew under other conditions, company up to the closed fence. Four to six minutes; start it in the background | `crew report: <file>`, exit code 0. Read the file: it lists what is broken as numbers, it does not fail |
| `python3 -I -B DevTools/check_layout.py` | Recounts the keys of the five area files, compares every name with `Contracts.cs`, checks the examples of `formats.md` and every `Data/Keys/keys-*.json` that exists | `problems 0`, exit code 0 |
| `python3 -I -B DevTools/handoff_manifest.py [--check]` | Writes `Handoff/manifest.sha256`, or compares the files with it. Run it last, after the hand-over is final | `written: N files`; with `--check` all counts of differences are 0 and exit code 0 |

- `compile.sh` prints notes `GK005`: some package assemblies come from an Editor build of the donor. That is expected.
- Every run works in a temporary folder of its own and removes it, so several lanes can run them at once. A folder given to `compile.sh` is kept; it must lie outside every Unity project.
- Tests that call the engine (`JsonUtility`, `AssetDatabase`, `GameObject` and so on) **end the small runner with a Mono message about an "out of sync library"** and without a count. That is no broken installation; those tests belong in Unity. Lane B: keep pure tests in classes of their own and use the filter, for example `domain_tests.sh KeyPressSim SpeedRunner.Tests.Floor`. `[TestCaseSource]` and `[UnityTest]` are listed as skipped, not run.
- Both scripts need `templates/GameBase3D/Library` (compiled packages and NUnit). Do not delete it. Another Editor: set `UNITY_EDITOR_APP` to its `Unity.app`.
- The Editor works out float formulas with 64 bits in between, a phone with 32. `domain_tests.sh` does it like the Editor, `FLOATS=float32 DevTools/domain_tests.sh` like a phone. Run both before a hand-over: on 2026-12-24 eleven crew tests passed one way and failed the other.
- `domain_tests.sh` plays 1,000 seeded crew runs, a test run inside Unity 200. While you work on something else, `CREW_RUNS=50 DevTools/domain_tests.sh` is quick.
- `formats.md` describes the files that the art scripts and the floor code share.

## Unity runs (lane A only)

Commands: `UNITY_PLAN.md` 8.2. Close the Editor first.

**`unity test` writes its Editor log to `/Users/chinhnq/Library/Logs/Unity/Editor.log`** (found on 2026-12-24 by file name and time). It is outside the project and holds an access token until it is cleaned. The next Editor start moves it to `Editor-prev.log` beside it. So clean it by name directly after every test run, before anybody reads a line:

```bash
python3 -I -B tools/redact_unity_logs.py /Users/chinhnq/Library/Logs/Unity/Editor.log <full path of the .out file>
```

`unity run` with `--log-file` writes to `artifacts/speed-runner-unity/logs/<step>.log`; clean that folder and the `.out` file the same way.

The EditMode suite also runs the 106 tests of `com.gamefactory.core`, because the manifest lists that package in `testables`. Quote the counts of our own assemblies separately.
