# Studio

Every library of the stack in one Unity project: **tl** (time), **tl.unity.ui** (screens), **sv** (state),
**Gi** (space), **SA** (animation) and **bond** (the glue between them). Open one project, pick a demo, press Play.

## Designers: start here (no code)

You need Unity **7000.0.0a22** (install it with Unity Hub) and git. On Windows, type the commands in **Git Bash**.

1. Get the project and its libraries:

   ```
   git clone https://github.com/IAFahim/studio.git
   cd studio
   ./s i
   ```

2. Build every demo (a few minutes the first time):

   ```
   ./s d
   ```

3. Open Unity:

   ```
   ./s o
   ```

   The **Studio** window opens. It lists every demo, grouped by library. Click **Play** next to one.
   Closed the window? Choose **Studio > Demos** from the menu bar.

Try it: in the Studio window, find **bond > more demos > Bond Influence Playground** and click **Play**. An orange Leader
walks a square and 600 followers crowd round it.

## The `s` command

Type `./s` alone for a menu. One letter is enough, and small typos are fine.

| Key | Does |
|---|---|
| `i` | get the libraries into `libs/` (after cloning) |
| `d` | import every library's samples and build their demo scenes |
| `o` | open Unity with the Studio window |
| `s` | show which commit each library is on, and whether it has edits |
| `u` | move every library to its latest `main` |
| `c` | compile everything and count errors and warnings |
| `t` | run every library's tests together |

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

## Nothing shows? Check these

- **`./s` says Unity 7000.0.0a22 is not installed.** Install that version with Unity Hub, or set `UNITY` to the path
  of your editor.
- **A folder in `libs/` is empty.** Run `./s i`.
- **`./s i` fails on `libs/bond`.** bond is a private repository: you need access to `IAFahim/bond`.
- **The Studio window says no demo is set up.** Click **Set Up All Demos** in it, or run `./s d`.
- **A demo has no Play button.** It is set up by hand; click **Read how it works** next to it.
- **SA demos have no scene.** They need character models that are not in these packages (they live in the `sa`
  workspace).
