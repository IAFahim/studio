# Export JSON from a Studio demo

To take a crowd's starting settings or a ball's launch impulse into your own code, open **Studio > Demos** and choose **Open** on the card. In Edit mode, select the authoring object. Open **Studio > Export JSON...**, find its row, click **Export...** and choose an existing parent folder outside the project.

Use a fresh parent each time. Studio names the output folder after the writer ID. For example, Gi writes `/tmp/crowd/com.gi.entities/gi.json` under `/tmp/crowd`. If the button says **Unavailable**, check your selection and click **Refresh**. Export rechecks the data.

## Two exports to try

**Grid Influence.** Open the [Crowd sample](https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples) and its authoring SubScene for editing. Select the enabled **Gi Profile Authoring** object and export **Gi influence field**. Choose `/tmp/crowd` as the parent. From Studio’s root with .NET 10, pass the folder containing `gi.json` to the [reader](https://github.com/IAFahim/grid-influence/blob/9babf173e673ab68e123a537a437a9da242df991/samples/profile/Program.cs).

```sh
dotnet run --project libs/grid-influence/samples/profile -c Release -- "/tmp/crowd/com.gi.entities"
dotnet test libs/grid-influence/unity/tests/Gi.Entities.Columns.Tests -c Release -m:1 --filter FullyQualifiedName~ProfileExportTests
```

The reader builds the field, places emitters at their full authored gain and calls `World.Process` once. It prints each layer’s peak and cell per grid. For one Crowd export it read three actors and two stamps. `CrowdGoalLayer` peaked at 360 in cell (27, 30). If `samples.json` is present, the reader also prints the settings. Our `Agents` row requested 4,000 agents with seed 7. Your host spawns and moves them.

The `ProfileExportTests` command uses the bundled Beacon files to check how the field changes. The sensor reads 21 after a deposit and 0 after its removal. The tests also check the player’s step and run gains and reject an invalid grid.

For a field with no actors, select the **Gi Profile** asset and export just `gi.json`. With **Gi > Export JSON Folder** pick an empty folder and pass that same folder to the reader. The sample accepts version 1, up to 16 MiB per file and at most 1 GiB of estimated worst-case field storage.

When sensing in your own code, `World.TrySenseNearest` reports whether one grid covers the search disk. At threshold 1, require `complete && value >= 1` for a fully covered hit. A covered miss gives `true`, `short.MinValue` and the query point. Near an edge you can get `false` with a match in the covered part.

**Py Timeline.** Open **Momentum Relay**, expand **Relay Bodies** for editing and select **Momentum Relay** inside it. Stop Timeline preview and export **Py Physics Timeline**. Follow the striker's start in `py.rig.json` to `01   Roll` via `tl.project.json`. Preserve spaces in filenames. The first push starts at tick 18 with `NewtonSeconds.x = 4.9`. The sensor starts Boost and sends Open gate to the shutter. Give actors unique relative paths and Timelines distinct filenames.

Replace the quoted Relay path with your own export folder.

```sh
dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --json "/tmp/relay/com.iafahim.py.timeline"
dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --json-proof
dotnet test eng/Binding.Tests -c Release -m:1
```

The [Py reader](../Packages/com.iafahim.py.timeline/README.md) bakes the tracks, resolves the rig and steps once. The Relay capture gave 11 actors at 60 Hz. The separate `--json-proof` varies the mass and impulse. For 6 N·s, horizontal speed from rest goes from 3 to 2 m/s when mass rises from 2 to 3 kg. The [TL and SV test](../eng/Binding.Tests/README.md) binds a named clip to an entity. Editing the name and interval moves protection from Player on ticks 2 and 3 to Ally on ticks 1 and 2.

## Find a writer

Every library keeps its own menu. For commands without a menu path, use the selected asset or component's Inspector menu. The sv pack buttons live in its authoring window. The filenames below apply to Studio. Direct commands can ask for a file or an empty folder.

| Studio row and folder ID | What to select | Standalone command | Files and contents |
| --- | --- | --- | --- |
| **Gi influence field**<br>`com.gi.entities` | Gi Profile asset or an enabled Gi Profile Authoring object with a profile in a loaded scene. | **Gi > Export JSON Folder** | `gi.json` · Authored samples can add `samples.json`. |
| **Py Physics Timeline**<br>`com.iafahim.py.timeline` | Py Timeline Scene object in Edit mode. Enable Play On Awake on a child body director. Stop preview. | **Export Physics Timeline JSON...** | `py.rig.json` · Plus `tl.project.json` and one `.json` per listed Timeline. |
| **Py physics scene**<br>`com.iafahim.py` | One configured `PyWorldAuthoring` in the active scene with Entities installed. | **Tools > py > Export scene JSON** | `physics.json` · Supported bodies, constraints and world settings. |
| **Tl timelines and scene**<br>`com.tl.unity.timeline` | Tl Timeline assets in Project or scene objects with Tl directors below them. Clear selection to scan loaded scenes. | **Tl > Export** or **Tl > Export Scene JSON** | `tl.project.json` · One file per Timeline. Scene export adds `export.scene.json` and possibly `export.ui.json`. |
| **sv pack and starting scenario**<br>`com.sv.unity.v4` | Load a pack in **Window > sv > Pack Authoring**. Clear selection for the pack or select an enabled Sv World Authoring object with a matching namespace. | **Export pack JSON** or **Export pack + selected world JSON** | `values.sv.json` · Plus `rules.sv.json`, `cards.sv.json`, `templates.sv.json` and, with a world, `initial.scenario.json`. |
| **sv Columns pack and starting entities**<br>`com.sv.columns.entities` | Enabled Columns World Authoring object with a standalone pack and uniquely named entities in the scene. | **Export Columns JSON** | `pack.json` · Plus `initial.json` with templates and lane overrides. |
| **Input program**<br>`com.iafahim.inp` | One Input Program asset and optionally one Input Bindings asset. | **Tools > inp > Export input JSON** | `input.json` · Checks, routes and optional action bindings. |
| **SA rig and animation settings**<br>`com.sa.unity` | Object with Rig Authoring and resolved clips with unique keys. | **Tools > SA > Export Rig JSON...** | `rig.json` · Bone paths, clip keys, masks and settings. |
| **Humanoid Clips catalog**<br>`com.humanoid.clips` | `UAL1_Standard.fbx`, `UAL2_Standard.fbx` or a clip from either. Install both models. | **Tools > Humanoid Clips > Export Catalog...** | `humanoid-clips.json` · Names, lengths, rates and loop flags from both models. |
| **Needle Agent**<br>`com.needle.inference` | One Needle Agent asset with Model and Tool Set assigned. Requires Needle. | **Needle > Export Agent JSON...** | `agent.json` · Agent settings, tool schema and model filename. |
| **Bond Playground**<br>`com.bond.unity.playground` | Bond Playground Config asset. | **Export Bond JSON...** | `playground.json` · Settings and verbs. |
| **Bond Lego World**<br>`com.bond.unity.lego-world` | Bond Sv Lego World Settings asset with a named cast. | **Export Bond JSON...** | `lego-world.json` · Pack, cast and starter rule. |
| **Bond Armed Rules**<br>`com.bond.unity.armed-rules` | Bond Sv Lego Playground object in Play mode. Arm custom rules using template names. | **Export armed rules JSON...** | `rules.bond.json` · Armed custom rules. |
| **Bond Elements Stage**<br>`com.bond.unity.elements` | Bond Elements Stage object in Edit mode. Assign Law, Materials, Tuning, World, Presentation and a renderer for each item. | **Export Bond JSON...** | `stage.json` · Starting layout and materials. |

Bond's optional tools need the corresponding providers. Supply Needle weights and animation assets separately. Input action IDs and actor paths need bindings in the host. The shared window runs only in the Editor. Each library owns its format and playback rules. Its optional `Editor/Studio/` assembly loads when `com.iafahim.studio.editor` enables `STUDIO_AUTHORING`.

## What survives export?

For writer *i*, take a valid selection *x* with supported features, unique keys and values in range. Its projection *Pᵢ(x)* contains the fields, ordering and logical bindings the format represents, at the documented units and precision. Crowd stores a seed and spawn count. Different live positions can give the same projection.

For a matching schema version, reader *Dᵢ* and writer *Eᵢ*, check **Dᵢ(Eᵢ(v)) ≡ v** for supported *v = Pᵢ(x)*. If each scalar survives to the specified precision, arrays retain their order and keys resolve uniquely under the same bindings, records agree field by field. Renaming an actor can break a path. These checks cover selected readers and behaviors. Byte equality and scene reconstruction require separate evidence.

In the [catalog](../Packages/com.iafahim.studio.editor/Editor/JsonExportCatalog.cs), each ID has nonempty dot-separated segments of lowercase ASCII letters, digits or hyphens. The first valid claim reserves that ordinal key. A duplicate removes its entry and the reservation blocks all later claims. Hence each ID selects at most one writer. For *n* candidates with bounded names and IDs, cold lookup pays Unity type discovery, reflection and constructors plus expected O(n log n) work for validation and two sorts. The cache retains O(n) entries. Warm lookup hashes the key and averages O(1) probes. Refresh visits each writer and pays its selection cost, including any scene scans.

The [publisher](../Packages/com.iafahim.studio.editor/Editor/JsonPublisher.cs) checks eligibility, stages in a sibling directory and rejects links. It requires at least one JSON file and validates every JSON file as UTF-8 and JSON before moving the directory once. Cancellation skips writing. Writer or validation failure triggers cleanup. An existing destination blocks publication. Cleanup can fail on I/O errors. This assumes trusted writers on a local filesystem, with no crash or concurrent tampering. With bounded path lengths, validating *f* entries and *b* JSON bytes takes O(f + b) work. It buffers one file at a time, plus traversal state.

## Return from a demo

Save all scenes, including untitled ones. Exit Play and Prefab modes and wait for imports. In [Studio > Demos](../README.md#the-demos), click **Import** if needed. **Open** loads the scene and **Play** also starts it. Stop Play and save your edits before switching cards or clicking **Unload demo** to return home.

To stay in the demo, choose **Keep scenes...**. **Cancel** preserves the return point. **Keep scenes** forgets it and leaves the current scenes open.

While Studio holds your return point or is entering or running Play mode, it disables **Set Up All Demos**, **Build Animation Studio**, **Build Motion Matching Demo**, **Enable Motion Matching Foot Lock** and **Build Input Lab**. It also disables **Build** and **Rebuild** for the Py, Py Grab and Py Surfaces demos and **Build** for the Py Timeline, Joint, Drive, Runner and Post demos. In Edit mode, unload the demo or confirm **Keep scenes...** to use those commands again. **Rebuild Showcase...** asks before switching. Cancelling leaves the current demo open.

Let *S* list scene paths, GUIDs, loaded and active flags in order. [Opening A](../Packages/com.iafahim.studio.editor/Editor/DemoScenes.cs) records *S*. Each switch checks the clean demo setup and retains *S*, changing only the expected demo list. By induction **Unload(Open B(Open A(S))) = S** when operations succeed, scene identities persist and you keep the same Editor session. **Unload demo** checks equality after restoration. Saved edits, imports, selection and Undo history lie outside *S*.

If you changed the setup by hand, restore it or choose **Keep scenes...**. Restore missing scenes with their original `.meta` files. A failed build tries to restore the previous clean setup. If it leaves dirty scenes open, save the work. Saving an untitled scene can change its identity and block unloading. In that case keep the scenes and reopen the originals manually.

Run **StudioExportTests**, **JsonExportCatalogTests** and **DemoSceneTests** in Edit Mode for installed IDs, publication failures and scene restoration. See [how to add an optional adapter](../README.md#add-a-library-to-the-editor-tools).
