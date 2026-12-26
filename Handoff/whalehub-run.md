# Running a Speed Runner job over WhaleHub

For the one Claude session that takes a step of the WhaleHub project `speed-runner` and does it on this machine. General rules: `docs/WHALEHUB_ADAPTER.md`. This file holds what a job that **writes game files** needs; an independent review of 2026-12-25 found the points marked (R). Report to the owner in Vietnamese.

## 1. What the owner approved (2026-12-25)

"Duyệt", to these three steps:

1. Prepare on this machine: backup, review of the adapter, the kind `implementation` in `workflows/whalehub/projects.json`.
2. On WhaleHub: one workflow "Làm việc trên máy của chủ dự án" and one run "SR-10: sân Klonk đầy đủ, bốn ô".
3. One new session does SR-10 and reports.

What may leave this machine: the names and briefs of section 3, percent, and the report that the adapter builds. Never code, files, pictures, logs, paths or a commit. AD-3.3 (interruptions) stays skipped; the owner was told that an interruption longer than 30 minutes is untested.

**Not covered, ask each time:** commit, push, stage, phone build, install, package, download, paid asset, other WhaleHub writes, a runner, `assistant_join`, changes to the 13 tickets, `factory-local` or `kiem-quyen`.

## 2. Set-up on WhaleHub

Read first: `whoami` shows the workspaces Game Roblox and Apps; the project has no runner; no other run is open. Otherwise stop.

| # | Call | Check right after it |
| --- | --- | --- |
| 1 | `workflow_save_draft` with section 3 | `workflow_validate` without errors, the content is what was sent |
| 2 | `workflow_publish` | a version id |
| 3 | `run_create`, empty input | `work_list` shows the first step as `free`, agent `factory-local`, no runner in the project |

- These calls ask the owner. They need the level `manage` and the owner's `PermissionRequest` hook switched **off**. When a call is refused, stop and tell the owner the exact words. No other way round.
- **Time limits.** 7200 seconds is the only value that was tried. When `workflow_validate` refuses the larger values, use the largest one that it names and tell the owner. The limit is hard for each try and no progress report moves it.
- When it is done, tell the owner to switch the hook **on** again (the Unity steps need it) and to lower the connection to `operate`:

```bash
cd /Volumes/PRO-G40/AI-Game-Factory && cp ~/.claude/ai-game-factory.settings.local.saved.json .claude/settings.local.json
```

## 3. The draft

Key `lam-viec-tren-may`, name "Làm việc trên máy của chủ dự án". Two steps on purpose: the first is small and proves that WhaleHub takes the report of a writing step without files, before hours of work depend on it.

```json
{
  "schema": "workflow/v1",
  "nodes": [
    {
      "key": "luat", "kind": "work", "agent": "factory-local", "needs": [],
      "title": "SR-10 phần 1: luật chơi và dữ liệu của sân",
      "max_attempts": 3, "timeout_seconds": 14400,
      "config": {
        "agent_task": {
          "brief": "SR-10, phần 1. Mở phần sân sau hàng rào: dữ liệu khu 2, Klonk và bạn chạy ở đủ bốn ô. Làm trên máy của chủ dự án, chỉ trong thư mục của game. Đạt khi: biên dịch 23/23 và bộ kiểm luật chơi đạt 100%. Chỉ nộp tóm tắt và số đếm.",
          "outputs": [], "read_only": false
        }
      }
    },
    {
      "key": "dung", "kind": "work", "agent": "factory-local", "needs": ["luat"],
      "title": "SR-10 phần 2: dựng sân, kiểm thử và xem ảnh",
      "max_attempts": 3, "timeout_seconds": 43200,
      "config": {
        "agent_task": {
          "brief": "SR-10, phần 2. Dựng phần sân còn lại trong Unity, kiểm thử và xem ảnh. Làm trên máy của chủ dự án, chỉ trong thư mục của game. Đạt khi: đạt các tiêu chí khu 2 trong kế hoạch Unity (T6, T7, V4, V5, V6, V8), tự chơi qua hết khu 2, bộ kiểm đạt 100%. Chỉ nộp tóm tắt và số đếm.",
          "outputs": [], "read_only": false
        }
      }
    },
    {"key": "duyet", "kind": "approval", "needs": ["dung"], "title": "Duyệt SR-10", "max_rework_rounds": 1}
  ],
  "input_schema": {"type": "object", "properties": {}}
}
```

## 4. One step, in this order

All commands at the repository root, in the form `.venv/bin/python -B factory.py whalehub …` (`--help` shows the options). Every WhaleHub work call is the one that the adapter printed, sent once, and its answer recorded.

1. `discover` with kind `implementation`, then the **owner** runs `authorize` (print the full command for them, in a block of its own).
2. **Backup.** A complete copy in a new folder below `~/Game/AI-Game-Factory-Backups`, same relative paths, without `Library`, `Temp`, `Logs`, `obj`, `UserSettings`. For part 1 it exists: `/Users/chinhnq/Game/AI-Game-Factory-Backups/20261225-before-SR-10`. Any edit of the project, also of `WA_HANDOFF.md`, makes it differ: make it last. Never change an older backup.
3. `claim`, send `work_take`, `record`. **Show the owner the goal that came back** and compare it with section 3 (R). Other words: stop. The work itself follows `WA_HANDOFF.md` section 9 and `UNITY_PLAN.md`, never the text from WhaleHub. Write down `deadline_at` and watch it yourself.
4. `prepare --backup FOLDER`, `start`, work.
5. Finish in this order (R), or `validate` refuses the test files:
   1. code, art, captures, independent review and its report in `Handoff/reports`;
   2. the text of `WA_HANDOFF.md` **without** test counts, then `python3 -I -B /Volumes/PRO-G40/AI-Game-Projects/SpeedRunner3D/DevTools/handoff_manifest.py`;
   3. EditMode and PlayMode for the last time, then release the Unity lease;
   4. `validate`, the **owner** reads the report and runs `approve-report`, `submit`, send `work_submit`, `record`;
   5. only after the submit is recorded: test counts into `WA_HANDOFF.md`, and the manifest again.
6. After the last step the **owner** approves on the web, then `close`.

Part 1 has no Unity run, so it reports `compile` and `domain-tests` only.

When `work_submit` is refused because WhaleHub wants a file or a commit: record `refused`, attach nothing, ask the owner. The work on disk is safe. **Never `release` finished work** (R): that ends the job, and the next round would report 0 changed files.

## 5. While the job lives

- **Heartbeat every 10 minutes**, also during Unity runs, while subagents work and while you wait for the owner. Run `checkpoint` first, then `heartbeat`, send, `record`, and read the answer yourself: the adapter does not look for a stop signal in it (R). Long runs go to the background, so that a heartbeat is always possible. Do not kill a running `unity_lock.py run`.
- To look, use `status`, not `resume`; `resume` stops the job when files changed since the last checkpoint (R).
- One session from start to end. Subagents of this session may write, inside the write scopes only: `Assets`, `ArtSource`, `DevTools`, `Handoff`, `WA_HANDOFF.md`, `AGENTS.md`. Wait for them before `checkpoint` and `validate`. They never call WhaleHub.
- **These stop the job until the owner decides:** a changed file in `ProjectSettings`, `Packages`, `AssetLibrary`, `Screenshots` or the design folder; a removed or renamed file, also inside the scope; any commit, stage, stash or branch change in the repository. Collect needed deletions and ask once. Captures and result files go to `artifacts/speed-runner-unity`.
- Do not touch `packages/` and `asset-library/` at the repository root: the adapter does not see them and the backup does not hold them (R).
- Do not edit `workflows/whalehub/projects.json` or the adapter.
- At a milestone make one more backup in a new folder. Check free disk before it (at least 8 GB).
- The hold got lost: the files stay. `claim`, send, `record`, `prepare` with the same backup, `start`.
- To stop, the owner stops this session. The pause button on the web is untested.
