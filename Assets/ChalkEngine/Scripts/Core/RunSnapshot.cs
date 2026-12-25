using System;

namespace ChalkEngine.Core
{
    /// <summary>The part of a run that changes all the time, sent from the host to its guests many times a second.</summary>
    public struct RunSnapshot : IEquatable<RunSnapshot>
    {
        public float TrainX, TrainSpeed, Fuel, EraserX, EraserSpeed;
        public byte Health, Notch, Crashes, SpeedUpgrades;
        public bool Blocked, Departed, EraserAwake;
        public RunEndReason EndReason;
        public RunEndCause EndCause;

        public bool Equals(RunSnapshot other) => TrainX == other.TrainX && TrainSpeed == other.TrainSpeed && Fuel == other.Fuel
            && EraserX == other.EraserX && EraserSpeed == other.EraserSpeed && Health == other.Health && Notch == other.Notch
            && Crashes == other.Crashes && SpeedUpgrades == other.SpeedUpgrades && Blocked == other.Blocked && Departed == other.Departed
            && EraserAwake == other.EraserAwake && EndReason == other.EndReason && EndCause == other.EndCause;
        public override bool Equals(object other) => other is RunSnapshot snapshot && Equals(snapshot);
        public override int GetHashCode() => (TrainX, Fuel, EraserX, Health, Notch).GetHashCode();
    }
}
