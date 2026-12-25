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
        [Tooltip("Its room for every resource. A cart with extra room stores and hands out anything.")]
        [Min(0)] public int extraStorage;

        /// <summary>Whether it is part of anything made here.</summary>
        public bool Uses(ResourceDefinition resource) =>
            Array.Exists(recipes, recipe => Array.Exists(recipe.inputs, input => input.resource == resource));
    }
}
