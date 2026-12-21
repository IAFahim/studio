# Physics Timeline server verification

Run these commands from `Packages/com.iafahim.py.timeline` with the .NET 10 SDK and the Studio `libs/py` and `libs/tl` checkouts. The runtime project is `../Server~/Py.Timeline.csproj` relative to this directory. It uses the Py and Tl cores and needs no Unity assemblies.

## Run without Unity

```sh
dotnet run -c Release --project ServerTests~
dotnet run -c Release --project ServerTests~ -- --benchmark
```

The built-in case compiles three typed timelines to a real Tl library. It checks the generated systems, body forces and impulses, velocity changes, collider and material changes, layer masks, collision response, gravity and damping. A static trigger starts a velocity change on the next tick. A kinematic platform moves, restores its position and holds its final rotation. A world-anchored hinge moves under a held motor, receives a reset, switches to a limited servo and temporarily disengages.

The control checks sample and restore controller inputs, including independent Jump and Dash pulses, simultaneous inputs and held controls. The built-in test exercises the generated input path. The exported Runner fixture below also simulates the character controllers. The harness checks each command and physics digest across independent runs. A failed assertion, dropped start, dropped pulse, native Py leak or digest mismatch returns a nonzero exit code.

## Export a physics scene

1. Put bodies, joints, characters, vehicles and contact rules below one **Py Timeline Scene** with world settings. Enable **Play On Awake** on the initial director. Assign each reaction to the receiving director or the receiver's **Also Plays** list.
2. Open the component menu on **Py Timeline Scene** and select **Export Physics Timeline…**. Save the two files together. The `.tlib` contains baked Tl data. Its matching `.pyrig` contains the settings, body order, exact starting transforms, collision presets, timeline starts and cue destinations.
3. Use `--rig` to run the pair with the same file stem. Use `--library` to select a separate path to the matching library. A checksum detects damaged rigs and the embedded library digest detects mismatched pairs.

```sh
dotnet run -c Release --project ServerTests~ -- --rig /tmp/Scene.pyrig --ticks 300 --trace /tmp/server.csv
```

The rig supports static, dynamic and kinematic bodies with box, sphere, capsule and cylinder colliders. It supports Py body and moving-platform clips, Tl playback starts, and contact cues for self, other or a named target. The joint extension uses the baked solver order, local frames, limits, break thresholds, motors and drives. It supports enabled, motor, servo, limits and reset clips on the joint owner. Include a primary director on a body, character or vehicle.

Characters use the baked capsule, movement, slope, gravity and step settings. The basic controller accepts Movement and Jump clips. A Platformer profile also accepts Look, Dash, Roll, Interact, Toggle Flight, Hold Jump and Crouch. The profile controls which actions the character can perform. Animated kinematic bodies can carry both controller types. The server restores the order of actor, collision preset and crouching shape allocation from Unity. The reader accepts previous body-only and joint rig files.

Vehicles use the Py chassis, center of mass, suspension, tire friction, engine, gear ratios and one to 32 raycast wheels. Acceleration, Steering, Brake and Handbrake clips drive the same wheel model as Unity. The host applies wheel reactions before the solver and keeps the baked vehicle processing order. At startup, each chassis enters the world after the first character pass. Before that step, `Body(id)` and `Motion(id)` expose the authored initial chassis state.

Export rejects unsupported authoring such as Platformer zones, rope anchors, clip parameter bindings, Tl event markers and other active track types. This is an initial scene for deterministic forward playback. Recreate the host to restart it. There is no live SubScene streaming or runtime body replacement.

A .NET application can reference `Server~/Py.Timeline.csproj` and step the rig directly.

```csharp
using Py.Timeline;

using var scene = new PhysicsRig(File.ReadAllBytes("Scene.tlib"), File.ReadAllBytes("Scene.pyrig"));
for (int i = 0; i < 300; i++)
{
    scene.Step();
    Console.WriteLine($"{scene.Tick},{scene.Digest():X16}");
}
```

Use `BodyCount`, `Name(id)`, `Body(id)`, `Motion(id)`, `JointCount`, `GetJoint(index)`, `CharacterCount`, `GetCharacter(id)` and `GetPlatformer(id)` for inspection. Body indices match the baked Py world. For vehicles, inspect `VehicleCount`, `GetVehicle(id)`, `GetTelemetry(id)`, `GetWheels(id)` and `GetWheelContacts(id)`. The wheel spans reflect the latest step. `Step()` advances a fixed interval of `1 / TickRate` seconds. Each instance owns its native allocations and should be disposed.

## Compare real Unity runs

The Unity editor tests produce Arc, Yard, Field, Hinge, Runner, Drive, Mixed, ScaledShapes and OrderChain in the project's `Library/Py Timeline` directory. The scene demo proofs write Relay, Joint, Slalom, Switchback and Post in the same directory. A comparison CSV starts with `tick,digest`. Rows use completed ticks starting at 1 and sixteen hexadecimal digits for the Py world digest. The comparison reports the first mismatch and rejects missing or extra rows.

```sh
proof='../../Library/Py Timeline'
dotnet run -c Release --project ServerTests~ -- --rig "$proof/ArcRig.pyrig" --expect "$proof/Arc.csv"
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Yard.pyrig" --expect "$proof/Yard.csv"
dotnet run -c Release --project ServerTests~ -- --field "$proof/Field.pyrig" --rollback
dotnet run -c Release --project ServerTests~ -- --hinge "$proof/Hinge.pyrig"
dotnet run -c Release --project ServerTests~ -- --runner "$proof/Runner.pyrig"
dotnet run -c Release --project ServerTests~ -- --drive "$proof/Drive.pyrig"
dotnet run -c Release --project ServerTests~ -- --drive "$proof/Slalom.pyrig" --ticks 300
dotnet run -c Release --project ServerTests~ -- --character "$proof/Switchback.pyrig" --ticks 300
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Mixed.pyrig" --expect "$proof/Mixed.csv"
dotnet run -c Release --project ServerTests~ -- --rig "$proof/ScaledShapes.pyrig" --ticks 36 --rollback --expect "$proof/ScaledShapes.csv"
dotnet run -c Release --project ServerTests~ -- --rig "$proof/OrderChain.pyrig" --ticks 60 --rollback --expect "$proof/OrderChain.csv"
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Post.pyrig" --ticks 240 --rollback --expect "$proof/Post.csv"
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Joint.pyrig" --ticks 300 --expect "$proof/Joint.csv"
dotnet run -c Release --project ServerTests~ -- --relay "$proof/Relay.pyrig" --benchmark
```

The Field command checks a wind zone for 120 ticks. It compares `Field.csv` and `Field.signals.csv` against the same exported rig. Two signals mark entry on tick 13. An impulse and a continuous force first change vertical speed at tick 14. Exit at tick 50 ends the force at tick 51. Rollback captures checkpoints on the Enter and Exit ticks before the queued Start and Stop run. Restoring clears prior signal output. Replay must reproduce every signal and the pending actions.

The hinge command checks 120 ticks of a pendulum with a second rope joint, including motor hold, reset, servo, limits and disable followed by re-enable. The runtime detaches authored constraints between solver steps just as Unity does. The Py digest excludes their persistent state, so the harness separately compares all joint values during replay.

The Runner command checks a basic rider and a profiled runner on an animated lift, with movement, jump, dash and a crouching capsule change. It compares 120 ticks with `Runner.csv` for physics and `Runner.controller.csv` for controller output. The second trace covers both characters' velocity, ground normal and grounded flag and the runner's full Platformer state. Use `--character` with a trace for a single profiled character. Mixed combines two distinct crouch capsules and two different vehicle gear tables in one world.

The Drive command checks a single vehicle against both its physics trace and its controller trace. The second trace covers engine and gear state, steering, wheel rotation, suspension length, slip, ground flags, motor and brake torque, pedal positions and forward speed. The Unity fixture accelerates, steers, applies rear-wheel handbrake torque and applies the service brake. The default is 240 ticks. Use `--ticks` for a different single-vehicle test with the same trace format.

The Relay command expects exactly 300 ticks, checks two sensor starts, the striker's flight, gate travel and target displacement, then compares the sibling `Relay.csv`. The world digest covers Py state. A matching digest alone cannot prove that unobserved controller or Tl state is identical.

For the original single-body Arc fixture, use the standalone library and optional orientation sidecar. This narrower path assumes a unit-mass sphere of radius 0.5 at (0, 2, 0), a box with half-extents 0.5 at preset 1, default materials and a 60 Hz physics world. `--timeline` accepts an exact name or numeric Tl ID. `--pose` reads four little-endian float32 quaternion components in X, Y, Z, W order without changing signed zeros. Omitting it uses Py's identity rotation. A full rig already includes these bits.

```sh
dotnet run -c Release --project ServerTests~ -- --library "$proof/Arc.tlib" --timeline Arc --pose "$proof/Arc.pose" --expect "$proof/Arc.csv"
```

## Reconcile multiplayer input

Use the same exported file pair and simulation build on both hosts. Choose one nonzero session ID per match. A `RigRollback` owns its simulation. Read gameplay state from `Simulation` and advance only through the rollback session.

```csharp
using Py.Timeline;

var tl = File.ReadAllBytes("Drive.tlib");
var rig = File.ReadAllBytes("Drive.pyrig");
using var server = new RigRollback(tl, rig, 42, authority: true, capacity: 32);
using var client = new RigRollback(tl, rig, 42, authority: false, capacity: 32);
int car = Enumerable.Range(0, server.Simulation.BodyCount).Single(i => server.Simulation.Name(i) == "Car");
var packet = new byte[server.MaxPacketBytes];

for (int tick = 1; tick <= 12; tick++)
{
    server.Advance();
    client.Advance();
}

server.Revise(9, [new RigInput(car, new DrivingInput { Steering = 0.35f })]);
int bytes = server.WriteFrame(9, packet);
var result = client.Apply(packet.AsSpan(0, bytes));
if (result != RigCorrection.Applied || client.State != server.State)
    throw new InvalidOperationException("Correction failed");
```

* `Advance(inputs)` accepts a complete tick of inputs in increasing baked body ID order. Each actor gets at most one entry. Missing controls default to neutral. Use normalized XZ movement, a jump pulse, Platformer look and buttons, or vehicle throttle, steering and brakes. Timeline clips override the corresponding controls. A positive `StartSlot` starts a registered Timeline from frame zero. `FindStartSlot(id, timelineName)` returns a one-based slot or zero when absent. Rig format 5 includes each actor's director slots, including Also Plays. Older exports expose startup timelines only.
* The server decides which players own which actors and which actions to permit. Pass the validated input set to `Advance` or replace a retained tick with `Revise`. Tick 1 is the first completed step. A revision resimulates all later retained ticks and bumps their revisions. Send changed frames with `WriteFrame` over the game's trusted transport. A frame contains 92 fixed bytes and 48 bytes per input. The checksum detects corruption. Transport authentication, permissions and rate limits belong to the game.
* A replica calls `Apply` on a complete frame. It queues out-of-order corrections within its retained history until the predecessor state matches. Resend earlier corrected frames when a predecessor is missing. `Future` frames must be retried after prediction reaches their tick. Duplicates, conflicting revisions, wrong sessions, wrong assets and invalid payloads leave the prediction unchanged. If an unresolved correction expires or the state diverges, recover from an earlier common tick or restart from the match input log.
* History retains up to `capacity` checkpoints and two bounded input arrays per slot. The default is 32 ticks with up to 16 inputs per tick. Both hosts must agree on input limits. `Count`, `OldestTick`, `ExpiredCorrections`, `DivergentTick` and `ImageBytes()` expose history diagnostics. Image sizes cover the used Py and Tl image bytes. Gameplay columns, controller buffers and reserved capacity cost extra.

For local rewind, `using var save = host.Capture()` stores the physics world, Tl playback and pending requests, gameplay columns, contact state, authored joints and controllers. Reuse with `host.Capture(save)` and rewind with `host.Restore(save)`. A checkpoint belongs to the same live `PhysicsRig` instance. Network peers exchange accepted inputs, revisions and state digests. Full cross-process checkpoint transfer and arbitrary late joins are outside this format. `Digest()` is the Unity-comparable world digest. `StateDigest()` also covers playback slots, pending requests and gameplay state.

```sh
dotnet run -c Release --project ServerTests~ -- --drive "$proof/Drive.pyrig" --rollback --benchmark
dotnet run -c Release --project ServerTests~ -- --runner "$proof/Runner.pyrig" --rollback
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Mixed.pyrig" --expect "$proof/Mixed.csv" --rollback --four-clients
```

The rollback proof restores checkpoints through the entire trace, sends six reversed frames before their predecessor, tests a 12-tick history through repeated wraparound, and rejects cross-host snapshots, retimed inputs, corrupted packets, duplicates and stale revisions. The network test uses Py NetLink with a two-tick base delay, up to five ticks of added jitter and a 15% loss setting. It resends six recent frames, delivers revised authority inputs and checks both hosts converge at tick 120. It runs entirely in process.

The optional `--four-clients` test requires the Mixed rig. In addition to the Unity comparison, it runs an independent 480-tick session with two characters and two cars. Each replica predicts its own actor. The server combines all inputs, then removes a full tick of inputs two ticks late every 43 ticks. Four simulated links independently apply two ticks of delay, up to six ticks of jitter and a 15% loss setting. The server resends ten recent frames. After draining the links, all 32 retained frames on each replica must match the authority, the state digests must agree and no correction may have expired. The host must provide network I/O for a real game.

## Check real UDP delivery on one PC

```sh
proof='../../Library/Py Timeline'
dotnet run -c Release --project ServerTests~ -- --rig "$proof/Mixed.pyrig" --expect "$proof/Mixed.csv" --udp-loopback
```

This opt-in test creates five UDP sockets bound to IPv4 loopback with OS-assigned ports. Each of four clients predicts one actor and sends its controls to the authority in a test-specific 32-byte packet. Every 43 ticks one client submits an input two ticks late. The authority sends corrected `RigRollback` frames newest first and then a stale frame. All replicas must reject the stale frame, match the revised history and agree with a separate 480-tick simulation that received every input on time.

The test runs synchronously in one process. It limits socket waits to two seconds and checks a 60-second deadline each tick. It reports UDP payload bytes and elapsed time for simulation, replay, verification and local I/O. Use `--four-clients` separately to simulate loss and jitter. Real game transport and authentication remain host responsibilities.

## Read the benchmark

The two-host benchmark warms a 16-tick history, then measures seven batches of 256 shared ticks with four ticks of replica replay every eight ticks. A separate batch measures allocations.

Timing excludes CSV output and digest evaluation. The built-in benchmark reports the median across seven 12,000-tick batches of a warmed looping scene. A separate batch must allocate zero managed and Py native bytes. With any scene rig, it times construction and playback separately in seven new instances, then measures allocations in another instance during setup, the first requested tick window and the following window. The later window may have different activity.

Managed allocation counts cover the calling thread. Native counts cover bytes requested through the Py allocator, including padding. They exclude Tl's native storage, allocator overhead and process memory. The allocation probe temporarily uses Py's process-wide allocator and belongs in a dedicated test process.
