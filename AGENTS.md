# studio: agent guide

## Start here (mandatory)

1. `git -C <clone of IAFahim/unity-cli-skill> pull --ff-only`, then read `skills/unity-cli-field-notes/SKILL.md` top to bottom. Owner rules 1-23 apply here.
2. Read this file and `README.md`. The README is the only documentation for people: it holds everything, in plain words, with pictures and working links. Write it for someone who has never seen Studio: say what a thing is before you say how it works, use full sentences, and fold the parts people only look up, near the bottom. Code samples of a library belong in that library's own README, and Studio's README links there. Before you change a library under `libs/`, read that library's own `AGENTS.md`: its rules and gates apply to the change.

Hard rules that bite here:

- Decide, do not ask (15). Own the issues (17), in the repo of the library they are about.
- Libraries never reference each other (19). This project is a host: it may join them, they never learn about it.
- One Unity process at a time (6): `mkdir /home/os/GitHub/_work/unity.lock` before Unity runs, `rmdir` after. `./s` takes its own lock at `$STUDIO_UNITY_LOCK` (default `Logs/s/unity.lock`, one per checkout); on a machine shared with other checkouts, set it to the machine's lock.
- Never hand-edit Unity-serialized files (8). Zero warnings from our code (22): `Assets/Studio` has none; the libraries' own warnings are listed below.
- One README. Nobody creates another documentation file in this repository, in any format or folder, and nobody splits the README into several. All of Studio's documentation goes into `README.md`: fold a long part with `<details>`, and add a new section to its Contents list. This file is the one exception, because it is the agents' own guide. `python3 eng/check-docs.py` fails when another documentation file appears. It runs on every pull request, on every push to `main`, and first in `./s check`. Files a tool needs are listed in that script. Don't add to that list without the owner's word.
- Unity 7000.0.0a22. 7000.0.0a23 exists; moving to it is its own step, done when no other session is running Unity, because every script on the machine picks the newest editor.

## What this is

One Unity project that holds every library of the stack, so they are built, tested and shown together.

- **Libraries** are git submodules in `libs/`, each pinned to a commit in its repository. `Packages/manifest.json` installs them with relative `file:` paths, so an edit in `libs/<repo>` is seen at once by every other library, demo and test here.
- **Every library package is in `testables`.** `./s t` runs all their tests in one Editor: that is the proof the libraries work together.
- **Demos** come from the libraries: their package samples and bond's playground builders. One is studio's own: *Studio > Build Motion Matching Demo* (`Assets/Studio/MotionMatching`, assemblies `Studio.MotionMatching` and `Studio.MotionMatching.Editor`) puts a Humanoid Clips mannequin on SA's layered motion matching, driven by a Walk Program asset, into `Assets/Motion Matching Demo` (derived, not committed). *Studio > Demos* lists them; *Set Up All Demos* (or `./s d`) imports and builds them.
- **Py Timeline** lives in `Packages/com.iafahim.py.timeline`. This Studio bridge combines independent Py and Tl packages. Keep its five generated scenes out of git. Keep one flat folder per assembly at each Studio UPM package root (`Packages/com.iafahim.py.timeline/`, `Packages/com.iafahim.studio.editor/`), named identically to its `.asmdef` `"name"`, with `Server~/`/`ServerTests~/` intact, `UNITY_INCLUDE_TESTS` on test assemblies, and `versionDefines`+`defineConstraints` on optional bridges. See [authoring](README.md#build-a-physics-scene) and the [standalone .NET checks](README.md#run-a-physics-scene-on-a-server). Run the Editor and Play Mode suites together. The Editor suite enters Play Mode to compare streamed SubScenes to scrubbed physics. Only one Editor instance can have the project open.
- **The py demo** shows py, which the showcase does not use. `Assets/Studio/Py` holds `StudioPyBody` (shape, mass, friction, bounce on a GameObject) and `StudioPyDemo`, which puts every `StudioPyBody` under it into one py `World`, steps it, writes poses back to the transforms, pushes the body a click's ray hits, and records each tick's digest and pushes so Rewind replays the run and counts ticks whose bits differ. *Studio > Build Py Demo* writes `Assets/PyDemo` (derived, not committed); `./s d` builds it before the showcase, and the Studio window lists it under py. `StudioPyDemoTests` (PlayMode) prove bodies settle, a ray pushes only moving bodies, and a rewind replays the same digests, also after a push during a replay.
- **The py grab and surfaces demos** also live in `Assets/Studio/Py`. `StudioPyGrab` holds a crate with py's soft `Joint.Grab` spring and its force cap. `StudioPySurfaces` builds one py mesh whose triangles carry ice, mud and grass materials, adds a material pair override, and puts a py car in every lane. Every value lives in a `StudioPyGrabSettings` or `StudioPySurfaceSettings` asset. *Studio > Build Py Grab Demo* and *Studio > Build Py Surfaces Demo* create those assets once, in `Assets/Py Grab` and `Assets/Py Surfaces` (derived, not committed), and never overwrite them. Input comes from `Assets/InputSystem_Actions.inputactions` (UI/Point, UI/Click, Player/Interact, Player/Jump). `StudioPyGrabTests` and `StudioPySurfacesTests` (PlayMode) prove the cap, the slide order per surface, the pair override and the digest.
- **The showcase** is the one scene that runs every library together. `Assets/Studio/Showcase` holds its glue: `StudioShowcase` steps bond's sv Lego session and copies live numbers from tl, Gi, bond and sv into one `StudioShowcaseData` singleton, and a tl.unity.ui panel (`Studio Showcase.uxml`) shows it. *Studio > Build Showcase* writes the scene into `Assets/Showcase` (derived, not committed); `./s d` builds it last. `Studio.Showcase.Tests` (PlayMode) proves every library moves and the panel draws its numbers, with or without `-nographics`.

Who uses it:

- The owner and designers: `./s o`, then pick a demo in the Studio window and press Play.
- People being shown the stack: the one line in the README, `git clone https://github.com/IAFahim/studio.git && cd studio && ./s g`. It checks git can read every library, gets them, installs the pinned Unity with the Unity command line tool (`unity install <version> --changeset <cs>`) when it is missing, builds the demos and opens the showcase.
- Agents and programmers: edit a library in `libs/`, run `./s t`, push the library, then commit the new pin here.

## Libraries

| Library | Folder | Packages | Job |
|---|---|---|---|
| tl | `libs/tl` | `com.tl.pack.inventory`, `.stats` | time: timelines and kinds; the two demo packs in `demos/shared` |
| tl.motion | `libs/tl.motion` | `com.tl.pack.motion` | the Move, Step, Scale, Spin and Tint clips for tl timelines |
| tl.target | `libs/tl.target` | `com.tl.target` | who an action is about: roles such as Self, Owner and Target, found while the game runs, and the Move To and Set Target clips |
| tl.unity | `libs/tl/unity` | `com.tl.unity` | the Unity host for tl |
| tl.unity.ui | `libs/tl.unity.ui` | `com.tl.ui`, `com.tl.unity.ui` | UI Toolkit screens driven by tl timelines |
| sv | `libs/sv` | `com.sv.engine`, `com.sv.unity.v4`, `com.sv.columns`, `com.sv.columns.entities` | state: stats, events, rules |
| grid-influence (Gi) | `libs/grid-influence` | `com.gi.entities` | space: influence fields |
| sa | `libs/sa` | `com.sa.motion.unity`, `com.sa.unity.ik`, `com.sa.unity.reactions`, `com.sa.unity.tl`, `com.sa.unity.layers` | animation: IK, reactions, SA Timeline clips, and motion matching with eight animation layers (`com.sa.unity.layers`, whose `PostAnimBridgeSystem` also reads the Look At Weight, Reaction Drive, Event Marker, Motion Control and Motion Warp clips) |
| com.sa.unity | `libs/sa/packages/com.sa.unity` | `com.sa.unity` | animation: skeletal playback and skinning |
| sa-inbetween | `libs/sa/inbetween` | `com.sa.inbetween.sa`, `com.sa.inbetween.sa.timeline` | animation between poses and the Timeline bridge |
| bond | `libs/bond` | `com.bond.unity` | glue: commands, rules, and the playgrounds that join the others |
| inp | `libs/inp` | `com.iafahim.inp`, `com.iafahim.inp.tl` | Ordered input, independent history per listener, prediction and rollback. The optional host package joins Timeline windows to input. |
| py | `libs/py` | `com.iafahim.py` | physics: deterministic rigid bodies, queries, characters and vehicles; references no other library (bond's `Sv.Bond` joins it to the rest) |
| humanoid-clips | `libs/humanoid-clips` | `com.humanoid.clips` | animation assets: the characters and clips the SA demos play |
| needle-cs | `libs/needle-cs` | none here | the small on-device model; its Unity demo is a separate project (`libs/needle-cs/unity/NeedleDemo`), and `./s n` runs its .NET tests |
| studio | `Assets/Studio` | `Studio.Editor` (editor only), `Studio.Showcase`, `Studio.PyDemo`, `Studio.InputLab`, `Studio.MotionMatching`, `Studio.MotionMatching.Editor` (editor only), `Studio.Showcase.Tests` (PlayMode), `Studio.MotionMatching.Tests` (EditMode) | The host lists, imports and builds demos and connects the libraries in the showcase, Py Demo and Input Lab. |

The Input Lab in `Assets/Studio/InputLab` uses the package's starter assets and a Burst system to deliver moves to two fighters or a squad. **Studio > Build Input Lab** creates `Assets/Input Lab` on demand. Keep the generated assets out of Git. Verify the virtual gamepad, check timing, filter controls and fanout in `InputLabTests` after building the scene. Run `dotnet run --project libs/inp/samples/Studio -c Release` for the rollback integration.

Studio pins twelve repositories. Run `./s check` to validate the package paths and shared sources offline. Both `TL_ROOT` and `TL_UNITY_ROOT` point to `libs/tl`.

## How work flows

- **Change a library.** `cd libs/<repo>`, `git switch -c <agent>/<issue>-<topic>` (a submodule starts detached), edit, run that library's gates and `./s t` here, commit and push in that repo by its rules. Then here: `git add libs/<repo>` and commit the new pin.
- **Several PCs and vendors at once.** Read [Working across PCs](#working-across-pcs) below.
- **Move each library to its current remote default branch.** `./s u`, then `./s t`; commit the pins when green.
- **What git keeps in `Assets/`.** `.gitignore` is an allowlist: only `Assets/Studio`, `Assets/Settings` and the input actions. Imported samples, built demo scenes, `Tl Generated` (tl writes it on every load), and what tests leave behind are derived and stay out. Add a folder to the allowlist only when it is real studio content.

## Decisions

| Decision | Why |
|---|---|
| Submodules plus `file:` paths, not Git URLs or copies | edits are live across libraries; each library keeps its own history, issues and releases; the `sa` repo uses the same shape |
| studio and bond are public | a fresh clone reads them without access; each library's visibility is the owner's call |
| Generated demo content is not committed | sample copies drift from the libraries and rebuilt scenes churn; one command rebuilds them from the current code |
| No `com.unity.ugui` | with it installed, UI Toolkit HUDs drew no text in a batch render while every test stayed green (field notes) |
| Unity 7000.0.0a22 | every library was verified on it; a23 is a separate move |
| Entities 7.0.0 and Burst 2.0.0 | sv (`com.sv.unity.v4` and the columns packages), bond and Unity Physics ask for them; libraries that declare Entities 6.7.0 compile and pass on them here |
| `com.tl.unity` is in `testables`, against sv's `docs/UNITY.md` | sv's doc warns that com.tl.unity's test assemblies register kinds twice in a game that installs sv. Studio's job is to run every library's tests together, and `./s t` passes with it: com.tl.unity leaves its own test-fixture kinds out when the project passes tl's 64-kind cap, and skips the tests that need them (see Kinds below) |
| sv's columns packages are installed though studio's scenes use `com.sv.unity.v4` | they bring the sv > Arena sample and their tests to `./s t`. Their editor hook (`ColumnsWeaveGuide`) sets tl.unity's **Chain…** button, live param values and export param source, so **Chain…** on a tl clip lists only packs on a `ColumnsWorldAuthoring` in the open scenes; in bond's playgrounds and the showcase it says "No sv pack in the open scenes" |
| `./s g` installs Unity but never accepts its licence | the person installing reads and accepts Unity's terms; scripts and agents never answer for them |
| The showcase only shows, it changes no library | glue lives in the host; a gap the showcase finds is fixed in the library that owns it |

## Known warnings (in the libraries, shown because `file:` installs show them)

`./s c` compiles every assembly from scratch (it deletes `Library/Bee` first), so its count is real. None are known: the last one, tl's `TLGEN114` on `Health.Max` (tl#699), was fixed by tl#700 on 2026-12-06, and the studio Unity gates of 2026-12-08 and 2026-12-09 compiled with 0 warnings. A new warning gets a row here and an issue in its library.

## GPU-only tests

Every EditMode and PlayMode test passes in `./s t` (2026-12-09 gate `tlland2`: EditMode 956 of 1064, PlayMode 412 of 421, 0 failed). Tests that need a GPU skip or are inconclusive there, because `./s t` runs with `-nographics`. To run them, use a batch run with graphics: `Unity -batchmode -force-vulkan -projectPath . -runTests -testPlatform PlayMode -testFilter <name>`, with no `-nographics`. Example: `ClipSwitcherTests.OnAGpuTheMannequinsSkinMovesWhileTheTimelinePlays`, which reads SA's skin matrices twice and passes on an RTX 3060.

## Timeline kind limit

With every package in `testables`, Unity reported 85 kinds including 42 test-only kinds from com.tl.unity. Tl's kind mask is 64 bits. com.tl.unity then leaves its own test-fixture kinds out of the timeline kinds (the Console says so once), and the com.tl.unity tests that need them are skipped here; they run in tl.unity's own project. All other tests run. Lifting the cap is tl.unity#75's other option and an owner decision (it changes `KindMask`).

## Working across PCs

GitHub branches are the only hand-over between PCs. Never copy files between them.

| Machine | Reach it | What runs there |
|---|---|---|
| `os` (Linux, the main desk) | local | Claude Code, Codex, Antigravity `agy` |
| `win-admin-9cc38064` (Windows, Ryzen 5 8500G) | `hc exec --on win-admin-9cc38064 '<cmd>'` from `os` | Claude Code, `agy`, Codex, dotnet, git, gh. Repos are in `C:\Users\It\GitHub` |
| `llm` (NixOS, RTX 3060) | `ssh llm` from Windows, `ssh fahim@192.168.68.104` from `os` | Unity gates, CI runners and benchmarks only; no agents |

Hand a task to an agent from `os` with herdr-core. `claude` works in place of `agy`; drop `--on` for `os` itself:

```sh
hc run --on win-admin-9cc38064 --name t707 --cwd 'C:\Users\It\GitHub\tl' --bg -- agy --model gemini-pro-orchestrator-neon --effort max --dangerously-skip-permissions -i "$(cat task.md)"
hc wait win-admin-9cc38064/t707
hc read win-admin-9cc38064/t707
```

Rules every agent follows:

- One branch and one worktree per task, named `<agent>/<issue>-<topic>`. Push the branch; never `--force` or `--force-with-lease`.
- No code comments, zero warnings, never hand-edit `.meta`, `.asset`, `.prefab`, `.unity` or `.anim`.
- tl and sv land through pull requests after green CI and a clean review. bond, studio, Gi, needle-cs and humanoid-clips take direct pushes to main or master after the same checks.
- A reviewer from a different vendor than the writer reviews each change.
- Releases, tags, licences, money and making anything public wait for the owner.

Unity gate on llm, with the reviewed 40-character SHA. Append `libs/tl=LIBRARY_SHA` inside the quotes to test a library commit:

```sh
ssh llm 'bash -s -- studio-4 STUDIO_SHA' < eng/llm/gate.sh
```

It uses the `ci` container with its home in `~/ci-home`, takes the machine lock and refuses to start beside a runner job. It prints its run folder, `~/ci-home/gate-<name>.<suffix>`: report that path. Commit the `.meta` files it generates (`scp llm:ci-home/gate-<name>.<suffix>/meta/<path> <dest>`). `S_TEST_FILTER` and `S_TEST_PLATFORM` narrow a run for diagnosis; report a full gate with both unset. `UNITY` selects another Editor in the container.

tl benchmark A/B on llm. It runs KindShape five times on both refs, entity and pure domains; more arguments replace the default shape:

```sh
ssh llm 'bash -s' -- main codex/706-restore-tables < eng/llm/ab.sh
```

## Rules for a library change

Every core is plain .NET 10 and netstandard2.1 with no Unity; the Unity packages are thin adapters. In this order, a change must be:

1. **Exact.** Same inputs give the same bits on .NET JIT, NativeAOT, Mono, IL2CPP and Burst, and a rewind gives the state a straight run gives. A pinned hash, digest, ABI or format version moves only with its reason, old to new. A new snapshot or wire format still reads the old one.
2. **Fast and lean.** A feature a game does not use costs nothing. Warm frames allocate 0 managed bytes and no surprise native memory. Measure A and B as alternating process pairs on one pinned core, report paired medians and instructions, and measure the path that does *not* use the feature.
3. **Pleasant.** A designer can author, scrub, rewind and replay without reading code, and errors say how to fix them in plain words.

- One small patch per idea, on a stated commit, with tests that fail before it. No prebuilt binaries: name the repo script that rebuilds them.
- Burst rejects `typeof`, so `MemoryMarshal.AsBytes`, `Cast` and `Read` and `BinaryPrimitives` cannot appear in Burst paths. Create ECS lookups in `OnCreate`, not `OnUpdate`.
- sv ships a copy of tl's `unity/com.tl.unity/Tl.Unity.Generate.Plain/Tl.Gen.Plain.dll`: a tl API change needs an sv sync. Generator output and public signatures are API.
- No `DateTime`, no unseeded `Random`, no locks and no reordered float maths on warm paths. `Vector128` and `Vector256` need a scalar fallback with identical bits.
- Respect each repo's size budget (tl: `benchmarks/source_budget.py`).

Build, test and speed commands are in each library's own `AGENTS.md`; `./s n` runs them all here.

## Still open

- **tl performance work from the old main:** the library assembly and playback image patch predates tl#704's storage. Port it piece by piece; never replace `KindTable.cs` or `PlaybackModel.cs` wholesale.
- **Grounded ragdoll recovery:** The `exp/grounded-recovery` branch in `libs/sa` has `GroundedRecoveryAnchor.TryFit` ready. Wiring it into the reactions demo waits for a get-up clip from the owner.
