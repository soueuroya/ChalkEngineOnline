namespace ChalkEngine.Core
{
    /// <summary>Work a crew member can do. Classes list the kinds they perform for free.</summary>
    public enum ActionKind
    {
        Forage,
        Chop,
        Mine,
        RepairTrain,
        RepairTrack,
        Cook,
        /// <summary>Buying, selling, and taking on and handing in jobs.</summary>
        Trade
    }
}
