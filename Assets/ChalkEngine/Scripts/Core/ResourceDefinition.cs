using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    [CreateAssetMenu(menuName = "Chalk Engine/Resource")]
    public sealed class ResourceDefinition : ScriptableObject
    {
        public string displayName;
        public Sprite icon;
        public Color tint = Color.white;
        [Tooltip("How many fit into one slot. 0 = any number, also in a store on the train.")]
        [Min(0)] public int maxStack = 5;

        [Header("Use")]
        [Tooltip("Fuel added when one unit is burned in the furnace. 0 = not a fuel.")]
        [Min(0)] public float fuelValue;
        [Min(0)] public int energyRestored;
        [Min(0)] public int healthRestored;

        [Tooltip("What it turns into over the fire. Empty = cannot be cooked.")]
        public ResourceDefinition cooksInto;

        [Header("Trade")]
        [Tooltip("What it is worth in gold. Stations ask more and pay less. 0 = not traded.")]
        [Min(0)] public int goldValue;

        public int StackLimit => maxStack > 0 ? maxStack : int.MaxValue;
        public bool IsFuel => fuelValue > 0f;
        public bool IsFood => energyRestored > 0 || healthRestored > 0;
    }

    [Serializable]
    public struct ResourceAmount
    {
        public ResourceDefinition resource;
        [Min(1)] public int amount;

        public ResourceAmount(ResourceDefinition resource, int amount)
        {
            this.resource = resource;
            this.amount = amount;
        }
    }
}
