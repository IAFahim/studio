# Studio

Every library of the stack in one Unity project: **tl** (time), **tl.unity.ui** (screens), **sv** (state),
**Gi** (space), **SA** (animation) and **bond** (the glue between them). Open one project, pick a demo, press Play.

## Designers: start here (no code)

Copy this one line into a terminal (on Windows, into **Git Bash**) and press Enter:

```
git clone https://github.com/IAFahim/studio.git && cd studio && ./s g
```

It gets the project and every library, installs Unity **7000.0.0a22** if you do not have it, builds every demo and
opens Unity on the **Studio Showcase** scene. Press **Play**.

- Unity asks you to accept its licence while it installs. Read it and answer: `./s` never answers for you.
- The first run takes a while (Unity downloads, then every demo builds). After that, `./s o` opens Unity again.
- You need git, and read access to `IAFahim/studio` and `IAFahim/bond` (both private): ask the owner. If git cannot
  read a library, `./s g` says which one and how to log git in.

### The showcase

One scene runs every library at once. There is nothing to press, and every number on the panel is live.

| Library | What you see |
|---|---|
| tl | the orange Leader walks a square on a timeline |
| Gi | the Leader spreads influence over a grid, and sensors read it |
| bond | 600 followers crowd round the Leader, steered by the field |
| sv | a unit is hit until its health runs low, then healed back; a pack rule boosts its Power when health runs low |
| tl.unity.ui | the panel on the left, which shows all of these numbers |

SA is not in the scene: its demos need character models these packages do not ship.

Each library also has demos of its own. Choose **Studio > Demos**: the Studio window lists them, grouped by library.
Click **Play** next to one.

## The `s` command

Type `./s` alone for a menu. One letter is enough, and small typos are fine.

| Key | Does |
|---|---|
| `g` | everything at once: get the libraries, install Unity if needed, build the demos, open the showcase |
| `i` | get the libraries into `libs/` (after cloning) |
| `d` | import every library's samples and build their demo scenes and the showcase |
| `o` | open Unity on the showcase, with the Studio window |
| `s` | show which commit each library is on, and whether it has edits |
| `u` | move every library to its latest `main` |
| `c` | compile everything and count errors and warnings |
| `t` | run every library's tests together |
| `n` | run every library outside Unity, in plain .NET (needs .NET SDK 10.0.404 or newer and Python 3, about 35 minutes; the first run takes longer) |

## What is inside

| Library | Folder | What it gives you |
|---|---|---|
| tl | `libs/tl` | timelines a designer draws, and packs of clips (Motion, Influence, Stats, Inventory, Force, Clock) |
| tl.unity | `libs/tl.unity` | tl inside Unity: Timeline window authoring, SubScene baking, Burst playback |
| tl.unity.ui | `libs/tl.unity.ui` | UI Toolkit screens driven by timelines (HUD, menus, inventory, cards) |
| sv | `libs/sv` | state: stats, events and rules in JSON packs |
| Gi | `libs/grid-influence` | influence fields: emitters, sensors, crowds that steer by the field |
| SA | `libs/com.sa.unity`, `libs/sa-motion` | skeletal animation, motion matching, IK and hit reactions |
| bond | `libs/bond` | commands and rules, and the playgrounds that put the others together |

Each library keeps its own repository, history and README; this project only brings them together. A change you make
in `libs/<library>` is used at once by every demo and test here.

## Outside Unity

Most of the stack is plain C#: it builds and runs with the .NET 10 SDK (10.0.404 or newer), with no Unity installed.
`./s n` runs each library's own .NET checks at the commits this project pins, then the tests where the libraries run
together. needle-cs checks its answers against reference files made by its Python tools: the first `./s n` makes them
(15-25 minutes, in a Python venv under `Logs/s`), later runs reuse them.

| Library | Runs in plain .NET | Needs Unity |
|---|---|---|
| tl | all of it: timelines, packs, the generator, the tools | nothing |
| tl.unity | the plain kind generator | Timeline window authoring, SubScene baking, Burst playback |
| tl.unity.ui | `com.tl.ui`: what each UI clip writes and how clips combine | `com.tl.unity.ui`: drawing with UI Toolkit |
| sv | the engine: packs, rules, the frame loop, rewind, the v4 columns, the web designer | the Burst and Entities adapters |
| Gi | grids, layers, stamps, sensing, file formats, validation | the Entities components, bakers and drawing |
| SA (`sa-motion`) | clip playback and blending, inertialization, the humanoid rig contract, balance and hit reactions | the Unity bridge and ragdoll packages in `sa-motion/packages` |
| SA (`com.sa.unity`) | nothing: it is the Unity runtime (skinning on the GPU, Unity.Mathematics) | all of it |
| humanoid-clips | nothing: animation assets and their editor | all of it |
| bond | the core, rule checks, the generator, and the glue to sv, tl, Gi, SA and Needle | the ECS systems, the HUD, the playgrounds |
| needle-cs | the language model runtime and its tool calls | its Unity package and demo |

What proves they work together, in plain .NET (bond's `tests/Bond.Integration.Tests`):

- **One frame of everything.** `SynergyFrameTests` runs 4,096 units through sv, tl, Gi, SA and bond in one frame:
  0 B allocated once warm, every low-health rule fire runs, a 30-frame rewind lands on the same state in every
  library, and two runs give the same result. On one core it takes about 0.29 ms for 1,024 units, 0.67 ms for
  4,096 and 2.9 ms for 16,384 (sv's step is the largest part, then SA, then tl).
- **The same as Unity.** `UnitySmokeParityTests` plays the sv playground's smoke script with the Unity package's
  own generated tables and prints the line the Unity Editor prints:
  `BOND_SV_SMOKE frame=300 digest=0x2794B8B92372276B bond=0xBAD7036EDAA1BA42 replay=same rules=hash-ok fires=1`.

## Nothing shows? Check these

- **`./s g` says the Unity command line tool is missing.** Run the line it prints, open a new terminal, then run
  `./s g` again. Or install Unity 7000.0.0a22 with Unity Hub, or set `UNITY` to the path of your editor.
- **A folder in `libs/` is empty.** Run `./s i`.
- **`./s i` fails on `libs/bond`.** bond is a private repository: you need access to `IAFahim/bond`.
- **The Studio window says no demo is set up.** Click **Set Up All Demos** in it, or run `./s d`.
- **A demo has no Play button.** It is set up by hand; click **Read how it works** next to it.
- **SA demos have no scene.** They need character models that are not in these packages (they live in the `sa`
  workspace).
