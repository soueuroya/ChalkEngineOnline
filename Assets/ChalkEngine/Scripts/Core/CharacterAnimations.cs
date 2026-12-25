using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    public enum CharacterMotion
    {
        None,
        Idle,
        Run,
        Jump,
        Fall,
        Land,
        Chop,
        Mine,
        Gather,
        Hammer,
        Shoot,
        Eat,
        Cane,
        Climb,
        Skid
    }

    /// <summary>Hand-posed frame sequences for one crew member. Hat and tools are part of every drawing.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Character Animations")]
    public sealed class CharacterAnimations : ScriptableObject
    {
        [Serializable]
        public sealed class Clip
        {
            public CharacterMotion motion;
            public Sprite[] frames = Array.Empty<Sprite>();
            [Min(1)] public float framesPerSecond = 12f;
            public bool loop;
            [Tooltip("Frame on which the blow lands or the arrow leaves. -1 for none.")]
            public int hitFrame = -1;
        }

        public Clip[] clips = Array.Empty<Clip>();

        public Clip Find(CharacterMotion motion) => Array.Find(clips, clip => clip.motion == motion);
    }
}
