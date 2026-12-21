# From a Unity physics Timeline to a .NET server

Run a baked Timeline, Py physics and controllers in .NET 10 without Unity assemblies. Hand off both files and the Studio revision together.

## Designer handoff

1. Open the scene for editing. Assign world settings on **Py World Authoring** beside **Py Timeline Scene**. Keep the actors active under that root. Assign each actor one body, character or vehicle asset.
2. Add a **Playable Director** to the starting actor, assign a Timeline with active Tl physics clips and enable **Play On Awake**. Use dynamic bodies for forces, kinematic bodies for platform movement and a Platformer profile for ability clips. A car needs a torque curve, forward gears and 1–32 raycast wheels.
3. Assign every collision preset. Connect each joint to two distinct bodies in this scene. Keep contact targets inside the root and register each reaction on its receiver’s director or **Also Plays** list. Scrub through the start, impact and response.
4. In the **Py Timeline Scene** component menu choose **Export Physics Timeline…**. For this example save `Level.tlib` in the Studio project's `Library` folder. Send it with `Level.pyrig`, the tick range, expected actions and player-controlled actor paths.

The `.tlib` contains compiled clips. The `.pyrig` binds that library to baked transforms, body order, settings, controllers, presets, joints, contact rules and Timeline slots. Mismatched pairs fail validation. Re-export after edits.

The server cannot stream SubScenes, replace actors during play or run Unity scripts. Export rejects missing bindings, unsupported active tracks, parameter bindings, Timeline markers, Platformer zones and rope anchors.

## Make a wind zone

Give a dynamic ball a starting Timeline and add a second Timeline named **Wind** to its **Also Plays** list. Put an Impulse at frame 0 of Wind and extend a Force clip across the time the ball might spend inside the zone. Add **py > Contact Timeline** to a separate object with a static box **Sensor**. Set **Only Other** to the ball on each rule.

| When | Action | Settings |
|---|---|---|
| Enter | Start | Set Receiver to Other and Timeline to Wind. |
| Exit | Stop | Use the same receiver and Timeline. Leave Instance Key at zero. |
| Enter and Exit | Signal | Use Self and a positive Signal Id. Clear Timeline, Target and Instance Key. |

A match at tick N queues Start or Stop for N + 1. Stop ends every instance of that Timeline on the receiver. A different Timeline keeps playing. Each rule acts once per receiver per tick, in Py contact order then rule order. For the same receiver and Timeline, Start followed by Stop cancels the new playback. Stop followed by Start begins it again. These are pair events. For a shared gate with multiple visitors, count entries and exits in the host before closing it.

Each receiver has 256 playback slots shared by every sensor and other Timeline starts. `ContactStarts` counts queued starts. Active playbacks also take slots, so keep the peak below the limit. Prefer Start on Enter and Stop on Exit over starting a long Timeline on every Stay.

Signal emits on tick N for **each matching contact event**. A trigger becoming solid can produce both a trigger exit and a collision entry in the same tick. A rule matching both emits two signals or queues one Timeline action per receiver. Read the source actor’s `DynamicBuffer<PyContactSignal>` after `PyContactCueSystem` in Unity, or `PhysicsRig.GetSignals(sourceId)` after `Step` in .NET. Each Unity element’s `Value` is the same `ContactSignal` returned by .NET. It carries the completed tick, ID, zero-based source and other body IDs, rule index, contact moment, type and solver impulse. Triggers and exits have zero impulse. The preview shows the total signal count and first ID. For overlapping sensors, read each source separately.

Read before the next step. Buffers start with four slots per signaling source and retain capacity after growing to a new peak. A checkpoint restore clears the output. Replay regenerates signals for each step. The rollback session exposes only its final step, so collect effects on the authority or replay the confirmed input log before showing irreversible rewards. Rigs with Stop or Signal use format 6. Existing start-only exports keep format 5.

## Verify and run the export

Run from `Packages/com.iafahim.py.timeline` in Studio with the .NET 10 SDK and both `libs/py` and `libs/tl` checked out.

```bash
dotnet run -c Release --project ServerTests~ -- --rig ../../Library/Level.pyrig --ticks 300 --trace ../../Library/server.csv
```

This runs the scene twice and writes one Py digest per completed tick. To check an independent Unity trace, add `--expect ../../Library/unity.csv`. The header is `tick,digest`, followed by 300 rows starting at tick 1 with 16 hexadecimal digits per digest. The export menu writes only the file pair. The tests below produce comparison traces.

Reference `Server~/Py.Timeline.csproj` from a .NET 10 console app. Pass `Level.tlib` then `Level.pyrig` as arguments.

```csharp
using System;
using System.IO;
using Py.Timeline;

using var scene = new PhysicsRig(File.ReadAllBytes(args[0]), File.ReadAllBytes(args[1]));
for (int id = 0; id < scene.BodyCount; id++)
    Console.WriteLine($"{id} {scene.Name(id)}");
for (int i = 0; i < 300; i++)
{
    scene.Step();
    Console.WriteLine($"{scene.Tick},{scene.Digest():X16}");
}
```

With the Relay export, the last line was `300,B25D04648302C393`. Compare against a trace from your own bake.

| Designer data | Server API |
|---|---|
| Actor path relative to the scene | `Name(id)` maps baked body IDs to paths. Resolve IDs again after each bake. |
| Physics and controls | `Body(id)`, `Motion(id)`, `GetJoint(index)`, `GetCharacter(id)`, `GetPlatformer(id)`, `GetVehicle(id)`, `GetTelemetry(id)`, `GetWheels(id)` |
| Timeline and Also Plays | `FindStartSlot(id, name)` returns a one-based slot or zero if absent. A positive `RigInput.StartSlot` starts it from frame zero. |
| Playback | `Step(inputs)` advances by `1 / TickRate` seconds. `Digest()` covers Py. `StateDigest()` also covers Tl playback, pending starts, contact state, joints and controllers. |

## Multiplayer contract

**The game host supplies network I/O**, authenticates peers, checks actor permissions and handles input collection, retries and rate limits. Use one build, file pair, nonzero match ID and input limit across peers. Create a disposable `RigRollback(tlib, pyrig, session, authority)` with `authority` true on the server and false on replicas. Read `Simulation` and advance only through the session.

* Call `Advance(inputs)` once per tick with at most one `RigInput` per actor, sorted by increasing body ID. Omitted controls are neutral. Use XZ movement of length at most one, Jump pulses, profiled ability buttons and look, or steering in [−1, 1] and pedals in [0, 1]. Active clips override their channels.
* The authority can replace **all inputs for a retained tick** with `Revise(tick, inputs)`. A change replays that tick onwards and increments every affected revision. Resend the affected frames. Allocate `MaxPacketBytes` once, call `WriteFrame(tick, buffer)` and send exactly the returned byte count.
* A replica calls `Apply(packet)` for each complete authority frame. The little-endian `PRI1` format uses 92 bytes plus 48 per input. It checks length, checksum, rig, session, tick, revision, inputs and state digests. The checksum only detects corruption.

| Result | Host action |
|---|---|
| `Applied` | Continue from the reconciled simulation. |
| `Queued` | Resend missing predecessor frames. Replay consumes the queued correction once its prior digest matches. |
| `Future` | Retry after local prediction reaches that tick. |
| `Duplicate`, `Stale` | Ignore repeated or superseded frames. Recover from the match log if a required predecessor fell outside history. |
| `Conflict`, `WrongSession`, `WrongRig`, `Invalid` | Reject and diagnose the sender, build and match. |
| `Diverged` | Check `DivergentTick`, stop relying on that prediction and replay from a known common state. |

History defaults to 32 ticks and up to 16 inputs per tick. Monitor `OldestTick` and `ExpiredCorrections`. Keep a match input log for recovery and late joins. Standalone `PhysicsRig.Capture()` returns a disposable checkpoint for `Restore` on that same live rig. Network frames carry accepted inputs and digests. They cannot transfer full checkpoints.

## Reproduce the checks on three PCs

On the Studio machine run the **PyPreviewTests**, **PyShapePreviewTests** and **PyTimelineExportTests** suites in the Unity EditMode Test Runner. Close the Editor. From the package directory in Bash, set `UNITY_EDITOR` to the Studio Editor executable. Set `STUDIO_UNITY_LOCK` to the shared lock directory used by Studio on that PC. Run the demo checks sequentially to complete the fixtures in `Library/Py Timeline`.

```bash
set -eu
(
    mkdir "${STUDIO_UNITY_LOCK:?Set the shared Unity lock path}"
    trap 'rmdir "$STUDIO_UNITY_LOCK"' EXIT
    for demo in Relay Joint Drive Runner Post
    do
        "$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$(realpath ../..)" -executeMethod "Py.Timeline.Py${demo}Proof.Run"
    done
)
```

Build one portable bundle in Bash. Copy the resulting directory to all three PCs.

```bash
set -eu
bundle=$(mktemp -d)
dotnet publish ServerTests~/Py.Timeline.ServerTests.csproj -c Release --no-self-contained -p:UseAppHost=false -o "$bundle/app"
mkdir "$bundle/proof"
fixtures='../../Library/Py Timeline'
cp "$fixtures"/Arc.{pose,tlib,csv} "$fixtures"/ArcRig.{tlib,pyrig} "$bundle/proof/"
cp "$fixtures"/{Yard,Hinge,Relay,Joint,Runner,Drive,Slalom,Mixed,Switchback,Field,ScaledShapes,OrderChain,Post}.{tlib,pyrig,csv} "$bundle/proof/"
cp "$fixtures"/Field.signals.csv "$bundle/proof/"
cp "$fixtures"/{Runner,Drive,Slalom,Switchback}.controller.csv "$bundle/proof/"
printf '%s\n' "$bundle"
```

On each PC install the .NET 10 runtime. From the copied directory run this in Bash or Git Bash.

```bash
set -eu
export DOTNET_TieredCompilation=0
run_timeline_check() { dotnet app/Py.Timeline.ServerTests.dll "$@"; }
run_timeline_check --ticks 120 --benchmark
run_timeline_check --library proof/Arc.tlib --pose proof/Arc.pose --timeline Arc --expect proof/Arc.csv --ticks 120
run_timeline_check --rig proof/ArcRig.pyrig --expect proof/Arc.csv --ticks 120 --rollback
run_timeline_check --rig proof/Yard.pyrig --expect proof/Yard.csv --ticks 120 --rollback
run_timeline_check --hinge proof/Hinge.pyrig --expect proof/Hinge.csv --ticks 120 --rollback
run_timeline_check --relay proof/Relay.pyrig --expect proof/Relay.csv --ticks 300 --rollback
run_timeline_check --rig proof/Joint.pyrig --expect proof/Joint.csv --ticks 300 --rollback
run_timeline_check --runner proof/Runner.pyrig --expect proof/Runner.csv --ticks 120 --rollback
run_timeline_check --drive proof/Drive.pyrig --expect proof/Drive.csv --ticks 240 --rollback
run_timeline_check --drive proof/Slalom.pyrig --expect proof/Slalom.csv --ticks 300 --rollback
run_timeline_check --rig proof/Mixed.pyrig --expect proof/Mixed.csv --ticks 120 --rollback --four-clients --udp-loopback
run_timeline_check --character proof/Switchback.pyrig --expect proof/Switchback.csv --ticks 300 --rollback
run_timeline_check --field proof/Field.pyrig --expect proof/Field.csv --ticks 120 --rollback
run_timeline_check --rig proof/ScaledShapes.pyrig --expect proof/ScaledShapes.csv --ticks 36 --rollback
run_timeline_check --rig proof/OrderChain.pyrig --expect proof/OrderChain.csv --ticks 60 --rollback
run_timeline_check --rig proof/Post.pyrig --expect proof/Post.csv --ticks 240 --rollback
```

Require all 16 commands to exit successfully. Compare the final digests across PCs, including both 480-tick four-client results. The UDP loopback check sends real datagrams on each machine separately. Timing varies by machine. Each PC runs its own in-process delay, jitter and loss tests. See [verification details](../ServerTests~/README.md) for controller traces, replay checks and benchmark scope.
