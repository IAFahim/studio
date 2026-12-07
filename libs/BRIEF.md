# Brief for the performance and quality team

This brief is for the agents working on these libraries in the cloud. It says what "god tier" means here, what to build, how to prove it, and which rules are not negotiable. It comes from a night of landing, reviewing and gating every library in this folder. The list of repositories, base commands and branch rules is in [README.md](README.md). Read both before writing code.

## 1. What we are building

A set of small, engine-portable C# libraries that together run a game's simulation:

| Library | Job | Hot data |
|---|---|---|
| tl | Timelines: playback slots, kinds (typed pulses and spans), dense and lazy rows, baking, code generation | `Playback` slots, kind tables, motion history |
| sv | Game state: rules, hosts, v4 columns with per-frame folds, history for rewind and resimulation | column lanes, record buckets, history ring |
| bond | Links between entities across libraries: ledger, journal, grants, the sv and tl and Gi and SA bridges | ledger rows, journal, edge sets |
| Gi | Influence grid: emitters stamp influence, readers sense it, windows track changed tiles | tile rows, stamps, source storage |
| sa-motion | Animation: codec, sampling, shared clip families, shape, balance | encoded tracks, poses, segments |
| needle-cs | Small on-device model: tokenizer, inference, voice to tool call | vocabulary, weights, activations |
| sa-inbetween | Clip generation tools and ONNX network glue | tensors, poses |

Each core runs in plain .NET 10 and netstandard2.1 with no Unity. The Unity packages (tl.unity, com.sa.unity, the `unity/` folders) are thin adapters that add Burst, ECS and editor tools. Studio pins every library and runs them all in one Unity project and in one plain .NET integration run.

"God tier" means three things, in this order:

1. **Exact.** Same inputs give the same bits on every host: .NET JIT, NativeAOT, Mono, IL2CPP, Burst. Rewind and resimulate give exactly the state a straight run gives. Every library publishes a digest, and pinned digests only move when a change says why.
2. **Fast and lean.** A feature a game does not use costs nothing: no time, no memory, no instructions on the hot path. Warm frames allocate zero managed bytes and no surprise native memory. Every hot loop is measured against main.
3. **Pleasant.** A designer can author, scrub, rewind, replay and diff without reading code. Errors say what is wrong and how to fix it, in plain words.

## 2. Lessons from tonight (do not repeat these)

- **Unused features must cost nothing.** A batch of new tl features (rewind history, instance keys, deferred pulses) made the plain path up to 6x slower, although no test used them. It took three rounds to fix: one-bit gates, cold `NoInlining` helpers, lazy side storage, certified dense segments. Measure the path that does *not* use your feature.
- **Memory is a cost too.** The same work first doubled resident bytes per row. Report a per-allocation breakdown for any change that adds storage.
- **Public concurrency contracts are real.** `PlaybackTable.Settle` is documented as safe on distinct rows at the same time. One optimisation made it write a shared table and broke that. Read `docs/` before changing who writes what.
- **Unity is a different machine.** Code that passes every .NET test failed in Unity because Burst rejects `typeof` (so `MemoryMarshal.AsBytes`, `MemoryMarshal.Cast`, `MemoryMarshal.Read` and `BinaryPrimitives.Read*`/`Write*` cannot appear in Burst paths; read bytes with shifts. Round 3 hit this in `PackedRotation.Decode`), because ECS warns when a lookup is created in `OnUpdate` instead of `OnCreate`, and because Mono's allocation counter sees one-time warm-up allocations. When a change touches code that also compiles into a Unity package, say so; we run the Unity gate.
- **Libraries are coupled through generated code.** sv ships a copy of tl.unity's `Tl.Gen.Plain.dll`. A tl API change breaks sv's generated tests until sv re-syncs. Treat generator output and public signatures as API.
- **Snapshots are formats.** tl.unity snapshots are at format 5 and still read format 4. Any snapshot or wire change bumps a version and keeps reading the old one.
- **One test of speed proves nothing.** Run A and B as alternating process pairs on one pinned core, report paired medians and `perf stat` instructions and cycles. On a noisy machine, trust instructions over wall time.

## 3. Rules (not negotiable)

- One patch per repository per idea, based on a stated commit of `main` (Needle: `master`). Small and reviewable beats big. If tl pull request #704 has merged, base tl work on the new main.
- No comments in production code, tests or benchmarks. Names and tests carry the meaning. Zero compiler warnings, warnings as errors.
- No prebuilt binaries in patches (`.dll`, `.so`, packages). Change the source and tell us which repo script rebuilds the binary (`unity/build-plugins.sh`, `eng/pack_bridge.py`, `eng/unity-sync.sh`, `eng/columns-sync.sh`, and so on). We rebuild locally.
- Never edit Unity-serialized files (`.meta`, `.asset`, `.prefab`, `.unity`, `.anim`). If you add a file under a Unity package, list it; Unity generates its `.meta` during our gate.
- Libraries never reference each other's internals. A change in one core must not need a change in another, except bond and studio, which are glue.
- Every existing test passes. Every pinned hash, digest, ABI version and format version that moves is listed old to new with the reason.
- Warm paths: zero managed allocation, deterministic iteration order, no locks, no `DateTime`, no `Random` without a seed, no floating-point reassociation that changes bits between hosts.
- Respect the size budgets each repo enforces (tl: `benchmarks/source_budget.py`, 563,000 bytes of production source). Smaller code that is just as fast wins.

## 4. Deliverable format

For each patch:

1. `REPO.patch` that applies with `git apply --index` on the stated base.
2. A short note: what changed, why it is faster or more correct, which public behaviour changed (ideally none).
3. Tests that fail before the change and pass after.
4. Before and after numbers with the exact command, the number of pairs, paired median time, instructions per step, cycles, and warm allocation, plus resident memory when storage changed.
5. A list of moved pins, and of any Unity-package files touched.

The last ZIP did all of this well. Keep that shape.

## 5. What to build

Ordered by value. Each item names the measurable goal.

### 5.1 Whole-stack rollback that a netcode can lean on

The studio integration test that rewinds and replays 30 frames for 4,096 entities across the libraries is the right seed. Grow it into the flagship:

- **One frame contract.** Every library exposes `Capture(frame)`, `Restore(frame)`, `Resimulate(from, to)` and a per-frame digest, with the same semantics. Studio drives them together.
- **Desync bisection.** When two runs differ, report the first frame, the first library, the first entity and the first field that differ. Per-library digests per frame make this cheap.
- **Cost targets** on one core of your machine (state its model): capture under 50 µs and resimulate 30 frames under 2 ms for 4,096 entities; then 100,000 entities, with numbers.
- **Cheap snapshots.** Copy-on-write pages or delta images. Capture should cost what changed since the last capture, not what exists. Sparse save and restore in the last ZIP is the start.
- **Fuzz it.** Random inputs, random rewind depths, random seeks, library hot-swaps mid-run, all compared against a straight run.

### 5.2 tl

- **Close the last instruction gap.** Pure KindShape (no Next, no keys) still runs about 9 to 22% more instructions than main, although its time now matches. Find the extra work with `perf record` and JIT disassembly and remove it.
- **Closed-form seek.** For looping and certified dense segments, jump to tick N in O(1) instead of stepping. Seek and rewind become free.
- **Batch row advance with SIMD.** Advance many rows' playheads at once with `Vector128`/`Vector256`, with a scalar fallback that gives identical bits.
- **Event lookup.** Branchless search (Eytzinger layout) over baked event ticks, and bitset scheduling of due rows (`popcnt`, `tzcnt`).
- **Generated code.** Let the source generator emit straight-line code for small timelines, so common kinds never touch generic dispatch.
- **Library assembly and hot swap.** The 317x duplicate-heavy assembly win is a model: make republish proportional to what changed.

### 5.3 sv

- **Columns kernels.** Fold and resolve faster with `Vector256` (and `Vector<int>` in netstandard2.1), bit-identical to the scalar law.
- **Incremental resimulation.** Resimulate only entities whose inputs changed, then prove the full world digest equals a full resimulation.
- **History compression.** Delta and run-length encoding of the history ring, with a memory number per frame kept.
- **Name binding.** Perfect hashing for name-to-id at spawn, built when a pack loads.

### 5.4 bond

- **Ledger and journal.** The 148x sparse rollback win shows the journal was doing dense work. Keep going: radix sort for canonical edge order, and timing wheels for expiries (one exists; make it hierarchical if it helps).
- **Bridges.** Every bridge (tl, sv, Gi, SA, Needle) should cost nothing when its library is absent, and allocate nothing per frame when present.

### 5.5 Gi

- **Stamping.** Separable kernels and running sums for spread, SIMD across tile rows, and Morton or tiled layout if the cache profile says so.
- **Change tracking.** Dirty tiles as bitsets, with sensing that reads only what changed.
- **Area queries.** Summed-area tables for "how much influence is in this box" queries in O(1).
- **Line of sight.** Integer DDA over tiles, bit-exact on every host.

### 5.6 sa-motion

- **Codec.** Per-track variable bit rates driven by a skeleton-space error metric (how far the finger tip moves, not how far a joint rotates), smallest-three quaternions, and segment-level range reduction. Report size, decode speed and maximum error together.
- **Decode.** SIMD decode of many bones and many characters at once, and identical bits between managed code and Burst (`SharedFamilyJobTests` already checks this; keep it green).
- **Sampling.** Shared clip families should cost one decode per family per frame, however many characters play it.

### 5.7 needle-cs

- **Inference.** int8 and int4 weights, `Vector256` for the matrix work, a KV cache, and a thread count chosen by measurement.
- **Latency.** Time from the end of speech to a valid tool call, measured end to end with `needle bench-e2e`.
- **Tokenizer.** The last ZIP's tokenizer change is good; finish it with SIMD scanning of the input.

### 5.8 sa-inbetween

- Zero-copy tensor marshalling between ONNX Runtime and poses, building on the last ZIP.
- Pull request #5 (generation-checked clip handles and related fixes) is in review; do not duplicate it.

### 5.9 Cross-cutting

- **Determinism across hosts.** A test project per library that runs the same scenario on .NET JIT, NativeAOT and netstandard2.1 builds, and compares digests.
- **Benchmarks as tests.** Each library keeps a benchmark that checks its own correctness output before timing (Gi's `--verify` is the model) and a script that runs the paired A/B.
- **Allocation honesty.** Count native allocations as well as managed ones in benchmarks; the managed counter alone missed native growth tonight.
- **Smaller code.** Remove abstractions that cost more than they give. A smaller, equally fast library is a better library.

## 6. Ideas worth trying (the toolbox)

Use these where measurement says they help, never because they are clever:

- Structure of arrays and AoSoA layouts; hot and cold field splitting; one-bit gates in hot flags with cold `NoInlining` helpers.
- `Vector128` and `Vector256` with `IsHardwareAccelerated` checks and scalar fallbacks; branchless select.
- Bitsets with `popcnt` and `tzcnt` for scheduling and dirty tracking; radix sort for stable canonical order; Eytzinger and B-tree layouts for search.
- Timing wheels for expiries; ring buffers for history; copy-on-write pages for snapshots; delta and run-length encoding.
- Fixed-point or carefully ordered float math for cross-host determinism; fused operations only where every host fuses the same way.
- Perfect hashing for static name tables; interning; precomputed tables built at bake time instead of at run time.
- Profile-guided work: `perf stat`, `perf record`, `DOTNET_JitDisasm`, and BenchmarkDotNet's disassembler. Read the machine code of every hot loop you change.

## 7. Hardware

One x64 machine with AVX2 for now. Use `Vector128` and `Vector256` (AVX2) with scalar fallbacks that give identical bits. Use `Vector512` only if your machine reports AVX-512 and you can run and measure it there. ARM64 (`AdvSimd`, NEON) and cross-architecture determinism runs come later. Do not add code paths you cannot run.

## 8. Open items you can take now

These are concrete and ready. Each names its base.

1. **tl pull request #704, three review findings** (base: tl `codex/council-fixes` at `1339e7c5`, tl.unity `codex/council-port` at `4649454`; details in the pull request comments):
   - P1: a Unity live swap of timeline A while a slot plays B (reached from A through `Next`) leaves B's saved return point at an A tick past A's new length; rewinding B restores it unclamped and can read past A's pulse lookup. Clamp or invalidate return points into a swapped timeline, in both hosts.
   - P2: a pulse that fires while its kind is disabled is dropped by .NET but held and applied after re-enable by Unity, and Unity's entry and provenance buffers keep growing while the kind stays disabled. Pick one rule, make both hosts follow it, and bound the buffers.
   - P2: `KindTable.StorageBytesPerRow` and `KindStore.GetStats` ignore the 4-byte firing cell beside each inline entry.
2. **tl performance ZIP patch, rebased.** The `tl.patch` from the last ZIP (library assembly, playback images) touches `KindTable.cs`, `LibraryAssembler.cs` and `PlaybackModel.cs`, which #704 changes. Rebase it onto #704's head (or on main after #704 merges).
3. **Everything in section 5**, one patch at a time, highest first.

## 9. How we will take your work

We apply each patch on its base in a fresh worktree, strip anything that breaks the rules above, rebuild binaries with the repo scripts, run every repo's full gate and the studio integration run, run the Unity gate when a Unity package is touched, review the diff, and then push to main or open a pull request as that repo's workflow says. Patches that come with failing-before tests, honest numbers and no rule breaks land in minutes. Patches that do not, wait.
