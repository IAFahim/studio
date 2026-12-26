# Build and tune gameplay in Studio

Start with [Studio setup](../README.md#designers-start-here-no-code). In Unity, choose **Studio > Set Up All Demos** once and allow scripts to compile. Use **Studio > Demos** to **Open** a scene for editing or **Play** it directly. Start with any recipe. [Needle](#needle-cs--turn-a-typed-order-into-an-action) has its own Unity project.

Play the defaults first, make the suggested change in Edit mode and play again. To edit a SubScene, tick its checkbox in the Hierarchy to expose its authoring objects and save it after editing. Keep copies of any scenes, SubScenes and assets you want to retain before running rebuild menus or **Reset Sample...**, which replaces the imported sample folder.

| Library | Make or tune |
|---|---|
| [tl](#tl--animate-a-prop) | A prop that grows and changes colour on a loop |
| [tl.unity](#tlunity--bind-and-start-a-gameplay-timeline) | A timeline that starts when its entity loads |
| [tl.unity.ui](#tlunityui--animate-a-progress-bar) | A progress bar that fills on a timeline |
| [sv](#sv--change-what-a-shield-absorbs) | A character template with a stronger shield |
| [grid-influence](#grid-influence--make-a-scent-field) | A field a sensor can read to find a source |
| [bond](#bond--give-one-button-a-temporary-buff) | A rule that grants a timed Power boost |
| [sa-motion](#sa-motion--switch-blend-and-match-animation) | Clip transitions, motion matching, IK and reactions |
| [com.sa.unity](#comsaunity--play-an-animation-on-an-ecs-character) | An ECS mannequin with a startup animation |
| [humanoid-clips](#humanoid-clips--swap-a-retargeted-animation) | A different animation on the same humanoid |
| [py](#py--make-a-body-dynamic-or-static) | Rigid bodies that can be pushed and replayed |
| [inp](#inp--build-and-tune-a-combo) | A buffered combo that works for a fighter or a squad |
| [needle-cs](#needle-cs--turn-a-typed-order-into-an-action) | A squad that responds to a typed order |
| [Combined gameplay](#combined-gameplay--scatter-a-crowd-with-a-button) | A button that makes a moving Leader repel followers |

For more mechanics, [push a prop](#push-your-own-prop-with-a-force-clip), [connect a live HUD](#show-live-stats-or-bag-values-on-a-hud), or [spawn unit templates](#spawn-sv-unit-templates-from-a-subscene). Check each recipe’s package requirements first.

### Read the Showcase while it plays

Open **Studio Showcase** and press **Play**. The orange Leader follows the timeline. The blue followers turn toward its influence field. Look at the **tl** tick first, then **Gi** reads and **Bond** followers. When **sv** Health drops, watch the bar and Power values together. This scene runs automatically. Use the recipes below to change each part.

The coloured tiles show the field that steers the crowd. Choose **Gi > Toggle Game View Field Draw** to hide them and watch the characters. Toggle again to restore the field. This setting carries over to other scenes in the same Editor session.

![Studio Showcase with field drawing enabled at tick 146. Six hundred followers move across the orange field with their direction markers visible.](images/showcase-field.png)

![Studio Showcase with the field hidden at tick 152. The panel shows 600 followers, 40 Health and 10 Power while the crowd moves.](images/showcase.png)

The [Studio graphics run](https://github.com/IAFahim/studio/actions/runs/50581254726) captured the Events, Crowd and Force frames in Unity 7000.0.0a22 using software OpenGL. All six selected graphics tests passed. Two physics tests in that run were fixed and passed in the [Windows integration run](https://github.com/IAFahim/studio/actions/runs/50583211580).

The Motion Matching and Py Demo camera views came from the [Linux](https://github.com/IAFahim/studio/actions/runs/50583970621) and [Windows](https://github.com/IAFahim/studio/actions/runs/50584766911) runs. The [SA Crowd camera](https://github.com/IAFahim/studio/actions/runs/50585898889) waited for all 101 rigs to load. The [field overlay capture](https://github.com/IAFahim/studio/actions/runs/50595279540) shows the current default in Showcase. The [earlier Linux panel capture](https://github.com/IAFahim/studio/actions/runs/50590368413) shows the unobstructed crowd, Bond and Clip Switcher labels. These frames show the game cameras and available UI Toolkit panels. See [verification](../README.md#whats-been-tested-and-what-hasnt) for the scope of each check.

[Existing library images](#existing-library-images) show examples of the Timeline Inspector, fields and character playback.

## tl · Animate a prop

1. Import **Motion demo** from **Tl Unity Playback** in Package Manager if needed. Choose **Tl > Samples > Build Motion Demo**, or open the built **Motion Demo** from **Studio > Demos**. Press **Play**. The sphere grows and shrinks as it changes from red to yellow and back.
2. Stop Play. Open the **Motion Demo Objects** SubScene, select **Sphere**, and open **Window > Sequencing > Timeline**. Its Playable Director opens `Breathe.playable`. Select the clip on the **Scale** track and change **To** from `(1.5, 1.5, 1.5)` to `(2, 2, 2)`. Play again. The sphere reaches a larger peak at the same point in its loop.
3. Stop and set **To** to `(1, 1, 1)`, the same as **From**. Play again. The sphere keeps a constant size and its colour still cycles. Restore `(1.5, 1.5, 1.5)` to reset. The sample builder regenerates its timelines and materials.

The Motion pack supplies **Move**, **Step**, **Scale**, **Spin** and **Tint**. Its Unity adapter applies those clips to the entity's transform and URP colour. Check Tint in the Game view during Play. A developer supplies a new clip kind and its consumer when a mechanic needs to write a new kind of gameplay value. [Motion demo at the Studio pin](https://github.com/IAFahim/tl.unity/tree/bbdb916bab9b82435344b4c6aaa08b420ca254d8/com.tl.unity/Samples~/MotionDemo)

### Turn clip events into damage

Import **Events demo** from **Tl Unity Playback** and choose **Tl > Samples > Build Events Demo**. Open **Events Demo Objects**. Select **Knight** and open **Combo** in Timeline. Each of the three **Strike** clips deals six damage. The default loop lands 15 hits in ten seconds, leaving the dummy at 10 Health. Change one clip’s **Amount** to `20`, then watch the larger drop on that strike and the spark at contact. Restore `6` to reset the clip. Restart Play to reset Health.

![The yellow spark and compressed training dummy mark a Strike event in the Events demo.](images/tl-strike.png)

### Give the crowd a second turn

Open **Tl > Samples > Build Crowd Demo** and press Play. Choose **100k** to see the wave spread through 100,000 dancers. Stop Play, open the sample’s `Scenes/Dancer.prefab` and select **Spin** on its **Dance** timeline. Increase **Turns** from `1` to `2` and replay. Each dancer now turns twice during the same half-second. Restore `1` afterward.

![The Crowd demo plays a shared timeline at staggered starting ticks for 100,000 dancers.](images/tl-crowd.png)

## tl.unity · Bind and start a gameplay timeline

1. Import **Hello Tl** from **Tl Unity Playback** if needed. Choose **Tl Hello > Build Scene** and enter Play. The Game view and Console show the player move through X positions `0`, `5`, `13` and `5`.
2. Stop Play. In the **Hello Objects** SubScene, select **Player**. On its **Playable Director**, check that **Playable** is `Teleport.playable` and **Play On Awake** is on. Open the Timeline window, select **Jump and stay** and set **Distance** to `3`. Play again. The jumps now end at `3`, `11` and `3` because the second jump adds eight and then returns.
3. Stop and untick **Play On Awake** on the Director, then replay. The automatic jumps stop. Restore **Play On Awake** and **Distance** `5`. **Tl Hello > Rebuild Scene…** regenerates the two scenes and reuses the timeline and material. **Tl Hello > Reset Hello Tl Assets…** restores the timeline and material defaults. If the readout stays on the loading message with **Play On Awake** enabled, check the SubScene and look for baking errors in the Console.

The Director is the authoring input for ECS playback. Sample code consumes **Teleport** and writes the transform. Use an existing input bridge such as [Bond's timeline playground](#combined-gameplay--scatter-a-crowd-with-a-button), or have a developer connect your game's trigger to tl playback. [Hello Tl sample at the Studio pin](https://github.com/IAFahim/tl.unity/tree/bbdb916bab9b82435344b4c6aaa08b420ca254d8/com.tl.unity/Samples~/HelloTl)

## tl.unity.ui · Animate a progress bar

1. Import **Basics** from **Tl Unity UI** if needed. Choose **Tl UI > Samples > Build Basics**, or open **Basics** from **Studio > Demos**, and press **Play**. The bar fills over three seconds.
2. Stop Play. Open the **Basics Objects** SubScene and select **UI Sequence**. In the Timeline window select **Progress fills** in `Basics.playable`. Leave **Property** on **Value** and **Hold** ticked. Set **To** from `1` to `0.5`. Replay. It fills to half and holds that value.
3. Set **To** to `0`, the same as **From**, and replay. The bar stays empty and the other UI clips still run. Restore **To** to `1`. The builder reuses `Basics.playable`, so restore the field directly to keep your other edits.
4. If the screen is blank, select **UI** in the main scene and check that **Panel Renderer** has Panel Settings and `Basics.uxml` assigned. If only the bar is missing, check that `progress` is named in the layout and in **Target Names** on **Tl UI Timelines**. **Window > Tl UI > Monitor** shows the runtime bindings.

Edit layout in UI Builder and sequence existing targets in Timeline. A developer provides the data binding for a bar fed by a new game stat. [Screen setup and game data](https://github.com/IAFahim/tl.unity.ui/tree/main/com.tl.unity.ui#game-data)

## sv · Change what a shield absorbs

1. Choose **Studio > Demos > sv > Hello sv** and press **Play**. Watch the two health bars after the same hits. The knight spends its 15 shield and keeps 85 health. The hero drops to 25 and the heal brings it back to 75.
2. Stop Play and open **Window > sv > Pack Authoring**. Set **Pack folder** to the imported sample's `Pack` folder and click **Load**. In `templates.sv.json`, change the knight's `"Shield":15` to `"Shield":30`. Click **Validate**, then **Save**.
3. Set the namespace to `Hello.Sv` and the output folder to the sample's `Generated` folder. Click **Regenerate** and allow Unity to compile. Press **Play**. After the first hits the knight now has Health `100`, Shield `0`. The hero's health stays at `25`.
4. Try Shield `0` using **Validate**, **Save** and **Regenerate** again. After the first hits the knight has Health `70`, Shield `0`. Restore Shield `15` and regenerate to reset. If Play still shows `85` after an edit, verify the output folder and check the Console for generation or compilation errors.

The sample exposes templates, cards, values and rules as JSON and sends the test hits. A developer wires your game's damage and healing sources to sv and reads the resulting state. [Hello sv sample and pack files](https://github.com/IAFahim/sv/tree/main/packages/com.sv.unity.v4/Samples~/Hello)

### Pace a duel in Arena

Choose **Studio > Demos > sv > Arena** and press **Play**. Watch the dummy lose five health per hit and fall on hit twenty. **Replay** resets the round. Stop Play and expand **Arena Fighters** in the Hierarchy. Select **Fire Caster**, double **Hit Interval** and save the SubScene. Play again. The dummy survives longer between hits and still falls on hit twenty. Restore the original interval after the comparison.

## grid-influence · Make a scent field

1. For a working scene, open **Gi Entities > Samples** in Package Manager, import **Crowd**, open `Crowd.unity` and press **Play**. Open **Gi > Field Window** and choose a layer to see what the agents follow.
2. In a new saved scene, create two assets with **Create > Gi > Profile** and **Create > Gi > Stamp**. On the profile add a grid with **Power** `7`, **Origin** `(-64, -64)` and **Size** `128`. Click **Add Persistent**, open the layer and name it `Smell`. On the stamp choose **Shape** `Cone`, **Radius** `10` and **Value** `100`, then add the stamp to the profile's **Stamps** list.
3. In a new SubScene, create an empty object with **Gi Profile Authoring** and assign the profile. In the same SubScene create a cube at `(0, 0, 0)` with **Gi Emitter Authoring**. Assign the profile, select layer `Smell` and your stamp, and set **Gain** to `8`.
4. Create a sphere at `(5, 0, 0)` in the SubScene with **Gi Sensor Authoring**. Assign the same profile and layer, tick **Gradient**, and click **Fix bindings** when prompted. Save the SubScene and press **Play**. Select `Smell` in **Gi > Field Window**. In **Window > Entities > Hierarchy**, inspect the sphere's **Gi Sensor Gradient**. X points toward the cube and is negative.
5. Stop Play, move the cube to `(10, 0, 0)` and replay. X now points the other way. Set the emitter's **Gain** to `0` and replay. The source stops depositing and the gradient reads zero. Restore the cube's position and **Gain** `8`. If the field is blank, check that the profile is assigned to **Gi Profile Authoring** in a loaded SubScene and that the Inspectors show no binding errors.

Gi gives the sensor a value or direction. A follower, guard or AI decision needs a consumer such as the one in the Crowd sample or the Bond influence playground. [Gi authoring and tools](https://github.com/IAFahim/grid-influence/tree/main/unity/com.gi.entities)

### Check what a crowd is following

Play **Crowd**. In **Gi > Field Window**, choose the grid and layer, then hover over a cell to read its value and gradient. Look for a change in direction along the edge of the field. Use **Gi > Toggle Game View Field Draw** to compare the same scene with and without the debug overlay. Toggle it again to restore the original setting. The menu affects the whole Editor session, including **Studio Showcase**. Switch the overlay off when you want a clean view of the characters or are profiling gameplay.

![Gi Crowd on layer zero. The orange tiles show the field, and the small lines show live binding results.](images/gi-crowd.png)

### Let guards see and hear the player

1. Import **Stealth** from **Gi Entities** in Package Manager. Open `Stealth.unity`, press **Play** and click the Game view. Use WASD or the arrow keys to walk. Hold Shift to make more noise. In **Gi > Field Window**, compare **Noise** to **Sight** while you move.
2. Stop Play and open **StealthSubScene**. Pick a guard. Note **Hearing** (the sample starts at `26`) and set **Sweep Rate** from `40` to `0`. Save the SubScene and replay. With the player out of sight and no sound alert, this guard holds a fixed direction. Run nearby to get its attention. Lower **Hearing** and compare the distance at which it turns toward the sound.
3. On **Player**, keep the noise source and check that the moving sensor reads **Sight**. When the player is detected, guards turn toward the player even if they heard a noise elsewhere. Return the guard to **Sweep Rate** `40` and restore its original **Hearing**.

The [camera verification](https://github.com/IAFahim/studio/actions/runs/50593403900) selected debug layer `1` for Stealth and layer `0` for Crowd. The Field Window has its own layer selector. Choosing a layer there does not change the separate Game view setting `gi.draw.layer`.

![Stealth in the Game camera. Four source markers and their reach rings sit over the four visible heat tiles.](images/gi-stealth.png)

## bond · Give one button a temporary buff

1. Choose **Bond > Build Sv Lego Playground** and press **Play**. Pick **beast** in the Units list. Note its Power. If the HUD is paused, click **Run**.
2. With **Designer** selected as issuer, put `WHEN input HitButton THEN boost_power 35 for 180 frames` in the Rules box. Click **Check**, then **Arm rule**. Press **Press JumpButton** first and watch Power. Then press **Press HitButton**. The trace shows a rule fire and the unit gets `35` more Power for 180 simulation frames.
3. Use **Reset**, change `35` to `10` in the rule, **Check** and **Arm rule** again. Select **beast** and use the same buttons. The Hit button grants the smaller boost and the Jump button leaves Power at its baseline. **Revoke** removes an armed rule. **Reset** starts the session and its live rules over.
4. To keep the rule text ready for the next run, stop Play and select the `BondSvLegoWorld` settings asset with **Bond > Edit Lego Cast Settings**. Set **Starter Rule** under **HUD starts with**. This fills the editor box at startup, where you can check and arm it again.

![The Bond Lego playground. Pick a target at top left, check and arm the rule at top right, then scroll the left column to the input buttons.](images/bond-rules.png)

For a reactive buff, **Reset** and arm `WHEN value Health drops THEN boost_power 20 for 60 frames`. Damage a unit until Health actually decreases. Look for the boost and its expiry in the trace. Damage that only reduces Shield leaves the Health condition false. Keep the two rules separate while tuning so you can tell which one fired.

Use **Bond > Bond Studio** to check sentence rules in Edit mode. A developer adds new verbs, conditions backed by new data, or ports to other systems. [Bond Lego authoring guide](https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondSvPlayground/Designer%20Guide.md)

### Retreat only when Health is low

1. Choose **Bond > Build Timeline Unit Playground**. Enter Play, select **beast** and arm `When HitButton is pressed, if Health is below 50% of MaxHealth, then play_tl Retreat.` using **Check** and **Arm rule**.
2. Press **HitButton** while the beast is healthy. It stays in place. Use **hit** to bring its Health below half, keeping it alive. Press **HitButton** again. The **Retreat** timeline moves it six units along Z over 1.5 seconds. Choose **Return** and use **play_tl** to bring it home.
3. Stop Play. Open `Assets/BondTimelineUnit/Retreat.playable` and lower the **Move** clip’s **To** Z from `6` to `3`. Replay the low-health case and compare the distance. Restore `6` before using **Return**, which starts at the original endpoint.

## sa-motion · Switch, blend and match animation

### Time a clip transition

1. Import **Clip Switcher** from **SA Timeline Clips** if needed, then choose **Tools > SA > Build Clip Switcher**. Enter Play. Click `Idle_Loop`, then `Sprint_Loop` in the panel. **Play timeline** restarts the authored sequence after a manual choice.
2. Set **Blend seconds** on the panel to zero and switch between those clips. The pose changes immediately. Raise the slider and repeat to see the transition. To save a blend for the sequence, stop Play, open `Clip Switcher.playable` and change **Blend Seconds** on a clip on the **Clips** track. Watch that transition on the next run.
3. If a clip is missing from the panel, check **Choices** on **Clip Switcher Panel** and the rig's **Animation packs**. Each choice must reference a clip available to the rig. **Tools > SA > Reset Clip Switcher Assets…** restores the sample assets after confirmation.

![Clip Switcher playing Idle_Loop. Use Blend seconds above the scrolling clip list to compare transitions, then choose Play timeline.](images/humanoid-clip-switcher.png)

### Match locomotion with Layers

During play, choose a gait and compare the contact bars. Turn **Lock** off and back on. Try **Warp left** and
**Warp right**, then **Centre** and **Auto**. To upgrade an earlier demo, run **Studio > Enable Motion Matching Foot Lock**.

1. Choose **Studio > Build Motion Matching Demo**. Press **Play**. Over the first loop, the mannequin goes from idle to walk, jog and sprint, then slows back down. It animates in place.
2. In Edit mode select `Assets/Motion Matching Demo/Walk Program.asset`. Expand **Steps** and change the second step's **Speed** from `1.4` to `0`, leaving **Seconds** at `3`. Play again. The opening idle now lasts about five seconds before the jog request. Restore `1.4` and replay to bring back the walk.
3. `Motion Database.asset` contains the candidate clips. For the demo's in-place clips, **Use Fallback Velocity** and the forward Y value of **Fallback Planar Velocity** supply the speed used for matching. The demo's **Weights** prioritize the requested gait. On an existing demo, choose **Studio > Restore Motion Matching Demo Weights...** to apply that tuning. If the rig still stays at idle, check the database on **Layered Character Authoring** and the Walk Program asset on **Studio Walk Program Authoring**.

![The layered mannequin starts walking after the idle step. Watch its feet as you change Speed.](images/motion-matching.png)

On a licensed graphics runner, build the demos with `./s d` and run the PlayMode fixture `Studio.Showcase.Tests.MotionMatchingPlaybackTests` with a graphics device. Its two tests check that all four requested gaits reach playback and that the GPU writes changing skin matrices to the layered mannequin's own palette. Require both tests to pass, then repeat with `-force-vulkan` when investigating Vulkan rendering.

### Try IK and reactions

1. Import **Reactions Demo** from **SA Reactions** if needed, then choose **Tools > SA > Build Reactions Demo (UAL)**. Press **Play**. The scene shows scripted hits and a character looking and reaching toward moving targets.
2. Stop Play, open the **Subscene** in the Hierarchy and select **UAL Inertial Head Target**. Change **Range** on **IK Target Motion Authoring** from `(0.6, 0.1, 0)` to `(0, 0, 0)`. Replay. The head target stays fixed and the hand target still moves. Restore the original **Range** to reset or check the **Head Target** reference on the character's **IK Authoring** if the head fails to follow the moving target.

A developer supplies new sources for hits or movement intent. On a layered character, **Motion Control**, **Event Marker** and **Motion Warp** have Timeline consumers. **Look At Weight** also needs IK with a head target, and **Reaction Drive** needs ragdoll authoring. [SA Timeline sample](https://github.com/IAFahim/sa-motion/tree/main/packages/com.sa.unity.tl/Samples~/ClipSwitcher) · [Studio motion matching builder](../Assets/Studio/MotionMatching/Editor/StudioMotionMatchingBuilder.cs)

## com.sa.unity · Play an animation on an ECS character

1. In a new saved URP scene, select `UAL1_Standard.fbx` under **Packages > Humanoid Clips > Models**. Choose **Tools > SA > Set Up Character**. The tool creates and selects an SA prefab under `Assets/SA/Characters`.
2. On the prefab's **Rig Authoring**, choose `Walk_Loop` in **Start animation**. If clips are missing from **Resolved animations**, add `UAL1_Standard.fbx` under **Animation packs**. Leave **In place by default** on. Drag the prefab into a SubScene at `(0, 0, 0)` and save. With a Main Camera at `(0, 1.1, -4)` and zero rotation, enter Play and watch the mannequin walk in place.
3. Stop Play, set **Advanced (optional) > Time Scale** to `0.5`, and replay. The gait runs at half speed. Set it to `0` and replay to hold the pose. Restore `1` to reset. If the character is absent, verify the SubScene is loaded and look at the character setup report for skin, Avatar and clip discovery.

For game-controlled blends or decisions, use an existing Timeline or Layers driver, or have a developer supply ECS playback commands. [SA character setup and playback](https://github.com/IAFahim/com.sa.unity#setup)

### Explore Animation Studio

Press **Play** on **Showcase and Crowd**. Take the **Tour** or open **IK**, drag the target and try **Inspect > Move step**.
In **Shape**, choose **.saclip** to play a baked dance, then pause it. Adjust **Both legs** and **Left leg** independently.
To try your own performance, [assign a baked motion](../README.md#animation-from-one-hero-to-a-crowd) to the stage.
In **Crowd**, choose **1k**, then **Auto** to compare CPU and GPU
animation on the current device. The [animation guide](../README.md#animation-from-one-hero-to-a-crowd) explains all four pages, the counters and settings.

### Change the size of the original sample crowd and remove a gesture

1. In **Studio > Demos**, choose **Open sample** on **Showcase and Crowd** under **com.sa.unity**. To build it separately after importing that sample, choose **Tools > SA > Build Showcase and Crowd**. Press **Play**. One CPU character stands in front of a grid of 100 GPU characters. Watch one 24-second walk and run cycle.
2. Stop Play. Open **Showcase Characters** in the Hierarchy. On **Crowd**, change **Count** from `100` to `25` and **Spacing** from `1.5` to `2`. Save the SubScene and play again. Look for fewer characters and wider gaps. Restore both settings to reset.
3. Stop Play. Select `Showcase Character.prefab` and clear **Gesture** on **Showcase Actor Authoring**. Play again and compare seconds 8 through 14 of the hero’s cycle. The upper-body gesture drops out while locomotion continues. Restore `Idle_Talking_Loop` to bring it back. An empty **Gesture Mask** uses the rig’s upper body mask.

![The default scene places the hero in front of a grid of 100 characters.](images/sa-crowd.png)

[SA Showcase and Crowd authoring](https://github.com/IAFahim/com.sa.unity/tree/dcb43b85a082e0f73b7228f4a01b39928387f2b2/Samples~/Showcase)

## humanoid-clips · Swap a retargeted animation

1. In the Project window expand `UAL1_Standard.fbx` and `UAL2_Standard.fbx` under **Packages > Humanoid Clips > Models**. Select a clip to preview the source motion. These FBXs supply animations and a male rig. `Mannequin_F.fbx` supplies a female rig.
2. Open [Clip Switcher](#time-a-clip-transition) and press **Play**. Choose `Idle_Loop`, then `Walk_Loop`. Both animate its female mannequin. Watch the walk cycle in place. The supplied clips bake root position and rotation into the pose.
3. Stop Play. In `Clip Switcher.playable`, select a clip on **Clips** and drag `Walk_Loop` into **Clip**. Replay and watch that cue. Substitute `Idle_Loop` at the same cue and replay. The legs now stand idle at that time, with the same rig and cue timing. Restore the original clip to reset.

For your own Humanoid rig, use a valid Humanoid Avatar and assign the clip through your controller or SA rig. Generic rigs need compatible clips. To change import settings locally, copy the FBX into `Assets` and adjust that copy in the Import Inspector. Studio's packages point into `libs`, so editing the original there changes the library checkout. [Humanoid Clips assets and import settings](https://github.com/IAFahim/humanoid-clips/tree/main/com.humanoid.clips)

## py · Scrub contacts and shapes in Edit Mode

1. In **Studio > Demos**, search for **Puff Post** and click **Build and open** or **Open**.
2. Turn **Preview** on in Timeline. Scrub to frame 97 to see Finn shrink through the opening. Move **Fold at 76** to 92 and scrub to frame 200. The flag stays down.
3. Undo the edit to deliver the letter, then turn Preview off to restore the authored scene.

Explore [all five Timeline demos and the steps to create a physics clip](https://github.com/IAFahim/studio/blob/main/README.md#five-little-physics-stories). The [Momentum Relay screenshot](https://github.com/IAFahim/studio/releases/download/media/py-relay-editor-v1.png) shows the Scene view, Timeline and clip Inspector together.

## py · Make a body dynamic or static

1. Choose **Studio > Build Py Demo** and press **Play**. The capsules fall, boxes settle and balls roll down the ramp. Click a body in the Game view and check the recorded push count. Choose **Rewind and replay (R)**. Once ticks have replayed, the panel should report that they gave the same bits.
2. Stop Play. Select **Py Demo > Capsules > Capsule 0** in the Hierarchy. Change **Mass** on **Py Body** from `1.5` to `0` and play again. That capsule hangs where it started while the other capsules fall. The Py Demo instantiates the bodies under its root at the start of Play.
3. Restore **Mass** to `1.5` and replay. The capsule falls again. To tune a new body, duplicate one under **Py Demo**, move it clear of the others and adjust **Shape**, **Friction** or **Restitution** in Edit mode. Scale sets its size. If clicks have no effect, make sure **Show Panel** is enabled on **Py Demo** and click a moving body outside the panel. **Rewind and replay (R)** restores the start pose and replays your pushes. Stop and enter Play again for a fresh recording. **Studio > Rebuild Py Demo...** replaces the generated scene, including scene edits.

**Py Body** and **Py Demo** are Studio authoring components. The standalone py package exposes the physics library and optional ECS adapters. A developer integrates game-specific characters, vehicles, joints, contact events or a separate py host. [Studio body authoring](../Assets/Studio/Py/StudioPyBody.cs) · [py Unity integration](https://github.com/IAFahim/py/blob/main/docs/UNITY.md)

![The Py Demo camera shows blue balls rolling down the ramp and green capsules falling from the columns.](images/py-bodies.png)

### Drive a car and tune a jump in an ECS SubScene

1. In **Package Manager > py > Samples**, import **Playground**. The sample needs Entities, Entities Graphics, Input System and URP. Choose **py Playground > Build Scene**. Press Play and focus the Game view. Move with **WASD** and jump with **Space**. Drive the car with the **arrow keys** and use **Right Shift** for the handbrake.
2. Stop Play. Open the sample's `Settings/Player.asset`, note **Jump Speed**, then set it to half its original value. Play again, wait for the character to settle and jump. The character should leave the ground more slowly and reach a lower peak. Set **Jump Speed** back to its original value in Edit mode.
3. Use `Settings/Car.asset` for steering and suspension, `Settings/Controls.inputactions` for input and `Settings/World.asset` for global gravity. Save edits before entering Play. The visible wheels are decorative. Judge steering from the chassis path. If the world does not step, check that just one active **py World Authoring** exists in the loaded SubScenes.

[Playground assets and input](https://github.com/IAFahim/py/tree/main/unity/com.iafahim.py/Samples~/Playground)

## py · Lift crates with a soft grab

1. Choose **Studio > Build Py Grab Demo** and press **Play**. Hold the left mouse button on a crate and drag it. The light crates lift and swing toward the pointer. The heavy crate slides but stays on the floor, and the panel says why: its weight is above the grab's force cap.
2. Stop Play. In the Studio window, open **Studio > Demos > py > Py Grab** and press **Grab settings**. Set **Max Force** and **Stiffness** to `2000`. Press **Play** and drag the heavy crate. It lifts now.
3. Under **Crates**, change a crate's **Mass**, **Size** or **Position**, or add a crate. Press **Put crates back (E)** in Play mode to rebuild the crates from the asset.

## py · Give each surface its own grip

1. Choose **Studio > Build Py Surfaces Demo** and press **Play**. Three lanes of one py mesh hold ice, mud and grass. A wood crate, a rubber crate and a braking car start down each lane at the same speed. The wood crate slides furthest on ice, and the car on ice stops last. The panel lists how far each one went.
2. Stop Play and press **Surface settings** on the Studio window card. Rubber on ice is an entry under **Pairs**. Delete it, then press **Play** or **Launch again (Space)**. The rubber crate now slides on the ice as well.
3. Change a surface's **Friction** or **Tyre Grip**, or add a fourth surface. Every lane is rebuilt from the asset when the demo launches.

## needle-cs · Turn a typed order into an action

1. Open `libs/needle-cs/unity/NeedleDemo` as a separate project in Unity Hub. For the model and optional voice files, run `bash tools/fetch.sh` from `libs/needle-cs`. In the NeedleDemo Editor choose **Tools > Needle > Set Up Demo Files** and select `libs/needle-cs/ref`. The typed demo needs `needle3.cact` in the project's `Assets/StreamingAssets`.
2. Choose **Tools > Needle > Open Playground Scene**. In Edit mode select **NeedleDemoRig** and turn off **Auto Demo** on **Needle Playground Controller** so your command is the first one. Enter Play and wait for the squad controls to become available. Use the preset `move to 10, 8`, or type it and press **Send**. When Needle accepts the order, inspect the call in the HUD and watch the squad approach the waypoint.
3. Stop Play, set **Move Speed** from `7.5` to `0` and repeat the same order. An accepted move still sets the waypoint and the squad stays in place. Restore `7.5` and reenable **Auto Demo** to reset the settings. **Reset Arena** resets squad position, formation and other arena state during Play. If input stays disabled, check the Game view and Console for a missing-model message and confirm **Model File** matches the staged file.

For a spoken line, use the same NeedleDemo project after fetching the voice files. In Package Manager import **Needle Inference > Samples > Speak**, then choose **Tools > Needle > Open Speak Scene**. Select the downloaded `ref` folder if prompted. Press **Play**, type a sentence, choose a voice and press **Speak**. Queue the same line with another voice to hear the difference. **Stop** clears pending lines. The preview in Studio is silent.

To connect existing scene actions in the Inspector, import **Designer Agent**, assign its **Model**, **Tool Set** and **Agent** assets, and use **Add Missing Tool and Argument Bindings** on **Needle Agent**. This keeps existing listeners. Use **Edit > Undo** to revert the added bindings. A developer supplies a new game action if you have no listener for it. The Playground exposes **Min Confidence**, and the Designer Agent exposes **Refuse Below**, for evaluating which calls reach those actions. [Needle Designer Agent sample](https://github.com/IAFahim/needle-cs/tree/master/unity/com.needle.inference/Samples~/DesignerAgent)

The [Windows Unity run](https://github.com/IAFahim/studio/actions/runs/50587885780) sent the same typed order twice with the pinned model. These camera views omit the on-screen controls. The manifest records the speed and squad position for each image.

![At speed zero the squad stays near the middle of the arena at X 0, Z −2 after accepting the order.](images/needle-hold.png)

![At speed 7.5 the squad reaches the upper right of the arena at X 9.994, Z 7.994.](images/needle-move.png)

## inp · Build and tune a combo

Choose **Studio > Build Input Lab**, press **Play**, then focus the Game view. You can also use **Studio > Demos > inp > Input Lab** after **Set Up All Demos**. Start with one fighter. Mint history entries are still available. Gray entries have been used or cleared.

| Try | Keyboard | Gamepad | What to watch |
|---|---|---|---|
| Rising strike | J then K | West then north | Both presses turn gray. |
| Flurry | J three times | West three times | Three quick presses trigger one Flurry. |
| Counter | Hold left Shift and tap K | Hold left shoulder and tap north | The guard must be down first. The on-screen Guard button toggles. |
| Possess another actor | C | Right shoulder | The highlight moves to the second fighter, then the squad. Buffered moves stay behind. |
| Supply a combo | P | D-pad up | Two timed presses play automatically. All selected recipients flash. |
| Clear history | X | D-pad down | Press J, clear, then press K. Heavy fires by itself. |
| Block attacks | B | D-pad left | A countdown appears. Attacks during the block have no effect. |

**Change the timing.** Stop Play. Choose **Moves** on the Studio card. Expand **Checks > Rising strike > Sequence**. Change **Maximum gap in ticks** on the second step from 30 to 4. Play again and press P. The supplied presses are 14 ticks apart, so the final result is now Heavy. Restore 30 to get Rising strike back. Lookback bounds the entire history the check can see.

**Change the group.** Choose **Lab settings** and change **Squad Size** from 100 to 12. Play, press C twice, then P. The grid now has 12 members. Each receives a Light and a Rising strike. The counter shows 24 delivered hits. Choose **Controls** to rebind keyboard and gamepad actions. Setup keeps these assets and all scene edits.

**Use it in a new scene.** Choose **GameObject > inp > Input session**. That creates a local seat and a session with a separate set of starter assets under `Assets/Input Starter`. To limit a check to a Timeline interval, use a positive Window ID on the rule and the same ID on an **Input/Window** clip. The gameplay host binds playback to the listener and consumes signals. See the [Unity setup](https://github.com/IAFahim/inp/blob/main/docs/unity.md) and [Timeline wiring](https://github.com/IAFahim/inp/blob/main/docs/timeline.md).

## Combined gameplay · Scatter a crowd with a button

An input edge on an sv unit fires a Bond rule. The rule starts a tl timeline and the timeline changes the Gi field that followers steer through. The builder wires those parts for you.

1. Choose **Bond > Build Influence Playground with Bond**. This opens `Assets/BondInfluencePlayground/Influence Playground with Bond.unity`. In Play mode, choose **leader** from the HUD's Units list. Click **Run** if the session is paused. Open **Gi > Field Window** and choose **Pull** to see the Leader's field or **Steer** to see the field the followers use.
2. In the Rules box use `When HitButton is pressed, then play_tl Scatter.` Click **Check**, then **Arm rule**. Use **Press JumpButton** for a comparison. Press **Press HitButton** and check the trace for the rule fire. The `Scatter` timeline adds `-32` Aura gain for three seconds, enough to turn the Leader's usual pull into a push. Watch the field change and how followers respond.
3. Stop Play. Open `Assets/BondInfluencePlayground/Bond/Scatter.playable` and change **Gain** on its Aura clip on **Pull the crowd** from `-32` to `0`. Run through the same steps from Play. The rule still fires and the extra push disappears from the field. Restore `-32` and restart Play to reset the whole scene. **Rewind** and **Back** in this playground cover Bond and the timelines. Restart Play to reset the Gi marks and follower positions too.
4. For a variation, change the Aura clip's **Gain** or duration or use the already assigned **Pull Hard** timeline in the rule. **Tl Also Plays** on the Leader in `Bond/Influence Bond Objects` lists the extra timelines, and **Bond Unit** binds that entity to `leader` on the scene's world settings asset. Quote a name with spaces, as in `play_tl "Pull Hard"`.

This playground requires the Bond build with named timelines. If its menu is absent, check Package Manager and the Console for errors resolving the Studio packages. A developer connects a different input source, writes a new follower response, or attaches physics, animation and Needle to this mechanic. [Influence playground designer guide](https://github.com/IAFahim/bond/blob/main/unity/BondPlayground/Assets/BondInfluencePlayground/Designer%20Guide.md)

### Add a relative step to a timeline

In a copy of the Leader's movement timeline, choose **+ > Motion > Step** and **Add Tl Clip** on that track. Set **By** to `(0, 0, -2)`, make **Ease** linear from `(0, 0)` to `(1, 1)` and set **Duration** to one second. Play through the clip. The Leader steps two units along negative Z relative to its movement. A **Move** clip sets an absolute position first. **Step** adds its offset to that path. Replay with **By** set to `(0, 0, 0)` to isolate the original route. Restore the original timeline when finished.

## Push your own prop with a Force clip

This recipe needs the [Force adapter](https://github.com/IAFahim/tl.unity/pull/89) and the Force pack.

1. In a saved URP scene, put a cube at the origin in a SubScene. Create a timeline with **Project > Create > Tl > Timeline**. Select the timeline asset and set **When it ends** to **Stop**. Assign the asset to the cube's **Playable Director** and tick **Play On Awake**.
2. Select the cube and open **Window > Sequencing > Timeline**. Choose **+ > Force > Force**, then right-click that track and choose **Add Tl Clip**. Select the clip. Set **Start** to `0 s`, **Duration** to `2 s`, **Direction** to `(1, 0, 0)` and **Strength** to `2`. In **Falloff**, set the endpoints at time `0` and `1` to value `1` and keep the curve horizontal.
3. Play. In **Window > Entities > Hierarchy**, inspect the cube's **Local Transform**. X reaches about `4 m` and then holds. Stop Play, set **Strength** to `0` and replay. X stays at its initial value. Restore `2` for the baseline. If the track is missing, check `com.tl.pack.force` in Package Manager. If the track exists and the cube stays still, check the Studio `tl.unity` pin, the SubScene, the Director's **Playable** reference and **Play On Awake**.

![In the supplied Force demo the cube stops just past the four-metre line while the camera follows.](images/tl-force.png)

The screenshot uses the packaged **Force Demo** with a shaped falloff and return timeline. The custom constant-strength clip above stops at four metres.

This adapter moves the transform each tick. Game code supplies collision handling when this push must respect obstacles. [Force adapter and checks](https://github.com/IAFahim/tl.unity/pull/89)

## Show live Stats or Bag values on a HUD

Use a UI package with [Stats and Bag views](https://github.com/IAFahim/tl.unity.ui/pull/6) and install the corresponding pack.

1. Use **Tl > Samples > Build Stats Demo** or **Build Inventory Demo** after importing the corresponding sample. Keep a copy of the scene and timeline before editing. In the main scene, choose **GameObject > Tl UI > Screen** and create the screen. Select **Screen** and add **Tl UI > Tl UI Stats View** or **Tl UI > Tl UI Bag View** with **Add Component**. Drag the component into **Data Source** on **Tl UI Panel**. Leave **Show First Found** enabled in this one-entity sample.
2. On **Screen**, choose **Layout** to open UI Builder. Use **To Target** bindings. On the Stats screen bind a Label's **Text** to `Health` with `tl-integer` and a ProgressBar's **Value** to `HealthFraction` with **High Value** `1`. On the Bag screen bind a Label's **Text** to `Coin` with `tl-integer`. Set the root's data source type to `TlUi.Packs.TlUiStats, Tl.Unity.UI.Pack.Stats` or `TlUi.Packs.TlUiBag, Tl.Unity.UI.Pack.Inventory` if UI Builder needs the field names.
3. Play and compare the HUD with the sample readout. The first Stats hit takes health from `100` to `88` at about one second. Set its **Amount** in `Duel.playable` to `0` in Edit mode and replay. Health stays at `100` until the second hit. In Inventory, the `Pickup Coin` marker in `Loot Run.playable` raises **Coin** to `10` at seven seconds. Set that marker's **Count** to `3` and replay for a count of `3`. Restore **Amount** `12` or **Count** `10` when done.
4. If the view component is absent, check its optional pack and the `tl.unity.ui` pin. If the sample's readout changes and your HUD stays blank, confirm the panel's **Data Source**, the binding path and **To Target** mode. Use a scene with one eligible entity for this recipe. Selecting a particular entity in a multi-player scene needs a game-side **Target** assignment.

[Ready views and package requirements](https://github.com/IAFahim/tl.unity.ui/blob/d6a366f935cbe74913f9452ff19752dbf5550fc5/com.tl.unity.ui/README.md#game-data)

## Spawn sv unit templates from a SubScene

Use an sv revision with [template authoring](https://github.com/IAFahim/sv/pull/154) and regenerate older pack sources first.

1. In Package Manager import **sv Unity Adapter v4 > Samples > Hello sv**. In an empty saved scene, make one SubScene. Inside that SubScene add an empty GameObject with **Sv World Authoring**. Set **Pack** to `Hello.Sv` and **Clock** to **Render Frame**. Keep the default capacity for this check.
2. Add two cubes in the same SubScene with **Sv Slot Authoring**. Drag the world object into each cube's **World** field. Set **Template** to `hero` on the first and `knight` on the second. Save and Play. In **Window > Entities > Hierarchy**, inspect both cubes for `SvSlot` and `SvSlotCleanup`. Inspect the world entity's `SvFrame` and confirm **Frame** increases.
3. Stop Play. Change the hero's **Template** to `heroo` and Play again. The Console names the bad template and lists `hero, knight, goblin, dragon`. The mistyped cube has no spawned slot and the knight still has one. Restore `hero` and restart Play to reset.
4. If **Pack** does not list `Hello.Sv`, open **Window > sv > Pack Authoring** after updating the pin, load the imported sample's `Pack` folder and **Regenerate** with namespace `Hello.Sv` into the sample's `Generated` folder. Wait for compilation. Use one **Sv World Authoring** in this ECS world. The spawner supplies the slots and clock. Your game supplies effects to change health or other values.

[Scene-world authoring and test cases](https://github.com/IAFahim/sv/pull/154)

## Existing library images

These images come from the library checkouts. Each caption identifies the sample or test shown. Use the local links after fetching the submodules, or open the pinned images on GitHub.

| Example | What to look for | Image |
|---|---|---|
| **tl.unity Force** | The blue cube moves right between the first and final frame of the dedicated Force sample. | [Local start](../libs/tl.unity/docs/design/phase4/force-demo-start.png), [local end](../libs/tl.unity/docs/design/phase4/force-demo-end.png) · [GitHub start](https://github.com/IAFahim/tl.unity/blob/450ea0cfdb3284493f381133946dc3e1353d370a/docs/design/phase4/force-demo-start.png), [GitHub end](https://github.com/IAFahim/tl.unity/blob/450ea0cfdb3284493f381133946dc3e1353d370a/docs/design/phase4/force-demo-end.png) |
| **tl.unity.ui Animate clip** | In the Hello screen, the Inspector shows **From**, **To**, **Ease** and **Hold** while previewing opacity. **Progress fills** uses the same fields with **Property** set to **Value**. | [Local](../libs/tl.unity.ui/docs/images/unity-clip-and-scrub.png) · [GitHub](https://github.com/IAFahim/tl.unity.ui/blob/9b1ca9dbdcedfaf1365bac0bb8bc48d2abf0af81/docs/images/unity-clip-and-scrub.png) |
| **UI data binding** | The sv Weave notes use a separate tl.unity.ui HUD to show the **Data Source Path** picker listing Health, MaxHealth and HealthFraction. | [Local](../libs/sv/docs/consult/weave-params-ui-builder-picker.png) · [GitHub](https://github.com/IAFahim/sv/blob/0fa09a65fedf8c67bc5faac1337028c6fa862422/docs/consult/weave-params-ui-builder-picker.png) |
| **Gi heatmap** | A GPU test image shows negative, partial and saturated cell values in the heatmap palette. | [Local](../libs/grid-influence/docs/images/gi-heatmap.png) · [GitHub](https://github.com/IAFahim/grid-influence/blob/343cfdc1bd53c67631697a37f6226d6fbc33b6dd/docs/images/gi-heatmap.png) |
| **SA Reactions** | Six frames from the Robot Kyle edition show a ragdoll standing, falling and standing again. The recipe uses the UAL edition. | [Local](../libs/sa-motion/docs/demo/reactions-demo.png) · [GitHub](https://github.com/IAFahim/sa-motion/blob/d40b10e0e6bcacf0adfed15cd3c8cca5ab3a0291/docs/demo/reactions-demo.png) |
| **SA skeletal playback** | Three recorded ECS frames show one Quaternius walk cycle on five body shapes. | [Local](../libs/com.sa.unity/Documentation~/body-shape-walk.png) · [GitHub](https://github.com/IAFahim/com.sa.unity/blob/3e1434eeb6b50129be38765e1e7873364a3fe485/Documentation~/body-shape-walk.png) |
| **Humanoid Clips** | Two frames show the same female mannequin playing two clips in Clip Switcher. | [Local](../libs/humanoid-clips/docs/clip-switcher-gpu.png) · [GitHub](https://github.com/IAFahim/humanoid-clips/blob/f725b973780310160a4543e8eac26c29a43ae3cd/docs/clip-switcher-gpu.png) |

### Capture fresh Studio screenshots

Build the demos with `./s d` on a licensed installation of the pinned Editor. Use Python 3.9 or later and a new output directory outside the checkout. The capture script copies the scenes and local packages into a temporary project, adds an Editor helper and cleans up the project afterward. It uses the default Studio Enter Play Mode settings, honors `STUDIO_UNITY_LOCK` and uses the existing Unity license and package caches.

On **Windows**, run the following in PowerShell with a Direct3D 11 graphics device. The script finds the pinned Editor under Program Files by default. Use `--unity` for a custom path.

```powershell
py -3 eng/capture-designer.py --target scenes "$env:TEMP/studio-scenes"
```

On **Linux**, use a graphics driver that works under Xvfb, `xvfb-run`, `Xvfb`, `xauth` and `libX11.so.6`.

```sh
python3 eng/capture-designer.py --target scenes /tmp/studio-scenes --unity /path/to/Editor/Unity
python3 eng/capture-designer.py /tmp/studio-shots --unity /path/to/Editor/Unity
python3 eng/capture-designer.py --target needle /tmp/needle-shots --unity /path/to/Editor/Unity
```

Each Linux command opens a dedicated Xvfb display.

To reproduce the **Needle** movement comparison, first run `bash tools/fetch.sh` in `libs/needle-cs`. Return to the Studio root. On Windows run `py -3 eng/capture-designer.py --target needle-order "$env:TEMP/needle-order"`. On Linux run `python3 eng/capture-designer.py --target needle-order /tmp/needle-order`. Choose a fresh output path for each run. The launcher checks the model against `tools/ref.lock` and stages only the typed model in an isolated demo. Compare the positions in `manifest.json` with `needle-hold.png` and `needle-move.png`. This check does not exercise the microphone or the optional voice models.

The **scenes** command uses a graphics-enabled batch Editor. It runs Showcase, Motion Matching, Bond Lego, Py Demo and Clip Switcher in Play mode. It waits for scene streaming, reads the Game camera and combines the live UI Toolkit panel when available. Check the actual graphics API and renderer in `manifest.json` along with the camera, UI status and elapsed game time. The Linux scene capture requests OpenGL Core and one job worker. This combination produced readable labels under Xvfb after earlier batch runs lost letters. These settings affect only that screenshot command. Use the normal test commands for benchmarks. A queue branch starting with `unity-queue/linux/render-` or `unity-queue/windows/render-` requests this capture in the `scenes` artifact folder.

The two interactive commands require a runner account that has completed Editor setup, including review of the Editor Software Terms. The installer can check with `unity terms status`. If Unity opens a consent dialog, leave it to the person installing the Editor.

For the Studio desktop capture, `manifest.json` lists the Walk Program, Motion clip, UI clip and Gi Crowd Profile Inspectors and the Showcase, Bond Lego, py and Clip Switcher Game views. Each completed row has a matching PNG. Use `editor.log` and `launcher.log` to diagnose a nonzero exit. A timed-out or missing capture is a failure. Review the frames before publishing. The capture rejects flat frames and the launcher checks the PNG size, structure and pixel rows, and a visual review confirms the Inspector fields or Game view are legible. The Needle command opens an isolated NeedleDemo project and captures the controller on NeedleDemoRig in Edit mode. It excludes models and StreamingAssets, so this screenshot cannot verify inference or voice commands. A Linux queue branch whose final name starts with `capture-` runs both capture commands. The Studio view requires a successful demo build. Find the images in the `screenshots` and `needle` folders of that run's artifact.

## Source checks

The steps and expected comparisons use the sample builders, authored defaults, Inspector and HUD code and test assertions below. A Unity run of the full guide is pending.

| Where to check | What it covers |
|---|---|
| `MotionDemoTests.cs` and `HelloTlBuilder.cs` | Motion scale checkpoints and teleport clip defaults |
| `BasicsTests.cs` and `HelloSvTests.cs` | UI progress and default sv health and shield |
| `GiSenseTests.cs` and `BondInfluenceBondTests.cs` | Sensed gradients and the Leader, rule and scatter asset wiring |
| `ClipSwitcherTests.cs`, `StudioWalkProgramTests.cs` and `RigAuthoringEditor.cs` | Clip changes, walk program timing and rig controls |
| `StudioPyDemoTests.cs` and `NeedlePlaygroundController.cs` | Physics replay digests, and Needle movement, model loading and confidence controls |
