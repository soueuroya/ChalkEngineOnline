using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>What a player chose in the pause menu. Kept on this computer.</summary>
    public static class GameSettings
    {
        private const string Prefix = "ChalkEngine.";

        public static float SoundVolume { get => Read("Sound", 1f); set => Write("Sound", value); }
        public static float MusicVolume { get => Read("Music", 0.6f); set => Write("Music", value); }
        /// <summary>The view trembles when the train crashes.</summary>
        public static bool Shake { get => Read("Shake", 1f) > 0.5f; set => Write("Shake", value ? 1f : 0f); }
        /// <summary>Repairs take one tap instead of holding the key.</summary>
        public static bool TapToRepair { get => Read("TapToRepair", 0f) > 0.5f; set => Write("TapToRepair", value ? 1f : 0f); }

        private static float Read(string key, float usual) => PlayerPrefs.GetFloat(Prefix + key, usual);

        private static void Write(string key, float value) => PlayerPrefs.SetFloat(Prefix + key, Mathf.Round(value * 100f) / 100f);
    }
}
