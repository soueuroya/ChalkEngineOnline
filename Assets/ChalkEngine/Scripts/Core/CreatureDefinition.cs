using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    /// <summary>An animal. Shy ones run or fly from anybody on foot; hostile ones hunt them.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Creature")]
    public sealed class CreatureDefinition : ScriptableObject
    {
        [Serializable]
        public struct Clip
        {
            public Sprite[] frames;
            [Min(1)] public float framesPerSecond;
        }

        public string displayName;
        [Min(1)] public int maxHealth = 1;
        [Tooltip("How much work it is to hunt one. Decides the size and pay of a hunting job.")]
        [Min(1)] public int huntWork = 1;
        [Tooltip("Left behind when it is caught.")]
        public ResourceAmount drop;
        [Tooltip("Width and height of the part that can be hit, standing on the ground.")]
        public Vector2 size = Vector2.one;

        [Header("Moving")]
        [Min(0)] public float walkSpeed = 1f;
        [Min(0)] public float runSpeed = 5f;
        [Tooltip("Strolls this far from where it lives.")]
        [Min(0)] public float roamRange = 3f;
        [Tooltip("Notices somebody on foot from this far away.")]
        [Min(0)] public float noticeRange = 5f;
        [Tooltip("Flees into the air at this speed and does not come back. 0 stays on the ground.")]
        [Min(0)] public float climbSpeed;

        [Header("Hunting the crew")]
        [Tooltip("0 for shy animals.")]
        [Min(0)] public int biteDamage;
        [Tooltip("Crouches to leap from this distance.")]
        [Min(0)] public float leapRange = 2f;
        [Min(0)] public float leapSpeed = 5f;
        [Tooltip("The warning before a leap: time to jump, hit back or get away.")]
        [Min(0)] public float crouchSeconds = 0.9f;
        [Tooltip("Chance that it hardly gives a warning before it leaps.")]
        [Range(0, 1)] public float firstStrikeChance = 0.25f;
        [Min(0)] public float quickCrouchSeconds = 0.25f;
        [Min(0)] public float leapSeconds = 0.35f;
        [Min(0)] public float restSeconds = 0.9f;
        [Tooltip("Stops the chase beyond this distance.")]
        [Min(0)] public float giveUpRange = 14f;

        [Tooltip("Hisses before it leaps, instead of growling.")]
        public bool hisses;

        [Header("Look")]
        public Clip idle;
        public Clip walk;
        public Clip run;
        public Clip crouch;
        public Clip leap;

        public bool IsHostile => biteDamage > 0;
        public bool Flies => climbSpeed > 0f;
    }
}
