using System.IO;
using UnityEditor;
using UnityEngine;

namespace PrefabThumbnailDemo.EditorTools
{
    /// <summary>
    /// Fixes import settings on every FBX under <c>Assets/Demo/Resources/Models</c>:
    /// read/write enabled, no auto-collider, no embedded materials, Generic
    /// rig for the character (with <c>Root</c> as motion node so root motion
    /// is consumed rather than stamped onto the rig transform's localRotation).
    ///
    /// Same approach as the sibling sprite-baker demo importer, but scoped
    /// to this repo's namespace + paths.
    /// </summary>
    public class DemoModelImporter : AssetPostprocessor
    {
        const string SCOPED_PATH = "/Demo/Resources/Models/";
        const string CHARACTER_PATH_FRAGMENT = "/Demo/Resources/Models/Character/";
        const string CHARACTER_MOTION_NODE = "Root";

        void OnPreprocessModel()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains(SCOPED_PATH)) return;
            var importer = (ModelImporter)assetImporter;

            importer.isReadable = true;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            bool isCharacter = path.Contains(CHARACTER_PATH_FRAGMENT);
            importer.animationType = isCharacter
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.None;

            if (isCharacter)
            {
                // Treat Root as motion data so the clip's root curve is
                // consumed (with applyRootMotion=false on the live Animator)
                // rather than overwriting Root.localRotation — which would
                // wipe the FBX importer's Z-up→Y-up axis correction and tip
                // the model onto its back.
                importer.motionNodeName = CHARACTER_MOTION_NODE;
            }

            string lower = path.ToLowerInvariant();
            if (lower.Contains("/animations/"))
            {
                importer.importAnimation = true;
                string baseName = Path.GetFileNameWithoutExtension(path);
                var clips = importer.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    int chosenIdx = FindBestClipIndex(clips);
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (i == chosenIdx)
                        {
                            clips[i].name = baseName;
                            clips[i].loopTime = true;
                            clips[i].wrapMode = WrapMode.Loop;

                            // Kenney's jump.fbx holds a static landed pose
                            // for the last ~20%. Trim so the loop doesn't
                            // visibly freeze on it.
                            if (baseName.Equals("jump", System.StringComparison.OrdinalIgnoreCase))
                            {
                                float first = clips[i].firstFrame;
                                float last  = clips[i].lastFrame;
                                if (last > first)
                                    clips[i].lastFrame = first + (last - first) * 0.8f;
                            }
                        }
                        else
                        {
                            clips[i].name = baseName + "_skipped_" + i;
                            clips[i].loopTime = false;
                        }
                    }
                    importer.clipAnimations = clips;
                }
            }
            else if (isCharacter)
            {
                // characterMedium.fbx ships with a "0.Targeting Pose"
                // sub-clip we never want. Disable animation import on the
                // rig FBX itself; clips come from the Animations folder.
                importer.importAnimation = false;
            }
        }

        static int FindBestClipIndex(ModelImporterClipAnimation[] clips)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                string n = clips[i].name ?? "";
                if (n.IndexOf("Targeting", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("Pose",      System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return i;
            }
            return 0;
        }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains(SCOPED_PATH)) return;
            var importer = (TextureImporter)assetImporter;

            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 512;
        }
    }

    /// <summary>
    /// Re-imports the demo FBXes after the import settings above evolve.
    /// Bump <see cref="STAMP"/> when <see cref="DemoModelImporter"/> changes
    /// a setting that existing local clones need to pick up.
    /// </summary>
    [InitializeOnLoad]
    public static class DemoImporterMigrator
    {
        const string STAMP = "prefabthumbnaildemo:v1";

        static readonly string[] s_paths =
        {
            "Assets/Demo/Resources/Models/Character/characterMedium.fbx",
            "Assets/Demo/Resources/Models/Character/Animations/idle.fbx",
            "Assets/Demo/Resources/Models/Character/Animations/run.fbx",
            "Assets/Demo/Resources/Models/Character/Animations/jump.fbx",
        };

        static DemoImporterMigrator()
        {
            EditorApplication.delayCall += MigrateIfNeeded;
        }

        [MenuItem("Prefab Thumbnail Demo/Reimport Kenney FBXes")]
        public static void MigrateForce() => Migrate(force: true);

        static void MigrateIfNeeded() => Migrate(force: false);

        static void Migrate(bool force)
        {
            bool any = false;
            foreach (var path in s_paths)
            {
                if (!File.Exists(path)) continue;
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                if (!force && imp.userData == STAMP) continue;
                imp.userData = STAMP;
                imp.SaveAndReimport();
                any = true;
            }
            if (any)
                Debug.Log($"[PrefabThumbnailDemo] Migrated Kenney FBX importers to {STAMP}.");
        }
    }
}
