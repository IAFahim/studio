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

## Unity gate on llm

Push the branches first, then from any PC:

```sh
ssh llm 'bash -s' -- my-run libs/tl.unity=codex/77-dense-clock libs/tl=main < eng/llm/gate.sh
```

To run only some tests, put the Unity test filter first: `ssh llm 'S_TEST_FILTER="SA.Reactions" bash -s' -- my-run ... < eng/llm/gate.sh` (passed to Unity as `-testFilter`; an empty filter runs everything). `UNITY=<editor path inside the ci container>` passed the same way picks another installed editor; by default the gate uses the project's version. It waits for the gate lock, checks out studio `origin/main` with the given submodule refs, runs `./s c` and `./s t` in the `ci` container, prints the `ok` and `!` lines and lists `.meta` files Unity created. The gate saves a copy of each in `~/ci-home/gate-<name>/meta/<path>` before it releases the lock (the next gate's Unity deletes them from the shared checkout). Copy them back with `scp llm:ci-home/gate-<name>/meta/<path> <dest>` and commit them; never write a `.meta` by hand. Logs stay in `~/ci-home/gate-<name>` on llm.

## tl benchmark A/B on llm

```sh
ssh llm 'bash -s' -- main codex/706-restore-tables < eng/llm/ab.sh
```

It runs KindShape five times on both refs, entity and pure domains. Extra arguments after the two refs replace the default shape.
