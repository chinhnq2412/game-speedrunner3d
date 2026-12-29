# SpeedRunner3D agent instructions

Read the rules of the Factory (`/Volumes/PRO-G40/AI-Game/AI-Game-Factory`) first: `AGENTS.md`, `AI_RULES.md`, `ARCHITECTURE.md`, `CODE_STYLE.md` and `docs/UNITY_AUTOMATION.md`. They hold here too. This file adds what is special to this game.

- **Target path:** `/Volumes/PRO-G40/AI-Game/AI-Game-Projects/game-speedrunner3d` (called P). Unity 6000.3.30f1, URP, landscape, Android and iOS.
- **Moved on 2026-12-25:** the repository was at `/Users/chinhnq/Game/AI-Game-Factory` before. The frozen design files and the older reports still name that folder; read it as `/Volumes/PRO-G40/AI-Game/AI-Game-Factory`.
- **Next to the Factory since 2026-12-26:** the game has its own Git repository (`docs/GAMES_HOME.md` of the Factory). Commands still run in the Factory's folder, and `docs/...`, `artifacts/...` and `tools/...` in this file and in `Handoff/` start there. `projects/SpeedRunner3D` is the name of P in plans, leases and manifests, not a folder.
- **Design:** `docs/designs/speed-runner/`, frozen (`FREEZE.sha256`, 24 files), read-only. Content hash `15eaf3dfd2fac4879b7a87209c466d7d46b4aafa25618f3288505d43bfb5289e`.
- **Zones 4 to 9:** `docs/designs/speed-runner/zones-4-9/README.md`, approved by the owner on 2026-12-27; it says where it differs from the frozen files (its section 11) and holds there.
- **Binding plan:** `docs/designs/speed-runner/UNITY_PLAN.md`. Where a picture and a text differ, the text holds.

## Contracts: frozen

`Assets/Game/Scripts/Contracts/Contracts.cs` and the files in `Assets/Game/Data/Areas` are **frozen**: the five for the hall, the plaza and zones 1 to 3 since 2026-12-24, the six for zones 4 to 9 since order SR-40 (2026-12-27, `WA_HANDOFF.md` 3.15). The formats in `DevTools/formats.md` are fixed as well. Only lane A changes them; ask lane A and name the reason. Never copy a contract type into another assembly.

## Lanes

Write only in your own folders. At most four lanes at once.

| Lane | Owns, below P | Check before hand-over |
| --- | --- | --- |
| A Integration | `Packages`, `ProjectSettings`, `AssetLibrary`, this file, `Assets/Game/{Scenes,Prefabs,Settings}`, `Data/Areas` and the folder `Data` itself, `Scripts/{Contracts,Gameplay,Playtest,Editor}`, `Tests/PlayMode`, every `.meta` file, every Unity run, `artifacts/speed-runner-unity` | compile check, Unity log, test results, captures |
| B Floor, snow, art (B1 scripts and data, B2 code) | `ArtSource`, `Scripts/{Keys,Floor,EditorArt}`, `Assets/Game/{Shaders,Art}`, `Data/{Keys,Art}`, `Tests/Floor` | generator checks, manifest, `check_layout.py`, compile check |
| C Rules and crew | `Scripts/Domain`, `Data/Crew`, `Tests/{Domain,Shared}`, `DevTools` | `domain_tests.sh` with counts |
| D Interface and text | `Scripts/UI`, `Data/Text`, `Tests/UI` | compile check, text scan |
| R Review | nothing, read-only | findings list |

The 14 assemblies and their references are fixed (PLAN 3.1). One exception since 2026-12-26: `Tests.Domain` also references `Playtest`, because the automatic player of zone 3 (`HillPilot`) must prove outside Unity that there is a way up at every level. A second one since 2026-12-29: `Gameplay` also references the two runtime assemblies of the render pipeline (`Unity.RenderPipelines.Core.Runtime`, `Unity.RenderPipelines.Universal.Runtime`), because `PictureKeeper` changes the render scale of a slow phone (`WA_HANDOFF.md` 3.23). `Floor`, `UI` and `Domain` never reference each other; only `Gameplay` knows every part. A `MonoBehaviour` or `ScriptableObject` lives in a file of its own name. No `.asmref`. The `*Assembly.cs` placeholders may stay until lane A removes them.

## Rules

- **Unity only through the write lease** (`tools/unity_lock.py`), only lane A, only with paths written out in full. No other lane starts Unity or runs a `unity` command.
- **Checks without Unity, for everybody:** `DevTools/compile.sh`, `DevTools/domain_tests.sh [filter] [assembly]`, `python3 -I -B DevTools/check_layout.py`. See `DevTools/README.md`.
- No commit, no staging, no push, no download, no package change, no edit outside P. No phone build or install without the owner's word.
- **Scenes, prefabs and settings assets are generated** by the classes in `Scripts/Editor`. Never edit their YAML, and never write or delete a `.meta` file; ask lane A to move or delete an imported asset.
- Never open `artifacts/`, except `artifacts/speed-runner-unity`, and no log there: launcher logs can hold an access token. Lane A quotes the lines that matter.
- **Every piece of art is a development candidate** until its record in the art manifest is approved. Only a person sets a record to `approved`. Everything is made from our own sources: no downloads, no copy of the studied game's names, shapes, screens or levels.
- **No label hangs over a co-player** (owner, 2026-12-24 12:45: "bỏ nhãn AI đi"): no name plate and no "AI" chip, in the hall, the zones and the yard. This is newer than UI_DESIGN.md section 5, UNITY_PLAN.md, AI_CO_PLAYERS.md, every report and every work order: where one of them asks for an AI label over a co-player or calls its absence a fault, do not follow it and do not report it. `UiContext.CrewTags` stays false. Emotes stay.
- **No text of the game says "AI"** (owner, 2026-12-24 15:10: "bỏ luôn chữ "AI" trong bảng kết quả và phần cài đặt"): "Ran with you: …", "First to the arch: …", "Relay Crew", and the settings say only "Speed Runner plays offline." The owner decided this knowing that the rule in the repository's AGENTS.md and UI_DESIGN.md ask for it; do not bring the word back and do not report its absence. Never write a text that calls co-players real people or online players (`TextRulesTests.NoForbiddenWord` stays).
- **The play-test switch never enters this project.** `Assets/Game/Resources/speedrunner-playtest.txt` opens every zone and belongs only in the copy from which a play-test build is made, never here and never in a release (`PlayTestTests` fails when it is here; `WA_HANDOFF.md` 3.22).
- Co-players follow the same motor and the same dangers as Tavi and never change Tavi's sparks, Medals or dangers.
- Nothing references the Archive. Code taken from PrisonEscape3D is copied, renamed and credited in a comment.
- Report with the target, the command, its result line and counts. "0 tests" is not a pass. Say what was not checked.
