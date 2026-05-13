# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **Mobile bottom drawer for the demo's options + stats panel.** Uses the design system's `ds-drawer` primitive with `ds-drawer--bottom` + `is-open`. Same UXML markup as the desktop side-panel; on mobile the wrap re-anchors to the bottom, the chrome (header / close / backdrop) becomes visible, and a floating "Options & Stats" trigger pill opens it.
- **Two-column thumbnail grid on mobile.** Cards at 47 % width with `flex-wrap: wrap` + `justify-content: space-between` always pack two per row, regardless of viewport width.

- `ThumbnailPlaybackTrigger` enum (`Continuous`, `OnHover`) and `ThumbnailTile.PlaybackTrigger` property. Hover-mode tiles rest on frame 0 and only animate while the pointer is over them — designed for catalog grids where N continuously-animating tiles compete for attention. Demo panel adds an "Animate on hover only" toggle to flip the entire grid live.

### Fixed

- **Animated characters rendered as bind-pose despite `SampleAnimation` running every frame.** Two compounding causes:
  1. `SkinnedMeshRenderer.updateWhenOffscreen` defaults to `false`. Unity's multi-camera culling decides which SMRs need a per-frame skinning bake based on the renderer's *pre-deform* bounds — for a long-lens thumbnail camera at `OffscreenOrigin`, the SMR can be culled even when our render frustum sees it. The captured frame then shows the bind pose regardless of how the bones were sampled. Fix: `BeginRender` now flips every SMR in the instance to `updateWhenOffscreen = true`. Applied unconditionally (not only in AnimatorClip mode) so re-used prefab assets can't keep a stale serialized value across renders.
  2. Demo catalog was loading `idle.fbx`, whose per-frame deltas are sub-pixel at 256² thumbnail scale — the tiles looked frozen unless you stared. Swapped to `run.fbx` (wide-arc limb motion).
- **`AnimatorClip` mode produced bind-pose frames for Generic / Humanoid clips.** `AnimationClip.SampleAnimation` silently no-ops when the target GameObject doesn't carry an `Animator`, and Kenney AC1 / AC2 (and most asset-store FBXes) ship Generic rigs. The renderer's new `PrepareAnimatorForSampling` ensures the sample target has a controller-less `Animator` (`applyRootMotion=false`, `AlwaysAnimate` so the offscreen instance doesn't get culled), and destroys every other `Animator` in the subtree so the FBX-imported one on the prefab root can't race the SampleAnimation output between render and readback. Same setup the sister `unity-3d-to-sprite-baker` uses for its live-mesh demo — vetted on iOS / Android / WebGL / desktop.
- **Spinners weren't rotating.** The bundled `ThumbnailTile` now adds the `is-spinning` class alongside `ds-spinner` so `DesignSystemRuntime` actually drives its rotation transform. Without it, the ring rendered as a static decorative circle (read as "render hung").
- **Re-bind after evict was stuck at the spinner.** `ThumbnailTile.Bind()` now clears the prior `AnimatedThumbnail` and stops the flipbook *before* accepting the new request, so the lazy-queue path runs again. The previous code's `Until(() => _anim != null)` poll terminated immediately on the stale strip and never adopted the new render — the user-visible symptom was the locked-greyscale toggle leaving locked tiles permanently on their spinner.
- **Render → tile signalling is now event-based.** Tiles subscribe to `PrefabThumbnailRenderer.OnThumbnailReady` for their key and unsubscribe once adopted; the previous 200 ms `schedule.Execute(...).Until(...)` poll had up to 200 ms of latency and was the underlying mechanism that the re-bind bug exploited.
- **Thumbnails are alpha-transparent again.** Demo's `Renderer.BackgroundColor` reverted to `(0,0,0,0)` so the card surface shows through the empty area around the model. Matching an opaque colour to the card surface only worked at one DPR / theme combination.
- **Mobile tab strip no longer overflows / wraps oddly.** Tabs are now `flex-basis: 0; flex-grow: 1; min-width: 0` so the four buttons share the row evenly at any viewport width. The design system's authored button padding no longer forces them past their share.
- **Long toggle labels no longer push the toggle out of the panel.** The toggle row's label column flex-shrinks with `white-space: normal` so descriptive text wraps inside its column instead of overflowing the panel width.



## [0.2.0] - 2026-05-13

Major upgrade: animated thumbnails, lazy-loading tile, full demo project.

### Added

- **`ThumbnailAnimationMode`** enum — `Static`, `YawRotation`, `AnimatorClip`. The same `ThumbnailRequest` API now drives one-frame stills, looping 360° spins, and Animator-clip samples through one queue.
- **`AnimatedThumbnail`** — result type carrying a `Texture2D[]` frame strip + a `PlaybackFps` hint + a `Mode`. `GetFrameAt(playbackSeconds)` picks the right frame modulo strip length. `Static` thumbnails return a 1-frame strip so consumers can treat both modes uniformly.
- **`ThumbnailTile : VisualElement`** — drop-in UI Toolkit element with three responsibilities baked in:
  1. **Lazy loading** — `Queue()` is deferred until the element's first `GeometryChangedEvent` confirms it's in view. Off-screen tiles in a `ScrollView` never trigger a render.
  2. **Spinner** — renders a `ds-spinner` from the bundled design system while waiting; fades out when the first frame lands.
  3. **Flipbook playback** — animated thumbnails advance their `backgroundImage` on a scheduled tick at the request's `PlaybackFps`.
  Also exposes `Refresh()` (force re-render after data changes) and `Unqueue()` (cancel pending work for scrolled-off-screen tiles).
- **`Cancel(int key)`** — cancel a pending or in-flight thumbnail. Pending: removed from the queue. In-flight: the current frame's readback finishes (can't abort `AsyncGPUReadback` mid-flight) but no further frames are captured.
- **Yaw-safe camera framing** — `FrameCameraYawSafe` uses `sqrt(x² + z²)` for the XZ dimension so a spinning model doesn't visibly pulse in size as its bounding box rotates under the camera. The camera is framed ONCE at frame 0 of each request; subsequent sub-frames re-use the same distance.
- **`Demo/`** complete Unity project — auto-spawning `DemoBootstrap`, design-system-styled `DemoUI`, 25-item catalog spanning all three modes (Kenney CC0 assets: 4 characters / 10 ships+boats / 11 props), category filter, locked-greyscale toggle, mobile reflow.
- **`Editor/`** scaffolding — `BuildCli` (batchmode WebGL entry point), `EnsureBuildShaders` (registers URP shaders in `AlwaysIncludedShaders`), `EnsureUrpAssets` (first-launch URP RenderPipelineAsset creation), `DemoModelImporter` (FBX import settings for Kenney assets), `DemoImporterMigrator` (re-imports when settings evolve).
- **`Tools/Build/Build-Demo.ps1`** — WebGL build entry point; forwards to the shared orchestrator submodule at `Tools/.orchestrator`.
- **`Assets/WebGLTemplates/PrefabThumbnailDemo`** — branded loading screen with iOS-safe `viewport-fit=cover`, devicePixelRatio canvas resize, ribbon link back to LoL.
- Git submodules: `Vendor/unity-ui-document-design-system` (design system) + `Tools/.orchestrator` (cross-platform build orchestrator).

### Changed

- **`OnThumbnailReady`** event signature: `Action<int, Texture2D>` → `Action<int, AnimatedThumbnail>`. Static thumbnails fire with a 1-frame strip; animated thumbnails fire once after the last frame lands.
- **`PostProcessCallback`** now runs on EVERY captured frame of an animated thumbnail (was: once on the single Static frame). Greyscale / tint apply uniformly across the strip.
- Cache internal storage: `Dictionary<int, Texture2D>` → `Dictionary<int, AnimatedThumbnail>`. `GetThumbnail(key)` still returns the first frame for backwards-compatible call sites.

### Removed

- `Assets/PrefabThumbnails/Demo/ThumbnailDemo.cs` — replaced by the new `Assets/Demo/` project (auto-spawn `DemoBootstrap` + UXML/USS `DemoUI`).

## [0.1.0] - 2026-05-02

Initial public release. Extracted from [Leap of Legends](https://leapoflegends.com)' cosmetic store thumbnail pipeline.

### Added

- `PrefabThumbnailRenderer` — main pipeline. Builds an offscreen camera + light + RenderTexture; queues + processes thumbnail requests at one render per `Tick`.
- Configurable knobs: `ThumbnailSize`, `OffscreenOrigin`, `CameraFOV`, `FramingPadding`, `BackgroundColor`, `DefaultPrefabRotation`, `LightRotation`, `LightIntensity`.
- `ThumbnailRequest` struct — caller-defined `Key`, prefab/path source, optional `PrefabRotation`, `PreRenderCallback` (skin/pose/attach), `PostProcessCallback` (greyscale/tint/watermark).
- `ThumbnailPostProcess.Greyscale` / `GreyscaleDim` / `Tint(color)` — bundled common post-processes for "locked" / dim / tinted thumbnails.
- `OnThumbnailReady` event for event-driven UI integration.
- `Evict(key)` and `EvictWhere(predicate)` for cache invalidation on inventory changes.
- `ThumbnailDemo` — UI Toolkit grid that demonstrates the full pipeline.
- URP detection — auto-disables `renderPostProcessing` on the offscreen camera so the live game's bloom / tonemap doesn't bake into thumbnails.
- Mobile-safe format selection via `SystemInfo.GetCompatibleFormat` — works on iOS Metal where ARGB32 ReadPixels is unsupported.
