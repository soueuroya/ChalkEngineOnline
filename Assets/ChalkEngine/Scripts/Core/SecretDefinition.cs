using System;
using UnityEngine;

namespace ChalkEngine.Core
{
    /// <summary>
    /// A place off the beaten track: a blocked door, ladders, floors, chests and a treasure. All positions are relative to the door,
    /// on the ground. Anything below the ground is reached by ladder only.
    /// </summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Secret")]
    public sealed class SecretDefinition : ScriptableObject
    {
        [Serializable]
        public struct Floor
        {
            public float left, right, y;
        }

        [Serializable]
        public struct Ladder
        {
            public float x, bottom, top;
        }

        [Serializable]
        public struct Chest
        {
            public float x, y;
            public int minGold, maxGold;
            public ResourceAmount[] extras;
            [Tooltip("No chest, but the treasure itself: stations pay for it.")]
            public bool relic;
        }

        [Serializable]
        public struct Guard
        {
            public CreatureDefinition creature;
            public float x, y;
            [Tooltip("It never leaves this stretch of its floor.")]
            public float left, right;
        }

        public string displayName;
        public Sprite art;
        public int sortingOrder = 3;

        [Tooltip("Said when somebody first comes near.")]
        public string clue;

        [Header("Door")]
        public string doorName;
        public string doorVerb = "clear";
        [Tooltip("Whoever does this for free opens the door with one blow.")]
        public ActionKind doorAction;
        [Tooltip("Blows it takes everybody else. Each costs energy.")]
        [Range(1, 7)] public int doorHits = 3;
        [Tooltip("One picture per blow it has taken.")]
        public Sprite[] doorStages = Array.Empty<Sprite>();
        [Tooltip("Said when the door is open.")]
        public string opened;

        [Header("Inside")]
        [Tooltip("Can be dropped through.")]
        public Floor[] floors = Array.Empty<Floor>();
        [Tooltip("Solid rock.")]
        public Rect[] walls = Array.Empty<Rect>();
        public Ladder[] ladders = Array.Empty<Ladder>();
        [Tooltip("Up to 15.")]
        public Chest[] chests = Array.Empty<Chest>();
        public Guard[] guards = Array.Empty<Guard>();

        [Header("Treasure")]
        public string relicName;
        [Tooltip("Lies there for everybody to see until somebody takes it.")]
        public Sprite relicArt;
        [Min(0)] public int relicGold = 20;

        [Header("Room")]
        [Tooltip("Trees and rocks keep this far from the door.")]
        [Min(0)] public float clearance = 3.2f;
    }

    /// <summary>What has happened to one secret of this run.</summary>
    public sealed class SecretState
    {
        /// <summary>The segment it lies in.</summary>
        public readonly int Id;
        public readonly SecretDefinition Definition;
        public readonly float X;
        public int Hits { get; internal set; }
        /// <summary>One bit per chest.</summary>
        internal int Emptied;

        public bool IsOpen => Hits >= Definition.doorHits;
        public bool IsEmptied(int chest) => (Emptied & 1 << chest) != 0;

        /// <summary>All of it in one number, for the guests.</summary>
        public int Code => Emptied << 3 | Hits;

        public SecretState(int id, SecretDefinition definition, float x)
        {
            Id = id;
            Definition = definition;
            X = x;
        }

        internal void Apply(int code)
        {
            Hits = code & 7;
            Emptied = code >> 3;
        }
    }
}
