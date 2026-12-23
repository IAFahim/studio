# Working across PCs

Several PCs and AI vendors work on the libraries at the same time. Each agent works on its own branch, pushes it, and runs Unity gates and benchmarks on the llm PC. Nothing is shared by copying files between PCs: GitHub branches are the only hand-over.

## Machines

| Machine | Reach it | What runs there |
|---|---|---|
| `os` (Linux, this repo's main desk) | local | Claude Code (pro and dev accounts), Codex, Antigravity `agy` (Gemini) |
| `win-admin-9cc38064` (Windows, Ryzen 5 8500G, 31 GB) | `hc exec --on win-admin-9cc38064 '<cmd>'` from `os` | Claude Code (its own account), Antigravity `agy`, Codex, dotnet, git, gh |
| `llm` (NixOS, RTX 3060) | `ssh llm` from Windows, `ssh fahim@192.168.68.104` from `os` | Unity gates, CI runners and benchmarks only; no agents |

Repos on Windows live in `C:\Users\It\GitHub`. Use a separate worktree per task there too.

## Giving an agent a task

From `os`, with herdr-core (`hc`):

```sh
hc run --on win-admin-9cc38064 --name t707 --cwd 'C:\Users\It\GitHub\tl' --bg -- agy --model gemini-pro-orchestrator-neon --effort max --dangerously-skip-permissions -i "$(cat task.md)"
hc wait win-admin-9cc38064/t707
hc read win-admin-9cc38064/t707
```

`claude` works the same way in place of `agy`. On `os` drop `--on`. Every running agent shows up in the Herdr app under its machine.

Gemini: use `gemini-pro-orchestrator-neon`. Effort follows the work: `max` for engine code and reviews, `xhigh` for docs and tests.

## Rules every agent follows

- Read the repo's `AGENTS.md` first. No code comments, zero warnings, never hand-edit `.meta`, `.asset`, `.prefab`, `.unity` or `.anim`.
- One branch per task, named `<agent>/<issue>-<topic>`. Push the branch; never `--force` or `--force-with-lease`.
- tl and sv land through pull requests after green CI and a clean review. tl.unity, tl.unity.ui, bond, studio, Gi, needle-cs and humanoid-clips take direct pushes to main or master after the same checks.
- A reviewer from a different vendor than the writer reviews each change.
- Releases, tags, licences, money and making anything public wait for the owner.

## Unity gate in GitHub Actions

Use Studio's issue queue to claim a run on an idle licensed PC. Record the full Studio commit SHA and any library overrides in the issue. The operator reviews the Studio commit, its submodule URLs, and the exact library commits before starting Unity. Unity can execute editor code from each checkout. Run the gate from a trusted checkout and use the issue as a handoff for the reviewed SHAs.

Only the repository owner's GitHub identity can queue a job. Forks, pull requests and other contributors cannot start this workflow on a self-hosted PC. The job uses the `studio-unity` environment and respects its existing branch and approval rules. Studio and its libraries are public. The checkout action uses the job's read-only token and clears it before the gate runs.

Studio must already have access to a licensed self-hosted runner with the project's Unity Editor and Python 3. Linux uses the `self-hosted`, `Linux`, `X64`, `unity` labels. Windows uses `self-hosted`, `Windows`, `X64`, `unity-win` and needs Git for Windows on the runner's PATH. The workflow shares `$HOME/.studio-unity.lock` with the llm gate by default. To coordinate checkouts that use another lock directory, set the runner's `STUDIO_UNITY_LOCK` to that path. Reserve an idle window with jobs that use a different runner account or lock.

Push the reviewed Studio SHA as the tip of a branch in `IAFahim/studio`. Put any reviewed library changes into that commit's gitlinks. An owner-authorized agent can queue the reviewed commit on a new branch named `unity-queue/linux/TASK` or `unity-queue/windows/TASK` where TASK contains only letters, digits, hyphens and underscores. This runs the workflow version in the reviewed commit. Check the workflow diff before queueing it.

```sh
git push origin STUDIO_SHA:refs/heads/unity-queue/linux/TASK
```

On the current two PCs, queue `unity-queue/linux/test-TASK` for the full headless suite on Linux and `unity-queue/windows/graphics-TASK` for the full headless and graphics suites on the RTX 3060. Use the same commit on both. The [Linux graphics run](https://github.com/IAFahim/studio/actions/runs/50600478017) requested Vulkan but Unity selected Mesa llvmpipe OpenGL Core under Xvfb. This backend works for the camera checks and skips 61 required SA compute tests. The graphics job reports those skips as a failure. Use a Linux runner with a working Vulkan device to verify that path and confirm the actual device in `graphics/EditMode.log`.

Use `unity-queue/windows/graphics-TASK` or `unity-queue/linux/graphics-TASK` to run `./s graphics` on a licensed machine with graphics support. The Linux job starts Xvfb. The first pass runs the full headless gate under one Unity lock. The next pass selects methods that reported a skipped test for lack of a graphics device or compute shaders and runs them with graphics enabled. It checks each original case by full name, including parameter values. It fails if either phase has no identifiable graphics skips, a case goes missing or one still skips. Compare the original reports with `graphics/EditMode.xml` and `graphics/PlayMode.xml` under the same run directory. Read the Editor logs for the actual device and graphics API before publishing performance figures.

Use `unity-queue/windows/render-TASK` or `unity-queue/linux/render-TASK` for camera renders from a graphics-enabled batch Editor. Use `unity-queue/linux/capture-TASK` for interactive Studio and NeedleDemo views after the installer has completed Editor setup for the runner account. Both modes run on a graphics runner with the [capture dependencies](designer-guide.md#capture-fresh-studio-screenshots) to collect the screenshots and capture manifest in the same artifact after the demos build. Screenshots are collected even when a later test fails. Either a test failure or a missing capture fails the job.

Alternatively, dispatch the workflow from `main` against a reviewed branch tip.

```sh
gh workflow run studio-unity.yml --repo IAFahim/studio --ref main -f commit=STUDIO_SHA -f runner=Linux
```

Choose `Windows` to use a Windows runner. The run artifact contains the pinned library SHAs, compile and demo-build logs, EditMode and PlayMode logs and NUnit XML, and any new trackable `.meta` files from Studio or its libraries. Report the run link and its result on the queue issue.

## Unity gate on llm

For llm, use the existing `ci` container and its runner home mounted from `~/ci-home`. Substitute the reviewed 40-character SHA for `STUDIO_SHA` in this command.

```sh
ssh llm 'bash -s -- studio-4 STUDIO_SHA' < eng/llm/gate.sh
```

Append `libs/tl.unity=LIBRARY_SHA` inside the quoted command to substitute an exact review commit for that library. The gate verifies that the path is a Studio gitlink and that Git checked out the requested SHA. An optional `UNITY` environment value selects a specific Editor binary in the container. The default uses the version in Studio's project settings.

The gate and benchmark share a machine lock and refuse to start while they see a runner job. Schedule the gate in an idle window with no jobs waiting to start. The gate compiles, imports and builds the demos, then runs EditMode and PlayMode in a fresh checkout. EditMode must pass the walk cycle and clock recovery tests. PlayMode must pass the gait playback, Showcase integration, live numbers panel and Bond Timeline Unit retreat tests. The gate prints the completed run directory, `~/ci-home/gate-<name>.<suffix>`. Keep that exact path when reporting results. It contains the shell transcript, checked-out library SHAs, Unity logs, NUnit XML and the `.meta` files Unity generated for new Studio and submodule files. Copy a generated file back with `scp llm:ci-home/gate-<name>.<suffix>/meta/<path> <dest>` and commit it.

For diagnosis, you can set `S_TEST_FILTER="SA.Reactions"` and `S_TEST_PLATFORM=PlayMode` before the remote `bash -s`. The gate records that selection in the transcript. Report a full gate separately with both settings unset.

On another licensed PC, use a dedicated checkout of the reviewed SHA and run these commands (Git Bash on Windows). Python 3 is required for NUnit validation. Set `STUDIO_UNITY_LOCK` to the machine's shared Unity lock when other checkouts also use it. Record the Studio SHA, library pins, Editor version, exit status and log directory on the issue.

```sh
git submodule update --init
./s pins && ./s ci
```

Set `STUDIO_LOG_DIR` to collect artifacts in a chosen directory. Each `./s ci` invocation makes its own run folder inside it.

## tl benchmark A/B on llm

```sh
ssh llm 'bash -s' -- main codex/706-restore-tables < eng/llm/ab.sh
```

It runs KindShape five times on both refs, entity and pure domains. Extra arguments after the two refs replace the default shape.
