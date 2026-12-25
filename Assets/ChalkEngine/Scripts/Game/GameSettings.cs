using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>What a player chose in the pause menu. Kept on this computer.</summary>
    public static class GameSettings
    {
        private const string Prefix = "ChalkEngine.";

        /// <summary>From 0 (silent) to 1.</summary>
        public static float Volume(AudioChannel channel) => Mathf.Clamp01(Read(Key(channel), channel == AudioChannel.Music ? 0.6f : 1f));
        public static void SetVolume(AudioChannel channel, float volume) => Write(Key(channel), Mathf.Clamp01(volume));

        // Kept under the names they had before there was a mixer.
        private static string Key(AudioChannel channel) =>
            channel == AudioChannel.Music ? "Music" : channel == AudioChannel.Effects ? "Sound" : "Volume." + channel;

        /// <summary>The view trembles when the train crashes.</summary>
        public static bool Shake { get => Read("Shake", 1f) > 0.5f; set => Write("Shake", value ? 1f : 0f); }
        /// <summary>Repairs take one tap instead of holding the key.</summary>
        public static bool TapToRepair { get => Read("TapToRepair", 0f) > 0.5f; set => Write("TapToRepair", value ? 1f : 0f); }

        private static float Read(string key, float usual) => PlayerPrefs.GetFloat(Prefix + key, usual);

        private static void Write(string key, float value) => PlayerPrefs.SetFloat(Prefix + key, Mathf.Round(value * 100f) / 100f);
    }
}
