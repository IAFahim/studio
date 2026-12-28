# Studio

Studio is a Unity project full of small demos you can play and change. There are more than 40, and they show what ten game libraries can do.

![Finn the courier lands on the far pier and a green tick pops up. The scene is Puff Post, one of the demos in Studio.](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png)

*This is Puff Post, one of the physics demos. Finn the courier floats up on a fan, shrinks to fit through the gate, and lands on the other pier with the mail.*

Most games need the same things, like health, animation, physics, menus and crowds. Each library does one of those jobs, so you don't have to build it from zero. Studio is where you can try them before you use them:

- **Play the demos.** Open one, press Play, and watch it or take control.
- **Change them.** Type a new number in Unity and see what happens. You don't have to write any code, and if you break a demo, you can reset it.
- **Use the libraries in your own game.** Each one has its own page that shows how to add it.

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

## The libraries

The tl and SA libraries each include several packages. Click a name to see its install steps and code examples.

| Library | What it does | Demos |
|---|---|---|
| [**tl**](https://github.com/IAFahim/tl) | Makes things happen at the right moment, like a jump or a hit, and can play them backwards. | [Small programs](https://github.com/IAFahim/tl/blob/main/demos/README.md) and a [3 minute film](https://github.com/IAFahim/tl/blob/main/demos/film/release.mp4) |
| [**tl.unity**](https://github.com/IAFahim/tl/tree/main/unity) | Puts tl in Unity's Timeline window. | [9 demos](#tlunity-timelines) |
| [**tl.unity.ui**](https://github.com/IAFahim/tl.unity.ui) | Animates menus, health bars and other screens. | [5 demos](#tlunityui-menus-and-screens) |
| [**tl.motion**](https://github.com/IAFahim/tl.motion) | Moves, turns, resizes and colours things on a timeline. | [Motion Demo](#tlunity-timelines) |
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

To take settings from a demo into your own code, see [Export JSON](docs/export-guide.md).

Open **Studio > Demos** and search by library or mechanic. Click **Import** to copy a package sample into the project. If its scene needs building, use **Set Up All Demos** first.

1. Save all open scenes, including any untitled ones. Choose **Open** to inspect a scene or **Play** to run it. Stop Play mode before switching demos.
2. Open another card to switch. **Unload demo** brings back your original scenes in order, including which were loaded and which was active. The imported files stay on disk.
3. To make the open scenes your new starting point, choose **Keep scenes...** and confirm. Cancel keeps the return point.

Studio remembers one return point across script reloads and Play mode in this Editor session. If you change the scene list by hand, put it back or choose **Keep scenes...**. If a scene is missing, restore it with its original `.meta` file. Save edits before switching. Selection, Undo history and file contents are outside the return point.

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
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/bond-timeline-unit-v2.png" width="270" alt="A unit with a white ring under it, stepping away from the others"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md">Timeline Unit</a></b><br>A hurt unit runs away when you press a button.</td>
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

**That's all you need to play.** Everything below is for later, when you want to do more. Click a line with a small arrow to open it.

- [Change a demo](#change-a-demo)
- [Build your own scene](#build-your-own-scene)
- [Use the libraries without Unity](#use-the-libraries-without-unity)
- [Put the demos on your phone](#put-the-demos-on-your-phone)
- [How fast it is](#how-fast-it-is), and [all the commands](#all-the-commands)
- [Work on Studio's code](#work-on-studios-code)
- [What's been tested, and what hasn't](#whats-been-tested-and-what-hasnt)

## Change a demo

Stop Play before you change anything, because Unity throws away most changes you make while a demo is running.

These are the Unity words you'll meet below:

- **Scene:** the place where a demo's objects are. A **SubScene** is a scene inside it. Tick its checkbox in the Hierarchy to open it, and save it when you're done.
- **Hierarchy:** the list of objects in the scene.
- **Inspector:** the panel with the settings of whatever you've selected.
- **Timeline:** a window that shows what happens when. Each block on it is a **clip**, and the **playhead** is the line that marks the current time. Open it with **Window > Sequencing > Timeline**.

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

**A bigger sphere** (Motion Demo)
1. In the **Motion Demo Objects** SubScene, select **Sphere** and open its timeline.
2. Click the clip on the **Scale** track and change **To** from `(1.5, 1.5, 1.5)` to `(2, 2, 2)`.
3. Play. The sphere grows more, at the same moment as before. With `(1, 1, 1)` it only changes colour.

**Harder hits** (Events Demo)
1. In **Events Demo Objects**, select **Knight** and open the **Combo** timeline.
2. Each **Strike** clip takes 6 health. Change the **Amount** of one to `20`.
3. Play, and one of the hits takes a big bite out of the dummy's health. Before the change, 15 hits in ten seconds left it with 10.

**A double spin** (Crowd Demo)
1. Open `Scenes/Dancer.prefab` in the demo's folder and select **Spin** on its **Dance** timeline.
2. Change **Turns** from `1` to `2`.
3. Play. Every dancer now turns twice in the same half second.

**One more step** (any timeline that moves something)
1. Choose **+ > Motion > Step**, then **Add Tl Clip** on the new track.
2. Set **By** to `(0, 0, -2)` and the length to one second.
3. Play. **Move** says where an object should be, and **Step** adds a bit on top.

You can use **Move**, **Step**, **Scale**, **Spin** and **Tint** clips on any object. If you need a clip that does something new, a programmer writes it once and then you can use it everywhere.

</details>

<details>
<summary><b>tl.unity.ui:</b> stop the progress bar halfway</summary>

1. Open **Basics**. In the **Basics Objects** SubScene, select **UI Sequence**.
2. In the Timeline window, click **Progress fills**. Leave **Property** on **Value** and keep **Hold** ticked.
3. Change **To** from `1` to `0.5` and play. The bar fills to half and stays there.

If the screen is blank, select **UI** in the main scene and check that its **Panel Renderer** has Panel Settings and `Basics.uxml`. If only the bar is missing, check that `progress` is in the layout and in **Target Names** on **Tl UI Timelines**. **Window > Tl UI > Monitor** shows what's connected while the demo runs.

</details>

<details>
<summary><b>sv:</b> a bigger shield, a slower fight</summary>

**A bigger shield for the knight** (Hello sv)
1. Open **Window > sv > Pack Authoring**. Set **Pack folder** to the demo's `Pack` folder and click **Load**.
2. In `templates.sv.json`, change the knight's `"Shield":15` to `"Shield":30`. Click **Validate**, then **Save**.
3. Set the namespace to `Hello.Sv`, set the output to the demo's `Generated` folder and click **Regenerate**. Wait for Unity to finish.
4. Play. The knight now keeps all 100 health. Without a shield it would drop to 70. The hero still ends at 25, and the heal brings it back to 75.

**A slower fight** (Arena)
1. Open **Arena Fighters** in the Hierarchy and select **Fire Caster**.
2. Double **Hit Interval** and save the SubScene.
3. Play. The dummy lasts longer, but it still falls on the twentieth hit.

</details>

<details>
<summary><b>grid-influence:</b> see the heat, and fool a guard</summary>

**See what the crowd feels** (Crowd)
1. Play, then open **Gi > Field Window** and pick a layer.
2. Move the mouse over a square to see how warm it is and which way the heat slopes. The crowd turns where the slope turns.

**A guard who can't hear well** (Stealth)
1. Open **StealthSubScene** and select a guard. Change **Sweep Rate** from `40` to `0`, and the guard only looks in one direction.
2. Make **Hearing** lower than `26` and save the SubScene.
3. Play, and see how close you can run. If one guard sees you, they all turn towards you, whatever they heard.

In the Studio Showcase, **Gi > Toggle Game View Field Draw** hides or shows the coloured squares.

</details>

<details>
<summary><b>bond:</b> write your own rules</summary>

![The Sv playground: units on the left, the rule box on the right](docs/images/bond-rules.png)

**A button that gives power** (**Bond > Build Sv Lego Playground**)
1. Play and choose **beast** in the Units list. Click **Run** if the demo is paused.
2. Paste this into the **Rules** box, click **Check** and then **Arm rule**:

   ```text
   WHEN input HitButton THEN boost_power 35 for 180 frames
   ```

3. Click **Press HitButton**. Power goes up by 35 for 180 frames. **Press JumpButton** does nothing, because the rule isn't about that button.
4. **Revoke** removes a rule, and **Reset** starts the demo again. To have a rule ready every time, put it in **Starter Rule** with **Bond > Edit Lego Cast Settings**.

**A unit that gets angry.** Click **Reset** and arm this rule: `WHEN value Health drops THEN boost_power 20 for 60 frames`. Then hit the beast. If the hit only touches its shield, nothing happens.

**A unit that runs away** (**Bond > Build Timeline Unit Playground**)
1. Choose **beast** and arm this rule:

   ```text
   When HitButton is pressed, if Health is below 50% of MaxHealth, then play_tl Retreat.
   ```

2. Press **HitButton** while the beast is healthy, and it stays where it is. Hit it until it has less than half its health and press again. Now it runs six metres.
3. To bring it back, choose **Return** and press **play_tl**.
4. For a shorter run, stop Play, open `Assets/BondTimelineUnit/Retreat.playable` and change the **Move** clip's **To** Z from `6` to `3`.

**A torch that can't light the grass** (**Bond > Elements > Build Elements Playground**). In `Assets/BondElements`, set **ElementsTuning > Heat Stamp > Radius** to `0`. The torch still burns, but the fire doesn't spread. Set it back to `2` afterwards.

**Bond > Bond Studio** checks a rule for you without pressing Play.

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

**Open sample** on the card opens the simpler original scene. Select **Crowd** there and change **Count** from `100` to `25` and **Spacing** from `1.5` to `2`. To stop the hero waving between seconds 8 and 14, clear **Gesture** on `Showcase Character.prefab`.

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

**A pause before the jog** (Motion Matching Demo, **Studio > Build Motion Matching Demo**)
1. Select `Assets/Motion Matching Demo/Walk Program.asset` and open **Steps**.
2. Change the **Speed** of the second step from `1.4` to `0` and play. The mannequin now stands still for about five seconds before it jogs.
3. While it runs, try **Lock**, **Warp left**, **Centre** and **Warp right**. **Auto** gives control back to the Walk Program.

If you built this demo a while ago, **Studio > Enable Motion Matching Foot Lock** adds foot locking, and **Studio > Restore Motion Matching Demo Weights...** updates its settings.

**A head that keeps still** (Reactions Demo)
1. Open the **Subscene** and select **UAL Inertial Head Target**.
2. Change **Range** from `(0.6, 0.1, 0)` to `(0, 0, 0)` and play. The head stays still while the hand keeps following its target.

**Your own character**
1. Select a humanoid model, for example `UAL1_Standard.fbx` in **Packages > Humanoid Clips > Models**, and choose **Tools > SA > Set Up Character**. This makes a prefab, a ready-to-use character, in `Assets/SA/Characters`.
2. On the prefab's **Rig Authoring**, set **Start animation** to `Walk_Loop`. If the list is empty, add the model under **Animation packs**.
3. Drag the prefab into a SubScene, save, put the camera in front of it and press **Play**.
4. To slow it down, open **Advanced (optional) > Time Scale**. `0.5` is half speed and `0` freezes it.

</details>

<details>
<summary><b>py:</b> a floating capsule, stronger hands and slippery rubber</summary>

**A capsule that floats** (Py Demo, **Studio > Build Py Demo**)
1. Select **Py Demo > Capsules > Capsule 0** and change **Mass** from `1.5` to `0`.
2. Play. The other capsules fall, but this one stays in the air, because an object with no mass never moves.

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

Pinball is a flat arcade table. Each bumper flashes, swells and adds 100 points when the ball hits it. The score carries over when the next ball rolls into the launch lane.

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

**Make rubber slide on ice** (Py Surfaces, **Studio > Build Py Surfaces Demo**)
1. Play. Wood slides furthest on ice. Rubber doesn't, because there's a special rule for rubber on ice.
2. Stop Play, press **Surface settings** and delete the Ice and Rubber entry under **Pairs**.
3. Play, or press **Space** to launch again. Now the rubber crate slides too.

You can also change **Friction** and **Tyre Grip**, or add a fourth surface. The lanes are rebuilt for you.

**Lower jumps** (Playground)
1. In **Package Manager > py > Samples**, import **Playground**. Then choose **py Playground > Build Scene**.
2. Open `Settings/Player.asset` and halve **Jump Speed**. Steering and suspension are in `Settings/Car.asset`, and gravity is in `Settings/World.asset`.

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

- **A harder combo:** press **Moves** on the card, open **Checks > Rising strike > Sequence** and change **Maximum gap in ticks** on the second step from `30` to `4`. Then press **P**. Its two presses are 14 ticks apart, which is now too slow, so you only get a Heavy.
- **A smaller squad:** press **Lab settings** and change **Squad Size** from `100` to `12`.
- **Other buttons:** press **Controls**.
- **Your own scene:** choose **GameObject > inp > Input session**. This makes a player, a session and some files to start from in `Assets/Input Starter`. To allow a move only during part of a timeline, put an **Input/Window** clip there and give it the same Window ID as the rule. [inp's Unity guide](https://github.com/IAFahim/inp/blob/main/docs/unity.md) and [timeline guide](https://github.com/IAFahim/inp/blob/main/docs/timeline.md) explain more.

</details>

<details>
<summary><b>needle-cs:</b> set it up, then give an order</summary>

1. In Unity Hub, add the project `libs/needle-cs/unity/NeedleDemo`.
2. In a terminal, go to `libs/needle-cs` and run `bash tools/fetch.sh`. This downloads the AI and the voices.
3. In NeedleDemo, choose **Tools > Needle > Set Up Demo Files** and pick `libs/needle-cs/ref`.
4. Choose **Tools > Needle > Open Playground Scene**. Select **NeedleDemoRig** and turn off **Auto Demo**, so that the demo waits for your order.
5. Play, and send `move to 10, 8`. The panel shows how the AI understood you.

To see that understanding and moving are separate, stop Play, change **Move Speed** from `7.5` to `0` and send the order again. The AI still understands it, but nobody walks.

For voices, import **Needle Inference > Samples > Speak** in Package Manager and choose **Tools > Needle > Open Speak Scene**.

If you can't type in the text box, look for a message about a missing model, and check that **Model File** has the name of the file you downloaded.

</details>

## Build your own scene

You can copy a demo and change it, or start with one of these.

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

A world accepts one owner at a time. Keep this example on its own clock. Timeline director playback on ordinary GameObjects still needs a binding for the physics tracks. The SubScene workflow below uses Entities.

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

Bind each track to a GameObject with an enabled **Scene Body** under the same **Scene World**. The existing `CharacterTimeline` reader accepts these **Physics** clips:

| Scene Body role | Clips |
|---|---|
| Character | Movement, Jump and Shape |
| Dynamic | Force, Torque, Impulse, Angular impulse, Velocity change, Collision, Gravity, Damping, Collider, Shape, Surface and Layers |
| Static | Collider, Shape, Surface and Layers |
| Kinematic | Move, Rotate, Collider, Shape, Surface and Layers |

Impulse, Angular impulse, Velocity change and Jump fire once at the first tick of a clip. Force and Torque act throughout their clips. Collision, Gravity and Damping return to the body's starting settings after their clips. Move and Rotate act relative to the starting pose. Use **Hold** on either channel to leave it at the final value.

For example, bind a Force track and an Impulse track to one Dynamic box. Give the force a duration of one second and start the impulse halfway through. The reader submits both inputs on that tick and takes one physics step for the whole world. A Kinematic platform can move and rotate at the same time on two tracks.

Keep one track per input per body, with literal values and separate windows. Static bodies can provide floors and walls. Clips that need joints, a vehicle or a platformer controller need a different host. The reader rejects unsupported clips, wrong roles, duplicate inputs and missing targets before it takes ownership. The next seek releases the world and returns false if you change a binding, mute its track or change the body's role. Reopen the session after editing the asset or targets.

#### Fit a character under a low ceiling

On the runner’s **Scene Body**, expand **Presets**. Add one element, set **Size** to **1, 1, 1** and bind a **Physics/Shape** track to the runner. Set the clip’s **Preset** to **1**. A character reads X as diameter and Y as full height in metres. Its feet stay at the same origin. Use a positive diameter and at least that much height. Movement and Jump still work while the shape changes.

Slot **0** means the original. Slot **1** means the first row on the bound body. Two runners can share a Timeline asset and have different rows on their own GameObjects. When the clip ends the character tries to stand up. If a ceiling blocks it, Py keeps the smaller capsule and tries again each tick until there is room. This host uses the basic character controller. Crouch rules for the platformer controller belong to the SubScene setup.

For a box, **Size** gives the three full dimensions in metres. **Surface** controls friction, bounce and collision response. **Layers** holds the Py collision filter. **Collider** changes all three together. **Shape**, **Surface** and **Layers** change one part each. When clips target the same part, the last track in output order wins. The next empty tick restores the original settings. Collider changes affect physics only. Child artwork keeps its original size.

Set up the rows before opening playback. Each session captures its own copy. You can also pass the same `PhysicsPreset[]` on `PhysicsActor.Presets` to a .NET `PhysicsPlayback`. To copy a single row, use `JsonUtility.ToJson(row)` and `JsonUtility.FromJson<Py.Timeline.PhysicsPreset>(json)`. The Physics Timeline JSON scene exporter below still needs a baked rig.

The caller supplies the clock. The **Tl Director** Play button and Timeline preview do not step this reader.

#### Send this Scene World to a .NET program

1. Stop playback. Put a **Playable Director** under the **Scene World** and bind its physics tracks to the Scene Bodies. Give each body a unique path under the world. Two directors can share an asset and bind it to different objects.
2. Select the **Scene World** if it has one director. If it has several, select the director you want on its own child GameObject.
3. Choose **Studio > py > Export Scene World JSON...** or **Py Scene World** in Studio’s JSON window. Save to a fresh folder outside Assets. The exporter uses the Tl project tick rate.
4. Run the [plain .NET example](Packages/com.iafahim.py.timeline/README.md#scene-world) on the resulting `py.scene.json`. It steps every tick twice and checks the physics digests.

The file keeps the body order, initial poses, role, mass, preset tables and literal clip data. The reader resolves each binding at export. Re-export after changing targets or presets. This workflow needs neither a SubScene nor Entities.

### Build a physics scene

![The Physics Blocks window next to the Momentum Relay scene in Unity](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-v1.png)

1. In a SubScene, select a box, a ball or a capsule. A **Py Body**, **Character** or **Vehicle** you've set up works too. Choose **Studio > py > Create Physics Timeline** and save the new timeline.
2. Open **Studio > py > Physics Blocks**. Choose the object, move the playhead to the right moment, choose a block and click **Add**.
3. Turn on **Preview** and drag the playhead. Change the clip in the Inspector until you like it.

Put everything that takes part under one **Py Timeline Scene** object, and don't move that object. Time counts in frames, 60 a second, starting at 0.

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

</details>

### Four smaller things to build

<details>
<summary><b>Push a cube</b></summary>

1. Put a cube at the origin, `(0, 0, 0)`, in a SubScene. Make a timeline with **Create > Tl > Timeline** and set **When it ends** to **Stop**.
2. Put the timeline on the cube's **Playable Director** and tick **Play On Awake**.
3. In the Timeline window choose **+ > Force > Force**, then **Add Tl Clip**. Set the start to 0 s, the duration to 2 s, the direction to `(1, 0, 0)`, the strength to `2`, and a flat falloff at `1`.
4. Play. The cube slides about four metres and stops.

This push goes through walls. If your object has to bump into things, build a physics scene instead.

</details>

<details>
<summary><b>Leave a scent and follow it</b></summary>

1. In a new scene, make two assets: **Create > Gi > Profile** and **Create > Gi > Stamp**.
2. On the profile, add a grid with Power `7`, Origin `(-64, -64)` and Size `128`. Click **Add Persistent** and call the layer `Smell`. On the stamp, choose **Cone**, Radius `10` and Value `100`, and add it to the profile's **Stamps**.
3. In a SubScene, add an empty object with **Gi Profile Authoring**, and a cube at the origin with **Gi Emitter Authoring**. Choose the profile, `Smell` and your stamp. Set **Gain** to `8`.
4. Add a sphere at `(5, 0, 0)` with **Gi Sensor Authoring**. Tick **Gradient** and click **Fix bindings**.
5. Play. **Gi > Field Window** shows the smell. In **Window > Entities > Hierarchy**, the sphere's **Gi Sensor Gradient** points at the cube. If you move the cube to the other side, it points that way instead.

</details>

<details>
<summary><b>Show health or coins on a screen</b></summary>

1. Import the Stats or Inventory demo, then choose **Tl > Samples > Build Stats Demo** or **Build Inventory Demo**.
2. In the main scene choose **GameObject > Tl UI > Screen**. On **Screen**, add **Tl UI Stats View** or **Tl UI Bag View** and drag it into **Data Source** on **Tl UI Panel**.
3. Choose **Layout**. For Stats, bind a label's **Text** to `Health` with `tl-integer`, and a progress bar's **Value** to `HealthFraction`. For Inventory, bind a label's **Text** to `Coin`. Use **To Target** for all of them.
4. Play. In the Stats demo, health drops from 100 to 88 after about a second. In the Inventory demo, you have 10 coins after seven seconds.

This works when there's one hero in the scene. If there are more, your game has to say which one to show.

</details>

<details>
<summary><b>Add characters from a list</b></summary>

1. Import **Hello sv**. In one SubScene, add an empty object with **Sv World Authoring**. Set **Pack** to `Hello.Sv` and **Clock** to **Render Frame**.
2. Add two cubes with **Sv Slot Authoring**, and drag the world object into **World** on both. Set **Template** to `hero` on one and `knight` on the other.
3. Play. In **Window > Entities > Hierarchy**, both cubes now have an `SvSlot`.

If you mistype a name, like `heroo`, the Console tells you and lists the names it knows: hero, knight, goblin and dragon.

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

`./s n` also runs the [optional TL and SV example](eng/Binding.Tests/README.md). To check which hits the guard clip blocks, run `dotnet test eng/Binding.Tests -c Release -m:1`.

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
| `./s check` | Checks the local package paths, dependencies and shared sources offline with Python 3 and Git. |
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
| `py-tl-pure` | Install Py, Py Timeline and Tl on GameObjects without Entities or Entities Graphics. Open, edit and reopen all 32 physics entries. Test two characters walking, jumping and hitting a wall. Check dynamic bodies and moving platforms against a manual Py session at 37, 50, 60 and 120 Hz. Studio revision `2140dccd` runs the original character checks only. |
| `py-tl` | Use the same three packages with Entities and Entities Graphics to check the baking and playback path. |
| `tl-authoring` | Add Studio JSON Export without Entities. Write a hierarchy and a linked Timeline out to JSON. The two tests need the Tl adapter tests introduced in `f9a94afd`. |
| `tl` | Tl UI comes from `tl.unity.ui`, Motion from the root of `tl.motion`, Inventory and Stats from `tl/demos/shared`. Check each Timeline entry, export and replay a Move, reopen a pickup marker and play Motion on GameObjects. |
| `kinds` | Test Timeline operations, snapshots and the recorder with Entities, Entities Graphics and Performance Testing. The check uses `-tlRateScratch` only in a new project without existing Tl settings or playable assets. Tl `54d7ee78` requires 121 cases. Tl `ef648f03` adds five clip source cases. Tl `8c09a5df` also checks track selection during playback and preview. |
| `together` | Install all the packages, open every Timeline menu, and run the adapters and gameplay checks with Entities. |
| `matrix` | Run each supported case in its own project. Earlier checkouts without the character reader omit `py-tl-pure`. To test a newer bridge, use `--pin studio=FULL_COMMIT_ID` with a Tl revision that supports track targets. The recognized older Tl revisions through `535ebcd` predate the Studio adapter and retain their original set of checks. |

### Where each library lives

Run `./s i` from Studio’s root to fetch the pinned versions. Studio includes the export window. Pick a library’s [standalone menu](docs/export-guide.md#find-a-writer) to export without it.

In your own Unity project, follow the [library’s installation steps](#the-libraries) for its dependencies. In Package Manager choose **Install package from disk** and select `package.json` inside the library’s Unity package. To add **Studio > Export JSON...**, install [`Packages/com.iafahim.studio.editor/package.json`](Packages/com.iafahim.studio.editor/package.json) the same way.

Begin in `libs/<repository>/`. The next two paths start there. The final two start inside the named Unity package. For the optional adapter, look in `Editor/Studio/` inside the package.

| Repository | Shared C# or assets | Unity package | Unity runtime or assets | Standalone JSON writer |
|---|---|---|---|---|
| `tl` | `src/Tl.Core` | `unity/com.tl.unity` | `Core` and `Runtime` | `Editor/Timeline` |
| `sv` | `src/Sv.Core` and `src/Sv.Columns` | `packages/com.sv.unity.v4` and `packages/com.sv.columns.entities` | `Runtime` in each | `Editor` in each |
| `grid-influence` | `src/Gi` and `samples/profile` | `unity/com.gi.entities` | `Runtime` and `Authoring` | `Editor/Profile` and `Editor/Samples` |
| `sa` | `src/SA.Animation` and `src/SA.Motion` | `packages/com.sa.unity` | `Runtime` | `Editor` |
| `bond` | `src/Bond.Core` | `packages/com.bond.unity` | `Runtime/Core` | `Editor`, `Editor/Sv` and `Editor/Elements` |
| `inp` | `Packages/com.iafahim.inp/Runtime/Core` also builds via `src/Inp` | `Packages/com.iafahim.inp` | `Runtime/Unity` | `Editor` |
| `py` | `src/Py` | `unity/com.iafahim.py` | `Runtime` | `Editor/Bakers` |
| `humanoid-clips` | `com.humanoid.clips/Models` | `com.humanoid.clips` | Imported FBX assets | `Editor` |
| `needle-cs` | `src/Needle` | `unity/com.needle.inference` (optional) | `Runtime` | `Editor/Agents` |

Optional connections have their own packages or assemblies. Input’s TL package is `Packages/com.iafahim.inp.tl`. SA Layers enables `packages/com.sa.unity.layers/Runtime/Timeline` with `packages/com.sa.unity.tl` version 0.1.3 or later. The two sv packages above put their TL assemblies in `Tl/`. Bond groups integrations under `Runtime/`, including `SvTl/`.

Studio's [Py Timeline](Packages/com.iafahim.py.timeline/README.md) package connects Py and TL. Its [standalone reader](Packages/com.iafahim.py.timeline/ServerTests~/JsonProof.cs) lives beside the Unity code.

The [shared export window](Packages/com.iafahim.studio.editor/Editor/JsonExportWindow.cs) and its adapters compile for the Editor only. [StudioExportTests](Assets/Studio/Editor/Tests/StudioPreviewTests.cs) checks that player code neither includes nor references these tools. Clicking **Export...** writes the files. Your program chooses what to load and when to step each library. Studio adds no per-frame export or shared simulation to player builds. [Try Gi and Py](docs/export-guide.md#two-exports-to-try) with .NET 10.

### Add a library to the Editor tools

**Studio > Demos** uses the installed packages' `samples` entries in `package.json`. Add a scene to a sample and describe it in the package's `studio-demos.json` for its preview and instructions. The [manifest reader](Assets/Studio/Editor/StudioManifest.cs) matches the sample and scene. Another Editor window can use [DemoScenes](Packages/com.iafahim.studio.editor/Editor/DemoScenes.cs) directly.

See [Export JSON and return from a demo](docs/export-guide.md) for the selection and files each writer needs, the standalone menus and examples you can run with .NET 10.

To opt in, put a public, sealed, stateless [`Studio.Authoring.IJsonExport`](Packages/com.iafahim.studio.editor/Editor/IJsonExport.cs) adapter with a public parameterless constructor in `Editor/Studio/`. Give its assembly definition **Editor** as its only platform, disable **Auto Referenced** and reference `Studio.Authoring.Editor` and your library's Editor assembly. Define `STUDIO_AUTHORING` for `com.iafahim.studio.editor` version `0.1.0` or later and require that symbol in **Define Constraints**.

Use a unique lowercase package ID for `Id`, a readable `DisplayName` and a quick read-only `CanExport`. In `Write(directory)`, recheck the input and call the standalone writer to produce at least one UTF-8 `.json` file in the supplied empty folder. Use stable keys for external objects. Report missing bindings with an exception. Keep dialogs, asset changes and saving out of the writer.

### Update an older checkout

Studio now gets the Timeline player and UI from the same checkout as tl. The SA animation packages and Inbetween share one checkout too. After you pull Studio, Git can leave the old folders in `libs/`. Unity reads the new paths from the package list. The old folders can still contain local work.

1. Close Unity. Back up your entire old Studio folder, including hidden `.git` files and folders. Run `git status` in Studio and in each library you edited. If you committed changes while the library was detached, run `git branch before-upgrade HEAD` in that library to give your work a name.
2. From the folder containing your old Studio folder, make a fresh checkout beside it.

   ```sh
   git clone https://github.com/IAFahim/studio.git studio-new && cd studio-new && ./s i && ./s check
   ```

3. Copy your own assets together with their `.meta` files into the new checkout. Review your Studio changes with `git diff HEAD` in the old checkout and bring over the edits you need. Reapply library edits on a new branch in the matching folder below. Compare each change with the new sources before bringing it over.

   | Old folder under `libs/` | New folder under `libs/` |
   |---|---|
   | `tl.unity` | `tl/unity` |
   | `tl.unity.ui` | The two packages live under `tl/unity`. The UI guide and pictures live in `tl/unity/ui`. |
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
| `libs/` | Studio pins one version of each of the ten library repositories. |
| `Assets/Studio/Showcase` | The Studio Showcase and its panel. |
| `Assets/Studio/AnimationLab` | Animation Studio. |
| `Assets/Studio/InputLab` | Input Lab. |
| `Assets/Studio/MotionMatching` | The Motion Matching Demo. |
| `Assets/Studio/Py` | Py Demo, Py Grab, Py Surfaces, Time Lab, Stunt Dummies, Parcel Factory, Pinball, Stampede, Smash Yard, Raft Rapids, Pip's Island and Laggy Race. |
| `Assets/Studio/Editor` | The Studio window, the demo builders and the preview recorder. |
| `Assets/Phone` | The Android app's launcher. |
| `Packages/com.iafahim.studio.editor` | The Editor window and interface for [JSON export](docs/export-guide.md). |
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

You need Unity with a licence, the demos built, and a new folder outside this one for the pictures.

```sh
python3 eng/capture-designer.py --target scenes /tmp/studio-scenes --unity /path/to/Editor/Unity
```

Leave out `--target scenes` to take pictures of the Unity Editor itself. `--target needle` takes pictures of Needle. `--target needle-order` checks that the squad really walks to `10, 8`, and for that you first run `bash tools/fetch.sh` in `libs/needle-cs`.

On Windows, type `py -3` instead of `python3`. On Linux you need `xvfb-run` and `xauth`. The file `manifest.json` in the new folder says what worked. Look at every picture before you use it.

</details>

<details>
<summary><b>Make a guide that works offline</b></summary>

This puts the step-by-step recipes into one HTML file, with the pictures inside, for someone without internet. You need Python 3.10 or later and `md2html` from [MD4C](https://github.com/mity/md4c).

```sh
python3 eng/guide/build-guide.py
```

It writes `Logs/studio-designer-guide.html`. The recipes come from [`docs/designer-guide.md`](docs/designer-guide.md), so if you change a recipe here, change it there too.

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
