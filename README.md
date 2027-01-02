# Studio

Studio is a Unity project full of small demos you can play and change. There are more than 40, built on twelve game libraries.

![Finn the courier lands on the far pier and a green tick pops up. The scene is Puff Post, one of the demos in Studio.](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png)

*This is Puff Post, one of the physics demos. Finn the courier floats up on a fan, shrinks to fit through the gate, and lands on the other pier with the mail.*

Most games need the same things, like health, animation, physics, menus and crowds. Each library does one of those jobs, so you don't have to build it from zero. Studio is where you can try them before you use them:

- **Play the demos.** Open one, press Play, and watch it or take control.
- **Change them.** Type a new number in Unity and see what happens. You don't have to write any code, and if you break a demo, you can reset it.
- **Use the libraries in your own game.** Each one has its own page that shows how to add it.

## Contents

This page is all of Studio's documentation. Start at the top if you're new, or jump to what you need.

- [Start here, without code](#designers-start-here-no-code)
- [Use the packages in your own Unity project](#use-the-packages-in-your-own-unity-project)
- [The libraries](#the-libraries)
- [The demos](#the-demos)
  - [Studio Showcase](#studio-showcase) and [five physics scenes](#five-physics-scenes)
  - [Timelines](#tlunity-timelines), [menus and screens](#tlunityui-menus-and-screens), [health and damage](#sv-health-and-damage), [crowds and guards](#grid-influence-crowds-and-guards)
  - [Game rules](#bond-game-rules), [character animation](#character-animation), [physics](#py-physics), [buttons and combos](#inp-buttons-and-combos), [typed orders](#needle-cs-typed-orders)
- [Something not working?](#something-not-working)
- [Change a demo](#change-a-demo)
- [Build your own scene](#build-your-own-scene)
  - [Play two characters from Timeline](#play-two-characters-from-timeline), [walk and jump from a script](#walk-and-jump-on-ordinary-gameobjects), [replay physics tracks from a script](#replay-authored-physics-tracks-from-a-script), [export a Scene World](#send-this-scene-world-to-a-net-program)
  - [A physics scene](#build-a-physics-scene), [a crowd that runs away](#make-a-crowd-run-away), [four smaller things](#four-smaller-things-to-build)
- [Use the libraries without Unity](#use-the-libraries-without-unity)
  - [Export a demo's settings as JSON](#export-a-demos-settings-as-json), [a guard that blocks two hits](#a-guard-that-blocks-two-hits), [a physics scene on a server](#run-a-physics-scene-on-a-server)
- [Put the demos on your phone](#put-the-demos-on-your-phone)
- [How fast it is](#how-fast-it-is)
- [All the commands](#all-the-commands)
- [Work on Studio's code](#work-on-studios-code)
  - [Try the packages in an empty project](#try-the-packages-in-an-empty-project), [where each library lives](#where-each-library-lives), [add a library to the Editor tools](#add-a-library-to-the-editor-tools), [update an older checkout](#update-an-older-checkout)
  - [Change a library](#change-a-library), [test your change](#test-your-change), [make new pictures](#make-new-pictures)
- [What's been tested, and what hasn't](#whats-been-tested-and-what-hasnt)

## Designers: start here (no code)

You need a Windows or Linux PC. The first time takes a while, because Unity is big and has a lot to load.

1. Install [git](https://git-scm.com/install/). On Windows, choose Git for Windows.
2. Open a terminal. On Windows, use **Git Bash**, which came with git. Paste this line and press Enter:

   ```sh
   git clone https://github.com/IAFahim/studio.git && cd studio && ./s g
   ```

3. When Unity opens, press **Play**.

That line downloads Studio and the libraries, finds Unity or installs it, builds the demos and opens the first one. Next time, type `./s o` in the `studio` folder and it opens straight away.

It may stop to ask for something:

- **Unity's command line tool is missing.** Paste the line it shows you, then run `./s g` again.
- **Unity wants you to sign in.** Sign in with Unity Hub, turn on your licence and read Unity's terms. Only you can do that part.

If you'd rather use Unity Hub, run `./s i` first. Then choose **Add project from disk** in the Hub, pick the `studio` folder, and in Unity choose **Studio > Set Up All Demos**. Studio uses Unity **7000.0.0a22**.

## Use the packages in your own Unity project

Install Git, then start Unity Hub and create a **Universal 3D** project with Unity **7000.0.0a22**. Open **Window > Package Management > Package Manager**, choose **+ > Install package from git URL**, and paste one address at a time. Include everything after `.git`. The part after `#` selects the same package revision as Studio `cfa664f5`. Private repositories require Git access from the machine running the Editor.

### Lift a cube with Timeline

```text
https://github.com/IAFahim/tl.git?path=/unity/com.tl.unity#fb42b4e9394d131dad67713746e15cb743c6725f
```

In **Tl Unity Playback > Samples**, import **Lift Cube**. Choose **Tl > Samples > Lift Cube**, open **Window > Sequencing > Timeline** with the new cube selected, and scrub to 1 second. The cube rises by two metres. Scrub to 2.5 seconds to see it back on the ground, or press Play to loop the sequence. This sample runs without Entities or Entities Graphics.

<details>
<summary><b>Walk and jump with Py</b></summary>

Install Tl above, then add these packages in order.

```text
https://github.com/IAFahim/py.git?path=/unity/com.iafahim.py#e5268b3b5f3ec9ec8e93e2e3e1ae9ad4541bd0f0
https://github.com/IAFahim/studio.git?path=/Packages/com.iafahim.py.timeline#cfa664f514b69b279a48763ab148e7277d25a982
```

Choose **Studio > py > Create Manual Character Sample**. You'll see two characters, a floor and a wall. Follow [the four-second Timeline setup](#play-two-characters-from-timeline), then scrub or press Play to see Runner jump and stop at the wall while Partner moves independently. This Scene World runs on ordinary GameObjects without Entities or Entities Graphics. Install both Entities packages for the [baked Py Timeline examples](#build-a-physics-scene) or Py Playground.

</details>

<details>
<summary><b>Animate an ordinary GameObject</b></summary>

```text
https://github.com/IAFahim/sa.git?path=/packages/com.sa.unity.animator#32851307a4c18c36b1d44d41e08eca3d59c36a7b
```

Put a character with an Animator in the scene. Select it and choose **Tools > SA > Set Up Animator Timeline**. Drop a compatible AnimationClip onto the bound Animation Track and scrub to see the pose change. Enable **Play On Awake** on the Playable Director for automatic playback. [Humanoid Clips](https://github.com/IAFahim/humanoid-clips/blob/41219be4d1b884079d9f5737a8196a40f44d18d8/com.humanoid.clips/README.md) supplies models and clips if you need them.

This setup uses Unity's Animation Track without Entities. [SA's baked rig](#character-animation) uses Entities and Entities Graphics.

</details>

<details>
<summary><b>Gate a button press with a Timeline clip</b></summary>

Install Tl above and both inp packages.

```text
https://github.com/IAFahim/inp.git?path=/Packages/com.iafahim.inp#d44c357b962dcfc848363a01c580ae92e2ca7b59
https://github.com/IAFahim/inp.git?path=/Packages/com.iafahim.inp.tl#d44c357b962dcfc848363a01c580ae92e2ca7b59
```

Enable the Input System in Player Settings. **GameObject > inp > Input session** creates editable controls and a local seat for projects that consume input signals. For a visible check without a game script, use the [Input Window Actor walkthrough](https://github.com/IAFahim/inp/blob/d44c357b962dcfc848363a01c580ae92e2ca7b59/docs/timeline.md#play-on-a-gameobject). Wire **On Match** to activate a hidden cube and enable **Play On Awake** on the director. A button press inside the authored window reveals the cube. inp installs Entities even for this GameObject route, which uses no baking or ECS simulation.

</details>

<details>
<summary><b>Watch the Bond arena</b></summary>

```text
https://github.com/IAFahim/bond.git?path=/packages/com.bond.unity#ec35f079f6a7bbfa51129579cead5f0e60748054
```

Choose **Bond > Build Playground Scene** and press Play. The arena runs and shows units acting on commands. Bond installs Entities. The [other playgrounds](#bond-game-rules) list extra packages for their scenes.

</details>

## The libraries

The tl and SA libraries each include several packages. Click a name to see its install steps and code examples.

| Library | What it does | Demos |
|---|---|---|
| [**tl**](https://github.com/IAFahim/tl) | Makes things happen at the right moment, like a jump or a hit, and can play them backwards. | [Small programs](https://github.com/IAFahim/tl/blob/main/demos/README.md) and a [3 minute film](https://github.com/IAFahim/tl/blob/main/demos/film/release.mp4) |
| [**tl.unity**](https://github.com/IAFahim/tl/tree/main/unity) | Puts tl in Unity's Timeline window. | [9 demos](#tlunity-timelines) |
| [**tl.unity.ui**](https://github.com/IAFahim/tl.unity.ui) | Animates menus, health bars and other screens. | [5 demos](#tlunityui-menus-and-screens) |
| [**tl.motion**](https://github.com/IAFahim/tl.motion) | Moves, turns, resizes and colours things on a timeline. | [Motion Demo](#tlunity-timelines) |
| [**tl.target**](https://github.com/IAFahim/tl.target) | Lets a clip or a prefab say who it means (Self, Owner or Target) and finds that object while the game runs. | No demo in Studio yet |
| [**sv**](https://github.com/IAFahim/sv) | Keeps track of health, shields and stats. | [2 demos](#sv-health-and-damage) |
| [**grid-influence**](https://github.com/IAFahim/grid-influence) | Lays an invisible heat map over your level, for crowds to follow and guards to hear with. Its menu is called **Gi**. | [4 demos](#grid-influence-crowds-and-guards) |
| [**bond**](https://github.com/IAFahim/bond) | Lets you write game rules as sentences, and connects the other libraries. | [5 demos](#bond-game-rules) |
| [**com.sa.unity**](https://github.com/IAFahim/sa/tree/main/packages/com.sa.unity) | Animates characters, from one hero to thousands. Its menu is called **SA**. | [Animation Studio](#character-animation) |
| [**sa**](https://github.com/IAFahim/sa) | Lets characters look, reach, plant their feet and take a hit. | [3 demos](#character-animation) |
| [**SA Inbetween**](https://github.com/IAFahim/sa/tree/main/inbetween) | Creates the movement between two poses. | [A first try, step by step](https://github.com/IAFahim/sa/blob/main/inbetween/docs/designer-guide.md) |
| [**humanoid-clips**](https://github.com/IAFahim/humanoid-clips) | 84 ready-made moves and two mannequins, made by Quaternius and free to use (CC0). | [What's in it](https://github.com/IAFahim/humanoid-clips/blob/main/com.humanoid.clips/README.md) |
| [**py**](https://github.com/IAFahim/py) | Physics that comes out exactly the same every time, so you can rewind it. | [5 scenes](#five-physics-scenes) and [5 more](#py-physics) |
| [**inp**](https://github.com/IAFahim/inp) | Reads buttons and combos, for one fighter or a hundred at once. | [Input Lab](#inp-buttons-and-combos) |
| [**needle-cs**](https://github.com/IAFahim/needle-cs) | A small AI on your own computer. You type an order, and the characters follow it. | [2 demos](#needle-cs-typed-orders) |

## The demos

To take settings from a demo into your own code, see [Export a demo's settings as JSON](#export-a-demos-settings-as-json).

Open **Studio > Demos** and search by library or mechanic. Click **Import** to copy a package sample into the project. If its scene needs building, use **Set Up All Demos** first.

1. Save all open scenes, including any untitled ones. Choose **Open** to inspect a scene or **Play** to run it. Stop Play mode before switching demos.
2. Open another card to switch. **Unload demo** brings back your original scenes in order, including which were loaded and which was active. The imported files stay on disk.
3. To make the open scenes your new starting point, choose **Keep scenes...** and confirm. Cancel keeps the return point.

Studio remembers one return point across script reloads and Play mode in this Editor session. If you change the scene list by hand, put it back or choose **Keep scenes...**. If a scene is missing, restore it with its original `.meta` file. Save edits before switching. Selection, Undo history and file contents are outside the return point.

<details>
<summary><b>A button is grey, or Unload demo doesn't work</b></summary>

- **Set Up All Demos and the build commands are grey.** Studio switches them off while a demo is open or playing, so a build can't replace the scene you're in. Click **Unload demo** or **Keep scenes...** first.
- **Rebuild Showcase... asks before it switches.** If you cancel, the demo you're in stays open.
- **Unload demo says the scenes changed.** Put the list of open scenes back as it was, or choose **Keep scenes...** to stay where you are.
- **You had an untitled scene open and saved it.** Unity can then see it as a different scene, so Studio can't go back to it. Choose **Keep scenes...** and open your own scenes yourself.
- **A build failed.** Studio tries to bring your scenes back. If it leaves changed scenes open, save them before you do anything else.

</details>

These are all of them. A blue name opens that demo's own page. If you want to change one, see [Change a demo](#change-a-demo).

### Studio Showcase

![The Studio Showcase: a panel of live numbers on the left, and a crowd following a leader over coloured tiles on the right](docs/images/showcase-field.png)

This one opens first and runs by itself, so you can just watch. The Leader walks in a square and warms up the floor, and 600 followers feel that heat and crowd around. On the left, one unit takes hits until its health is low, and then it heals. Five libraries are working together here: tl, grid-influence, bond, sv and tl.unity.ui.

**Watch Health change the crowd.** Choose **Studio > Build Showcase** in a fresh Studio checkout. For an older generated scene, save your edits and choose **Studio > Rebuild Showcase...**. Press Play and compare Health on the left with the strength of the Leader’s pull. The first unit in the Lego cast drives the orange Leader. At 100 health the pull reaches 16. At 20 health it reaches 3. The original Timeline envelope still fades it in and out.

To edit the link, open **Assets/Showcase/Leader Pull.playable**, select **Pull** on **Pull the crowd** and look at **Gain**. Choose **Chain…** to pick another source. For a different scale, open **Assets/Showcase/leader-pull.json**, change the multiplier beside `self.Health`, save, select **Leader Health** and click **Compile Timeline sources**. Clear **Leader Pull** on the **Showcase** object to try the baked value of 16. Reassign **Leader Health** to reconnect it. The generated copies in **Assets/Showcase** keep your edits when you rebuild.

In an existing scene, select the **Showcase** component and assign your own **Leader Timeline** and **Leader Pull** assets. Use a unique Timeline for one Leader with a Gi emitter and a Pull clip. Leave the other timelines on their own assets. The source uses the cast’s first live unit, so keep that unit first in the Lego world settings.

### Five physics scenes

You don't have to press Play for these. Click **Build and open** on the card and turn on **Preview** in the Timeline window. Then drag the line that marks the time, and the scene runs forwards or backwards with your mouse. They're made with [py](https://github.com/IAFahim/py) and [tl](https://github.com/IAFahim/tl).

<table>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-post-v1.png" width="380" alt="Finn the courier shrinks to fit through a gate over the sea"><br><b>Puff Post</b><br>Finn floats up, shrinks through the gate and delivers the mail.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-clockwork-cascade-v1.png" width="380" alt="A clockwork pendulum knocking over the first of ten dominoes"><br><b>Clockwork Cascade</b><br>A pendulum swings into ten dominoes.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-momentum-relay-v1.png" width="380" alt="A red ball flying towards a stack of purple blocks"><br><b>Momentum Relay</b><br>A ball rolls over a sensor, which launches it and opens a gate.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-switchback-v1.png" width="380" alt="Pip jumping towards a moving ferry in front of orange mountains"><br><b>Switchback</b><br>Pip jumps onto a moving ferry, dashes and ducks.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-slalom-lab-v1.png" width="380" alt="A red kart weaving between cones on a track"><br><b>Slalom Lab</b><br>A kart steers through three gates and parks.</td>
</tr>
</table>

### tl.unity: timelines

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/HelloTl/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/hello-v2.png" width="270" alt="A blue cube standing on a grey floor at X 5"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/HelloTl/README.md">Hello Tl</a></b><br>A cube jumps on time. A good one to start with.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.motion/blob/main/Samples~/MotionDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/motion-demo-v2.png" width="270" alt="A red ball, a blue cube and a green capsule on a floor"></a><br><b><a href="https://github.com/IAFahim/tl.motion/blob/main/Samples~/MotionDemo/README.md">Motion Demo</a></b><br>Objects slide, grow, spin and change colour.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ManyAtOnce/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/many-at-once-v2.png" width="270" alt="An orange platform floating above the floor"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ManyAtOnce/README.md">Many At Once</a></b><br>One platform shakes, bobs and rises together.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/EventsDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/events-demo-v2.png" width="270" alt="A red capsule hits a yellow dummy and a spark appears"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/EventsDemo/README.md">Events Demo</a></b><br>One hit gives a flash, a spark and damage.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ForceDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/force-four-v2.png" width="270" alt="A blue cube at the four metre mark on a ruled floor"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ForceDemo/README.md">Force Demo</a></b><br>Push a cube twice as hard, and it goes twice as far.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ForceDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/control-demo-v2.png" width="270" alt="A blue cube halfway across the floor"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ForceDemo/README.md">Control Demo</a></b><br>The cube crosses a line, and the push becomes a dash.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/StatsDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/stats-demo-v2.png" width="270" alt="A blue capsule beside a readout that says Health 61 of 100"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/StatsDemo/README.md">Stats Demo</a></b><br>A hero takes hits, gets poisoned and recovers.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/InventoryDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/inventory-demo-v2.png" width="270" alt="A brown cube beside a list of wood, stone, planks and potions"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/InventoryDemo/README.md">Inventory Demo</a></b><br>Pick up loot, spend it and craft with it.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/CrowdDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/crowd-demo-v2.png" width="270" alt="Thousands of dancers forming blue and yellow waves"></a><br><b><a href="https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/CrowdDemo/README.md">Crowd Demo</a></b><br>10,000 dancers do a wave. Press <b>100k</b> for more.</td>
</tr>
</table>

### tl.unity.ui: menus and screens

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/basics-v2.png" width="270" alt="A small screen with captions, a Go button and a progress bar"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes">Basics</a></b><br>Text appears and a progress bar fills up.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/hud-v2.png" width="270" alt="A panel showing health, coins, time and three buttons"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes">Hud</a></b><br>Your health keeps dropping. Press <b>Heal</b> in time.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/menu-v2.png" width="270" alt="A settings screen with a volume slider and a Back button"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#try-it-in-five-minutes">Menu</a></b><br>Settings slide in over the main menu.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#6-cards-inventory-drag-and-drop"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/cards-v2.png" width="270" alt="A green card table with four cards in hand"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#6-cards-inventory-drag-and-drop">Cards</a></b><br>Drag a card to the table, if you can afford it.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#6-cards-inventory-drag-and-drop"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/inventory-v2.png" width="270" alt="A bag, equipment slots and a shop list"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui/blob/main/README.md#6-cards-inventory-drag-and-drop">Inventory</a></b><br>A bag, an equipment slot and a shop.</td>
</tr>
</table>

### sv: health and damage

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.unity.v4/Samples~/Hello/README.md"><img src="https://github.com/IAFahim/sv/releases/download/media/hello-sv-v2.png" width="380" alt="Hero at 25 of 100 health beside a knight at 85 of 100"></a><br><b><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.unity.v4/Samples~/Hello/README.md">Hello sv</a></b><br>A hero and a knight take the same hits, but only one has a shield.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.columns.entities/Samples~/Arena/README.md"><img src="https://github.com/IAFahim/sv/releases/download/media/arena-v2.png" width="380" alt="A fire caster facing a training dummy with half its health left"></a><br><b><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.columns.entities/Samples~/Arena/README.md">Arena</a></b><br>A caster throws fire at a training dummy until it falls.</td>
</tr>
</table>

### grid-influence: crowds and guards

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#1-see-it-run"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/crowd-v2.png" width="380" alt="Small arrows streaming along the edge of an orange area"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#1-see-it-run">Crowd</a></b><br>Everyone makes noise as they walk, and the others steer around it.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/stealth-v2.png" width="380" alt="A player dot with rings around the guards that can hear it"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Stealth</a></b><br>Sneak past the guards with WASD. If you run with Shift, they hear you.</td>
</tr>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/territory-v2.png" width="380" alt="Red and blue banners on either side of a border"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Territory</a></b><br>Two teams push a border back and forth.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/read-v2.png" width="380" alt="Hundreds of small lights drifting across an orange square"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Read</a></b><br>Small lights change colour with the heat below them.</td>
</tr>
</table>

### bond: game rules

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondSvPlayground/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/bondsvplayground-v2.png" width="270" alt="Eight coloured units in a ring beside a panel of commands"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondSvPlayground/Designer%20Guide.md">Sv playground</a></b><br>Hit or heal a unit, then write a rule for it.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/bond-timeline-unit-v2.png" width="270" alt="A unit with a white ring under it, stepping away from the others"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md">Timeline Unit</a></b><br>A unit retreats when sv reports low health.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondInfluencePlayground/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/influence-playground-v2.png" width="270" alt="Followers streaming after a leader across coloured tiles"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondInfluencePlayground/Designer%20Guide.md">Influence playground</a></b><br>A leader pulls a crowd along.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/packages/com.bond.unity/README.md#try-it"><img src="https://github.com/IAFahim/studio/releases/download/media/bondplayground-v2.png" width="270" alt="A blue unit in the middle of rows of small red units"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/packages/com.bond.unity/README.md#try-it">Bond playground</a></b><br>Give one unit an order and watch the squad react.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/docs/ELEMENTS.md"><img src="https://github.com/IAFahim/studio/releases/download/media/elements-playground-v1.png" width="270" alt="Fire spreading through the grass around a wet crate beside the pond"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/docs/ELEMENTS.md">Elements playground</a></b><br>The torch sets the grass on fire, the wind spreads it, and the wet crate survives.</td>
</tr>
</table>

### Character animation

**Animate a character already in your scene.** Give a GameObject a **Playable Director** and create a Timeline. In Timeline choose **+ > SA > Play Clip** for normal playback or **SA > Scrub Clip** to move between two poses. Drag the GameObject with the Animator onto the track, add a Tl clip and drop a non-legacy AnimationClip from the Project window onto **Clip**. For Scrub, use layer 0, Override and Weight 1. Set the start phase to 1 and end phase to 0 to reverse the movement.

Select the director and choose **Tools > SA > Bind Tl Animator Clips**. Save the scene. Run that command again after changing a clip or its target. Drag the playhead both ways, then stop to restore the pose. To show the model during only part of the move, add **Object > Visible**, bind it to the same actor and place a clip where the meshes should show. The Animator keeps moving while hidden. The [scene Animator guide](libs/sa/packages/com.sa.unity.tl.animator/README.md) explains the limits and how to use this setup in another project.

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity/Samples~/Showcase/README.md"><img src="https://github.com/IAFahim/com.sa.unity/releases/download/media/showcase-v2.png" width="380" alt="A purple mannequin in front of a grid of a hundred more"></a><br><b><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity/Samples~/Showcase/README.md">Animation Studio</a></b><br>Pose one mannequin in front of a crowd. Its card says <b>Showcase and Crowd</b>.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity.tl/Samples~/ClipSwitcher/README.md"><img src="https://github.com/IAFahim/sa-motion/releases/download/media/clip-switcher-v2.png" width="380" alt="A mannequin standing beside a long list of moves"></a><br><b><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity.tl/Samples~/ClipSwitcher/README.md">Clip Switcher</a></b><br>Pick a move and see how smoothly it changes.</td>
</tr>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity.reactions/README.md#demo"><img src="https://github.com/IAFahim/sa-motion/releases/download/media/reactionsdemoual-v2.png" width="380" alt="One mannequin stands while another crumples after a hit"></a><br><b><a href="https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity.reactions/README.md#demo">Reactions Demo</a></b><br>Push a mannequin. Press <b>4</b> to knock it down.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/motion-matching-demo-v2.png" width="380" alt="A mannequin in the middle of a run"><br><b>Motion Matching Demo</b><br>A mannequin goes from standing still to a full run.</td>
</tr>
</table>

### py: physics

<table>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-demo-v2.png" width="380" alt="Balls rolling down a ramp next to a pyramid and a tower of boxes"><br><b>Py Demo</b><br>Click something to push it over. Press <b>R</b>, and it all falls the same way again.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/py/blob/main/unity/com.iafahim.py/Samples~/Playground/README.md"><img src="https://github.com/IAFahim/py/releases/download/media/playground-v2.png" width="380" alt="A runner and a yellow car near a ramp and loose balls"></a><br><b><a href="https://github.com/IAFahim/py/blob/main/unity/com.iafahim.py/Samples~/Playground/README.md">Playground</a></b><br>Run with WASD, jump with Space and drive with the arrow keys.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-grab-v2.png" width="380" alt="The orange crate hangs above the floor beside the heavy grey crate"><br><b>Py Grab</b><br>Pick up crates with the mouse. The 150 kg one won't lift.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-surfaces-v1.png" width="380" alt="Cars and crates braking on blue ice, brown mud and green grass"><br><b>Py Surfaces</b><br>Crates and cars race over ice, mud and grass.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-smash-yard-v2.png" width="380" alt="A boulder punches through a brick target beside a blue window and a stack of crates"><br><b>Smash Yard</b><br>Knock a hole in a wall, then replay the throw and watch the same bricks fly.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-raft-rapids-v1.png" width="380" alt="A red sail on a log raft approaching a rock in a sandstone canyon"><br><b>Raft Rapids</b><br>Catch the wind, tow a crate and put the raft back together after a crash.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-stunt-dummies-v1.png" width="380" alt="A yellow crash dummy flies over the spinning arm towards a red and gold net"><br><b>Stunt Dummies</b><br>Clip the spinning arm and land in the net for a double score.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-pips-island-v1.png" width="380" alt="Pip approaching the rope from the rocks"><br><b><a href="#pips-island">Pip's Island</a></b><br>Race up a cliff, across the bay and around a moon to reach the flag.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-time-lab-v1.png" width="380" alt="A blue boulder stores five hits on a brass ramp facing the red door"><br><b>Time Lab</b><br>Freeze a falling boulder, hit it five times and watch it knock the door off its hinges.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-parcel-factory-v1.png" width="380" alt="A striped flap diverts a red box from a belt beside a blue lift and truck"><br><b>Parcel Factory</b><br>Sort a batch of ten boxes, then race the belt and rescue a stray with the crane.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-pinball-v1.png" width="380" alt="A silver ball between pink and gold bumpers above two flippers on a midnight blue pinball table"><br><b>Pinball</b><br>Light all three bumpers and catch the ball with the left flipper.</td>
<td valign="top" width="50%"><a href="#stampede"><img src="https://github.com/IAFahim/studio/releases/download/media/py-stampede-v1.png" width="380" alt="Thousands of colourful Pips chasing an ice cream truck up the park steps"></a><br><b><a href="#stampede">Stampede</a></b><br>Lead 5,000 Pips through the park and make the whole crowd jump.</td>
</tr>
<tr>
<td valign="top" width="50%"><a href="#laggy-race"><img src="https://github.com/IAFahim/studio/releases/download/media/py-laggy-race-v1.png" width="380" alt="A gold kart pulling ahead of its cyan server ghost on a bend lined with fruit trees"></a><br><b><a href="#laggy-race">Laggy Race</a></b><br>Race for three laps, turn up the delay and see how far the server falls behind.</td>
</tr>
</table>

### inp: buttons and combos

![Input Lab: two fighters, a squad of 100, and the history of the last buttons pressed](https://github.com/IAFahim/studio/releases/download/media/input-lab-v1.png)

Choose **Studio > Build Input Lab** and press **Play**. Press **J** and then **K** for a Rising strike. Press **C** twice to control a squad of 100, then **P** to make them all do a combo. [All the moves](#change-a-demo) are further down.

### needle-cs: typed orders

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/needle-cs/tree/master/unity/com.needle.inference/Samples~/Playground"><img src="docs/images/needle-move.png" width="380" alt="The Needle arena from above. The squad stands together after walking to the place it was told to go."></a><br><b><a href="https://github.com/IAFahim/needle-cs/tree/master/unity/com.needle.inference/Samples~/Playground">Playground</a></b><br>Type <code>move to 10, 8</code>, press <b>Send</b>, and the squad walks there.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/Speak/README.md"><img src="https://github.com/IAFahim/needle-cs/releases/download/media/speak-v2.png" width="380" alt="A text box that says Hello, traveller, eight voices to choose from, and a Speak button"></a><br><b><a href="https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/Speak/README.md">Speak</a></b><br>Type a sentence, choose a voice and hear it.</td>
</tr>
</table>

These two need [a few extra steps](#change-a-demo). To use the AI in your own scene, see [Designer Agent](https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/DesignerAgent/README.md).

## Something not working?

- **The Studio window says no demo is set up.** Click **Set Up All Demos**, or close Unity and run `./s d`.
- **A card says No preview.** You're offline, or it doesn't have one yet. The demo still works.
- **A folder in `libs/` is empty.** Run `./s i`. If it can't reach a library, it tells you which one.

<details>
<summary><b>More problems and fixes</b></summary>

- **Unity is on another drive.** Tell Studio where it is, like this: `UNITY="D:/Unity/Editors/7000.0.0a22/Editor/Unity.exe" ./s g`.
- **A demo has no Play button.** You set that one up by hand. **Read how it works** on its card has the steps.
- **An object in a demo doesn't show up.** Check that its SubScene is loaded, that its components have no red boxes, and that the Console has no baking errors.
- **It says "Missing or differing sample code".** The library has changed since you imported that demo. Copy anything you want to keep to a place outside `Assets`, then use **Reset Sample...** on the card.
- **You want Robot Kyle in the Reactions demo.** You have to add Kyle yourself, and [the demo's page](https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity.reactions/README.md#demo) shows where.

</details>

For anything else, [open an issue](https://github.com/IAFahim/studio/issues) and tell us what you pressed.

---

**That's all you need to play.** Everything below is for later, when you want to do more. Click a line with a small arrow to open it. The [contents](#contents) list every part.

## Change a demo

Stop Play before you change anything, because Unity throws away most changes you make while a demo is running.

These are the Unity words you'll meet below:

- **Scene:** the place where a demo's objects are. A **SubScene** is a scene inside it. Tick its checkbox in the Hierarchy to open it, and save it when you're done.
- **Hierarchy:** the list of objects in the scene.
- **Inspector:** the panel with the settings of whatever you've selected.
- **Timeline:** a window that shows what happens when. Each block on it is a **clip**, and the **playhead** is the line that marks the current time. Open it with **Window > Sequencing > Timeline**.

You can open a demo from its card, or build it again from the library's own menu:

- **tl:** **Tl Hello > Build Scene**, and **Tl > Samples** for the others
- **tl.unity.ui:** **Tl UI > Samples > Build Basics** and the rest of that menu
- **SA:** **Tools > SA > Build Showcase and Crowd**, **Build Clip Switcher** and **Build Reactions Demo (UAL)**
- **bond:** the **Bond** menu
- **py and inp:** the **Studio** menu

If something goes wrong, **Reset Sample...** on the demo's card makes an imported demo new again. It replaces the whole folder, so first copy anything you want to keep.

<details>
<summary><b>The five physics scenes:</b> make each one go wrong</summary>

Click **Build and open** on the card, select the clip in the Timeline window, change it, and drag the playhead to see the result. Undo puts it back.

- **Puff Post:** move the clip **Fold at 76** to frame 92, then drag the playhead to 200. Finn is still too big at the gate, so the mail never arrives.
- **Clockwork Cascade:** select the clip on the **Limits** track and lower the maximum from 41° to 20°. The pendulum doesn't swing far enough.
- **Momentum Relay:** move **Push toward the sensor** later. The ball arrives late, and so does everything after it.
- **Switchback:** move **Board at 44** to frame 22 and drag the playhead to 85. Pip misses the ferry.
- **Slalom Lab:** select **Park inside the box** and lower **Pressure** from 0.96 to 0.24. At frame 299 the kart has rolled out of the box.

You can compare with these pictures: Puff Post [on time](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png) and [too late](https://github.com/IAFahim/studio/releases/download/media/py-post-miss-v1.png), Clockwork at [41°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-limits-v1.png) and [20°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-short-v1.png), Slalom [parked](https://github.com/IAFahim/studio/releases/download/media/py-slalom-park-v1.png) and [past the box](https://github.com/IAFahim/studio/releases/download/media/py-slalom-overshoot-v1.png), Switchback [on the ferry](https://github.com/IAFahim/studio/releases/download/media/py-switchback-editor-v1.png) and [in the gap](https://github.com/IAFahim/studio/releases/download/media/py-switchback-early-v1.png).

Turn **Preview** off when you're done, and everything goes back to where it was. Press **Play** to check the scene in the real game.

</details>

<details>
<summary><b>tl.unity:</b> jump shorter, hit harder, spin twice</summary>

**Shorter jumps** (Hello Tl)
1. In the **Hello Objects** SubScene, select **Player** and open its timeline.
2. Click **Jump and stay** and change **Distance** from `5` to `3`.
3. Play. The cube now lands at 3, then 11, then 3 again. Before, it landed at 5, 13 and 5.

To stop it jumping at all, untick **Play On Awake** on its **Playable Director**.

If the text on screen stays on its loading message, check that **Play On Awake** is ticked, that the SubScene is loaded, and that the Console has no baking errors. **Tl Hello > Rebuild Scene…** makes the scenes again and keeps your timeline. **Tl Hello > Reset Hello Tl Assets…** resets the timeline too.

**A bigger sphere** (Motion Demo)

Import **Motion demo** from **Tl Motion Pack** in Package Manager. Choose **Tl > Samples > Build Motion Demo** or open **Motion Demo** in **Studio > Demos**.

1. In the **Motion Demo Objects** SubScene, select **Sphere** and open its timeline.
2. Click the clip on the **Scale** track and change **To** from `(1.5, 1.5, 1.5)` to `(2, 2, 2)`.
3. Play. The sphere grows more, at the same moment as before. With `(1, 1, 1)` it only changes colour.

The colour comes from a **Tint** clip, and you only see it in the Game view while the demo plays.

**Harder hits** (Events Demo)
1. In **Events Demo Objects**, select **Knight** and open the **Combo** timeline.
2. Each **Strike** clip takes 6 health. Change the **Amount** of one to `20`.
3. Play, and one of the hits takes a big bite out of the dummy's health. Before the change, 15 hits in ten seconds left it with 10.

Restart Play to give the dummy its health back.

![A yellow spark and a squashed training dummy at the moment a Strike clip hits](docs/images/tl-strike.png)

**A double spin** (Crowd Demo)
1. Open `Scenes/Dancer.prefab` in the demo's folder and select **Spin** on its **Dance** timeline.
2. Change **Turns** from `1` to `2`.
3. Play. Every dancer now turns twice in the same half second.

![A hundred thousand dancers in the Crowd Demo, each a little behind the next](docs/images/tl-crowd.png)

**One more step** (any timeline that moves something)
1. Choose **+ > Motion > Step**, then **Add Tl Clip** on the new track.
2. Set **By** to `(0, 0, -2)` and the length to one second. Make **Ease** a straight line from `(0, 0)` to `(1, 1)`.
3. Play. **Move** says where an object should be, and **Step** adds a bit on top.

The **Tl Motion Pack** supplies **Move**, **Step**, **Scale**, **Spin** and **Tint**. Check **Tint** in the Game view during playback. If you need a clip that does something new, a programmer writes it once and then you can use it everywhere.

In your own game, something has to start the timeline. A bond rule can do that, as in [Make a crowd run away](#make-a-crowd-run-away), or a programmer can connect it to your game.

</details>

<details>
<summary><b>tl.unity.ui:</b> stop the progress bar halfway</summary>

1. Open **Basics**. In the **Basics Objects** SubScene, select **UI Sequence**.
2. In the Timeline window, click **Progress fills**. Leave **Property** on **Value** and keep **Hold** ticked.
3. Change **To** from `1` to `0.5` and play. The bar fills to half and stays there.

With **To** at `0` the bar stays empty, and the rest of the screen still plays. Building the demo again keeps your timeline, so change the number back yourself when you're done.

You arrange a screen in UI Builder and time it in the Timeline window. A programmer connects a bar to a new number from your game.

If the screen is blank, select **UI** in the main scene and check that its **Panel Renderer** has Panel Settings and `Basics.uxml`. If only the bar is missing, check that `progress` is in the layout and in **Target Names** on **Tl UI Timelines**. **Window > Tl UI > Monitor** shows what's connected while the demo runs.

</details>

<details>
<summary><b>sv:</b> a bigger shield, a slower fight</summary>

**A bigger shield for the knight** (Hello sv)
1. Open **Window > sv > Pack Authoring**. Set **Pack folder** to the demo's `Pack` folder and click **Load**.
2. In `templates.sv.json`, change the knight's `"Shield":15` to `"Shield":30`. Click **Validate**, then **Save**.
3. Set the namespace to `Hello.Sv`, set the output to the demo's `Generated` folder and click **Regenerate**. Wait for Unity to finish.
4. Play. The knight now keeps all 100 health. Without a shield it would drop to 70. The hero still ends at 25, and the heal brings it back to 75.

If the knight still ends at 85, check that the output folder is right and that the Console has no errors.

**A slower fight** (Arena)
1. Open **Arena Fighters** in the Hierarchy and select **Fire Caster**.
2. Double **Hit Interval** and save the SubScene.
3. Play. The dummy lasts longer, but it still falls on the twentieth hit. **Replay** starts the round again.

</details>

<details>
<summary><b>grid-influence:</b> see the heat, and fool a guard</summary>

**See what the crowd feels** (Crowd)
1. Play, then open **Gi > Field Window** and pick a layer.
2. Move the mouse over a square to see how warm it is and which way the heat slopes. The crowd turns where the slope turns.

![The Crowd demo with its heat drawn as orange tiles and a small line for every walker](docs/images/gi-crowd.png)

**A guard who can't hear well** (Stealth)
1. Open **StealthSubScene** and select a guard. Change **Sweep Rate** from `40` to `0`, and the guard only looks in one direction.
2. Make **Hearing** lower than `26` and save the SubScene.
3. Play, and see how close you can run. If one guard sees you, they all turn towards you, whatever they heard.

While you move, compare the **Noise** and **Sight** layers in **Gi > Field Window**. You can walk with the arrow keys too.

![The Stealth demo from above, with a ring around each source of noise](docs/images/gi-stealth.png)

**Hide the coloured squares.** Choose **Gi > Toggle Game View Field Draw**, and choose it again to bring them back. It works in every scene until you close Unity, so switch it off when you want a clean view or when you measure speed. The Game view has its own layer setting, `gi.draw.layer`, and picking a layer in the Field Window doesn't change it.

![The Studio Showcase with the squares hidden, so you only see the crowd and the panel](docs/images/showcase.png)

</details>

<details>
<summary><b>bond:</b> write your own rules</summary>

![The Sv playground: units on the left, the rule box on the right](docs/images/bond-rules.png)

**A button that gives power** (**Bond > Build Sv Lego Playground**)
1. Play and choose **beast** in the Units list. Click **Run** if the demo is paused, and leave **Designer** chosen as the issuer.
2. Paste this into the **Rules** box, click **Check** and then **Arm rule**:

   ```text
   WHEN input HitButton THEN boost_power 35 for 180 frames
   ```

3. Click **Press HitButton**. Power goes up by 35 for 180 frames. **Press JumpButton** does nothing, because the rule isn't about that button.
4. **Revoke** removes a rule, and **Reset** starts the demo again. To have a rule ready every time, put it in **Starter Rule** with **Bond > Edit Lego Cast Settings**.

**A unit that gets angry.** Click **Reset** and arm this rule: `WHEN value Health drops THEN boost_power 20 for 60 frames`. Then hit the beast. If the hit only touches its shield, nothing happens. The trace on screen shows when a rule fires, so try one rule at a time.

**A unit that runs away when health becomes low** (**Bond > Build Timeline Unit Playground**)
1. Choose **beast** and enter this rule. Freshly built settings already contain it; older or customized settings are preserved. Click **Check**, then **Arm rule**, and run the simulation.

   ```text
   WHEN event LowHealth starts THEN play_tl Retreat
   ```

2. Press **hit** until sv reports LowHealth (health below 30% of MaxHealth). Bond asks tl to play the existing Retreat timeline, moving the display capsule six metres. sv owns its health; no second button is needed. Additional hits while LowHealth stays do not start Retreat again. Keep the beast alive.
3. Heal the beast to at least 40% of MaxHealth to clear LowHealth. After Retreat finishes, choose **Return** and press **play_tl** to reset the capsule. Let Return finish, then enter LowHealth again to see a new reaction.
4. For a shorter run, stop Play, open `Assets/BondTimelineUnit/Retreat.playable` and change the **Move** clip's **To** Z from `6` to `3`. Set it back to `6` before you use **Return**, which starts from there.

**A torch that can't light the grass** (**Bond > Elements > Build Elements Playground**). In `Assets/BondElements`, set **ElementsTuning > Heat Stamp > Radius** to `0`. The torch still burns, but the fire doesn't spread. Set it back to `2` afterwards.

**Bond > Bond Studio** checks a rule for you without pressing Play. If you need a new verb or a condition about something new, a programmer adds it.

</details>

<details>
<summary><b>Animation Studio:</b> what's on each page, and how to use your own dance</summary>

Press **Play** on the **Showcase and Crowd** card. **Tour** shows you all four pages in about 16 seconds, and you can take over by touching any control. **Pause**, **Slow** and **Reset** work on the page you're on.

| Page | Try this | What you'll see |
|---|---|---|
| **Crowd** | Choose **1k**, then **Fit all**, then **Auto**. | Auto tries your processor and your graphics card, and keeps the faster one. |
| **Motion** | Drag between Walk and Jog, switch on **Talk**, then press **Punch**. | The arms do their own thing while the legs keep walking. |
| **IK** | Drag anywhere to move the target. Choose **Inspect**, then **Move step**. | The hand and eyes follow the target, and the foot stays on the moving step. |
| **Shape** | Choose **.saclip** for a dance. Pause, then change **Left leg** and **Both legs**. | The dance still fits when the legs get longer or shorter. **Restore neutral** undoes it. |

**Open sample** on the card opens the simpler original scene. Select **Crowd** there and change **Count** from `100` to `25` and **Spacing** from `1.5` to `2`. To stop the hero waving between seconds 8 and 14, clear **Gesture** on `Showcase Character.prefab`. To bring the wave back, choose `Idle_Talking_Loop` again. If **Gesture Mask** is empty, the gesture uses the upper body.

![The original scene, with the hero in front of a grid of 100 characters](docs/images/sa-crowd.png)

**Use your own dance**
1. Choose **Studio > Build Animation Studio**. This also makes the dance that comes with it, `Assets/Samples/Studio Animation/Dance.saclip`.
2. Add a humanoid `.saclip` to the project. Or select a character and one of its clips, and choose **Assets > SA > Convert to .saclip**.
3. Put your clip in **Baked Clip** on `Stage.asset`. Press **Play**, then **Shape**, then **.saclip**. If your clip doesn't fit the character, the old dance keeps playing.

`Stage.asset` also has the crowd's spacing, sizes, detail and camera. `Studio Target Settings.asset` has the target and the step.

</details>

<details>
<summary><b>More animation:</b> smoother changes, a pause, and your own character</summary>

**Smoother changes between moves** (Clip Switcher)
1. Play. Click `Idle_Loop`, then `Sprint_Loop`. Do it again with **Blend seconds** at zero, and you'll see the character snap from one to the other.
2. To save a different blend, stop Play, open `Clip Switcher.playable` and change **Blend Seconds** on a clip.
3. To use another move, drag a clip from **Packages > Humanoid Clips > Models** into **Clip**. **Tools > SA > Reset Clip Switcher Assets…** puts everything back.

**Play timeline** starts the sequence again. If a move is missing from the list, check **Choices** on **Clip Switcher Panel** and **Animation packs** on the character.

![The Clip Switcher with its list of moves and the Blend seconds slider above it](docs/images/humanoid-clip-switcher.png)

**A pause before the jog** (Motion Matching Demo, **Studio > Build Motion Matching Demo**)
1. Select `Assets/Motion Matching Demo/Walk Program.asset` and open **Steps**.
2. Change the **Speed** of the second step from `1.4` to `0` and play. The mannequin now stands still for about five seconds before it jogs.
3. While it runs, try **Lock**, **Warp left**, **Centre** and **Warp right**. **Auto** gives control back to the Walk Program.

If you built this demo a while ago, **Studio > Enable Motion Matching Foot Lock** adds foot locking, and **Studio > Restore Motion Matching Demo Weights...** updates its settings.

The moves it can choose from are in `Motion Database.asset`. They're made to stay in one place, so **Use Fallback Velocity** and the forward value (Y) of **Fallback Planar Velocity** tell the demo how fast each one is. If the mannequin never leaves its idle pose, check the database on **Layered Character Authoring** and the Walk Program on **Studio Walk Program Authoring**.

![The mannequin starting to walk after it stood still](docs/images/motion-matching.png)

**A head that keeps still** (Reactions Demo)
1. Open the **Subscene** and select **UAL Inertial Head Target**.
2. Change **Range** from `(0.6, 0.1, 0)` to `(0, 0, 0)` and play. The head stays still while the hand keeps following its target.

If the head doesn't follow a target that does move, check **Head Target** on the character's **IK Authoring**.

A character with layers also listens to **Motion Control**, **Event Marker** and **Motion Warp** clips on a timeline. **Look At Weight** clips need IK with a head target, and **Reaction Drive** clips need a ragdoll.

**Your own character**
1. Select a humanoid model, for example `UAL1_Standard.fbx` in **Packages > Humanoid Clips > Models**, and choose **Tools > SA > Set Up Character**. This makes a prefab, a ready-to-use character, in `Assets/SA/Characters`.
2. On the prefab's **Rig Authoring**, set **Start animation** to `Walk_Loop`. If the list is empty, add the model under **Animation packs**. Leave **In place by default** on.
3. Drag the prefab into a SubScene, save, put the camera in front of it, for example at `(0, 1.1, -4)`, and press **Play**.
4. To slow it down, open **Advanced (optional) > Time Scale**. `0.5` is half speed and `0` freezes it.

If the character doesn't show up, check that the SubScene is loaded, and read the setup report for a missing skin, avatar or move.

`UAL1_Standard.fbx` and `UAL2_Standard.fbx` have the moves and a male mannequin, and `Mannequin_F.fbx` is a female one. Click a move in the Project window to preview it. A model of your own needs a valid Humanoid avatar. To change how a model is imported, copy its FBX into `Assets` and change the copy, because the original belongs to the library.

</details>

<details>
<summary><b>py:</b> a floating capsule, stronger hands and slippery rubber</summary>

**A capsule that floats** (Py Demo, **Studio > Build Py Demo**)
1. Select **Py Demo > Capsules > Capsule 0** and change **Mass** from `1.5` to `0`.
2. Play. The other capsules fall, but this one stays in the air, because an object with no mass never moves.

Press **R** to rewind, and the panel tells you whether the second run came out exactly the same. If clicking does nothing, check that **Show Panel** is ticked on **Py Demo**, and click a moving object that isn't under the panel.

![Blue balls rolling down the ramp and green capsules falling from the columns](docs/images/py-bodies.png)

To add something new, duplicate any object under **Py Demo**, then move it, resize it, and change its **Friction** and its **Restitution**, which is how much it bounces. **Studio > Rebuild Py Demo...** makes a fresh scene and throws your changes away.

**Break out of the clock room** (Time Lab, **Studio > Build Time Lab**)

You control the mint ball. Point at the falling boulder and press **F**. It turns blue for two seconds. Click it five times before the clock runs out. The arrow grows with each click. When the boulder flies through the door, roll onto the green pad with **WASD**. You can also press **G** to roll through the striped wall for one second.

Point at a moving object and hold **R** to send it back along its trail while its neighbours keep moving. Hold **Shift + R** to rewind the entire room, including the door and any hits you saved. Release to play forwards from there. **Space** starts over.

Stop Play and choose **Lab settings** on the card. Py runs at 60 ticks per second. **Freeze Ticks** controls how long you have to click, **Hit Impulse** changes the strength of each click and **Break Speed** sets how fast the boulder has to strike. **History Ticks** sets how far back you can go. **Studio > Rebuild Time Lab...** keeps your edits in `Assets/Time Lab/Time Lab Settings.asset`.

**Catch a crash dummy** (Stunt Dummies, **Studio > Build Stunt Dummies**)

1. Press Play and click once in the sky. Watch the yellow dummy brush the arm for 250 points. The net dips under its weight, gives it 100 more points and throws it back into the air.
2. Hold **Space** to slow the bounce. Press **5** to fire five dummies side by side. Press **Left** or **Right** to change the arm speed. The ball swings from the tip on four loose links.
3. Drag up and right to aim the barrel. A longer drag gives the shot more speed. Release to start a new round with the selected number of dummies. Each shot starts the arm from the same angle so you can repeat it.
4. Click the standing dummy under **ROOKIE**. A ball knocks it off balance and its powered joints pull it upright. Press **R** to restore the opening shot.

Each dummy has twelve rounded bodies with joint limits. Py steps the 40 by 40 net sixteen times per physics tick and feeds its impulses back into the bodies. Stop Play and choose **Stunt settings** on the card to tune the launch speed, arm length, net mass or recovery spring. **Studio > Rebuild Stunt Dummies...** keeps your edits in `Assets/Stunt Dummies/Stunt Settings.asset`.

**Sort ten parcels** (Parcel Factory, **Studio > Build Parcel Factory**)

Press **Play**. The yellow hopper drops alternating red and blue boxes. Watch the beam change colour when it reads a label. The striped flap sends red boxes down the slide. Blue boxes ride the lift up to the truck. At the starting speed the counter should reach ten sorted and zero missed in about 31 seconds.

Click the plus on the hopper to add a box. Drag **Speed** to the right to crowd the belt. The flap takes time to turn and the lift can still be on its way down when the next box arrives. Hold the mouse button on a box to pick it up with the crane. Move slowly, then release it over the red slide or the blue platform. Press **E** to swap which colour the scanner diverts. The truck still expects blue, so press **E** again to switch back.

Stop Play and select **Factory settings** on the card. **Speed** sets metres per second. **Interval** sets the seconds between drops at that speed. The defaults leave about four metres between parcels. Try **Interval** at `1.67` to close the gap to two and a half metres. **Torque** limits how hard the flap pushes, **Lift Speed** sets the platform speed in metres per second and **Crane Force** caps the pull in newtons. Set it to `1` and try lifting a box. **Studio > Rebuild Parcel Factory...** keeps `Assets/Parcel Factory/Factory Settings.asset`.

**Save the ball** (Pinball, **Studio > Build Pinball**)

Pinball is a flat arcade table. Each bumper flashes, swells and adds 100 points when the ball hits it. The score carries over when the next ball rolls into the launch lane. A ball that lies still for five seconds is taken off the table, unless a raised flipper holds it.

1. Press **Play** and click the Game view. Hold **Space** to fill the pink bar on the right. Release to fire. A short press gives a gentler launch.
2. Press **Left** or **Right** just before the ball reaches that flipper. Try a short launch and a late left flip to send the ball back up the ramp.
3. Press **M** for three balls. **Up** nudges every ball at once. A third nudge lights **TILT** and cuts power to the flippers and bumpers until the last ball drains.

Stop Play and choose **Pinball settings** on the card. Under **Rules**, lower **Kick** to soften bumper hits or raise **Points** to make the score climb faster. The same asset holds the colours and five button references. To change a button, open the **Pinball** map in [InputSystem_Actions](Assets/InputSystem_Actions.inputactions), edit its binding and save. On a gamepad, hold and release the bottom face button to launch, use the shoulder buttons to flip, press up on the D-pad to nudge and press the top face button for multiball. **Studio > Rebuild Pinball...** keeps `Assets/Pinball/Pinball Settings.asset` and connects the five actions on older tables. Reapply any custom keys from the older settings in the Pinball map. The table uses py to lock the balls to one plane and drive each flipper on its own hinge.

**Break a wall twice** (Smash Yard, **Studio > Build Smash Yard**)
1. Press **Play** and click the left bullseye. A 300 kg boulder punches through the wall. Look for the eight bricks still fixed to the floor.
2. Press **2** and click the other wall. The grenade bounces twice before it explodes. Press **T** to return to the moment before the throw and watch it again. The first wall already has a hole in it.
3. Press **3** and click the blue window. The arrow splits the pane into 24 shards. Point at the crates and press **Space** to scatter them.
4. Press **R** to rebuild the yard. Press **1** to pick the boulder again.

To change how the walls break, stop Play and choose **Yard settings** on the card. Under **Physics**, raise **Threshold** from `300` to `30000` and aim at the same bullseye. The wall can now withstand the boulder. **Studio > Rebuild Smash Yard...** keeps the settings in `Assets/Smash Yard/Yard Settings.asset`.

<a id="stampede"></a>

**Lead the crowd** (Stampede, **Studio > Build Stampede**)

Press **Play** and watch the camera pull back from the ice cream truck. Each little runner is a Pip with a body in py. Watch the front row leap over the log on the left, push the bench across the path and run up the steps.

1. Drag the truck back down the steps. Lead the crowd along the mint wall on the right. Press **J** to make every Pip on the ground jump.
2. Drag the slider and release it to start a new chase with 100 to 10,000 Pips.
3. Press **L** and watch **ms / step**. This is the average time for 15 physics steps, in milliseconds per step. Pips at least 30 metres from the truck take turns every other step. At 60 metres they move every fourth step. Press **L** again to update everyone on every step.

To compare timings from the same starting positions, start Play twice with the same crowd size and press **L** at the start of the second run. For a closer look, stop Play and choose **Park settings** on the card. Under **Park**, set **Fans** to `100` or change **Near** and **Far** in metres. **Workers** divides the crowd into groups. Unity jobs move those groups in parallel, then py applies pushes in Pip order. To change a button, open the **Stampede** map in [InputSystem_Actions](Assets/InputSystem_Actions.inputactions), edit its binding and save. On a gamepad, the bottom face button jumps and the top face button rests the far runners. **Studio > Rebuild Stampede...** keeps `Assets/Stampede/Park Settings.asset`.

**Sail through the canyon** (Raft Rapids, **Studio > Build Raft Rapids**)

Five logs float side by side in the current. Watch the crates bob while the anvil sinks. Press **Space** to hoist the sail. The wind pulls the raft through the four corners of the cloth. Press **Space** again to lower it.

1. Click a crate to tie a rope to it. Click another crate to move the rope.
2. Let the raft hit the rock. Once the middle log clears it, press **G** to gather the logs and glue them together again.
3. Hold **W** when the camera turns to the cart on the beach. Each of its four wheels has a motor.
4. Press **R** to start again. Hold **D** for the first second to push the stern left. Try **A** on the next run and watch which logs hit the rock.

Stop Play and choose **River settings** on the card. Under **Physics**, set **Current** to `0` and leave the sail down to see the logs float in place. Raise the sail to let the wind do the work. Restore **Current** to `1.5` and raise **Break Impulse** to make the logs harder to split. **Studio > Rebuild Raft Rapids...** keeps your changes in `Assets/Raft Rapids/River Settings.asset`.

<a id="pips-island"></a>

**Walk around the moon** (Pip's Island, **Studio > Build Pip's Island**)

Pip's Island is a timed obstacle course. Press **2** to watch Pip take the whole route, then press **1** to race. The clock starts with your first move. The fastest race stays on screen until you stop Play. **R** takes you back to the last flag and keeps the clock running. **1** starts a fresh race.

1. Hold **D** to run right and climb the vines. Keep moving right for the whole course. **A** takes you back.
2. At the far edge of the cliff, press and hold **Space**. The sail opens as Pip starts to fall. Release it above the lagoon, just past the little island.
3. Swim against the right bank and tap **Space** to jump onto the rocks. The red flag saves your place.
4. Tap **Space** near the tip of the rocks. Press **E** in the air as the hook comes close, then tap **Space** under the hook to let go.
5. Keep running along the striped wall. Tap **Space** at the last gold stripe to kick off. Pip catches the lip and pulls up while you hold **D**.
6. Run over the red jump pad. Pip lands upside down. Keep holding **D** to follow the curve of the moon to the flag. The clock stops there.

Stop Play and choose **Island settings** on the card. Under **Course**, **Moves** switches individual py abilities on and off. Clear **Climb** and try the vines again. Turn it back on and change **Climb Speed** from `6` to `2` metres per second to slow the ascent. **Hook X** moves the rope along the course in metres. **Pull** controls gravity on land and on the moon in metres per second squared. The tour replays button presses at fixed times, so restore the original settings to see it finish. **Studio > Rebuild Pip's Island...** keeps your changes in `Assets/Pip's Island/Island Settings.asset`.

[IslandRun.cs](Assets/Studio/Py/IslandRun.cs) sends the player's direction and buttons to py 60 times a second. The moon pulls Pip towards its centre. The direction Pip considers up turns with that pull, so the same button carries him around the moon. [The Play Mode tests](Assets/Studio/Tests/StudioPipsIslandTests.cs) compare two runs tick by tick and check that Pip stays on the surface from touchdown to the flag.

<a id="laggy-race"></a>

**Race on a slow connection** (Laggy Race, **Studio > Build Laggy Race**)

Your gold kart and the pink rival race around an orchard. The cyan ghost shows where the server sees your kart. Both computers in this race run inside the scene. You can play offline.

1. Press Play, hold **Up** and tap **Right** as the first bend comes into view. At full speed, try holding Right for two thirds of a second and releasing it for a third. **Left** opens the turn and **Down** brakes. Release the steering to straighten the wheels. The brown mud inside and the grass outside cost grip. Hold the gas if you stall against a rail and the server will put you back at the last gate.
2. At speed, press **L** to switch between zero and 300 milliseconds of delay each way. The cyan ghost falls back. The **Server gap** is the distance between your kart and that ghost.
3. Press **P** to turn prediction off. Now the gold kart waits for the latest position that reached you. Steer, press **P** again and steer back.
4. Drag **Loss** to 30% and watch the lost message count climb. The graph shows how far the client corrected its prediction after replaying your inputs. Each bar covers three ticks. Drag **Delay** back to zero to watch the two karts close up.
5. Cross the chequered line three times after the start. The server checks the gates in order and decides who won. Press **R** for another race with the same network settings.

Stop Play and choose **Race settings** on the card. Set **Rival Speed** to `10` metres per second for an easier pass. **Seed** repeats the sequence of dropped packets and **Jitter Ticks** adds up to that many ticks of extra delay in either direction. Each tick lasts one sixtieth of a second. **Steering Lock** sets how sharply you can turn. **Lane Reach**, **Look Ahead** and **Steering Gain** tune the rival. The karts can pass through each other.

You can also drive with **WASD**, the left stick or the directional pad. On a gamepad use the west button for prediction, the right shoulder for delay and the north button to restart. Rebind the driving controls and the three race buttons in the LaggyRace map of [InputSystem_Actions](Assets/InputSystem_Actions.inputactions). Restart the race to refresh the controls on screen. **Studio > Rebuild Laggy Race...** keeps `Assets/Laggy Race/Race Settings.asset` and repairs missing action references.

[The race loop](Assets/Studio/Py/LaggyRace.cs) sends controls and changes to vehicle state through two py links. The server drives the rival and the client draws it between received poses. [The Play Mode tests](Assets/Studio/Tests/StudioLaggyRaceTests.cs) repeat a seeded drive, compare both worlds tick by tick and finish three laps at maximum delay and loss.

**Lift the heavy crate** (Py Grab, **Studio > Build Py Grab Demo**)
1. Hold the left mouse button on a crate and drag it. The heavy one slides but won't lift.
2. Stop Play and press **Grab settings** on the card. Set **Max Force** and **Stiffness** to `2000`.
3. Play again, and now it lifts. Press **E** to put the crates back.

Under **Crates** in the same settings, you can change a crate's **Mass**, **Size** or **Position**, or add another one.

**Make rubber slide on ice** (Py Surfaces, **Studio > Build Py Surfaces Demo**)
1. Play. Wood slides furthest on ice. Rubber doesn't, because there's a special rule for rubber on ice.
2. Stop Play, press **Surface settings** and delete the Ice and Rubber entry under **Pairs**.
3. Play, or press **Space** to launch again. Now the rubber crate slides too.

You can also change **Friction** and **Tyre Grip**, or add a fourth surface. The lanes are rebuilt for you.

**Lower jumps** (Playground)
1. In **Package Manager > py > Samples**, import **Playground**. It needs Entities, Entities Graphics, the Input System and URP. Then choose **py Playground > Build Scene**.
2. Open `Settings/Player.asset` and halve **Jump Speed**. Steering and suspension are in `Settings/Car.asset`, and gravity is in `Settings/World.asset`.

Right Shift is the handbrake, and you can change the keys in `Settings/Controls.inputactions`. The wheels you see are only for show, so judge the steering by where the car goes. If nothing moves, check that there's exactly one **py World Authoring** in the loaded SubScenes.

**Py Body** and **Py Demo** belong to Studio. To use py in your own project, follow [py's Unity guide](https://github.com/IAFahim/py/blob/main/docs/UNITY.md).

py also has a [tour you can run in a terminal](https://github.com/IAFahim/py/blob/main/docs/TOUR.md), and a [page for your browser](https://github.com/IAFahim/py/blob/main/docs/SHOWCASE.md) with 21 experiments and 16 small games that you build yourself.

</details>

<details>
<summary><b>inp:</b> all the moves, and how to change them</summary>

| Move | Keyboard | Gamepad | What happens |
|---|---|---|---|
| Rising strike | J, then K | West, then north | Both presses turn grey, because the combo has used them. |
| Flurry | J three times | West three times | Three quick taps become one Flurry. |
| Counter | Hold left Shift, tap K | Hold left shoulder, tap north | It only works if you hold the guard first. |
| Switch fighter | C | Right shoulder | You move to the next fighter, and then to the squad. Buttons you pressed before don't come along. |
| Show combo | P | D-pad up | Everyone you control flashes. |
| Clear | X | D-pad down | It forgets your last presses. J, clear, K is just a Heavy. |
| Block | B | D-pad left | A countdown starts, and attacks do nothing until it ends. |

In the history, mint presses can still be used and grey ones are gone. The **Guard** button on the screen stays down until you press it again.

- **A harder combo:** press **Moves** on the card, open **Checks > Rising strike > Sequence** and change **Maximum gap in ticks** on the second step from `30` to `4`. Then press **P**. Its two presses are 14 ticks apart, which is now too slow, so you only get a Heavy.
- **A smaller squad:** press **Lab settings** and change **Squad Size** from `100` to `12`. Press **C** twice and then **P**, and the counter shows 24 hits, two for each fighter.
- **Other buttons:** press **Controls**. Building the demo again keeps your changes.
- **Your own scene:** choose **GameObject > inp > Input session**. This makes a player, a session and some files to start from in `Assets/Input Starter`. To allow a move only during part of a timeline, put an **Input/Window** clip there and give it the same Window ID as the rule. [inp's Unity guide](https://github.com/IAFahim/inp/blob/main/docs/unity.md) and [timeline guide](https://github.com/IAFahim/inp/blob/main/docs/timeline.md) explain more.

</details>

<details>
<summary><b>needle-cs:</b> set it up, then give an order</summary>

1. In Unity Hub, add the project `libs/needle-cs/unity/NeedleDemo`.
2. In a terminal, go to `libs/needle-cs` and run `bash tools/fetch.sh`. This downloads the AI and the voices. The demo looks for the AI in the project's `Assets/StreamingAssets`, in a file called `needle3.cact`.
3. In NeedleDemo, choose **Tools > Needle > Set Up Demo Files** and pick `libs/needle-cs/ref`.
4. Choose **Tools > Needle > Open Playground Scene**. Select **NeedleDemoRig** and turn off **Auto Demo**, so that the demo waits for your order.
5. Play, and send `move to 10, 8`. The panel shows how the AI understood you.

To see that understanding and moving are separate, stop Play, change **Move Speed** from `7.5` to `0` and send the order again. The AI still understands it, but nobody walks. **Reset Arena** puts the squad back where it started.

![With the speed at zero, the squad stays in the middle of the arena after accepting the order](docs/images/needle-hold.png)

For voices, import **Needle Inference > Samples > Speak** in Package Manager and choose **Tools > Needle > Open Speak Scene**. If it asks for a folder, pick the `ref` folder you downloaded. You can queue the same sentence with another voice to hear the difference, and **Stop** clears the queue.

To connect the AI to your own scene, import the **Designer Agent** sample and set its **Model**, **Tool Set** and **Agent**. Then press **Add Missing Tool and Argument Bindings** on **Needle Agent**. This keeps what you've already connected, and **Edit > Undo** takes the new ones away. **Refuse Below** sets how sure the AI has to be before it does something. In the Playground that setting is called **Min Confidence**.

If you can't type in the text box, look for a message about a missing model, and check that **Model File** has the name of the file you downloaded.

</details>

<details>
<summary><b>More pictures from the libraries</b></summary>

- **tl.unity, a push:** the blue cube at the [start](https://github.com/IAFahim/tl/blob/main/unity/docs/design/phase4/force-demo-start.png) and at the [end](https://github.com/IAFahim/tl/blob/main/unity/docs/design/phase4/force-demo-end.png) of the Force Demo.
- **tl.unity.ui, a clip:** [the Inspector](https://github.com/IAFahim/tl.unity.ui/blob/main/docs/images/unity-clip-and-scrub.png) with **From**, **To**, **Ease** and **Hold**. The progress bar uses the same fields.
- **Connecting a screen to data:** [the list in UI Builder](https://github.com/IAFahim/sv/blob/0fa09a65fedf8c67bc5faac1337028c6fa862422/docs/consult/weave-params-ui-builder-picker.png) with Health, MaxHealth and HealthFraction.
- **grid-influence, the heat colours:** [a test image](https://github.com/IAFahim/grid-influence/blob/343cfdc1bd53c67631697a37f6226d6fbc33b6dd/docs/images/gi-heatmap.png) with cold, warm and full squares.
- **sa, a fall:** [six frames](https://github.com/IAFahim/sa/blob/main/docs/demo/reactions-demo.png) of Robot Kyle falling and getting up again.
- **com.sa.unity, one walk on five bodies:** [three frames](https://github.com/IAFahim/sa/blob/main/packages/com.sa.unity/Documentation~/body-shape-walk.png) of the same walk.
- **humanoid-clips, two moves:** [the same mannequin](https://github.com/IAFahim/humanoid-clips/blob/f725b973780310160a4543e8eac26c29a43ae3cd/docs/clip-switcher-gpu.png) in two clips of the Clip Switcher.

</details>

## Build your own scene

You can copy a demo and change it, or start with one of these.

### Play two characters from Timeline

Choose **Studio > py > Create Manual Character Sample**. You get two characters, a floor and a wall under **Py Characters**. The **Scene World** on that parent owns the simulation. This example uses ordinary GameObjects and works without Entities or Entities Graphics. If you already tried the script below, remove **WalkPair** first.

1. Create a child of **Py Characters**. Add a **Playable Director** and a **Tl Director** to it. Turn off **Play On Awake** while you set up the tracks.
2. Open Timeline on the director. Create a Timeline asset and set its length to a fixed four seconds. Leave the last two seconds empty.
3. Add a **Physics/Movement** track. Drag **Runner** into its target field. Select the track and click **Add PyMovementBinding to Runner** in the Inspector. You can undo this step. Add a clip from 0 to 2 seconds and set **Right** to **1**.
4. Make a second **Physics/Movement** track for **Partner**. Add its binding from the track Inspector and set **Right** to **−0.1** for the same two seconds.
5. Target **Runner** with a **Physics/Jump** track. Add **PyJumpBinding** from the Inspector. Start the clip at 0.2 seconds. The jump fires once even if the clip spans several ticks.
6. Drag the playhead forward and back. Runner stops at the wall while Partner walks the other way. Enable **Play On Awake** and enter Play Mode to watch it at normal speed. Pause holds the current pose. Stop returns both characters to their starting poses.

The Tl project clock advances the world once per logical tick after all tracks have submitted their inputs. Physics continues through gaps. Seeking backward starts the simulation again and replays the inputs up to that tick. For scripts using **Manual** update mode, call `Evaluate()` after setting the time.

To change just one target, stop playback and drag another **Scene Body** from the same world onto that track. Add the binding if the Inspector offers it. To disconnect a track, mute or remove it before rebuilding the graph. Disabling, deleting or moving a body to a different world ends the current run. Stop and bind again after repairing the hierarchy. A second director can use its own world or wait for the first to release this one.

#### Drive a car from four Timeline tracks

1. Make an empty child under **Scene World** and call it **Kart**. Add **Py > Timeline > Scene Vehicle**. Unity adds **Scene Body** if needed. Click **Apply Py car preset to vehicle and body**. This writes the car’s mass, full box size, rear drive and suspension settings, clears the body’s presets and switches off Platformer. It also sets **Role** to **Dynamic**.
2. Put Kart at **(0, 0.8, 0)** above a wide **Static** box with its top at Y = 0. Keep Kart at scale 1. It drives along local +Z. The four ray wheels need a solid Py surface underneath. Keep the chassis box throughout playback and leave **Presets** empty.
3. Add **Physics/Acceleration**, **Steering**, **Brake** and **Handbrake** tracks. Drag Kart into each target field and click the binding button in each track’s Inspector. Put **Throttle** at **1** from 0.2 to 2 seconds. Try **Turn** at **0.3** from 0.8 to 1.2 seconds, **Handbrake** at **Pressure 1** from 2 to 2.2 and **Brake** at **Pressure 0.7** from 2.3 to 3.
4. Scrub or play with **Tl Director**. Inspect **Scene Vehicle** to see speed, steering and gear. Give a second car a different target and enough space. Each input returns to zero in a gap and the chassis can keep rolling.

**Throttle** and both pressures run from 0 to 1. **Turn** runs from −1 to 1. The clip curve multiplies the authored value. For a longer skid, change the Handbrake clip’s duration. For a different car, adjust torque, gear ratios, damping, wheel grip or brake shares on **Scene Vehicle**. Use local metres for suspension mounts, radians for steering angles and zero-based indices for wheel pairs. Keep the engine set to start on throttle and the gearbox on automatic. The names of bindings follow each clip, including **PyAccelerationBinding** for Acceleration. Stop before retuning and bind again after disabling or removing the component.

#### Play the Platformer tracks

1. Stop playback and select **Runner** in the sample. On its **Scene Body**, keep **Role** set to **Character** and enable **Platformer**. Set **Crouch Height** between **Size X** and **Size Y**. Leave it off on **Partner** to run both controllers in one world.
2. Add **Physics/Platformer/Look** and **Crouch** tracks targeting **Runner**. On each track click the Inspector button to add its binding. Set **Right** to **1** on Look and play Crouch while grounded. The controller turns towards the look direction and uses its shorter capsule while crouching. A **Shape** preset takes precedence over that capsule until slot 0 restores the current stance.
3. Add **Dash** to move quickly at **Dash Speed** in metres per second or **Roll** to roll on the ground. Start **Hold Jump** on the ground and extend it into the ascent. **Toggle Flight** switches between normal movement and flight. In flight, **Hold Jump** ascends and **Crouch** descends.
4. For **Interact**, enable **Use Anchor** and set **Anchor** to a fixed point in world metres, for example three metres above Runner’s starting position. Start Interact in the air with the anchor overhead and within Py’s rope range. Py decides whether the character catches it.

Dash, Roll, Interact and Toggle Flight fire on the first tick. Hold Jump, Crouch and Look last for the whole clip. The scene samples one fixed rope point per character when playback starts. It uses Py’s default Platformer rules with Scene World gravity. Moving rope anchors, jump pads, water and local gravity volumes require the full environment in a separate host. Stop and reopen playback after changing the profile.

### Walk and jump on ordinary GameObjects

**Studio > py > Create Manual Character Sample** makes a floor, a wall and two characters. It uses the Py character controller and collision world. You can use this sample without installing Entities. Each **Scene Body** defines its own shape in world metres. For a character, put the origin at the feet, set **Size X** to the diameter and **Size Y** to the height. Boxes use their centre and full size. Keep the **Scene World** still and give each body its own child under it.

Save this as `WalkPair.cs` in your Assets folder and attach it to **Py Characters**. Drag **Runner** and **Partner** onto the two fields. Set **Project Settings > Time > Fixed Timestep** to 1/60 second and press Play. Runner jumps once and stops against the wall. Partner walks left and stays on the ground.

```csharp
using Py.Timeline;
using Tl.Mathematics;
using UnityEngine;

public sealed class WalkPair : MonoBehaviour
{
    public PySceneBody Runner, Partner;
    PySceneWorld.ManualSession session;
    int tick;

    void OnEnable()
    {
        tick = 0;
        session = GetComponent<PySceneWorld>().StartManual(60);
    }

    void FixedUpdate()
    {
        if (tick >= 180) return;
        var run = new PhysicsInput();
        run.Driving.Channels = DrivingChannels.Movement;
        run.Driving.Input.Move = new float3(1, 0, 0);
        if (tick == 12) run.Driving.Channels |= DrivingChannels.Jump;
        var walk = new PhysicsInput();
        walk.Driving.Channels = DrivingChannels.Movement;
        walk.Driving.Input.Move = new float3(-0.1f, 0, 0);
        if (session.SetInput(Runner, run) && session.SetInput(Partner, walk) && session.Step())
            tick++;
        else
            enabled = false;
    }

    void OnDisable() => session?.Dispose();
}
```

Your script owns the clock. Choose the number of ticks per second when you call `StartManual`. Submit one combined input per actor, then call `Step()` once for the whole world, including ticks with no commands. Each step clears the inputs. Pause by skipping steps. Call `Rewind()` and replay your inputs from tick zero to seek. Disposing the session restores the starting poses. Disabling, removing or reparenting a bound body also releases the world. An invalid target ends the session and returns false. Enable the bodies and start a fresh session to pick up new settings or a replacement.

A world accepts one owner at a time. Stop the script before you switch to [Timeline playback](#play-two-characters-from-timeline) or export the scene. The SubScene workflow below uses Entities.

### Replay authored physics tracks from a script

To use the same sample with a Timeline asset, remove **WalkPair** and add a **Playable Director**. Clear **Play On Awake**. Create an asset in the Timeline window and add **Physics/Movement** and **Physics/Jump** from the **+** menu. Drag **Runner** onto both track headers. Give Movement a **Right** value of 1 and a duration of one second. Start Jump at tick 12. Add another Movement track with **Partner** as the target and **Right** set to −0.1 for three seconds.

Use this in your own script when you want to step or scrub those tracks. Supply the same tick rate you chose in Tl project settings. For a 60 Hz asset, this example runs to three seconds, rewinds to the jump and plays forward again.

```csharp
using (var run = new Py.Timeline.CharacterTimeline(world, director, 60))
{
    run.Seek(179);
    run.Seek(12);
    run.Seek(179);
}
```

Here `world` is the **Scene World** and `director` is the **Playable Director** holding the track bindings. Keep the session open while displaying the poses. Tick zero includes the first step. Seeking to the same tick holds the pose. Moving backwards restores the starting state and replays every input, including jumps and empty ticks. Each seek leaves the director's time and play state alone. Disposing restores the starting poses.

Bind each body track to a GameObject with an enabled **Scene Body** under the same **Scene World**. The existing `CharacterTimeline` reader accepts these **Physics** clips:

| Scene Body role | Clips |
|---|---|
| Character | Movement, Jump and Shape |
| Dynamic with Scene Vehicle | Acceleration, Brake, Steering and Handbrake |
| Character with Platformer enabled | Movement, Jump, Shape, Dash, Roll, Interact, Toggle Flight, Hold Jump, Crouch and Look |
| Dynamic | Force, Torque, Impulse, Angular impulse, Velocity change, Collision, Gravity, Damping, Collider, Shape, Surface and Layers |
| Static | Collider, Shape, Surface and Layers |
| Kinematic | Move, Rotate, Collider, Shape, Surface and Layers |

Impulse, Angular impulse, Velocity change and Jump fire once at the first tick of a clip. Force and Torque act throughout their clips. Collision, Gravity and Damping return to the body's starting settings after their clips. Move and Rotate act relative to the starting pose. Use **Hold** on either channel to leave it at the final value.

For example, bind a Force track and an Impulse track to one Dynamic box. Give the force a duration of one second and start the impulse halfway through. The reader submits both inputs on that tick and takes one physics step for the whole world. A Kinematic platform can move and rotate at the same time on two tracks.

Keep one track per input per body, with literal values and separate windows. Static bodies can provide floors and walls. Vehicle and platformer controller clips need another host. The reader rejects unsupported clips, wrong roles, duplicate inputs and missing targets before it takes ownership. The next seek releases the world and returns false if you change a binding, mute its track or change the body's role. Reopen the session after editing the asset or targets.

#### Drive a hinge or a slider

1. Under **Scene World**, make a static **Scene Body** for the pin and a dynamic **Scene Body** for the weight. Place the weight two metres below the pin.
2. Add **Py > Timeline > Scene Joint** on a separate child at the pin. Drag the pin into **Body A** and the weight into **Body B**. Point the red X axis along the hinge. Turn on **Slider** to slide along X instead.
3. Add a **Physics/Joint/Motor** track and bind it to the joint’s GameObject. Add the binding offered by the track Inspector. Set **Speed** to 90 and **Max Effort** to 120. Play or scrub with **Tl Director**.
4. To steer to an angle, put a **Servo** clip after the motor and set **Target**, **Stiffness**, **Damping** and **Max Effort**. Hinge values use degrees and slider values use metres. Speed uses those units per second. Use **Limits** to restrict travel or **Enabled** to disconnect the bodies.

**Hold** keeps a channel active after its clip ends. **Reset** clears held channels at its first tick. Stop before changing the pivot or endpoints. Each joint needs two distinct box bodies in one world, including at least one dynamic body. Give each joint its own track targets.

#### Fit a character under a low ceiling

On the runner’s **Scene Body**, expand **Presets**. Add one element, set **Size** to **1, 1, 1** and bind a **Physics/Shape** track to the runner. Set the clip’s **Preset** to **1**. A character reads X as diameter and Y as full height in metres. Its feet stay at the same origin. Use a positive diameter and at least that much height. Movement and Jump still work while the shape changes.

Slot **0** means the original. Slot **1** means the first row on the bound body. Two runners can share a Timeline asset and have different rows on their own GameObjects. When the clip ends the character tries to stand up. If a ceiling blocks it, Py keeps the smaller capsule and tries again each tick until there is room. This host uses the basic character controller. Crouch rules for the platformer controller belong to the SubScene setup.

For a box, **Size** gives the three full dimensions in metres. **Surface** controls friction, bounce and collision response. **Layers** holds the Py collision filter. **Collider** changes all three together. **Shape**, **Surface** and **Layers** change one part each. When clips target the same part, the last track in output order wins. The next empty tick restores the original settings. Collider changes affect physics only. Child artwork keeps its original size.

Set up the rows before opening playback. Each session captures its own copy. You can also pass the same `PhysicsPreset[]` on `PhysicsActor.Presets` to a .NET `PhysicsPlayback`. To copy a single row, use `JsonUtility.ToJson(row)` and `JsonUtility.FromJson<Py.Timeline.PhysicsPreset>(json)`.

In this script, you control the clock. Keep automatic playback off while the script owns the session.

To check the same physics inputs in .NET 10, run this from the Studio folder after fetching the libraries:

```sh
dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --gameobject-proof
```

The [playback check](Packages/com.iafahim.py.timeline/ServerTests~/PlaybackProof.cs) compares each step after rewind at 37, 50, 60 and 120 Hz. It checks the character, moving platform and box through the shared physics code. The Unity tests also check how the tracks bind to objects.

#### Send this Scene World to a .NET program

1. Stop playback. Put a **Playable Director** under the **Scene World** and bind its physics tracks to the Scene Bodies. Give each body and joint a unique path under the world. Bind joint tracks to their Scene Joints. Two directors can share an asset and bind it to different objects.
2. Select the **Scene World** if it has one director. If it has several, select the director you want on its own child GameObject.
3. Choose **Studio > py > Export Scene World JSON...** or **Py Scene World** in Studio’s JSON window. Save to a fresh folder outside Assets. The exporter uses the Tl project tick rate.
4. In the Studio folder, run the .NET 10 example below. Replace the path with the file you just saved. The program replays every tick twice and compares the results.

```sh
dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --scene-json "/path/to/py.scene.json"
```

This works on ordinary GameObjects without a SubScene or Entities. The exporter records which body or joint each track drives. Export again after you change targets or presets.

<details>
<summary><b>What the JSON contains and how to check every tick against Unity</b></summary>

The export action is `com.iafahim.py.timeline.scene`. Version 1 of `py.scene.json` records the tick rate, duration in ticks, ordered bodies and tracks, world poses, roles, dimensions, masses and each body’s preset rows and filter masks. A dot (`.`) means the world root. Give siblings distinct names without slashes. A world with Scene Joints writes version 2. Each joint stores its path, both body paths, the pivot’s world pose and the **Slider** setting. Version 3 adds Platformer settings on each opted-in character and can include joints. Version 4 stores the vehicle chassis, engine and steering settings, torque samples, gear ratios and wheel rows. The reader accepts all four versions.

Clips include the first tick and exclude the end tick. The file stores 16 samples per curve. One-shot events last one tick. Keep the original order when two tracks affect the same collider channel.

Choose trusted local exports. The [reader](Packages/com.iafahim.py.timeline/Py.Timeline.Scene.Editor/PhysicsRecording.cs) uses the same clip evaluator and `PhysicsPlayback` as the Unity session. Call `PhysicsRecording.Read(json).Replay((tick, world) => ...)` to inspect each step. Copy any pose you need before the callback returns.

For a comparison with the Unity run, give the Edit Mode test `PySceneJsonTests.BoundSlotsLayersAndPulsesReplayEveryPoseIncludingTheEmptyTail` the argument `-pySceneProof` followed by an empty folder. Run the command above with that folder’s JSON file and append the path to its `py.scene.digests` file. The check reports the first different tick. The digests are optional test data. Give `PySceneJsonTests.JointPathsAndPivotsReplayTheAuthoredMotor` the same argument to write `joint/py.scene.json` and `joint/py.scene.digests` under that folder. Pass both joint paths to the same replay command. Run `PySceneJsonTests.PlatformerInspectorAndRecordingReplayAllSevenClipsOnOneBoundCharacter` to write `platformer/py.scene.json` and `platformer/py.scene.digests` for 74 ticks at 37 Hz. Run `PySceneJsonTests.VehicleInspectorAndRecordingReplayFourVehicleControlsOnTheBoundChassis` to export `vehicle/py.scene.json` and `vehicle/py.scene.digests` for 74 ticks at 37 Hz. Each run needs fresh output files.

</details>

### Build a physics scene

![The Physics Blocks window next to the Momentum Relay scene in Unity](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-v1.png)

1. In a SubScene, select a box, a ball or a capsule. A **Py Body**, **Character** or **Vehicle** you've set up works too. Choose **Studio > py > Create Physics Timeline** and save the new timeline.
2. Open **Studio > py > Physics Blocks**. Choose the object, move the playhead to the right moment, choose a block and click **Add**.
3. Turn on **Preview** and drag the playhead. Change the clip in the Inspector until you like it.

Put everything that takes part under one **Py Timeline Scene** object, and don't move that object. Tick zero is the start. Physics Blocks, preview and export use your project's Tl rate. At the default 60 ticks per second, one tick lasts 1/60 of a second. Use the same interval for the SubScene's fixed step. Timeline's display frame rate controls the ruler.

<details>
<summary><b>Everything you can add</b></summary>

| If you have | You can add |
|---|---|
| Something that falls and rolls | Impulse, spin, velocity change, force, torque, gravity, damping |
| Something you move yourself | Move and rotate, with curves, and hold the last pose |
| Anything that collides | Collider, shape, surface, layers, collision response |
| A joint | Switch on or off, motor, servo, limits, reset |
| A car | Acceleration, steering, brake, handbrake |
| A character | Movement, jump and capsule shape |
| A platformer hero | Look, hold jump, interact, crouch, dash, roll, fly |

</details>

<details>
<summary><b>Change an object's shape halfway, like Finn</b></summary>

For a **Character**, open **Physics Blocks** and choose the character as **Target**. Choose **Add Character Presets** and drag Character assets into the list on that object. Only their radius and height in metres affect the capsule. Keep the height at least twice the radius. Two characters can share a timeline and use different lists.

Choose **Physics > Shape**. Preset **0** uses the character’s own capsule. The first item is **1**. Drag the playhead across both ends of the clip with **Show Shapes** on. The capsule stays at the character’s feet. A shape clip controls the capsule while crouch still controls movement. When the clip ends, the character tries to return to the current stance. A change that would put the capsule inside a wall or ceiling waits until there’s room. The server reads the same list from **character.capsules** in version 7 of the exported rig.

For a **Body**, follow these steps.

1. On a **Shape** clip, choose **New preset…**. Copy the original, set the new size and save it. The first slot is always the original shape.
2. Put the clip where the change should happen, and drag the playhead over both ends to check it.
3. To change the picture too, open **Timeline Presets > Shape artwork** and give each slot its own child object. Each part needs one mesh and one material. An empty slot uses the original.

**Edit asset** changes every object that uses the shape. **Collider** changes shape, surface and layers together, and **Shape**, **Surface** and **Layers** change one each.

</details>

<details>
<summary><b>Make a wind zone</b></summary>

1. Give a ball its own timeline. Then make a second timeline called **Wind** and add it to the ball's **Also Plays** list.
2. In Wind, put an Impulse at frame 0 and a Force clip that's as long as the ball might stay in the wind.
3. Make a separate object with a static box **Sensor** and add **py > Contact Timeline**. Set **Only Other** to the ball.
4. Add these two rules:

| When | Do | Settings |
|---|---|---|
| Enter | Start | Receiver is Other, Timeline is Wind. |
| Exit | Stop | The same Receiver and Timeline. Leave Instance Key at 0. |

The wind starts and stops one frame after the ball crosses the edge. To tell your own code about it, add a **Signal** rule with a Signal Id above 0. If several objects share one gate, count them yourself before you close it. One receiver can play up to 256 timelines at once.

</details>

<details>
<summary><b>Speed up a slow preview</b></summary>

Select **Py Timeline Scene**.

- **History MiB** (start with 8) is how much of the past Unity remembers. Raise it if you drag backwards a lot. If you go back further than that, Unity has to play the physics again.
- **Seek Milliseconds** (start with 5) is how long Unity may spend catching up each time the Editor updates.
- **Show Shapes**, **Show Trajectory** and **Show Readout** take time to draw. Switch off the ones you don't need.
- If something was missing and you've fixed it, press **Retry preview**.

</details>

### Make a crowd run away

This one uses almost every library. You press a button, a bond rule notices, the rule plays a timeline, the timeline changes the heat map, and the crowd runs.

1. Choose **Bond > Build Influence Playground with Bond** and press **Play**. Choose **leader** in the Units list. Click **Run** if the demo is paused.
2. Paste this into the Rules box, click **Check** and then **Arm rule**:

   ```text
   When HitButton is pressed, then play_tl Scatter.
   ```

3. Click **Press HitButton**. For three seconds the Leader pushes the 600 followers away instead of pulling them in.

<details>
<summary><b>Change how it works</b></summary>

- Open `Assets/BondInfluencePlayground/Bond/Scatter.playable`. On the **Pull the crowd** track, change **Gain** from `-32` to `0`. The rule still works, but the crowd no longer feels anything.
- Try `play_tl "Pull Hard"` in the rule. Names with a space need quote marks. **Tl Also Plays** on the Leader lists the timelines a rule can use.
- To see the heat, open **Gi > Field Window**. **Pull** comes from the Leader, and **Steer** is what the crowd follows.
- **Rewind** and **Back** take the rules and timelines back in time, but not the crowd. To reset the crowd too, stop and press **Play** again.
- To change which timelines the Leader can play, open `Bond/Influence Bond Objects` and look at **Tl Also Plays**. **Bond Unit** is what makes that object the `leader` in the list.
- If the menu isn't there, look in Package Manager and the Console for packages that didn't load.

</details>

### Four smaller things to build

<details>
<summary><b>Push a cube</b></summary>

1. In Package Manager, open **Tl Unity Playback > Samples** and import **Force demo**. Press **Play**. The blue cube travels about four metres to the right, pauses and returns.
2. Open the **Force Demo Objects** SubScene and select **Cube**. Open **Window > Sequencing > Timeline**. Select the **Force** clip on **Push** and set **Strength** to `10`. The next push travels about ten metres.
3. Set **Strength** back to `4`. Stop Play and scrub the sequence in the Scene view to check the shorter push.

The [Force demo](https://github.com/IAFahim/tl/blob/main/unity/com.tl.unity/Samples~/ForceDemo/README.md) includes its own Force track. Install Entities and Entities Graphics before importing the sample.

</details>

<details>
<summary><b>Leave a scent and follow it</b></summary>

1. In a new scene, make two assets: **Create > Gi > Profile** and **Create > Gi > Stamp**.
2. On the profile, add a grid with Power `7`, Origin `(-64, -64)` and Size `128`. Click **Add Persistent** and call the layer `Smell`. On the stamp, choose **Cone**, Radius `10` and Value `100`, and add it to the profile's **Stamps**.
3. In a SubScene, add an empty object with **Gi Profile Authoring**, and a cube at the origin with **Gi Emitter Authoring**. Choose the profile, `Smell` and your stamp. Set **Gain** to `8`.
4. Add a sphere at `(5, 0, 0)` with **Gi Sensor Authoring**. Tick **Gradient** and click **Fix bindings**.
5. Play. **Gi > Field Window** shows the smell. In **Window > Entities > Hierarchy**, the sphere's **Gi Sensor Gradient** points at the cube. If you move the cube to the other side, it points that way instead.

With **Gain** at `0` the smell stops, and the sphere feels nothing. If the field stays empty, check that the profile is on **Gi Profile Authoring** in a loaded SubScene, and that the Inspector shows no binding errors.

The sphere only feels where the smell comes from. To make something walk there, use a follower like the one in the Crowd demo.

</details>

<details>
<summary><b>Show health or coins on a screen</b></summary>

1. Import the Stats or Inventory demo, then choose **Tl > Samples > Build Stats Demo** or **Build Inventory Demo**.
2. In the main scene choose **GameObject > Tl UI > Screen**. On **Screen**, add **Tl UI Stats View** or **Tl UI Bag View** and drag it into **Data Source** on **Tl UI Panel**.
3. Choose **Layout**. For Stats, bind a label's **Text** to `Health` with `tl-integer`, and a progress bar's **Value** to `HealthFraction`. For Inventory, bind a label's **Text** to `Coin`. Use **To Target** for all of them.
4. Play. In the Stats demo, the first **Hit** at tick 60 takes 12 health, from 100 to 88. That takes one second at the sample’s 60 Hz. In the Inventory demo, you have 10 coins after seven seconds.

This works when there's one hero in the scene. If there are more, your game has to say which one to show.

- **Leave Show First Found on.** It finds the one hero for you.
- **UI Builder doesn't know the names?** Set the root's data source type to `TlUi.Packs.TlUiStats, Tl.Unity.UI.Pack.Stats` for Stats, or `TlUi.Packs.TlUiBag, Tl.Unity.UI.Pack.Inventory` for Inventory. The progress bar's **High Value** is `1`.
- **Try it with other numbers.** Set **Amount** of the first hit in `Duel.playable` to `0`, and health stays at 100 until the second hit. Set **Count** of `Pickup Coin` in `Loot Run.playable` to `3`, and you get 3 coins.
- **The demo's own text changes, but your screen stays blank?** Check **Data Source** on the panel, the name you bound, and that the binding is **To Target**.

</details>

<details>
<summary><b>Add characters from a list</b></summary>

1. Import **Hello sv**. In one SubScene, add an empty object with **Sv World Authoring**. Set **Pack** to `Hello.Sv` and **Clock** to **Render Frame**.
2. Add two cubes with **Sv Slot Authoring**, and drag the world object into **World** on both. Set **Template** to `hero` on one and `knight` on the other.
3. Play. In **Window > Entities > Hierarchy**, both cubes now have an `SvSlot`.

If you mistype a name, like `heroo`, the Console tells you and lists the names it knows: hero, knight, goblin and dragon.

If **Pack** doesn't list `Hello.Sv`, open **Window > sv > Pack Authoring**, load the demo's `Pack` folder and click **Regenerate** with the namespace `Hello.Sv`. Use only one **Sv World Authoring**. It makes the characters and counts the frames, and your game decides what happens to their health.

</details>

## Use the libraries without Unity

Most of the code is plain C#, so it also runs without Unity, for example on a game server. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). See the [library folder map](#where-each-library-lives) to find the source and its Unity package.

<details>
<summary><b>What works without Unity</b></summary>

| Library | Without Unity you get | Only in Unity |
|---|---|---|
| tl | everything | nothing |
| tl.unity | the code generator | the Timeline window, baking, fast playback |
| tl.unity.ui | what each clip does and how clips mix | drawing the screen |
| sv | the engine, rules, rewind and the web designer | the Unity connection |
| grid-influence | grids, layers, stamps, sensing and files | components and drawing |
| sa | blending, balance and hit reactions | IK, ragdolls, Timeline clips, motion matching |
| SA Inbetween | the generator and its command line tool | the Editor window and playback |
| com.sa.unity, humanoid-clips | nothing | all of it |
| bond | rules, checks and the links to the other libraries | the playgrounds |
| inp | combos, recording, prediction and replay | key bindings and the Input Lab |
| py | all the physics, characters and cars | the Unity components |
| needle-cs | the AI, speech and voices | its demo scenes |

</details>

To try one library, follow its own README. To test them together, run `./s n`, which takes about 35 minutes. It needs Python 3 and .NET SDK 10.0.404 or a later 10.0.4xx, and leaves out com.sa.unity and humanoid-clips.

### Export a demo's settings as JSON

JSON is a plain text format that almost any program can read. An export takes what you set up in Unity, like how many people are in a crowd or how hard a ball is pushed, and writes it to files that your own code can load.

1. In **Studio > Demos**, click **Open** on a demo's card. Don't press Play.
2. Select the object or the file that has the settings. The list below says which one.
3. Choose **Studio > Export JSON...**, find its row and click **Export...**.
4. Pick a folder outside the project. Studio makes a new folder inside it, for example `com.gi.entities`. Use a fresh folder each time, because Studio won't write over an older export.

If the button says **Unavailable**, check what you've selected and click **Refresh**.

<details>
<summary><b>Everything you can export, and what to select</b></summary>

The small name under each row is the folder it goes into. Every library also has its own command, which works in a project without Studio. Where the table shows no menu, open the menu on the component or file in the Inspector. Some of these commands ask for a file, others for an empty folder.

| What | Select this | The library's own command | Files |
|---|---|---|---|
| **Gi influence field**<br>`com.gi.entities` | A **Gi Profile** file, or an object with **Gi Profile Authoring** in an open scene | **Gi > Export JSON Folder** | `gi.json`, and `samples.json` if the scene has a crowd |
| **Py Physics Timeline**<br>`com.iafahim.py.timeline` | The object with **Py Timeline Scene**. One timeline below it needs **Play On Awake**. | **Export Physics Timeline JSON...** | `py.rig.json`, `tl.project.json` and a file for each timeline |
| **Py physics scene**<br>`com.iafahim.py` | The one object with **py World Authoring** in the scene | **Tools > py > Export scene JSON** | `physics.json` with the objects, joints and world settings |
| **Tl timelines and scene**<br>`com.tl.unity.timeline` | Timeline files, or objects that play timelines. Select nothing to take the open scenes. | **Tl > Export** or **Tl > Export Scene JSON** | `tl.project.json` and a file for each timeline. A scene adds `export.scene.json` and sometimes `export.ui.json`. |
| **sv pack and starting scenario**<br>`com.sv.unity.v4` | Load a pack in **Window > sv > Pack Authoring**. Then select nothing for the pack alone, or an **Sv World Authoring** object that uses the same pack. | **Export pack JSON** or **Export pack + selected world JSON**, in that window | `values.sv.json`, `rules.sv.json`, `cards.sv.json` and `templates.sv.json`. A world adds `initial.scenario.json`. |
| **sv Columns pack and starting entities**<br>`com.sv.columns.entities` | A **Columns World Authoring** object. Every entity needs its own name. | **Export Columns JSON** | `pack.json`, and `initial.json` with the characters |
| **Input program**<br>`com.iafahim.inp` | An **Input Program** file, and an **Input Bindings** file if you have one | **Tools > inp > Export input JSON** | `input.json` |
| **SA rig and animation settings**<br>`com.sa.unity` | An object with **Rig Authoring**. Every clip needs its own name. | **Tools > SA > Export Rig JSON...** | `rig.json` with bones, clips, masks and settings |
| **Humanoid Clips catalog**<br>`com.humanoid.clips` | `UAL1_Standard.fbx`, `UAL2_Standard.fbx` or a clip from one of them | **Tools > Humanoid Clips > Export Catalog...** | `humanoid-clips.json` with the name, length and speed of every clip |
| **Needle Agent**<br>`com.needle.inference` | A **Needle Agent** file with its model and tools set. Needle has to be installed. | **Needle > Export Agent JSON...** | `agent.json`. The model itself isn't in it. |
| **Bond Playground**<br>`com.bond.unity.playground` | A **Bond Playground Config** file | **Export Bond JSON...** | `playground.json` |
| **Bond Lego World**<br>`com.bond.unity.lego-world` | A **Bond Sv Lego World Settings** file | **Export Bond JSON...** | `lego-world.json` |
| **Bond Armed Rules**<br>`com.bond.unity.armed-rules` | The **Bond Sv Lego Playground** object, while the demo plays and has rules of your own | **Export armed rules JSON...** | `rules.bond.json` |
| **Bond Elements Stage**<br>`com.bond.unity.elements` | The **Bond Elements Stage** object, with all its settings filled in | **Export Bond JSON...** | `stage.json` |

Models, pictures and the AI's weights aren't part of an export, so your program needs those separately. It also has to connect the names in the files, such as an input action or an object's path, to things of its own.

</details>

<details>
<summary><b>Try it with a crowd</b></summary>

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

1. Open grid-influence's [Crowd demo](https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples) and its SubScene, and select the object with **Gi Profile Authoring**.
2. Export **Gi influence field** into `/tmp/crowd`.
3. In Studio's folder, run:

   ```sh
   dotnet run --project libs/grid-influence/samples/profile -c Release -- "/tmp/crowd/com.gi.entities"
   ```

This [small program](https://github.com/IAFahim/grid-influence/blob/main/samples/profile/Program.cs) builds the same heat map without Unity and prints the hottest square of each layer. In our export, `CrowdGoalLayer` reached 360 in square (27, 30). It also prints the crowd's settings, 4,000 walkers with seed 7. Making the walkers and moving them is up to your own program.

To see the heat change when something is added and taken away, run the library's tests:

```sh
dotnet test libs/grid-influence/unity/tests/Gi.Entities.Columns.Tests -c Release -m:1 --filter FullyQualifiedName~ProfileExportTests
```

- **Only the heat map:** select the **Gi Profile** file instead of the object. You get `gi.json` without the crowd.
- **Limits of the small program:** version 1 of the files, 16 MiB a file and 1 GiB of memory for the map.
- **Searching near the edge:** in your own code, `World.TrySenseNearest` tells you whether the map covers the whole circle you asked about. If it returns `false`, there may still be a match in the part it could see. If it returns `true` with `short.MinValue`, there was nothing to find.

</details>

<details>
<summary><b>Try it with a physics scene</b></summary>

In Edit Mode, stop Timeline preview. For a direct export, open the **Py Timeline Scene** component menu. Choose **Export Physics Timeline JSON** and an existing empty folder outside Assets. Keep an active child director on a physics actor with **Play On Awake** enabled. With Studio Authoring installed you can also select the scene root and choose **Py Physics Timeline** in Studio's JSON exporter. The window checks the active scene component and director again when you write. The full bake checks the clips and bindings. Both actions use `PyTimelineJson.Write`. Existing files prevent export.

1. Open **Momentum Relay** and its **Relay Bodies** SubScene, and select **Momentum Relay** inside it. Switch off the Timeline window's **Preview**.
2. Export **Py Physics Timeline** into `/tmp/relay`.
3. In Studio's folder, run:

   ```sh
   dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --json "/tmp/relay/com.iafahim.py.timeline"
   ```

It rebuilds the scene from the files, runs one step and prints the simulation digest and actor velocities. Our Relay had 11 objects at 60 steps a second. In the files you can follow the striker from `py.rig.json` to its timeline `01   Roll`. The first push starts at step 18 and has a strength of 4.9.

To see what changes when you edit a mass or an impulse, run the same program without a Unity export:

```sh
dotnet run --project Packages/com.iafahim.py.timeline/ServerTests~ -c Release -- --json-proof
```

A push of 6 moves a 2 kg ball at 3 metres a second, and a 3 kg ball at 2.

</details>

<details>
<summary><b>What's in the files of a physics scene</b></summary>

- **`tl.project.json`** lists the timelines and says how many steps there are in a second. Each timeline has a file of its own with its tracks, clips and values, such as `NewtonSeconds` for a push.
- `py.rig.json` describes the same authored simulation as the binary export. Versions 5 and 6 correspond to PYG5 and PYG6. Version 6 includes stop and signal actions. The root gives ticks per second, capacity, solver iterations, substeps and gravity. Actors have unique hierarchy paths relative to the scene root. Rename ambiguous siblings and avoid slashes. Renaming or reparenting changes a key.
- Version 5 contacts always start a Timeline. Leave out both `action` and `signalId` in that version. To add a stop or signal, change the rig version to 6 and add both fields to every contact. Use `action` 0 to start or 1 to stop, with a Timeline name and `signalId` 0. A stop needs `instanceKey` 0. To send a signal, use `action` 2, a positive `signalId`, a null Timeline, self as receiver and `instanceKey` 0.
- Actor modes 0–4 represent static, dynamic, kinematic, character and vehicle. Poses use XYZ positions and XYZW quaternions. Body definitions include colliders, damping, mass, velocities and presets. Character profiles, vehicle settings, wheels and joints carry the baked values. A vehicle table stores torque samples, forward ratios and reverse ratios in that order with their counts. Numeric policies, flags and masks use the package's Py enums and filters.
- Keep array order for simulation rows, joints, presets, rules, slots and processing order. Actor references use paths. A joint's key identifies its authoring object. A shared owner uses the actor's starts. Timeline references use exact Tl names. Starts give the initial tick in `at`, slots expose available bindings, and contact rules specify the receiver and trigger conditions. A signal has a null Timeline. Null actor references denote unused bindings.

The [shared reader](Packages/com.iafahim.py.timeline/Py.Timeline.Editor/PyRigJson.cs) looks up each timeline by its exact name and rebuilds the rig in memory. Both export modes check the same physics tracks, markers and parameter bindings. Pictures, live input, what a signal does and the loop that keeps the game going are up to your program. [`JsonProof.cs`](Packages/com.iafahim.py.timeline/ServerTests~/JsonProof.cs) shows how to read them, with a scene of one ball as its smallest example. Only open exports you trust.

For `.tlib` and `.pyrig` files, which are ready for a server, see [Run a physics scene on a server](#run-a-physics-scene-on-a-server).

</details>

<details>
<summary><b>What an export keeps, and what it doesn't</b></summary>

For writer *i*, take a valid selection *x* with supported features, unique keys and values in range. Its projection *Pᵢ(x)* contains the fields, ordering and logical bindings the format represents, at the documented units and precision. Crowd stores a seed and spawn count. Different live positions can give the same projection.

For a matching schema version, reader *Dᵢ* and writer *Eᵢ*, check **Dᵢ(Eᵢ(v)) ≡ v** for supported *v = Pᵢ(x)*. If each scalar survives to the specified precision, arrays retain their order and keys resolve uniquely under the same bindings, records agree field by field. Renaming an actor can break a path. These checks cover selected readers and behaviors. Byte equality and scene reconstruction require separate evidence.

In the [catalog](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/JsonExportCatalog.cs), each ID has nonempty dot-separated segments of lowercase ASCII letters, digits or hyphens. The first valid claim reserves that ordinal key. A duplicate removes its entry and the reservation blocks all later claims. Hence each ID selects at most one writer. For *n* candidates with bounded names and IDs, cold lookup pays Unity type discovery, reflection and constructors plus expected O(n log n) work for validation and two sorts. The cache retains O(n) entries. Warm lookup hashes the key and averages O(1) probes. Refresh visits each writer and pays its selection cost, including any scene scans.

The [publisher](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/JsonPublisher.cs) checks eligibility, stages in a sibling directory and rejects links. It requires at least one JSON file and validates every JSON file as UTF-8 and JSON before moving the directory once. Cancellation skips writing. Writer or validation failure triggers cleanup. An existing destination blocks publication. Cleanup can fail on I/O errors. This assumes trusted writers on a local filesystem, with no crash or concurrent tampering. With bounded path lengths, validating *f* entries and *b* JSON bytes takes O(f + b) work. It buffers one file at a time, plus traversal state.

</details>

### A guard that blocks two hits

This small example joins two libraries in plain C#. tl says when something happens, and sv keeps track of health. Two characters take 10 damage on every step, and a **Guard** clip protects the player on steps 2 and 3.

```sh
dotnet test eng/Binding.Tests -c Release -m:1
```

| Health after step | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---:|---:|---:|---:|---:|---:|
| Player, starts at 80 | 70 | 60 | **60** | **60** | 50 | 40 |
| Ally, starts at 100 | 90 | 80 | 70 | 60 | 50 | 40 |

`./s n` runs this too.

<details>
<summary><b>How it works, and how to build it in Unity</b></summary>

The example reads two sets of files, one for each library. Neither library knows about the other. The test joins them by name: the timeline that belongs to `Player` protects the character called `Player`.

- **From tl:** [`tl.project.json`](eng/Binding.Tests/tl.project.json), [`guard.json`](eng/Binding.Tests/guard.json) with the clip, and [`export.scene.json`](eng/Binding.Tests/export.scene.json), which says who plays it.
- **From sv:** [`pack.json`](eng/Binding.Tests/pack.json) with the rules, and [`initial.json`](eng/Binding.Tests/initial.json) with the two characters and the player's 80 health.
- **In the code:** [`Immunity.cs`](eng/Binding.Tests/Immunity.cs) says what the clip does, and [`ImmunityTests.cs`](eng/Binding.Tests/ImmunityTests.cs) runs the six steps. On each step it first moves the timeline on, then tells sv who's protected, and then sends the hits.

The clip starts at tick 2 and ends just before tick 4. It blocks damage on ticks 2 and 3. The tests also try other values. If the guard starts one step earlier and belongs to the ally, the player ends at 20 and the ally at 60. A wrong name, a missing timeline or a missing rule stops the test with an error.

To make the same files in Unity:

1. Make a timeline called `guard` and play it from an object called `Player`. Tick **Play On Awake**.
2. With the project rate at 60 ticks per second, add an `Immunity` track with a **Combat/Immunity** clip called `Guard`. Start it at frame 2, make it 2 frames long and set **Channel Mask** to 1. Physical is the first channel. If you move it to the second slot, set the mask to 2.
3. Add a Columns world with a capacity of 64 and give it `pack.json`.
4. Put **Columns Entity** on `Player` and `Ally`. Set both templates to Hero, connect both to the world, and set the player's Health to 80.
5. Export both libraries into two empty folders.

To check that Unity writes exactly these files, open **Window > General > Test Runner** and run [`GuardBindingTests`](Assets/Studio/Editor/Tests/TimelineSv/GuardBindingTests.cs) in Edit Mode. It uses a temporary scene and puts your selection back afterwards.

**Why the health table follows**


For the base files, TL starts at zero and its `While<Immunity>` state selects Physical exactly for the half-open interval 2 ≤ t < 4. It yields zero outside the clip, including after playback ends. Let B(e,t) equal 1 when e is the bound entity and t lies in that interval, and 0 otherwise. The mask rule rejects that hit exactly when B is 1. The flow rule subtracts each accepted hit.

Let H(e,t) be health before tick t. Then H(e,t+1) = H(e,t) − 10(1 − B(e,t)). At t = 0 the template and override give 100 and 80. If health after t steps equals starting health minus 10 times the number of accepted hits so far, the next step adds exactly one hit to that count when B is zero and zero otherwise. Induction gives the table, including damage on the first tick after the clip.

For E names the sample uses expected O(E) dictionary work and O(E) slots for the name map. With the two fixed recipients it adds one mask write and two sends per tick, O(1) extra work and state, plus O(T) stored results for T ticks. These bounds exclude file reading, baking, pack compilation and both libraries' simulation costs. The proof assumes one forward, one-shot clip and no other writes or damage modifiers. The fixture supports one named director and one start, with no scene states, requests or direction changes.

</details>

### Run a physics scene on a server

A physics scene you build in Studio can also run on your game server, with exactly the same result as in Unity. The code for this is Studio's own, in [`Packages/com.iafahim.py.timeline`](Packages/com.iafahim.py.timeline).

1. In Unity, open the menu on the **Py Timeline Scene** component and choose **Export Physics Timeline…**. You get two files that belong together. `Level.tlib` has the clips, and `Level.pyrig` has the scene.
2. In a .NET 10 console app, add a reference to `Packages/com.iafahim.py.timeline/Server~/Py.Timeline.csproj`.
3. This code runs the scene for five seconds:

```csharp
using Py.Timeline;

using var scene = new PhysicsRig(File.ReadAllBytes("Level.tlib"), File.ReadAllBytes("Level.pyrig"));
for (int i = 0; i < 300; i++)
{
    scene.Step();
    Console.WriteLine($"{scene.Tick},{scene.Digest():X16}");
}
```

`Digest()` turns the whole physics world into one number. If two computers print the same number, everything is in the same place on both.

<details>
<summary><b>Everything you can read from a scene, and what can't be exported</b></summary>

| To get | Call |
|---|---|
| An object's name from its number | `Name(id)`. Look the numbers up again after every export. |
| Where things are and how fast | `Body(id)`, `Motion(id)`, `GetJoint(index)` |
| Characters | `GetCharacter(id)`, `GetPlatformer(id)` |
| Cars | `GetVehicle(id)`, `GetTelemetry(id)`, `GetWheels(id)`, `GetWheelContacts(id)` |
| Signals from this step | `GetSignals(id)`, before the next `Step()` |
| A timeline to start by name | `FindStartSlot(id, name)`. It gives 0 if there's no such timeline. |
| One number for the physics | `Digest()` |
| One number for everything, timelines and controllers included | `StateDigest()` |
| A save point | `Capture()`, then `Restore(save)` on the same scene |

`Step()` moves time forward by `1 / TickRate` seconds. Dispose the scene when you're done with it, because it holds memory that .NET doesn't clean up for you.

The export stops with a message if it finds something it can't include. That can be a missing preset or binding, a clip setting that's tied to other data, a timeline marker, a platformer zone, a rope anchor, or a track that isn't physics. A server also can't load SubScenes while it runs, swap objects during play, or run Unity scripts.

Export again after every change. Files from two different exports won't load together.

</details>

<details>
<summary><b>Multiplayer: play now, correct later</b></summary>

In an online game, button presses arrive late. So every player's computer runs the scene without waiting for the server. When a late press arrives, the server goes back to that moment, adds it and plays forward again, and then every player does the same.

```csharp
using Py.Timeline;

var tl = File.ReadAllBytes("Drive.tlib");
var rig = File.ReadAllBytes("Drive.pyrig");
using var server = new RigRollback(tl, rig, 42, authority: true);
using var client = new RigRollback(tl, rig, 42, authority: false);
int car = Enumerable.Range(0, server.Simulation.BodyCount).Single(i => server.Simulation.Name(i) == "Car");
var packet = new byte[server.MaxPacketBytes];

for (int tick = 1; tick <= 12; tick++)
{
    server.Advance();
    client.Advance();
}

server.Revise(9, [new RigInput(car, new DrivingInput { Steering = 0.35f })]);
int bytes = server.WriteFrame(9, packet);
Console.WriteLine(client.Apply(packet.AsSpan(0, bytes)));
```

It prints `Applied`, and both cars have now steered at tick 9. A tick is one step of the scene.

- **Every tick:** call `Advance(inputs)` once, with at most one input per object, sorted by object number. Leave out buttons that aren't pressed.
- **When an input is late:** the server calls `Revise(tick, inputs)` with everything for that tick, then sends every tick that changed.
- **Both sides need the same:** build, files, match number (42 here) and number of inputs allowed.
- **How far back you can go:** 32 ticks with 16 inputs each, unless you ask for more.

| If `Apply` says | Do this |
|---|---|
| `Applied` | Carry on. |
| `Queued` | Send the earlier ticks again, and it catches up. |
| `NeedsCheckpoint` | The preceding tick has left history and the local state differs. Rebuild the replica from the last agreed state. |
| `Future` | Try again when the player gets to that tick. |
| `Duplicate`, `Stale` | Ignore it. |
| `Conflict`, `WrongSession`, `WrongRig`, `Invalid` | Reject it, and check who sent it. |
| `Diverged` | Don't trust this copy any more. Look at `DivergentTick` and replay from a tick you both agree on. |

Check `ExpiredCorrections` after every replica `Advance`, even when no packet arrives. It increases as soon as a queued update loses its preceding tick. Treat an increase like `NeedsCheckpoint`. Start a fresh replica with the same files and session and replay the server’s inputs from tick one through the latest tick. Compare state digests before resuming. A checkpoint belongs to its own rig. Keep enough input history for this replay, or restart together in a new session.

You still have to add the network, the logins and the rules about who may move what. The checksum finds damaged packets, but it doesn't stop cheaters. Keep a list of all inputs for players who join late.

</details>

<details>
<summary><b>Check that Unity and .NET get the same result</b></summary>

Run these in `Packages/com.iafahim.py.timeline`. The first one doesn't need any files from Unity.

```sh
dotnet run -c Release --project ServerTests~
dotnet run -c Release --project ServerTests~ -- --rig ../../Library/Level.pyrig --ticks 300 --trace ../../Library/server.csv
```

Add `--expect some.csv` to compare with a recording from Unity. The recording has a tick and a number on each line, and the check stops at the first line that's different. `--rollback` also tests packets that come late, get lost or arrive in the wrong order. `--benchmark` measures speed.

Unity saves its recordings in `Library/Py Timeline`. To make them, run the **PyPreviewTests**, **PyShapePreviewTests** and **PyTimelineExportTests** suites in the Test Runner and close the Editor. Then run this for the five scenes. If you share the PC, take the Unity lock first.

```bash
for demo in Relay Joint Drive Runner Post
do
    "$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$(realpath ../..)" -executeMethod "Py.Timeline.Py${demo}Proof.Run"
done
```

Then check them all:

```bash
proof='../../Library/Py Timeline'
check() { dotnet run -c Release --project ServerTests~ -- "$@"; }
check --library   "$proof/Arc.tlib" --pose "$proof/Arc.pose" --timeline Arc --expect "$proof/Arc.csv" --ticks 120
check --rig       "$proof/ArcRig.pyrig" --expect "$proof/Arc.csv" --ticks 120 --rollback
check --rig       "$proof/Yard.pyrig" --expect "$proof/Yard.csv" --ticks 120 --rollback
check --hinge     "$proof/Hinge.pyrig" --ticks 120 --rollback
check --relay     "$proof/Relay.pyrig" --ticks 300 --rollback
check --rig       "$proof/Joint.pyrig" --expect "$proof/Joint.csv" --ticks 300 --rollback
check --runner    "$proof/Runner.pyrig" --ticks 120 --rollback
check --drive     "$proof/Drive.pyrig" --ticks 240 --rollback
check --drive     "$proof/Slalom.pyrig" --ticks 300 --rollback
check --character "$proof/Switchback.pyrig" --ticks 300 --rollback
check --field     "$proof/Field.pyrig" --ticks 120 --rollback
check --rig       "$proof/ScaledShapes.pyrig" --expect "$proof/ScaledShapes.csv" --ticks 36 --rollback
check --rig       "$proof/OrderChain.pyrig" --expect "$proof/OrderChain.csv" --ticks 60 --rollback
check --rig       "$proof/Post.pyrig" --expect "$proof/Post.csv" --ticks 240 --rollback
check --rig       "$proof/Mixed.pyrig" --expect "$proof/Mixed.csv" --ticks 120 --rollback --four-clients --udp-loopback
```

`--four-clients` plays 480 ticks with two characters and two cars over a bad connection, with delays and 15% of packets lost. `--udp-loopback` does the same with real network packets inside one PC. To compare several PCs, copy the recordings to each one and compare the last number. None of this tests the real internet, so test your own servers too.

</details>

## Put the demos on your phone

All the demos fit in one Android app. It's only for trying things out, so don't publish it. Your phone needs Vulkan, a graphics system that most newer Android phones have.

1. Add **Android Build Support** to your Unity Editor, with the SDK, NDK and OpenJDK.
2. Build the demos with `./s d`.
3. Connect your phone. In the `studio` folder, run these two lines with the path to your own Unity:

```sh
/path/to/Unity -batchmode -projectPath . -buildTarget Android -executeMethod Phone.Editor.PhoneBuild.Android -quit -logFile Logs/android.log
adb install -r Builds/studio.apk
```

<details>
<summary><b>Find your way in the app, and fix problems</b></summary>

The app opens on the Showcase. Tap **SA ›** to go to the animation demos, and **Play tour** to see them one after the other. In **Stealth**, hold a finger where you want to go, and hold it further away to run. In **Territory**, tap **Pause a source** to switch one off. In **Input Lab**, tap **Light**, then **Heavy**.

If something goes wrong:

- **It won't install.** Try `adb install --no-streaming -r Builds/studio.apk`.
- **A Linux PC runs out of memory while building.** Set `BEE_BUILD_THREADS=1` first. The first build still needs more than 10 GB.
- **You only see a floor.** The phone is using OpenGL. Only Vulkan has been tested.

</details>

<details>
<summary><b>Open one demo, or check them all with a script</b></summary>

The build log has a `PHONE_SCENE` line for each demo, with its number. Put that number at the end of this line to open the demo:

```sh
adb shell am start -S -n com.iafahim.studiophone/com.unity3d.player.UnityPlayerGameActivity --ei scene 1
```

You can add these to the end:

| Add | You get |
|---|---|
| `--ez capture true` | a picture upright and one on its side, saved in the app's own folder |
| `--ei actors 1000` | that many characters in Animation Studio (100, 1000, 5000, 10000 or 60000) |
| `--ez compare true` | processor against graphics card, written to the log |
| `--ei view 0` | the whole crowd. 1 is the front row, 2 is close up |
| `--ez burst true`, `--ez individual true`, `--ez cached true` | one way of animating instead of the usual shared one |
| `--ez geometry true`, `--ez detail true`, `--ez noshadows true`, `--ez dance true` | 3D models far away too, more detail, no shadows, everybody dance |
| `--ei page 1` | the Motion page. 2 is IK, 3 is Shape. With `--ez posed true` it moves the controls too |
| `--ei page 2 --ez feet true --ez movestep true` | the planted foot on a moving step |
| `--ez tour true` | the whole tour |
| `--ei dancers 10000` | that many dancers in the Crowd Demo, which starts at 1,000 on a phone |

This script opens every demo on the connected phone, turns the screen and takes pictures. It fails if a screen is half empty or the app logs an error. It needs Python 3, ImageMagick 7 and adb.

```sh
python3 eng/phone/playtest.py Logs/android.log Builds/shots Builds/logs
```

Add demo numbers to check only those, `--offline` to go through the saved pictures again, or `--reverse` to turn the phone the other way too. Look at the pictures yourself as well, because the script can't tell when a character is missing in front of a full background.

</details>

## How fast it is

We measured these on real machines. Yours will give different numbers.

- **100,000 dancers** take 14.6 ms per step in the Unity Editor on a Windows PC.
- **4,096 units** that use sv, tl, grid-influence, SA and bond together take 0.67 ms per frame without Unity, on one processor core. 1,024 units take 0.29 ms, and 16,384 take 2.9 ms.
- **60,000 characters** in Animation Studio run at 60 frames a second on a mid-range phone, when they're far enough away to be drawn as flat cards.

Each library's README has more measurements.

<details>
<summary><b>The crowd on a phone and on a PC</b></summary>

These are frames per second, with everyone in view and shadows on. With **Processor** and **Graphics card**, every character has its own animation. With **Shared**, they share 64 poses. With **Cached**, the poses are worked out beforehand. An empty box means it wasn't measured.

**Phone** (Adreno 610, Vulkan, upright, limited to 60):

| Characters | Vertices each | Processor | Graphics card | Shared | Cached |
|---:|---:|---:|---:|---:|---:|
| 100 | 29,876 | 12.5 | 12.0 | 16.7 | 27.4 |
| 1,000 | 3,307 | 10.6 | 7.8 | 26.6 | 31.0 |
| 1,000 | 200 | 45.5 | 18.0 | 60.0 | 60.0 |
| 5,000 | 1,404 | | | | 19.1 |
| 5,000 | 200 | | | | 60.0 |
| 10,000 | 200 | | | | 50.3 |
| 60,000 | 200 | | | 13.3 | 13.3 |
| 60,000 | flat card | | | 60.0 | 60.0 |

**PC** (Linux Editor, Intel built-in graphics, 1280 × 720, two job workers, no limit):

| Characters | Vertices each | Processor | Graphics card | Shared | Cached |
|---:|---:|---:|---:|---:|---:|
| 100 | 29,876 | 67.7 | 67.3 | 74.3 | 79.7 |
| 1,000 | 3,307 | 86.9 | 73.5 | 137.3 | 130.0 |
| 1,000 | 200 | 180.2 | 263.3 | 388.6 | 422.5 |
| 5,000 | 1,404 | 35.3 | 39.6 | 77.9 | 73.9 |
| 5,000 | 200 | 36.8 | 81.3 | 213.5 | 296.4 |
| 10,000 | 200 | 19.3 | 47.4 | 207.3 | 209.1 |
| 60,000 | 200 | 3.1 | 8.9 | 52.3 | 52.2 |
| 60,000 | flat card | | | 334.0 | 338.5 |

The phone ran a development build made with Unity 7000.0.0a23, and the PC used 7000.0.0a22.

Characters that are smaller than 32 pixels on screen are drawn as flat cards. **3D only** stops that, and **Detail +** asks for finer models. Only compare runs from the same device with the same view, count and detail, and skip the first reading after a change.

</details>

<details>
<summary><b>Measure it on your own Android phone</b></summary>

This runs the test with all the libraries together on a phone, without Unity. You need Linux, .NET 10.0.404, Python 3, adb, an Android NDK and an ARM64 phone.

```sh
eng/phone/publish.sh e0deca8
eng/phone/publish.sh
python3 eng/phone/run.py --mask 80 --baseline eng/phone/bin/baseline/Studio.Phone
```

The first line builds an older bond to compare with. If you only want to measure today's version, skip that line and leave out `--baseline`. `--mask 80` picks processor core 7, and without it Android chooses. `--counters` adds instructions and cycles. Set `ANDROID_NDK_HOME` if the NDK isn't in `~/.android-sdk/ndk/android-ndk-r27d`, and `ANDROID_SERIAL` if more than one phone is connected.

These are the results on an OPPO CPH2819, with 4,096 units, 240 frames and a rewind of 30:

| | bond e0deca8 | bond 2a6829a |
|---|---:|---:|
| Time per frame | 891.1 µs | 762.9 µs |
| Most memory used | 168.12 MiB | 45.22 MiB |

</details>

## All the commands

You'll mostly need `./s g` to set everything up and `./s o` to open it again. Type `./s` in the `studio` folder to see a menu. One letter is enough, small typing mistakes are fine, and `q` closes it.

<details>
<summary><b>Every command</b></summary>

| Type | What it does |
|---|---|
| `./s g` | Does everything: gets the libraries, installs Unity if you need it, builds the demos and opens the Showcase. |
| `./s o` | Opens Unity on the Showcase. |
| `./s i` | Gets the libraries into `libs/`. |
| `./s d` | Imports the samples and builds the demos that aren't built yet. |
| `./s s` | Shows your edits and compares each library with the last version you fetched from its default branch. Needs Python 3. |
| `./s u` | Asks each repository for its default branch and checks out the latest commit on that branch. |
| `./s c` | Compiles everything and counts the errors and warnings. |
| `./s t` | Runs all the Unity tests. Needs Python 3. |
| `./s n` | Tests the libraries that run without Unity. |
| `./s p` | Records the short previews on the cards. |
| `./s check` | Checks the local package paths, dependencies and shared sources offline with Python 3 and Git. It also checks that this README is the only documentation. |
| `./s pins` | Checks that every library matches its pinned commit and has no local edits. Needs Python 3. |
| `./s ci` | Compiles, builds the demos and runs all the tests. |
| `./s graphics` | Does the same, then runs the tests that need a graphics card. |

Unity names its IDE files after the assembly declared inside a tracked `.asmdef`. For example, `com.tl.unity.asmdef` declares `Tl.Unity`. The pin and edit checks skip untracked `Tl.Unity.gen.csproj` and `Tl.Unity.Analyzers.gen.props` beside it. In a Unity project with a tracked `ProjectSettings/ProjectVersion.txt`, they also recognize those two file types for `Assembly-CSharp` and `Assembly-CSharp-Editor` directly in `Assets/`. Before switching versions, `./s u` checks every library and stops if Git reports any edits, including these files.

</details>

## Work on Studio's code

This part is for programmers who want to change Studio or one of the libraries.

### Try the packages in an empty project

With Git on the Editor's path and Python 3.10 or newer, close Unity first. Set `UNITY` to the full path of your Unity 7 Editor. Run this from the Studio checkout whose library revisions you want to test.

```sh
python3 eng/upm.py tl-pure --editor "$UNITY"
```

The check takes the same directory lock as `./s`. By default it creates `Logs/s/unity.lock` in this checkout and releases it when the check ends. To share a machine across checkouts, set `STUDIO_UNITY_LOCK` to the same absolute directory path for all of them. You can override it for one run with `--lock PATH`. Relative paths start at the Studio checkout. Choose an unused directory name. If that path already exists, check for other Editor sessions and Studio commands before clearing a stale lock.

The check creates a new Universal 3D project. It installs Git packages by commit, checks the lock file after import and every test run, and prints a folder with the Editor logs and NUnit results. A missing required test, skip or failure stops the run. To test a specific library revision, add `--pin tl=FULL_COMMIT_ID`. Git must be able to read every selected revision.

| Case | What to look for |
|---|---|
| `tl-pure` | Tl runs with no Entities or Studio exporter. Create a Lift clip, scrub the Director, then check rewind, scene unload, bindings and plain playback. |
| `py-tl-pure` | Install Py, Py Timeline and Tl on GameObjects without Entities or Entities Graphics. Open, edit and reopen all 32 physics entries. Test two characters walking, jumping and hitting a wall, and bodies that change role during play. Check dynamic bodies and moving platforms against a manual Py session at 37, 50, 60 and 120 Hz. Studio revision `2140dccd` runs the original character checks only. |
| `py-tl` | Use the same three packages with Entities and Entities Graphics to check the authoring path. The two Py Driving PlayMode tests step the real fixed-step car and runner controllers and check live capsule targets and reuse. |
| `tl-authoring` | Add Studio JSON Export without Entities. Write a hierarchy and a linked Timeline out to JSON. The two tests need the Tl adapter tests introduced in `f9a94afd`. |
| `tl` | Tl UI comes from `tl.unity.ui`, Motion from the root of `tl.motion`, Inventory from `tl/demos/shared/Inventory`, Stats from `tl/demos/shared/Stats` and Target from the root of `tl.target`. Check each Timeline entry, export and replay a Move, reopen a pickup marker, then play Motion, Target, Stats, Inventory and a UI screen on GameObjects. |
| `kinds` | Test Timeline operations, snapshots and the recorder with Entities, Entities Graphics and Performance Testing. The check uses `-tlRateScratch` only in a new project without existing Tl settings or playable assets. Tl `54d7ee78` requires 121 cases. Tl `ef648f03` adds five clip source cases. Tl `8c09a5df` also checks track selection during playback and preview. |
| `inp-tl` | Open and edit an **Input/Window** clip. Require three GameObject PlayMode tests for director gate timing, rewind, rebind and warm allocations. |
| `bond-tl` | Check the installed Timeline menus and require seven command actor PlayMode tests covering director playback, isolation, rebind, rewind and warm allocations. |
| `together` | Install the packages in this matrix in one project. Check every installed Timeline menu, including Bond's **Influence > Aura** and **Influence > Mark** when Grid Influence is installed. Require the same Py Driving, inp Window and Bond Command PlayMode tests as in the corresponding separate profiles. |
| `matrix` | Run each supported case in its own project. For a locally available Studio commit, the matrix includes `py-tl-pure` when the selected tree contains the character reader. An explicit remote pin without a local tree still runs native validation. To test a newer bridge, use `--pin studio=FULL_COMMIT_ID` with a Tl revision that supports track targets. The recognized older Tl revisions through `535ebcd` predate the Studio adapter and retain their original set of checks. |

The actor tests remain required when you change package pins. Recognized legacy pins that predate those tests use their historical checks. For Py Driving, the checker reads the fixture from the selected Studio commit, so a shallow Studio checkout works. If you override the Studio pin, make that exact commit and its fixture available in the local checkout. It must contain one tracked, regular driving fixture in either supported folder.

On 1 January 2027 a Linux run on Unity 7000.0.0b2 recorded **780 passing cases and zero skips over 19 profiles**, using the library versions pinned by Studio `de18054e`. Ten of those profiles also passed with every library at its own `main`. An earlier run with older pins recorded 634 cases on Linux and Windows. Those reports include the headless menu, import and playback checks for those revisions. To qualify a pin update, run the affected profiles again and try the visible result from the [designer instructions](#use-the-packages-in-your-own-unity-project).

<details>
<summary><b>Check that a missing SA menu fails the release check</b></summary>

Use the same Editor and scratch output parent for both commands. The first command keeps the older Tl revision fixed and installs an SA revision that supplies the menu. The second uses the known revision from before that menu existed.

```sh
receipt=$(mktemp -d)
python3 eng/upm.py sa-tl --editor "$UNITY" --output "$receipt" \
  --pin tl=763cce90ae6bf22c23434b4229874d529a715434 \
  --pin sa=2a2e689680d7bba7b4ad8e12379436e37a5f2354
python3 eng/upm.py sa-tl --editor "$UNITY" --output "$receipt" \
  --pin tl=763cce90ae6bf22c23434b4229874d529a715434 --negative-sa
```

Look for a successful import in both output folders and a passing `sa-tl-Menus.xml` for the first run. The second should exit with a failing `sa-tl-Menus.xml`. In the recorded control, eight SA operation tests and the menu inventory failed, and two other entries passed.

</details>

### Where each library lives

Run `./s i` from Studio’s root to fetch the pinned versions. Studio includes the export window. To export without it, use the [library’s own command](#export-a-demos-settings-as-json).

See [Git installs for your own project](#use-the-packages-in-your-own-unity-project) for copyable package URLs. For a local checkout, choose **Install package from disk** and select the library's `package.json`. To add **Studio > Export JSON...**, install [`Packages/com.iafahim.studio.editor/package.json`](Packages/com.iafahim.studio.editor/package.json) or use the Git URL below.

```text
https://github.com/IAFahim/studio.git?path=/Packages/com.iafahim.studio.editor#cfa664f514b69b279a48763ab148e7277d25a982
```

Begin in `libs/<repository>/`. The next two paths start there. The final two start inside the named Unity package. For the optional adapter, look in `Editor/Studio/` inside the package.

| Repository | Shared C# or assets | Unity package | Unity runtime or assets | Standalone JSON writer |
|---|---|---|---|---|
| `tl` | `src/Tl.Core` | `unity/com.tl.unity` | `Core` and `Runtime` | `Editor/Timeline` |
| `tl.motion` | Move, Step, Scale, Spin and Tint | Repository root | Motion tracks | Use Timeline export |
| `tl.target` | Unity only | Repository root | Target roles, and the Move To and Set Target clips | None |
| `tl.unity.ui` | UI clips | `com.tl.ui` and `com.tl.unity.ui` | Screen playback in `com.tl.unity.ui` | Use Timeline export |
| `sv` | `src/Sv.Core` and `src/Sv.Columns` | `packages/com.sv.unity.v4` and `packages/com.sv.columns.entities` | `Runtime` in each | `Editor` in each |
| `grid-influence` | `src/Gi` and `samples/profile` | `unity/com.gi.entities` | `Runtime` and `Authoring` | `Editor/Profile` and `Editor/Samples` |
| `sa` | `src/SA.Animation` and `src/SA.Motion` | `packages/com.sa.unity` | `Runtime` | `Editor` |
| `bond` | `src/Bond.Core` | `packages/com.bond.unity` | `Runtime/Core` | `Editor`, `Editor/Sv` and `Editor/Elements` |
| `inp` | `Packages/com.iafahim.inp/Runtime/Core` also builds via `src/Inp` | `Packages/com.iafahim.inp` | `Runtime/Unity` | `Editor` |
| `py` | `src/Py` | `unity/com.iafahim.py` | `Runtime` | `Editor/Bakers` |
| `humanoid-clips` | `com.humanoid.clips/Models` | `com.humanoid.clips` | Imported FBX assets | `Editor` |
| `needle-cs` | `src/Needle` | `unity/com.needle.inference` (optional) | `Runtime` | `Editor/Agents` |

Optional connections have their own packages or assemblies. Input’s TL package is `Packages/com.iafahim.inp.tl`. SA Layers enables `packages/com.sa.unity.layers/Runtime/Timeline` with `packages/com.sa.unity.tl` version 0.1.3 or later. The two sv packages above put their TL assemblies in `Tl/`. Bond groups integrations under `Runtime/`, including `SvTl/`.

Studio's [Py Timeline](#build-a-physics-scene) package connects Py and TL. Its [standalone reader](Packages/com.iafahim.py.timeline/ServerTests~/JsonProof.cs) lives beside the Unity code.

The [shared export window](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/JsonExportWindow.cs) and its adapters compile for the Editor only. [StudioExportTests](Assets/Studio/Editor/Tests/StudioPreviewTests.cs) checks that player code neither includes nor references these tools. Clicking **Export...** writes the files. Your program chooses what to load and when to step each library. Studio adds no per-frame export or shared simulation to player builds. [Try a crowd and a physics scene](#export-a-demos-settings-as-json) with .NET 10.

### Add a library to the Editor tools

**Studio > Demos** uses the installed packages' `samples` entries in `package.json`. Add a scene to a sample and describe it in the package's `studio-demos.json` for its preview and instructions. The [manifest reader](Assets/Studio/Editor/StudioManifest.cs) matches the sample and scene. Another Editor window can use [DemoScenes](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/DemoScenes.cs) directly.

[Export a demo's settings as JSON](#export-a-demos-settings-as-json) lists what to select for each writer, the files it makes and two examples.

To opt in, put a public, sealed, stateless [`Studio.Authoring.IJsonExport`](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/IJsonExport.cs) adapter with a public parameterless constructor in `<Library>.Studio.Editor/` (flat at the package root). Give its assembly definition **Editor** as its only platform, disable **Auto Referenced** and reference `Studio.Authoring.Editor` and your library's Editor assembly. Define `STUDIO_AUTHORING` for `com.iafahim.studio.editor` version `0.1.0` or later and require that symbol in **Define Constraints**.

Use a unique lowercase package ID for `Id`, a readable `DisplayName` and a quick read-only `CanExport`. In `Write(directory)`, recheck the input and call the standalone writer to produce at least one UTF-8 `.json` file in the supplied empty folder. Use stable keys for external objects. Report missing bindings with an exception. Keep dialogs, asset changes and saving out of the writer.

<details>
<summary><b>How Studio keeps your exports and scenes safe</b></summary>

Close the demo with **Unload demo** to return to your original scenes. To stay where you are, choose **Keep scenes...**.

Let *S* list scene paths, GUIDs, loaded and active flags in order. [Opening A](Packages/com.iafahim.studio.editor/Studio.Authoring.Editor/DemoScenes.cs) records *S*. Each switch checks the clean demo setup and retains *S*, changing only the expected demo list. By induction **Unload(Open B(Open A(S))) = S** when operations succeed, scene identities persist and you keep the same Editor session. **Unload demo** checks equality after restoration. Saved edits, imports, selection and Undo history lie outside *S*.

If you change any of this, run **StudioExportTests**, **JsonExportCatalogTests** and **DemoSceneTests** in Edit Mode.

</details>

### Update an older checkout

Studio gets the Timeline player from `libs/tl`, UI from `libs/tl.unity.ui`, Motion from `libs/tl.motion` and Target from `libs/tl.target`. The SA animation packages and Inbetween share one checkout too. After you pull Studio, Git can leave the old folders in `libs/`. Unity reads the new paths from the package list. The old folders can still contain local work.

1. Close Unity. Back up your entire old Studio folder, including hidden `.git` files and folders. Run `git status` in Studio and in each library you edited. If you committed changes while the library was detached, run `git branch before-upgrade HEAD` in that library to give your work a name.
2. From the folder containing your old Studio folder, make a fresh checkout beside it.

   ```sh
   git clone https://github.com/IAFahim/studio.git studio-new && cd studio-new && ./s i && ./s check
   ```

3. Copy your own assets together with their `.meta` files into the new checkout. Review your Studio changes with `git diff HEAD` in the old checkout and bring over the edits you need. Reapply library edits on a new branch in the matching folder below. Compare each change with the new sources before bringing it over.

   | Old folder under `libs/` | New folder under `libs/` |
   |---|---|
   | `tl.unity` | `tl/unity` |
   | `tl/unity/ui` | `tl.unity.ui` for the UI packages, guide and pictures. |
   | `tl/demos/shared/Motion` | `tl.motion` for the Motion pack and sample. |
   | `sa-motion` | `sa` |
   | `com.sa.unity` | `sa/packages/com.sa.unity` |
   | `sa-inbetween` | `sa/inbetween` |

4. Run `./s g` in the new checkout and try your demos. Keep the old folder and the backup until you've verified your work. To store the old checkout elsewhere, move the whole Studio folder so Git can still find the library histories under `.git/modules`.

### Change a library

The folders directly under `libs/` are real git repositories, and Unity uses them directly. If you change a file there, every demo and test uses your change.

1. In `libs/<repository>`, start a branch at the version Studio uses with `git switch -c my-change`. Read the library's own rules in its `AGENTS.md`, then make your change.
2. Go back to `studio` and run `./s t`.
3. Commit and push in the library.
4. In `studio`, run `git add libs/<repository>` and commit. This tells Studio to use your new version.

<details>
<summary><b>What's in each folder</b></summary>

| Folder | What's inside |
|---|---|
| `libs/` | Studio pins one version of each of the twelve library repositories. |
| `Assets/Studio/Showcase` | The Studio Showcase and its panel. |
| `Assets/Studio/AnimationLab` | Animation Studio. |
| `Assets/Studio/InputLab` | Input Lab. |
| `Assets/Studio/MotionMatching` | The Motion Matching Demo. |
| `Assets/Studio/Py` | Py Demo, Py Grab, Py Surfaces, Time Lab, Stunt Dummies, Parcel Factory, Pinball, Stampede, Smash Yard, Raft Rapids, Pip's Island and Laggy Race. |
| `Assets/Studio/Editor` | The Studio window, the demo builders and the preview recorder. |
| `Assets/Phone` | The Android app's launcher. |
| `Packages/com.iafahim.studio.editor` | The Editor window and interface for [JSON export](#export-a-demos-settings-as-json). |
| `Packages/com.iafahim.py.timeline` | The physics stories, the Physics Blocks window and the server version. |
| `eng/` | Scripts for tests, phones, screenshots and the offline guide. |
| `s` | The `./s` command. |
| `studio-demos.json` | The text and pictures on the cards of the demos Studio builds itself. |

The demos are built on your own PC and don't go into git. Only `Assets/Studio`, `Assets/Settings`, `Assets/Phone` and the input actions are committed. **Set Up All Demos** builds only what's missing, and never runs a Reset or Export menu. **Studio > Settings** lists the demos it skips and any extra builders it runs. To make a fresh Showcase, choose **Studio > Rebuild Showcase...** and save the scene.

</details>

### Test your change

Run `./s c` to check that everything compiles, and `./s t` to run the Unity tests. Close Unity first, because only one Unity can have the project open.

<details>
<summary><b>Which command tests what</b></summary>

| To check | Run |
|---|---|
| that it compiles | `./s c` |
| everything in Unity | `./s t` |
| that this README is still the only documentation | `python3 eng/check-docs.py` |
| only some tests | `S_TEST_FILTER='Inp.UnityHost.Tests' ./s t` |
| only one kind of test | `S_TEST_PLATFORM=PlayMode ./s t` |
| compile, demos and tests in one go | `./s pins && ./s check && ./s ci` |
| the tests that need a graphics card | `./s graphics` |
| the libraries without Unity | `./s n` |
| that packages only use what they say they use | `python3 eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt` |

The logs go to `Logs/s`, or to the folder you name in `STUDIO_LOG_DIR`. If you have several copies of Studio on one PC, give them all the same `STUDIO_UNITY_LOCK` folder, so that they take turns.

</details>

<details>
<summary><b>What the package check looks for</b></summary>

Unity builds the libraries' runtime code from C# source. The package check catches stray DLLs in local library packages, even when Git ignores them. The Roslyn generators in tl, sv and the optional Needle package help the compiler build that code. Their import settings carry the `RoslynAnalyzer` label and disable every platform.

The check also catches packages missing from `testables`, unguarded dependencies and new links between libraries missing from [`eng/unity-package-review.txt`](eng/unity-package-review.txt).

Only add a link to that list after you've compiled with and without the other library, and remove the lines it calls obsolete. Exit code 1 means there's something to look at, and 2 means it couldn't read the project. Run `./s ci` to check whether a job actually ran in Burst, Unity's fast compiler.

</details>

<details>
<summary><b>Run the tests on GitHub</b></summary>

The Unity tests run on the owner's own PCs, because they need a licence, so only the owner of this repository can start them. Push a reviewed commit to a branch with one of these names:

| Branch | What runs |
|---|---|
| `unity-queue/linux/test-TASK` | the Unity tests without graphics on Linux |
| `unity-queue/windows/graphics-TASK` | the Unity tests without graphics, then the graphics tests on the RTX 3060 |
| `unity-queue/linux/render-TASK` or `unity-queue/windows/render-TASK` | the tests, then pictures of five demos |
| `unity-queue/linux/capture-TASK` | the tests, then screenshots of the Unity Editor and Needle |

```sh
git push origin STUDIO_SHA:refs/heads/unity-queue/linux/test-TASK
```

Or start it by hand from `main`:

```sh
gh workflow run studio-unity.yml --repo IAFahim/studio --ref main -f commit=STUDIO_SHA -f runner=Linux
```

When it's finished, you get the library versions, the logs, the test results and any new `.meta` files. Commit those `.meta` files, and never write them by hand. Unity runs code from the commit, so read the change before you start the tests.

The Linux test runner has no access to a graphics card. Its software renderer failed a graphics test. We checked Vulkan on a separate Linux PC with a Radeon 740M.

</details>

<details>
<summary><b>Where the numbers in the steps come from</b></summary>

When a step on this page says what you'll see, like "the cube lands at 3", that comes from the demo's code and tests. If you change one of these, change the step too.

| Look in | For |
|---|---|
| `MotionDemoTests.cs` and `HelloTlBuilder.cs` | How big the sphere gets, and where the cube lands. |
| `BasicsTests.cs` and `HelloSvTests.cs` | The progress bar, and the health and shields in Hello sv. |
| `GiSenseTests.cs` and `BondInfluenceBondTests.cs` | What the sphere smells, and how the Leader, the rule and the scatter fit together. |
| `ClipSwitcherTests.cs`, `StudioWalkProgramTests.cs` and `RigAuthoringEditor.cs` | Changing moves, the walk's timing, and the character settings. |
| `StudioPyDemoTests.cs` and `NeedlePlaygroundController.cs` | The physics rewind, and how Needle moves the squad. |

`Studio.Showcase.Tests.MotionMatchingPlaybackTests` checks that the Motion Matching Demo really plays all four speeds and moves the mannequin's skin. It needs a graphics card, so build the demos first. Run it again with `-force-vulkan` if you're looking for a Vulkan problem.

The pictures from the running demos came from tests on GitHub: [Events, Crowd and Force](https://github.com/IAFahim/studio/actions/runs/50581254726), [Motion Matching and Py Demo on Linux](https://github.com/IAFahim/studio/actions/runs/50583970621) and [on Windows](https://github.com/IAFahim/studio/actions/runs/50584766911), [the SA crowd](https://github.com/IAFahim/studio/actions/runs/50585898889), [the Showcase with its squares](https://github.com/IAFahim/studio/actions/runs/50595279540) and [without](https://github.com/IAFahim/studio/actions/runs/50590368413), [Crowd and Stealth](https://github.com/IAFahim/studio/actions/runs/50593403900), and [Needle](https://github.com/IAFahim/studio/actions/runs/50587885780).

</details>

### Make new pictures

<details>
<summary><b>Record a preview for a demo's card</b></summary>

1. Build the demos with `./s d` and close Unity.
2. Record one demo. On a Linux PC without a screen, put `xvfb-run -a` in front of `./s p`.

   ```sh
   STUDIO_PREVIEW_ONLY='Input Lab' ./s p
   ```

3. Look at the pictures in `Logs/previews`. To change the timing, the crop or the buttons it presses, edit [`eng/preview-shots.json`](eng/preview-shots.json) and record again.
4. Put a new version in the file names, like `menu-v3.jpg`, and upload them to the `media` release of the library the demo belongs to. Pictures don't go into git, so that Studio stays quick to download.
5. Put the new addresses and captions in that package's `studio-demos.json`, and press **Refresh** in the Studio window.

These are the settings in `eng/preview-shots.json`. Positions go from 0 to 1, starting at the top left.

- `Start` and `Seconds` choose the moment.
- `Zoom`, `ShiftX` and `ShiftY` move the camera.
- `CropX`, `CropY` and `CropWidth` cut the picture.
- `Background` changes the sky, and `Field` draws a heat map on top.
- `Steps` presses keys or moves the mouse.

This is what goes on a card in `studio-demos.json`:

| Field | What goes in |
|---|---|
| `sample`, `scene` | The sample's exact name in Package Manager, and the scene's file name without `.unity`. |
| `shows`, `changes`, `tryIt` | Three short sentences: what you see, what the library makes happen, and what to try. |
| `media` | The pictures. The first `video` plays at the top. |
| `kind`, `url`, `title` | `video` or `image`, a GitHub release address, and a name for the button. |
| `seconds`, `captions` | How long the loop lasts, up to ten seconds, and two to four lines with a `start`, an `end` and a `text`. |

A `video` is one big picture with 40 frames, five across and eight down, each 400 × 224. A file can be up to 8 MiB and 4096 pixels on a side. Unity keeps the ones it has downloaded in `Library/Studio/Previews`. To start clean, close Unity and delete that folder.

</details>

<details>
<summary><b>Take new screenshots of the scenes</b></summary>

You need Unity with a licence, the demos built with `./s d`, Python 3.9 or later, and a new folder outside this one for the pictures. On Linux you also need `xvfb-run`, `Xvfb`, `xauth` and `libX11.so.6`.

```sh
python3 eng/capture-designer.py --target scenes /tmp/studio-scenes --unity /path/to/Editor/Unity
python3 eng/capture-designer.py /tmp/studio-shots --unity /path/to/Editor/Unity
python3 eng/capture-designer.py --target needle /tmp/needle-shots --unity /path/to/Editor/Unity
```

The first line plays the Showcase, Motion Matching, Sv playground, Py Demo and Clip Switcher and takes a picture of each. The second takes pictures of the Unity Editor itself, and the third of Needle. On Windows, use PowerShell, which finds Unity by itself in Program Files:

```powershell
py -3 eng/capture-designer.py --target scenes "$env:TEMP/studio-scenes"
```

- **It works on a copy.** The script copies the project to a temporary folder and cleans up afterwards. It waits for the lock in `STUDIO_UNITY_LOCK`.
- **Check the result.** `manifest.json` in the new folder says which pictures worked, and with which graphics card. If one is missing or timed out, the run failed, and `editor.log` and `launcher.log` say why. Look at every picture before you use it.
- **Check that the squad really walks.** Run `bash tools/fetch.sh` in `libs/needle-cs`, then use `--target needle-order` and a new folder. Compare the positions in `manifest.json` with the two arena pictures on this page. It doesn't test the voices.
- **Unity asks about its terms.** The person who installed Unity has to read and accept them. `unity terms status` shows whether they have.
- **On GitHub:** the `render-` and `capture-` branches in [Test your change](#test-your-change) take the same pictures.

</details>

<details>
<summary><b>Save this page to read offline</b></summary>

This turns this README into one HTML file with the pictures inside, for someone without internet. You need Python 3.10 or later and `md2html` from [MD4C](https://github.com/mity/md4c).

```sh
python3 eng/guide/build-guide.py
```

It writes `Logs/studio-readme.html`. The first time, it downloads the demo pictures and keeps them in `Logs/guide-media`.

</details>

## What's been tested, and what hasn't

The Unity tests pass on Linux and Windows, and the demos have run on one Android phone. Macs, iPhones and consoles haven't been tested.

Nobody has followed every step on this page from top to bottom yet. If one is wrong, [please tell us](https://github.com/IAFahim/studio/issues).

<details>
<summary><b>The exact results</b></summary>

On 26 December 2026 we tested Studio commit `e71c3ec`.

- [Linux without graphics](https://github.com/IAFahim/studio/actions/runs/51945011053) passed 2,936 tests and skipped 184.
- [Windows](https://github.com/IAFahim/studio/actions/runs/51945011057) passed 2,939 tests and skipped 181 in the first run without graphics.
- **Graphics** tests passed on Linux with a Radeon 740M using Vulkan and on Windows with an RTX 3060 using Direct3D 11. On each, all 81 Edit Mode and 18 Play Mode tests passed. They covered 98 skipped tests and repeated one earlier pass.
- **Timeline** skipped 38 tests because Studio has more timeline kinds than TL allows. All 38 [passed in TL’s own project](https://github.com/IAFahim/tl/actions/runs/51934380613).
- **Bond** produced the same final number on Windows and Linux after 300 frames of the same recording.

Other skipped tests require extra assets, a clean scene or Windows, or run only on request.

An earlier test ran the demos on one Android phone using Vulkan.

</details>
