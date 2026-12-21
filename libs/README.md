# Libraries: the .NET side

Every library here has a plain .NET core that runs without Unity. Unity packages are thin adapters on top. This page lists the .NET parts, so anyone can build, test and speed them up without opening Unity.

What to build next and the rules for it: [BRIEF.md](BRIEF.md).

## Git URLs

| Library | Git URL | .NET core | Solution |
|---|---|---|---|
| tl | https://github.com/IAFahim/tl.git | timeline runtime, kinds, baker, generators | `tl.slnx` (+ `tests/Tl.Systems.Tests`, not in the solution) |
| sv | https://github.com/IAFahim/sv.git | game state: rules, hosts, columns | `sv.slnx` |
| bond | https://github.com/IAFahim/bond.git | links between entities, sv, tl, Gi, SA and py bridges | `src/`, `tests/` (no solution file) |
| Gi (grid-influence) | https://github.com/IAFahim/grid-influence.git | influence grid, sensing, emission | `Gi.slnx` |
| sa-motion | https://github.com/IAFahim/sa-motion.git | animation: motion, sampling, shape, balance | `SA.Motion.sln` |
| inp | https://github.com/IAFahim/inp.git | ordered inputs, per-listener history, combo checks, rollback | `inp.slnx` |
| py | https://github.com/IAFahim/py.git | physics: rigid bodies, queries, characters, vehicles, snapshots | `py.slnx` |
| needle-cs | https://github.com/IAFahim/needle-cs.git | small tool-calling model, voice to tool call | `src/`, `tests/` (no solution file) |
| sa-inbetween | https://github.com/IAFahim/sa-inbetween.git | clip generation tools and apps | `SA.Inbetween.sln` (Studio uses its clip and Timeline packages) |

Unity only (no .NET core to speed up here): https://github.com/IAFahim/tl.unity.git, https://github.com/IAFahim/tl.unity.ui.git, https://github.com/IAFahim/com.sa.unity.git, https://github.com/IAFahim/humanoid-clips.git. The Unity project that runs them all: https://github.com/IAFahim/studio.git.

## Build, test, measure

Use the .NET 10 SDK. Read each repo's `AGENTS.md` first: it holds that repo's full gate.

| Library | Build and test | Speed |
|---|---|---|
| tl | `dotnet build tl.slnx -c Release -m:1 -p:NuGetAudit=false`, `dotnet test tl.slnx -c Release --no-build -p:NuGetAudit=false`, `dotnet test tests/Tl.Systems.Tests -c Release -p:NuGetAudit=false` | `benchmarks/Glide`, `KindShape`, `KindSystems` (BenchmarkDotNet); `python3 benchmarks/source_budget.py` caps source size |
| sv | see "Verify in layer order" in `AGENTS.md` | `benchmarks/Sv.Bench`, `benchmarks/Sv.Columns.Bench` |
| bond | `bash eng/bond-verify.sh` (core, netstandard2.1 and net10.0; `tests/Bond.Tests` is a console runner, so `dotnet test` finds nothing in it), `bash eng/bond-verify.sh integration` (needs every sibling in `eng/siblings.lock` next to bond, py included) | `bash eng/bond-verify.sh bench` |
| Gi | `dotnet build Gi.slnx -c Release -m:1`, `dotnet test Gi.slnx -c Release --no-build` | `dotnet run --project benchmarks -c Release --no-build -- --verify` |
| sa-motion | `bash eng/dotnet_test.sh <tests csproj>` (runs net10.0 and netstandard2.1) | `eng/c15_measure.py`, `eng/stage_cost_probe.py` |
| inp | `dotnet test inp.slnx -c Release`, `dotnet run --project samples/Studio -c Release` | `dotnet run --project benchmarks/Inp.Bench -c Release` and repeat with `-- --network` |
| py | `dotnet build py.slnx -c Release`, `dotnet test py.slnx -c Release --no-build`, `dotnet test tests/Py.Tests -c Release -p:PyNetStandard=true`, goldens: `dotnet tools/Py.Golden/bin/Release/net10.0/Py.Golden.dll -w 4 -o /tmp/g` against `tests/Py.Tests/Golden` | `benchmarks/Py.Micro`, `Py.Bench`, `Py.Character.Bench`, `Py.Vehicles.Bench` (BenchmarkDotNet); `dotnet run -c Release --project tools/Py.Audit` must print 0 missing |
| needle-cs | `tools/fetch.sh`, then `dotnet test tests/Needle.Tests -c Release` | `needle bench-e2e …`, compared with `tools/bench_ab.py` |

Studio's own plain .NET integration run is `./s n` from the studio root. Studio runs the following standalone .NET checks at the pinned commits (tl, tl.unity's plain generator, tl.unity.ui's `com.tl.ui`, sv, Gi, sa-motion, py, inp, needle-cs, bond), then bond's `SynergyFrameTests` and `UnitySmokeParityTests` (the libraries in one frame, and the Unity Editor's smoke line), then checks that bond's `eng/siblings.lock` names studio's pins. It needs every submodule, py included, and a .NET SDK 10.0.4xx. Studio tests the Inbetween clip and Timeline adapters through Unity. The generation tools have their own checks in [sa-inbetween](https://github.com/IAFahim/sa-inbetween).

## Rules for speed work

- Work on your own branch, named `exp/<library>-<idea>`, and open a pull request. Never push to `main`.
- tl pull request #704 (`codex/council-fixes`) merged on 2026-12-07. Branch tl work from `main`.
- Prove correctness before speed: every existing test passes, and pinned hashes and digests stay the same unless the change says why they move.
- Measure on an idle machine. Run A and B as alternating process pairs pinned to one core, at least 7 pairs, and compare paired medians. One run proves nothing.
- Keep warm paths allocation-free and deterministic. Zero compiler warnings. No comments in production code.
- Libraries never reference each other. A change in one library's core must not need a change in another.
