# Studio

![Finn the courier lands on the far pier and a green tick pops up. The scene is Puff Post, one of the demos in Studio.](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png)

**Thirteen small game libraries, one Unity project, and a Play button.**

Studio is where the libraries meet. A crowd follows a leader around a field. A pendulum knocks over ten dominoes. Finn up there delivers the mail, but only if he shrinks in time to fit through the slot. Open a demo, press Play, change one number, and see what breaks.

You don't need to write any code to play with it.

**Jump to:** [Start here](#designers-start-here-no-code) · [The libraries](#meet-the-libraries) · [The demos](#play-the-demos) · [Make your own](#make-something-of-your-own) · [No Unity?](#no-unity-no-problem) · [On a phone](#put-it-on-your-phone) · [How fast?](#how-fast-is-it) · [Commands](#the-s-command) · [Stuck?](#stuck) · [Work on Studio](#work-on-studio)

## Designers: start here (no code)

1. Install [git](https://git-scm.com/install/). On Windows, pick Git for Windows. It comes with **Git Bash**, the window you'll type in.
2. Open Git Bash on Windows, or a terminal on Linux, and paste this line.

   ```sh
   git clone https://github.com/IAFahim/studio.git && cd studio && ./s g
   ```

3. Wait for Unity to open, then press **Play**.

That one line downloads every library, finds Unity (or installs it), builds the demos and opens the **Studio Showcase**. The first time takes a while, because Unity has a lot to import. Next time, `./s o` opens it straight away.

Good to know:

- **No Unity yet?** The command shows you one more line to paste, which gets Unity's command line tool. Then run `./s g` again. Studio uses Unity **7000.0.0a22**.
- **Unity asks you to sign in.** Do that in Unity Hub, turn on your licence, and read Unity's terms when it shows them. Those steps are yours, so the command never does them for you.
- **You like Unity Hub better?** Run `./s i` in the `studio` folder. In the Hub choose **Add project from disk** and pick `studio`. Then choose **Studio > Set Up All Demos** in Unity.
- **Everything here is public.** You don't need a GitHub account to download it.

## Meet the libraries

Each library does one job and lives in its own repository. Click a name to read about it, or click its demos to see it move.

| Library | What it does | See it move |
|---|---|---|
| [**tl**](https://github.com/IAFahim/tl) | Timelines that run your game. Drop a clip, and at that moment the player jumps, gets hit or heals. They play backwards too. | [Small programs](https://github.com/IAFahim/tl/blob/main/demos/README.md) · [3 minute film](https://github.com/IAFahim/tl/blob/main/demos/film/release.mp4) |
| [**tl.unity**](https://github.com/IAFahim/tl.unity) | The same timelines, inside Unity's own Timeline window. | [9 demos](#tlunity-timelines-that-do-things) |
| [**tl.unity.ui**](https://github.com/IAFahim/tl.unity.ui) | Screens that move: menus, health bars, bags and hands of cards. | [5 demos](#tlunityui-screens-that-move) |
| [**sv**](https://github.com/IAFahim/sv) | The numbers of your game: health, shields, stats, and the rules between them. | [2 demos](#sv-health-shields-and-hits) |
| [**grid-influence**](https://github.com/IAFahim/grid-influence) (Gi) | An invisible heat map. Things leave heat behind, and crowds and guards feel it. | [4 demos](#grid-influence-heat-maps-that-crowds-can-feel) |
| [**bond**](https://github.com/IAFahim/bond) | Rules in plain sentences, like "When HitButton is pressed, then play_tl Scatter." It also joins the other libraries together. | [5 demos](#bond-rules-you-can-read-out-loud) |
| [**com.sa.unity**](https://github.com/IAFahim/com.sa.unity) (SA) | Character animation, for one hero or a crowd of thousands. | [Animation Studio](#animation-from-one-hero-to-a-crowd) |
| [**sa-motion**](https://github.com/IAFahim/sa-motion) | Makes characters react. They blend between moves, look, reach, plant a foot and take a hit. | [3 demos](#animation-from-one-hero-to-a-crowd) |
| [**sa-inbetween**](https://github.com/IAFahim/sa-inbetween) | Give it two poses, and it makes the movement between them. | [First bridge, step by step](https://github.com/IAFahim/sa-inbetween/blob/main/docs/designer-guide.md) |
| [**humanoid-clips**](https://github.com/IAFahim/humanoid-clips) | 84 ready-made moves and two mannequins to wear them. Made by Quaternius, free to use (CC0). | [What's in the box](https://github.com/IAFahim/humanoid-clips/blob/main/com.humanoid.clips/README.md) |
| [**py**](https://github.com/IAFahim/py) | Physics that gives exactly the same answer every time, so you can rewind it. | [5 little stories](#five-little-physics-stories) · [4 more](#py-physics-you-can-rewind) |
| [**inp**](https://github.com/IAFahim/inp) | Buttons and combos. One controller can drive one fighter or a hundred. | [Input Lab](#inp-one-controller-a-hundred-fighters) |
| [**needle-cs**](https://github.com/IAFahim/needle-cs) | A small AI that runs on your own computer. Type an order, and the squad does it. | [2 demos](#needle-cs-tell-the-squad-what-to-do) |

Want to write code with one of them? Its own README has the install line and the code samples.

## Play the demos

In Unity, choose **Studio > Demos**. Every demo has a card with a looping preview, a line on what it shows and something to try. Press **Play** on a card to run it, or **Open** to look inside first.

Below, a blue name opens that demo's own page, and so does the picture above it.

> **How to change a demo.** Stop Play first. If the object sits in a SubScene, tick the SubScene's checkbox in the Hierarchy to open it, and save it when you're done. Made a mess? **Reset Sample...** on the card puts an imported demo back to new. It replaces the whole folder, so copy anything you want to keep.

### Start with the Studio Showcase

![The Studio Showcase: a panel of live numbers on the left, and a crowd following a leader over coloured tiles on the right](docs/images/showcase-field.png)

It opens by itself after `./s g`. There's nothing to press. Every number on the panel is live, and five libraries are at work at once:

| Watch | Who does it |
|---|---|
| The orange Leader walks a square. | tl |
| The Leader spreads heat over the floor. | Gi |
| 600 followers feel the heat and crowd around it. | bond |
| One unit gets hit until its health runs low, then heals. When health is low and the shield is gone, its Power jumps. | sv, with a bond rule |
| The panel draws all the numbers. | tl.unity.ui |

To hide the coloured tiles, choose **Gi > Toggle Game View Field Draw**. Choose it again to bring them back.

### Five little physics stories

These run without pressing Play. Click **Build and open** on the card, turn on **Preview** in the Timeline window, and drag the playhead. The physics runs forwards and backwards under your mouse. Built with [py](https://github.com/IAFahim/py) and [tl](https://github.com/IAFahim/tl).

<table>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-post-v1.png" width="380" alt="Finn the courier shrinks to fit through a gate over the sea"><br><b>Puff Post</b><br>Finn rides the fan, shrinks to fit through the slot, and delivers the mail.<br><br><b>Break it:</b> Move <b>Fold at 76</b> to frame 92, then scrub to 200. Finn is too big, and the mail never arrives.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-clockwork-cascade-v1.png" width="380" alt="A clockwork pendulum knocking over the first of ten dominoes"><br><b>Clockwork Cascade</b><br>A motor winds up a pendulum, then lets it go at ten dominoes.<br><br><b>Break it:</b> Pick the clip on the <b>Limits</b> track and lower the maximum from 41° to 20°. The swing falls short.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-momentum-relay-v1.png" width="380" alt="A red ball flying towards a stack of purple blocks"><br><b>Momentum Relay</b><br>A ball rolls over a sensor. The sensor launches it and drops a gate out of its way.<br><br><b>Break it:</b> Drag <b>Push toward the sensor</b> later. The ball arrives late, and so does everything after it.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-switchback-v1.png" width="380" alt="Pip jumping towards a moving ferry in front of orange mountains"><br><b>Switchback</b><br>Pip jumps on a ferry, dashes over a gap and ducks under a shutter.<br><br><b>Break it:</b> Move <b>Board at 44</b> to frame 22 and scrub to 85. Pip misses the ferry.</td>
</tr>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-slalom-lab-v1.png" width="380" alt="A red kart weaving between cones on a track"><br><b>Slalom Lab</b><br>A kart weaves through three gates and stops in the box.<br><br><b>Break it:</b> Select <b>Park inside the box</b> and lower <b>Pressure</b> from 0.96 to 0.24. Scrub to 299, and there it goes, out of the box.</td>
</tr>
</table>

Undo puts the story right again. Turn **Preview** off when you're done, and everything goes back to where it stood. Press **Play** to check it in the real game loop.

Pictures for comparing: Puff Post [on time](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png) and [too late](https://github.com/IAFahim/studio/releases/download/media/py-post-miss-v1.png), Clockwork at [41°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-limits-v1.png) and [20°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-short-v1.png), Slalom [parked](https://github.com/IAFahim/studio/releases/download/media/py-slalom-park-v1.png) and [past the box](https://github.com/IAFahim/studio/releases/download/media/py-slalom-overshoot-v1.png), Switchback [on the ferry](https://github.com/IAFahim/studio/releases/download/media/py-switchback-editor-v1.png) and [in the gap](https://github.com/IAFahim/studio/releases/download/media/py-switchback-early-v1.png).

Want to build your own? See [Build a physics scene](#build-a-physics-scene).

### tl.unity: timelines that do things

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/HelloTl/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/hello-v2.png" width="270" alt="A blue cube standing on a grey floor at X 5"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/HelloTl/README.md">Hello Tl</a></b><br>A cube learns to jump. Start here.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/MotionDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/motion-demo-v2.png" width="270" alt="A red ball, a blue cube and a green capsule on a floor"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/MotionDemo/README.md">Motion Demo</a></b><br>Slide, grow, change colour, spin. All on a loop.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ManyAtOnce/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/many-at-once-v2.png" width="270" alt="An orange platform floating above the floor"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ManyAtOnce/README.md">Many At Once</a></b><br>One platform shakes, bobs and rides up, all at the same time.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/EventsDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/events-demo-v2.png" width="270" alt="A red capsule hits a yellow dummy and a spark appears"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/EventsDemo/README.md">Events Demo</a></b><br>One hit sets off a flash, a spark and the damage together.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ForceDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/force-four-v2.png" width="270" alt="A blue cube at the four metre mark on a ruled floor"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ForceDemo/README.md">Force Demo</a></b><br>Push a cube. Double the strength and it goes twice as far.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ForceDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/control-demo-v2.png" width="270" alt="A blue cube halfway across the floor"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/ForceDemo/README.md">Control Demo</a></b><br>The cube crosses a line, and the push turns into a dash.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/StatsDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/stats-demo-v2.png" width="270" alt="A blue capsule beside a readout that says Health 61 of 100"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/StatsDemo/README.md">Stats Demo</a></b><br>A hero takes hits, gets poisoned and recovers.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/InventoryDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/inventory-demo-v2.png" width="270" alt="A brown cube beside a list of wood, stone, planks and potions"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/InventoryDemo/README.md">Inventory Demo</a></b><br>Pick up loot, spend it, craft something.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/CrowdDemo/README.md"><img src="https://github.com/IAFahim/tl.unity/releases/download/media/crowd-demo-v2.png" width="270" alt="Thousands of dancers forming blue and yellow waves"></a><br><b><a href="https://github.com/IAFahim/tl.unity/blob/main/com.tl.unity/Samples~/CrowdDemo/README.md">Crowd Demo</a></b><br>10,000 dancers do the wave. Press <b>100k</b> for more.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> five things to try, two minutes each</summary>

**Make the sphere breathe deeper** (Motion Demo)
1. Open the **Motion Demo Objects** SubScene, select **Sphere** and open **Window > Sequencing > Timeline**.
2. Click the clip on the **Scale** track. Change **To** from `(1.5, 1.5, 1.5)` to `(2, 2, 2)`.
3. Play. The sphere swells more, at the same moment as before. With `(1, 1, 1)` it stops growing and only changes colour.

**Move the jumps** (Hello Tl)
1. In the **Hello Objects** SubScene, select **Player** and open its timeline.
2. Click **Jump and stay** and change **Distance** from `5` to `3`.
3. Play. The cube now lands at 3, then 11, then 3 again. Before, it was 5, 13 and 5.
4. Untick **Play On Awake** on the **Playable Director**, and it doesn't jump at all.

**Hit harder** (Events Demo)
1. In **Events Demo Objects**, select **Knight** and open the **Combo** timeline.
2. Each **Strike** clip takes 6 health. Change one **Amount** to `20`.
3. Play, and watch for the big drop. With all sixes, 15 hits in ten seconds leave the dummy at 10 health.

**Spin twice** (Crowd Demo)
1. Open `Scenes/Dancer.prefab` in the sample folder and select **Spin** on its **Dance** timeline.
2. Change **Turns** from `1` to `2`.
3. Play. Every dancer turns twice in the same half second.

**Take one step more** (any timeline that moves something)
1. Choose **+ > Motion > Step**, then **Add Tl Clip** on the new track.
2. Set **By** to `(0, 0, -2)` and the length to one second.
3. Play. **Move** says where to be. **Step** adds a bit on top of that.

The Motion pack gives you **Move**, **Step**, **Scale**, **Spin** and **Tint**. If you need a clip that does something new, a programmer writes it once and you can use it everywhere.

</details>

### tl.unity.ui: screens that move

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/basics-v2.png" width="270" alt="A small screen with captions, a Go button and a progress bar"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes">Basics</a></b><br>Text appears and a bar fills, all from one timeline.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/hud-v2.png" width="270" alt="A panel showing health, coins, time and three buttons"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes">Hud</a></b><br>Health drains. Press <b>Heal</b> before the banner starts to pulse.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/menu-v2.png" width="270" alt="A settings screen with a volume slider and a Back button"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui#try-it-in-five-minutes">Menu</a></b><br>Settings slides in over the main menu, and Back takes you out.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui#6-cards-inventory-drag-and-drop"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/cards-v2.png" width="270" alt="A green card table with four cards in hand"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui#6-cards-inventory-drag-and-drop">Cards</a></b><br>Drag a card to the table. Too expensive? The energy box shakes.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/tl.unity.ui#6-cards-inventory-drag-and-drop"><img src="https://github.com/IAFahim/tl.unity.ui/releases/download/media/inventory-v2.png" width="270" alt="A bag, equipment slots and a shop list"></a><br><b><a href="https://github.com/IAFahim/tl.unity.ui#6-cards-inventory-drag-and-drop">Inventory</a></b><br>A bag, a sword slot and a shop that all share one inventory.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> stop the bar halfway</summary>

1. Open **Basics**. In the **Basics Objects** SubScene, select **UI Sequence**.
2. In the Timeline window, click **Progress fills**. Leave **Property** on **Value** and **Hold** ticked.
3. Change **To** from `1` to `0.5` and play. The bar fills to half and stays there.

Blank screen? Select **UI** in the main scene and check that its **Panel Renderer** has Panel Settings and `Basics.uxml`. Only the bar missing? Check that `progress` is in the layout and in **Target Names** on **Tl UI Timelines**. **Window > Tl UI > Monitor** shows what's connected while the game runs.

</details>

### sv: health, shields and hits

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.unity.v4/Samples~/Hello/README.md"><img src="https://github.com/IAFahim/sv/releases/download/media/hello-sv-v2.png" width="380" alt="Hero at 25 of 100 health beside a knight at 85 of 100"></a><br><b><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.unity.v4/Samples~/Hello/README.md">Hello sv</a></b><br>A hero and a knight take the same two hits. Only one brought a shield.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.columns.entities/Samples~/Arena/README.md"><img src="https://github.com/IAFahim/sv/releases/download/media/arena-v2.png" width="380" alt="A fire caster facing a training dummy with half its health left"></a><br><b><a href="https://github.com/IAFahim/sv/blob/main/packages/com.sv.columns.entities/Samples~/Arena/README.md">Arena</a></b><br>A fire caster against a very patient training dummy.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> a bigger shield, a slower fight</summary>

**Give the knight a bigger shield** (Hello sv)
1. Open **Window > sv > Pack Authoring**. Set **Pack folder** to the sample's `Pack` folder and click **Load**.
2. In `templates.sv.json`, change the knight's `"Shield":15` to `"Shield":30`. Click **Validate**, then **Save**.
3. Set the namespace to `Hello.Sv`, set the output to the sample's `Generated` folder, and click **Regenerate**. Let Unity compile.
4. Play. The knight now keeps all 100 health. With no shield at all it drops to 70. The hero ends the hits at 25 either way, and the heal brings it back to 75.

**Slow the fight down** (Arena)
1. Open **Arena Fighters** in the Hierarchy and select **Fire Caster**.
2. Double **Hit Interval** and save the SubScene.
3. Play. The dummy lasts longer, and still falls on hit twenty.

</details>

### grid-influence: heat maps that crowds can feel

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#1-see-it-run"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/crowd-v2.png" width="380" alt="Small arrows streaming along the edge of an orange area"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#1-see-it-run">Crowd</a></b><br>Every walker makes noise, and everyone else walks around it.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/stealth-v2.png" width="380" alt="A player dot with rings around the guards that can hear it"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Stealth</a></b><br>Walk with WASD. Hold Shift to run, and the guards hear you.</td>
</tr>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/territory-v2.png" width="380" alt="Red and blue banners on either side of a border"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Territory</a></b><br>Two teams fight over one border. Switch off a source and watch it move.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples"><img src="https://github.com/IAFahim/grid-influence/releases/download/media/read-v2.png" width="380" alt="Hundreds of small lights drifting across an orange square"></a><br><b><a href="https://github.com/IAFahim/grid-influence/blob/main/unity/com.gi.entities/README.md#samples">Read</a></b><br>Little lights change colour with the heat under them.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> look at the heat, and fool a guard</summary>

**See what the crowd sees** (Crowd)
1. Play, then open **Gi > Field Window** and pick a layer.
2. Move the mouse over a square to read its heat and which way it slopes. The crowd turns where the slope turns.

**Make a guard hard of hearing** (Stealth)
1. Open **StealthSubScene** and pick a guard. Set **Sweep Rate** from `40` to `0`, and it stares in one direction.
2. Lower its **Hearing** from `26` and save the SubScene.
3. Play, and see how close you can run before it turns round. If a guard sees you, they all turn, whatever they heard.

</details>

### bond: rules you can read out loud

<table>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondSvPlayground/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/bondsvplayground-v2.png" width="270" alt="Eight coloured units in a ring beside a panel of commands"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondSvPlayground/Designer%20Guide.md">Sv playground</a></b><br>Hit a beast, heal a beast, give it a rule of its own.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/bond-timeline-unit-v2.png" width="270" alt="A unit with a white ring under it, stepping away from the others"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondTimelineUnit/Designer%20Guide.md">Timeline Unit</a></b><br>A hurt beast runs away when you press a button.</td>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondInfluencePlayground/Designer%20Guide.md"><img src="https://github.com/IAFahim/studio/releases/download/media/influence-playground-v2.png" width="270" alt="Followers streaming after a leader across coloured tiles"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondInfluencePlayground/Designer%20Guide.md">Influence playground</a></b><br>A leader pulls a crowd behind it. You decide how hard.</td>
</tr>
<tr>
<td valign="top" width="33%"><a href="https://github.com/IAFahim/bond/blob/main/packages/com.bond.unity/README.md#try-it"><img src="https://github.com/IAFahim/studio/releases/download/media/bondplayground-v2.png" width="270" alt="A blue unit in the middle of rows of small red units"></a><br><b><a href="https://github.com/IAFahim/bond/blob/main/packages/com.bond.unity/README.md#try-it">Bond playground</a></b><br>Give one unit a command and watch the squad react.</td>
<td valign="top" width="33%"><b><a href="https://github.com/IAFahim/bond/blob/main/docs/ELEMENTS.md">Elements playground</a></b><br>Fire, frost, water and lightning. The torch lights the grass, the wind carries the fire, and the wet crate survives. No picture yet.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> write three rules of your own</summary>

![The Sv playground: units on the left, the rule box on the right](docs/images/bond-rules.png)

**A power button** (**Bond > Build Sv Lego Playground**)
1. Play and pick **beast** in the Units list. Click **Run** if it's paused.
2. Put this in the **Rules** box, click **Check**, then **Arm rule**.

   ```text
   WHEN input HitButton THEN boost_power 35 for 180 frames
   ```

3. Press **Press JumpButton**. Nothing happens. Press **Press HitButton**, and Power goes up by 35 for 180 frames.
4. **Revoke** takes a rule away. **Reset** starts over. To keep a rule for next time, put it in **Starter Rule** with **Bond > Edit Lego Cast Settings**.

**A temper.** Reset, then arm `WHEN value Health drops THEN boost_power 20 for 60 frames` and hit the beast. A hit that only touches the shield doesn't count.

**A retreat** (**Bond > Build Timeline Unit Playground**)
1. Pick **beast** and arm this rule.

   ```text
   When HitButton is pressed, if Health is below 50% of MaxHealth, then play_tl Retreat.
   ```

2. Press **HitButton** while it's healthy. It stands its ground. Hit it below half and press again. It runs six metres.
3. Pick **Return** and press **play_tl** to bring it home.
4. To shorten the run, stop Play, open `Assets/BondTimelineUnit/Retreat.playable` and lower the **Move** clip's **To** Z from `6` to `3`.

**Play with fire** (**Bond > Elements > Build Elements Playground**). Every number is in the assets next to the scene, in `Assets/BondElements`. Set **ElementsTuning > Heat Stamp > Radius** to `0`: the torch still burns, but it can't light the field. Put it back to `2` afterwards.

**Bond > Bond Studio** checks a rule for you without pressing Play.

</details>

### Animation, from one hero to a crowd

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/com.sa.unity/blob/main/Samples~/Showcase/README.md"><img src="https://github.com/IAFahim/com.sa.unity/releases/download/media/showcase-v2.png" width="380" alt="A purple mannequin in front of a grid of a hundred more"></a><br><b><a href="https://github.com/IAFahim/com.sa.unity/blob/main/Samples~/Showcase/README.md">Animation Studio</a></b><br>One mannequin you can pose, and a crowd behind it. The card is called <b>Showcase and Crowd</b>.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sa-motion/blob/main/packages/com.sa.unity.tl/Samples~/ClipSwitcher/README.md"><img src="https://github.com/IAFahim/sa-motion/releases/download/media/clip-switcher-v2.png" width="380" alt="A mannequin standing beside a long list of moves"></a><br><b><a href="https://github.com/IAFahim/sa-motion/blob/main/packages/com.sa.unity.tl/Samples~/ClipSwitcher/README.md">Clip Switcher</a></b><br>Pick a move from the list. Choose how softly it blends into the next.</td>
</tr>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/sa-motion/blob/main/packages/com.sa.unity.reactions/README.md#demo"><img src="https://github.com/IAFahim/sa-motion/releases/download/media/reactionsdemoual-v2.png" width="380" alt="One mannequin stands while another crumples after a hit"></a><br><b><a href="https://github.com/IAFahim/sa-motion/blob/main/packages/com.sa.unity.reactions/README.md#demo">Reactions Demo</a></b><br>Shove a mannequin. Press 4 to knock it flat.</td>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/motion-matching-demo-v2.png" width="380" alt="A mannequin in the middle of a run"><br><b>Motion Matching Demo</b><br>From standing still to a full run. The computer picks each pose to match the speed.</td>
</tr>
</table>

<details>
<summary><b>Look around Animation Studio</b></summary>

Press **Play** on **Showcase and Crowd**. **Tour** walks you through all four pages in about 16 seconds. Touch any control to take over. **Pause**, **Slow** and **Reset** work on the page you're on.

| Page | Try this | Watch for |
|---|---|---|
| **Crowd** | Choose **1k**, then **Fit all**, then **Auto**. | Auto tries your processor and your graphics card, and keeps the faster one. |
| **Motion** | Drag between Walk and Jog, switch on **Talk**, then press **Punch**. | The arms do one thing while the legs keep walking. |
| **IK** | Drag anywhere to move the target. Choose **Inspect**, then **Move step**. | The hand and eyes follow you, and the foot stays on the moving step. |
| **Shape** | Choose **.saclip** for a dance. Pause, then change **Left leg** and **Both legs**. | Long legs, short legs, same dance. **Restore neutral** undoes it. |

**Open sample** on the card opens the simpler original scene. There, select **Crowd** and change **Count** from `100` to `25` and **Spacing** from `1.5` to `2`. Clear **Gesture** on `Showcase Character.prefab` to stop the hero's hand waving between seconds 8 and 14.

**Use your own dance**
1. Choose **Studio > Build Animation Studio**. This also makes the stock dance, `Assets/Samples/Studio Animation/Dance.saclip`.
2. Drag in a humanoid `.saclip`, or select a character and one of its clips and choose **Assets > SA > Convert to .saclip**.
3. Put your clip in **Baked Clip** on `Stage.asset`. Press **Play**, then **Shape**, then **.saclip**. If the file doesn't fit the character, the old dance just keeps playing.

`Stage.asset` also holds the crowd's spacing, sizes, detail and camera. `Studio Target Settings.asset` holds the target and the step.

</details>

<details>
<summary><b>Change something:</b> blends, gaits, targets and a character of your own</summary>

**Soften a blend** (Clip Switcher)
1. Play. Click `Idle_Loop`, then `Sprint_Loop`. Set **Blend seconds** to zero and do it again. Ouch.
2. To keep a blend, stop Play, open `Clip Switcher.playable` and change **Blend Seconds** on a clip.
3. To swap a move, drag another clip from **Packages > Humanoid Clips > Models** into **Clip**. **Tools > SA > Reset Clip Switcher Assets…** puts it all back.

**Make it wait** (Motion Matching Demo, **Studio > Build Motion Matching Demo**)
1. Select `Assets/Motion Matching Demo/Walk Program.asset` and open **Steps**.
2. Change the second step's **Speed** from `1.4` to `0`. Play. It now stands still for about five seconds before it jogs.
3. While it runs, try **Lock**, **Warp left**, **Centre** and **Warp right**. **Auto** hands control back to the Walk Program.
4. Older copy of this demo? **Studio > Enable Motion Matching Foot Lock** adds foot locking, and **Studio > Restore Motion Matching Demo Weights...** brings the tuning up to date.

**Fix its gaze** (Reactions Demo)
1. Open the **Subscene** and select **UAL Inertial Head Target**.
2. Change **Range** from `(0.6, 0.1, 0)` to `(0, 0, 0)`. Play. The head keeps still while the hand still follows its target.

**Bring your own character**
1. Select a humanoid model, for example `UAL1_Standard.fbx` under **Packages > Humanoid Clips > Models**. Choose **Tools > SA > Set Up Character**. It makes a prefab in `Assets/SA/Characters`.
2. On the prefab's **Rig Authoring**, set **Start animation** to `Walk_Loop`. No clips listed? Add the model under **Animation packs**.
3. Drag the prefab into a SubScene, save, put the camera in front of it and press **Play**.
4. **Advanced (optional) > Time Scale** at `0.5` walks at half speed. At `0` it freezes.

</details>

### py: physics you can rewind

<table>
<tr>
<td valign="top" width="50%"><img src="https://github.com/IAFahim/studio/releases/download/media/py-demo-v2.png" width="380" alt="Balls rolling down a ramp next to a pyramid and a tower of boxes"><br><b>Py Demo</b><br>A tower, a pyramid, some balls. Click one to shove it, then press <b>R</b> to rewind and see it all happen again, exactly.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/py/blob/main/unity/com.iafahim.py/Samples~/Playground/README.md"><img src="https://github.com/IAFahim/py/releases/download/media/playground-v2.png" width="380" alt="A runner and a yellow car near a ramp and loose balls"></a><br><b><a href="https://github.com/IAFahim/py/blob/main/unity/com.iafahim.py/Samples~/Playground/README.md">Playground</a></b><br>Run with WASD, jump with Space, drive the car with the arrow keys.</td>
</tr>
<tr>
<td valign="top" width="50%"><b>Py Grab</b><br>Pick up crates with a springy hand. The light ones lift. The 150 kg one says no. No picture yet.</td>
<td valign="top" width="50%"><b>Py Surfaces</b><br>Crates and cars race over ice, mud and grass. Guess which one stops last. No picture yet.</td>
</tr>
</table>

<details>
<summary><b>Change something:</b> weightless capsules, strong hands and slippery ice</summary>

**Hang a capsule in the air** (Py Demo, **Studio > Build Py Demo**)
1. Select **Py Demo > Capsules > Capsule 0** and set **Mass** from `1.5` to `0`.
2. Play. Its friends fall, and it stays right where it is. No mass means it never moves.
3. To add something, duplicate any object under **Py Demo**, move it, scale it, and play with **Friction** and **Restitution** (that's bounce).
4. **Studio > Rebuild Py Demo...** makes a fresh scene and throws away your changes.

**Lift the heavy crate** (Py Grab, **Studio > Build Py Grab Demo**)
1. Hold the left mouse button on a crate and drag. The heavy one slides but won't lift.
2. Stop Play and press **Grab settings** on the card. Set **Max Force** and **Stiffness** to `2000`.
3. Play again. Now it lifts. **E** puts the crates back.

**Take the grip away** (Py Surfaces, **Studio > Build Py Surfaces Demo**)
1. Play. Wood slides furthest on ice. Rubber doesn't, because rubber on ice has a rule of its own.
2. Stop Play, press **Surface settings** and delete the Ice and Rubber entry under **Pairs**.
3. Play, or press **Space** to launch again. Now the rubber crate slides too.
4. Change **Friction** or **Tyre Grip**, or add a fourth surface. The lanes rebuild themselves.

**Jump lower** (Playground)
1. In **Package Manager > py > Samples**, import **Playground**, then choose **py Playground > Build Scene**.
2. Open `Settings/Player.asset` and halve **Jump Speed**. `Settings/Car.asset` has the steering and suspension, and `Settings/World.asset` has gravity.

py also has a [tour you run in a terminal](https://github.com/IAFahim/py/blob/main/docs/TOUR.md) and a [lab and arcade you build for your browser](https://github.com/IAFahim/py/blob/main/docs/SHOWCASE.md), with 21 experiments and 16 small games.

</details>

### inp: one controller, a hundred fighters

![Input Lab: two fighters, a squad of 100, and the history of the last buttons pressed](https://github.com/IAFahim/studio/releases/download/media/input-lab-v1.png)

Choose **Studio > Build Input Lab** and press **Play**. Press **J**, then **K**. That's a Rising strike. Now press **C** twice to take over a squad of 100, and **P** to give them all the same combo.

| Move | Keyboard | Gamepad | Watch for |
|---|---|---|---|
| Rising strike | J, then K | West, then north | Both presses turn grey, because the combo used them up. |
| Flurry | J three times | West three times | Three quick taps, one Flurry. |
| Counter | Hold left Shift, tap K | Hold left shoulder, tap north | The guard has to come first. |
| Switch fighter | C | Right shoulder | Next fighter, then the squad. Buttons you already pressed stay behind. |
| Show combo | P | D-pad up | Everyone you control flashes. |
| Clear | X | D-pad down | J, clear, K. No combo, just a Heavy. |
| Block | B | D-pad left | A countdown. Attacks do nothing until it ends. |

<details>
<summary><b>Change something:</b> make the combo harder, shrink the squad</summary>

- **Harder combo:** press **Moves** on the card, open **Checks > Rising strike > Sequence** and change **Maximum gap in ticks** on the second step from `30` to `4`. Press **P**. Its two presses are 14 ticks apart, so all you get is a Heavy.
- **Smaller squad:** press **Lab settings** and change **Squad Size** from `100` to `12`.
- **Other buttons:** press **Controls**.
- **Your own scene:** choose **GameObject > inp > Input session**. It makes a player, a session and starter files under `Assets/Input Starter`. To allow a move only during part of a timeline, put an **Input/Window** clip there and give it the same Window ID as the rule. More in [inp's Unity guide](https://github.com/IAFahim/inp/blob/main/docs/unity.md) and [timeline guide](https://github.com/IAFahim/inp/blob/main/docs/timeline.md).

</details>

### needle-cs: tell the squad what to do

Needle has a Unity project of its own. In Unity Hub, add `libs/needle-cs/unity/NeedleDemo`.

<table>
<tr>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/needle-cs/tree/master/unity/com.needle.inference/Samples~/Playground"><img src="docs/images/needle-move.png" width="380" alt="The Needle arena from above. The squad stands together after walking to the place it was told to go."></a><br><b><a href="https://github.com/IAFahim/needle-cs/tree/master/unity/com.needle.inference/Samples~/Playground">Playground</a></b><br>Type <code>move to 10, 8</code> and press <b>Send</b>. The squad walks there.</td>
<td valign="top" width="50%"><a href="https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/Speak/README.md"><img src="https://github.com/IAFahim/needle-cs/releases/download/media/speak-v2.png" width="380" alt="A text box that says Hello, traveller, eight voices to choose from, and a Speak button"></a><br><b><a href="https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/Speak/README.md">Speak</a></b><br>Type a line, choose a voice and press <b>Speak</b>. It all happens on your computer.</td>
</tr>
</table>

Want it in your own scene? [Designer Agent](https://github.com/IAFahim/needle-cs/blob/master/unity/com.needle.inference/Samples~/DesignerAgent/README.md) connects the AI to buttons and doors, in the Inspector.

<details>
<summary><b>Set it up, then change something</b></summary>

1. In `libs/needle-cs`, run `bash tools/fetch.sh` to download the model and the voices.
2. In NeedleDemo, choose **Tools > Needle > Set Up Demo Files** and pick `libs/needle-cs/ref`.
3. Choose **Tools > Needle > Open Playground Scene**. Select **NeedleDemoRig** and turn off **Auto Demo**, so that your order is the first one.
4. Play, and send `move to 10, 8`. The panel shows what the AI understood.
5. Stop Play, set **Move Speed** from `7.5` to `0` and send it again. The order is understood, and nobody moves. Put it back when you're done laughing.

For voices, import **Needle Inference > Samples > Speak** in Package Manager and choose **Tools > Needle > Open Speak Scene**.

If the text box stays greyed out, look for a message about a missing model, and check that **Model File** names the file you downloaded.

</details>

## Make something of your own

Copy a demo and bend it, or start with one of these.

### Build a physics scene

![The Physics Blocks window next to the Momentum Relay scene in Unity](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-v1.png)

1. In a SubScene, select a box, ball or capsule, or a **Py Body**, **Character** or **Vehicle** you've set up. Choose **Studio > py > Create Physics Timeline** and save the new timeline.
2. Open **Studio > py > Physics Blocks**. Pick the object, move the playhead, choose a block and click **Add**.
3. Turn on **Preview** and drag the playhead. Tune the clip in the Inspector until it feels right.

Keep everything that takes part under one **Py Timeline Scene** object, and leave that object still. Time is counted in frames, 60 to a second, starting at 0.

| You have | You can add |
|---|---|
| Something that falls and rolls | Impulse, spin, velocity change, force, torque, gravity, damping |
| Something you move yourself | Move and rotate, with curves, and hold the last pose |
| Anything that collides | Collider, shape, surface, layers, collision response |
| A joint | Switch on or off, motor, servo, limits, reset |
| A car | Acceleration, steering, brake, handbrake |
| A character | Movement and jump |
| A platformer hero | Look, hold jump, interact, crouch, dash, roll, fly |

<details>
<summary><b>Change shape halfway, like Finn</b></summary>

1. On a **Shape** clip choose **New preset…**. Copy the original, set the new size and save it. The first slot is always the original.
2. Put the clip where the change should happen and scrub over both ends.
3. To swap the picture too, open **Timeline Presets > Shape artwork** and give each slot its own child object. Each part needs one mesh and one material. An empty slot uses the original.

**Edit asset** changes every object that uses that shape. **Collider** changes shape, surface and layers in one go. **Shape**, **Surface** and **Layers** change one each.

</details>

<details>
<summary><b>Make a wind zone</b></summary>

1. Give a ball a timeline of its own. Then make a second timeline called **Wind** and add it to the ball's **Also Plays** list.
2. In Wind, put an Impulse at frame 0, and a Force clip as long as the ball might stay in the wind.
3. Make a separate object with a static box **Sensor** and add **py > Contact Timeline**. Set **Only Other** to the ball.
4. Add two rules.

| When | Do | Settings |
|---|---|---|
| Enter | Start | Receiver is Other, Timeline is Wind. |
| Exit | Stop | The same Receiver and Timeline. Instance Key stays 0. |

The wind starts and stops one frame after the ball crosses the edge. Need to tell your own code about it? Add a **Signal** rule with a Signal Id above 0. If several things share one gate, count them in and out yourself before you close it. Each receiver has room for 256 timelines playing at once.

</details>

<details>
<summary><b>Preview feels slow?</b></summary>

Select **Py Timeline Scene**.

- **History MiB** (start with 8) is how much of the past Unity remembers. Raise it if you scrub backwards a lot. Past that point it plays the physics again to get there.
- **Seek Milliseconds** (start with 5) is how long each Editor update may spend catching up.
- **Show Shapes**, **Show Trajectory** and **Show Readout** cost time to draw. Switch off what you don't need.
- Something was missing and you've fixed it? Press **Retry preview**.

</details>

### Scatter a crowd with a button

This one uses almost everything. A button fires a bond rule, the rule plays a timeline, the timeline changes the heat map, and the crowd runs.

1. Choose **Bond > Build Influence Playground with Bond** and press **Play**. Pick **leader** in the Units list. Click **Run** if it's paused.
2. Put this in the Rules box, click **Check**, then **Arm rule**.

   ```text
   When HitButton is pressed, then play_tl Scatter.
   ```

3. Press **Press HitButton**. For three seconds the Leader pushes instead of pulls, and 600 followers want to be somewhere else.

<details>
<summary><b>Change it</b></summary>

- Open `Assets/BondInfluencePlayground/Bond/Scatter.playable`. On the **Pull the crowd** track, change **Gain** from `-32` to `0`. The rule still fires, and nobody cares.
- Try `play_tl "Pull Hard"` in the rule. Names with a space need the quote marks. **Tl Also Plays** on the Leader lists the timelines a rule can use.
- To watch the heat, open **Gi > Field Window**. **Pull** is the Leader's. **Steer** is what the crowd follows.
- **Rewind** and **Back** cover the rules and timelines. To put the crowd back too, stop and press **Play** again.

</details>

### Four smaller builds

<details>
<summary><b>Push a cube of your own</b></summary>

1. Put a cube at the origin in a SubScene. Make a timeline with **Create > Tl > Timeline** and set **When it ends** to **Stop**.
2. Put the timeline on the cube's **Playable Director** and tick **Play On Awake**.
3. In the Timeline window choose **+ > Force > Force**, then **Add Tl Clip**. Start 0 s, duration 2 s, direction `(1, 0, 0)`, strength `2`, and a flat falloff at `1`.
4. Play. The cube slides about four metres and stops.

The push ignores walls. If it has to bump into things, use a physics scene instead.

</details>

<details>
<summary><b>Leave a scent and follow it</b></summary>

1. In a new scene, make two assets: **Create > Gi > Profile** and **Create > Gi > Stamp**.
2. On the profile, add a grid with Power `7`, Origin `(-64, -64)` and Size `128`. Click **Add Persistent** and call the layer `Smell`. On the stamp, choose **Cone**, Radius `10`, Value `100`, and add it to the profile's **Stamps**.
3. In a SubScene, add an empty object with **Gi Profile Authoring**, and a cube at the origin with **Gi Emitter Authoring**. Pick the profile, `Smell` and your stamp. Set **Gain** to `8`.
4. Add a sphere at `(5, 0, 0)` with **Gi Sensor Authoring**. Tick **Gradient** and click **Fix bindings**.
5. Play. **Gi > Field Window** shows the smell. In **Window > Entities > Hierarchy**, the sphere's **Gi Sensor Gradient** points at the cube. Move the cube to the other side, and it points the other way.

</details>

<details>
<summary><b>Put live health or coins on a screen</b></summary>

1. Import the Stats or Inventory demo, then choose **Tl > Samples > Build Stats Demo** or **Build Inventory Demo**.
2. In the main scene choose **GameObject > Tl UI > Screen**. On **Screen**, add **Tl UI Stats View** or **Tl UI Bag View** and drag it into **Data Source** on **Tl UI Panel**.
3. Choose **Layout**. For Stats, bind a label's **Text** to `Health` with `tl-integer`, and a progress bar's **Value** to `HealthFraction`. For the bag, bind a label's **Text** to `Coin`. Use **To Target** for all of them.
4. Play. In the Stats demo, health goes from 100 to 88 after about a second. In the Inventory demo, coins reach 10 at seven seconds.

Works with one hero in the scene. With several, your game has to say which one the screen shows.

</details>

<details>
<summary><b>Spawn units from a list</b></summary>

1. Import **Hello sv**. In one SubScene, add an empty object with **Sv World Authoring**. Set **Pack** to `Hello.Sv` and **Clock** to **Render Frame**.
2. Add two cubes with **Sv Slot Authoring**, and drag the world object into **World** on both. Set **Template** to `hero` on one and `knight` on the other.
3. Play. In **Window > Entities > Hierarchy**, both cubes have an `SvSlot`.
4. Type `heroo` by mistake, and the Console tells you, and lists the names that exist: hero, knight, goblin, dragon.

</details>

## No Unity? No problem

Most of this is plain C#. It runs with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and no Unity at all.

| Library | Without Unity you get | Only in Unity |
|---|---|---|
| tl | everything | nothing |
| tl.unity | the code generator | the Timeline window, baking, fast playback |
| tl.unity.ui | what each clip does and how clips mix | drawing the screen |
| sv | the engine, rules, rewind and the web designer | the Unity connection |
| grid-influence | grids, layers, stamps, sensing and files | components and drawing |
| sa-motion | blending, balance and hit reactions | IK, ragdolls, Timeline clips, motion matching |
| sa-inbetween | the generator and its command line tool | the Editor window and playback |
| com.sa.unity, humanoid-clips | nothing | all of it |
| bond | rules, checks and the links to the other libraries | the playgrounds |
| inp | combos, recording, prediction and replay | key bindings and the Input Lab |
| py | all the physics, characters and cars | the Unity components |
| needle-cs | the AI, speech and voices | its demo scenes |

`./s n` tests all of them, except the two that are Unity only and sa-inbetween. It takes about 35 minutes, and longer the first time. It needs .NET SDK 10.0.404 or a later 10.0.4xx, and Python 3.

To run just one, follow that library's own README.

### Run a physics scene on a server

Your game server can run the same physics timeline as Unity and get the same answer. This part is Studio's own code, in [`Packages/com.iafahim.py.timeline`](Packages/com.iafahim.py.timeline).

In Unity, open the menu on the **Py Timeline Scene** component and choose **Export Physics Timeline…**. You get two files that belong together: `Level.tlib` with the clips and `Level.pyrig` with the scene. Reference `Packages/com.iafahim.py.timeline/Server~/Py.Timeline.csproj` from a .NET 10 console app, and this runs it for five seconds:

```csharp
using Py.Timeline;

using var scene = new PhysicsRig(File.ReadAllBytes("Level.tlib"), File.ReadAllBytes("Level.pyrig"));
for (int i = 0; i < 300; i++)
{
    scene.Step();
    Console.WriteLine($"{scene.Tick},{scene.Digest():X16}");
}
```

`Digest()` squeezes the whole physics world into one number. If two machines print the same number, they agree on everything that moved.

<details>
<summary><b>What you can read, and what won't export</b></summary>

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

`Step()` moves time on by `1 / TickRate` seconds. Dispose the scene when you're done, because it owns native memory.

The export stops and tells you if it finds something it can't take along: missing presets or bindings, clip parameters tied to other data, timeline markers, platformer zones, rope anchors or tracks that aren't physics. A server can't stream SubScenes, swap objects during play or run Unity scripts. Export again after every edit, because files from two different exports refuse to load together.

</details>

<details>
<summary><b>Multiplayer: guess now, correct later</b></summary>

Every player runs the scene ahead of the server. When a late button press arrives, the server fixes that moment and replays from there, and so does everyone else.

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

It prints `Applied`, and both cars have now steered at tick 9.

- **Every tick:** call `Advance(inputs)` once, with at most one input per object, sorted by object number. Leave out what isn't pressed.
- **Late input:** the server calls `Revise(tick, inputs)` with everything for that tick, then sends every tick that changed.
- **Same on both sides:** the build, the two files, the match number (42 here) and the number of inputs allowed.
- **How far back:** 32 ticks and 16 inputs per tick, unless you ask for more.

| `Apply` says | So you |
|---|---|
| `Applied` | carry on |
| `Queued` | send the earlier ticks again, then it catches up |
| `Future` | try again when the player gets to that tick |
| `Duplicate`, `Stale` | ignore it |
| `Conflict`, `WrongSession`, `WrongRig`, `Invalid` | reject it, and check who sent it |
| `Diverged` | stop trusting this copy, look at `DivergentTick`, and replay from a tick you both agree on |

You still bring the network, the logins and the rule about who may move what. The checksum catches damaged packets, not cheaters. Keep a log of the inputs for players who join late.

</details>

<details>
<summary><b>Check that Unity and .NET agree</b></summary>

Run these in `Packages/com.iafahim.py.timeline`. The first needs no files from Unity.

```sh
dotnet run -c Release --project ServerTests~
dotnet run -c Release --project ServerTests~ -- --rig ../../Library/Level.pyrig --ticks 300 --trace ../../Library/server.csv
```

Add `--expect some.csv` to compare with a recording from Unity. It's a list of `tick,digest` lines, and the check stops at the first one that differs. `--rollback` also tries late, lost and shuffled packets. `--benchmark` measures speed.

Unity writes the recordings to `Library/Py Timeline`. Run the **PyPreviewTests**, **PyShapePreviewTests** and **PyTimelineExportTests** suites in the Test Runner, close the Editor, then run each story's own proof. On a shared PC, take the Unity lock first.

```bash
for demo in Relay Joint Drive Runner Post
do
    "$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$(realpath ../..)" -executeMethod "Py.Timeline.Py${demo}Proof.Run"
done
```

Then check them all.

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

`--four-clients` plays 480 ticks with two characters and two cars over bad connections (delay, jitter and 15% loss). `--udp-loopback` does it with real network packets inside one PC. To compare several PCs, copy the recordings to each one and look at the last number. None of this measures the real internet, so test your own servers.

</details>

## Put it on your phone

All the demos run in one Android app. Install Android Build Support (with the SDK, NDK and OpenJDK) for the Editor, build the demos with `./s d`, then build the app from the command line.

```sh
/path/to/Unity -batchmode -projectPath . -buildTarget Android -executeMethod Phone.Editor.PhoneBuild.Android -quit -logFile Logs/android.log
adb install -r Builds/studio.apk
```

The app opens on the Showcase. Tap **SA ›** for the animation demos, and **Play tour** to see them one after the other. In **Stealth**, hold a finger where you want to go, further away to run. In **Territory**, tap **Pause a source** to switch one off. In **Input Lab**, tap **Light**, then **Heavy**.

It's a development build for trying things out, so don't ship it. It needs a phone with Vulkan.

<details>
<summary><b>Open one demo, take pictures, check them all</b></summary>

The build log has one `PHONE_SCENE` line for each demo, with its number. Put the number at the end.

```sh
adb shell am start -S -n com.iafahim.studiophone/com.unity3d.player.UnityPlayerGameActivity --ei scene 1
```

Add these for more:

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

This script opens every demo on a connected phone, turns the phone, takes pictures, and fails if a screen is half empty or the app logs an error. It needs Python 3, ImageMagick 7 and adb.

```sh
python3 eng/phone/playtest.py Logs/android.log Builds/shots Builds/logs
```

Add demo numbers to check only those, `--offline` to look at the saved pictures again, or `--reverse` to turn the phone the other way too. Look at the pictures yourself as well. A pretty background can pass with nobody in front of it.

- **Install fails?** Try `adb install --no-streaming -r Builds/studio.apk`.
- **Linux PC runs out of memory while building?** Set `BEE_BUILD_THREADS=1` first. A cold build still needs more than 10 GB.
- **Only a floor on screen?** The phone is using OpenGL. Vulkan is the one that's tested.

</details>

## How fast is it?

Fast enough to be silly with. These are measurements from real runs, on the machines named beside them. Yours will differ.

- **100,000 dancers** take 14.6 ms per step in the Editor on a Windows PC, with Unity's Burst compiler on and no memory allocated along the way.
- **4,096 units** going through sv, tl, Gi, SA and bond together take 0.67 ms per frame on one processor core in plain .NET. 1,024 take 0.29 ms, and 16,384 take 2.9 ms.
- **60,000 characters** in Animation Studio run at 60 frames a second on a mid-range phone, once they're small enough to be drawn as flat cards.

<details>
<summary><b>The crowd, on a phone and on a PC</b></summary>

Frames per second with everyone in view and shadows on. **Processor** and **graphics card** give every character its own live animation. **Shared** lets them share 64 live poses. **Cached** plays from poses worked out beforehand.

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

An empty box means nobody measured it. The phone ran a development build made with Unity 7000.0.0a23, the PC used 7000.0.0a22.

Characters smaller than 32 pixels on screen turn into flat cards. **3D only** stops that. **Detail +** asks for finer models. Compare runs only on the same device, with the same view, count and detail. Skip the first reading after a change.

</details>

<details>
<summary><b>Measure a replay on an Android phone</b></summary>

This runs the "everything together" test on a phone, without Unity. You need Linux, .NET 10.0.404, Python 3, adb, an Android NDK and an ARM64 phone.

```sh
eng/phone/publish.sh e0deca8
eng/phone/publish.sh
python3 eng/phone/run.py --mask 80 --baseline eng/phone/bin/baseline/Studio.Phone
```

The first line builds an older bond to compare with. Skip it, and leave out `--baseline`, to measure only today's. `--mask 80` picks processor core 7. Leave it out to let Android choose. `--counters` adds instructions and cycles. Set `ANDROID_NDK_HOME` if the NDK isn't in `~/.android-sdk/ndk/android-ndk-r27d`, and `ANDROID_SERIAL` if more than one phone is connected.

On an OPPO CPH2819, with 4,096 units, 240 frames and a rewind of 30:

| | bond e0deca8 | bond 2a6829a |
|---|---:|---:|
| Time per frame | 891.1 µs | 762.9 µs |
| Most memory used | 168.12 MiB | 45.22 MiB |

</details>

Each library keeps its own measurements in its own README.

## The `s` command

Type `./s` for a menu. One letter is enough, and small typos are fine.

| Key | What it does |
|---|---|
| `g` | Everything: get the libraries, install Unity if needed, build the demos, open the Showcase. |
| `o` | Open Unity on the Showcase. |
| `i` | Get the libraries into `libs/`. |
| `d` | Import samples and build the demos that aren't built yet. |
| `s` | Show which version of each library you have, and whether you changed it. |
| `u` | Move every library to its newest version. |
| `c` | Compile everything and count errors and warnings. |
| `t` | Run every library's Unity tests together. Needs Python 3. |
| `n` | Test the libraries that run without Unity. |
| `p` | Record the looping previews. |
| `pins` | Check that the libraries are exactly the versions Studio asks for. |
| `ci` | Compile, build the demos and run all the tests. |
| `graphics` | The same, then run the tests that need a graphics card. |
| `q` | Close the menu. |

## Stuck?

- **It says the Unity command line tool is missing.** Paste the line it shows, open a new terminal, and run `./s g` again.
- **Unity is on another drive.** Tell the command where: `UNITY="D:/Unity/Editors/7000.0.0a22/Editor/Unity.exe" ./s g`.
- **A folder in `libs/` is empty.** Run `./s i`. If it can't reach a library, it says which one.
- **The Studio window says no demo is set up.** Click **Set Up All Demos**, or close Unity and run `./s d`.
- **A demo has no Play button.** It's one you set up by hand. Click **Read how it works** on its card.
- **A card says No preview.** You're offline, or nobody has recorded one yet. The demo still works. **Refresh** tries again.
- **Something in a SubScene doesn't show up.** Check that the SubScene is loaded, that its components have no red boxes, and that the Console has no baking errors.
- **"Missing or differing sample code".** You imported a sample earlier, and the library has changed since. Copy your changes somewhere outside `Assets`, then use **Reset Sample...** on that demo's card.
- **You want the Reactions demo with Robot Kyle.** Kyle is a separate asset that you add yourself. Studio builds the version with its own mannequins, and [the demo's page](https://github.com/IAFahim/sa-motion/blob/main/packages/com.sa.unity.reactions/README.md#demo) says where Kyle goes.
- **Something else.** [Open an issue](https://github.com/IAFahim/studio/issues) and say what you pressed.

## Work on Studio

Everything below is for people who change the code. You don't need it to play.

### Change a library

The folders in `libs/` are real git repositories, and Unity reads them directly. Edit a file there, and every demo and test uses it at once.

1. In `libs/<library>`, run `git switch main` and make your change. Read that library's own rules first, in its `AGENTS.md`.
2. Back in `studio`, run `./s t`.
3. Commit and push in the library.
4. In `studio`, run `git add libs/<library>` and commit. That tells Studio to use your new version.

Libraries don't know about each other. Code that joins two of them goes in bond or in Studio.

<details>
<summary><b>What's in the folders</b></summary>

| Folder | What's inside |
|---|---|
| `libs/` | The thirteen libraries, each pinned to one version. |
| `Assets/Studio/Showcase` | The Studio Showcase and its panel. |
| `Assets/Studio/AnimationLab` | Animation Studio. |
| `Assets/Studio/InputLab` | Input Lab. |
| `Assets/Studio/MotionMatching` | The Motion Matching Demo. |
| `Assets/Studio/Py` | Py Demo, Py Grab and Py Surfaces. |
| `Assets/Studio/Editor` | The Studio window, the demo builders and the preview recorder. |
| `Assets/Phone` | The Android app's launcher. |
| `Packages/com.iafahim.py.timeline` | The physics stories, the Physics Blocks window and the server version. |
| `eng/` | Scripts for tests, phones, screenshots and the offline guide. |
| `s` | The `./s` command. |
| `studio-demos.json` | The text and pictures on the cards of the demos Studio builds itself. |

Demos are built on your own PC and stay out of git. Only `Assets/Studio`, `Assets/Settings`, `Assets/Phone` and the input actions are committed. **Set Up All Demos** builds only what's missing, and it never runs a Reset or Export menu. **Studio > Settings** lists samples it skips and extra builders it runs. To make a fresh Showcase, choose **Studio > Rebuild Showcase...** and save the scene.

</details>

### Test it

| To check | Run |
|---|---|
| that it compiles | `./s c` |
| everything in Unity | `./s t` |
| only some tests | `S_TEST_FILTER='Inp.UnityHost.Tests' ./s t` |
| only one kind of test | `S_TEST_PLATFORM=PlayMode ./s t` |
| compile, demos and tests in one go | `./s pins && ./s ci` |
| the tests that need a graphics card | `./s graphics` |
| the libraries without Unity | `./s n` |
| that packages only use what they say they use | `python3 eng/audit-unity-packages.py --check-reviewed eng/unity-package-review.txt` |

Logs land in `Logs/s`, or in the folder you name in `STUDIO_LOG_DIR`. Close Unity first, because only one Unity can have the project open. If several copies of Studio share a PC, give them all the same `STUDIO_UNITY_LOCK` folder, so that they take turns.

<details>
<summary><b>What the package check looks for</b></summary>

It fails when a package isn't in the `testables` list, when code uses another library without a guard, or when it finds a new link between libraries that isn't in [`eng/unity-package-review.txt`](eng/unity-package-review.txt). Add a link to that list only after you've compiled with and without the other library. Take out the lines it calls obsolete. Exit code 1 means there's something to look at. Exit code 2 means it couldn't read the project. It reads code, so it can't tell you whether a job really ran in Burst. `./s ci` can.

</details>

<details>
<summary><b>Run the tests on GitHub's queue</b></summary>

Unity tests run on the owner's own PCs, because they need a licence. Only the repository owner can start them. Push a reviewed commit to a branch with one of these names:

| Branch | What runs |
|---|---|
| `unity-queue/linux/test-TASK` | all the tests, on Linux |
| `unity-queue/windows/graphics-TASK` | all the tests, then the graphics ones, on the RTX 3060 PC |
| `unity-queue/linux/render-TASK` or `unity-queue/windows/render-TASK` | the tests, then pictures of five demos |
| `unity-queue/linux/capture-TASK` | the tests, then screenshots of the Unity Editor and Needle |

```sh
git push origin STUDIO_SHA:refs/heads/unity-queue/linux/test-TASK
```

Or start it by hand from `main`:

```sh
gh workflow run studio-unity.yml --repo IAFahim/studio --ref main -f commit=STUDIO_SHA -f runner=Linux
```

The finished run holds the library versions, the logs, the test results and any new `.meta` files. Commit those `.meta` files, and never write them by hand. Unity runs code from the commit, so read the change before you queue it. This Linux PC has no working Vulkan, so its graphics run always reports skipped tests.

</details>

### Make the pictures

<details>
<summary><b>Record a preview for a demo card</b></summary>

1. Build the demos with `./s d` and close Unity.
2. Record one demo. On a Linux PC with no screen, put `xvfb-run -a` in front of `./s p`.

   ```sh
   STUDIO_PREVIEW_ONLY='Input Lab' ./s p
   ```

3. Look at the pictures in `Logs/previews`. To change the timing, the crop or the buttons pressed, edit [`eng/preview-shots.json`](eng/preview-shots.json) and record again.
4. Give the files a new version in their name, like `menu-v3.jpg`. Upload them to the `media` release of the library that owns the demo. Pictures never go into git, so that cloning stays quick.
5. Put the new addresses and captions in that package's `studio-demos.json`, and press **Refresh** in the Studio window.

In `eng/preview-shots.json`, `Start` and `Seconds` choose the moment, `Zoom`, `ShiftX` and `ShiftY` move the camera, `CropX`, `CropY` and `CropWidth` cut the picture, `Background` changes the sky, `Field` draws a Gi field on top, and `Steps` presses keys or moves the mouse. Positions run from 0 to 1, from the top left.

A card in `studio-demos.json` looks like this:

| Field | What goes in |
|---|---|
| `sample`, `scene` | The sample's exact name in Package Manager, and the scene's file name without `.unity`. |
| `shows`, `changes`, `tryIt` | Three short sentences: what you see, what the library makes happen, and what to try. |
| `media` | The pictures. The first `video` plays at the top. |
| `kind`, `url`, `title` | `video` or `image`, a GitHub release address, and a name for the button. |
| `seconds`, `captions` | How long the loop lasts, up to ten seconds, and two to four lines with a `start`, an `end` and a `text`. |

A `video` is one big picture with 40 frames, five across and eight down, each 400 × 224. A file can be up to 8 MiB and 4096 pixels on a side. Unity keeps downloads in `Library/Studio/Previews`. Delete that folder with Unity closed to start clean.

</details>

<details>
<summary><b>Take fresh screenshots of the scenes</b></summary>

You need a licensed Unity, the demos built, and a new folder outside this one for the pictures.

```sh
python3 eng/capture-designer.py --target scenes /tmp/studio-scenes --unity /path/to/Editor/Unity
```

Leave out `--target scenes` to photograph the Unity Editor itself. `--target needle` does Needle, and `--target needle-order` checks that the squad really walks to `10, 8` (run `bash tools/fetch.sh` in `libs/needle-cs` first). On Windows use `py -3` in place of `python3`. On Linux you need `xvfb-run` and `xauth`. `manifest.json` in the new folder says what worked. Look at every picture before you use it.

</details>

<details>
<summary><b>Make the offline guide</b></summary>

This turns the recipes into one HTML file with the pictures inside, for someone with no internet. You need Python 3.10 or later and `md2html` from [MD4C](https://github.com/mity/md4c).

```sh
python3 eng/guide/build-guide.py
```

It writes `Logs/studio-designer-guide.html`. It reads its recipes from [`docs/designer-guide.md`](docs/designer-guide.md), so when you change a recipe here, change it there too.

</details>

## What's been tested, and what hasn't

- **Linux:** on 26 December 2026, with the library versions Studio uses now, [2,843 Unity tests passed and none failed](https://github.com/IAFahim/studio/actions/runs/51883843528).
- **Windows:** on 24 December 2026, with slightly older library versions, [2,782 passed and none failed](https://github.com/IAFahim/studio/actions/runs/51542847902).
- **Skipped tests:** about 180 on each. Some need a graphics card, some need test-only parts that don't fit in the combined project, and some only run on request.
- **Same answer on both:** a 300 frame bond replay ended on the same number on Windows and on Linux.
- **Phone:** one Android phone, with Vulkan.
- **Not tested:** the graphics tests on Linux with Vulkan, Macs, iPhones and consoles.
- **The steps on this page:** nobody has followed all of them from top to bottom in one go. If one is wrong, [tell us](https://github.com/IAFahim/studio/issues).
