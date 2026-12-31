# World Prototype · PC development and standalone Quest target

**Revised Lantern Sound** — Open WorldPrototype with Play off and choose **Tools → Lantern Sound → Explore saved world**. Open Game, click the view outside the panel, right-drag to look, middle-drag to pan, WASD to move and Home to reset. Stay in Play to inspect the result. Ordinary editor Play still opens the original baseline. Quest loads the revised saved design at startup. Replaying the bundle is offline. See [what is generated and what is authored](Tools/QuestStage/Artwork.md).

**Quest 3** — [Standalone controls, privacy and verification](Tools/QuestStage/README.md). Use the Quest 3 Prototype profile with WorldPrototype enabled. On Quest hold right B, speak and release to apply a paid edit. In the captions build, A cancels listening. Hold A during an edit to cancel. Partial text appears when supplied by the recognizer. Android performs local transcription. OpenAI receives the resulting text and the same world context as desktop. The desktop text path remains available.

**Windows landscape** — [Lantern Sound, local handoff and edit tests](Tools/Cove/README.md). Opening Play replays the Blender set. [Free text world edits](Tools/WorldAgent/INFERENCE.md) use **Send** (paid). Enter inserts a newline. F2 > World file or F4 writes a local request. These paths use independent revisions.

**Desktop geometry replacement** — [Agent-directed house rebuild](Tools/WorldAgent/INFERENCE.md). Rebuild house - PAID authorizes one replacement at the existing house site. The new landmark keeps ID house and gets a model-supplied name. Named component IDs and finishes survive in session state. AI Finish remains a separate surface tool. The user verified the original live Astra wall finish. The user also verified the live 40-part Rosebrick Castle rebuild. The conversational path has run live in the Unity editor, including architecture replacement and generated materials.

## Required entity identity contract (not yet implemented across all tools)

Every entity must have a stable unique ID. The LLM must also supply a meaningful human-readable name for every object or entity it creates or replaces. Both ID and name must be validated, retained in world state and available to later requests. Names may be ambiguous. Resolve them to IDs, ask for clarification if needed, and keep links valid when changing an entity in place. This applies to future creation and replacement tools. The current finish tool can only change existing named regions. It cannot assign identities, name entities or establish general object recognition.

## Authoring capability goal

The requirement is broad agent access to world authoring comparable to Blender MCP. MCP itself is optional. The agent should inspect the actual scene, choose and chain tools, create and replace named entities, modify topology and materials, manipulate existing components, evaluate results, and refine a design as the user watches. Future work includes selection from headset context, asset import and export, modifiers and booleans, custom shading, lighting, animation, object-attached sound, undo and cross-session state. The current bounded data operations do not expose Blender Python, a general tool loop, or these full capabilities.

The intended interaction is headset voice to an agent that builds validated, editable models. The working development path is PC text input. Unity on Windows calls OpenAI, validates streamed geometry and renders on the PC. The user has observed real provider preview geometry and an offline replay commit. The separate Astra solid mesh generation and rebuild paths still need interactive verification.

| Component | Current location and status |
| --- | --- |
| Input | PC text and Play Mode tests. The separate Windows keyword recognizer handles fixed commands. Standalone Quest uses Android on-device push-to-talk. Windows Link uses paid cloud transcription on release. There is no continuous voice-to-agent stream. |
| Inference | OpenAI cloud. The direct PC candidate is gpt-6.3-astra. No self-hosted model, local general agent or new backend. |
| Mesh and interaction | C# on the Unity runtime host. Streaming, pre-commit validation, rollback, scene revisions, grab and transforms. |
| Windows storage | Plaintext Local AppData file read on submission. The key is not a Unity asset. |
| Quest Link | The PC runs Unity and renders stereo frames. The headset displays them and provides tracking and controls. Microphone routing and headset performance are unverified. |
| Standalone Quest | Intended to run Unity, validation, assembly and rendering on the headset. Android storage, input and agent integration now live in Assets. Build, USB update, private enrollment and app startup verified. See the Quest notes for test scope. |
| Test harness | Windows Editor. See [offline and paid Game view tests](Tools/WorldAgent/INFERENCE.md). The optional Python geometry bridge uses PC loopback only. |

An optional host-assisted architecture could put the agent and Blender on the **same workstation**. Quest could stream microphone audio to that host and receive indexed geometry for local rendering, or Link could carry PC-rendered frames. The first option would need a new authenticated transport, session handling and backpressure. Blender/MCP is not installed or connected by this work. The existing Blender script is an offline example. A host-side generator could send coarse geometry before refining it. Waiting for a complete export delays the first preview. Measure speech latency, first usable patch, validation and rendering separately before choosing a deployment.

## Connect a local geometry producer

**Windows desktop Scene agent sends a paid OpenAI request when you click Send** when using the direct provider with the private plaintext key file. See [setup and diagnostics](Tools/WorldAgent/INFERENCE.md). F7 and F8 are optional local development tools. Quest uses the voice interface described above.

In Windows Play Mode choose **Local input** in the Scene agent panel or press **F7**. Use the displayed port with the [local producer walkthrough](Tools/WorldAgent/LOCAL_PRODUCER.md). The optional Python example computes successive strips while Unity is running. **Stop local** closes the loopback socket and releases the normal tools. Only enable it on a trusted PC. Any local process can connect while it is enabled. No provider, voice capture or inference is part of this demo.

## Watch the mountain form on desktop

1. Open `Assets/Scenes/WorldPrototype.unity` and press Play. Use the mouse in the Game view, in the Scene agent palette. The rightmost **Mountain** button builds an editable mesh. The older **Classic tools** scenery buttons change the sky only.
2. Start with a fresh session for the clearest view. Optionally click **Example** once and wait for the vessel to finish. The ridge is centered at Z 2.46 m, behind the vessel's default position.
3. Click **Mountain**. The left foothill should grow toward the main summit and the right flank. Watch the patch number and indexed vertex count. The first strip has 36 vertices. Click **Cancel** before the last patch and confirm the preview disappears without changing the part count, revision or focus.
4. Click **Mountain** again and let all 26 patches finish. Expect about three seconds plus frame scheduling. The HUD then shows submission timings. One new `ridge_…` part should take focus, with one revision increment. Use Up/Down for depth or Left/Right for scale. A repeated completed run uses the same location, so move the first ridge or restart Play to avoid overlap.

This is an offline, deterministic terrain preset. No external generator, speech input or language model drives it. Arbitrary spoken descriptions remain the goal for PC rendering through Quest Link. The older Example and F6/F9 workflows are still separate.

## Try incremental construction

Open `Assets/Scenes/WorldPrototype.unity` in Unity 6000.0.85f2 and press Play. Use the mouse in the Game view or an XR controller ray and trigger in the in-world palette. These tests require no sign-in, microphone, Blender or provider. Stay seated.

1. Choose **Coil**. The orange tube should grow on the left. Watch the patch counter and vertex count. Patch 1 has 24 vertices. The generator has yet to compute the later rows.
2. Choose **Cancel** midway. The incomplete mesh should disappear. The committed count, focus and revision should stay as they were. Restart Coil and let it finish. It should commit once after 80 patches, with 972 vertices and 1,920 triangles. Demo IDs have a session counter, so cancelling can leave a gap.
3. Choose **Sheet**. A turquoise wavy panel should grow on the right from 50 to 1,225 vertices over 48 patches, finishing with 2,304 triangles. The coil remains. Each demo starts at its own fixed location, so repeating one can overlap its predecessor.
4. Before completion there is no grab or enabled collider on the preview. After completion use grip to move the object. On desktop use Up/Down for depth and Left/Right for scale. Check that the same mesh remains visible. Grabbing a committed object during another stream invalidates that stream.
5. Try **Example** separately to compare with the original complete Blender import. That path deliberately reveals an already available mesh. **Classic tools** still provides the earlier primitive/scenery controls.

Coil and Sheet intentionally wait at least 30 ms (Coil) or 50 ms (Sheet) between computations, with at most one patch per frame. This gives roughly 2.4 seconds plus frame scheduling. The HUD reports elapsed milliseconds from stream start to first Unity mesh submission and final commit. Those measurements include pacing, but do not measure photons, GPU completion, Link latency or AI time. A real source can produce at frame rate without the demo waits.

## Link and headset microphone checklist for later

- Use a Link-capable Windows PC with a working Quest Link session, a connected Quest 3 and a working PC OpenXR runtime. Verify that Unity sees the headset and both controllers before testing. This project's Standalone XR loader points at OpenXR and its Touch and Touch Plus profiles are enabled. No OS, XR or build setting was changed for these checks.
- Run WorldPrototype in the Windows editor through Link. Verify both-eye rendering, controller selection, cancellation, frame timing and grip/release. Check the headset view separately from the desktop mirror. The unchanged shared build list still points at SampleScene. A later Windows player would need WorldPrototype included in its active profile. No Android APK is needed for this path.
- For a later authorized voice test, confirm Quest microphone forwarding, an accessible corresponding Windows recording endpoint, OS mic permission and correct physical pickup from the headset. A name match cannot verify where audio originates. Leave the mic off if routing is uncertain. No machine settings were configured or microphone opened in development.
- On Windows Link only, press B to identify the unique named Oculus or Quest microphone, check the device, then hold B within ten seconds to confirm and speak. Ambiguous labels block capture. The Link path never requests the default Windows input.
- On Link, releasing B sends the bounded audio clip to OpenAI for paid transcription and continues automatically into the paid edit. A cancels, and unfinished clips expire at 12 seconds. Cancelling cannot recall a sent request or reverse charges. Standalone Quest uses on-device speech instead.

## Other development paths


1. Click **Example** once. A folded teal vessel called `fluted` should form about 1.12 m ahead over 2.4 seconds. Check the focus ID, part count and revision. A second import with that ID is rejected.
2. Press **Up** to move the focused model 10 cm farther away, **Down** for nearer, **Right** to enlarge by 10% or **Left** to shrink by 10%. These manual controls use the same validation as provider edits. In XR use the ray and trigger to choose buttons. Grip and release a completed part to move it and set focus. No walking is required.
3. For offline testing use Example, Coil, Sheet or Mountain. Send and buttons marked PAID can incur charges. Press F2 outside the field for the offline examples.
4. To exercise a full request and response locally in the **Editor only**, type any description such as "Hang two interlocking pieces beside the vessel" and press **F6**. This explicitly writes the text, current focus, revision, ID and part metadata to project-local `WorldExchange/request.json`. Review the file. From the project root run the following command, then press **F9** in the Game view.

```powershell
python -B Tools/WorldAgent/bind_plan.py Tools/WorldAgent/links.txt
```

This binds an independently built geometry fixture to the pending request. It always returns the two rings regardless of text. To try another edit, select the draft in the field with Ctrl+A and delete it, type a follow-up, press F6 again and run the following before F9.

```powershell
python -B Tools/WorldAgent/bind_plan.py Tools/WorldAgent/edit.txt
```

The second file shifts and resizes the right link and changes the finish on the left. Press F9 again to verify the stale plan cannot replay. You can supply your own reviewed operation file. F6 and F9 are development aids excluded from players. These explicit files persist until removed and may contain personal text. Keep them out of source control. Models and focus are session-only.

**Classic tools** returns to the existing cube, sphere, tree, deletion and scenery palette. Legacy typed commands still work there. Legacy objects and scenery stay outside the model editing namespace. The old Windows keyword code is disconnected. There is no non-XR microphone shortcut.

## Cloud setup boundary

See [provider setup and operations](Tools/WorldAgent/README.md). The Unity client and an optional hosted Python relay implementation are included. Deployment, access control, short-lived app login, model choice, billing and live tests remain outstanding. A provider API key alone does not wire up the app. Never put provider secrets in the Unity project, APK, Resources, URLs or local request files. The PC runs Unity. The offline stream demos require no other service.

## Geometry, state and limits

- `ModelStage` anchors a small workspace to the camera at first request, with +X right, +Y up and +Z away along the initial horizontal view. It does not follow subsequent head turns. Stable IDs, poses, colors, focus and geometry survive incremental requests in the session. Grabbing or changing a pose while waiting invalidates the pending plan. Release before sending.
- `WorldPlan` validates the complete operation list on a copy before scene changes. IDs only address agent-created parts. There is no arbitrary code execution, URL fetch, file path operation or access to the XR rig. Syntax, numbers, indices, degenerate faces, revisions, operation counts and geometry budgets are checked. No manifold, intersection, accessibility or real-room clearance guarantee is made. Keep physical movement minimal.
- The model sees IDs, colors, poses and counts, plus focus and the current description. It does not see raw meshes, an image, room scan or conversation history. Resolving "it" relies on that context and provider behavior. There is no verified conversational memory. A new surface or other world edit uses general geometry. There is no water-specific command or fluid simulation.
- The existing F9/Example path draws triangles progressively from a validated, fully received plan. Append keeps the existing prefix. This is **local reveal**, with additional edits possible in later requests. The new incremental path uses separate [ordered mesh chunks](Tools/WorldAgent/STREAMING.md). There is no live model token stream, skeletal rig, animation import, persistent motion, physics simulation or undo. Each completed part uses a bounding-box collider and a kinematic XR grab.
- The importer accepts indexed geometry, not arbitrary runtime FBX, OBJ, GLB or .blend files. The included Blender exporter converts evaluated meshes offline. It does not retain textures, armatures, action tracks, hierarchy or multi-material assignments. One RGB tint and optional local finish per editable part.

## Verification

See [stream protocol and measured results](Tools/WorldAgent/STREAMING.md) for desktop probe steps, Blender and agent integration, test names and limitations. In Unity Test Runner run EditMode CommandTests, PlanTests, StreamTests and TerrainTests. PlayMode BuilderTests contains the existing tests plus ChunksRenderImmediatelyAndCommitThePreview and MountainCancelsThenCommitsOneEditablePart. Running these tests does not require a live provider. The separate relay request tests run with `python -B Tools/WorldAgent/test_relay.py`.
