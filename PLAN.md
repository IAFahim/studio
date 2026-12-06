# Studio plan

Everything still open across the libraries, in the order it should land. Anyone (local or cloud) can take an item: read [libs/README.md](libs/README.md) and [libs/BRIEF.md](libs/BRIEF.md) first, follow the rules there, and keep this file current.

Steps marked **Unity gate** need a machine with Unity 7000.0.0a22 and this studio checkout: `./s c` (compile, must show 0 warnings) and `./s t` (EditMode and PlayMode). Everything else runs in plain .NET.

## State on 2026-12-07, 03:00

Landed on main: sv 2859aed0, bond c484901, needle-cs 0205ee0, humanoid-clips dec2b78, Gi 2aba1bc, sa-motion 04b0bb0, com.sa.unity 69cab8f (0.4.0), sa superproject 410514f, tl.unity 7d69a4e. Studio main pins Gi and SA at those commits.

## 1. tl council work (pull request IAFahim/tl#704)

Branches: tl `codex/council-fixes` at `1339e7c5`, tl.unity `codex/council-port` at `4649454` (its `external/tl-kinds` is at `1339e7c5`).

Verified: .NET gate green (1,387 solution tests, 238 `tests/Tl.Systems.Tests`, 282 checked core, 0 warnings, source budget 562,967 of 563,000). All 10 benchmarks within 3% of main c39e92ce on paired median time; pure KindShape memory within 9% of main.

Unity gate on 2026-12-07 03:40 (studio with tl `1339e7c5`, tl.unity `4649454`, com.sa.unity `a15df11`): compiles with 0 warnings; EditMode 834 passed, 5 failed; PlayMode 297 passed, 2 failed. The tl and menu failures:

- `KindPure.DenseOracleTests.DenseRowsMatchExplicitRowsEveryStepThroughEveryControl(Mixed,Eager)` and `(Mixed,Glide)`: only 564 of 5,760 row-steps ran dense in Unity (the test wants at least 576; the .NET host runs 856). Unity's dense coverage for mixed rows lags .NET's; find which rows .NET keeps dense that Unity does not.
- `KindGame.KindRuleTests.SwappingOneTimelinePreservesTheKeyOfAnother` (PlayMode): expected 1, got 0. The swap still loses the untouched timeline's key in Unity.
- `MenuSample.Tests.MenuTests.ScreensSwapOnOneChannelSettingsWriteEcsCancelGoesBackAndTheHotkeyPauses` (PlayMode): the menu at rest allocates 160 B in UI Toolkit's update. It passed in every earlier gate, so the tl.unity change caused it (likely the pulse queue in `KindTick.cs`).

Open, in order:

1. Fix the four Unity failures above, then the three findings in the latest review comment on #704 (P1 Unity live swap leaves a `Next` return point past a swapped timeline's length; P2 disabled pulses diverge between .NET and Unity and Unity buffers grow while disabled; P2 `StorageBytesPerRow` ignores the 4-byte firing cell). Each with a regression test in both hosts.
2. Mirror into tl.unity: copy into `external/tl-kinds`, then `bash eng/sync-tl-core.sh`, `bash eng/build-generators.sh`, `bash eng/sync-parity.sh`, `bash eng/sync-tl-bake.sh`, each also with `--check`.
3. **Unity gate** with studio's `libs/tl` and `libs/tl.unity` on the new commits, and sv's vendored generator updated (step 3.1).
4. Paired A/B of the 10 benchmarks against main on an idle machine. Merge `main` into the branch if it moved; all CI checks green; merge #704.
5. Push tl.unity `codex/council-port` to tl.unity main (tl.unity takes direct pushes after its Unity gate).

## 2. Cloud performance patches

Each verified patch is on an `exp/cloud-perf` branch in its repo, on the base the bundle names. Comments the bundle added were removed. All of them pass their repo's tests on the combined patched stack (needle 1,324, bond integration 64, SA animation 248, Gi gate and `--verify`, sv full solution, sa-inbetween full solution).

| Repo | Branch head | Before it lands |
|---|---|---|
| bond | `e151fea` | **Unity gate** (the Unity package copy changed); commit the `SOURCE_COMMIT` marker after the code commit, as bond does |
| sv | `1a24225` | open a pull request; sv CI runs Unity EditMode for `com.sv.columns`; merge on green |
| grid-influence | `c8df1c7` | plugin DLLs were rebuilt locally with `unity/build-plugins.sh`; **Unity gate** |
| sa-motion | `2824abf` | repack the bridge DLLs with `python3 eng/pack_bridge.py` (the bundle's source changes are not in them yet); full `SA.Motion.sln` test needs `artifacts/packages` from that pack step; **Unity gate** |
| needle-cs | `fb51f0b` | rebuild Unity plugin DLLs with `tools/pack-unity.sh` (the bundle's prebuilt DLLs were not taken) |
| sa-inbetween | `844729b` | merge to main; it touches different files from pull request #5 |
| tl | not applied | `tl.patch` overlaps #704 (`KindTable.cs`, `LibraryAssembler.cs`, `PlaybackModel.cs`); port it onto #704's head or onto main after #704 merges |

## 3. Follow the tl merge

1. **sv generator sync.** sv vendors `Tl.Gen.Plain.dll` from tl.unity. After tl.unity main moves: in sv, `TL_UNITY_ROOT=<tl.unity checkout at main> bash eng/tl-plain-sync.sh sync`, commit with the new `eng/tl-plain.stamp`, and update sv CI's tl.unity pin. Without this, studio fails to compile sv's NorthStar3 tests against the new tl.unity.
2. **bond tl-10.** Use the new `InstanceKey` on grant-owned starts in `src/Sv.Bond/TlBondBridge.cs` and the Unity `BondTlHost`, so undoing a grant stops exactly the playback it started (council decision tl-10). Re-pin `eng/siblings.lock` with `bash eng/bond-verify.sh pin` after a green run.

## 4. SA

1. **com.sa.unity 0.4.1**, branch `packet/sa-0.4.1` at `a15df11`: per-playback loop override in the Burst jobs, a valid default sample rate for new rigs, issues #9 and #10. Its Unity gate (2026-12-07) failed 3 tests:
   - `SA.Tests.AuthoringTests.NewAndResetRigsUseTheFamilySampleRate`: after `FromJsonOverwrite("{\"SampleRate\":0}")` the rig reads 30, not 0. Loading a saved 0 must keep 0; only new and reset rigs get the default.
   - `SA.Tests.SharedFamilyJobTests.BurstAndManagedHonorLoopOverridesForTheSameEncodedClip(False)` and `(True)`: `IndexOutOfRangeException`, index 1 in a `DynamicBuffer` of length 1, in the new loop-override test setup (`PlayLoopOverrides`).
   Fix, rerun the **Unity gate**, then push to main and re-pin the sa superproject.
2. **sa-inbetween pull request #5**, branch `integrate/shared-family-jobs` at `1f319e5`: review fixes are in. Needs a Unity run through an installer-created project (the package has no test project of its own), then merge. Moving the installer to com.sa.unity 0.4.x needs both the com.sa.unity and Motion Unity pins changed together.

## 5. Studio

1. After every item above lands: pin all libraries in one commit (`libs/*` gitlinks and `Packages/packages-lock.json`), run the **Unity gate** and `./s n` (plain .NET integration), update the README smoke digest if it moved, push.
2. Keep this file current: remove what landed, add what was found.

## 6. Then, the long list

The performance and quality goals in [libs/BRIEF.md](libs/BRIEF.md) section 5, one patch at a time.
