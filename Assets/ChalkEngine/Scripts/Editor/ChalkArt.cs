using System;
using System.IO;
using System.Linq;
using ChalkEngine.Core;
using UnityEditor;
using UnityEngine;

namespace ChalkEngine.EditorTools
{
    /// <summary>
    /// Imports the drawings in Art/Sprites. They are rendered by Tools/ChalkArt (see its README), which also writes the
    /// manifest with frame sizes, pivots and animation timing that is applied here.
    /// </summary>
    public static class ChalkArt
    {
        private const string Folder = "Assets/ChalkEngine/Art/Sprites/";

        [Serializable]
        private sealed class Entry
        {
            public string name;
            public int width, height, columns, count, border;
            public float pixelsPerUnit, pivotX, pivotY;
            public bool tiled;
        }

        [Serializable]
        private sealed class ClipEntry
        {
            public string sheet, motion;
            public int first, count, hitFrame;
            public float framesPerSecond;
            public bool loop;
        }

        [Serializable]
        private sealed class Manifest
        {
            public Entry[] sprites;
            public ClipEntry[] clips;
        }

        private static Manifest manifest;

        public static Sprite Get(string name) => Frames(name)[0];

        /// <summary>All frames of a sheet, in drawing order.</summary>
        public static Sprite[] Frames(string name)
        {
            var frames = AssetDatabase.LoadAllAssetsAtPath(Folder + name + ".png").OfType<Sprite>()
                .OrderBy(sprite => sprite.name.Length).ThenBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
            if (frames.Length == 0) throw new FileNotFoundException("Missing sprite", name);
            return frames;
        }

        public static Sprite[] Frames(string name, int first, int count) => Frames(name).Skip(first).Take(count).ToArray();

        public static CharacterAnimations.Clip[] Clips(string crew)
        {
            var frames = Frames(crew);
            return manifest.clips.Where(clip => clip.sheet == crew).Select(clip => new CharacterAnimations.Clip
            {
                motion = (CharacterMotion)Enum.Parse(typeof(CharacterMotion), clip.motion),
                frames = frames.Skip(clip.first).Take(clip.count).ToArray(),
                framesPerSecond = clip.framesPerSecond,
                loop = clip.loop,
                hitFrame = clip.hitFrame
            }).ToArray();
        }

        public static void Import()
        {
            manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder + "manifest.json"));
            AssetDatabase.Refresh();
            foreach (var entry in manifest.sprites) Import(entry);
        }

        private static void Import(Entry entry)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + entry.name + ".png");
            string stamp = JsonUtility.ToJson(entry);
            if (importer.userData == stamp) return;
            importer.userData = stamp;
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = entry.pixelsPerUnit;
            importer.wrapMode = entry.tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            // The drawings are finer than the screen, so mip maps keep thin strokes from shimmering.
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            var pivot = new Vector2(entry.pivotX, entry.pivotY);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteBorder = Vector4.one * entry.border;
            settings.spriteMode = (int)(entry.count > 1 ? SpriteImportMode.Multiple : SpriteImportMode.Single);
            importer.SetTextureSettings(settings);
            if (entry.count > 1)
            {
                int rows = (entry.count + entry.columns - 1) / entry.columns;
#pragma warning disable CS0618 // The replacement API needs the 2D Sprite package, which nothing else here does.
                importer.spritesheet = Enumerable.Range(0, entry.count).Select(i => new SpriteMetaData
                {
                    name = $"{entry.name}_{i}",
                    rect = new Rect(i % entry.columns * entry.width, (rows - 1 - i / entry.columns) * entry.height, entry.width, entry.height),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = pivot
                }).ToArray();
#pragma warning restore CS0618
            }
            importer.SaveAndReimport();
        }
    }
}
