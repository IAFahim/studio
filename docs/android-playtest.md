# Android demo player

Set up all demos in Studio first. Install Android Build Support with the SDK, NDK and OpenJDK for the project’s Unity Editor. In a dedicated checkout, run the Editor in batch mode with `-buildTarget Android -executeMethod Phone.Editor.PhoneBuild.Android -quit`. On a shared machine use its Unity lock. The generated scene stays out of version control.

The build writes `Builds/studio.apk` and prints one `PHONE_SCENE` line per scene. The ARM64 development player uses the Checked variant because the Gi samples draw fields under `UNITY_ENABLE_CHECKS`. The builder restores the previous app ID, backend, architectures and managed code variant. The Studio playtest activity can display over the lock screen. Use this build only for development.

Install with `adb install -r Builds/studio.apk`. Launching the app normally opens Studio Showcase. To open a particular demo, substitute its index from the build log.

```sh
adb shell am start -S -n com.iafahim.studiophone/com.unity3d.player.UnityPlayerGameActivity --ei scene 1
```

Rotate during play and check that the world remains in view, the panel fits and repeated rotations return to the original framing. The player uses native URP render scale. It keeps the vertical framing of the single mannequin and fits wider demos horizontally on narrow displays.

Add `--ez capture true` to request one portrait and one landscape capture. The app saves its rendered frames as `demo-1-Portrait.png` and `demo-1-LandscapeLeft.png` in its own persistent data directory and reports each file with a `PHONE saved` log line. Check both files and the app’s errors. A launch or an FPS line alone does not prove the scene rendered.
