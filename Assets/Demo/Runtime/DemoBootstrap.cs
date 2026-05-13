using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PrefabThumbnailDemo
{
    /// <summary>
    /// Auto-spawned demo root. Builds the camera + background gradient
    /// MonoBehaviour, the <see cref="PrefabThumbnailRenderer"/>, and the
    /// <see cref="DemoUI"/> in one place — the .unity scene stays empty so
    /// refactors don't rot scene YAML.
    /// </summary>
    public class DemoBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoSpawn()
        {
            var existing = Object.FindFirstObjectByType<DemoBootstrap>();
            if (existing != null) return;
            var go = new GameObject("DemoBootstrap");
            go.AddComponent<DemoBootstrap>();
        }

        public PrefabThumbnails.PrefabThumbnailRenderer Renderer { get; private set; }
        public bool ShowGreyscaleLocked = true;
        public PrefabThumbnails.ThumbnailPlaybackTrigger PlaybackTrigger
            = PrefabThumbnails.ThumbnailPlaybackTrigger.Continuous;

        Camera _camera;
        DemoUI _ui;

        void Start()
        {
            BuildEnvironment();
            BuildCamera();

            // 256² thumbnails — sharp on 2x retina laptops without exploding
            // memory: 256*256*4 = 256 KB per cached frame; an animated tile
            // with 24 frames is ~6 MB. 24 tiles ≈ 145 MB worst-case (when
            // every tile is animated). The demo's mix of Static + Yaw +
            // Animator lands around 70 MB.
            Renderer = new PrefabThumbnails.PrefabThumbnailRenderer(thumbnailSize: 256);
            // Transparent background — the rendered RGBA includes a real
            // alpha channel, so the card surface shows through any pixel
            // the model doesn't cover. Matching an opaque colour to the
            // card surface looks fine on one screen and broken everywhere
            // else (different DPR, different USS theme); transparency is
            // a one-size-fits-all default.
            Renderer.BackgroundColor = new Color(0f, 0f, 0f, 0f);
            Renderer.LightIntensity = 1.25f;
            Renderer.DefaultPrefabRotation = new Vector3(0f, 160f, 0f);
            Renderer.Setup();

            // The renderer's MonoBehaviour-less Tick() is driven from this
            // hub's Update. One render per frame keeps spikes invisible.

            BuildUI();
        }

        void Update()
        {
            Renderer?.Tick();
        }

        void OnDestroy()
        {
            Renderer?.Dispose();
        }

        // =================================================================

        void BuildEnvironment()
        {
            // Single global volume so URP defaults pick up the URP volume
            // profile. No overrides — the live cards never see this camera,
            // only the offscreen thumbnail camera does, and even that one
            // has post-processing disabled.
            var volGO = new GameObject("Global Volume");
            volGO.transform.SetParent(transform, false);
            var vol = volGO.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0;
        }

        void BuildCamera()
        {
            // Solid-colour camera behind the UI. The UI is entirely
            // panel-based — the camera exists just to clear the framebuffer
            // each frame to the demo's background colour and host the
            // AudioListener (silences Unity's "no listeners" warning).
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.transform.SetParent(transform, false);
            camGO.transform.position = new Vector3(0f, 1f, -10f);
            _camera = camGO.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.027f, 0.039f, 0.067f, 1f);
            _camera.fieldOfView = 60f;
            camGO.AddComponent<AudioListener>();
            camGO.AddComponent<UniversalAdditionalCameraData>();
        }

        void BuildUI()
        {
            var uiGO = new GameObject("DemoUI");
            uiGO.transform.SetParent(transform, false);
            _ui = uiGO.AddComponent<DemoUI>();
            _ui.AttachTo(this);
        }
    }
}
