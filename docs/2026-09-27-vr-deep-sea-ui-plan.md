# VR Deep Sea Glass UI Implementation Plan

> **For agentic workers:** Implement the approved VR UI design task-by-task. Use the Unity Edit Mode and Play Mode tools for Unity changes and validation.

**Goal:** Improve the VR world-space HUD readability and finish in the approved deep-sea glass cockpit style without changing experiment or critical-safety behavior.

**Architecture:** Keep the current `VRWorldSpaceUI` component and `VRUIStyle` helper. Refine the shared visual tokens and the existing canvas presentation sizing/placement only; keep all serialized panel references, event subscriptions, and state transitions intact.

**Tech Stack:** Tuanjie 1.10.3, Unity C#, TextMeshPro, Unity UI, existing `VRUIStyle`.

---

## File map

- `Assets/Scripts/UI/VRUIStyle.cs`: shared palette, panel tint, typography and button styling.
- `Assets/Scripts/UI/VRWorldSpaceUI.cs`: world-space canvas size, scale, camera distance and height; no workflow changes.
- `Assets/Scripts/UI/VRStepFocusDirector.cs`: dynamically generated single-step HUD card, progress bar, typography and camera-follow placement; no workflow changes.
- `Assets/Scripts/AI/DangerWarningController.cs`: read-only behavior reference; do not change unless regression testing reveals an actual visual integration bug.
- `docs/2026-09-27-vr-deep-sea-ui-design.md`: approved visual spec; read-only during implementation.

## Task 1: Refine deep-sea glass visual tokens

**Files:**
- Modify: `Assets/Scripts/UI/VRUIStyle.cs`

- [ ] Record the current palette and style behavior in a small Edit Mode script inspection before editing.
- [ ] Adjust only existing visual tokens to the approved deep navy / teal glass palette: panel base, raised panel, soft panel, hairline, accent, and accent-bright.
- [ ] Preserve danger red/orange, warning amber, success green, font fallback resolution, and icon selection behavior.
- [ ] Recompile `Assembly-CSharp.csproj`; expected exit code 0.
- [ ] Recheck serialized-independent style values through Unity Editor scripting.

## Task 2: Refine the dynamic single-step HUD

**Files:**
- Modify: `Assets/Scripts/UI/VRStepFocusDirector.cs`

- [ ] Preserve step focus, reagent visibility, keyboard shortcut and showcase behavior.
- [ ] Apply the shared deep-sea glass panel style, teal/danger state colors, stronger outline/shadow and larger readable card spacing to the generated HUD.
- [ ] Keep the HUD World Space, camera-following, sorting order and existing step text data unchanged.
- [ ] Recompile `Assembly-CSharp.csproj`; expected exit code 0.

## Task 3: Improve VR world-space panel framing

**Files:**
- Modify: `Assets/Scripts/UI/VRWorldSpaceUI.cs`

- [ ] Preserve all serialized public references and existing `FollowActiveCamera` target formula.
- [ ] Adjust only `cameraDistance`, `cameraHeight`, `SetupCanvas` scale and reference dimensions to increase readable area while remaining centered in front of the camera.
- [ ] Keep the canvas World Space, retain the main panel transform relationship, and do not move or reconfigure the scene Main Camera.
- [ ] Recompile `Assembly-CSharp.csproj`; expected exit code 0.
- [ ] Save the active scene only if Unity marks scene objects dirty as a direct result of the approved visual settings; do not save unrelated runtime state.

## Task 3: Verify runtime UI and safety overlay

**Files:**
- Runtime verification only; no additional files expected.

- [ ] Clear the Unity Console before runtime testing.
- [ ] In Play Mode, report structured values for `VRWorldSpaceUI`, `Canvas.renderMode`, canvas dimensions/scale, panel camera distance, and active workflow page.
- [ ] Confirm the VR panel remains camera-following and experiment progress/step text still updates.
- [ ] Trigger a controlled Critical warning through `DangerWarningController`; confirm the critical panel still takes precedence and dismisses/restores its prior page through existing safety flow.
- [ ] Stop Play Mode after verification and read the fresh Console. Record unrelated existing warnings separately; investigate any new TMP missing-glyph or layout exceptions.

## Task 4: Final verification

- [ ] Run `dotnet build "Assembly-CSharp.csproj" --no-restore --verbosity quiet`; expected exit code 0.
- [ ] Confirm the active scene is not dirty or save only the intentional approved presentation changes.
- [ ] Confirm the Codely Bridge editor errors are not introduced by the UI changes.
- [ ] Do not claim final visual quality without a Play Mode runtime check; if visual capture is unavailable, report structured runtime evidence and the limitation.
