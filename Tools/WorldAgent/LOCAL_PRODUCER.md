# Local producer for Unity Play Mode

This is an opt-in, single-client geometry interface on the Windows PC running Unity. The same PC renders the scene through Quest Link. F7 carries numeric geometry, IDs, poses, RGB colors and control messages. The separate [F8 workflow](INFERENCE.md) also shares one typed draft via `QW1 DRAFT`. Only use that on a trusted PC. Any local client can collect that draft once. It is UTF-8 encoded as base64 with a scene revision. F7 rejects DRAFT. Neither mode accepts keys, files or code.

## Run from the project root

1. Open `Assets/Scenes/WorldPrototype.unity` and enter Play Mode. In Scene agent choose **Local input** or press **F7** in the desktop Game view. Use the button with the controller ray in VR. Note the temporary port in the bottom line. It starts off and must be enabled for each session.
2. In a separate PowerShell window, replace 51234 with that port. The optional wait gives you time to refocus Unity. Leave Play running and unpaused so Update can handle the requests.

```powershell
python -B Tools/WorldAgent/producer.py 51234 state --wait 3
python -B Tools/WorldAgent/producer.py 51234 demo --wait 3
```

3. Look for an orange twisted surface on the left followed by a teal wavy panel on the right. Watch the patch and revision counters. Each commits once and becomes grabbable. Each is calculated by a Python generator, one row after the preceding acknowledgment. They are deterministic test inputs. No text is interpreted.
4. To test rollback, run the demo with `--prefix retry` and interrupt Python with Ctrl+C during a partial build. Any completed parts remain. Check `state` again. **Cancel**, **Stop local**, F7 or Esc close the listener and discard unfinished work. If a previous run committed the same IDs use a fresh prefix. Repeating the demo at the same locations can overlap existing models.
5. After **Stop local**, try moving the focused object with Up/Down and resizing with Left/Right. Local input reserves the builder while enabled and invalidates a pending F6 request. Switch it off before using other commands. XR grabs of completed models remain available. A scene revision change invalidates a pending stream.

**Trust boundary.** Only enable on a trusted PC. A temporary port is not authentication. Other local processes can read the editable model summaries or create meshes while enabled. The socket binds exclusively to IPv4 127.0.0.1 on an OS-assigned port. No wildcard, LAN listener, forwarding or firewall change is required. It closes on editor pause, app pause, disabling the agent, exiting Play, 120 seconds of inactivity or ten minutes total. Re-enable to get a new port.

## Drive it as an agent

See [streamed text to one mesh](INFERENCE.md) for an external adapter using this protocol, a deterministic offline test and a separately gated OpenAI candidate.

A trusted local tool can import `Producer` from `Tools/WorldAgent/producer.py` and expose only state, begin, submit and cancel to a planner. The planner should inspect the focus and revision, choose a new stable ID, and submit bounded numeric data. Keep keys, model services and arbitrary executable code out of Unity. An agent can generate each row itself, or feed a trusted parametric tool with control points. There is no automatic Codex, Blender or live AI connection.

For example, with the working directory set to Tools/WorldAgent and an active port, this creates an open two-triangle panel. Coordinates are metres in the model workspace. +X is right, +Y up and +Z forward relative to the initial workspace heading.

```python
from contextlib import closing
from producer import Producer

with closing(Producer(51234)) as tool:
    scene = tool.state()
    tool.begin("panel_a", "62D4E0", [0,0,1.25, 0,0,0, 1,1,1], scene["revision"])
    ack = tool.submit([(0,0,0), (0,.25,0), (.25,0,0)], [(0,1,2)])
    assert ack["preview"]["next"] == 1
    result = tool.submit([(.25,.25,0)], [(2,1,3)], final=True)
    print(result["revision"], result["focus"])
```

Use `tool.cancel()` in place of a final batch to abort. A planner that needs a second part starts another transaction with the returned revision. This version adds new IDs only. The existing full-plan interface still supports edits and removals.

### Codex boundary

The installed Codex CLI has an [exec mode](https://learn.chatgpt.com/docs/non-interactive-mode) with stdin and last-message output. A session already authorized to run local tools could drive the Python client just like a human, subject to its sandbox's loopback access. The socket and client require no API key or paid request. Starting another Codex inference job is separate and may consume account quota or incur charges. No login state, credentials or entitlement were inspected. No installed Ollama or LM Studio CLI or usable local model was established. There is no verified no-cost free-form inference path here.

## QW1 protocol

One printable ASCII command per line, LF terminated, 65,535 bytes maximum before LF. Wait for one JSON line before sending another. No HTTP, binary payloads, CRLF, pipelining or script evaluation. All numeric fields use invariant decimal formatting. Angle brackets below mark fields, not literal characters.

```text
QW1 STATE
QW1 BEGIN <revision> <id> <RRGGBB> <x y z rx ry rz sx sy sz>
QW1 PATCH <requestId> <revision> <id> <sequence> <nv> <nt> <xyz triples> <triangle index triples>
QW1 COMMIT <requestId> <revision> <id> <sequence> <nv> <nt> <xyz triples> <triangle index triples>
QW1 CANCEL <requestId> <revision> <id> <next sequence>
```

- STATE returns committed part summaries only in objects, including IDs, current poses, colors and vertex/triangle counts. Preview metadata is separate. Poses are position, Euler degrees, scale. IDs are 1–32 lowercase ASCII letters, digits, dashes or underscores.
- BEGIN checks revision, ID availability, color and pose. Use the returned preview.requestId, fixed base revision, matching ID and preview.next (initially 0) for every batch. The request ID correlates a build and does not grant access.
- PATCH accepts a nonfinal batch. COMMIT **includes the last batch** and can be the first for a small mesh. Reserve at least one triangle for it. nv counts new vertices and nt counts new triangles. Global indices start at zero for this part and may reuse earlier vertices. The final acknowledgment confirms promotion of the same preview and exactly one revision increment.
- Replies contain ok, message, revision, focus, objects and preview. An active preview reports requestId, id, next, vertices and triangles. An invalid operation aborts the transaction. A protocol error, timeout or broken pipe can close the client socket. Reconnect and ask for STATE before retrying. A commit already processed survives even if the client loses its acknowledgment.
- One frame is handled at a time with nonblocking socket I/O on the game loop. A partial line or stalled write expires in 5 seconds, an idle peer in 30. Builds expire after 10 seconds without an accepted batch or 60 seconds total. STATE polling does not extend the build deadline. A disconnected client loses only its unfinished preview. The listener remains available until disabled or expired.
- The same [mesh validator](STREAMING.md) enforces at most 128 batches, 256 new vertices and 512 triangles per batch, 4,096 vertices and 8,192 triangles per part, and 24 parts / 12,000 vertices / 16,000 triangles in the scene. It checks finite coordinates, index ranges, area, winding, edge sharing and final vertex fans. It does not detect every spatial collision or self-intersection.

## Reproduce the headless integration checks

```powershell
& ./Tools/WorldAgent/ProducerProbe.ps1
```

The script compiles a temporary C# console host using the editor's existing compiler and Mono. It does not launch Unity. A separate Python process drives the production loopback transport, request handler, MeshAssembly, WorldPlan commit and snapshot code. The test host substitutes in-memory previews for Unity GameObjects. It checks 32 successive batches for each of two geometries, stale revision, conflicting ID, sequence gap, stale transaction, face errors, numerical and size bounds, explicit cancel, partial-frame disconnect, oversize frame, timeout and reconnection. It runs the standalone demo CLI in another process and checks that the first two objects are unchanged. No authentication or cloud operations are needed.

Unity Test Runner PlayMode includes `ProducerSessionPromotesPreviewAndRollsBackConflict` for the actual ModelStage and XR grab components. It exercises the protocol handler in process. The separate Play walkthrough above checks Unity's live socket lifecycle.
