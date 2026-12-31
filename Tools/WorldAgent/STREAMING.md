# Incremental mesh construction

## External input during Play

The [QW1 local producer interface](LOCAL_PRODUCER.md) accepts one bounded operation at a time on Windows loopback. It drives the same BeginStream and Push methods as the in-process source below. It is disabled by default. The earlier offline Blender probe is separate.

## Driving the scene

A source implements `IMeshSource.Open(SceneRequest)`. The request carries the prompt, current focused ID, part metadata, request ID and base revision. Connect a trusted implementation via `agent.ConnectIncremental(source, transcriber)`. The normal Submit path, including reviewed headset transcripts, will then pull from that source. Use `agent.Connect(provider, transcriber)` to switch back to full plans. Nothing connects automatically. The demo buttons directly invoke offline generators without matching a prompt.

Each MoveNext must return quickly. Yield null if no complete record is available, or yield one MeshChunk. Unity polls at most once per frame, on its main thread. No unbounded queue is built into the app. A future adapter should read off-thread into a bounded queue, apply backpressure, bound bytes before decoding and stop the worker when the enumerator is disposed. The consumer stops after a final chunk. Provider code must be trusted and cooperative. A timeout cannot interrupt a blocking MoveNext.

A general agent could receive the snapshot and return a sequence of typed vertex and triangle additions. Another option is for it to choose control points, section profiles or sampling instructions for a trusted local mesher. Validate those parameters first, then evaluate just the next row or patch under the app's budget. Do not execute generated Python, scripts or shell commands. The existing cloud relay does not do this. No language model or speech service was called.

The following two records describe one four-vertex panel. Substitute the live token and revision. All indices address this stream's accumulated vertices, starting at zero. These records illustrate the C# DTO. F9 expects the existing text contract instead.

```json
{"requestId":"probe","revision":0,"sequence":0,"id":"panel","color":"62D4E0","pose":[0,0,1.2,0,0,0,1,1,1],"points":[0,0,0,0,0.25,0,0.25,0,0],"faces":[0,1,2],"final":false}
{"requestId":"probe","revision":0,"sequence":1,"id":"panel","color":null,"pose":null,"points":[0.25,0.25,0],"faces":[2,1,3],"final":true}
```

- `ModelStage.BeginStream` opens a single transaction for one **new** part at the current scene revision. Chunk zero sets an unoccupied ID, tint and pose using the normal scene coordinates. Subsequent chunks repeat the ID, request and revision, with null pose and color. Each sequence number must equal the next expected value. No forward index references, retransmission or reordering.
- `MeshAssembly.Accept` copies only received input. It rejects nonfinite or over-limit values, malformed triples, out-of-range indices, zero-area faces, duplicate indexed triangles, inconsistent winding across shared edges and edges with more than two faces. At finalization every vertex must be used and have a connected fan. Open boundaries and disjoint components are permitted. It does not weld coincident positions, test self-intersections, require watertightness or prove outward orientation.
- `ModelStage.Push` publishes the current prefix to a single stable preview GameObject and Mesh. There is no filled-in future geometry or delayed triangle reveal. The bounded implementation copies and reuploads the accumulated prefix and recalculates normals and bounds per chunk. This can allocate and cost more as meshes grow. Profiling and partial GPU buffer updates are future work.
- Finalization enables the box collider and grip, promotes the same preview, sets focus and increments the revision once. Use ordinary plan edits on the completed ID. Incremental replacement of an existing part and parallel streams are outside this version.
- Cancel, missing final, invalid input, source error, scene conflict, 10 seconds without progress or 60 seconds total abort the pending source. The preview is deactivated and destroyed. An independent user grab still changes focus/revision. The time limits are enforced by the SceneAgent consumer, so external callers should use that integration point.
- Maximum 128 chunks, 256 new vertices and 512 triangles per chunk, with at least one triangle. Totals are 4,096 vertices and 8,192 triangles per part, 24 parts and 12,000 vertices / 16,000 triangles per editable scene. Existing center, rotation, scale and radius bounds apply. Pose is nine floats in position, Euler, scale order.

## Terrain strips

`TerrainSource` accepts a trusted local height function evaluated in metres, a width, depth, floor, strip count, depth subdivisions, pose, color and ID. It samples the two leftmost cross-sections on the first pull, then one new section per pull. Each new section connects to the previous section by index. Base, sides and end caps are generated along with the top. The unfinished leading edge is open until the final cap. Cancellation disposes the enumerator, leaving future sections unsampled. Invalid heights or geometry abort the build.

`TerrainDemo.Create` supplies the Mountain button's one-off ridgeline profile. The shape uses 26 strips across X and 8 intervals along Z. The first pull calls the function 18 times and each following pull calls it 9 times. Each sample has a surface and a floor vertex. The resulting 486 indexed vertices and 968 triangles form a closed surface. MeshAssembly checks each prefix. Flat shading splits triangle corners only for the Unity display mesh (2,904 vertices), retaining shared indices in the scene snapshot. Both representations respect the part and scene vertex budgets. The display uses the existing box collider and becomes grabbable on commit. The terrain is a movable prop, not a walkable floor.

The local producer is paced at 120 ms minimum between patches. The separate Blender probe and hosted relay do not feed it. No new phrase handling is involved.

## Reproduce offline

From the project root in PowerShell use the editor's bundled compiler and Mono. The probe writes an executable only to temporary storage. It does not launch Unity.

```powershell
& ./Tools/WorldAgent/Probe.ps1
& ./Tools/WorldAgent/Probe.ps1 -Blender 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
```

The optional second command starts Blender in offline background mode with factory defaults and auto-execution disabled. `blender_stream.py` grows a BMesh one cross-section at a time, converts Y/Z and winding, and flushes each new band as a JSON line. The probe consumes those lines using the same MeshAssembly as the app. It accepted 24 bands, starting at 18 vertices / 18 triangles and ending at 225 / 432. This demonstrates a separate partial producer. There is no Blender-to-Unity process manager, arbitrary modifier tracking or live IPC inside Play Mode. Topology-changing modifiers can renumber old vertices and would require a new transaction or stable remapping.

## Desktop observations

The probe measures 31 warm runs per shape after one warm-up. It uses the actual lazy surface generators, chunk validation and CPU projection of new front-facing triangles into a 640 × 360 coverage buffer. First time is elapsed through the first patch producing a covered pixel. Completion includes validation of the final fan and coverage of all patches. It runs without pacing. One local run yielded these medians.

| Surface | Chunks | First covered patch | Completion | Final vertices / triangles |
| --- | ---: | ---: | ---: | ---: |
| Coil | 80 | 0.056 ms | 1.787 ms | 972 / 1,920 |
| Sheet | 48 | 0.073 ms | 2.006 ms | 1,225 / 2,304 |
| Mountain | 26 | 0.081 ms | 1.556 ms | 486 / 968 |

This is a **headless CPU proxy**. It excludes Unity rendering, frame waits, mesh uploads, GPU and Link, device input, Blender startup, inference and network latency. Actual in-game time to visible pixels has not been measured. The Unity demo paces the computations for observation. Its HUD measures submission to Unity and commit, not actual display time.

The standalone C# runner exercised four CommandTests, four PlanTests, three TerrainTests and six StreamTests. TerrainTests checks lazy sampling, cancellation, alternate field parameters, rejection, closed edges, winding and summit progression. StreamTests cover lazy sampling, shared topology in two surfaces, invalid continuation and transaction abort, snapshot isolation and revision conflicts, cumulative limits and name filtering for Link input. The compiled PlayMode tests cover partial visibility, cancel, identity, collider activation, transform edits and conflicting changes. Live Unity tests, speech routing, headset interaction, provider inference and VR performance still need verification.
