# Studio plan

Everything still open across the libraries, in the order it should land. Anyone (local or cloud) can take an item: read [libs/README.md](libs/README.md) and [libs/BRIEF.md](libs/BRIEF.md) first, follow the rules there, and keep this file current.

Steps marked **Unity gate** need a machine with Unity 7000.0.0a22 and this studio checkout: `./s c` (compile, must show 0 warnings) and `./s t` (EditMode and PlayMode). `./s n` runs every library's plain .NET checks at the pinned commits.

## State on 2026-12-07, 20:30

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

Branches: tl `codex/council-fixes` at `524747ee` (round tl13), tl.unity `codex/council-port` at `28861ec`. Full handoff with every open finding: https://github.com/IAFahim/tl/pull/704#issuecomment-7484207507

What #704 does now:
- **Disabled pulses:** a pulse that arrives while its kind is disabled is dropped on both hosts. Pulses admitted while enabled keep their deferred history.
- **Job handles:** Unity jobs declare their enablement handles as read-only fields.
- **Dense path:** when every kind is enabled, cleanup is O(1).
- **Rewind history:** every library reload, publish or swap starts a fresh history.
- **Lazy decode order:** a Lazy slot decodes its tick before its side state changes.

Rounds tl10 to tl12 tried to keep history across reloads, first by clamping, then by comparing content. Each round of review found new holes, so tl13 drops history at every reload instead.

.NET gate at tl13: 1,392 solution tests, 257 `Tl.Systems.Tests` and 286 checked core tests passed, 0 warnings. Source is 559,745 of 563,000 bytes.

Unity gate at tl13 (gate machine, checksum-clean tree, 2026-12-07 20:20): EditMode 852 passed / 2 failed; PlayMode 308 passed / 9 failed.
- **Six failures, one cause:** `TlTimelineSwapJob` schedules with a `Temp` native array, which Unity rejects. It must be `TempJob`.
- **Five failures, one leak:** `PublishingStartsFreshNextHistory(*, 3)` and `PublishingDoesNotInvertAnActiveTickZeroPulse(False)` show history surviving a publish in Unity.

Since then:
- **tl14:** a generation sweep covers every publish path, including disabled entities, and the swap buffer was fixed. The Unity gate went from 11 failures to 1.
- **tl15:** history is validated at every point where it is used.
- **Review of tl15:** 7 P1s remained. 4 came from tl-4 (undoing tick-zero pulses by recomputing the inverse), and 2 broke forward behaviour that main already had.
- **Council decision (2026-12-07):** tl-4 leaves #704 and becomes tl#707, a design question about storing the applied value. On backward exit, tick-zero pulses stay applied, as on main. Stop rule: if the next review still finds a P1 in tl-3's return points, tl-3 leaves too.

Speed A/B on the gate machine (main c39e92ce against tl14): step time is within -3% to +4%, with 0 B allocated. Entity-domain resident memory per row is up to 3x higher, because every row keeps its own crossings buffer. Follow-up after merge: one shared buffer per tick.

Filed: tl#706 (restoring a snapshot into a new store reads a missing pulse table; pre-existing on main). tl.unity#76 gained the `Add` use-after-free (also on main).

Open, in order:
1. **Round tl16 (running):**
   - Remove tl-4 from both hosts and all four emitters.
   - Marker registration goes back to main's behaviour.
   - The .NET flush drops hits for disabled rows.
   - One kind-free return-point rule on both hosts.
   - A foreign store's `Run` throws.
   - Regenerate the checked-in Unity fixtures and add a check that fails when they are stale.
   - Source must shrink. Digests that undo tick-zero pulses may move, as long as Unity and .NET stay equal.
2. **Gates:** mirror into tl.unity with the four syncs. Run the studio Unity gate on the gate machine and tl.unity CI. Then a strict-bar review: crash, parity break, or a wrong value through supported API introduced by #704. Then rerun the A/B on the final head.
3. **Merge:** merge #704, then push tl.unity `codex/council-port` to main.
4. **sv and bond:** run sv `eng/tl-plain-sync.sh sync`, then the bond `InstanceKey` follow-up and `eng/bond-verify.sh pin`. Repin studio.
5. **Port the old-main tl performance work** onto the council storage, deliberately and piece by piece.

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
