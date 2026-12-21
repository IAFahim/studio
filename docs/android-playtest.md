# Android demo player

Set up all demos in Studio first. Install Android Build Support with the SDK, NDK and OpenJDK for the project’s Unity Editor. In a dedicated checkout, run the Editor in batch mode with `-buildTarget Android -executeMethod Phone.Editor.PhoneBuild.Android -quit`. On a shared machine use its Unity lock. The generated scene stays out of version control.

On a memory-limited Linux machine, export `BEE_BUILD_THREADS=1` before launching the Editor. This runs Bee tasks one at a time. On the test machine, `-job-worker-count 2` alone left 32 Bee workers active. Two Bee workers allowed Burst compilation and native linking to overlap. Check the new `Library/Bee/backend*.traceevents` files for worker IDs. The single-worker ARM64 build showed only `tid` 1 for worker events and `tid` 0 for the driver.

Bee controls scheduling. The tools it starts can still use multiple threads. For the measured Linux build we also set `DOTNET_PROCESSOR_COUNT=2`, limited Gradle to two workers and disabled parallel Gradle projects. The build group peaked at 10.25 GiB with swap disabled. Allow extra memory for a cold build, the desktop and other applications.

The build writes `Builds/studio.apk` and prints one `PHONE_SCENE` line per scene. The ARM64 development player uses the Checked variant because the Gi samples draw fields under `UNITY_ENABLE_CHECKS`. The builder restores the previous app ID, backend, architectures and managed code variant. The Studio playtest activity can display over the lock screen. Use this build only for development.

Install with `adb install -r Builds/studio.apk`. Launching the app normally opens Studio Showcase. To open a particular demo, substitute its index from the build log.

```sh
adb shell am start -S -n com.iafahim.studiophone/com.unity3d.player.UnityPlayerGameActivity --ei scene 1
```

Rotate during play and check that the world remains in view, the panel fits and repeated rotations return to the original framing. The player uses native URP render scale. It keeps the vertical framing of the single mannequin and fits wider demos horizontally on narrow displays.

Add `--ez capture true` to request one portrait and one landscape capture. The app saves its rendered frames as `demo-1-Portrait.png` and `demo-1-LandscapeLeft.png` in its own persistent data directory and reports each file with a `PHONE saved` log line. Check both files and the app’s errors. A launch or an FPS line alone does not prove the scene rendered.

## Check the whole build

When a streamed install fails, try `adb install --no-streaming -r Builds/studio.apk`. Keep the log from this specific build. With Python 3, ImageMagick 7 and ADB available, run from the repository root with one connected device.

```sh
python3 eng/phone/playtest.py Logs/android.log Builds/shots Builds/logs
python3 eng/phone/playtest.py Logs/android.log Builds/shots Builds/logs --offline
python3 eng/phone/playtest.py Logs/android.log Builds/shots Builds/logs 1 --reverse
```

The first command restarts just the test app for each demo, follows its process log and fetches its own PNGs. It leaves a two-second gap between stopping Studio and opening the next scene. If a low-memory notification and a stop interrupt startup before any scene opens, it saves the log and retries once. App errors and missing captures still fail the check. It checks the selected scene, the order of rotations, app errors and each image’s dimensions against the app log.

The rotation check looks for transparency on the right and for an opaque blank half. It measures grayscale variation across the right half, excluding the top and bottom 10% so the corner controls and development watermark cannot pass the check on their own. A standard deviation under one 8-bit gray level fails. A rotation can produce a full-size image while only the original portrait width renders. The Android builder disables Vulkan pre-transform for this APK and restores the project setting afterward. Inspect the images too. A detailed background can pass even if the characters are missing.

Append scene indices to check a subset. Use `--offline` to recheck saved evidence. The `--reverse` option requests a second portrait and the opposite landscape orientation. The second portrait replaces the first. Logs include the graphics API, compute support, camera viewport and short frame-rate samples. Capturing a frame stalls rendering. Measure sustained performance without capture mode and discard the first sample.

Basics and HUD use Unity 7’s `PanelRenderer`. The launcher centres each panel when its visual tree loads. The verifier checks the bright content against the dark background in both orientations, excluding the bottom 5% for the development watermark. The content must span at least 30% of the short screen edge in both dimensions, with its centre within 12% of each screen dimension from the midpoint.

## Grid Influence on the phone

**Crowd**, **Territory**, **Stealth** and **Read** show the field at cell resolution. This applies while the sample is open. The previous drawing setting is restored when the camera leaves the scene. Other scenes keep their own drawing budget.

- In **Territory**, compare the red and blue banner totals. White markers belong to the border. Use **Pause a source** to stop one emitter, then cycle through the others. The previous one resumes on each tap. **Restore all** returns to the original field.
- In **Stealth**, hold the screen where the yellow player should move. Aim farther away to run and make noise. Guards turn red when alerted. Release to stop.
- In **Read**, yellow motes sample a positive value. The counter reports how many of the moving probes are in range.

The build log lists the affected scene numbers on the `PHONE_FIELDS` line. The playtest checks the active scene's `PHONE field` report in addition to its images. Read, Stealth and Territory also require visible markers. A capture with only the heatmap cannot pass those three checks.

## Animation Studio on the phone

Open **SA ›** on Studio Showcase or one of the four animation scenes. **Play tour** opens Animation Studio, Clip Switcher,
Motion Matching and Reactions, revisits Animation Studio and returns to Studio Showcase. The shorter **Tour** inside Animation
Studio runs all four pages. Touch a control to take over. The separate Speak project has its own player.

The current stock setup uses scene 19 for Animation Studio, 20 for Clip Switcher, 26 for Motion Matching, 28 for Reactions,
29 for Studio Showcase, 30 for Hello sv, 31 for Arena and 32 for Input Lab. Studio orders the sample packages by
the manifest’s `testables` list so that Package Manager can alphabetize `dependencies` without renumbering the demos.
Use the indices from the actual build log if the catalog changes.

In **Input Lab**, tap **Light** then **Heavy** for Rising strike. Press **Switch** twice to take control of the squad,
then **Show combo**. Check that the attack reaches every listener. **Clear** empties the buffered input.

To measure CPU and GPU on the same live workload, run the following. `SA comparison` in the app log records both readings,
the number of visible independent rigs and the submitted vertices. `PHONE Showcase fps` counts three-second windows.
Let the app settle before taking readings. Screen capture and rotation disturb frame timing.

```sh
adb shell am start -S -W -n com.iafahim.studiophone/com.unity3d.player.UnityPlayerGameActivity --ei scene 19 --ei actors 1000 --ez compare true
```

| Extra | Effect |
| --- | --- |
| `--ei actors 1000` | Fit all. Stock sizes are 100, 1000, 5000, 10000 and 60000. |
| `--ei view 0` | Fit all. Use 1 for Front row and 2 for Close up. |
| `--ez individual true` or `--ez burst true` | Independent live GPU or CPU animation within the mobile limit. |
| `--ez cached true` | Independently timed loops from cached clip frames. Omit playback flags for shared live rigs. |
| `--ez geometry true` | Use meshes for distant actors. |
| `--ez detail true` | Request higher mesh detail within the vertex budget. |
| `--ez noshadows true` or `--ez dance true` | Disable shadows or switch to the dance loop. |
| `--ei page 1` | Motion. Use 2 for IK or 3 for Shape. Add `--ez posed true` to exercise Motion or Shape. |
| `--ei page 2 --ez feet true --ez movestep true` | Inspect the planted foot on a moving collider. |
| `--ez tour true --ez capture true` | Check the scene transitions in one app process, taking portrait and landscape frames in each scene. The second visit to scene 19 replaces its first files. |

For mesh detail, engine selection and what each counter measures, see [Animation Studio](sa-demos.md).

## Original sample performance

Studio setup and the Android builder also prepare the original sample available through **Open sample**. Its background characters use a separate prefab. The original foreground hero keeps its mesh. For this fixed camera, the builder generates four lower levels of detail, picks the smallest one and copies only its referenced vertices and skin weights. This bounds work in the main and shadow passes on every platform. The mesh is for background use. Keep the original for close views. The default sample retains its 100 characters, bones, clips and shadows. The builder only assigns the variant to the stock spawner. Custom prefab assignments are left alone. To compare the full-detail mesh, assign the original Showcase Character prefab to Crowd in the Showcase Characters SubScene before running the demo. The generated files live beside the imported sample and stay out of version control.

Timeline Crowd is a different workload. The phone player starts on the demo's 1k setting. Its 1k, 10k and 100k controls remain available. To start on the original workload, append `--ei dancers 10000` to the launch command.

The Android launcher requests 60 fps. Check the actual rate in the player log. Vulkan is the tested path. A compute-capable graphics device is required. A forced OpenGL ES 3.0 test may show just the floor. Check [animation demo coverage](sa-demos.md) for the other SA scenes.
