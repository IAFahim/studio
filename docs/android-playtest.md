# Android demo player

Set up all demos in Studio first. Install Android Build Support with the SDK, NDK and OpenJDK for the project’s Unity Editor. In a dedicated checkout, run the Editor in batch mode with `-buildTarget Android -executeMethod Phone.Editor.PhoneBuild.Android -quit`. On a shared machine use its Unity lock. The generated scene stays out of version control.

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

The first command restarts just the test app once per demo, follows its process log and fetches its own PNGs. It checks the selected scene, orientation, errors and opacity in the right third of the frame. This catches a rotation failure where the texture has the right dimensions but only the original portrait width renders. The Android builder disables Vulkan pre-transform for this APK and restores the project setting afterward. Check the images by eye as well. A fully opaque sky passes the opacity check even if all the characters are missing.

Append scene indices to check a subset. Use `--offline` to recheck saved evidence. The `--reverse` option requests a second portrait and the opposite landscape orientation. The second portrait replaces the first. Logs include the graphics API, compute support, camera viewport and short frame-rate samples. Capturing a frame stalls rendering. Measure sustained performance without capture mode and discard the first sample.

## Crowd performance

Studio demo setup and the Android builder generate a separate prefab for the background characters in the SA Showcase. The original foreground hero keeps its mesh. For this fixed camera, the builder generates four lower levels of detail, picks the smallest one and copies only its referenced vertices and skin weights. This bounds work in the main and shadow passes on every platform. The mesh is for background use. Keep the original for close views. The default sample retains its 100 characters, bones, clips and shadows. The builder only assigns the variant to the stock spawner. Custom prefab assignments are left alone. To compare the full-detail mesh, assign the original Showcase Character prefab to Crowd in the Showcase Characters SubScene before running the demo. The generated files live beside the imported sample and stay out of version control.

Timeline Crowd is a different workload. The phone player starts on the demo's 1k setting. Its 1k, 10k and 100k controls remain available. To start on the original workload, append `--ei dancers 10000` to the launch command.

The Android launcher requests 60 fps. Check the actual rate in the player log. Vulkan is the tested path. A compute-capable graphics device is required. A forced OpenGL ES 3.0 test may show just the floor. Check [animation demo coverage](sa-demos.md) for the other SA scenes.
