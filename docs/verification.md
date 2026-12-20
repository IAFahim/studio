# Studio verification

Use the [designer guide](designer-guide.md) for things to try in Play mode. Use [the queue instructions](multi-pc.md#unity-gate-in-github-actions) to reproduce a test run on a licensed PC.

The project pins Unity 7000.0.0a22, Entities 7.0.0 and Burst 2.0.0. NeedleDemo is a separate Unity project. The Studio Git tree records the exact submodule commits. Run `./s pins` before comparing a checkout with a CI artifact.

## Evidence from the integration runs

Each row identifies the configuration it covers. Different runs have different package revisions, filters and graphics devices. The counts overlap.

| Run | Evidence |
|---|---|
| [Windows integration](https://github.com/IAFahim/studio/actions/runs/50583211580) | Clean compilation with zero warnings, sample import and demo builds. EditMode passed 1,121 with 123 skipped. PlayMode passed 457 with 11 skipped. No failures or inconclusive cases. This run included the Gi overlay candidate and the SA crowd builder. |
| [Linux camera tests](https://github.com/IAFahim/studio/actions/runs/50581254726) | All six targeted graphics tests passed, including Clip Switcher, the layered skin palette, the Bond playground, Crowd, Strike and Force. Unity used software OpenGL. The headless phase had two failures in older physics fixtures, both resolved in the Windows integration run. |
| [Needle Unity](https://github.com/IAFahim/needle-cs/actions/runs/50584657069) | The [binding and reload change](https://github.com/IAFahim/needle-cs/pull/197) passed 36 fresh-install tests, 63 EditMode tests, eight PlayMode tests and the Editor benchmark. Both IL2CPP and CoreCLR player benchmarks ran. |

The Windows integration log reports `burst=True`, 11 workers and zero warm calling-thread managed bytes for 200 measured steps with 10,000 and 100,000 dancers. The Bond smoke test advanced 300 frames, reproduced its digest on replay and reported Burst enabled. These checks cover the measured code paths. Worker allocations, standalone hardware frame times and peak GPU memory need their own measurements.

In that Windows run, 67 EditMode and nine PlayMode cases requested graphics. Another 38 EditMode cases require test-only Tl kinds that exceed this combined project’s kind limit. Other skips include optional assets, benchmarks and recording tools. The missing Timeline Unit demo caused one PlayMode skip. Studio now builds it and requires the low-health retreat and rewind test. For graphics, run `./s graphics` and inspect both the headless and graphics XML files. For the test-only kinds, run the Tl Unity project separately.

## What the library checks cover

| Area | Evidence and boundary |
|---|---|
| Timelines and HUDs | [Tl pack guards](https://github.com/IAFahim/tl/pull/739) restrict adapters to projects with the host. [Force playback](https://github.com/IAFahim/tl.unity/pull/89) and [Stats and Bag views](https://github.com/IAFahim/tl.unity.ui/pull/6) have their own authoring paths. The host runs the Walk Program clock in a Burst job. |
| State and rules | [sv preserves explicit render clocks](https://github.com/IAFahim/sv/pull/165) when a timeline loads. [Bond registers the Lego ECS world](https://github.com/IAFahim/bond/pull/71). The [physics rewind fixture](https://github.com/IAFahim/bond/pull/75) starts from the first valid frame and checks that the replay reaches the same height. |
| Fields | [Gi Sense](https://github.com/IAFahim/grid-influence/pull/210) compiled natively on a22 and a23. The probe compared 1,025 boundary and partial-vector samples. The optional Splat and Sense paths still require explicit opt-in. |
| Animation | [Leg IK and collider teardown](https://github.com/IAFahim/sa-motion/pull/32) use world-local state. The [SA crowd](https://github.com/IAFahim/com.sa.unity/pull/25) uses Humanoid Clips. Shape physical synchronization schedules a serial Burst chunk job because chunks reuse per-world scratch. |
| Physics | [py](https://github.com/IAFahim/py/pull/92) retires simulation state and body mappings when the authoring settings or owner change. Its fixed step remains synchronous. The character and vehicle adapters share that simulation. |
| Inference | Needle’s typed-command and optional voice features have separate model files. The Inspector and tool listeners use managed Unity objects. Verify scene actions and model output separately from Burst kernel benchmarks. |

Local .NET checks used an in-process xUnit runner. The py runs had 527 passing core tests, 525 for the .NET Standard variant, 173 character, 123 vehicle and 49 Unity-adapter tests. Bond had 164 passing integration tests. The local Needle suite ran 1,506 cases with one skip and no failures. Its full local scalar run timed out. The scalar golden-logit check passed.

## Independence and managed code

Run the command below after initializing every Studio library.

```sh
python3 eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt
```

The [review file](../eng/unity-package-review.txt) identifies the cross-library adapters, four conditional references and six managed ECS systems in the candidate. All 23 file packages are in `testables`. The source audit covers 178 assemblies and found no unguarded assembly dependencies. It cannot establish whether arbitrary package version combinations resolve. The py assemblies were compiled with the optional providers absent, with Entities alone and with Physics enabled. Bond’s Timeline bridge compiled with and without the Motion pack.

Rendering and diagnostics still own managed data. SA skinning, the two shared-family systems and the Shape skin palette manage graphics resources or stage work for jobs. Shape Timeline keeps a warning set and a managed callback. Balance Control keeps per-rig controller state. Keep these boundaries in mind when measuring Burst coverage. A job can run as native code while its host system remains managed.
