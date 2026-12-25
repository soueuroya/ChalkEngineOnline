using System;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>One-line hint that walks a new player through the opening, then goes quiet.</summary>
    [Serializable]
    public sealed class ObjectiveGuide
    {
        private RunSession known;
        private bool repairedOnce;

        public string Current(RunSession session, PlayerState player)
        {
            if (known != session) repairedOnce = false;
            known = session;
            var train = session.Train;
            if (train.Health > session.Balance.trainStartHealth) repairedOnce = true;

            if (train.Fuel <= 0f)
                return session.FindFuel(player) == null
                    ? "Chop a tree for logs - they fuel the train"
                    : "Hop on the train and burn logs next to the gauge";
            if (!train.HasDeparted) return train.Notch == 0
                ? "Jump up to the cab and pull the lever." + (session.Eraser.Exists ? " The eraser wakes up when you do!" : "")
                : "";
            if (repairedOnce) return "";

            if (!session.CanAfford(player, session.TrainRepairPrice(player)))
                return $"The cowcatcher is nearly gone. A new bar needs {RunSession.Describe(session.Balance.trainRepairCost)}";
            return "Repair the cowcatcher at the front of the engine";
        }
    }
}
