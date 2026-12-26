# A guard clip that blocks two hits

This optional .NET 10 test sends 10 physical damage to Player and Ally on each of six ticks. A Timeline clip protects Player on ticks 2 and 3. Run it from Studio's root with the `libs/tl` and `libs/sv` submodules checked out.

```sh
dotnet test eng/Binding.Tests -c Release -m:1
```

| After tick | 0 | 1 | 2 | 3 | 4 | 5 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Player, initially 80 | 70 | 60 | 60 | 60 | 50 | 40 |
| Ally, initially 100 | 90 | 80 | 70 | 60 | 50 | 40 |

## Check the Unity export

In Studio, open **Window > General > Test Runner** and run [GuardBindingTests](../../Assets/Studio/Editor/Tests/TimelineSv/GuardBindingTests.cs) in Edit Mode. The test creates an in-memory scene, selects Player's director for TL and then the Columns world for SV. It uses the two native JSON exporters and compares all five documents with the files this .NET test reads, including array order and timing. It restores the previous selection and closes the preview scene.

To try the authoring steps yourself, name the Timeline `guard` and the director's GameObject `Player`. Enable **Play On Awake**. At 60 ticks per second, put a **Combat/Immunity** clip named `Guard` on an `Immunity` track. Set its start to frame 2, duration to 2 frames and Channel Mask to 1. Assign [pack.json](pack.json) to a Columns world of capacity 64. Add Columns Entity to Player and Ally. Set both templates to Hero, link both to the world and override Player's Health to 80. Export TL and SV to separate empty folders. The clip is available in the Editor test assembly. Run the command above to check the six ticks in .NET.

## Where the values come from

- **TL** reads [tl.project.json](tl.project.json), bakes [guard.json](guard.json) and resolves the named playback in [export.scene.json](export.scene.json). These are fixtures in TL's scene export format. The test round-trips them through the portable project, timeline and scene writers. The timeline uses the sample's own [Combat.ImmunityClip](../../Assets/Studio/Editor/Tests/TimelineSv/ImmunityClip.cs). The .NET test project links the same clip declaration that Unity uses to generate its authoring fields. The [track and state](Immunity.cs) supply the behavior through TL’s .NET generator.
- **SV Columns** compiles [pack.json](pack.json) with `PackJson`. The test reads [initial.json](initial.json) as the Columns exporter writes it, spawns the named templates and applies lane overrides. This is the schema 1 world with capacity 64, two Hero entities, and Player's Health set to 80. The pack here contains only the defaults and rules needed for these hits.
- **The test** matches the director's exact name to a unique entity name once, advances TL once per Columns step, and writes the generated mask to that entity's initially empty `ImmuneMask` before sending the two hits. The sample owns that lane. It checks that the clip selects the bit for `Physical` in this pack's channel order. Names, the meaning of this field, hit amounts and step order are choices made here. Each library reads its own files.

The tests edit JSON in memory. Moving the clip to [1, 3) and changing the director to Ally leaves Player at 20 and Ally at 60 after six hits. Starting playback one tick later in the timeline advances protection by one step. Moving Physical to the second channel requires changing the mask from 1 to 2. Missing playback, unknown timelines, ambiguous names, missing targets, bad lane references and an absent mask rule fail explicitly.

## Why the trace follows

For the base files, TL starts at zero and its `While<Immunity>` state selects Physical exactly for the half-open interval 2 ≤ t < 4. It yields zero outside the clip, including after playback ends. Let B(e,t) equal 1 when e is the bound entity and t lies in that interval, and 0 otherwise. The mask rule rejects that hit exactly when B is 1. The flow rule subtracts each accepted hit.

Let H(e,t) be health before tick t. Then H(e,t+1) = H(e,t) − 10(1 − B(e,t)). At t = 0 the template and override give 100 and 80. If health after t steps equals starting health minus 10 times the number of accepted hits so far, the next step adds exactly one hit to that count when B is zero and zero otherwise. Induction gives the table, including damage on the first tick after the clip.

For E names the sample uses expected O(E) dictionary work and O(E) slots for the name map. With the two fixed recipients it adds one mask write and two sends per tick, O(1) extra work and state, plus O(T) stored results for T ticks. These bounds exclude file reading, baking, pack compilation and both libraries' simulation costs. The proof assumes one forward, one-shot clip and no other writes or damage modifiers. The fixture supports one named director and one start, with no scene states, requests or direction changes.
