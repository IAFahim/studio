# Animation Studio

Choose **Studio > Demos > Set Up All Demos**. Under **com.sa.unity**, press **Play** on **Showcase and Crowd**. On Android open **SA ›** and choose **Animation Studio**. **Tour** walks through all four pages in about 16 seconds. Tap a control to take over. **Pause**, **Slow** and **Reset** apply to the current page.

The card keeps the published recording of the original sample. Choose **Open sample** to inspect that version, including its editable crowd spawner. The interactive stage uses a separate scene, a Cast SubScene, and settings in `Assets/Samples/Studio Animation`.

## Things to try

| Page | Try it | What to watch |
| --- | --- | --- |
| Crowd | Choose **1k**, **Fit all**, then **Auto**. Try **Detail +** and repeat. | Each live actor has its own phase. The comparison keeps the faster engine and displays both frame rates. Look at the visible count, the number of live poses, geometry and the graphics API before comparing runs. |
| Motion | Drag between Walk and Jog, then toggle **Talk** and **Mirror**. Trigger **Punch**, **Cast** and **Hit**. | Four gaits blend at the weights on screen. The upper-body mask leaves the gait running. Compare transitions with and without inertia, then try Dance. |
| IK | Drag outside the controls. Toggle **Look** and **Reach** separately. Choose **Inspect**, then **Move step**. | Look-at and two-bone IK follow the same target. The right foot follows a physical support while the other stays on the floor. Drag the height slider to hold a level. Toggle **Plant feet** to see the uncorrected pose. |
| Shape | Choose **.saclip** for the dance. Pause, adjust **Left leg**, then **Both legs**. Switch to **Side view** and shorten the right arm. | **Left leg** adjusts the left side relative to **Both legs**. Each label shows the requested length relative to the original. **Restore neutral** centres all sliders. **Idle**, **Walk** and **Jog** switch back to authored clips. |

### Bring your own baked motion

1. Choose **Studio > Build Animation Studio**. The first build converts the mannequin's dance to `Assets/Samples/Studio Animation/Dance.saclip`. The clip works offline. Try it on **Shape** or wait for the last stop on the tour.
2. For another motion, drag a compatible humanoid `.saclip` into Assets. You can also select a character with an Animator and one of its animation clips, then choose **Assets > SA > Convert to .saclip**.
3. Assign the imported clip to **Baked Clip** in `Stage.asset`. Press **Play**, choose **Shape**, then **.saclip**. A rejected file leaves the previous motion playing. Switch clips, leave the page or reset to release the extra playback slot.

The builder preserves an assigned clip and reuses an existing dance file. An older two-channel Shape definition keeps the original leg and arm controls. The separate left-leg adjustment needs channel 3 on the stock profile.

## What a crowd number means

The count excludes the foreground mannequin. **Fit all** frames the formation. **Front row** and **Close up** cull actors outside the camera frustum. The counters show how much work remains after culling. Vertex counts cover the submitted crowd geometry for one pass. Shadows add work.

| Engine | What runs for the crowd |
| --- | --- |
| GPU | SA evaluates each visible rig's animation and hierarchy on the GPU. |
| CPU | Burst samples the clips and composes every visible rig on the CPU. Skinning and drawing still use the GPU. |
| Auto | With playback running, compares GPU then CPU at the same layout and mesh detail. After warmup, each engine gets three windows of at least 0.75 seconds. It chooses the higher average FPS for this view. Changing the workload clears the result. |
| Shared | Up to 64 live rigs by default. Spatial phase offsets distribute their poses across the formation. Each mesh level reuses the deformed vertices for its active poses. |
| Cached | Burst samples five loops once. Each actor has its own clock, speed and phase. The GPU interpolates neighbouring samples of a single loop per actor. Dance switches all actors to that loop. The crowd evaluates zero live skeletons in this mode. |

Automatic detail uses projected height. Below 32 pixels by default, shared and cached playback can draw animated cards from an atlas. **3D only** keeps meshes at a distance. **Detail +** selects a higher level within the configured budget. With the stock model and an eight-million-vertex budget, Fit all uses 29,876 vertices each at 100, 3,307 at 1,000, and 1,404 at 5,000. It is disabled when the available budget cannot improve the lowest level. Only the 3D characters cast shadows.

The mobile independent limit defaults to 1,000. Choosing a larger size while an independent engine is running returns to Shared. On desktop, select the size first, then explicitly choose a live engine. The desktop limit defaults to 60,000. The graphics buffer limit and a conservative estimate of memory use can lower it. Large tests can consume hundreds of megabytes and run slowly. A card, a mesh with shared animation and a separately evaluated rig have different costs.

The stage needs compute shaders, instancing, the SA runtime, and supported stage shaders for the crowd. It checks its compute kernels before use. The deformation kernel reads the active bone matrices directly and packs each skinned vertex and lighting value into eight bytes. The stage reports which graphics API Unity selected.

## Measured Android frame rates

With all 1,000 compact meshes in view, live Burst playback was about 2.5 times as fast as live GPU playback on this phone. At 60,000 meshes both reuse modes reached the same rate. Changing those actors to cards cut the submitted geometry from 12 million vertices to 240,000 and removed their shadow passes.

| Visible actors | Per actor | Burst CPU | Live GPU | Shared | Cached |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 100 | 29,876 vertices | 12.5 | 12.0 | 16.7 | 27.4 |
| 1,000 | 3,307 vertices | 10.6 | 7.8 | 26.6 | 31.0 |
| 1,000 | 200 vertices | 45.5 | 18.0 | 60.0 | 60.0 |
| 5,000 | 1,404 vertices | — | — | — | 19.1 |
| 5,000 | 200 vertices | — | — | — | 60.0 |
| 10,000 | 200 vertices | — | — | — | 50.3 |
| 60,000 | 200 vertices | — | — | 13.3 | 13.3 |
| 60,000 | animated card | — | — | 60.0 | 60.0 |

These are median fps on one Adreno 610 with Vulkan, portrait 720 × 1570, using a Checked ARM64 development player built with Unity 7000.0.0a23. The target was 60 fps. Dashes mark unmeasured combinations. Shared used 64 live poses. Cached used 161 precomputed samples. Both live columns used one rig per actor.

To reproduce, select **Fit all**, leave shadows enabled, turn off capture and choose the engine explicitly. Use **Detail +** for the higher vertex counts or **3D only** for the 200-vertex meshes. Verify `SA CROWD` in the app log before comparing. For each launch, discard the first `PHONE Showcase fps` reading and take the median of the next three 3-second windows. For the 1,000 compact live rigs, pool three launches per engine. Exclude launches interrupted by Android. Auto runs a shorter comparison for the current view. [Android commands](android-playtest.md#animation-studio-on-the-phone).

## Measured desktop frame rates

At 1,000 visible actors the faster live engine changed with mesh detail. The GPU led on compact meshes, while Burst led on the 3,307-vertex meshes. Run **Auto** again after changing the view or detail level.

| Actors | Vertices each | Burst CPU | Live GPU | Shared | Cached |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 100 | 29,876 | 67.7 | 67.3 | 74.3 | 79.7 |
| 1,000 | 3,307 | 86.9 | 73.5 | 137.3 | 130.0 |
| 1,000 | 200 | 180.2 | 263.3 | 388.6 | 422.5 |
| 5,000 | 1,404 | 35.3 | 39.6 | 77.9 | 73.9 |
| 5,000 | 200 | 36.8 | 81.3 | 213.5 | 296.4 |
| 10,000 | 200 | 19.3 | 47.4 | 207.3 | 209.1 |
| 60,000 | 200 | 3.1 | 8.9 | 52.3 | 52.2 |
| 60,000 | Card | — | — | 334.0 | 338.5 |

The table shows median fps from three windows of at least three seconds after warmup on [the measured revision](https://github.com/IAFahim/studio/pull/33#issuecomment-7894329937). The Linux Editor used Unity 7000.0.0a22, Intel integrated graphics, Vulkan, 1280 × 720 offscreen, two job workers and a 2.5-core CPU quota. **Fit all** kept all actors in view. Shadows were on for meshes. The Editor had no display refresh cap. Compare engines within a device. The results measure this sample only.

## The other animation scenes

| Scene | Try it |
| --- | --- |
| Clip Switcher | Choose a clip, pause and scrub **Position**. Change the blend time. Press **Play timeline** to return to the authored sequence. |
| Motion Matching Demo | Select a gait and watch the matched frame and contact weights. Try **Lock**, **Warp left**, **Centre** and **Warp right**. **Auto** resumes the Walk Program. |
| Reactions Demo | Compare the inertial and active ragdoll characters. Trigger a shove, frontal hit, head hit or knockdown. Toggle automatic hits and leave the scene during recovery. |

Existing Motion Matching scenes retain their generated prefab. Choose **Studio > Enable Motion Matching Foot Lock** to update this demo's rig, foot locking and controls. The command saves the prefab and scene. It preserves the Walk Program, Motion Database and custom thresholds. For the supplied mannequin it raises the stock contact threshold from 0.35 to 0.55 m/s. The slowest sampled left foot on the walking clip was about 0.40 m/s. Expect both feet locked at rest, alternating contacts while walking, and gaps at speed.

## Authoring and coverage

- **Studio > Build Animation Studio** generates the stage when missing. In `Stage.asset`, tune spacing, sizes, detail thresholds, geometry budget, transitions, pose sharing, cache rate and camera. The cast references the supplied clips, upper-body mask and rig. Keep those references consistent when authoring replacements. `Studio Target Settings.asset` controls the gaze target, pole, step dimensions and travel time. The collider is baked into the SubScene.
- [SA](https://github.com/IAFahim/com.sa.unity) supplies playback, skinning, blending, mirroring and Shape. Both playback and Shape use the same Humanoid Avatar calibration. Keep authored definitions. If a definition was baked for a different rig, regenerate it for the current target and rebake the SubScene.
- [SA Motion](https://github.com/IAFahim/sa-motion) supplies the bridge, IK, Timeline, Layers, contact solver and Reactions. [Humanoid Clips](https://github.com/IAFahim/humanoid-clips) supplies the models and clips. Several packages work together in one scene. A package does not need a separate card for every API.
- [SA Inbetween](https://github.com/IAFahim/sa-inbetween) supplies clip conversion, import, playback and the Timeline bridges. The sample converts an existing performance. Generating new transitions requires separate authoring tools and a model. Studio leaves the installer and weights out.
- The [Shape Workshop](https://github.com/IAFahim/sa-demo) demonstrates asymmetric stretching with another rig. Studio uses the Humanoid Clips mannequin. [Animation Showcase](https://github.com/IAFahim/sa-animation-showcase) hosts recorded comparisons.

For reproducible Android runs, see [Android playtest](android-playtest.md). Record the graphics API, device, orientation, resolution, visible count, mode, pose count, vertices and shadow setting. Compare sustained frames after warmup with capture off.
