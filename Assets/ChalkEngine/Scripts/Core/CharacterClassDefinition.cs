using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    [CreateAssetMenu(menuName = "Chalk Engine/Character Class")]
    public sealed class CharacterClassDefinition : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;
        [Tooltip("Actions this class performs without spending energy.")]
        public ActionKind[] specialties = Array.Empty<ActionKind>();
        [Tooltip("Work speed multiplier on specialty actions.")]
        [Min(0.1f)] public float specialtySpeed = 1.5f;
        [Tooltip("How fast this class mends the train and broken track, compared with everybody else.")]
        [Min(0.1f)] public float repairSpeed = 1f;
        [Tooltip("Extra camera size: how much farther this class can see.")]
        [Min(0)] public float extraSight;
        [Tooltip("At the lever the camera zooms out and pans ahead to show what is coming.")]
        public bool seesAheadWhenDriving;

        [Tooltip("Carries a bow.")]
        public bool canShoot;

        [Tooltip("Actions that empty a tree, rock or bush in one go.")]
        public ActionKind[] takesAll = Array.Empty<ActionKind>();
        [Tooltip("Gets better prices at stations.")]
        public bool haggles;
        [Tooltip("What a blow looks like. None uses the tool of the trade.")]
        public CharacterMotion attackMotion;

        [Header("Fighting")]
        [Tooltip("What it fights with, as said at the weapons cart.")]
        public string weapon = "tool";
        [Tooltip("Hits this class needs to beat a wolf or any other enemy.")]
        [Min(1)] public int hitsPerEnemy = 3;
        [Tooltip("Hits this class needs to catch an animal. Birds always take one.")]
        [Min(1)] public int hitsPerAnimal = 2;

        [Header("Look")]
        public CharacterAnimations animations;
        public Sprite portrait;
        public Color accent = Color.white;

        /// <summary>How this class fights: a bow, or whatever tool it is good with.</summary>
        public CharacterMotion AttackMotion => attackMotion != CharacterMotion.None ? attackMotion
            : canShoot ? CharacterMotion.Shoot
            : IsSpecialty(ActionKind.Mine) ? CharacterMotion.Mine : CharacterMotion.Chop;

        public bool TakesAll(ActionKind kind) => Array.IndexOf(takesAll, kind) >= 0;

        public bool IsSpecialty(ActionKind kind) => Array.IndexOf(specialties, kind) >= 0;
    }
}
