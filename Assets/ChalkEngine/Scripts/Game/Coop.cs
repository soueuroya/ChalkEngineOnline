using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Somebody aboard, whether played on this machine or on another one.</summary>
    public interface ICrewMember
    {
        PlayerState State { get; }
        Vector2 Position { get; }
        bool IsWalking { get; }
        bool IsAboard { get; }
    }

    /// <summary>What the game needs from the network. Solo play has none, so no rule may depend on it.</summary>
    public interface ICoop
    {
        /// <summary>Playing in somebody else's run.</summary>
        bool IsGuest { get; }
        /// <summary>Asks the host for a place in the run. The host answers by sending the new crew member.</summary>
        void RequestPlace(int classIndex);
        /// <summary>Asks the host to carry out a command of the local player.</summary>
        void Send(RunCommand command);
        /// <summary>Lets the guests see and hear what somebody did.</summary>
        void Broadcast(PlayerState actor, RunCommand command, Vector2 position);
    }
}
