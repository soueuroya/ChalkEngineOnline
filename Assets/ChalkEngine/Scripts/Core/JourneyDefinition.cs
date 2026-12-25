using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    /// <summary>The road ahead: which biomes follow each other, and the station at the end of each stretch.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Journey")]
    public sealed class JourneyDefinition : ScriptableObject
    {
        [Serializable]
        public sealed class Shop
        {
            public string displayName;
            [Tooltip("A few of these are for sale at each station of this kind.")]
            public ResourceDefinition[] goods = Array.Empty<ResourceDefinition>();
        }

        [Tooltip("Every run starts in the first one, which also sets the segment size for the whole run.")]
        public BiomeDefinition[] biomes = Array.Empty<BiomeDefinition>();

        [Header("Stretches, counted in segments. The last segment of each is a station")]
        [Min(2)] public int firstStretch = 7;
        [Min(2)] public int minStretch = 6;
        [Min(2)] public int maxStretch = 9;

        [Header("Stations")]
        public ResourceDefinition currency;
        public Shop[] shops = Array.Empty<Shop>();
        [Range(1, 3)] public int goodsPerShop = 3;
        public CartDefinition[] carts = Array.Empty<CartDefinition>();
        [Range(1, 2)] public int cartsPerStation = 2;

        [Header("Jobs and hired hands")]
        public QuestDefinition[] quests = Array.Empty<QuestDefinition>();
        [Range(1, 3)] public int questsPerStation = 2;
        [Tooltip("Who can be hired when playing alone.")]
        public CharacterClassDefinition[] hands = Array.Empty<CharacterClassDefinition>();
        public Vector2Int handGold = new Vector2Int(9, 14);

        [Header("Prices, as a share of what a resource is worth")]
        [Tooltip("Lowest and highest asking price.")]
        public Vector2 buyRate = new Vector2(1f, 1.5f);
        [Tooltip("Lowest and highest offer for what the crew brings.")]
        public Vector2 sellRate = new Vector2(0.45f, 0.8f);
        [Tooltip("Cart prices vary by this much either way.")]
        [Range(0, 0.9f)] public float cartPriceSpread = 0.15f;
        [Tooltip("What a class that haggles pays and gets.")]
        [Min(0)] public float haggledBuying = 0.75f;
        [Min(1)] public float haggledSelling = 1.35f;

        public bool HasStations => shops.Length > 0;

        /// <summary>One biome without end and without stations.</summary>
        public static JourneyDefinition Only(BiomeDefinition biome)
        {
            var journey = CreateInstance<JourneyDefinition>();
            journey.hideFlags = HideFlags.DontSave;
            journey.biomes = new[] { biome };
            return journey;
        }
    }
}
