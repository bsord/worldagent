# Provider and model interchange

For incremental polygons use [the manual text producer](INFERENCE.md). It runs separately from the complete-plan examples below and defaults to an offline fixture.

## Primary runtime

Windows Unity renders to Quest Link. See [incremental construction](STREAMING.md) for the separate pull-based scene path. The hosted examples below still return a complete operation list. Link carries VR frames, independent of how geometry reaches Unity.

## Local process option

Use the [opt-in geometry bridge](LOCAL_PRODUCER.md) to drive the validated scene from a local process during Play. No model connection or relay is required for that path.

## What runs where

`ISceneProvider.Generate` accepts a SceneRequest and returns a validated-by-client plan via callback. `ITranscriber.Transcribe` accepts mono PCM16 WAV and returns final text. Implement each as an IEnumerator, calling one success or failure callback on the main thread before it finishes. Unity's `HttpsWorldProvider` implements both. The PC can run a local geometry source alongside a separate transcription endpoint. Voice input is intended to come from the Quest mic through Link.

**The supplied relay is source code only.** It is a Python standard-library function for a hosted HTTP API with payload v2 events and a JWT authorizer. It has no desktop server or automatic deployment. For future integration, after the user approves the services and costs:

1. Host `relay.handler` in an isolated Python function behind authenticated HTTPS POST routes `/speech` and `/scene`. Use a root mapping with those exact raw paths. Preserve binary WAV as base64 in the event. Set gateway and function timeouts appropriately for model latency. Limit request sizes, per-user rates, concurrency and spend. Disable body/header logging. Require a trusted issuer, audience and authorized users at the gateway. Block direct invocation and public function URLs. The handler trusts authorizer-injected claims. Do not pass arbitrary HTTP JSON directly as an event.
2. Configure only the hosted function with secret-manager injection for `OPENAI_API_KEY`, and set `SCENE_MODEL` to a text model supporting Responses and `TRANSCRIPTION_MODEL` to a WAV-capable transcription model returning JSON text. Keep `ENABLE_BILLABLE_CALLS` unset until intentionally enabling paid requests with the value `yes`. No keys were inspected, created or configured. The adapter posts to [Responses](https://developers.openai.com/api/reference/resources/responses/methods/create/) and [audio transcriptions](https://developers.openai.com/api/docs/guides/speech-to-text/) with no tools or code execution. It requests store=false for Responses. This does not establish a provider-wide retention guarantee.
3. Integrate an app sign-in flow that obtains short-lived gateway access tokens. After WorldBuilder.Start and sign-in, invoke the equivalent of this method from the app session bootstrap. Supply the public HTTPS root and a function returning the current user token in memory. Sign-in, provisioning and renewal are not included. There is no token input field, automatic key discovery or credential in this repository.

```csharp
void ConnectSession(string relayOrigin, System.Func<string> currentAccessToken)
{
    var agent = UnityEngine.Object.FindFirstObjectByType<WorldCreation.SceneAgent>();
    var relay = new WorldCreation.HttpsWorldProvider(relayOrigin, currentAccessToken);
    agent.Connect(relay, relay);
}
```

4. Exercise the disconnected, denied, timeout, malformed, cancellation and stale-response paths before testing paid calls. Transcript review is separate from the model request. The scene plan is applied automatically on validation. The relay never accepts executable model output. A user token authenticates to the gateway only, never directly to OpenAI.

The installed Codex CLI exposes [non-interactive execution](https://learn.chatgpt.com/docs/non-interactive-mode), including stdin and last-message output. It was not used as an inference provider. That route would require explicit authorization and a separate adapter. The [API quickstart](https://developers.openai.com/api/docs/quickstart) covers separate API onboarding.

## Wire contract

`POST /speech` accepts mono 16-bit WAV up to 12 seconds and returns plain UTF-8 final text, up to 1200 characters. `POST /scene` accepts UTF-8 JSON with requestId (32 hex), integer revision, prompt, focus and objects. Each object includes id, color, pose, vertices and triangles. The last two fields are counts. The reply is plain text with the matching request ID and revision, one operation per line and a mandatory final commit. The relay supplies the envelope. Example response for a hypothetical matching request:

```text
world 0123456789abcdef0123456789abcdef 0
mesh folded 15BCAC 0 0 1.25 0 0 0 1 1 1
ring 8 0 -.18 0 .16 .16 0
ring 8 .04 0 0 .21 .14 20
ring 8 0 .15 0 .06 .07 40
end
focus folded
commit
```

Geometry operations begin with `mesh NEW_ID RRGGBB POSE`, `replace ID` or `append ID`. Finish each block with `end`. A pose contains position XYZ in metres, Euler XYZ in degrees and scale XYZ. Supply local `v x y z` vertices and clockwise `f a b c` triangles with zero-based indices local to that block. Alternatively, `ring N x y z radiusX radiusZ twistDegrees` lofts consecutive equal-sided horizontal cross-sections with 3–48 sides. Rings have no automatic caps. Place them bottom to top.

Single-line edits are `pose ID POSE`, `shift ID dx dy dz`, `scale ID factor`, `paint ID RRGGBB`, `remove ID` and `focus ID`. The last non-removal edit takes focus. Use stable IDs of 1–32 lowercase ASCII letters, digits, underscore or hyphen. A response of `clarify` inside the envelope asks for another description without applying an edit.

Budgets are 262144 response bytes, 12500 lines, 256 characters per operation or geometry line, 32 edits, 24 parts, 4096 vertices and 8192 triangles per part, 12000 vertices and 16000 triangles total. Position limits are ±3 m horizontally and ±2 m vertically from the anchor. Positive scale is 0.05–6 per axis and scaled radius is at most 2 m from the part pivot. This is for compact low-poly work. An invalid plan must be corrected and resubmitted.

## Offline import

Use Blender's own importers to prepare trusted local assets, adjust pivots and scale and save a working copy. In Blender coordinates +X is right, +Y is forward and +Z is up. The exporter bakes transforms around each object origin and swaps winding where needed. It exports render-enabled mesh objects, one per ID, with object viewport RGB. Set the output to a new path.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --offline-mode --disable-autoexec 'C:/path/to/source.blend' --python-exit-code 1 --python Tools/WorldAgent/export_mesh.py -- 'C:/path/to/parts.txt'
```

Use the F6/bind_plan/F9 development path in the main guide to load the result. For an offline packaged test asset, use a TextAsset in Resources and the same Begin/Apply code as ImportExample. No Blender process is launched by Unity. The separate `make_examples.py` regenerates the two shipped fixtures and overwrites those fixture files only.
