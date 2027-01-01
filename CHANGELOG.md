# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- **The live demo has a new address:** <https://open.exceptionly.com/unity-prefab-thumbnail-renderer/>. The old one on sinanata.github.io forwards there.
- **The license names Exceptionly** instead of Leap of Legends, next to Sinan Ata. It is still MIT.
- **`README.md`, `llms.txt` and the demo say who makes this package** and link to [its page](https://exceptionly.com/open-source/unity-prefab-thumbnail-renderer/).

## [0.2.0] - 2026-05-13

Major upgrade: animated thumbnails (yaw-rotation + animator-clip modes), lazy-loading tile, hover-to-animate, mobile bottom-drawer demo, full Unity project.

### Added

- **`ThumbnailAnimationMode`** enum — `Static`, `YawRotation`, `AnimatorClip`. The same `ThumbnailRequest` API now drives one-frame stills, looping 360° spins, and Animator-clip samples through one queue.
- **`AnimatedThumbnail`** — result type carrying a `Texture2D[]` frame strip + a `PlaybackFps` hint + a `Mode`. `GetFrameAt(playbackSeconds)` picks the right frame modulo strip length. `Static` thumbnails return a 1-frame strip so consumers can treat both modes uniformly.
- **`ThumbnailTile : VisualElement`** — drop-in UI Toolkit element with four responsibilities baked in:
  1. **Lazy loading** — `Queue()` is deferred until the element's first `GeometryChangedEvent` confirms it's in view. Off-screen tiles in a `ScrollView` never trigger a render.
  2. **Spinner** — renders a `ds-spinner` from the bundled design system while waiting; fades out when the first frame lands.
  3. **Flipbook playback** — animated thumbnails advance their `backgroundImage` on a scheduled tick at the request's `PlaybackFps`.
  4. **Hover-to-animate** — set `PlaybackTrigger = OnHover` and tiles rest on frame 0 until the pointer enters. Designed for catalog grids where N animating tiles would compete for attention.
  Also exposes `Refresh()` (force re-render after data changes) and `Unqueue()` (cancel pending work for scrolled-off-screen tiles).
- **`ThumbnailPlaybackTrigger`** enum (`Continuous`, `OnHover`) + `ThumbnailTile.PlaybackTrigger` property.
- **`Cancel(int key)`** — cancel a pending or in-flight thumbnail. Pending: removed from the queue. In-flight: the current frame's readback finishes (can't abort `AsyncGPUReadback` mid-flight) but no further frames are captured.
- **Yaw-safe camera framing** — `FrameCameraYawSafe` uses `sqrt(x² + z²)` for the XZ dimension so a spinning model doesn't visibly pulse in size as its bounding box rotates under the camera. The camera is framed ONCE at frame 0 of each request; subsequent sub-frames re-use the same distance.
- **`PrepareAnimatorForSampling`** — internal helper that wires the rig for `AnimationClip.SampleAnimation`. Adds a controller-less `Animator` to the sample target (`applyRootMotion=false`, `AlwaysAnimate`) and destroys every other `Animator` in the subtree so the FBX-imported one on the prefab root can't race the sample output between render and readback. Same recipe the sister `unity-3d-to-sprite-baker` uses for its live-mesh demo — vetted across iOS / Android / WebGL / desktop.
- **`Demo/`** complete Unity project — auto-spawning `DemoBootstrap`, design-system-styled `DemoUI`, 25-item catalog spanning all three modes (Kenney CC0 assets: 4 characters / 10 ships+boats / 11 props), category filter, locked-greyscale toggle, hover-only toggle, mobile reflow.
- **Mobile bottom drawer for the demo's options + stats panel.** Uses the design system's `ds-drawer--bottom` + `is-open` primitive. Same UXML markup as the desktop side-panel; on mobile the wrap re-anchors to the bottom, the chrome (header / close / backdrop) becomes visible, and a floating "Options & Stats" trigger pill opens it.
- **Two-column thumbnail grid on mobile.** Cards at 47 % width with `flex-wrap: wrap` + `justify-content: space-between` always pack two per row, regardless of viewport width.
- **`Editor/`** scaffolding — `BuildCli` (batchmode WebGL entry point), `EnsureBuildShaders` (registers URP shaders in `AlwaysIncludedShaders`), `EnsureUrpAssets` (first-launch URP RenderPipelineAsset creation), `DemoModelImporter` (FBX import settings for Kenney assets), `DemoImporterMigrator` (re-imports when settings evolve).
- **`Tools/Build/Build-Demo.ps1`** — WebGL build entry point; forwards to the shared orchestrator submodule at `Tools/.orchestrator`.
- **`Assets/WebGLTemplates/PrefabThumbnailDemo`** — branded loading screen with iOS-safe `viewport-fit=cover`, devicePixelRatio canvas resize, ribbon link back to LoL.
- Git submodules: `Vendor/unity-ui-toolkit-design-system` (design system) + `Tools/.orchestrator` (cross-platform build orchestrator).

### Changed

- **`OnThumbnailReady`** event signature: `Action<int, Texture2D>` → `Action<int, AnimatedThumbnail>`. Static thumbnails fire with a 1-frame strip; animated thumbnails fire once after the last frame lands.
- **`PostProcessCallback`** now runs on EVERY captured frame of an animated thumbnail (was: once on the single Static frame). Greyscale / tint apply uniformly across the strip.
- Cache internal storage: `Dictionary<int, Texture2D>` → `Dictionary<int, AnimatedThumbnail>`. `GetThumbnail(key)` still returns the first frame for backwards-compatible call sites.
- Render → tile signalling is now event-based: `ThumbnailTile` subscribes to `OnThumbnailReady` for its key and unsubscribes once adopted. Previous design polled the cache every 200 ms; the new design fires immediately and is the mechanism that fixes the re-bind-after-evict regression (see below).
- Animated characters: every `SkinnedMeshRenderer` in the instance is forced to `updateWhenOffscreen = true`. Unity's multi-camera culling can decide an SMR doesn't need a per-frame skinning bake based on its pre-deform bounds; for a long-lens thumbnail camera at `OffscreenOrigin`, that meant `SampleAnimation` advanced the bones correctly but the captured frame showed the bind pose. Applied unconditionally so re-used prefab assets can't keep a stale serialized value across renders.

### Fixed

- **Spinner-stuck after locked-greyscale toggle.** `ThumbnailTile.Bind()` now drops the previous `AnimatedThumbnail` and stops the flipbook *before* accepting the new request, so the re-queue path runs. The previous code's `_anim != null` short-circuit terminated the polling immediately on the stale strip and never adopted the new render.
- **Spinners weren't rotating.** `ThumbnailTile` now adds the `is-spinning` class alongside `ds-spinner` so `DesignSystemRuntime` drives the rotation transform. Without it, the ring rendered as a static decorative circle (read as "render hung").
- **Thumbnails were not alpha-transparent.** Demo's `Renderer.BackgroundColor` defaults to `(0,0,0,0)` so the card surface shows through the empty area around the model. Matching an opaque colour to the card surface only works at one DPR / theme combination.
- **Mobile tab strip overflowed.** Tabs are now `flex-basis: 0; flex-grow: 1; min-width: 0` so the four buttons share the row evenly at any viewport width. "Characters" gets renamed to "Chars" on mobile (driven from a single `TAB_LABELS` table in C#) since the full word still overflowed its share at 360 CSS-px.
- **Long toggle labels pushed the toggle out of the panel.** The toggle row's label column flex-shrinks with `white-space: normal` so descriptive text wraps inside its column.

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
