using System;

namespace ChalkEngine.Core
{
    public enum CommandKind : byte
    {
        None,
        Gather,
        FeedFurnace,
        Store,
        Take,
        RepairTrain,
        RepairTrack,
        Shift,
        Eat,
        Drop,
        PickUp,
        Shoot,
        Erase,
        Swing,
        Cook,
        Buy,
        Sell,
        BuyCart,
        Craft,
        OpenDoor,
        OpenChest,
        AcceptQuest,
        FinishQuest,
        Hire,
        BuySpeed,
        /// <summary>Brace a bridge, repair or strip a wreck, build a barricade.</summary>
        UsePlace,
        UpgradeWeapon
    }

    /// <summary>
    /// Everything a crew member can ask of the run, as plain numbers. Solo and host play execute it on the spot;
    /// a guest's copy of the game sends it to the host.
    /// </summary>
    public struct RunCommand : IEquatable<RunCommand>
    {
        public CommandKind Kind;
        /// <summary>Node, break or item id, resource index, inventory slot lever step, offer or recipe, depending on the kind.</summary>
        public int Target;
        /// <summary>Start and speed of something thrown or shot. For a blow, where from and which way.
        /// For a sale or a finished job, X is the station and Y the amount. A sale out of one slot has its number + 1 in VelocityX.
        /// For storing and taking, X is the store on the train.</summary>
        public float X, Y, VelocityX, VelocityY;

        public RunCommand(CommandKind kind, int target = 0, float x = 0f, float y = 0f, float velocityX = 0f, float velocityY = 0f)
        {
            Kind = kind;
            Target = target;
            X = x;
            Y = y;
            VelocityX = velocityX;
            VelocityY = velocityY;
        }

        public bool Equals(RunCommand other) => Kind == other.Kind && Target == other.Target && X == other.X && Y == other.Y
            && VelocityX == other.VelocityX && VelocityY == other.VelocityY;
        public override bool Equals(object other) => other is RunCommand command && Equals(command);
        public override int GetHashCode() => ((int)Kind, Target, X, Y).GetHashCode();
    }
}
