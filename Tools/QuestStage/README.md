# Lantern Sound on Quest 3

The old panel sources in this tools folder are archival. Never overwrite Assets with them. The active code lives in Assets/WorldCreation, Assets/Plugins/Android and Assets/Editor/QuestVoiceManifest.cs.

## Standalone controls

Use the Quest 3 Prototype Android profile with WorldPrototype enabled. The APK includes Resources/Lantern.bytes, a byte-for-byte copy of Tools/Cove/Lantern.lws. The original remains available on PC. Quest loads the revised landscape and automatically replays six validated design transactions from Resources/Gallery to reach 231 items at revision 7, offline. Stay within your physical play area. The existing XRI rig supports stick movement, turning and dock teleport. The original 10 by 5 metre dock (13 by 6.8 metres after showcase replay) has edges to constrain virtual locomotion. Distant scenery and new meshes do not automatically become walking surfaces.

Hold right B. If prompted, allow microphone access and hold B again. Wait for Listening, speak, then release within 12 seconds. A cancels speech. A successful final result goes directly into the same world agent as desktop typing. A complete validated edit is applied automatically. Cancelling does not reverse charges. Session edits are lost on app restart or update.

**Costs and privacy.** Standalone uses Android's on-device speech recognizer. There is no automatic remote fallback. Release with recognized text authorizes a paid OpenAI Responses request using gpt-6.3-astra, medium reasoning, streaming and up to 8192 output tokens. This includes text, agent instructions and the usual world inventory. The standalone adapter does not send audio to OpenAI. Image requests can additionally incur up to two OpenAI Images calls. See [artwork and limits](Artwork.md). Availability and partial text depend on the headset's speech service and language. Transcripts are visible to anyone viewing or casting the display. The Windows desktop keeps typed input and Send. Windows Link is separate and also sends audio for paid OpenAI transcription after mic confirmation and release.

### Captions build

The caption build requests intermediate hypotheses and polls about every 45 ms during recognition. They can change. Only a final result after release can trigger a request. The pill shows the latest text while speaking, then briefly pages the final wording. During an edit, hold A for 0.75 seconds to cancel. If only some work passed, press B to keep the validated subset or hold A to discard it. If there is nothing valid to retain, the panel returns to ready. The earlier LanternVoice APK uses immediate A cancellation and has no live text.

The mesh builder accepts simple concave and convex extrusion outlines and normalizes redundant points. Crossings and zero-area shapes are rejected. A rejected data part on the headset no longer erases valid siblings when an assembly ends correctly. Invalid topology cannot be published. Unfinished groups, malformed streams, resource failures and unsafe runtime failures still have safeguards. Desktop retains its existing review and replan workflow.

## Conversation and scene tools

Hold B for each turn. Follow-ups receive the latest three turns, including relevant live IDs and outcomes, in addition to the normal scene inventory. The last six requests and answers stay in app memory for this session. X on the left controller browses from newest to oldest. Y closes. Responses and applied actions cycle within a turn. Uncertain targets can prompt a question without changing the revision. This is language-based reference resolution, with no gaze or camera input.

Try “Create a pirate ship”, “Turn it around”, then “Delete it”. Confirm the reply or check history before relying on a pronoun. Explicit exact-ID deletion applies to both generated and original entities. It removes the mesh and its component regions while retaining separately identified children in place. A collection combined into one mesh is deleted as a unit. There is no post-commit undo. Cancel while the request is underway to restore the preview. A missing transport completion cannot authorize a deletion. Session resets restore the packaged scene.

The gallery launch flag lantern_gallery replays the validated model design and generated images, with no paid call. No flag loads the normal Lantern Sound baseline. Both use the same editable scene runtime.

## Private provisioning

No secret is included in source or APK. The normal Windows slot reads %LOCALAPPDATA%\QuestWorldPrototype\openai-key.txt. Provisioning the headset requires a separate approved USB operation. An explicit setup launch temporarily disables voice and exposes a fresh public encryption key in the app-specific external files directory. SealQuest wraps a random AES-256-GCM key with RSA-3072 OAEP SHA-256. Only the encrypted envelope goes to the device. QuestSetup accepts one envelope for up to two minutes, checks vault round-trip and deletes the exchange key file and ciphertext. Normal launches do not import files.

The destination is Context.getNoBackupFilesDir()/world.prototype.openai.v1 under com.UnityTechnologies.com.unity.template.urpblank. The vault uses a separate Android Keystore AES-GCM key. Clearing app data removes local state and requires new enrollment. Revoke the provider key separately if compromised. The Windows source remains plaintext. Protect the PC, ADB host, USB connection and headset profile. The flow assumes a trusted developer machine and authorized device. Shared-profile access can spend money. Process memory and compromised/debuggable systems remain risks. Build and Run to a new filename still updates the same package ID and ends an active session.

## Verification

- Tools/QuestStage/VerifyVoice.ps1 compiles the plugin and runs synthetic controller, caption, legacy Link HTTP, envelope and scene integrity checks. SealQuest with no arguments uses only synthetic bytes.
- Tools/MountainSuite/Verify.ps1 exercises mesh and world validation including concave outlines, retained parts and continuation. Tools/WorldAgent/DirectProbe.ps1 uses a synthetic transport.
- Device checks are separate. Verify speech permission, tracking, available languages, intermediate captions, release timing, cancellation, comfort, performance and a final applied edit. A PC test cannot establish these.
