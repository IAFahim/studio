# studio: agent guide

## Start here (mandatory)

1. `git -C <clone of IAFahim/unity-cli-skill> pull --ff-only`, then read `skills/unity-cli-field-notes/SKILL.md` top to bottom. Owner rules 1-23 apply here.
2. Read this file and `README.md`. Before you change a library under `libs/`, read that library's own `AGENTS.md`: its rules and gates apply to the change.

Hard rules that bite here:

- Decide, do not ask (15). Own the issues (17), in the repo of the library they are about.
- Libraries never reference each other (19). This project is a host: it may join them, they never learn about it.
- One Unity process at a time (6): `mkdir /home/os/GitHub/_work/unity.lock` before Unity runs, `rmdir` after.
- Never hand-edit Unity-serialized files (8). Zero warnings from our code (22): `Assets/Studio` has none; the libraries' own warnings are listed below.
- Unity 7000.0.0a22. 7000.0.0a23 exists; moving to it is its own step, done when no other session is running Unity, because every script on the machine picks the newest editor.

## What this is

One Unity project that holds every library of the stack, so they are built, tested and shown together.

- **Libraries** are git submodules in `libs/`, each on a commit of its own `main`. `Packages/manifest.json` installs them with relative `file:` paths, so an edit in `libs/<repo>` is seen at once by every other library, demo and test here.
- **Every library package is in `testables`.** `./s t` runs all their tests in one Editor: that is the proof the libraries work together.
- **Demos** come from the libraries: their package samples and bond's playground builders. One is studio's own: *Studio > Build Motion Matching Demo* (`Assets/Studio/MotionMatching`, assemblies `Studio.MotionMatching` and `Studio.MotionMatching.Editor`) puts a Humanoid Clips mannequin on SA's layered motion matching, driven by a Walk Program asset, into `Assets/Motion Matching Demo` (derived, not committed). *Studio > Demos* lists them; *Set Up All Demos* (or `./s d`) imports and builds them.
- **The showcase** is the one scene that runs every library together. `Assets/Studio/Showcase` holds its glue: `StudioShowcase` steps bond's sv Lego session and copies live numbers from tl, Gi, bond and sv into one `StudioShowcaseData` singleton, and a tl.unity.ui panel (`Studio Showcase.uxml`) shows it. *Studio > Build Showcase* writes the scene into `Assets/Showcase` (derived, not committed); `./s d` builds it last. `Studio.Showcase.Tests` (PlayMode) proves every library moves and the panel draws its numbers, with or without `-nographics`.

Who uses it:

- The owner and designers: `./s o`, then pick a demo in the Studio window and press Play.
- People being shown the stack: the one line in the README, `git clone https://github.com/IAFahim/studio.git && cd studio && ./s g`. It checks git can read every library, gets them, installs the pinned Unity with the Unity command line tool (`unity install <version> --changeset <cs>`) when it is missing, builds the demos and opens the showcase.
- Agents and programmers: edit a library in `libs/`, run `./s t`, push the library, then commit the new pin here.

## Libraries

| Library | Folder | Packages | Job |
|---|---|---|---|
| tl | `libs/tl` | `com.tl.pack.clock`, `.force`, `.influence`, `.inventory`, `.motion`, `.stats` | time: timelines, kinds, packs |
| tl.unity | `libs/tl.unity` | `com.tl.unity` | the Unity host for tl |
| tl.unity.ui | `libs/tl.unity.ui` | `com.tl.ui`, `com.tl.unity.ui` | UI Toolkit screens driven by tl timelines |
| sv | `libs/sv` | `com.sv.engine`, `com.sv.unity.v4`, `com.sv.columns`, `com.sv.columns.entities` | state: stats, events, rules |
| grid-influence (Gi) | `libs/grid-influence` | `com.gi.entities` | space: influence fields |
| sa-motion | `libs/sa-motion` | `com.sa.motion.unity`, `com.sa.unity.ik`, `com.sa.unity.reactions`, `com.sa.unity.tl`, `com.sa.unity.layers` | animation: IK, reactions, SA Timeline clips, and motion matching with eight animation layers (`com.sa.unity.layers`, whose `PostAnimBridgeSystem` also reads the Look At Weight, Reaction Drive, Event Marker, Motion Control and Motion Warp clips) |
| com.sa.unity | `libs/com.sa.unity` | `com.sa.unity` | animation: skeletal playback and skinning |
| bond | `libs/bond` | `com.bond.unity` | glue: commands, rules, and the playgrounds that join the others |
| studio | `Assets/Studio` | `Studio.Editor` (editor only), `Studio.Showcase`, `Studio.Showcase.Tests` | host: lists, imports and builds the demos; the showcase glue (the host may reference every library; libraries never reference each other) |

`libs/tl.unity` has submodules of its own (`external/`); its Unity package does not need them, so `./s i` does not fetch them.

## How work flows

- **Change a library.** `cd libs/<repo>`, `git switch main` (a submodule starts detached), edit, run that library's gates and `./s t` here, commit and push in that repo by its rules. Then here: `git add libs/<repo>` and commit the new pin.
- **Several PCs and vendors at once.** Read `docs/multi-pc.md`: how to hand a task to an agent on another PC, the rules every agent follows, and how to run the Unity gate and benchmarks on the llm PC with `eng/llm/gate.sh` and `eng/llm/ab.sh`.
- **Move every library to its latest main.** `./s u`, then `./s t`; commit the pins when green.
- **What git keeps in `Assets/`.** `.gitignore` is an allowlist: only `Assets/Studio`, `Assets/Settings` and the input actions. Imported samples, built demo scenes, `Tl Generated` (tl writes it on every load), and what tests leave behind are derived and stay out. Add a folder to the allowlist only when it is real studio content.

## Decisions

| Decision | Why |
|---|---|
| Submodules plus `file:` paths, not Git URLs or copies | edits are live across libraries; each library keeps its own history, issues and releases; the `sa` repo uses the same shape |
| The repo is private | `bond` is private; making either public is the owner's call |
| Generated demo content is not committed | sample copies drift from the libraries and rebuilt scenes churn; one command rebuilds them from the current code |
| No `com.unity.ugui` | with it installed, UI Toolkit HUDs drew no text in a batch render while every test stayed green (field notes) |
| Unity 7000.0.0a22 | every library was verified on it; a23 is a separate move |
| Entities 7.0.0 and Burst 2.0.0 | sv's columns ask for them; libraries that declare Entities 6.7.0 compile and pass on them here |
| `./s g` installs Unity but never accepts its licence | the person installing reads and accepts Unity's terms; scripts and agents never answer for them |
| The showcase only shows, it changes no library | glue lives in the host; a gap the showcase finds is fixed in the library that owns it |

## Known warnings (in the libraries, shown because `file:` installs show them)

`./s c` compiles every assembly from scratch (it deletes `Library/Bee` first), so these counts are real. Each row has an issue in its library.

| Library | Count | What | Issue |
|---|---|---|---|
| tl (Stats pack) | 1 | `TLGEN114` on `Health.Max`: wire it or remove it is an open owner decision. `#pragma warning disable` does not silence it in Unity. | tl#699 |

Every other library, the imported samples and the studio's own code: 0.

## GPU-only tests

Every EditMode and PlayMode test passes in `./s t` (2026-12-05: EditMode 719 of 777, PlayMode 270 of 279, 0 failed). Tests that need a GPU skip or are inconclusive there, because `./s t` runs with `-nographics`. To run them, use a batch run with graphics: `Unity -batchmode -force-vulkan -projectPath . -runTests -testPlatform PlayMode -testFilter <name>`, with no `-nographics`. Example: `ClipSwitcherTests.OnAGpuTheMannequinsSkinMovesWhileTheTimelinePlays`, which reads SA's skin matrices twice and passes on an RTX 3060.

## Kinds: 65 here, Tl allows 64

With every package in `testables`, this project has 65 tl kinds: 23 real, 37 from com.tl.unity's own test fixtures, 5 from sv's tl test glue. Tl's kind mask is 64 bits. com.tl.unity then leaves its own test-fixture kinds out of the timeline kinds (the Console says so once), and the com.tl.unity tests that need them are skipped here; they run in tl.unity's own project. All other tests run. Lifting the cap is tl.unity#75's other option and an owner decision (it changes `KindMask`).
