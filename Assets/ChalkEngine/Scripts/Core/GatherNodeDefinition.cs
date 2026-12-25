using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    [CreateAssetMenu(menuName = "Chalk Engine/Gather Node")]
    public sealed class GatherNodeDefinition : ScriptableObject
    {
        /// <summary>How the node looks after a number of resources have been taken from it.</summary>
        [Serializable]
        public struct Stage
        {
            [Tooltip("Looping frames: wind, breathing. One frame for things that never move.")]
            public Sprite[] idle;
            [Tooltip("Played once when somebody brushes past or strikes it. Optional.")]
            public Sprite[] rustle;
        }

        public string displayName;
        public string verb = "gather";
        public ActionKind action;
        [Tooltip("One resource comes out per tap, in this order. The node is gone when all are out.")]
        public ResourceAmount[] drops = Array.Empty<ResourceAmount>();

        [Header("Rare drop, with the last resource")]
        public ResourceDefinition rareDrop;
        [Range(0, 1)] public float rareChance;
        [Min(1)] public int rareAmount = 1;

        [Header("Look")]
        public Stage[] stages = Array.Empty<Stage>();
        [Min(1)] public float framesPerSecond = 8f;
        [Tooltip("How far from the middle of the node a crew member can work on it.")]
        [Min(0)] public float reach = 1.5f;
        [Tooltip("Height of the floating prompt above the ground.")]
        [Min(0)] public float promptHeight = 2f;

        public int TotalDrops
        {
            get
            {
                int total = 0;
                foreach (var drop in drops) total += drop.amount;
                return total;
            }
        }

        /// <summary>The resource that comes out on the given tap, counting from 0.</summary>
        public ResourceDefinition DropAt(int tap)
        {
            foreach (var drop in drops)
            {
                if (tap < drop.amount) return drop.resource;
                tap -= drop.amount;
            }
            return null;
        }
    }
}
