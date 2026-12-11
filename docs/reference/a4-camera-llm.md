# Assignment A4: passthrough camera frames to the LLM

The A4 code lives only on branch `assignment/a4` (commit `c0f9655`, based on `main`, not on
`feature/v1`). This page summarises it so the v2 plan can build on it without checking that
branch out. Phase 0 of [../v2-plan.md](../v2-plan.md) brings the code onto `feature/v2`, and
phase 3 ("Eyes") builds object detection on it.

## What it does

The A3 "talking cube" listens to the user, transcribes them, asks an LLM and speaks the reply.
A4 gives it eyes. When the user speaks, the app captures the current passthrough camera frame
and sends it with their words, so they can ask about what they are looking at.

## Files changed in `c0f9655`

| File | Change |
| --- | --- |
| `Assets/Script/A4CameraFrameProvider.cs` (new, ~95 lines) | Reads Meta Passthrough Camera Access (PCA). It shows the live feed on an optional debug `RawImage`. `CaptureFrameAsync(token)` waits up to `startTimeoutSeconds` for the camera to play, blits to a temporary `RenderTexture`, reads it back with `AsyncGPUReadback` (no frame stall), and returns a new RGBA32 `Texture2D`. The caller owns and destroys it. |
| `Assets/Script/A3TalkingCube.cs` | Before the chat call, it captures a snapshot, encodes it to JPG (quality 75) as base64, and replaces the *last* user message in a deep-cloned copy of the history with a `[image_url, text]` content array. The stored history stays text-only, so images aren't re-sent every turn. The system prompt now says the cube can see through the headset camera. |
| `Packages/manifest.json` | Adds `com.unity.ai.inference` **2.3.0** (Unity Inference Engine, formerly Sentis) for on-device object detection. It was added but not yet used in A4. |

## Setup it needs

- The **PassthroughCameraAccess** building block in the scene, assigned to the provider.
- **Passthrough Camera Access** enabled on `OVRManager`.
- The Android permission `horizonos.permission.HEADSET_CAMERA`, granted at runtime.
- An AI Gateway key for `AIGatewayHelpers`. **Do not put it in a serialized field.** An earlier
  key leaked that way (see the README security note). Phase 0 moves secrets to a git-ignored
  config.

## What v2 reuses

- `CaptureFrameAsync` becomes `MRExitReady.Vision.CameraFeed`. For detection, prefer feeding the
  GPU texture (`PassthroughCameraAccess.GetTexture()`) straight to Inference Engine. Use the CPU
  readback only for snapshots (for example the stretch LLM hazard summary).
- The image-message pattern (base64 JPG in an `image_url` content part, history kept
  text-only) is the template for any LLM call that includes a picture.
