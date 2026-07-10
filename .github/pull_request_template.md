## Summary

<!-- What does this PR add or fix? Link any related issue. -->

## Screenshots / clip

<!-- The rendered thumbnails for visual changes. A short clip is ideal for yaw / animator modes. -->

## Checklist

- [ ] Demo scene still works end-to-end (open `Assets/Demo/Scenes/PrefabThumbnailDemo.unity`, hit Play — tiles fill in with spinners, then frames).
- [ ] All three modes still render correctly (Characters animate, Ships spin, Props are still).
- [ ] Mobile reflow still works (set the Game view to 360×640 — title / promo / tabs / panel stack in a single column).
- [ ] No new `using LeapOfLegends.*` or other product-specific imports.
- [ ] No `#if UNITY_EDITOR` blocks in `PrefabThumbnailRenderer.cs` or its runtime helpers (this pipeline runs in shipped builds).
- [ ] Comments answer *why*, not *what*.
- [ ] `CHANGELOG.md` updated under Unreleased.
- [ ] README updated if the public API or behaviour changed.
