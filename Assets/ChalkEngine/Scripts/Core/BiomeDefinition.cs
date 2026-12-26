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

        /// <summary>Something that falls or hangs in the air everywhere.</summary>
        [Serializable]
        public sealed class Weather
        {
            public string name;
            [Tooltip("All from one sheet. Every fleck is one of these.")]
            public Sprite[] sprites = Array.Empty<Sprite>();
            [Min(0)] public float perSecond = 10f;
            [Tooltip("Width of the picture, smallest and largest.")]
            public Vector2 size = new Vector2(0.2f, 0.3f);
            [Tooltip("Slowest and fastest speed downwards.")]
            public Vector2 fall = new Vector2(0.8f, 1.4f);
            [Tooltip("Negative blows to the left.")]
            public float wind = -0.6f;
            [Min(0)] public float sway;
            [Tooltip("Degrees per second. 0 for streaks, which point the way they fly.")]
            [Min(0)] public float spin;
            [Tooltip("Hangs in the air for so long, at the heights below. 0 falls from the top to the ground.")]
            [Min(0)] public float seconds;
            public Vector2 height = new Vector2(0.3f, 5f);
            [Range(0, 1)] public float alpha = 0.6f;
            [Tooltip("Below 0 behind the track, above 30 in front of everything.")]
            public int order = -30;
        }

        /// <summary>Something that crosses the background now and then.</summary>
        [Serializable]
        public sealed class Passer
        {
            public string name;
            public Sprite[] frames = Array.Empty<Sprite>();
            [Min(0)] public float framesPerSecond = 10f;
            [Tooltip("Seconds between two visits.")]
            public Vector2 every = new Vector2(12f, 30f);
            public Vector2Int count = Vector2Int.one;
            public bool inFormation;
            [Tooltip("Distance between those that come together.")]
            public Vector2 spread = Vector2.one;
            [Tooltip("Above the ground.")]
            public Vector2 height = new Vector2(4f, 6f);
            public Vector2 speed = new Vector2(1f, 2f);
            public Vector2 scale = Vector2.one;
            [Tooltip("1 is as far away as the sky, 0 right at the track.")]
            [Range(0, 1)] public float depth = 0.7f;
            [Range(0, 1)] public float alpha = 0.5f;
            public int order = -47;
            [Min(0)] public float bob;
            [Min(0)] public float bobSpeed = 1f;
            [Tooltip("Hops along the ground instead of swaying.")]
            public bool bounces;
            public float spin;
            [Tooltip("Goes where the wind goes, faster in a gust.")]
            public bool followsWind;
            [Tooltip("Appears in the middle of the view and fades again after so long. 0 crosses the view.")]
            [Min(0)] public float seconds;
            [Tooltip("Plays its frames one time and is gone.")]
            public bool once;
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
        public Weather[] weather = Array.Empty<Weather>();
        public Passer[] passers = Array.Empty<Passer>();
        [Tooltip("The wind comes in gusts here.")]
        public bool gusts;

        [Header("Music. Both start together, are equally long and loop")]
        public AudioClip music;
        [Tooltip("Comes in on top while enemies are after the player.")]
        public AudioClip combatMusic;
    }
}
