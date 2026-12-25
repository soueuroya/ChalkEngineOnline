using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    /// <summary>Every tunable rule that is not owned by a specific resource, class, node or biome.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Game Balance")]
    public sealed class GameBalance : ScriptableObject
    {
        [Header("Train")]
        [Min(1)] public int trainMaxHealth = 4;
        [Min(1)] public int trainStartHealth = 1;
        [Min(1)] public float fuelCapacity = 60f;
        [Min(0)] public float startFuel;
        [Min(1)] public float trainLength = 7.6f;
        [Tooltip("Speed at each lever notch. Element 0 is stopped.")]
        public float[] notchSpeeds = { 0f, 1.6f, 2.6f };
        [Tooltip("Fuel burned per world unit travelled at each notch.")]
        public float[] notchBurn = { 0f, 0.8333f, 1.0833f };
        [Min(0.1f)] public float trainAcceleration = 1.5f;
        [Tooltip("What each upgrade adds, as a share of the speed the train starts with.")]
        [Min(0)] public float speedUpgrade = 0.1f;
        [Range(0, 9)] public int maxSpeedUpgrades = 2;
        [Tooltip("How much of each resource the train can store. The log pile draws up to 10.")]
        [Min(1)] public int storageCapacity = 10;
        [Tooltip("How much of each ingredient can wait in a kitchen, workshop or forge cart.")]
        [Min(1)] public int cartStock = 10;
        public ResourceAmount[] trainRepairCost = Array.Empty<ResourceAmount>();
        [Tooltip("Better material from the carts. Used first when there is enough of it and enough to mend.")]
        public ResourceAmount[] trainRepairUpgrade = Array.Empty<ResourceAmount>();
        [Tooltip("Health that the better material brings back.")]
        [Min(1)] public int trainUpgradeHealth = 2;
        [Tooltip("Extra fuel burned for every cart, as a share.")]
        [Min(0)] public float cartBurn = 0.08f;

        [Header("Broken track")]
        public ResourceAmount[] trackRepairCost = Array.Empty<ResourceAmount>();
        [Tooltip("Used instead when there is enough of it.")]
        public ResourceAmount[] trackRepairUpgrade = Array.Empty<ResourceAmount>();
        [Tooltip("With the front of the train this close to the break, its stores can be used. From farther away it has to be carried.")]
        [Min(0)] public float trackRepairReach = 6f;
        [Tooltip("Health lost by driving into a break. Stopping short of it and repairing costs nothing.")]
        [Min(0)] public int crashDamage = 1;

        [Header("Player")]
        [Min(1)] public int playerMaxHealth = 5;
        [Min(1)] public int playerMaxEnergy = 5;
        [Min(0)] public int offSpecialtyEnergyCost = 1;
        [Min(1)] public int inventorySlots = 6;
        [Min(0.05f)] public float repairSeconds = 1.5f;
        [Tooltip("From the start of one chop, swing of the pick or search to the next. Specialists are faster.")]
        [Min(0)] public float workDelay = 0.75f;

        [Header("Fighting")]
        [Tooltip("From the start of one blow or shot to the next.")]
        [Min(0)] public float attackDelay = 1f;
        [Tooltip("How far in front of the body a blow lands.")]
        [Min(0)] public float swingReach = 1.3f;
        [Tooltip("After being hurt, nothing else hurts for this long.")]
        [Min(0)] public float hurtPause = 1f;

        [Header("Erased players")]
        [Tooltip("0 puts them back on the train at once.")]
        [Min(0)] public float respawnDelay;
        [Min(1)] public int respawnHealth = 3;
        [Min(0)] public int respawnEnergy = 2;
        public bool loseCarriedItems = true;

        [Header("Eraser")]
        [Tooltip("Gap between the eraser and the back of the train at the start.")]
        [Min(1)] public float eraserStartGap = 26f;
        [Tooltip("Speed when the train first leaves.")]
        [Min(0)] public float eraserStartSpeed = 0.5f;
        [Tooltip("How far the train has travelled when the eraser reaches full speed. It rises gently until then.")]
        [Min(1)] public float eraserFullSpeedAt = 800f;
        [Min(0)] public float eraserMaxSpeed = 2.4f;
        [Tooltip("Beyond this gap the eraser hurries so the threat never disappears.")]
        [Min(1)] public float eraserCatchUpGap = 40f;
        [Min(1)] public float eraserCatchUpMultiplier = 2.5f;
        [Min(0)] public float eraserWarningGap = 12f;

        [Header("World")]
        [Tooltip("How far ahead of the train the world is drawn. Players cannot go past it.")]
        [Min(5)] public float drawAhead = 26f;
    }
}
