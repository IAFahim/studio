# SA in Studio

Run **Studio > Demos > Set Up All Demos** in a checkout with the submodules initialized. The three packages that publish samples provide three scenes. Studio builds the fourth. Installation alone does not put every feature in the demo list.

| Demo | What to look for | How it works |
| --- | --- | --- |
| Showcase and Crowd | Watch the foreground character turn its head while a wave moves through 100 characters. | The hero uses CPU bones. The surrounding GPU rigs use a smaller mesh, the same skeleton and two material slots. The clips blend locomotion and a masked gesture. |
| Clip Switcher | Select an individual clip, then choose **Play timeline** to resume the sequence. | `com.sa.unity.tl` connects animation playback to the timeline. |
| Reactions | Compare the character responding to hits with the character blending between gaits. | Reactions creates a physics box from the visible floor when play starts. The inertial rig enables foot IK. The ragdoll has its own physical response. |
| Motion Matching | Watch the bars under **Left foot** and **Right foot** while the walk program cycles between standing, walking, jogging and sprinting. | Each bar shows the current anchor weight. The layered character uses CPU bones for two-bone IK. Foot locking holds a planted foot through the contact interval. |

**Existing Motion Matching scenes** keep their generated prefab when setup runs again. Choose **Studio > Enable Motion Matching Foot Lock** to update this demo's rig, turn on foot locking and add indicators to its camera. The command saves the prefab and the scene. The Walk Program and Motion Database assets retain their settings. For the supplied mannequin, the command raises the default speed threshold for detecting contact from 0.35 to 0.55 m/s. The slowest left-foot sample in the Walk clip was about 0.40 m/s. Custom contact thresholds are kept. Expect both bars when standing, alternating bars when walking, and gaps during faster gaits.

## Where the features come from

- [com.sa.unity](https://github.com/IAFahim/com.sa.unity) provides playback, authoring, skinning and the Shape code. [Humanoid Clips](https://github.com/IAFahim/humanoid-clips) supplies the mannequin and motion packs.
- [sa-motion](https://github.com/IAFahim/sa-motion) supplies the motion bridge, IK, Layers, Reactions and Timeline packages. The bridge, IK and Layers do not declare independent samples in the pinned packages. They are used through the scenes above.
- [SA Shape Workshop](https://github.com/IAFahim/sa-demo) is a separate Unity project with proportion sliders. Studio has no equivalent controls. [sa-inbetween](https://github.com/IAFahim/sa-inbetween) generates motion between poses offline and has its own clip workflow. It is outside the Studio manifest. [Animation Showcase](https://github.com/IAFahim/sa-animation-showcase) publishes recorded comparisons and parity reports.

SA's look-at targets, reach constraints, timeline-driven warping and pose recovery need their own authored targets or tracks for a clear demonstration. The current four scenes do not exercise every combination. For performance comparisons record the device, graphics API, camera, resolution, character count, mesh complexity and shadows, then compare the same workload after startup. A pose-only measurement and a rendered crowd answer different questions.
