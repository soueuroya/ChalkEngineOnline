using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // Jobs from the notice boards, and hands for hire.
    public sealed partial class RunSession
    {
        public const int MaxJobs = 1, MaxCrew = 4;
        /// <summary>Treasures are numbered from here, by the secret they come from.</summary>
        private const int RelicBase = 1 << 24;

        private readonly List<QuestState> quests = new List<QuestState>();
        private readonly HashSet<int> hiredAt = new HashSet<int>();

        /// <summary>In the order they were taken on, finished ones included.</summary>
        public IReadOnlyList<QuestState> Quests => quests;

        public event Action<QuestState> QuestChanged;
        /// <summary>Somebody was hired at this station.</summary>
        public event Action<PlayerState, StationPlan> HandHired;

        /// <summary>Hired hands are for those who travel alone. Set by the game.</summary>
        public bool TravelsAlone { get; set; } = true;

        public QuestState FindQuest(int id) => quests.Find(quest => quest.Id == id);

        public int QuestsDone => quests.FindAll(quest => quest.Status == QuestStatus.Done).Count;

        /// <summary>Somebody is waiting to be brought to the next station.</summary>
        public bool HasPassenger => quests.Exists(quest => quest.Status == QuestStatus.Active && quest.Plan.Kind == QuestKind.Escort);

        public int Reward(PlayerState player, QuestPlan plan) =>
            player.Class.haggles ? (int)Math.Ceiling(plan.Gold * journey.haggledSelling - 0.01f) : plan.Gold;

        public ActionResult CanAccept(PlayerState player, StationPlan station, int offer)
        {
            if (IsOver || player.IsErased || station == null || offer < 0 || offer >= station.Quests.Length) return ActionResult.Fail(null);
            var plan = station.Quests[offer];
            if (FindQuest(plan.Id) != null) return ActionResult.Fail(null);
            int jobs = quests.FindAll(quest => quest.Status == QuestStatus.Active && quest.Plan.Kind != QuestKind.Relic).Count;
            return jobs < MaxJobs ? CanWork(player, ActionKind.Trade) : ActionResult.Fail("Finish the job you have first");
        }

        private ActionResult TryAccept(PlayerState player, StationPlan station, int offer)
        {
            player.SpendEnergy(EnergyCost(player, ActionKind.Trade));
            Begin(station.Quests[offer]);
            return ActionResult.Ok("Job taken: " + station.Quests[offer].Text);
        }

        /// <summary>Whether this station is the one that pays for it, ready or not.</summary>
        public static bool IsFor(QuestState quest, StationPlan station) =>
            quest.Status == QuestStatus.Active && (quest.Plan.Station == station.Number
                || quest.Plan.Station < 0 && (quest.Plan.Kind != QuestKind.Hunt || quest.Progress >= quest.Plan.Amount));

        public ActionResult CanFinish(PlayerState player, StationPlan station, QuestState quest)
        {
            if (IsOver || player.IsErased || station == null || quest == null || !IsFor(quest, station)) return ActionResult.Fail(null);
            var plan = quest.Plan;
            var price = new ResourceAmount(plan.Resource, plan.Amount);
            if (plan.Kind == QuestKind.Bring && Available(player, plan.Resource) < plan.Amount)
                return ActionResult.Fail($"Needs {plan.Amount} {plan.Resource.displayName}");
            var allowed = CanWork(player, ActionKind.Trade);
            if (!allowed.Success) return allowed;
            int gold = Reward(player, plan);
            bool fits = plan.Kind == QuestKind.Bring
                ? player.Inventory.CanTrade(Currency, gold, price) : player.Inventory.CanTrade(Currency, gold);
            return fits ? ActionResult.Ok() : ActionResult.Fail("No room for the gold");
        }

        private ActionResult TryFinish(PlayerState player, QuestState quest)
        {
            var plan = quest.Plan;
            player.SpendEnergy(EnergyCost(player, ActionKind.Trade));
            if (plan.Kind == QuestKind.Bring) Take(player, plan.Resource, plan.Amount);
            int gold = Reward(player, plan);
            player.Inventory.Add(Currency, gold);
            quest.Progress = plan.Amount;
            Settle(quest, QuestStatus.Done);
            return ActionResult.Ok($"Job done!   +{gold} gold");
        }

        /// <summary>The host's word on a job.</summary>
        public void ApplyQuest(int id, int code)
        {
            var quest = FindQuest(id);
            if (quest == null)
            {
                var plan = FindPlan(id);
                if (plan == null) return;
                quests.Add(quest = new QuestState(plan));
            }
            else if (quest.Code == code) return;
            quest.Progress = code >> 2;
            quest.Status = (QuestStatus)(code & 3);
            QuestChanged?.Invoke(quest);
        }

        private QuestPlan FindPlan(int id)
        {
            if (id >= RelicBase) return generator.SecretAt(id - RelicBase) is { } secret ? RelicPlan(id - RelicBase, secret) : null;
            var offers = generator.QuestsAt(id / Block);
            return id >= 0 && id % Block < offers.Length ? offers[id % Block] : null;
        }

        private static QuestPlan RelicPlan(int secret, SecretDefinition definition) => new QuestPlan
        {
            Id = RelicBase + secret, Kind = QuestKind.Relic, Title = definition.relicName, Gold = definition.relicGold
        };

        private void Begin(QuestPlan plan)
        {
            var quest = new QuestState(plan);
            quests.Add(quest);
            QuestChanged?.Invoke(quest);
        }

        private void Settle(QuestState quest, QuestStatus status)
        {
            quest.Status = status;
            QuestChanged?.Invoke(quest);
        }

        private void CountKill(CreatureDefinition kind)
        {
            foreach (var quest in quests)
            {
                if (quest.Status != QuestStatus.Active || quest.Plan.Creature != kind || quest.Progress >= quest.Plan.Amount) continue;
                quest.Progress++;
                QuestChanged?.Invoke(quest);
                return;
            }
        }

        private void FailQuests(Predicate<QuestPlan> affected)
        {
            if (IsReplica) return;
            foreach (var quest in quests)
                if (quest.Status == QuestStatus.Active && affected(quest.Plan)) Settle(quest, QuestStatus.Failed);
        }

        // ---------------------------------------------------------------- hired hands

        /// <summary>The crew has one of each at most.</summary>
        public bool IsInCrew(CharacterClassDefinition characterClass) => players.Exists(player => player.Class == characterClass);

        /// <summary>Who is looking for work at this station, or null. Never somebody the crew already has.</summary>
        public CharacterClassDefinition HandAt(StationPlan station)
        {
            if (!TravelsAlone || IsReplica || hiredAt.Contains(station.Number) || players.Count >= MaxCrew) return null;
            foreach (int index in station.Hands)
                if (!IsInCrew(journey.hands[index])) return journey.hands[index];
            return null;
        }

        public int HirePrice(PlayerState player, StationPlan station) =>
            player.Class.haggles ? (int)Math.Ceiling(station.HandGold * journey.haggledBuying - 0.01f) : station.HandGold;

        public ActionResult CanHire(PlayerState player, StationPlan station)
        {
            if (IsOver || player.IsErased || station == null || HandAt(station) == null) return ActionResult.Fail(null);
            int price = HirePrice(player, station);
            return Available(player, Currency) < price ? ActionResult.Fail($"Asks for {price} gold") : ActionResult.Ok();
        }

        private ActionResult TryHire(PlayerState player, StationPlan station)
        {
            var hand = HandAt(station);
            Take(player, Currency, HirePrice(player, station));
            hiredAt.Add(station.Number);
            HandHired?.Invoke(AddPlayer(hand), station);
            return ActionResult.Ok($"The {hand.displayName} joins you!  [Tab] switches between you");
        }
    }
}
