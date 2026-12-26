using System;
using UnityEngine;

namespace ChalkEngine.Game
{
    public enum Sound
    {
        // Actions: pitch varies a little so repeats do not sound mechanical.
        Chop,
        Mine,
        Rustle,
        TreeFall,
        RockCrumble,
        Hammer,
        Pickup,
        Eat,
        BowShoot,
        ArrowHit,
        Step,
        Jump,
        Land,
        LogStore,
        FeedFire,
        Lever,
        Erased,
        Redrawn,
        Crash,
        // Signals: always the same.
        Whistle,
        Repaired,
        Warning,
        Denied,
        Click,
        GameOver,
        // Loops.
        TrainLoop,
        FireLoop,
        EraserLoop,
        WindLoop,
        // Added later. Saved by number, so new ones go last.
        Growl,
        Bite,
        Yelp,
        Thump,
        Flutter,
        Swing,
        Hurt,
        Sizzle,
        Coin,
        Saw,
        Anvil,
        Couple,
        Bell,
        Chest,
        Hiss,
        JobDone,
        Join,
        Music,
        Skid,
        Caw,
        Screech,
        Rattle,
        SnakeStrike,
        SnakeDeath
    }

    /// <summary>Clips and mix. Volumes can be tuned here without code.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Sound Bank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [HideInInspector] public string name;
            public Sound sound;
            [Tooltip("One is picked at random.")]
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0, 1)] public float volume = 0.7f;
            [Range(0, 0.5f)] public float pitchVariation;
        }

        [Range(0, 1)] public float masterVolume = 0.8f;
        public Entry[] entries = Array.Empty<Entry>();

        public Entry Find(Sound sound) => Array.Find(entries, entry => entry.sound == sound);

        public static bool VariesInPitch(Sound sound) => sound >= Sound.Skid
            || sound != Sound.Bell && sound < Sound.JobDone && (sound < Sound.Whistle || sound > Sound.WindLoop);

        /// <summary>The volume setting that a sound listens to.</summary>
        public static AudioChannel ChannelOf(Sound sound)
        {
            switch (sound)
            {
                case Sound.Music: return AudioChannel.Music;
                case Sound.WindLoop: return AudioChannel.Ambience;
                case Sound.TrainLoop:
                case Sound.FireLoop:
                case Sound.Whistle:
                case Sound.FeedFire:
                case Sound.Lever:
                case Sound.Couple:
                case Sound.Crash: return AudioChannel.Train;
                default: return AudioChannel.Effects;
            }
        }

        /// <summary>Starting mix: clips are normalised, so small sounds have to be turned down.</summary>
        public static float DefaultVolume(Sound sound) => sound switch
        {
            Sound.Step => 0.14f,
            Sound.Jump => 0.22f,
            Sound.Land => 0.3f,
            Sound.Rustle => 0.4f,
            Sound.Click => 0.4f,
            Sound.Denied => 0.35f,
            Sound.Pickup => 0.4f,
            Sound.ArrowHit => 0.4f,
            Sound.Eat => 0.55f,
            Sound.Whistle => 0.5f,
            Sound.Warning => 0.45f,
            Sound.Crash => 0.9f,
            Sound.GameOver => 0.7f,
            Sound.TrainLoop => 0.4f,
            Sound.FireLoop => 0.22f,
            Sound.EraserLoop => 0.6f,
            Sound.WindLoop => 0.0625f, // 0.05 after the master volume.
            Sound.Growl => 0.6f,
            Sound.Bite => 0.55f,
            Sound.Yelp => 0.4f,
            Sound.Thump => 0.5f,
            Sound.Flutter => 0.3f,
            Sound.Swing => 0.3f,
            Sound.Hurt => 0.6f,
            Sound.Sizzle => 0.45f,
            Sound.Coin => 0.4f,
            Sound.Saw => 0.45f,
            Sound.Anvil => 0.4f,
            Sound.Couple => 0.65f,
            Sound.Bell => 0.4f,
            Sound.Chest => 0.5f,
            Sound.Hiss => 0.5f,
            Sound.JobDone => 0.5f,
            Sound.Join => 0.45f,
            Sound.Music => 0.3f,
            Sound.Skid => 0.3f,
            Sound.Caw => 0.4f,
            Sound.Screech => 0.5f,
            Sound.Rattle => 0.5f,
            Sound.SnakeStrike => 0.55f,
            Sound.SnakeDeath => 0.5f,
            _ => 0.6f
        };
    }
}
