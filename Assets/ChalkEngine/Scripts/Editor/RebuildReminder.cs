using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChalkEngine.EditorTools
{
    /// <summary>
    /// The scene, prefabs and data come out of the builder. When its code is newer than what it built, this offers to run it:
    /// once after the scripts were compiled, and again whenever Play is pressed.
    /// </summary>
    public static class RebuildReminder
    {
        private const string StampPath = "Assets/ChalkEngine/Data/BuildStamp.txt";
        private const string Asked = "ChalkEngine.AskedToRebuild";

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            // Tests and builds from the command line look after themselves.
            if (Application.isBatchMode) return;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || !IsStale || SessionState.GetString(Asked, "") == Current()) return;
                SessionState.SetString(Asked, Current());
                if (Ask("Later")) Build();
            };
        }

        private static void OnPlay(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode || !IsStale || !Ask("Play anyway")) return;
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += Build;
        }

        private static bool IsStale => !File.Exists(StampPath) || File.ReadAllText(StampPath).Trim() != Current();

        private static bool Ask(string no) => EditorUtility.DisplayDialog("Chalk Engine has changed",
            "The Run scene, prefabs and data are older than the code, so new features are missing and rules are out of date.\n\n"
            + "Rebuilding replaces the Run scene and the prefabs in ChalkEngine/Prefabs.", "Rebuild now", no);

        private static void Build()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) ProjectBuilder.Build();
        }

        /// <summary>Everything is up to date with the code as it is now.</summary>
        internal static void Stamp()
        {
            File.WriteAllText(StampPath, Current() + "\n");
            AssetDatabase.ImportAsset(StampPath);
        }

        /// <summary>A fingerprint of the code that builds, whatever its line endings.</summary>
        private static string Current()
        {
            var code = new StringBuilder();
            foreach (string path in Directory.GetFiles("Assets/ChalkEngine/Scripts/Editor", "*.cs").OrderBy(Path.GetFileName, StringComparer.Ordinal))
                code.Append(File.ReadAllText(path).Replace("\r", ""));
            using var hash = MD5.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(code.ToString()))).Replace("-", "");
        }
    }
}
