using UnityEngine;

namespace ChalkEngine.Core
{
    // Stored by number in the data assets, so new ones go last.
    public enum QuestKind
    {
        /// <summary>Bring materials to the next station.</summary>
        Bring,
        /// <summary>Hunt animals, then tell any station.</summary>
        Hunt,
        /// <summary>Take a passenger to the next station without a crash.</summary>
        Escort,
        /// <summary>Treasure from a secret, for any station.</summary>
        Relic
    }

    /// <summary>A kind of job on the notice boards. Amounts and rewards are rolled within these limits.</summary>
    [CreateAssetMenu(menuName = "Chalk Engine/Quest")]
    public sealed class QuestDefinition : ScriptableObject
    {
        public string displayName;
        public QuestKind kind;
        [Tooltip("Gold for doing it at all.")]
        public Vector2Int gold = new Vector2Int(4, 7);
        [Tooltip("On top, as a share of what the materials are worth, or per point of health of the animals.")]
        [Min(0)] public float goldForWork = 1.2f;
        [Tooltip("How much it asks for: worth of the materials in gold, or health of the animals.")]
        public Vector2 size = new Vector2(8f, 13f);
        [Tooltip("For hunts. Only those that live in the land ahead are asked for.")]
        public CreatureDefinition[] creatures = System.Array.Empty<CreatureDefinition>();
    }

    /// <summary>One job, as it hangs on a board. Follows from the seed alone.</summary>
    public sealed class QuestPlan
    {
        public int Id;
        public string Title;
        public QuestKind Kind;
        public ResourceDefinition Resource;
        public CreatureDefinition Creature;
        public int Amount = 1;
        public int Gold;
        /// <summary>Only good at this station. -1 for any.</summary>
        public int Station = -1;
        /// <summary>The next station has no notice board, so it is the one after that.</summary>
        public bool SkipsOne;

        private string Goal => SkipsOne ? "the station after next" : "the next station";

        public string Text => Kind switch
        {
            QuestKind.Bring => $"Bring {Amount} {Resource.displayName} to {Goal}",
            QuestKind.Hunt => $"Hunt {Amount} {Creature.displayName.ToLowerInvariant()}{(Amount > 1 && Creature.displayName != "Deer" ? "s" : "")}",
            QuestKind.Escort => $"Take a passenger to {Goal} without a crash",
            _ => $"Bring the {Title} to a notice board"
        };
    }

    public enum QuestStatus : byte
    {
        Active,
        Done,
        Failed
    }

    public sealed class QuestState
    {
        public readonly QuestPlan Plan;
        public int Progress { get; internal set; }
        public QuestStatus Status { get; internal set; }

        public int Id => Plan.Id;
        public int Code => Progress << 2 | (int)Status;

        public QuestState(QuestPlan plan) => Plan = plan;
    }
}
