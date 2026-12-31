# Lantern Sound

## Watch the world in the Windows Unity Editor

For an offline camera check, click the scenery to focus the Game view. Hold the right mouse button and drag to look around. Middle-drag pans, the wheel moves along the view, WASD flies, Q descends and E ascends. Hold Shift for faster travel. Inspect island uses overhead pan and zoom. Home restores the starting view without resetting the world. The separate explorer camera leaves the player rig, audio listener and interaction origin at the dock. Camera input pauses while editing text or using the F2 drawer.

Type a draft and press Enter for another line. Ctrl+A and Backspace clear the draft. **Send makes a paid request.** To test without sending, click the scenery to leave the field, press F3 to replay the saved castle, then Shift+F3 for the offline mesh example. Choose Keep changes or Roll back when it finishes. F2 toggles the developer drawer.

Open Assets/Scenes/WorldPrototype.unity, show Game and press Play. Face along the starting XR rig heading, toward world -Z. The Blender set loads automatically. Look for the dock, first island, water, panoramic sky, buildings, sailboat and individual trees. The order comes from the producer. Wait for world revision 1 and 229 objects. F5 replays and replaces the landscape, including any previous landmark edits. Cancel or Escape during replay restores the prior committed set. The Starter Assets environment and four teleport anchors have been removed from WorldPrototype. The XR rig starts on the Lantern dock. An invisible 10 by 5 metre footing supports teleportation there. It stays fixed if the visual mesh is edited. The desktop loading screen fades when the first dock mesh arrives, leaving the rest of the world visible as it forms. Classic sky controls affect the backdrop separately. Reset scenery returns to the painted sky.

The automatic opening replays **already authored** Blender data. It reads one frame at a time with deliberate pacing. [Landscape] logs time to first mesh submission and commit. Submission does not measure visible pixels or headset latency. The smaller editable mesh workspace has its own revision and collider/grab rules. The landscape meshes are visual. The separate dock footing is the only added locomotion surface. Scene edits are session-only.

## Separate agent-directed finishes

The desktop **AI Finish - PAID** action sends one request for changes to existing named surface regions. See [the house conversion test](../WorldAgent/INFERENCE.md). It does not create, replace or name objects. Stable IDs for all entities and mandatory model-supplied names on creation and replacement are requirements for future tools, documented in [the prototype guide](../../WORLD_PROTOTYPE.md).

## Local request and live producer

Use a trusted Windows development PC. Type a non-sensitive description and click **F2 > World file** or press **F4** outside the field. **Send submits a paid world request** under the normal desktop configuration. The World action only writes a local request. It doesn't start an agent or send to OpenAI. The button also accepts the current transcript in immersive mode if a transcription source has already supplied one. No voice provider is configured here.

World writes WorldExchange/landscape/request.json containing the prompt, unique requestId, revision, stable IDs, parent IDs, triangle counts, tint and local poses. Text and geometry remain on disk after the request. Keep the folder private and outside source control. Preserve rosebrick.jsonl here. It is the local castle design. Back it up privately before clearing any exchange files. This is a trusted local spool with no authentication. A process with write access can change the visible world during an open transaction. No socket listener is started by Unity for this path.

For a manual test, wait for revision 1, type a description, click F2 > World file, then from the project root run the following once within 180 seconds.

```powershell
python -B Tools/Cove/edit.py --tint lighthouse 287EEB --move sailboat 1 0 0
```

Expect a blue tower and the boat one metre farther left as viewed from the initial -Z heading, then a new world revision. Positive X is initial screen left. Move uses parent-local metres. Tint replaces the entire landmark's atlas with a solid finish. This command supplies explicit values. It does not interpret the typed sentence. Replaying the set restores the original finish. The command reports file submission only. Verify the revision and appearance in Game.

An agent or development producer can import publish.py without Blender. Read current(), reason about the prompt and landmarks externally, then construct Writer(request). Send pose(id, [x,y,z], yawDegrees, uniformScale), tint(id, [r,g,b]) or replace(id, vertices) and finally commit(), or cancel(). One operation of each kind per ID is allowed. Replacements keep the target root, its pose, children and current finish. Use the current atlas. A playground requires actual new geometry. The regression uses a triangle only to test the replacement contract. Targets include lighthouse under beacon, house under boathouse, sailboat, and trunk IDs. The request does not yet include gaze, camera history, spatial grounding or raw geometry.

Alternatively publish a whole new set. Call atlas(rgb) first. Call mesh(id, origin, vertices, parent='') as each new piece is built. Send sky(rgb) once and commit(). This is a full replacement with rollback. Atlas is 512×512 and panorama 1024×512, uncompressed sRGB RGB24 bytes, bottom row first. Vertices are consecutive triangle corners (local X,Y,Z,U,V), Y up, clockwise front, no shared indices. UVs are in [0,1]. The backdrop uses a full equirectangular image. The reference exporter converts Blender XYZ to Unity (-X,Z,-Y) and reverses faces. Its landmark extraction is tailored to the saved file, including the tree naming convention. Use the general Writer for other sets. The tool can write each part well before the next part exists.

Each frame goes through a temporary file then rename into the request's ID folder. Unity consumes the next numbered .part only. Header is little-endian LWS1, 32 ASCII request ID bytes, int32 revision, int32 sequence, uint8 operation. See publish.py and Assets/WorldCreation/LandscapeStream.cs for the exact payloads. Out-of-order files wait for their predecessor. Invalid IDs, bad sequence or revision, malformed frames, invalid poses, missing parents, non-finite coordinates, collapsed triangles or resource overflow abort the preview. Preview state rolls back on Cancel, 180 seconds idle or 600 seconds total. A missing open marker means stop writing. A fresh request reports the next committed snapshot.

Limits are 300 frames, 256 geometry objects, hierarchy depth four below roots, 24,000 display vertices per object and 150,000 per set. These are decorative surfaces, including intentionally open and double-sided geometry. This contract does not certify solid volumes, physical reach, absence of intersections, or walkable space for arbitrary sets. It accepts no executable code, external URLs or asset paths. The independent paid mesh path retains its stricter edge, fan, orientation, volume and closure checks.

## Blender source

Lantern Sound.blend is a saved copy from a separate Blender 5.3 session with the original default scene preserved. Select Lantern Sound and use the Landing view camera. Landing.png is a local Blender Cycles reference. Blender authored the geometry, painted atlas, UVs and distant panorama. Unity renders the exported triangles and textures with URP and its own lighting. Blender lights and camera are reference-only. No cloud texture synthesis was used.

For this build the configured MCP client expected localhost port 9877 and protocol 23. The user's active Blender MCP add-on was protocol 16 on loopback 9876. The agent used its local JSON command interface directly after verifying the separate default scene. No installation, add-on upgrade, settings change or cloud generator. Unity never calls Blender's Python execution endpoint. The saved world works without Blender running.

author.py is the reproducible source for a fresh default GUI session only. Do not rerun over work in progress. To export edits from the supplied scene, run publish.py in Blender as a file with Lantern Sound active. This replaces Tools/Cove/Lantern.lws. For a live request with a trusted agent in Blender, import the same module and invoke publish(Writer(current())). That iterates existing scene elements, it doesn't infer a new design. Keep unrelated files and secrets out of the exchange. The Windows player would need the Tools/Cove/Lantern.lws sidecar beside its executable under the same relative path. No packaging or build changes were made.

## Offline checks and next milestones

From the project root run ./Tools/MountainSuite/Verify.ps1. It compiles the runtime and Play tests in scratch from local cached references and exercises the actual bundle, C# frame reader and separate synthetic Python producer. In Unity Test Runner, PlayMode, run LakeOverlookHasNoInteractionOrPhysicsAndReleasesMeshes and BrickPixelsChangeAndBadSurfaceKeepsPriorMesh for actual runtime assertions. For the separate one-request paid test see ../WorldAgent/INFERENCE.md.

The target is headset speech to an agent that selects objects, creates assets and issues edits against current state. The interface need not use MCP. Voice routing, automatic agent invocation, accurate viewer-relative references, creating a playground on demand, animated motion, object-attached spatial audio, persistent saves, in-headset property tools and headset performance remain future work.
