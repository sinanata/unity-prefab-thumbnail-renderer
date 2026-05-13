using UnityEngine;

namespace PrefabThumbnailDemo
{
    /// <summary>
    /// Programmatic material factory. The demo ships zero .mat assets —
    /// avoids GUID drift and "material is pink" import errors when assets
    /// move between branches.
    /// </summary>
    public static class MaterialFactory
    {
        const string LIT_SHADER   = "Universal Render Pipeline/Lit";
        const string SIMPLE_LIT   = "Universal Render Pipeline/Simple Lit";
        const string UNLIT_SHADER = "Universal Render Pipeline/Unlit";

        static Material _kenneyMatPirate;
        static Material _kenneyMatWatercraft;

        /// <summary>
        /// Single Kenney-pack material. The pack ships one colormap.png
        /// that tints every mesh by UV — assigning the same material to
        /// every renderer is correct, not a shortcut.
        /// </summary>
        public static Material KenneyPirateMaterial()
        {
            if (_kenneyMatPirate != null) return _kenneyMatPirate;
            var skin = Resources.Load<Texture2D>("Models/Pirate/colormap");
            _kenneyMatPirate = MakeLitTextured(skin, "Kenney/Pirate");
            return _kenneyMatPirate;
        }

        public static Material KenneyWatercraftMaterial()
        {
            if (_kenneyMatWatercraft != null) return _kenneyMatWatercraft;
            var skin = Resources.Load<Texture2D>("Models/Watercraft/colormap");
            _kenneyMatWatercraft = MakeLitTextured(skin, "Kenney/Watercraft");
            return _kenneyMatWatercraft;
        }

        /// <summary>
        /// Per-character URP/Lit material with a swap-in skin texture.
        /// New material per call so a property override on one card
        /// doesn't smear to others.
        /// </summary>
        public static Material CharacterBodyMaterial(Texture2D skin)
        {
            var mat = MakeLitTextured(skin, skin != null ? $"Body_{skin.name}" : "Body");
            return mat;
        }

        // ── Internals ──────────────────────────────────────────────────────

        static Material MakeLitTextured(Texture2D skin, string label)
        {
            var shader = Shader.Find(LIT_SHADER) ?? Shader.Find(SIMPLE_LIT);
            if (shader == null)
            {
                Debug.LogError($"[PrefabThumbnailDemo] URP Lit shader not found. Confirm com.unity.render-pipelines.universal is installed and the active pipeline.");
                shader = Shader.Find("Standard");
            }
            var mat = new Material(shader) { name = label };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color"))     mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.18f);

            if (skin != null)
            {
                mat.SetTexture("_BaseMap", skin);
                skin.filterMode = FilterMode.Bilinear;
            }
            else
            {
                // Explicit white bind — runtime-created URP/Lit on WebGL2
                // can sample (0,0,0,0) from the shader's "white" default
                // and render solid black despite a tinted _BaseColor.
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            }
            mat.SetVector("_BaseMap_ST", new Vector4(1f, 1f, 0f, 0f));
            return mat;
        }
    }
}
