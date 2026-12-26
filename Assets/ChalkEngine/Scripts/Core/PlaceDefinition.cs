using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    // Stored by number in the data assets, so new ones go last.
    public enum PlaceKind
    {
        /// <summary>Brace it with planks, or cross it slowly. At any other speed it costs the train a bar.</summary>
        Bridge,
        /// <summary>A cart somebody left behind: repair it and hang it on, or take it apart.</summary>
        Wreck,
        /// <summary>Boarded up, it stops the eraser for a while.</summary>
        Barricade
    }

    /// <summary>A place along the line where the crew has something to decide.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Place")]
    public sealed class PlaceDefinition : ScriptableObject
    {
        public string displayName;
        public PlaceKind kind;
        [Tooltip("As it is found, after it was used, and once it is broken or taken apart.")]
        public Sprite[] stages = Array.Empty<Sprite>();
        public int sortingOrder = 4;
        [Tooltip("Said when somebody first comes near one.")]
        public string clue;
        public string verb = "repair";
        [Tooltip("Taken from the bag and from the stores of the train.")]
        public ResourceAmount[] price = Array.Empty<ResourceAmount>();
        [Tooltip("What a wreck yields when it is taken apart.")]
        public ResourceAmount[] spoils = Array.Empty<ResourceAmount>();
        [Tooltip("How long a barricade stops the eraser.")]
        [Min(0)] public float holdSeconds = 20f;
        [Tooltip("From the middle of a bridge to either end.")]
        [Min(0)] public float halfLength = 4.5f;
        [Tooltip("Trees and rocks keep this far from the middle.")]
        [Min(0)] public float clearance = 3.2f;
    }

    public enum PlaceStage
    {
        New,
        /// <summary>Braced, hung on, or boarded up.</summary>
        Used,
        /// <summary>Cracked, taken apart, or erased.</summary>
        Spent
    }

    /// <summary>What has happened to one place of this run.</summary>
    public sealed class PlaceState
    {
        /// <summary>The segment it lies in.</summary>
        public readonly int Id;
        public readonly PlaceDefinition Definition;
        public readonly float X;
        /// <summary>Only a wreck has one.</summary>
        public readonly CartDefinition Cart;
        public PlaceStage Stage { get; internal set; }

        public float Start => X - Definition.halfLength;
        public float End => X + Definition.halfLength;

        public PlaceState(int id, PlaceDefinition definition, float x, CartDefinition cart = null)
        {
            Id = id;
            Definition = definition;
            X = x;
            Cart = cart;
        }
    }
}
