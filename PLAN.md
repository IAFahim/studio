# Studio plan

Everything still open across the libraries, in the order it should land. Anyone (local or cloud) can take an item: read [libs/README.md](libs/README.md) and [libs/BRIEF.md](libs/BRIEF.md) first, follow the rules there, and keep this file current.

Steps marked **Unity gate** need a machine with Unity 7000.0.0a22 and this studio checkout: `./s c` (compile, must show 0 warnings) and `./s t` (EditMode and PlayMode). `./s n` runs every library's plain .NET checks at the pinned commits.

## State on 2026-12-07, 11:00

Landed on main today from the cloud performance rounds, each verified locally and in a combined studio Unity gate (0 warnings, every library test green):

| Repo | Main | What it brought |
|---|---|---|
| sv | `0dbaf6e` (#147, #148) | sparse history checkpoints, corrected replay 10.3× faster sparse and 1.29× dense; vendored generator synced to tl.unity main |
| bond | `b9b7608` | large-catalog rollback 4.75× faster, 67% less history setup, sparse and dense SA snapshot tests; siblings re-pinned to studio's pins |
| grid-influence | `bc3fc68` | faster point stamping; five inspection warnings cleared |
| sa-motion | `735e64d` | faster large-catalog sampling; rotation decode kept Burst-compatible |
| sa-inbetween | `ad83a6b` | clip writing about 7× faster, identical bytes |
| needle-cs | `4f845bd` | tokenizer speedup, 508 KB less native memory per model |

Final studio check on these pins: Unity compiles with 0 warnings, EditMode 839 passed and PlayMode 282 passed with no failures; `./s n` all green, one .NET frame of every library (4,096 units) takes 478 µs with 0 B warm allocation.

Studio pins all of the above. tl and tl.unity stay on their mains until #704 lands.

## 1. tl council work (pull request IAFahim/tl#704)

Branches: tl `codex/council-fixes` at `d13ad3e4`, tl.unity `codex/council-port` at `af0f67f` (its `external/tl-kinds` is at `d13ad3e4`).

Done since the last review: the `StorageBytesPerRow` finding is fixed, and library assembly no longer rescans (36.1 ms to 0.16 ms on the duplicate-heavy case, byte-identical output). .NET gate green: 1,390 solution tests, 238 `tests/Tl.Systems.Tests`, 284 checked core, 0 warnings, source budget 562,966 of 563,000.

Unity gate (2026-12-07 with `d13ad3e4` / `af0f67f`): compiles with 0 warnings; three tl failures remain:

- `KindPure.DenseOracleTests.DenseRowsMatchExplicitRowsEveryStepThroughEveryControl(Mixed,Eager)` and `(Mixed,Glide)`: only 564 of 5,760 row-steps ran dense in Unity (the test wants at least 576; the .NET host runs 856). Find which rows .NET keeps dense that Unity does not.
- `KindGame.KindRuleTests.SwappingOneTimelinePreservesTheKeyOfAnother` (PlayMode): expected 1, got 0. The swap still loses the untouched timeline's key in Unity.

Open, in order:

1. Fix the three Unity failures above, and the two remaining review findings on #704: P1, a Unity live swap leaves a `Next` return point past a swapped timeline's length; P2, a pulse fired while its kind is disabled is dropped by .NET but held by Unity, and Unity's buffers grow while disabled. The cloud team's `council/P2-regression-only.patch` (studio-branch-ready-source bundle) is a failing-first Unity test for that P2; land it with the fix. Each fix needs a regression test in both hosts.
2. Mirror into tl.unity: copy into `external/tl-kinds`, then `bash eng/sync-tl-core.sh`, `bash eng/build-generators.sh`, `bash eng/sync-parity.sh`, `bash eng/sync-tl-bake.sh`, each also with `--check`.
3. **Unity gate** with studio's `libs/tl` and `libs/tl.unity` on the new commits, and sv's vendored generator copied from the new tl.unity.
4. Paired A/B of the 10 benchmarks against main on an idle machine. Merge `main` into the branch if it moved; all CI checks green; merge #704.
5. Push tl.unity `codex/council-port` to tl.unity main.
6. sv: `TL_UNITY_ROOT=<tl.unity at main> bash eng/tl-plain-sync.sh sync`, pull request, merge on green. Then bond: use the new `InstanceKey` on grant-owned starts in `src/Sv.Bond/TlBondBridge.cs` and the Unity `BondTlHost` (council decision tl-10), and re-pin `eng/siblings.lock` with `bash eng/bond-verify.sh pin` from `studio/libs/bond`.
7. The tl performance work for the old main (`from-default/tl.patch`, snapshot fast-path cache) needs a deliberate port onto the council storage: keep its Deferred, Firing, provenance, spill and origin behaviour. Never replace `KindTable.cs` or `PlaybackModel.cs` wholesale.

## 2. SA

1. **com.sa.unity 0.4.1**, branch `packet/sa-0.4.1` at `a15df11`: per-playback loop override in the Burst jobs, a valid default sample rate for new rigs, issues #9 and #10. Its Unity gate failed 3 tests:
   - `SA.Tests.AuthoringTests.NewAndResetRigsUseTheFamilySampleRate`: after `FromJsonOverwrite("{\"SampleRate\":0}")` the rig reads 30, not 0. Loading a saved 0 must keep 0; only new and reset rigs get the default.
   - `SA.Tests.SharedFamilyJobTests.BurstAndManagedHonorLoopOverridesForTheSameEncodedClip(False)` and `(True)`: `IndexOutOfRangeException`, index 1 in a `DynamicBuffer` of length 1, in the new loop-override test setup (`PlayLoopOverrides`).
   Fix, rerun the **Unity gate**, then push to main and re-pin the sa superproject and studio.
2. **sa-inbetween pull request #5**, branch `integrate/shared-family-jobs` at `1f319e5`: review fixes are in. Merge `main` into it first (main moved to `ad83a6b`). Needs a Unity run through an installer-created project, then merge. Moving the installer to com.sa.unity 0.4.x needs the com.sa.unity and Motion Unity pins changed together.
3. **Grounded ragdoll recovery**, sa-motion branch `exp/grounded-recovery` at `7fb53ab`: `GroundedRecoveryAnchor.TryFit` fits a get-up clip's root to the settled ragdoll and refuses instead of teleporting. 247/247 animation tests on both builds. Next: wire it into the Unity reactions demo (snapshot the rendered bones, re-express them under the fitted root, feed the existing pose decay), then test front, back and side falls and a slope in Play mode before merging. See `docs/grounded-recovery.md` on that branch.

## 3. Known flaky test

`MenuSample.Tests.MenuTests.ScreensSwapOnOneChannelSettingsWriteEcsCancelGoesBackAndTheHotkeyPauses` (PlayMode) sometimes reports 160 B allocated by UI Toolkit's update at rest. It failed in two of the last four studio gates with different tl.unity commits (council and main), so it is not caused by the tl work. Find the allocation or make the measurement robust to it.

needle-cs CI has timing tests that fail on shared runners and pass locally: `ChannelTests.MultipleProducersAndConsumersLoseNoTickets(capacity: 1, perProducer: 8192)`, `SharedChannelTests.PingPongRoundTripStaysUnderTwentyMicroseconds`, and `BatchedHostTests.SingleRequestLatencyMatchesSingleHost` (79 ms against 39 ms on linux-arm64; passes 3 of 3 locally). Make them measure relative to the runner, or move them to a benchmark job that reports without failing.

## 4. Studio

After each item above lands: pin it (`libs/*` gitlinks and `Packages/packages-lock.json`), run the **Unity gate** and `./s n`, update the README smoke digest if it moved, push. Keep this file current: remove what landed, add what was found.

## 5. Then, the long list

The performance and quality goals in [libs/BRIEF.md](libs/BRIEF.md) section 5, one patch at a time.
