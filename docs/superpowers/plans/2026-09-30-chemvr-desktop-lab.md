# ChemVR Desktop Lab Implementation Plan

> **For agentic workers:** Execute these tasks inline in order; preserve existing XR and safety behavior.

**Goal:** Fix desktop UI overlap, provide a fixed view and one focused station per each of the eight experiments.

**Architecture:** Reuse DesktopDemoController for screen HUD and selection, ChemVRExperimentStage for visibility, ChemVRStationRef for station mapping, and ChemVRLabStationsSetup for editor-authored station content. Disable camera-follow VR canvases only when XR display is inactive. Keep Live2D behind a compatibility and license gate.

**Tech Stack:** Tuanjie 2022.3.62t15, Unity C#, Built-in RP, UGUI/TMP, existing XRI assets.

### Task 1 — Single desktop HUD and fixed camera
Files: modify `Assets/Scripts/UI/DesktopDemoController.cs`, `DesktopMouseLabController.cs`, `VRWorldSpaceUI.cs`, `VRStepFocusDirector.cs`.
- Hide the world-space VR canvas and step-follow HUD only in desktop mode; retain all XR behavior.
- Lock desktop look/move while keeping pointer-based equipment interaction available.
- Show a selection page with all available experiments; after selection switch immediately to a fixed station camera and one experiment HUD. Preserve danger-modal exclusivity.

### Task 2 — Eight isolated experiment stations
Files: modify `Assets/Scripts/UI/ChemVRExperimentStage.cs`, `Assets/Scripts/Environment/ChemVRStationRef.cs`, `Assets/Editor/Quest/ChemVRLabStationsSetup.cs`.
- Map all eight experiment IDs to separate station roots and usable existing glassware/reagent prefabs.
- Add preview/selection visibility so only the selected station, its mentor and props are active; restore selection view when returning.
- Prefer existing reagent bottle prefabs over procedural cylinder assemblies; preserve .meta GUIDs and scene references.
- Inspect current reaction visuals and use only a style-compatible, clearly licensed free effect if the library contains a suitable match; do not import unrelated semantic fallback assets.

### Task 3 — Mentor interaction and asset gate
Files: modify `Assets/Scripts/UI/ChemVRGuideProjector.cs` and station setup only after confirming existing assets.
- Add distinct start and step-by-step spoken guidance actions; reuse existing female TTS service.
- Do not add Live2D SDK or model assets until Tuanjie compatibility, runtime publication terms and model-art licensing are verified. If not verified, leave this part blocked and ask before substituting static/generated portraits.

### Task 4 — Verify
- Refresh Unity once after each authoring batch; resolve compile errors before Play Mode.
- Run `dotnet build Assembly-CSharp.csproj --no-restore` and `dotnet build Assembly-CSharp-Editor.csproj --no-restore`.
- In Play Mode inspect structured state for all eight IDs, active station counts, camera lock, HUD count and danger modal; manually exercise mentor guidance and TTS. Save `Assets/Scenes/ChemVRMain.unity` before runtime verification.
