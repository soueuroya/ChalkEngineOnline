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

        [Tooltip("The share of rocks, bushes and animals that is really there. Trees and the very first segment are left alone.")]
        [Range(0, 1)] public float abundance = 0.85f;

        [Header("More enemies with every segment")]
        [Tooltip("So many segments at the start have the usual number.")]
        [Min(0)] public int calmSegments = 5;
        [Tooltip("Added per segment after that, as a share of the usual number.")]
        [Min(0)] public float enemyGrowth = 0.035f;
        [Tooltip("Never more than this many times the usual number.")]
        [Min(1)] public float mostEnemies = 2.5f;

        [Header("Stretches, counted in segments. The last segment of each is a station")]
        [Min(2)] public int firstStretch = 7;
        [Min(2)] public int minStretch = 6;
        [Min(2)] public int maxStretch = 9;

        [Header("Stations")]
        public ResourceDefinition currency;
        public Shop[] shops = Array.Empty<Shop>();
        [Range(1, 3)] public int goodsPerShop = 3;
        [Tooltip("Every shop has this, whatever else it sells.")]
        public ResourceDefinition staple;
        public CartDefinition[] carts = Array.Empty<CartDefinition>();
        [Range(1, 2)] public int cartsPerStation = 2;

        [Tooltip("Chance that a station has all of it: jobs, shop and carts. Otherwise one of the three is missing.")]
        [Range(0, 1)] public float completeStation = 0.08f;
        [Tooltip("Hardly ever for sale, even in a shop that has them on its list.")]
        public ResourceDefinition[] rareGoods = Array.Empty<ResourceDefinition>();
        [Range(0, 1)] public float rareGoodChance = 0.25f;

        [Header("Places along the line")]
        [Tooltip("Dealt like cards. One in every stretch, sometimes two.")]
        public PlaceDefinition[] places = Array.Empty<PlaceDefinition>();
        [Range(0, 1)] public float secondPlaceChance = 0.35f;

        [Header("A faster engine, in place of a cart at every second station")]
        [Tooltip("Varies like the price of a cart. 0 for none.")]
        [Min(0)] public int speedGold = 20;
        public ResourceAmount[] speedMaterials = Array.Empty<ResourceAmount>();
        public Sprite speedPicture;

        [Header("Jobs and hired hands")]
        public QuestDefinition[] quests = Array.Empty<QuestDefinition>();
        [Range(1, 3)] public int questsPerStation = 2;
        [Tooltip("Who can be hired when playing alone.")]
        public CharacterClassDefinition[] hands = Array.Empty<CharacterClassDefinition>();
        public Vector2Int handGold = new Vector2Int(9, 14);

        [Header("Prices, as a share of what a resource is worth")]
        [Tooltip("Lowest and highest asking price.")]
        public Vector2 buyRate = new Vector2(1f, 1.5f);
        [Tooltip("The same for what every shop has.")]
        public Vector2 stapleRate = new Vector2(0.75f, 2f);
        [Tooltip("Cart prices vary by this much either way.")]
        [Range(0, 0.9f)] public float cartPriceSpread = 0.15f;
        [Tooltip("What a class that haggles gets for jobs.")]
        [Min(1)] public float haggledSelling = 1.35f;

        [Header("Gold for anything the crew brings")]
        [Min(1)] public int sellGold = 2;
        [Tooltip("At a shop that sells the same.")]
        [Min(1)] public int sellGoldWhereSold = 1;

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
