using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    [CreateAssetMenu(menuName = "Chalk Engine/Biome")]
    public sealed class BiomeDefinition : ScriptableObject
    {
        [Serializable]
        public struct NodeSpawn
        {
            public GatherNodeDefinition node;
            [Min(0)] public float weight;
            [Tooltip("Placed in every segment, before random filling.")]
            [Min(0)] public int guaranteedEarly;
            [Tooltip("Guaranteed count once the run passes Early Segments.")]
            [Min(0)] public int guaranteedLate;
            [Tooltip("Exact count in the hand-tuned starting segment.")]
            [Min(0)] public int startingCount;
        }

        [Serializable]
        public struct CreatureSpawn
        {
            public CreatureDefinition creature;
            [Tooltip("Chance for each of them, in every segment.")]
            [Range(0, 1)] public float chance;
            [Min(1)] public int upTo;
            [Tooltip("None before this segment.")]
            [Min(0)] public int firstSegment;
        }

        public string displayName;
        [Tooltip("World length of one generated segment.")]
        [Min(8)] public float segmentLength = 24f;
        [Tooltip("Positions per segment that may hold a node.")]
        [Range(2, 32)] public int slotsPerSegment = 8;
        [Range(0, 1)] public float fillChance = 0.36f;
        [Tooltip("Used instead during Early Segments, where more is guaranteed.")]
        [Range(0, 1)] public float earlyFillChance = 0.2f;
        public NodeSpawn[] nodes = Array.Empty<NodeSpawn>();
        [Tooltip("Segments that use the 'early' guarantees.")]
        [Min(0)] public int earlySegments = 10;

        [Header("Wildlife")]
        public CreatureSpawn[] creatures = Array.Empty<CreatureSpawn>();

        [Header("Secret")]
        [Tooltip("Hidden places. One of them may turn up in every stretch of this land, and none comes back before the others were there.")]
        public SecretDefinition[] secrets = Array.Empty<SecretDefinition>();
        [Range(0, 1)] public float secretChance = 0.8f;

        [Header("Broken track")]
        [Min(1)] public int firstBrokenTrackSegment = 5;
        [Range(0, 1)] public float brokenTrackChance = 0.35f;
        [Tooltip("A train stopped at a break covers this much track. Guaranteed nodes are kept out from under it.")]
        [Min(0)] public float breakClearance = 8.5f;
        [Tooltip("Rocks on the way to a break, so that it can always be mended: one piece of stone and iron each.")]
        [Min(1)] public int rocksAtBreak = 3;

        [Header("Look")]
        [Tooltip("Tiled along the horizon, one behind the other: far, middle, near.")]
        public Sprite[] backdrops = Array.Empty<Sprite>();
        [Tooltip("Small things on the ground that do nothing.")]
        public Sprite[] decor = Array.Empty<Sprite>();
        [Tooltip("Said when the crew arrives: what is to be found here.")]
        public string arrival;
    }
}
