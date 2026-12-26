using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    [Serializable]
    public sealed class Recipe
    {
        public ResourceAmount[] inputs = Array.Empty<ResourceAmount>();
        public ResourceAmount output;
    }

    /// <summary>How the goods in a cart are drawn: one picture for every few of them.</summary>
    [Serializable]
    public struct GoodsDisplay
    {
        public ResourceDefinition resource;
        [Tooltip("Used in turn.")]
        public Sprite[] sprites;
        [Tooltip("Filled in this order. From the rear of the cart, at ground level.")]
        public Vector2[] spots;
        [Tooltip("How many of them one picture stands for.")]
        [Min(1)] public int each;
        [Min(0)] public float scale;
    }

    /// <summary>A cart that can be bought at a station and hangs behind the engine for the rest of the run.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Cart")]
    public sealed class CartDefinition : ScriptableObject
    {
        public string displayName;
        [Tooltip("One line for the shop.")]
        public string description;
        public Sprite sprite;
        [Min(1)] public float length = 4.8f;
        [Tooltip("Has a roof to walk on.")]
        public bool hasRoof = true;

        [Header("Price")]
        [Min(0)] public int gold = 20;
        [Tooltip("Asked for on top of the gold.")]
        public ResourceAmount[] materials = Array.Empty<ResourceAmount>();

        [Header("Work")]
        [Tooltip("Name of the spot where the crew works.")]
        public string workplace;
        public string verb = "make";
        [Tooltip("Where that spot is, from the rear of the cart.")]
        public float workplaceX = 3.4f;
        [Tooltip("Decides who works for free.")]
        public ActionKind action;
        public CharacterMotion motion = CharacterMotion.Hammer;
        [Tooltip("The first one the crew has everything for is made.")]
        public Recipe[] recipes = Array.Empty<Recipe>();
        [Tooltip("What is made stays in the cart until somebody takes it, instead of going into the bag of whoever made it.")]
        public bool keepsOutput;

        [Header("Weapons")]
        [Tooltip("What it costs here to improve the weapon of one crew member: one hit less for everything. Empty for any other cart.")]
        public ResourceAmount[] weaponCost = Array.Empty<ResourceAmount>();

        [Header("Storage")]
        [Tooltip("Room for each of the resources it stores. 0 for a cart that is not for storage.")]
        [Min(0)] public int extraStorage;
        public ResourceDefinition[] stores = Array.Empty<ResourceDefinition>();

        [Header("Look")]
        public GoodsDisplay[] displays = Array.Empty<GoodsDisplay>();

        public bool IsStorage => extraStorage > 0;
        public bool ImprovesWeapons => weaponCost.Length > 0;
        public bool Stores(ResourceDefinition resource) => IsStorage && Array.IndexOf(stores, resource) >= 0;

        /// <summary>What lies in here is free to use anywhere, as opposed to waiting to be worked on.</summary>
        public bool Offers(ResourceDefinition resource) =>
            Stores(resource) || keepsOutput && Array.Exists(recipes, recipe => recipe.output.resource == resource);

        /// <summary>Whether it is part of anything made here.</summary>
        public bool Uses(ResourceDefinition resource) =>
            Array.Exists(recipes, recipe => Array.Exists(recipe.inputs, input => input.resource == resource));
    }
}
