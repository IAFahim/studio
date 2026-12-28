# Py Timeline JSON

You can replay an ordinary GameObject scene or a baked physics rig. Both use the standalone Py simulation.

## Scene World

Select a **Scene World** with one active Timeline director in Edit Mode. To choose among several, select one director on its own child GameObject. Use **Studio > py > Export Scene World JSON...** and choose an empty folder outside Assets. With Studio Authoring installed, choose **Py Scene World** in the shared export window. The package ID for this action is `com.iafahim.py.timeline.scene`. It works without Entities.

Version 1 of `py.scene.json` stores the project's logical ticks per second, duration in ticks and the ordered body and track lists. Each actor has a unique relative path, pose in world space, role, dimensions, mass and local preset rows including filter masks. The key `.` refers to the world root. Give siblings distinct names and avoid slashes. Tracks use the selected director’s resolved targets. Clips include their first tick and exclude their end tick. The file carries the 16 curve samples and keeps one-shot events one tick long. Keep output order when two tracks affect the same collider channel.

From this package folder with .NET 10 and local Py and Tl sources, run

```sh
dotnet run --project ServerTests~ -c Release -- --scene-json "/absolute/export/folder/py.scene.json"
dotnet run --project ServerTests~ -c Release -- --gameobject-proof
```

The first command replays the scene twice and compares every tick. For a cross-host check, run the Unity EditMode test `PySceneJsonTests.BoundSlotsLayersAndPulsesReplayEveryPoseIncludingTheEmptyTail` with `-pySceneProof` followed by an empty folder. Append the generated `py.scene.digests` path after the JSON path in the first command. It checks each step against the live Unity session and reports the first mismatch. The digest file is optional test output. The second compares a filtered box, a force curve and an impulse against manual inputs. The [reader](Editor/Scene/PhysicsRecording.cs) shares the clip evaluator and `PhysicsPlayback` with the Unity session. Use `PhysicsRecording.Read(json).Replay((tick, world) => ...)` to observe the pose or digest after each step. Copy any poses you want to keep before the callback returns. Use trusted local exports.

## Baked Physics Timeline

Install Entities to build a SubScene rig, use Physics Blocks and export that rig in Unity. Add Entities Graphics 6.7.0 or later to switch rendered presets during playback and run the renderer tests. Studio Authoring adds the JSON exporter to its window when Entities is installed.

In Edit Mode, stop Timeline preview and open the **Py Timeline Scene** component menu. Choose **Export Physics Timeline JSON** and an existing empty folder outside Assets. Keep an active child director on a physics actor with Play On Awake enabled. With Studio Authoring installed you can also select the scene root and choose **Py Physics Timeline** in Studio's JSON exporter. The window checks the active scene component and director again when you write. The full bake checks the clips and bindings. Both actions use `PyTimelineJson.Write`. Existing files prevent export.

* `tl.project.json` is Tl's project list with tick rate and channel names. Each listed `<Timeline name>.json` contains the tracks, clip intervals and values, for example `NewtonSeconds` on an impulse. Use unique, file-safe Timeline names. Reserve `py.rig` and `tl.project`.
* `py.rig.json` describes the same authored simulation as the binary export. Versions 5 and 6 correspond to PYG5 and PYG6. Version 6 includes stop and signal actions. The root gives ticks per second, capacity, solver iterations, substeps and gravity. Actors have unique hierarchy paths relative to the scene root. Rename ambiguous siblings and avoid slashes. Renaming or reparenting changes a key.
* Version 5 contacts always start a Timeline. Leave out both `action` and `signalId` in that version. To add a stop or signal, change the rig version to 6 and add both fields to every contact. Use `action` 0 to start or 1 to stop, with a Timeline name and `signalId` 0. A stop needs `instanceKey` 0. To send a signal, use `action` 2, a positive `signalId`, a null Timeline, self as receiver and `instanceKey` 0.
* Actor modes 0–4 represent static, dynamic, kinematic, character and vehicle. Poses use XYZ positions and XYZW quaternions. Body definitions include colliders, damping, mass, velocities and presets. Character profiles, vehicle settings, wheels and joints carry the baked values. A vehicle table stores torque samples, forward ratios and reverse ratios in that order with their counts. Numeric policies, flags and masks use the package's Py enums and filters.
* Keep array order for simulation rows, joints, presets, rules, slots and processing order. Actor references use paths. A joint's key identifies its authoring object. A shared owner uses the actor's starts. Timeline references use exact Tl names. Starts give the initial tick in `at`, slots expose available bindings, and contact rules specify the receiver and trigger conditions. A signal has a null Timeline. Null actor references denote unused bindings.

## Standalone sample

From the package folder with .NET 10 and the repository's Py and Tl sources available, run

```sh
dotnet run --project ServerTests~ -c Release -- --json "/absolute/export/folder"
dotnet run --project ServerTests~ -c Release -- --json-proof
```

`ServerTests~/JsonProof.cs` bakes the Tl project with the existing clip assembly. It uses the shared cold codec in `Editor/PyRigJson.cs` to resolve names, rebuild the rig in memory and step the real `PhysicsRig` once. It prints the simulation digest and actor velocities. The proof varies impulse and mass and checks invalid bindings and settings. Read the sample's single-body example for the field layout. Only load trusted local exports.

Use the existing binary exporter for direct .tlib and .pyrig output. Both paths enforce the same physics binding restrictions, including unsupported markers and parameter chains. The JSON sample covers this package's physics tracks and initial state. Rendering assets, live input, signal handlers, networking and a continuous simulation loop belong to the host application.
