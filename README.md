# Studio

Every library of the stack in one Unity project: **tl** (time), **tl.unity.ui** (screens), **sv** (state),
**Gi** (space), **SA** (animation), **py** (physics), **inp** (input and replay) and **bond** (the glue between them). Open one project, pick a demo, press Play.
Both inp and py also run in plain .NET (see [Outside Unity](#outside-unity)).

## Designers: start here (no code)

The [designer guide](docs/designer-guide.md) walks through one mechanic at a time, with a setting to change and a result to check for each library.

On Windows, install **Git for Windows** and **Unity 7000.0.0a22** in Unity Hub. Automatic Editor installation
requires the Unity CLI.

In Unity Hub, sign in and activate your Unity license. Unity may ask you to accept the Editor Software Terms
separately. Run the setup command in **Git Bash** on Windows, or in your terminal on Linux.

```
git clone https://github.com/IAFahim/studio.git && cd studio && ./s g
```

The command gets the project and libraries, installs the pinned Editor if needed and the Unity CLI is available,
sets up the demos, and opens **Studio Showcase**. Press **Play**.

- On the first run, Unity imports the samples and builds their scenes. After that, `./s o` opens Unity again.
- You need git. studio and bond are public; if git cannot read a library, `./s g` says which one and how to log
  git in, and the owner can give you access.
- To set up from Unity Hub, run `./s i` from the cloned `studio` folder, then choose **Unity Hub > Add project
  from disk**, select `studio`, and choose **Studio > Set Up All Demos** in Unity.
- Needle runs in a separate Unity project. In Unity Hub, add `libs/needle-cs/unity/NeedleDemo`.

### Try input in two minutes

Choose **Studio > Build Input Lab** and press **Play**. Press **J** then **K** for Rising strike. Press **C** twice to take control of 100 units, then **P** to supply the same combo to the squad. Every recipient flashes. You can use the on-screen buttons or a gamepad.

Under **Studio > Demos > inp**, use **Moves**, **Controls** and **Lab settings** to edit the combo timing, bindings and squad size. See the [Input Lab walkthrough](docs/designer-guide.md#inp--build-and-tune-a-combo) or [view the squad in Play mode](https://github.com/IAFahim/studio/releases/download/media/input-lab-v1.png).

### The showcase

Studio Showcase presents timelines, influence, crowds, and stats. The scene runs on its own and every number
on the panel is live.

| Library | What you see |
|---|---|
| tl | the orange Leader walks a square on a timeline |
| Gi | the Leader spreads influence over a grid, and sensors read it |
| bond | 600 followers crowd round the Leader, steered by the field |
| sv | a unit is hit until its health runs low, then healed back. A pack rule boosts its Power when health runs low and shield is zero |
| tl.unity.ui | the panel on the left, which shows all of these numbers |

For [Animation Studio](docs/sa-demos.md), choose **Studio > Demos > com.sa.unity > Showcase and Crowd > Play**.
Press **Tour** to see the crowd, motion layers, foot planting on a moving step and a baked dance with live proportions.
In **Shape**, try **.saclip** or [assign your own clip](docs/sa-demos.md#bring-your-own-baked-motion). **Open sample**
keeps the original scene available. On Android, choose **SA ›** to switch between the animation demos.
For the [Android player](docs/android-playtest.md), use the scene indices printed in its build log.

For timeline playback, choose **Studio > Demos > sa-motion > Clip Switcher**. For IK and hit reactions, choose
**Studio > Demos > sa-motion > Reactions Demo** to see a ragdoll character that takes scripted hits, beside one that looks
at and reaches for moving targets.

To **edit physics without pressing Play**, choose **Studio > Demos**, search for **Puff Post** and click **Build and open**.
Turn on Timeline **Preview**, then scrub to frame 97. Move **Fold at 76** to frame 92 to make the courier miss the opening.
The [physics Timeline guide](docs/physics-timeline.md) covers five scenes, 32 blocks, collision presets, preview memory
and [export to a .NET host](Packages/com.iafahim.py.timeline/Server~/README.md).

For physics, choose **Studio > Build Py Demo** (or **Studio > Demos > py > Py Demo**) and press **Play**. py steps a
tower and a pyramid of boxes, balls rolling down a ramp, and falling capsules. Click a body to push it. **Rewind and
replay** (or **R**) puts every body back and replays your pushes, and the panel shows that every replayed tick gives
the same bits. Every object with a **Py Body** component under the **Py Demo** object is simulated: its shape is sized
by its scale, and a Mass of 0 makes it static, so you can duplicate, move and retune bodies with no code.

Two more py demos keep every number in a settings asset. **Studio > Build Py Grab Demo** lets you hold the left mouse
button on a crate and drag it with a soft spring. The spring has a force cap, so the light crates lift and the 150 kg
crate stays on the floor. **Studio > Build Py Surfaces Demo** puts ice, mud and grass into one py mesh, one surface per
triangle. Crates and cars start at the same speed and stop in different places, and rubber on ice uses a material pair
override. The **Grab settings** and **Surface settings** buttons in the Studio window open the assets.

Find a player action in the [Py mechanics guide](https://github.com/IAFahim/py/blob/85a004db48b5b10860ac6f32a6ef968c2a28006f/docs/MECHANICS.md) to open the corresponding C# example.
The [multiplayer guide](https://github.com/IAFahim/py/blob/85a004db48b5b10860ac6f32a6ef968c2a28006f/docs/MULTIPLAYER.md) covers delayed commands, driver changes and rewind.
Use the [performance measurements](https://github.com/IAFahim/py/blob/85a004db48b5b10860ac6f32a6ef968c2a28006f/docs/PERF.md) to choose a prediction history size.

To try the [offline Py lab](https://github.com/IAFahim/py/blob/85a004db48b5b10860ac6f32a6ef968c2a28006f/docs/SHOWCASE.md), install the .NET 10 SDK and Node.js.
From the Studio checkout run `cd libs/py/tools/Py.Showcase`, `npm ci` and `npm run build`.
Open `dist/Py-Showcase.html` in Chromium. Scrub through 21 recorded physics experiments or play the interactive examples.
The arcade runs Py locally in WebAssembly.

Each library also has demos of its own. Choose **Studio > Demos**: the Studio window lists them, grouped by library.
Watch the silent loop just under the title. The captions point out the important moment. **Shows**, **Changes** and **Try it** tell you what to look for and what to change. The buttons below the loop switch between takes and stills. Turn off **Play previews** to pause. The window fetches media for visible cards, keeps downloaded files in `Library/Studio/Previews` and releases textures as you scroll away. Playback pauses while a demo runs. A missing or offline preview shows **No preview**. You can still open the scene. Use **Refresh** to retry.

To refresh previews, close this checkout’s Editor, build the demos with `./s d` and run `./s p` with graphics enabled. The preview recorder uses Vulkan on Windows and Linux. `STUDIO_PREVIEW_ONLY='Input Lab' ./s p` selects just the input demo. Adjust timing, crops and input in `eng/preview-shots.json`. Coordinates are fractions from the top left of the full frame. Inspect the JPG sheets and corresponding PNGs in `Logs/previews`. The recorder checks for movement before drawing the pointer. Check the log for each successful take before [publishing new media](docs/previews/README.md).

Each shot samples 40 frames beginning at `Start` over `Seconds` of game time. `Zoom` sets camera magnification and `ShiftX` and `ShiftY` move the subject horizontally and vertically. `Background` replaces the sky for contrast. `CropX`, `CropY` and `CropWidth` select a rectangle at the original aspect ratio. `Steps` specify keys or a pointer position and button state at a time in seconds. These changes last only for that capture.

For the Gi samples, `Field` marks live simulation data on the recording. Read shows the moving motes, Stealth tracks the player, and Territory colors banners by strength while taking one emitter offline at a time. The scene assets stay unchanged.

**Set Up All Demos** imports missing samples and builds demos that have no generated files yet. It runs only the
**Build** menu items of the imported samples, never their Reset or Export items. Use
**Reset Sample...** on an imported sample to replace it with the package version. To regenerate the Showcase,
choose **Studio > Rebuild Showcase...** and save the scene when you want to keep the changes.
Run custom builders listed in **Studio > Settings > More Builders** from their own menus in Unity.

Set Up All Demos also runs **Bond > Elements > Build Elements Playground**, which saves `Assets/BondElements`. In the
playground a torch lights the field and the fire spreads with the wind, so the crate downwind burns before the closer
crate upwind. When the dry grass has burned out, the wet shore tiles survive and the soaked crate is still wet. A
strike charges the fence posts and the wet pond tiles. Every value lives in the materials, tuning and world assets
next to the scene, and the
[elements guide](https://github.com/IAFahim/bond/blob/84b1708c4b75563687655654c9b39dd9c27d5c0c/docs/ELEMENTS.md)
explains each one.

When upgrading an older checkout, **Studio > Set Up All Demos** can refresh known, unmodified copies of the
Clip Switcher and Reactions control scripts. It preserves edited copies. Run it in the Editor before the CLI
checks if those scripts came from an older package.

Before compiling, testing or building demos, `./s` checks that C# and assembly files in imported library samples match
their package sources. It reports changed, missing and unmatched code and stops before Unity starts. The check leaves
your files in place. To keep your changes, back up the sample outside `Assets` and compare the listed code with its
package. Move custom files to a separate folder in Unity and keep obsolete package code outside `Assets`.
Use **Studio > Demos > Reset Sample...** after backing up when you want to replace an entire imported sample.
A fresh Studio checkout can run the gate against clean sample imports.

## Share an offline designer guide

After `./s i`, run `python3 eng/guide/build-guide.py` on a machine with Python 3.10+ and
MD4C's `md2html` on the path. Share the resulting `Logs/studio-designer-guide.html`.
It embeds the setup, recipes, reviewed Studio frames and library examples. Select **View full size**
to check values in a screenshot. Only links to external sources need a connection.
Use `--output path/to/guide.html` to choose another destination.

## Verification and package independence

See [verification results and remaining limits](docs/verification.md) for the Windows and Linux runs, graphics coverage and managed ECS systems.

After `./s i`, run `python3 eng/audit-unity-packages.py` from the Studio root. The report lists
cross-library assembly references. When an assembly uses a package version symbol in a C# conditional,
the audit asks for a build with and without that provider. The presence of a conditional alone cannot
prove that every reference is guarded.
It also flags runtime classes that directly inherit managed ECS types. Each finding includes a path.
A graphics or editor bridge may need a managed Unity API, so check how the class is used before changing it.

The audit reads the installed local packages, assembly definitions and C# declarations. It cannot prove that a
job executed as native code. Run `./s ci` for Unity’s Burst probes, worker tests and scene checks. Exit code
`1` from the audit means findings need review. Exit code `2` means the audit could not read the project completely.

Both Unity queues also run this review before starting the Editor.

```sh
python3 eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt
```

This mode still prints every finding. It fails when a local package is missing from `testables`,
an assembly has an unguarded dependency, or it finds a new cross-library integration, conditional
reference or managed ECS declaration outside the [review list](eng/unity-package-review.txt).
The list records assembly names and symbols. When the source behind a conditional changes,
compile it with and without the provider before updating the list. Remove entries that the audit
reports as obsolete. The queue saves the report in `packages.log`.

## The `s` command

Type `./s` alone for a menu. One letter is enough, and small typos are fine.

| Key | Does |
|---|---|
| `g` | everything at once: get the libraries, install Unity if needed, build the demos, open the showcase |
| `i` | get the libraries into `libs/` (after cloning) |
| `d` | import missing samples and build demo scenes and the Showcase for the first time |
| `o` | open Unity on the showcase, with the Studio window |
| `s` | show which commit each library is on, and whether it has edits |
| `u` | move every library to its latest `main` |
| `c` | compile everything and count errors and warnings |
| `t` | run every library's Unity tests together with Python 3 validating the results |
| `pins` | check that the library checkouts are clean and match Studio's recorded commits |
| `graphics` | run the full Unity gate, then rerun the tests that skipped for lack of graphics and require every one to pass |
| `ci` | compile, build demos and run EditMode and PlayMode, requiring the Showcase and its panel to pass. See [running CI on a licensed PC](docs/multi-pc.md#unity-gate-in-github-actions) |
| `n` | run standalone checks for libraries with .NET targets (needs .NET SDK 10.0.404 or a later 10.0.4xx, and Python 3, about 35 minutes, longer on the first run) |
| `q` | quit the menu |

On a fresh checkout with the libraries initialized, `./s t` compiles the generated Timeline menus before running tests. It reuses the existing Unity compilation cache on repeat runs.

## What is inside

| Library | Folder | What it gives you |
|---|---|---|
| tl | `libs/tl` | timelines a designer draws, and packs of clips (Motion, Influence, Stats, Inventory, Force, Clock) |
| tl.unity | `libs/tl.unity` | tl inside Unity: Timeline window authoring, SubScene baking, Burst playback |
| tl.unity.ui | `libs/tl.unity.ui` | UI Toolkit screens driven by timelines (HUD, menus, inventory, cards) |
| sv | `libs/sv` | state: stats, events and rules in JSON packs |
| Gi | `libs/grid-influence` | influence fields: emitters, sensors, crowds that steer by the field |
| SA | `libs/com.sa.unity`, `libs/sa-motion`, `libs/sa-inbetween` | skeletal animation, baked motion and Timeline, motion matching (**Studio > Demos > more demos > Motion Matching Demo**), IK and hit reactions |
| bond | `libs/bond` | commands and rules, and the playgrounds that put the others together |
| [inp](https://github.com/IAFahim/inp) | `libs/inp` | fixed-tick input, Timeline windows, possession, combos and rollback. **Studio > Build Input Lab** creates a playable example |
| py | `libs/py` | deterministic physics: rigid bodies, queries, characters and vehicles. Its Unity package is installed and tested; *Studio > Build Py Demo* shows its rigid bodies and deterministic replay |
| humanoid-clips | `libs/humanoid-clips` | the characters and animation clips the SA demos play |

Each library keeps its own repository, history and README; this project only brings them together. A change you make
in `libs/<library>` is used at once by every demo and test here.

## Outside Unity

Most of the stack is plain C#: it builds and runs with the .NET 10 SDK (10.0.404 or a later 10.0.4xx: tl and sa-motion pin the 10.0.4xx band in `global.json`, and `./s n` looks for no other), with no Unity installed.
`./s n` runs standalone checks for libraries with .NET targets at the commits this project pins, then the tests where
the libraries run together. For Unity packages and scenes, use `./s t`. Needle checks its answers against reference files
made by its Python tools. The first `./s n` makes them
(15-25 minutes, in a Python venv under `Logs/s`), later runs reuse them.

| Library | Runs in plain .NET | Needs Unity |
|---|---|---|
| tl | all of it: timelines, packs, the generator, the tools | nothing |
| tl.unity | the plain kind generator | Timeline window authoring, SubScene baking, Burst playback |
| tl.unity.ui | `com.tl.ui`: what each UI clip writes and how clips combine | `com.tl.unity.ui`: drawing with UI Toolkit |
| sv | the engine: packs, rules, the frame loop, rewind, the v4 columns, the web designer | the Burst and Entities adapters |
| Gi | grids, layers, stamps, sensing, file formats, validation | the Entities components, bakers and drawing |
| SA (`sa-motion`) | clip playback and blending, inertialization, the humanoid rig contract, balance and hit reactions | the Unity packages in `sa-motion/packages`: the bridge, ragdoll, IK, Timeline clips and layered motion matching |
| SA (`com.sa.unity`) | nothing: it is the Unity runtime (skinning on the GPU, Unity.Mathematics) | all of it |
| humanoid-clips | nothing: animation assets and their editor | all of it |
| bond | the core, rule checks, the generator, and the glue to sv, tl, Gi, SA, py and Needle | the ECS systems, the HUD, the playgrounds |
| inp | recognition, input routing, network tape, prediction, replay and the optional Bond / sv / tl example | action bindings, the Entities adapter, Input Lab and tl window clips |
| py | all of it: shapes, queries, rigid bodies, joints, characters and vehicles | `com.iafahim.py`: the Entities adapter |
| needle-cs | the language model runtime and its tool calls | its Unity package and demo |

To run just the input checks after `./s i`, use the following commands from the Studio root.

```sh
dotnet test libs/inp/inp.slnx -c Release
dotnet run --project libs/inp/samples/Standalone -c Release
dotnet run --project libs/inp/samples/Studio -c Release
dotnet run --project libs/inp/benchmarks/Inp.Bench -c Release -- --network
```

The Studio example routes a combo to two actors. A Bond rule changes sv Power and starts tl playback. Correcting a late input removes and then reinstates both effects. [See the replay contract](https://github.com/IAFahim/inp/blob/main/docs/studio.md).

What proves they work together, in plain .NET (bond's `tests/Bond.Integration.Tests`):

- **One frame of everything.** `SynergyFrameTests` runs 4,096 units through sv, tl, Gi, SA and bond in one frame:
  0 B allocated once warm, every low-health rule fire runs, a 30-frame rewind lands on the same state in every
  library, and two runs give the same result. On one core it takes about 0.29 ms for 1,024 units, 0.67 ms for
  4,096 and 2.9 ms for 16,384 (sv's step is the largest part, then SA, then tl).
- **The same as Unity.** `UnitySmokeParityTests` plays the sv playground's smoke script with the Unity package's
  own generated tables and prints the line the Unity Editor prints:
  `BOND_SV_SMOKE frame=300 digest=0xF952A19D3FFBFB14 bond=0xBAD7036EDAA1BA42 replay=same rules=hash-ok fires=1`.

### Measure replay on an Android phone

Use Linux x86-64 with .NET 10.0.404, Python 3, adb, an Android NDK and an authorized
ARM64 phone with AES, CRC, SHA1 and SHA2 instructions. Set `ANDROID_NDK_HOME` to the
NDK root if it is outside `~/.android-sdk/ndk/android-ndk-r27d`. Set `ANDROID_SERIAL`
when more than one device is connected.

```sh
eng/phone/publish.sh e0deca8
eng/phone/publish.sh
python3 eng/phone/run.py --mask 80 --baseline eng/phone/bin/baseline/Studio.Phone
```

The first command compiles an older Bond revision against the same replay and sibling
libraries. Skip it and omit `--baseline` to measure just the current checkout. Mask
`80` selects CPU 7. Choose a valid hexadecimal mask for your phone or omit it to let
Android schedule the run. Each process runs the same assertions as the integration
test. The runner checks all five state digests, health, power, 65,536 rule firings
and zero warm allocations. It removes its temporary files from the phone on exit.
On devices with `simpleperf`, add `--counters` for user-mode instructions and CPU
cycles. These include startup, both scripts, warmup, and replay, so collect them
separately from uninstrumented timing.

On an OPPO CPH2819, two sets of seven alternating process pairs gave these medians
for 4,096 units, 240 measured frames and a 30-frame rewind.

| NativeAOT replay | Bond e0deca8 | Bond 2a6829a |
|---|---:|---:|
| Time per frame | 891.1 µs | 762.9 µs |
| Peak resident memory (VmHWM) | 168.12 MiB | 45.22 MiB |

This measures the simulation in a standalone process. Unity rendering and app startup
are outside the measurement. Identical animation rows can share a rewind image.
Different rows need separate storage, and a previously expanded ring slot keeps
its capacity for reuse.

## Nothing shows? Check these

- **`./s g` says the Unity command line tool is missing.** Run the line it prints, open a new terminal, then run
  `./s g` again. You can also install Unity 7000.0.0a22 with Unity Hub. For an Editor installed on another drive,
  Git Bash accepts `UNITY="D:/Unity/Editors/7000.0.0a22/Editor/Unity.exe" ./s g`.
- **A folder in `libs/` is empty.** Run `./s i`.
- **`./s i` fails on a library.** It prints which one. Check that git can reach GitHub; if that library is private,
  ask the owner for access, then run `gh auth login && gh auth setup-git`.
- **The Studio window says no demo is set up.** Click **Set Up All Demos** in it, or run `./s d`.
- **A demo has no Play button.** It is set up by hand; click **Read how it works** next to it.
- **To see skeletal animation**, play **Showcase and Crowd** or **sa-motion > Clip Switcher**. Clip Switcher
  and the Reactions Demo use the bundled Humanoid Clips characters. The Kyle version of the Reactions demo
  (**Tools > SA > Build Reactions Demo**) needs Robot Kyle, a separate asset, so Set Up All Demos skips it.
