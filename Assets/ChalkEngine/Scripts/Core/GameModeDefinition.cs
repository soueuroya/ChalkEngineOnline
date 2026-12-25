using UnityEngine;

namespace ChalkEngine.Core
{
    /// <summary>What is different about a run. A new way to play is a new one of these, listed in the scene's RunController.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Game Mode")]
    public sealed class GameModeDefinition : ScriptableObject
    {
        public string displayName;
        [Tooltip("One line for the class screen.")]
        public string description;

        public bool hasEraser = true;
        [Tooltip("The share of everything there is to gather and hunt, trees and the very first segment included.")]
        [Range(0.1f, 1f)] public float resources = 1f;
        [Tooltip("How many enemies there are along the track, compared to the usual. Guards of a secret stay as they are.")]
        [Range(0f, 4f)] public float enemies = 1f;
        [Tooltip("How much players are hurt, compared to the usual.")]
        [Range(0f, 5f)] public float playerDamage = 1f;
    }
}
