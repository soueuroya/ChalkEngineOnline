using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A spot on the engine where the crew can work.</summary>
    public sealed class TrainStation : Interactable
    {
        public enum Kind
        {
            LogPile,
            Furnace,
            Lever,
            Repair
        }

        [SerializeField] private Kind kind;
        [SerializeField] private ResourceDefinition fuel;

        public Kind StationKind => kind;

        /// <summary>The cowcatcher only needs attention while a bar is missing.</summary>
        public override bool IsAvailable =>
            base.IsAvailable && (kind != Kind.Repair || Run.Session.Train.Health < Run.Session.Train.MaxHealth);

        public override CharacterMotion Motion => kind == Kind.Repair ? CharacterMotion.Hammer
            : kind == Kind.Lever ? CharacterMotion.None : CharacterMotion.Gather;
        protected override bool NeedsFacing => kind == Kind.Repair;
        public override float MotionSpeed(PlayerState player) =>
            kind == Kind.Repair ? Run.Session.WorkSpeed(player, ActionKind.RepairTrain) : 1.5f;

        public override float HoldSeconds(PlayerState player) => kind == Kind.Repair
            ? Run.Session.Balance.repairSeconds / Run.Session.WorkSpeed(player, ActionKind.RepairTrain)
            : 0f;

        public override string Title => kind switch
        {
            Kind.LogPile => "log pile",
            Kind.Furnace => "fire",
            Kind.Lever => "speed",
            _ => "cowcatcher"
        };

        public override string Prompt(PlayerState player) => kind switch
        {
            Kind.LogPile => Keys(Key("Q", "take", Run.Session.CanTake(player, fuel)), Key("E", "store", Run.Session.CanStore(player, fuel))),
            Kind.Furnace => Keys(Key("Q", "cook", CanCook(player)), Key("E", BurnText(player), CanInteract(player))),
            Kind.Lever => Keys(Key("Q", "slower", Run.Session.CanShift(-1)), Key("E", "faster", Run.Session.CanShift(1))),
            _ => Key("E", "hold to repair", CanInteract(player))
        };

        public override string Details(PlayerState player)
        {
            var session = Run.Session;
            return kind switch
            {
                Kind.LogPile => $"{session.Storage.Count(fuel)} / {session.Storage.Capacity} stored",
                Kind.Furnace => FurnaceDetails(player),
                Kind.Lever => SpeedName(session.Train.Notch),
                _ => $"{RunSession.Describe(session.TrainRepairPrice(player))} = +{session.TrainRepairHealth(player)}  {EnergyNote(player, ActionKind.RepairTrain)}".TrimEnd()
            };
        }

        public override ActionResult CanInteract(PlayerState player)
        {
            var session = Run.Session;
            switch (kind)
            {
                case Kind.Repair: return session.CanRepairTrain(player);
                case Kind.Furnace: return session.CanFeedFurnace(player, session.FindFuel(player));
                case Kind.LogPile: return session.CanStore(player, fuel);
                default: return session.CanShift(1);
            }
        }

        public override ActionResult Interact(PlayerState player) => Run.Request(player, kind switch
        {
            Kind.LogPile => new RunCommand(CommandKind.Store, FuelIndex),
            Kind.Furnace => new RunCommand(CommandKind.FeedFurnace, Run.Session.IndexOf(Run.Session.FindFuel(player))),
            Kind.Lever => new RunCommand(CommandKind.Shift, 1),
            _ => new RunCommand(CommandKind.RepairTrain)
        });

        public override ActionResult InteractSecondary(PlayerState player) => kind switch
        {
            Kind.Lever => Run.Request(player, new RunCommand(CommandKind.Shift, -1)),
            Kind.LogPile => Run.Request(player, new RunCommand(CommandKind.Take, FuelIndex)),
            Kind.Furnace => Run.Request(player, new RunCommand(CommandKind.Cook, Run.Session.IndexOf(Run.Session.FindCookable(player)))),
            _ => ActionResult.Fail(null)
        };

        private ActionResult CanCook(PlayerState player) => Run.Session.CanCook(player, Run.Session.FindCookable(player));

        private string BurnText(PlayerState player)
        {
            var next = Run.Session.FindFuel(player);
            return next == null || next == fuel ? "burn a log" : $"burn {next.displayName.ToLowerInvariant()}";
        }

        private string FurnaceDetails(PlayerState player)
        {
            var session = Run.Session;
            var next = session.FindFuel(player);
            int left = next == null ? 0 : session.Available(player, next);
            string ready = next == null ? "" : $"{left} {(next == fuel ? "logs" : next.displayName.ToLowerInvariant())}";
            var raw = session.FindCookable(player);
            if (raw == null) return left > 0 ? ready + " ready" : "";
            var cooking = CanCook(player);
            string meat = cooking.Success
                ? $"{session.Available(player, raw)} {raw.displayName.ToLowerInvariant()}  {EnergyNote(player, ActionKind.Cook)}".TrimEnd()
                : cooking.Message;
            return left > 0 ? $"{ready}   {meat}" : meat;
        }

        private int FuelIndex => Run.Session.IndexOf(fuel);

        public static string SpeedName(int notch) => notch == 0 ? "stopped" : notch == 1 ? "slow" : "fast";
    }
}
