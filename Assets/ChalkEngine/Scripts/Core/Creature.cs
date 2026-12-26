using System;

namespace ChalkEngine.Core
{
    public enum CreatureMood : byte
    {
        Calm,
        Stroll,
        Flee,
        Chase,
        Crouch,
        Leap,
        Rest
    }

    /// <summary>
    /// What the host tells its guests about a creature. Creatures move at a steady speed until they change their mind,
    /// so one message per decision is enough.
    /// </summary>
    public struct CreatureSnapshot : IEquatable<CreatureSnapshot>
    {
        public int Id;
        public byte Kind, Health;
        public CreatureMood Mood;
        public sbyte Facing;
        public byte Deck;
        /// <summary>What it is carrying off: position in the run's list of resources + 1, or 0.</summary>
        public byte Loot;
        public float X, Y, VelocityX, VelocityY;

        public bool Equals(CreatureSnapshot other) => Id == other.Id && Kind == other.Kind && Health == other.Health && Mood == other.Mood
            && Facing == other.Facing && Deck == other.Deck && Loot == other.Loot && X == other.X && Y == other.Y && VelocityX == other.VelocityX && VelocityY == other.VelocityY;
        public override bool Equals(object other) => other is CreatureSnapshot snapshot && Equals(snapshot);
        public override int GetHashCode() => (Id, Health, Mood, X).GetHashCode();
    }

    public sealed class Creature
    {
        public readonly int Id;
        /// <summary>Position in the journey's list of creatures.</summary>
        public readonly int Kind;
        public readonly CreatureDefinition Definition;

        /// <summary>Where the feet are. Y is the height above the ground.</summary>
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float VelocityX { get; internal set; }
        public float VelocityY { get; internal set; }
        public int Health { get; internal set; }
        public int Facing { get; internal set; }
        public CreatureMood Mood { get; internal set; }
        /// <summary>0 on the ground. On the train it is carried along: 1 on the lower floor, 2 on top.</summary>
        public int Deck { get; internal set; }
        /// <summary>Seconds in this mood.</summary>
        public float Age { get; internal set; }

        /// <summary>It never leaves this stretch.</summary>
        internal float MinX = float.NegativeInfinity, MaxX = float.PositiveInfinity;
        internal float Home, Goal, Patience, RestFor, HostX, HostY;
        internal bool HasBitten, IsAngry, IsQuick;
        /// <summary>On its way to another floor. It does not bite on the way.</summary>
        internal bool IsHopping;
        internal int GoalDeck;
        /// <summary>Where a dive ends.</summary>
        internal float GoalY;
        /// <summary>Seconds until a flier thinks about its course again.</summary>
        internal float Turn;
        /// <summary>What a crow has taken. It falls down with the crow.</summary>
        public ResourceDefinition Loot { get; internal set; }
        internal int LootIndex;
        /// <summary>It has been hit since its last leap: now it strikes back, and nothing stops it until it has.</summary>
        internal bool IsBraced;
        /// <summary>Somebody has had it on screen.</summary>
        internal bool WasSeen;

        internal Creature(int id, int kind, CreatureDefinition definition, float x)
        {
            Id = id;
            Kind = kind;
            Definition = definition;
            Health = definition.maxHealth;
            X = Home = Goal = HostX = x;
            Facing = id % 2 == 0 ? 1 : -1;
            Patience = 1f + id % 5 * 0.7f;
        }

        public CreatureSnapshot Capture() => new CreatureSnapshot
        {
            Id = Id, Kind = (byte)Kind, Health = (byte)Math.Max(0, Health), Mood = Mood, Facing = (sbyte)Facing, Deck = (byte)Deck,
            Loot = (byte)LootIndex, X = X, Y = Y, VelocityX = VelocityX, VelocityY = VelocityY
        };
    }
}
