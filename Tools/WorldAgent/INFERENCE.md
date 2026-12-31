# Direct text to one editable mesh

## Desktop free text world agent

Open WorldPrototype on Windows and enter Play. Wait for world 1 / 229 items. Leave Local input off. Click the scenery to leave the text field, then press **F3** for a free validated replay of WorldExchange/landscape/rosebrick.jsonl (keep a private backup). Wait for world 2. **Inspect island** toggles an overhead view. **Shift+F3** runs an optional offline profile example on the island. Skip it for the paid test. F5 outside the field reloads Lantern Sound and discards session edits. Press F3 again after resetting.

Click the text field. Enter adds a line. Try "Make a water-filled moat around Rosebrick Castle by recessing the island mesh. Preserve the castle and all other objects." Or "Move the sailboat one metre left and turn the lighthouse blue." **Send** immediately starts a paid request and sends the text and scene snapshot to https://api.openai.com/v1/responses via the Windows file below. No automatic retry. Model gpt-6.3-astra, medium reasoning, 8192 output tokens including reasoning, 120 seconds HTTP timeout. Using the rates below, 12000 uncached input and 1000 output tokens would cost $0.136, or $0.424 at full output with the same input. This is illustrative. Keep prompts non-sensitive. Development diagnostics can retain model responses.

Watch elapsed time, streamed previews and world revision. During generation Cancel or Esc stops the request and discards its previews. When the free-text agent or Mesh demo finishes, the preview waits for **Keep changes** or **Roll back**. A later invalid operation or interrupted stream offers **Keep partial** for completed validated operations only. An unfinished assembly is excluded. There is no automatic timeout during review. Esc is ignored during review. Keeping advances the revision once. There is no undo history after keeping. Legacy tools have their own commit behavior. Cancellation cannot recall data or charges. Edits are session-only. The model sees IDs, parent relationships, anchors, sizes, local centers, available names and surface regions, not a camera view or full geometry. Ambiguity or unsupported output can fail. A valid edit can still differ from intent.

WorldActions accepts up to 12 operations, 40 named parts total, 256 entities and 150000 display corners. It can create and replace named leaf meshes with indexed closed solids and extrusions, change poses and finishes, deform existing vertices with a local falloff brush, and split and extrude profile bands on flat single-atlas meshes using a second mesh as reference. The latter clips vertically through layers, checks sampled support and child anchors, and can add a flat overlay. It is a visual mesh operation with no guarantee of watertight cuts, clearance or self-intersection freedom. No fluid simulation, collision or walkability changes. Voice, arbitrary shaders, particles, scene lighting control and full environment synthesis are outside this test. Press F2 outside the field for the earlier separate workflows.

### Recovery in the desktop free-text agent

The free-text world agent accepts signed 32-bit integer millimetres. The old +/-5.5 m site and +/-6 m parameter limits, and the intermediate +/-22 m proposal, no longer apply. Geometry and anchors may cross all six display planes. There is no separate floor or ceiling restriction. The validation path for handheld props still has its own 2 m radius and the legacy Rebuild house tool still has its dedicated site. Unity float precision, representable numbers and render distance still matter. Use local coordinates near the anchor to retain fine detail.

For closed solids use box, radial, extrude or mesh with indexed v and f arrays. For an open floor or irregular shell use surfaceMesh with the same indexed arrays. Open sheets are two-sided, may have boundary edges and need no fake thickness. Both require valid triangles, consistent orientation after repair, valid indices and manifold vertex fans. Arbitrary non-manifold meshes are not supported. Each indexed part has up to 64 vertices and 120 triangles within the stream record budget. The order, per-request, part, complexity, topology and total scene budgets are prototype safeguards, not inherent Unity limits.

#### World box

Edit Assets/WorldCreation/Resources/LanternBounds.json for the next startup. In Play select World Builder > Lake overlook and adjust World Half Size in metres. Defaults are X=256 Y=256 Z=256 around world zero (512 m full width). Positive values only. The box clips a separate world-space display copy. It intersects triangles with each plane, interpolates UVs, and caps generated solids using the containment and winding of their planar cut contours. Concave regions, separated sections and holes use the original boundary vertices and interpolated UVs along the clipped walls. Interior bridges join holes to an outer contour for triangulation. The cap gets planar UVs. After each cut, the display mesh must have paired edges and a single closed fan at every welded vertex. The source MeshFilter and IDs are unchanged. Expand the box or move the source back to recover the clipped portion in the same session. This is not persistent world saving. The camera, sky, UI, dock collision surface and separate handheld stage are outside this display system. Imported triangle soup and open sheets remain open at cuts. A cut exactly through a saddle can produce several boundary paths meeting at one point. With coincident positions welded, those paths do not define a unique single manifold cap. The clipper reports the object and one-based part number and hides just that display part. Other material slots and later edits remain available. Move the box face slightly away from the singularity or enlarge the box to see the source again. Coincident boundaries, self-intersections, and details below float precision can also defeat clipping. The clipper does not perturb a plane, fill a tunnel or modify the source as a fallback. No collision geometry is generated.

The decoder now skips recoverable semantic failures and continues consuming the same provider stream. A failed assembly is discarded as a unit through its end marker. Completed edits before and after it stay available for review. Unknown targets report the operation and sequence, and out-of-range geometry reports target, part, axis, coordinate and limit. The console lists skipped actions and pending previews. A missing end, malformed JSON, transport error, unconfirmed completion, stale revision, exhausted budget or more than six rejected operations can still stop processing. Unsafe or incomplete geometry cannot be kept.

After a confirmed partial response choose **Keep partial**, **Roll back**, or, when offered, **Replan - PAID**. Replan sends one additional billable request with the original prompt and snapshot, pending edit summaries, rejection details and remaining budgets. It does not send a new draft. Approved previews stay pending and operation conflicts are checked across attempts. No automatic paid retry. The extra request has the same model and token cap and may fail to solve the request. Both attempts share 12 operation and 40 part attempts, including rejected attempts. Review the combined result before keeping it. Cancelling during generation discards the whole transaction.

### Offline rollback regression

In Unity open Window > General > Test Runner, select PlayMode, and run only WorldCreation.Tests.BuilderTests.LocalCastleProfileAndAgentRollback. This uses the local Lantern Sound file, the saved Rosebrick Castle design and synthetic responses. It checks explicit keep and discard, a disconnect, an unknown ID after a valid move, an incomplete assembly, continuation after a geometry rejection, a mocked repair and rollback, duplicate confirmation, a single 1200 m wide lunar sheet, a solid spanning negative and positive heights, resizing the box and preservation of unrelated objects. It also forces a singular first slot beside valid holed, disjoint and concave cuts, applies another edit, changes the box, then compares the recovered source vertices, indices and UVs. It does not exercise the payment path, UI clicks or headset input. Tools/MountainSuite/Verify.ps1 independently checks cross-sectional area, opening samples, paired edges, volume and recovery on all six sides. If the castle file is absent the test is skipped.

## Desktop agent-directed house replacement

In Windows Play Mode open WorldPrototype, wait for Lantern Sound world 1 / 229 items, leave Local input off and click the text field. Type the following without Enter.

> I would like to change that wood house to a rich person's brick castle. Replace the entire building with a lavish new design, a dramatically different silhouette and ornate architectural details. Choose the layout and give the building and its parts descriptive names. Keep the island and everything else intact.

Click **Rebuild house - PAID** in the F2 drawer once. One direct OpenAI Responses request uses gpt-6.3-astra, medium reasoning, 8,192 maximum output tokens including reasoning, the same Windows file described below and a 120 second HTTP timeout. No automatic retry. At $40 per million output tokens, the output portion can cost up to $0.32768 plus input charges. Failed or cancelled requests can still cost money. AI Finish changes surfaces, F2 > New mesh - PAID creates a separate small model, and World opens the local exchange.

The model gets the text, current house name and regions, the site bounds and a data-only tool schema. It has no screenshot, gaze, original vertex dump, arbitrary code access or Blender connection. The button authorizes only the house anchor. There is no castle template or phrase matcher. The model supplies a replacement name and 4–40 distinct solid parts using boxes, tapered radial solids, convex profile extrusions or explicit closed indexed triangle meshes. It selects finishes and RGB tints. X is positive left from the starting view, Y up and +Z toward the viewer. The envelope is 4.8 m wide, Y -0.25 to 5.4 m, Z -1.65 to 2.45 m. Custom meshes are limited to 64 vertices and 120 triangles each. Total display budget is 12,000 corners subject to world capacity.

Watch the elapsed timer, first replacement mass, additional parts and final world revision. Console entries beginning [World build] include submitted geometry counts and elapsed milliseconds, not measured display latency. Escape or Cancel before commit restores the old mesh and material bindings. The full result requires the final commit record, matching response text and confirmed completion. World 2, mesh 0 and 229 landmarks are expected from a fresh replay. Verify the house silhouette changed while the island, lighthouse and boat stayed intact. F5 after commit restores the original full landscape and resets all session edits.

The top-level ID house, parent and placement persist. The model supplies the display name and unique local part IDs and names. Parts are addressable submeshes such as house.east_wing, not independent transform objects. AI Finish can subsequently target their materials. The local world snapshot carries displayName and componentIds/componentNames. Name checks enforce syntax, reject common placeholders and duplicates, and cannot judge semantic quality. Rebuilding again replaces the component list. The older generic mesh and local producer tools do not yet enforce the full naming policy.

Each part is validated for bounds, topology, orientation and volume. At least one grounded mass is required. This does not guarantee beauty, structural integrity, exact prompt compliance, absence of intersections or that all decorations are supported. Model errors may abort a paid run. The credential-free Play Mode test RebuildRestoresOrReplacesOnlyTheSelectedLandmark covers a different synthetic structure, disconnect, cancellation and commit. DirectProbe.ps1 tests the real decoder against mocked HTTP.

## Desktop AI Finish • one user-started world edit

In WorldPrototype enter Play on Windows with the desktop Game panel and Local input off. Wait for Lantern Sound to finish (world 1, 229 objects, mesh 0). Click the text field and type this exact line without pressing Enter.

> Convert the house from a log house to a brick house.

Click **AI Finish - PAID** in the F2 drawer once. This button starts one real Responses request immediately. F2 > New mesh - PAID routes to the separate new-mesh workflow. World is a local handoff. No automatic retry. The existing private Windows file described below is read at submission.

AI Finish uses gpt-6.3-astra, low reasoning, stream true, store false, 1,536 output tokens including reasoning, 120 second HTTP timeout. Standard rates at implementation were $8 per million uncached input and $40 per million output tokens. At 500 uncached input and 300 output tokens that is $0.016. At 500 input and the full cap it is $0.06544. These are examples. Billing depends on actual tokens, caching and account rates. Errors and cancelled requests can incur charges.

The app supplies instructions, the typed text and the available named surface regions with current finishes. No image, full world dump, user pose or microphone data. The model directs set_surface operations using compact JSON lines with target, surface, tileMm and tint. The app chooses no conversion based on request keywords. One to four distinct catalog targets, one of six local finishes, 500–3200 mm per tile and six hex tint digits. The physical brick tile includes staggered courses and mortar. Changes use local projected UVs. Only the original Lantern Sound atlas has region metadata. Tinted or replaced landmarks are excluded. This is a bounded model-directed action format, without an MCP connection or remote execution.

The top status shows elapsed time, then the actual selected region and a brief emissive highlight on confirmation. Check [World edit] preview in Console. Expected target house.walls, surface brick, 14 triangles covering walls and gables. Success should leave all other regions unchanged, world 2, 229 items and mesh 0. The model may choose differently. Validation checks allowed operations and revision, not subjective prompt fidelity. Cancel or Escape before commit restores all edited materials and UVs. Failure or incomplete output also rolls back. F5 afterwards replays the complete original world, losing all landscape edits. The house conversion changes the surface, not the shape.

Run ./Tools/WorldAgent/DirectProbe.ps1 for synthetic HTTP and response tests and ./Tools/MountainSuite/Verify.ps1 for offline scene checks and compilation. The credential-free Unity Play Mode regression FinishRollsBackThenCommitsOnlyWalls uses synthetic response lines and checks rollback and submesh preservation.

## Windows Play Mode • paid on submission

The direct PC app and LIVE PAID suite use **gpt-6.3-astra** with medium reasoning and 8,192 maximum output tokens. [Model support and pricing](https://developers.openai.com/api/docs/models/gpt-6.3-astra) list standard short-context rates of $8 per million uncached input and $40 per million output tokens. That makes the capped output portion about $0.328, plus input. [Reasoning tokens](https://developers.openai.com/api/docs/guides/reasoning) share this budget. Check current prices, billing and model access first. This is a candidate configuration, not a measured improvement over mini.

The direct adapter uses [Responses streaming](https://developers.openai.com/api/reference/resources/responses/streaming-events/). It ignores reasoning events and excludes reasoning items from the final message selection. Only a single completed assistant output matching the streamed geometry text can commit. Although the model supports Structured Outputs, a single JSON document would change our newline-delimited batch protocol. The sender requests plain text and the client checks the schema and topology locally. There is no automatic model fallback.

1. The Windows app and optional Python tool both use the same plaintext file in the current user's Local AppData folder. On this PC the intended location is `C:\Users\brand\AppData\Local\QuestWorldPrototype\openai-key.txt`. Create the folder privately in Explorer if needed. Save only the OpenAI key on one line as UTF-8 with or without BOM. No quotes, spaces, labels or extra lines. Check the filename is not doubled. The software never creates, edits or removes this file. Never put it under the project, in a synced folder or in Unity.
2. Review billing and model access below. Use desktop Game view in `Assets/Scenes/WorldPrototype.unity`. Select **Scene agent**, leave **Local input off**, and open Unity's Console. In the default Windows configuration **F2 > New mesh - PAID immediately submits one billable mesh request**. There is no follow-up confirmation, Python process, relay, automatic retry or hotkey needed. A separately connected provider takes precedence.
3. Type a short non-sensitive prompt, e.g. “A small faceted ridge with two unequal peaks. Use 3 batches, fewer than 40 vertices and 65 triangles.” Click **F2 > New mesh - PAID** once. Don't also press Enter. Each submission can cost money even if the geometry is rejected, interrupted or cancelled. Offline Example and Mountain remain independent.
4. Watch the patch count and final revision. Cancel discards a preview. A completed mesh takes focus. A Unity console line starting with [OpenAI] confirms submission, not network success. Check [OpenAI response] and [World creation] for details. Check the revision before another paid submission.
5. To disable file use, remove the file privately in Explorer. This does not revoke a key, wipe backups or halt an already submitted request. Anyone able to read that file, backups, process memory or a debugger can recover it. Use a private, trusted profile. No Windows encryption is applied.

Unity loads the file on submission after local validation and sends the key only as an HTTPS authorization header to the fixed OpenAI Responses endpoint. Redirects are disabled. Only the typed description, design instructions and model settings go into the body. UnityWebRequest feeds a bounded SSE reader, QuestMesh and the existing ModelStage / MeshAssembly validator. A preview is pushed before requesting the next chunk. Final publication requires matching text and completion, valid topology and stable scene revision. The PC app allows 120 seconds for HTTP, 10 seconds between preview patches and 135 seconds overall. These are cancellation limits, not expected latency.

### Surface data and local worlds

The first record may also contain "surface" with one exact ID from plain, stone, wood, grass, sand, brick or metal. The current instructions ask the model to select one. Old streams without it use a small whole-word fallback, then plain. Unknown, non-string or repeated fields are rejected. Typed batch diagnostics and offline replay allow the validated ID. No downloaded textures or material graphs. Textured objects use local procedural 128×128 sRGB mipmapped tiles. Dominant-axis projection repeats three times per local metre with hard face seams and no authored UV islands. Display vertices split per triangle and count toward 4,096 per object and 12,000 total. Logical topology stays shared for validation. Paint multiplies the texture. Surface changes persist through placement edits.

The plan operation is surface id finish after end, with plain to clear. The legacy Blender exporter reads an optional world_surface custom property. QW1 BEGIN accepts an optional finish after the nine pose values. Full Blender-authored atlas, UVs, panorama and landmark editing use the separate [local world path](../Cove/README.md). Direct Astra still produces one object, without a landscape tool connection.

### Solid or open

The direct protocol requires a boolean `solid` in record zero only, alongside `seq`, `v`, `f` and `last`. The model chooses this from the description. For deliberate sheets or open surfaces, `false` keeps the supplied topology and displays both sides. For ordinary objects ask for a closed solid with sides and a base. The decision is made by the provider, so prompt fidelity is not guaranteed.

With `true`, the app accepts a single connected closed shell with nonzero volume and corrects a globally inward orientation. A suitable open disk can also become a solid. The builder checks a consistent projection and a simple projected boundary, creates a reversed back and stitches the rim. It targets 22% of the largest span for depth, subject to available space. The front may translate by up to 100 mm per axis to fit. It never scales the source. Final geometry must pass a fresh validator, remain in bounds and fit the original 192-vertex and 384-triangle limits. Unsupported folds, extra boundary loops, disconnected bodies and over-budget closures fail before commit. This is not a general triangle self-intersection or manufacturing-certification test.

Generated solids use split render vertices for flat normals. The editable mesh keeps shared indices. The display budget applies independently. Previews and open surfaces render both sides. Runtime material copies provide a small tint-based light floor without modifying the shared material asset. The watchable test has a key light and opposing fill. No production scene light settings change.

## Reading the provider response

In Windows Editor and development builds, **[Mesh batch]** records the typed integer geometry before correction, including the original order of triangle indices. Each line has the local request ID, zero-based sequence and numeric data. This works even if the stream stops before a terminal response. Malformed records that fail schema, type or batch-size checks may have only a failure reason. No prompts, keys or headers belong in these records. Keep the geometry private.

- **[Mesh winding]** reports the number of new triangles reversed and the first affected edge and faces. The adapter solves neighboring orientations within the whole incoming batch against fixed previous faces. For an isolated component it retains the first supplied winding. This cannot determine the intended outside of an arbitrary open surface. A third face on an edge, duplicate triangle, contradictory constraints, degenerate face or disconnected final vertex fan still fails validation.
- **[Mesh fit]** reports a local translation in millimetres. The direct adapter still requests XYZ in ±400 mm. It can correct a source origin error of up to 100 mm per axis by moving the entire uncommitted preview, including earlier vertices, by the minimum required offset. No face edits, clipping or scaling are used for this correction. Raw coordinates beyond ±500 mm or any overall axis span over 800 mm fail. The output stays inside ±400 mm. Earlier committed objects never move. The separate Python producer remains strict at ±400 mm.
- **[Mesh rejection]** and **[World creation]** identify the failing batch or validation rule. Triangle labels such as t32 in the winding solver use zero-based global indices. The independent assembly validator also guards revisions, scene budgets and topology.

For offline reproduction run `./Tools/WorldAgent/DirectProbe.ps1 -Replay` in PowerShell from the project root. After the prompt, supply only the complete `[Mesh batch] {...}` message lines for a single request starting at seq 0, one per line, then a blank line. Exclude timestamps, stack traces and other logs. This wraps the geometry in synthetic events and uses a fake HTTP transport with the real parser and mesh validator. It cannot restore missing batches or reproduce billing, network or rendering behavior. A partial set that passes geometry checks still lacks a final batch.

## Watchable PC regressions

Outside Play, keep the Game tab visible. Under **Tools → World Prototype**, choose one of the following. Each offline run starts its own temporary test scene. There is no key access or provider request.

- **Watch Mountain - Offline captured ridge** replays the original four geometry batches with synthetic timing and an explicit solid flag. The original 23 vertices and 30 triangles form a folded disk with 14 boundary edges. After the Y correction, the general closure pass adds a back and sides, producing 46 logical vertices and 88 triangles. The test checks depth, preview promotion, a 15 cm move and the orbit. The probe verifies every original relative position and front triangle, paired edges, outward volume and projected area along all three axes.
- **Watch Mountain - Offline** intentionally reverses all 16 triangles of the second band. The corrected model must match the clean 33-vertex, 56-triangle fixture in the offline probe.
- **Watch Mountain - Offline non-manifold rollback** submits a third face on edge 1–8 after a 16-vertex preview. The preview must disappear with zero committed parts and revision zero.

**Watch Mountain - LIVE PAID (one request)** starts the automated PC test with Astra and spends real API usage. No second confirmation. The test asks for a stone surface and a solid result. Watch the first patch, revision 1, 15 cm movement to revision 2 and orbit in an isolated scene. The test checks the texture binding, UV count and surface name as well as geometry. A mismatch may fail the test even after a valid geometric commit. Run `./Tools/MountainSuite/Verify.ps1` for socket-free fixture checks and scratch compilation of the Editor assemblies. Run `./Tools/WorldAgent/DirectProbe.ps1` for synthetic provider tests. The older diagnostic replay tool treats untagged archived batches as open for compatibility.

The earlier Python message “Provider stream error” identifies an SSE `error` event. It does not identify the code or message. The previous code discarded those details. No evidence yet establishes quota, authentication, streaming eligibility, a request parameter, or output-token exhaustion as the cause.

The direct adapter prints redacted JSON for parsed provider errors, failure, refusal, incomplete and completed events, including nested code/message/parameter details when supplied. HTTP error JSON is also reported. Malformed or unparseable bodies are withheld. It does not dump the authorization header, raw wire bytes or every delta. Output may be split into 6,000-character fragments. The response can contain sensitive generated content, IDs and account information. Unity can persist Console output in its logs. Treat them as private and inspect any excerpts before sharing. Redaction cannot recognize arbitrary transformed secrets. Never put credentials in a prompt.

- HTTP 401 or invalid_api_key means check the private file and key validity. HTTP 403 or model_not_found calls for checking project and model access.
- HTTP 429 can mean rate limits or exhausted quota. Inspect the returned code. Do not infer billing trouble from a generic event.
- unsupported_value / unsupported_parameter calls for checking the returned parameter. A missing code can still have a useful message.
- response.incomplete with max_output_tokens indicates truncation. content_filter and refusals are distinct. A stream disconnect, invalid batch, topology error or unsupported event also prevents publication.

## Optional Python development harness

The remaining sections describe only the standalone Python tool, which retains mini, its original four-field schema and the smaller token budget. None of those settings select the direct Unity model.

The following sections apply to the separate Python producer. Nothing here is required for normal Windows paid buttons. To share a draft explicitly with local processes, type it then click outside the field, press F8 twice within eight seconds, and add `--from-app` to the producer command. Any local client can collect the one-shot draft. F7 accepts geometry without sharing text. The paid Python CLI retains its own SEND confirmation and hidden manual entry. Add `--use-key-file` for the same plaintext file.

## Try it without a provider

1. Start Play in `Assets/Scenes/WorldPrototype.unity`. Choose **Local input** in Scene agent or press **F7**. Only enable this on a trusted PC. Any local process can use the temporary loopback port. Replace 51234 below with the displayed port.
2. Run the first line in PowerShell. Refocus the Game view within three seconds. Leave Play unpaused. Run the second line afterwards to inspect the committed scene.

```powershell
python -B Tools/WorldAgent/infer.py 51234 --id mock_1 --wait 3
python -B Tools/WorldAgent/producer.py 51234 state --wait 3
```

3. Expect seven preview acknowledgements and one commit, 54 vertices, 96 triangles, focus on mock_1 and one revision increment. The mock generates rows during execution with a deliberate 220 ms delay per batch. It never interprets text. The pale blue mesh is centered at (0, 0, 1.25) in workspace metres. Repeated runs overlap.
4. Repeat with `--id mock_2` and interrupt the terminal with Ctrl+C after the first acknowledgement, or use **Cancel** in Unity during preview. Check that mock_1 remains and mock_2 is absent. Unity cancellation closes the listener. Re-enable and read the new port before querying state. **Stop local** returns control to the ordinary tools. Try moving or resizing the focused object.

## OpenAI requirements and alternative terminal-only prompt

Only after choosing this provider and approving costs, the candidate needs API project billing, access to [GPT-5.4 mini](https://developers.openai.com/api/docs/models/gpt-5.4-mini), and HTTPS access to `https://api.openai.com/v1/responses` with [Responses streaming](https://developers.openai.com/api/docs/guides/streaming-responses). See the [API quickstart](https://developers.openai.com/api/docs/quickstart). This does not use the Codex login or a ChatGPT conversation. The Python harness needs no SDK, relay or Blender.

1. Enable Local input as above. In a private interactive PowerShell console, the future command for **one billable request** is

```powershell
python -B Tools/WorldAgent/infer.py 51234 --id live_1 --provider openai --model gpt-5.4-mini --allow-paid --wait 3
```

2. Type a non-sensitive single-object description (1–600 printable characters, up to 1,600 UTF-8 bytes). The description is visible locally. Only exact `SEND` proceeds to the hidden runtime prompt. Ctrl+C exits. Private entry uses `getpass` with echo fallback disabled. Keep secrets out of chat, command arguments, environment variables, source, logs and Unity. Manual entry never saves a file. The optional file flag works here too.
3. Refocus Unity during the wait. The client checks the current scene before sending anything to the provider. Use an unused ID of 1–32 lowercase ASCII letters, digits, hyphens or underscores. If Local input expired, restart with the new port. The provider receives the authorization header, model settings, fixed geometry instructions and typed description. Scene data, audio, images and IDs stay local. `store=false` does not promise zero provider retention.
4. Watch the preview counters and verify state afterwards. Check the printed token usage if returned. A rejected mesh, timeout or cancellation can still cost money. There are no automatic retries. The local bridge detects disconnects independently. Stopping Unity input may only be noticed by Python on the next bridge exchange. Ctrl+C also stops the producer and closes the provider connection.

At the [listed standard rates](https://developers.openai.com/api/docs/models/gpt-5.4-mini) of $0.75 per million uncached input tokens and $4.50 per million output tokens, 1,000 input plus the 3,072 output cap would cost about $0.0146. Actual input includes instructions and framing. This example is **not a spending limit**. Check current prices before use. Numeric geometry consumes many tokens and may truncate before the geometry limits. The adapter requests reasoning effort `none`, no tools and streaming text.

## Trust and transaction boundaries

The model supplies only newline-delimited ASCII JSON. The following illustrates a minimal valid pair of records.

```jsonl
{"seq":0,"v":[[-100,0,0],[0,100,0],[100,0,0]],"f":[[0,1,2]],"last":false}
{"seq":1,"v":[[0,-100,0]],"f":[[0,2,3]],"last":true}
```

- Exactly four fields. Sequential from zero, 2–16 batches, only the final one marked true. Each carries 0–32 new XYZ integer points in millimetres within ±400 per axis and 1–64 indexed triangles. Global zero-based indices can reference earlier or current vertices. +X right, +Y up, +Z away. Clockwise outside. Total at most 192 vertices and 384 triangles. Preflight reserves headroom for the full budget.
- The adapter reads [SSE events](https://developers.openai.com/api/reference/resources/responses/streaming-events/) in sequence, joining split records and processing complete lines immediately. No full-plan fallback. Each nonfinal line goes through the [QW1 validator](LOCAL_PRODUCER.md) and waits for matching ID, request, revision, sequence and counts. Unity owns topology, bounds and scene limits. No model-provided commands, paths, URLs, IDs, transforms or executable content are used.
- The final batch waits for matching text-done and completed events with a single completed assistant text item. A final newline is optional. Extra items, refusals, unexpected events, incomplete output, invalid topology or acknowledgement mismatches fail closed before commit. The strict event subset can reject otherwise legal provider responses. No guarantee of watertightness, visual quality or prompt fidelity.
- Limits include 4,096 characters per record, 24,576 total text characters, 8,192 events, 64 KiB per SSE line and 2 MiB of SSE data. An 8-second HTTPS socket timeout and 45-second elapsed checks between reads and submissions apply. Blocking I/O can extend elapsed time. The local bridge can expire sooner, including 10 seconds between geometry updates. A slow model may fail.
- On interruption before commit, Python attempts cancellation and the bridge discards unfinished work on disconnect or timeout. Previously committed meshes remain. Once COMMIT is sent, a lost reply leaves the outcome uncertain. Query state before retrying. A successful commit advances the revision once.

## Repeatable tests

Run `python -B Tools/WorldAgent/test_private_file.py` for temporary synthetic files and mocked requests. Run `./Tools/WorldAgent/DirectProbe.ps1` for the direct adapter against a fake Unity transport, fake serialization, synthetic SSE and the real validator. No sockets are used in either test. The first probe below is socket-free and includes synthetic app draft and sanitized error tests. The other two open local sockets.

```powershell
./Tools/WorldAgent/ProducerProbe.ps1 -Inference
./Tools/WorldAgent/ProducerProbe.ps1 -Inference -Loopback
./Tools/WorldAgent/ProducerProbe.ps1
```

The first runs without sockets via standard I/O. The second includes the local TCP server, abrupt disconnect and the paced CLI. The third runs existing bridge regressions. Each compiles the production C# protocol and validators with the installed Unity compiler and runs them under Mono with an in-memory stage. Tests include one-character fragments that require each prior acknowledgement before producing the next batch, malformed events, bad geometry, stale revision, interruption and lost commit acknowledgement.

`first_ack_ms` and `commit_ack_ms` start after scene preflight, excluding typing and optional wait. Live measurements would include provider time. These measure receiver acceptance, not displayed pixels. No live inference, free-form accuracy, speech capture, Quest microphone routing, headset interaction or Quest Link rendering has been verified by these tests. The intended target remains PC rendering with Quest Link and future Quest microphone input.
