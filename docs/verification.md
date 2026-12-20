# Studio verification

Use the [designer guide](designer-guide.md) for things to try in Play mode. Use [the queue instructions](multi-pc.md#unity-gate-in-github-actions) to reproduce a test run on a licensed PC.

The project pins Unity 7000.0.0a22, Entities 7.0.0 and Burst 2.0.0. NeedleDemo is a separate Unity project. The Studio Git tree records the exact submodule commits. Run `./s pins` before comparing a checkout with a CI artifact.

## Input Lab

The [inp pin](https://github.com/IAFahim/inp/commit/2e535bbd1091a48eb84e5b00a62e04bd5f7f68b8) passed 58 standalone tests, 14 Unity EditMode tests and three Input Lab PlayMode tests on Windows. The [recorded squad](https://github.com/IAFahim/studio/releases/download/media/input-lab-v1.png) shows the result after a fighter performs a two-hit move, control switches to the squad and all 100 units receive both hits.

1. Run `./s i`. Build the scene with **Studio > Build Input Lab** or run `./s d` for all demos. Stop the Editor before running a batch check.
2. Run `S_TEST_FILTER='Inp.UnityHost.Tests;Inp.Timeline.Tests;Studio.Showcase.Tests.InputLabTests' ./s t`. Look for the designer timing cases in EditMode and the virtual gamepad, block and squad cases in PlayMode. The full `./s ci` gate requires the starter and all three scene tests.
3. Run `dotnet run --project libs/inp/samples/Studio -c Release` to verify a late correction and replay through Bond, sv and tl without launching Unity.
4. Run `STUDIO_PREVIEW_ONLY='Input Lab' ./s p` for a five-second recording. On this Windows machine Unity's Direct3D 11 Game view capture crashed in batch mode. The Vulkan recording passed. This choice applies only to the recorder.

The [benchmarks](https://github.com/IAFahim/inp/blob/main/docs/benchmarks.md) cover 1,024 simulated seats and compare shared and independent histories. They exclude network transit and the rest of a game frame. Local pairing tests use virtual devices.

## Integrated result on the earlier library pins

[Studio b29e0fb](https://github.com/IAFahim/studio/commit/b29e0fbec927cc29627e0e16c100fd779e6e83b6) compiled cleanly on both PCs. Both built the demos and ran the same 1,725 EditMode and PlayMode tests. The 300-frame Bond replay produced the same digest on both PCs. The PlayMode logs had no warnings about creating type handles during updates.

| Run | Headless EditMode and PlayMode | Graphics EditMode and PlayMode | Result after matching each full case name within its mode |
|---|---|---|---|
| [Windows, RTX 3060](https://github.com/IAFahim/studio/actions/runs/50600476107) | 1,133 and 459 passed | 68 and 9 passed | 1,668 passed, 57 skipped, zero failed. The job passed. |
| [Linux, Mesa llvmpipe](https://github.com/IAFahim/studio/actions/runs/50600478017) | 1,133 and 459 passed | 7 and 9 passed, 61 skipped | 1,607 passed, 118 skipped, zero failed. The graphics job failed because required compute cases skipped. |

One parameterized SA case ran in both phases and counts once. All 61 SA cases skipped on Linux passed on Windows. The Linux Editor requested Vulkan, reported `Vulkan detection: 0` and created an OpenGL Core device. The SA tests reject this path because compute readback can return stale data. Linux Vulkan coverage remains unverified. See [runner selection](multi-pc.md#unity-gate-in-github-actions).

Both machines skipped 57 cases. Of these, 38 need additional test-only Timeline kinds. The others include optional assets, recording utilities and explicit performance tests. Four entries have no explanation in the XML. Run the dedicated Timeline project to exercise its test-only kinds.

## Evidence from the integration runs

Each row identifies the configuration it covers. Different runs have different package revisions, filters and graphics devices. The counts overlap.

| Run | Evidence |
|---|---|
| [Windows integration](https://github.com/IAFahim/studio/actions/runs/50583211580) | Clean compilation with zero warnings, sample import and demo builds. EditMode passed 1,121 with 123 skipped. PlayMode passed 457 with 11 skipped. No failures or inconclusive cases. This run included the Gi overlay candidate and the SA crowd builder. |
| [Linux camera tests](https://github.com/IAFahim/studio/actions/runs/50581254726) | All six targeted graphics tests passed, including Clip Switcher, the layered skin palette, the Bond playground, Crowd, Strike and Force. Unity used software OpenGL. The headless phase had two failures in older physics fixtures, both resolved in the Windows integration run. |
| [Windows candidate](https://github.com/IAFahim/studio/actions/runs/50584766911) | 1,129 EditMode and 453 PlayMode tests passed with 133 skips. The world-specific shape diagnostics, balance teardown and retreat tests passed. Direct3D 11 used an RTX 3060. Search startup interrupted Showcase capture. UI text in the Bond and Clip Switcher camera panels was missing or malformed, so these frames are excluded from the guide. |
| [Linux candidate](https://github.com/IAFahim/studio/actions/runs/50583970621) | 1,122 EditMode and 453 PlayMode tests passed with 133 skips. Unity saved the upgraded demo settings. Search startup interrupted the first camera here too. The Linux HUDs revealed overlapping Bond rows and low contrast in Clip Switcher. |
| [Stealth and crowd](https://github.com/IAFahim/studio/actions/runs/50585898889) | All 17 Stealth EditMode cases passed. Unity saved a moving Sight sensor and preserved the Noise binding. The SA camera captured 101 rigs. The Gi overlay was still unverified in this run. |
| [Linux scene captures](https://github.com/IAFahim/studio/actions/runs/50587536135) | All five scenes entered Play mode and produced camera frames, including Showcase after the startup fix. Manual review found missing glyphs in batch UI Toolkit panels. A successful capture alone does not verify the labels. |
| [Panel warm-up](https://github.com/IAFahim/studio/actions/runs/50588610906) | Waiting 25 frames and starting with Clip Switcher still yielded incomplete text on the batch renderer. The Bond command rows have [a PlayMode layout test](https://github.com/IAFahim/bond/pull/76). The [Clip Switcher label colors](https://github.com/IAFahim/sa-motion/pull/35) are set explicitly. Check the text in a desktop Game view. |
| [Readable Linux UI](https://github.com/IAFahim/studio/actions/runs/50590368413) | OpenGL Core under Xvfb with one job worker produced five camera images. The Showcase, Bond and Clip Switcher panels all passed visual inspection. Only Linux scene screenshots use these settings. |
| [Gi Game view comparison](https://github.com/IAFahim/studio/actions/runs/50588045579) | The first version of the [overlay fix](https://github.com/IAFahim/grid-influence/pull/203) reported 12 Crowd tiles and four Stealth tiles. A standalone camera render showed zero foreground pixels in both scenes. The [live camera check](https://github.com/IAFahim/studio/actions/runs/50589584722) also failed, as did [late submission of the mesh](https://github.com/IAFahim/studio/actions/runs/50591346627). |
| [Gi visible and hidden](https://github.com/IAFahim/studio/actions/runs/50593403900) | Submitting reusable meshes before camera culling passed all five geometry tests and produced 1,061,274 foreground pixels for Crowd and 566,840 for Stealth. The disabled Crowd control had zero. The probe logged camera callbacks. No diagnostic logging is needed in the package. |
| [Windows headless](https://github.com/IAFahim/studio/actions/runs/50590419968) | A clean checkout of `68a4344` compiled with zero warnings. 1,131 EditMode and 453 PlayMode cases passed with 133 skips and zero failures. |
| [Windows GPU](https://github.com/IAFahim/studio/actions/runs/50588154052) | On the RTX 3060 the first full graphics selection reported three EditMode failures. The [next run](https://github.com/IAFahim/studio/actions/runs/50591069274) passed both animation failures, both new leaf tests and all nine graphics PlayMode cases. The Timeline PNG comparison still failed. |
| [Showcase field](https://github.com/IAFahim/studio/actions/runs/50595279540) | The Linux camera run captured all five demos. The Showcase field is visible behind the followers. The three live panels in Showcase, Bond and Clip Switcher have readable text. |
| [Windows ECS and graphics](https://github.com/IAFahim/studio/actions/runs/50594862450) | Headless EditMode passed 1,133 and PlayMode passed 459. Graphics passed 67 of 68 EditMode and all nine PlayMode cases. The first recording still had different pixels on the two runs. Counting each test name once per mode gives 1,667 passes, 57 skips and one failure. |
| [Physics handles](https://github.com/IAFahim/studio/actions/runs/50596575088) | The Linux PlayMode test for authored bodies, characters and vehicles passed. It exercises setup, stepping, pause, resume and removal. Neither system produced a type handle creation warning. |
| [Recorder on Linux](https://github.com/IAFahim/studio/actions/runs/50599434563) and [Windows](https://github.com/IAFahim/studio/actions/runs/50599436430) | Clean builds and consecutive recordings passed on both PCs. A completed recorder could reset its successor's clock during deferred destruction. [Timeline #98](https://github.com/IAFahim/tl.unity/pull/98) removes the old reset callback. Each PC separately reproduced six 320 by 180 images byte for byte with ten ticks between samples. Each image had to show the actor. |
| [Needle movement](https://github.com/IAFahim/studio/actions/runs/50587885780) | Direct3D 11 on an RTX 3060. For `move to 10, 8`, the squad stayed at X 0 and Z −2 with speed zero. At 7.5 it reached X 9.994 and Z 7.994. The guide shows both frames. |
| [Needle Unity](https://github.com/IAFahim/needle-cs/actions/runs/50584657069) | The [binding and reload change](https://github.com/IAFahim/needle-cs/pull/197) passed 36 fresh-install tests, 63 EditMode tests, eight PlayMode tests and the Editor benchmark. Both IL2CPP and CoreCLR player benchmarks ran. |

The recorder test renders a scene-local cube at the streamed actor’s ECS position. The combined project omits the test-only Force kind to fit the Timeline registry. This check validates image and clock consistency within each platform. Use the dedicated Timeline project to verify authored displacement and the Studio Force sample to try the actual pack.

The Windows integration log reports `burst=True`, 11 workers and zero warm calling-thread managed bytes for 200 measured steps with 10,000 and 100,000 dancers. The Bond smoke test advanced 300 frames, reproduced its digest on replay and reported Burst enabled. These checks cover the measured code paths. Worker allocations, standalone hardware frame times and peak GPU memory need their own measurements.

In that Windows run, 67 EditMode and nine PlayMode cases requested graphics. Another 38 EditMode cases require test-only Tl kinds that exceed this combined project’s kind limit. Other skips include optional assets, benchmarks and recording tools. The missing Timeline Unit demo caused one PlayMode skip. Studio now builds it and requires the low-health retreat and rewind test. For graphics, run `./s graphics` and inspect both the headless and graphics XML files. For the test-only kinds, run the Tl Unity project separately.

## Performance comparisons

[Timeline playback](https://github.com/IAFahim/tl.unity/pull/99) refreshes cached handles and clears event buffers in a parallel Burst chunk job. Empty request sets skip sorting and map creation. The Windows PlayMode log went from [13 warnings about creating handles during `TimelineAdvanceSystem.OnUpdate`](https://github.com/IAFahim/studio/actions/runs/50591069274) to [zero](https://github.com/IAFahim/studio/actions/runs/50594862450). The same runs measured 172.7 and 151.0 ns per entity at 10,000 dancers, then 171.8 and 147.5 ns at 100,000. This puts the second run at 1.51 and 14.75 ms per simulation step. Other package changes and machine load varied between runs. A single 14.75 ms simulation step leaves under two milliseconds of a 60 Hz frame for all other work.

For the [4,096-unit Bond integration test](https://github.com/IAFahim/bond/blob/156449bc511a88c15611f4f651eb79f6f12d8dd2/tests/Bond.Integration.Tests/SynergyFrameTests.cs), the previous library set at Studio `1645142` and the updated set before the final Unity adapter changes produced the same state and 65,536 rule firings. Both replayed 30 steps and recorded zero warm managed bytes on the calling thread. Ten alternating .NET Release runs, each with 300 warm-up and 240 measured steps, gave medians of 161.50 and 161.85 µs per simulation step. The difference is within the observed run-to-run variation. This test exercises Bond, sv, tl, Gi and SA outside Unity.

The [Needle Editor benchmark](https://github.com/IAFahim/needle-cs/actions/runs/50584657069/job/156085213113) used 40 requests and four threads. The main thread spent 5.50 µs per request at the median and 8.82 µs at the 99th percentile, with zero managed bytes. Engine processing took 28.11 ms at the median and 59.01 ms at the 99th percentile. Keep inference asynchronous when designing input feedback.

The balance controller’s previous adapter created a temporary rig list and copied a body buffer on each warm update for one rig. Replaying 60 updates in the same mocked ECS fixture counted 120 temporary collection calls before [the fix](https://github.com/IAFahim/sa-motion/pull/34) and zero afterward. That counter only covers these two adapter calls. Pose sampling still uses native temporary storage.

The walk clock now skips whole cycles, bounding catch-up by the number of authored steps. The real Studio job is a parallel Burst `IJobEntity`. A local AVX2 comparison of one million ordered Gi fused reads gave medians of 2.48 ms before and 2.50 ms after the compatibility work across three trials. This gives no evidence for a speedup. Keep the optional path off until its workload has been profiled.

An isolated Walk Program comparison ran the old and bounded clock loops in alternating order ten times on the same PC. It used .NET 11 Release, Unity a22 Mathematics and a test double for the step buffer. At 1/60 second per update the median cost rose from 2.69 to 4.71 ns. At 1 second it rose from 3.55 to 8.09 ns. At 60 seconds it fell from 66.02 to 13.56 ns. At one hour it fell from 3,921.15 to 13.46 ns. Both loops recorded zero managed bytes during the measured iterations. The new loop handles broken step durations and large time jumps at a small cost on ordinary updates. These measurements exclude Burst, scheduling and rendering.

| Windows Editor run | 10,000 dancers | 100,000 dancers |
|---|---:|---:|
| [Earlier combined revision](https://github.com/IAFahim/studio/actions/runs/50580716566) | 219.4 ns/entity | 169.8 ns/entity |
| [Physics fixture rerun](https://github.com/IAFahim/studio/actions/runs/50583211580) | 195.4 ns/entity | 170.4 ns/entity |
| [Shape and balance revision](https://github.com/IAFahim/studio/actions/runs/50584766911) | 172.3 ns/entity | 170.8 ns/entity |
| [Full graphics selection, headless phase](https://github.com/IAFahim/studio/actions/runs/50588154052) | 173.1 ns/entity | 210.1 ns/entity |
| [Pinned headless run](https://github.com/IAFahim/studio/actions/runs/50590419968) | 178.9 ns/entity | 169.0 ns/entity |
| [Skin and recorder run](https://github.com/IAFahim/studio/actions/runs/50591069274) | 172.7 ns/entity | 171.8 ns/entity |
| [Cached Timeline handles](https://github.com/IAFahim/studio/actions/runs/50594862450) | 151.0 ns/entity | 147.5 ns/entity |
| [All library pins](https://github.com/IAFahim/studio/actions/runs/50600476107) | 151.7 ns/entity | 145.9 ns/entity |

The 100k simulation step took 14.59 to 21.01 ms by itself across these runs. These shared-runner measurements include different library changes. They cannot isolate the effect of one change or predict game FPS.

The [Linux run with the same pins](https://github.com/IAFahim/studio/actions/runs/50600478017) measured 144.7 and 146.2 ns per entity at 10,000 and 100,000 dancers. Both PCs ran 200 steps with Burst, 11 workers and zero warm managed bytes on the calling thread.

## What the library checks cover

| Area | Evidence and boundary |
|---|---|
| Timelines and HUDs | [Tl pack guards](https://github.com/IAFahim/tl/pull/739) restrict adapters to projects with the host. [Force playback](https://github.com/IAFahim/tl.unity/pull/89) and [Stats and Bag views](https://github.com/IAFahim/tl.unity.ui/pull/6) have their own authoring paths. The host runs the Walk Program clock in a Burst job. |
| State and rules | [sv preserves explicit render clocks](https://github.com/IAFahim/sv/pull/165) when a timeline loads. [Bond registers the Lego ECS world](https://github.com/IAFahim/bond/pull/71). The [physics rewind fixture](https://github.com/IAFahim/bond/pull/75) starts from the first valid frame and checks that the replay reaches the same height. |
| Fields | [Gi Sense](https://github.com/IAFahim/grid-influence/pull/210) compiled natively on a22 and a23. The probe compared 1,025 boundary and partial-vector samples. The optional Splat and Sense paths still require explicit opt-in. |
| Animation | [Leg IK and collider teardown](https://github.com/IAFahim/sa-motion/pull/32) use world-local state. The [SA crowd](https://github.com/IAFahim/com.sa.unity/pull/25) uses Humanoid Clips. Shape physical synchronization schedules a serial Burst chunk job because chunks reuse per-world scratch. |
| Physics | [py](https://github.com/IAFahim/py/pull/92) retires simulation state and body mappings when the authoring settings or owner change. Its fixed step remains synchronous. The [character and vehicle systems](https://github.com/IAFahim/py/pull/94) now cache their entity handles and refresh them after spawns and removals. |
| Inference | Needle’s typed-command and optional voice features have separate model files. The Inspector and tool listeners use managed Unity objects. Verify scene actions and model output separately from Burst kernel benchmarks. |

Local .NET checks used an in-process xUnit runner. The py runs had 527 passing core tests, 525 for the .NET Standard variant, 173 character, 123 vehicle and 49 Unity-adapter tests. Bond had 164 passing integration tests. The local Needle suite ran 1,506 cases with one skip and no failures. Its local scalar run timed out. The scalar golden-logit check passed locally. The full [hosted CI run](https://github.com/IAFahim/needle-cs/actions/runs/50584657063) then passed, including the Linux scalar and poisoned scratch checks.

## Independence and managed code

Run the command below after initializing every Studio library.

```sh
python3 eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt
```

The [review file](../eng/unity-package-review.txt) identifies the cross-library adapters, four conditional references and six managed ECS systems in the candidate. All 23 file packages are in `testables`. The source audit covers 178 assemblies and found no unguarded assembly dependencies. It cannot establish whether arbitrary package version combinations resolve. The py assemblies were compiled with the optional providers absent, with Entities alone and with Physics enabled. Bond’s Timeline bridge compiled with and without the Motion pack.

Rendering and diagnostics still own managed data. SA skinning, the two shared-family systems and the Shape skin palette manage graphics resources or stage work for jobs. Shape Timeline keeps a warning set and a managed callback. Balance Control keeps per-rig controller state. Keep these boundaries in mind when measuring Burst coverage. A job can run as native code while its host system remains managed.
