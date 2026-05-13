using System.Collections.Generic;
using System.Runtime.InteropServices;
using PrefabThumbnails;
using UIDocumentDesignSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace PrefabThumbnailDemo
{
    /// <summary>
    /// UI Toolkit demo overlay. Layout in <c>Resources/UI/DemoUI.uxml</c>,
    /// styled by the ds-* design system at <c>Assets/DesignSystem</c>
    /// (junctioned from the <c>unity-ui-document-design-system</c> submodule).
    /// This file binds data + callbacks; the heavy lifting is done by
    /// <see cref="ThumbnailTile"/> elements created per catalog item.
    /// </summary>
    public class DemoUI : MonoBehaviour
    {
        const float MOBILE_BREAKPOINT = 768f;
        const string UXML_RESOURCE_PATH = "UI/DemoUI";
        const string MOBILE_CLASS = "mobile";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern float PrefabThumbnailDemo_GetDevicePixelRatio();
#endif

        DemoBootstrap _bootstrap;
        UIDocument _doc;
        VisualElement _root;
        VisualElement _grid;
        Label _statQueued, _statRendered, _statFrames;
        VisualElement _statusToast;
        Label _statusLabel;
        VisualElement _statusIcon;
        Toggle _toggleGreyscale;
        Toggle _toggleHover;
        VisualElement _controlsWrap;
        VisualElement _controlsBackdrop;
        Button _controlsTrigger;
        Button _controlsClose;
        IVisualElementScheduledItem _statusFade;

        readonly List<DemoCatalog.Item> _catalog = DemoCatalog.BuildAll();
        readonly Dictionary<int, ThumbnailTile> _tiles = new();
        readonly Dictionary<int, VisualElement> _cards = new();
        DemoCatalog.Category? _activeFilter;
        int _renderedCount;
        int _frameCount;

        public void AttachTo(DemoBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
        }

        void Start()
        {
            EnsureInputSystem();
            _doc = gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = MakePanelSettings();
            _doc.visualTreeAsset = Resources.Load<VisualTreeAsset>(UXML_RESOURCE_PATH);
            if (_doc.visualTreeAsset == null)
            {
                Debug.LogError($"[PrefabThumbnailDemo] Could not load Resources/{UXML_RESOURCE_PATH}.uxml. " +
                               "Did the design-system junction (Assets/DesignSystem) get created? See README 'Cloning' section.");
            }
            gameObject.AddComponent<DesignSystemRuntime>();

            // Per-frame thumbnail-ready signal — bumps the stats panel.
            if (_bootstrap?.Renderer != null)
                _bootstrap.Renderer.OnThumbnailReady += (_, anim) =>
                {
                    _renderedCount++;
                    _frameCount += anim?.FrameCount ?? 0;
                };

            StartCoroutine(WaitForRootThenBuild());
        }

        System.Collections.IEnumerator WaitForRootThenBuild()
        {
            int safety = 60;
            while (safety-- > 0 && (_doc == null || _doc.rootVisualElement == null))
                yield return null;
            if (_doc == null || _doc.rootVisualElement == null)
            {
                Debug.LogWarning("[PrefabThumbnailDemo] DemoUI rootVisualElement never appeared — UI not built.");
                yield break;
            }
            BindLayout();
        }

        void BindLayout()
        {
            _root = _doc.rootVisualElement;
            _grid = _root.Q<VisualElement>("grid");
            _statQueued   = _root.Q<Label>("stat-queued");
            _statRendered = _root.Q<Label>("stat-rendered");
            _statFrames   = _root.Q<Label>("stat-frames");
            _statusToast  = _root.Q<VisualElement>("status");
            _statusLabel  = _root.Q<Label>("status-text");
            _statusIcon   = _root.Q<VisualElement>("status-icon");
            _toggleGreyscale = _root.Q<Toggle>("toggle-greyscale");
            _toggleHover     = _root.Q<Toggle>("toggle-hover");

            _controlsWrap     = _root.Q<VisualElement>("controls-wrap");
            _controlsBackdrop = _root.Q<VisualElement>("controls-backdrop");
            _controlsTrigger  = _root.Q<Button>("controls-trigger");
            _controlsClose    = _root.Q<Button>("controls-close");

            BindPromoLinks();
            BindCategoryTabs();
            BindGreyscaleToggle();
            BindHoverToggle();
            BindControlsDrawer();
            BuildCards();

            _root.RegisterCallback<GeometryChangedEvent>(_ => ApplyResponsive());
            ApplyResponsive();

            ShowStatus($"Loaded {_catalog.Count} prefabs · lazy-render kicks in when each tile lands in view.", spinning: false);

            // Stats refresh — cheap (label set, no allocations). The
            // pending count lives on the renderer's internal queue; we
            // approximate it by subtracting rendered from total visible.
            _root.schedule.Execute(UpdateStats).Every(150);
        }

        void BindPromoLinks()
        {
            BindButtonLink("promo-github", "https://github.com/sinanata/unity-prefab-thumbnail-renderer");
            BindLabelLink("credit-steam",  "https://store.steampowered.com/app/2269500/");
            BindLabelLink("credit-kenney", "https://kenney.nl/");
        }
        void BindButtonLink(string elementName, string url)
        {
            var btn = _root.Q<Button>(elementName);
            if (btn != null) btn.clicked += () => Application.OpenURL(url);
        }
        void BindLabelLink(string elementName, string url)
        {
            var lbl = _root.Q<Label>(elementName);
            if (lbl != null) lbl.RegisterCallback<ClickEvent>(_ => Application.OpenURL(url));
        }

        // ─── Category filter ─────────────────────────────────────────────

        void BindCategoryTabs()
        {
            BindTab("tab-all",       null);
            BindTab("tab-character", DemoCatalog.Category.Character);
            BindTab("tab-ship",      DemoCatalog.Category.Ship);
            BindTab("tab-prop",      DemoCatalog.Category.Prop);
        }
        void BindTab(string elementName, DemoCatalog.Category? cat)
        {
            var btn = _root.Q<Button>(elementName);
            if (btn == null) return;
            btn.clicked += () => SetFilter(cat);
        }
        void SetFilter(DemoCatalog.Category? cat)
        {
            _activeFilter = cat;
            UpdateTabHighlight();
            // Re-flow the grid: hide off-tab cards AND cancel their pending
            // thumbnail renders so the queue prioritizes what the user can
            // actually see. is-on tiles re-queue lazily via their
            // GeometryChanged.
            foreach (var item in _catalog)
            {
                bool visible = cat == null || item.Category == cat;
                if (_cards.TryGetValue(item.Id, out var card))
                    card.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible && _tiles.TryGetValue(item.Id, out var tile))
                    tile.Unqueue();
            }
            ShowStatus(cat == null ? "Showing all categories." : $"Filtered to {cat}.");
        }
        void UpdateTabHighlight()
        {
            SetTabState("tab-all",       _activeFilter == null);
            SetTabState("tab-character", _activeFilter == DemoCatalog.Category.Character);
            SetTabState("tab-ship",      _activeFilter == DemoCatalog.Category.Ship);
            SetTabState("tab-prop",      _activeFilter == DemoCatalog.Category.Prop);
        }
        void SetTabState(string name, bool primary)
        {
            var btn = _root.Q<Button>(name);
            if (btn == null) return;
            ToggleClass(btn, "ds-btn--primary",  primary);
            ToggleClass(btn, "ds-btn--ghost",   !primary);
        }

        // ─── Greyscale toggle ────────────────────────────────────────────

        void BindGreyscaleToggle()
        {
            if (_toggleGreyscale == null) return;
            _toggleGreyscale.SetValueWithoutNotify(_bootstrap.ShowGreyscaleLocked);
            _toggleGreyscale.RegisterValueChangedCallback(evt =>
            {
                _bootstrap.ShowGreyscaleLocked = evt.newValue;
                // Toggling the locked-greyscale mode means every "locked"
                // tile's cache entry is stale. Evict + re-queue.
                foreach (var item in _catalog)
                {
                    if (item.Owned) continue;
                    _bootstrap.Renderer.Evict(item.Id);
                    if (_tiles.TryGetValue(item.Id, out var tile))
                        tile.Bind(_bootstrap.Renderer, BuildRequest(item));
                }
                ShowStatus(_bootstrap.ShowGreyscaleLocked
                    ? "Locked tiles render greyscale-dimmed (re-queued)."
                    : "Locked tiles render in full colour (re-queued).", spinning: true);
            });
        }

        void BindHoverToggle()
        {
            if (_toggleHover == null) return;
            bool initialOnHover = _bootstrap.PlaybackTrigger
                                  == PrefabThumbnails.ThumbnailPlaybackTrigger.OnHover;
            _toggleHover.SetValueWithoutNotify(initialOnHover);
            ApplyTriggerToTiles();
            _toggleHover.RegisterValueChangedCallback(evt =>
            {
                _bootstrap.PlaybackTrigger = evt.newValue
                    ? PrefabThumbnails.ThumbnailPlaybackTrigger.OnHover
                    : PrefabThumbnails.ThumbnailPlaybackTrigger.Continuous;
                ApplyTriggerToTiles();
                ShowStatus(evt.newValue
                    ? "Hover a tile to play; tiles rest on frame 0 otherwise."
                    : "All animated tiles play continuously.");
            });
        }
        void ApplyTriggerToTiles()
        {
            foreach (var pair in _tiles)
                pair.Value.PlaybackTrigger = _bootstrap.PlaybackTrigger;
        }

        // ─── Mobile controls drawer ──────────────────────────────────────

        void BindControlsDrawer()
        {
            // Mobile: the trigger button opens the bottom drawer; the close
            // button + backdrop close it. Desktop: the trigger is hidden
            // via USS (display:none on .demo-controls-trigger), the
            // backdrop is hidden via USS, and the drawer renders pinned in
            // the right-side panel without ever toggling `is-open`.

            // `picking-mode` is not a valid USS property — it's set per
            // element via UXML / C#. The wrap's transparent fullscreen
            // bounds would otherwise eat every click on the grid behind
            // it. Children (drawer, backdrop) default to PickingMode.Position
            // and still pick correctly even when the parent is Ignore.
            if (_controlsWrap != null) _controlsWrap.pickingMode = PickingMode.Ignore;

            if (_controlsTrigger != null)
                _controlsTrigger.clicked += OpenControlsDrawer;
            if (_controlsClose != null)
                _controlsClose.clicked += CloseControlsDrawer;
            if (_controlsBackdrop != null)
                _controlsBackdrop.RegisterCallback<ClickEvent>(_ => CloseControlsDrawer());
        }

        void OpenControlsDrawer()
        {
            if (_controlsWrap == null) return;
            _controlsWrap.AddToClassList("is-open");
            _controlsTrigger?.AddToClassList("is-hidden");
        }
        void CloseControlsDrawer()
        {
            if (_controlsWrap == null) return;
            _controlsWrap.RemoveFromClassList("is-open");
            _controlsTrigger?.RemoveFromClassList("is-hidden");
        }

        // ─── Card construction ────────────────────────────────────────────

        void BuildCards()
        {
            foreach (var item in _catalog)
            {
                var card = new VisualElement { name = $"card-{item.Id}" };
                card.AddToClassList("ds-card");
                card.AddToClassList("demo-card");

                var thumbWrap = new VisualElement { name = "thumb-wrap" };
                thumbWrap.AddToClassList("demo-card__thumb-wrap");
                card.Add(thumbWrap);

                var tile = new ThumbnailTile { name = $"tile-{item.Id}" };
                thumbWrap.Add(tile);

                var title = new Label(item.DisplayName);
                title.AddToClassList("demo-card__title");
                card.Add(title);

                var subtitle = new Label(item.Subtitle);
                subtitle.AddToClassList("demo-card__subtitle");
                card.Add(subtitle);

                var badgeRow = new VisualElement();
                badgeRow.AddToClassList("demo-card__badges");
                var chip = new VisualElement();
                chip.AddToClassList("ds-chip");
                chip.AddToClassList(item.Owned ? "ds-chip--owned" : "ds-chip--limited");
                var chipLabel = new Label(item.Owned ? "OWNED" : "LOCKED");
                chip.Add(chipLabel);
                badgeRow.Add(chip);
                card.Add(badgeRow);

                tile.PlaybackTrigger = _bootstrap.PlaybackTrigger;
                tile.Bind(_bootstrap.Renderer, BuildRequest(item));

                _grid.Add(card);
                _tiles[item.Id] = tile;
                _cards[item.Id] = card;
            }
        }

        ThumbnailRequest BuildRequest(DemoCatalog.Item item)
        {
            var req = new ThumbnailRequest
            {
                Key = item.Id,
                ResourcePath = item.PrefabResourcePath,
            };

            // Apply per-category presentation:
            //   Characters use Animator-clip animation; we apply the skin
            //   material + sample the idle clip across 24 frames.
            //   Ships spin a full 360° (24 frames) for a "look at me from
            //   every side" loop.
            //   Props are static — one render, cached, done.
            switch (item.Category)
            {
                case DemoCatalog.Category.Character:
                    req.AnimationMode = ThumbnailAnimationMode.AnimatorClip;
                    req.FrameCount    = DemoCatalog.FrameCountCharacter;
                    req.PlaybackFps   = DemoCatalog.PlaybackFpsCharacter;
                    req.AnimationClip = DemoCatalog.LoadClipByKeyword(item.AnimationClipPath, "run");
                    req.AnimatorSampleTargetPath = item.AnimatorSampleTargetPath;
                    req.PrefabRotation = new Vector3(0f, 170f, 0f);  // back-three-quarter
                    req.PreRenderCallback = inst => ApplyCharacterSkin(inst, item.SkinResourcePath);
                    break;

                case DemoCatalog.Category.Ship:
                    req.AnimationMode = ThumbnailAnimationMode.YawRotation;
                    req.FrameCount    = DemoCatalog.FrameCountShip;
                    req.PlaybackFps   = DemoCatalog.PlaybackFpsShip;
                    // Ships look better with a slight downward camera —
                    // achieved by tilting the model up rather than moving
                    // the camera (renderer.DefaultPrefabRotation is global).
                    req.PrefabRotation = new Vector3(15f, 0f, 0f);
                    req.PreRenderCallback = ApplyKenneyPirateSkin;
                    break;

                case DemoCatalog.Category.Prop:
                default:
                    req.AnimationMode = ThumbnailAnimationMode.Static;
                    req.PrefabRotation = new Vector3(15f, 30f, 0f);  // three-quarter front
                    req.PreRenderCallback = ApplyKenneyPirateSkin;
                    break;
            }

            // Greyscale-dim locked tiles when the toggle is on. Same
            // request shape for animated tiles — the post-process runs on
            // every captured frame.
            if (!item.Owned && _bootstrap.ShowGreyscaleLocked)
                req.PostProcessCallback = ThumbnailPostProcess.GreyscaleDim;

            return req;
        }

        static void ApplyKenneyPirateSkin(GameObject inst)
        {
            // Watercraft and Pirate packs ship distinct colormap.png files;
            // pick by which Resources folder the prefab came from. The
            // PreRenderCallback runs on the instantiated tree, so a name
            // check on `inst` itself doesn't carry the path info — but the
            // mesh names do (e.g. boat-fan vs ship-pirate-small).
            // Simpler & cheaper: try both. Watercraft prefabs share UVs
            // with their colormap; pirate prefabs share UVs with the
            // pirate-kit colormap. Cross-applying tints wrong, so we sniff
            // the first MeshFilter mesh's name.
            string nm = inst.name ?? "";
            string firstMeshName = "";
            var mf = inst.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null) firstMeshName = mf.sharedMesh.name;
            bool watercraft =
                nm.IndexOf("boat", System.StringComparison.OrdinalIgnoreCase) >= 0
                || firstMeshName.IndexOf("boat", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var mat = watercraft ? MaterialFactory.KenneyWatercraftMaterial()
                                 : MaterialFactory.KenneyPirateMaterial();
            ApplyMaterial(inst, mat);
        }

        static void ApplyCharacterSkin(GameObject inst, string skinResourcePath)
        {
            Texture2D skin = !string.IsNullOrEmpty(skinResourcePath)
                ? Resources.Load<Texture2D>(skinResourcePath)
                : null;
            var mat = MaterialFactory.CharacterBodyMaterial(skin);
            ApplyMaterial(inst, mat);
        }

        static void ApplyMaterial(GameObject inst, Material mat)
        {
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var arr = new Material[mr.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                mr.sharedMaterials = arr;
            }
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var arr = new Material[smr.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                smr.sharedMaterials = arr;
            }
        }

        // ─── Stats / status ──────────────────────────────────────────────

        void UpdateStats()
        {
            int visible = 0, ready = 0;
            foreach (var item in _catalog)
            {
                if (_activeFilter != null && item.Category != _activeFilter) continue;
                visible++;
                if (_bootstrap.Renderer.IsCached(item.Id)) ready++;
            }
            int queued = visible - ready;
            if (_statQueued   != null) _statQueued.text   = queued.ToString();
            if (_statRendered != null) _statRendered.text = _renderedCount.ToString();
            if (_statFrames   != null) _statFrames.text   = _frameCount.ToString();
        }

        void ShowStatus(string text, bool spinning = false, bool persist = false)
        {
            if (_statusToast == null || _statusLabel == null) return;
            _statusLabel.text = text;
            ToggleClass(_statusIcon, "ds-icon--info",     !spinning);
            ToggleClass(_statusIcon, "ds-icon--refresh",   spinning);
            ToggleClass(_statusIcon, "is-spinning",        spinning);

            _statusToast.AddToClassList("is-visible");
            _statusFade?.Pause();
            if (!persist)
            {
                _statusFade = _statusToast.schedule.Execute(() =>
                    _statusToast.RemoveFromClassList("is-visible")
                ).StartingIn(2000);
            }
        }

        // ─── Responsive (mobile breakpoint) ──────────────────────────────

        void ApplyResponsive()
        {
            if (_root == null) return;
            float w = _root.layout.width;
            if (w <= 0f || float.IsNaN(w))
            {
                float dpr = GetEffectiveDpr();
                w = Screen.width / Mathf.Max(1f, dpr);
            }
            bool mobile = w < MOBILE_BREAKPOINT;
            if (mobile && !_root.ClassListContains(MOBILE_CLASS))
                _root.AddToClassList(MOBILE_CLASS);
            else if (!mobile && _root.ClassListContains(MOBILE_CLASS))
                _root.RemoveFromClassList(MOBILE_CLASS);

            ApplyTabLabels(mobile);

            // Leaving mobile while the drawer was open would leave the
            // wrap stuck in is-open and the trigger hidden — both invisible
            // on desktop but they'd flip back on the next mobile resize.
            // Reset to a clean state on every mode change.
            if (!mobile) CloseControlsDrawer();
        }

        // Per-tab desktop / mobile label override. USS can't swap a Button's
        // text via media-style rules, so we drive the label from C#. Tabs
        // share their full vertical width on mobile (`flex-grow:1; flex-basis:0`)
        // but Unity's text layout still snaps the button's content-min-width
        // to the longest word — "Characters" overflowed the bottom of its tab
        // at 360-CSS-px viewports. "Chars" fits.
        static readonly (string name, string desktop, string mobile)[] TAB_LABELS =
        {
            ("tab-all",       "All",        "All"),
            ("tab-character", "Characters", "Chars"),
            ("tab-ship",      "Ships",      "Ships"),
            ("tab-prop",      "Props",      "Props"),
        };

        void ApplyTabLabels(bool mobile)
        {
            if (_root == null) return;
            foreach (var t in TAB_LABELS)
            {
                var btn = _root.Q<Button>(t.name);
                if (btn == null) continue;
                btn.text = mobile ? t.mobile : t.desktop;
            }
        }

        // ─── Helpers ────────────────────────────────────────────────────

        static void ToggleClass(VisualElement el, string cls, bool on)
        {
            if (el == null) return;
            bool has = el.ClassListContains(cls);
            if (on && !has) el.AddToClassList(cls);
            else if (!on && has) el.RemoveFromClassList(cls);
        }

        static PanelSettings MakePanelSettings()
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "DemoUIPanelSettings";
            var theme = Resources.Load<ThemeStyleSheet>("UnityDefaultRuntimeTheme");
            if (theme != null) ps.themeStyleSheet = theme;
            else Debug.LogWarning("[PrefabThumbnailDemo] UnityDefaultRuntimeTheme.tss missing in Resources — UI controls may render unstyled.");
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = GetEffectiveDpr();
            ps.sortingOrder = 1;
            ps.targetDisplay = 0;
            ps.clearColor = false;
            ps.colorClearValue = new Color(0, 0, 0, 0);
            return ps;
        }

        static float GetEffectiveDpr()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                float dpr = PrefabThumbnailDemo_GetDevicePixelRatio();
                if (dpr > 0f) return dpr;
            }
            catch { /* fall through */ }
#endif
            float dpi = Screen.dpi;
            if (dpi <= 0f) return 1f;
            return Mathf.Max(1f, dpi / 96f);
        }

        static void EnsureInputSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
