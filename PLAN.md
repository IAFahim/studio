# Studio plan

Everything still open across the libraries, in the order it should land. Anyone (local or cloud) can take an item: read [libs/README.md](libs/README.md) and [libs/BRIEF.md](libs/BRIEF.md) first, follow the rules there, and keep this file current.

Steps marked **Unity gate** need a machine with Unity 7000.0.0a22 and this studio checkout: `./s c` (compile, must show 0 warnings) and `./s t` (EditMode and PlayMode). `./s n` runs every library's plain .NET checks at the pinned commits.

## State on 2026-12-19

Studio pins every library at its own `main` (needle-cs: `master`), except:

| Repo | Pin | Main | Note |
|---|---|---|---|
| humanoid-clips | `f725b97` | `c817102` | main adds a package gate and Package Manager links (#3, #4); it changes `package.json`, so it waits for the Unity gate |

Since bond `61db361` (Bond.Bind), `Sv.Bond` references `../py` and `../needle-cs`, so bond's integration tests and `eng/phone` need `libs/py` and `libs/needle-cs` checked out (`./s i` gets both). Without `libs/needle-cs`, `eng/phone` builds with warning MSB9008, which `TreatWarningsAsErrors` does not catch. At the current pins `eng/phone` built in the cloud on 2026-12-19 (SDK 10.0.116, JIT, not NativeAOT) with 0 warnings, and its run printed `PASS SynergyFrame` with `warm alloc 0 B; fires 65536`. Studio pins py `ed60d3f` (main through py#87: py#70 capped fixed joint stiffness, py#87 persistent contacts by default) and bond `2dd9fea` (bond#62, then bond#61, which fixes the Unity compile of `Bond.Unity.Sv.SaScene`), whose `eng/siblings.lock` names that same py, so bond's lock matches studio's pins. At these pins the plain .NET checks ran green in the cloud (SDK 10.0.116): py 460 tests (458 netstandard), Character 170, Vehicles 120, Unity 40, Examples 25; bond core 83 tests, Bind 14, integration 146 of 146 with every sibling at its pin, the together step 3 of 3, warm allocation 0 B, the Unity smoke line matched. bond's own Unity CI (Linux and Windows) passed on bond#62. The studio Unity gate ran at these pins on 2026-12-20 (Unity 7000.0.0a22, Linux): `./s c` 0 errors, 0 warnings; `./s t` EditMode 1065 of 1186 passed, PlayMode 446 of 456 passed, 0 failed.

Every item listed as open below on 2026-12-08 and 2026-12-09 is now closed: tl#705, tl#706, tl#707, tl.unity#76, tl.unity#77, sa-inbetween#6, and bond's sv, tl and sa-motion lock pins. The needle-cs timing tests run behind `LatencyGate` (needle-cs `d070ea6`). Still open: the old-main tl performance work (section 1) and grounded ragdoll recovery (section 2).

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

## State on 2026-12-09

The tl pulse reload fix (IAFahim/tl#710, refs tl#706) is landed and pinned here:

| Repo | Main | What it brought |
|---|---|---|
| tl | `79190abc` (#710) | captured pulses are delivered after a reload or restore; instance keys survive a rebind |
| tl.unity | `3f20bde` (#86) | Core, Tlb packer and generators synced to tl `79190abc` |
| sv | `59a28f5` (#153) | vendored `Tl.Gen.Plain.dll` synced to tl.unity `3f20bde` |
| com.sa.unity | `aca38e5` | #15 and #16 |
| sa-motion | `94fc5a3` | main |

Studio Unity gate `tlland2` on these pins: 0 warnings, EditMode 956 of 1064 passed, PlayMode 412 of 421 passed, 0 failed. The first run (`tlland`) failed only `ForceDemoLiveEditTests.EditingStrengthInPlaySwapsTheTimelineAndKeepsItsTime` on its 1 s wall-clock latency check (1.41 s; 0.40 to 0.65 s in every earlier gate, 0.47 s on the rerun).

Open: bond `eng/siblings.lock` still names sv `1bcec2e`, tl `6f740e50` and sa-motion `735e64d`, so `./s n` reports a mismatch until bond is re-verified and repinned. tl.unity#76 and #77 stay open; #86 only syncs tl.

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

- **com.sa.unity 0.4.1** is on main (`3bff4ba`), pinned in the sa superproject and here, and green in the L13 gate.
- **sa-inbetween #5** merged 2026-12-08 as `7493ddf`; the sa superproject pins it (`a4de830`). Before merging:
  - `main` was merged into the branch.
  - .NET: 181 passed, 17 skipped, 0 failed.
  - Unity on the gate machine, in a fresh URP project set up by the installer at the PR commit: 170 passed, 22 skipped (missing assets, Windows-only, NVIDIA), 0 failed. The NVIDIA model was not accepted; that licence is the owner's call.
  - Found on the way: sa-inbetween#6. The installer checks the raw manifest text, so a package named under `testables` counts as installed.
  - Moving the installer to com.sa.unity 0.4.x needs the com.sa.unity and Motion Unity pins changed together.
- **Grounded ragdoll recovery**, sa-motion `exp/grounded-recovery` at `ed9c326` (main merged, 331/331 .NET): `GroundedRecoveryAnchor.TryFit` is ready. Wiring it into the reactions demo is **blocked on content**: no get-up clip exists (sa-motion work packet X2), and the demo resets the pose instead. Needs a get-up clip from the owner. Then: snapshot the rendered bones, re-express them under the fitted root, feed the pose decay, and test front, back and side falls and a slope in Play mode.

## 3. Known flaky test

The Menu rest-allocation test is resolved. Its 160 B failures came from a stale imported sample, and `./s c`, `./s t` and `./s d` now refresh samples from their packages. On the gate machine with studio's pins it passes in the full PlayMode suite (0 B over 744 ticks). A 344 B failure appeared only with #704's tl.unity. If it returns, the test reports the frame, the timeline state and the profiler's GC.Alloc call stacks.

needle-cs CI has timing tests that fail on shared runners and pass locally: `ChannelTests.MultipleProducersAndConsumersLoseNoTickets(capacity: 1, perProducer: 8192)`, `SharedChannelTests.PingPongRoundTripStaysUnderTwentyMicroseconds`, and `BatchedHostTests.SingleRequestLatencyMatchesSingleHost` (79 ms against 39 ms on linux-arm64; passes 3 of 3 locally). Make them measure relative to the runner, or move them to a benchmark job that reports without failing.

## 4. Studio

After each item above lands: pin it (`libs/*` gitlinks and `Packages/packages-lock.json`), run the **Unity gate** and `./s n`, update the README smoke digest if it moved, push. Keep this file current: remove what landed, add what was found.

## 5. Then, the long list

The performance and quality goals in [libs/BRIEF.md](libs/BRIEF.md) section 5, one patch at a time.
