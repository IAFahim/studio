# Scrub physics in Unity Timeline

Choose **Studio > Demos**, search for **Puff Post** and click **Build and open**. For an existing scene, click **Open**. The builder opens the editable SubScene, selects Finn and opens his Timeline. Keep Unity in Edit Mode.

1. Turn on **Preview** in Timeline. Drag the playhead to frame **97**. Finn fits between the rollers because the **Shape** clip changes his radius from 0.72 m to 0.31 m.
2. Move the start of **Fold at 76** to **92**, keeping its 48-frame length. Scrub to **200**. The courier lands in the return tray. The flag stays down.
3. Undo that edit and scrub to **200** again. Finn reaches the bell, which starts a separate Timeline that raises the flag. Scrub back through frame **76** to watch the original artwork return.
4. Turn Preview off to restore the authored transforms. Use **Play** to check the streamed ECS scene. Changes made to clips are edits to their Timeline assets and persist when preview stops.

| Fold on time | Fold late |
|---|---|
| ![Delivery flag raised on the far pier](https://github.com/IAFahim/studio/releases/download/media/py-post-delivery-v1.png) | ![Courier in the return tray](https://github.com/IAFahim/studio/releases/download/media/py-post-miss-v1.png) |

## Try the five scenes

Frame numbers start at zero and use 60 frames per second. The first completed physics step corresponds to frame zero. Each scene has its own copy of the settings, artwork and Timeline assets under Assets.

| Find in Studio | Change in Timeline | What to watch |
|---|---|---|
| [Momentum Relay](https://github.com/IAFahim/studio/releases/download/media/py-relay-editor-v1.png) | Delay **Push**. Or add **Velocity Change** at frame 86 with a Y value of 4. | The trigger launches the ball, the gate drops and the arc changes. Compare [before](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-before-v1.png) and [after](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-added-v1.png) at frame 99. |
| [Clockwork Cascade](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-editor-v1.png) | Lower the upper hinge limit from 41° to 20°. | The shorter swing misses the tiles. Compare [41°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-limits-v1.png) and [20°](https://github.com/IAFahim/studio/releases/download/media/py-clockwork-short-v1.png). |
| [Slalom Lab](https://github.com/IAFahim/studio/releases/download/media/py-slalom-editor-v1.png) | Change **Brake** pressure from 0.96 to 0.24. | At frame 299 the car [overshoots](https://github.com/IAFahim/studio/releases/download/media/py-slalom-overshoot-v1.png) the [original stop](https://github.com/IAFahim/studio/releases/download/media/py-slalom-park-v1.png). |
| [Switchback](https://github.com/IAFahim/studio/releases/download/media/py-switchback-editor-v1.png) | Move **Board at 44** to frame 22. | At 85 the runner [misses the ferry](https://github.com/IAFahim/studio/releases/download/media/py-switchback-early-v1.png). Restore the jump and mute **Crouch** to test the shutter. |
| [Puff Post](https://github.com/IAFahim/studio/releases/download/media/py-post-slot-v1.png) | Move **Fold at 76** to frame 92. | The fan starts lift on entry and stops it on exit. A late fold misses the opening. |

## Make your own interaction

1. Open a SubScene for editing. Select a primitive or a configured **Py Body**, **Character** or **Vehicle**. Choose **Studio > py > Create Physics Timeline** and save a new Timeline. For controller actors, assign their profiles first. The setup creates missing physics settings and a starter track. Keep the actors under one stationary **Py Timeline Scene** root.
2. Open **Studio > py > Physics Blocks**. Pick the actor, position the playhead, choose a compatible block and set the length in ticks. Click **Add** and tune the selected clip in the Inspector. For a precise start, clear **At playhead** and type a tick. The panel explains locked tracks, disabled abilities and overlapping clips.
3. To change collision geometry, choose **Shape > New preset…**. Copy the original or another slot, set the dimensions and save a new Body asset. The new slot is selected. Add the clip and scrub across both ends. Slot 0 uses the original. Undoing a slot assignment keeps the saved asset. **Edit asset** changes every actor using that asset.
4. To switch artwork too, assign separate child objects in **Timeline Presets > Shape artwork**. Use the original in slot 0 and the alternative in the matching slot. Give each part an active Mesh Renderer with one mesh and one material. Keep physics actors outside artwork children. Empty artwork slots use the original. The collider can change independently of the model.
5. To make a field, add a **Contact Cue** with a sensor. Register the lift Timeline in the moving actor’s **Also Plays** list. Use **Enter → Start** and **Exit → Stop**, both targeting **Other**. Add a **Signal** rule if another system needs notification. The signal belongs to the completed contact tick. Starts and stops apply on the next tick. See the [wind-zone recipe](../Packages/com.iafahim.py.timeline/Server~/README.md#make-a-wind-zone).

![The Physics Blocks chooser over the editable Momentum Relay scene](https://github.com/IAFahim/studio/releases/download/media/py-relay-blocks-v1.png)

## What the blocks control

| Actor | Blocks |
|---|---|
| Dynamic body | Impulse, angular impulse, velocity change, force, torque, gravity and damping |
| Kinematic body | Move and rotate, including curves and a held final pose |
| Collision | Collider, shape, surface, layers and collision response |
| Joint | Enable or release, motor, servo, limits and reset |
| Vehicle | Acceleration, steering, brake and handbrake |
| Character | Movement and jump |
| Platformer | Look, hold jump, interact, crouch, dash, roll and toggle flight |

**Collider** switches geometry, material and filtering together. **Shape**, **Surface** and **Layers** change those parts individually. A platformer needs the relevant ability enabled in its profile. Use hinge angles in degrees and slider distances in metres.

## Keep scrubbing responsive

Select **Py Timeline Scene**. Start with **History MiB** at 8 and **Seek Milliseconds** at 5. The first setting budgets cached poses and frame statistics. It excludes the physics world, Unity assets and GPU memory. Increase it for longer reverse scrubs. The second setting limits catch-up work per Editor update. A simulation tick always finishes. The initial bake, rebuilding after an edit, rendering and a single long tick can exceed that budget.

Returning to a cached frame reuses its poses. Scrubbing outside retained history replays the simulation. A newer seek replaces pending work. Disable **Show Shapes**, **Show Trajectory** or **Show Readout** individually if drawing a large scene gets expensive. After fixing a missing asset, use **Retry preview**.

## Run the same clips without Unity

Use **Export Physics Timeline…** on **Py Timeline Scene** and keep the resulting `.tlib` and `.pyrig` together. Follow the [.NET handoff](../Packages/com.iafahim.py.timeline/Server~/README.md) to step the scene or replay a trace. This export runs the supported physics blocks and bindings. It cannot execute arbitrary Unity scripts or render meshes.

The [server tests](../Packages/com.iafahim.py.timeline/ServerTests~/README.md) cover checkpoints, delayed input, revision order, loss and four-client reconciliation. A game host still owns transport, peer authentication and input permissions. Local UDP loopback tests do not establish internet latency, service capacity or cross-architecture determinism.
