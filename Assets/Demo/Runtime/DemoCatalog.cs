using System;
using System.Collections.Generic;
using UnityEngine;

namespace PrefabThumbnailDemo
{
    /// <summary>
    /// Item catalog driving the demo grid. Three buckets:
    /// <list type="bullet">
    /// <item><b>Characters</b> — animated via AnimatorClip mode; one shared
    /// rig with four CC0 skins. Each tile previews its skin idling.</item>
    /// <item><b>Ships</b> — animated via YawRotation mode; the model spins
    /// 360° so the player can see every side without dragging.</item>
    /// <item><b>Props</b> — static (single frame), the cheap 99% case.</item>
    /// </list>
    /// </summary>
    public static class DemoCatalog
    {
        public enum Category { Character, Ship, Prop }

        public class Item
        {
            public int Id;
            public string DisplayName;
            public string Subtitle;
            public Category Category;
            public string PrefabResourcePath;   // Resources path (no .fbx)
            public string SkinResourcePath;     // Character-only; null otherwise
            public string AnimationClipPath;    // AnimatorClip mode; null otherwise
            public string AnimatorSampleTargetPath;
            public bool   Owned;                // Drives "owned" vs "locked" greyscale.
        }

        public const int FrameCountCharacter = 24;
        public const int FrameCountShip      = 24;
        public const float PlaybackFpsCharacter = 14f;
        public const float PlaybackFpsShip      = 10f;

        // Kenney AC2's clip bindings are authored relative to the rig
        // armature root (the `Root` child of the prefab). Sampling against
        // the prefab root silently no-ops every curve binding.
        public const string RigSampleTargetPath = "Root";

        public static List<Item> BuildAll()
        {
            var items = new List<Item>();
            int id = 1;

            // ── Characters (animated run clip) ────────────────────────────
            // `run.fbx` gives every limb a wide arc per cycle — obvious
            // motion at 256² thumbnail scale. `idle.fbx` was nearly
            // imperceptible at this size (sub-pixel hand movement) so the
            // tile looked frozen unless you stared.
            string[] skins = { "survivorMaleB", "survivorFemaleA", "zombieA", "zombieC" };
            string[] skinLabels = { "Survivor M", "Survivor F", "Zombie A", "Zombie C" };
            for (int i = 0; i < skins.Length; i++)
            {
                items.Add(new Item
                {
                    Id = id++,
                    DisplayName = skinLabels[i],
                    Subtitle = "Animated",
                    Category = Category.Character,
                    PrefabResourcePath = "Models/Character/characterMedium",
                    SkinResourcePath = "Models/Character/Skins/" + skins[i],
                    AnimationClipPath = "Models/Character/Animations/run",
                    AnimatorSampleTargetPath = RigSampleTargetPath,
                    Owned = i < 2,  // First two owned, last two "locked".
                });
            }

            // ── Ships (yaw rotation) ──────────────────────────────────────
            (string path, string label)[] ships =
            {
                ("Models/Pirate/ship-pirate-small",  "Pirate (Small)"),
                ("Models/Pirate/ship-pirate-medium", "Pirate (Medium)"),
                ("Models/Pirate/ship-pirate-large",  "Pirate (Large)"),
                ("Models/Pirate/ship-ghost",         "Ghost Ship"),
                ("Models/Pirate/ship-wreck",         "Wreck"),
                ("Models/Watercraft/boat-row-large",     "Row Boat"),
                ("Models/Watercraft/boat-fishing-small", "Fishing Boat"),
                ("Models/Watercraft/boat-sail-a",        "Sailboat"),
                ("Models/Watercraft/boat-speed-a",       "Speedboat"),
                ("Models/Watercraft/boat-fan",           "Fan Boat"),
            };
            for (int i = 0; i < ships.Length; i++)
            {
                items.Add(new Item
                {
                    Id = id++,
                    DisplayName = ships[i].label,
                    Subtitle = "Yaw rotation",
                    Category = Category.Ship,
                    PrefabResourcePath = ships[i].path,
                    Owned = i < 6,
                });
            }

            // ── Props (static) ────────────────────────────────────────────
            (string path, string label)[] props =
            {
                ("Models/Pirate/chest",         "Treasure Chest"),
                ("Models/Pirate/barrel",        "Barrel"),
                ("Models/Pirate/cannon",        "Cannon"),
                ("Models/Pirate/cannon-mobile", "Mobile Cannon"),
                ("Models/Pirate/cannon-ball",   "Cannonball"),
                ("Models/Pirate/crate",         "Crate"),
                ("Models/Pirate/crate-bottles", "Bottle Crate"),
                ("Models/Pirate/flag-pirate",   "Pirate Flag"),
                ("Models/Pirate/flag-pirate-high", "Pirate Flag (Tall)"),
                ("Models/Pirate/bottle",        "Bottle"),
                ("Models/Pirate/bottle-large",  "Large Bottle"),
            };
            for (int i = 0; i < props.Length; i++)
            {
                items.Add(new Item
                {
                    Id = id++,
                    DisplayName = props[i].label,
                    Subtitle = "Static",
                    Category = Category.Prop,
                    PrefabResourcePath = props[i].path,
                    Owned = true,
                });
            }

            return items;
        }

        public static AnimationClip LoadClipByKeyword(string fbxResourcePath, string keyword)
        {
            var clips = Resources.LoadAll<AnimationClip>(fbxResourcePath);
            if (clips == null || clips.Length == 0) return null;
            foreach (var c in clips)
            {
                if (c == null) continue;
                if (c.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return c;
            }
            foreach (var c in clips)
            {
                if (c == null) continue;
                if (c.name.IndexOf("Targeting", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (c.name.IndexOf("Pose", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return c;
            }
            return clips[0];
        }
    }
}
