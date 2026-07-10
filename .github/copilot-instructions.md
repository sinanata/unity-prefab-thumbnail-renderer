# GitHub Copilot instructions

This repository follows the cross-tool `AGENTS.md` standard. Read [`/AGENTS.md`](../AGENTS.md) for the full guide: the `PrefabThumbnails` API, the construct → `Setup` → `Tick` → `Dispose` lifecycle, the three render modes, build and preview commands, and the pull-request checklist.

The rules that matter most:

- **`PrefabThumbnailRenderer` is a plain C# `IDisposable`, not a MonoBehaviour.** Construct it, set config, call `Setup()` once, then **drive `Tick()` every frame** from a hub `MonoBehaviour.Update()`, and `Dispose()` in `OnDestroy()`. Nothing renders unless something calls `Tick()`; each `Tick()` renders at most one frame.
- **Results are null until ready** — subscribe to `OnThumbnailReady(int key, AnimatedThumbnail anim)` rather than reading `GetThumbnail` / `GetAnimated` immediately.
- **The RenderTexture is allocated in `Setup()` and freed only in `Dispose()`** — don't `Setup()` per render, don't skip `Dispose()`.
- **To recolour a cached thumbnail, `Evict(key)` then re-`Queue`** (post-process mutates in place; the cache dedupes by key). `AnimatorClip` mode needs `AnimatorSampleTargetPath` set to the rig root, or frames come out at bind pose.
- **No `#if UNITY_EDITOR` in runtime code and no `using LeapOfLegends.*`.** Runtime code lives under `PrefabThumbnails`; demo code under `PrefabThumbnailDemo`.
