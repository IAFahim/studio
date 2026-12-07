# Studio plan

Everything still open across the libraries, in the order it should land. Anyone (local or cloud) can take an item: read [libs/README.md](libs/README.md) and [libs/BRIEF.md](libs/BRIEF.md) first, follow the rules there, and keep this file current.

Steps marked **Unity gate** need a machine with Unity 7000.0.0a22 and this studio checkout: `./s c` (compile, must show 0 warnings) and `./s t` (EditMode and PlayMode). `./s n` runs every library's plain .NET checks at the pinned commits.

## State on 2026-12-08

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

## 1. tl council work: merged 2026-12-08

IAFahim/tl#704 is merged into tl main `6f740e50`. It brings:
- **tl-1:** exact rated crossings.
- **tl-3:** rewind back through `Next`, with return points checked when used. A reload, publish or swap starts a fresh history.
- **tl-10:** keyed instances. A second start of a playing timeline runs a second instance; stop by id stops every match; a start can carry an `InstanceKey`.
- **Disabled pulses:** one rule on both hosts. A pulse whose kind is disabled when it is delivered is dropped. Unity used to apply it after re-enable; that changed on purpose and closed tl#708.

tl-4 (undoing tick-zero pulses on backward exit) left the PR in round 16 and is now tl#707. Recomputing an inverse from data that can change never converged; the design has to store the applied value.

Landed with it:
- **tl.unity** main `e730e0c`. CI checks the five syncs, including `eng/sync-unity-fixtures.sh` for the checked-in generated fixtures.
- **sv** main `1bcec2e` (sv#149): vendored generator, CI pin, and a rollback test that counts live playbacks.
- **bond** main `c80e427`: grant-owned starts carry the grant id as their `InstanceKey`, and a grant close stops only its own instance. `eng/siblings.lock` is repinned.

**Gate results:**
- **Studio Unity gate** on the gate machine with all of the above: EditMode 865, PlayMode 342 passed, 0 failed.
- **KindShape A/B** against old main: step time -2% to +4.4%, 0 B warm allocation, resident memory +3% to +12% per row.

**Open:**
- **tl#707:** the tl-4 design.
- **tl#706:** a snapshot restored into a new store reads a missing pulse table (pre-existing).
- **tl.unity#76:** publish drops admitted pulses, and `Add` frees tables a published singleton still uses (pre-existing).
- **tl#705:** .NET Mixed dense coverage is still 478 on main, against 839 before; spilled rows do not recertify.
- **tl.unity#77:** recreating the tick system resets the dense clock (pre-existing; #704 adds the `Next` return case). Prefab clones and moved entities keep stale return points.
- **Old-main tl performance work:** `from-default/tl.patch`, snapshot fast-path cache. Port it onto the council storage piece by piece. Never replace `KindTable.cs` or `PlaybackModel.cs` wholesale.

## 2. SA

1. **com.sa.unity 0.4.1**, branch `packet/sa-0.4.1` at `a15df11`: per-playback loop override in the Burst jobs, a valid default sample rate for new rigs, issues #9 and #10. Its Unity gate failed 3 tests:
   - `SA.Tests.AuthoringTests.NewAndResetRigsUseTheFamilySampleRate`: after `FromJsonOverwrite("{\"SampleRate\":0}")` the rig reads 30, not 0. Loading a saved 0 must keep 0; only new and reset rigs get the default.
   - `SA.Tests.SharedFamilyJobTests.BurstAndManagedHonorLoopOverridesForTheSameEncodedClip(False)` and `(True)`: `IndexOutOfRangeException`, index 1 in a `DynamicBuffer` of length 1, in the new loop-override test setup (`PlayLoopOverrides`).
   Fix, rerun the **Unity gate**, then push to main and re-pin the sa superproject and studio.
2. **sa-inbetween pull request #5**, branch `integrate/shared-family-jobs` at `1f319e5`: review fixes are in. Merge `main` into it first (main moved to `ad83a6b`). Needs a Unity run through an installer-created project, then merge. Moving the installer to com.sa.unity 0.4.x needs the com.sa.unity and Motion Unity pins changed together.
3. **Grounded ragdoll recovery**, sa-motion branch `exp/grounded-recovery` at `7fb53ab`: `GroundedRecoveryAnchor.TryFit` fits a get-up clip's root to the settled ragdoll and refuses instead of teleporting. 247/247 animation tests on both builds. Next: wire it into the Unity reactions demo (snapshot the rendered bones, re-express them under the fitted root, feed the existing pose decay), then test front, back and side falls and a slope in Play mode before merging. See `docs/grounded-recovery.md` on that branch.

## 3. Known flaky test

The Menu rest-allocation test is resolved. Its 160 B failures came from a stale imported sample, and `./s c`, `./s t` and `./s d` now refresh samples from their packages. On the gate machine with studio's pins it passes in the full PlayMode suite (0 B over 744 ticks). A 344 B failure appeared only with #704's tl.unity. If it returns, the test reports the frame, the timeline state and the profiler's GC.Alloc call stacks.

needle-cs CI has timing tests that fail on shared runners and pass locally: `ChannelTests.MultipleProducersAndConsumersLoseNoTickets(capacity: 1, perProducer: 8192)`, `SharedChannelTests.PingPongRoundTripStaysUnderTwentyMicroseconds`, and `BatchedHostTests.SingleRequestLatencyMatchesSingleHost` (79 ms against 39 ms on linux-arm64; passes 3 of 3 locally). Make them measure relative to the runner, or move them to a benchmark job that reports without failing.

## 4. Studio

After each item above lands: pin it (`libs/*` gitlinks and `Packages/packages-lock.json`), run the **Unity gate** and `./s n`, update the README smoke digest if it moved, push. Keep this file current: remove what landed, add what was found.

## 5. Then, the long list

The performance and quality goals in [libs/BRIEF.md](libs/BRIEF.md) section 5, one patch at a time.
