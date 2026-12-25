using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // A guest's copy of the host's run. It answers the same questions, but only the host's word changes it.
    public sealed partial class RunSession
    {
        private const float SnapDistance = 4f;

        // The host may be a step ahead with news about track this copy has not drawn yet.
        private readonly Dictionary<int, int> knownTaken = new Dictionary<int, int>();
        private readonly HashSet<int> knownRepaired = new HashSet<int>();

        public bool IsReplica { get; private set; }

        /// <summary>A copy that follows a host, starting from wherever the host's run is by now.</summary>
        public static RunSession Follow(GameBalance balance, BiomeDefinition biome, int seed, RunSnapshot start) =>
            Follow(balance, JourneyDefinition.Only(biome), seed, start);

        public static RunSession Follow(GameBalance balance, JourneyDefinition journey, int seed, RunSnapshot start, GameModeDefinition mode = null)
        {
            var session = new RunSession(balance, journey, seed, mode) { IsReplica = true };
            session.Apply(start, true);
            // Whatever has been erased already never needs to be drawn.
            session.nextSegment = Math.Max(0, (int)Math.Floor(start.EraserX / session.generator.SegmentLength));
            return session;
        }

        public RunSnapshot Capture() => new RunSnapshot
        {
            TrainX = Train.FrontX,
            TrainSpeed = Train.Speed,
            Fuel = Train.Fuel,
            Health = (byte)Train.Health,
            Notch = (byte)Train.Notch,
            Crashes = (byte)Train.Crashes,
            SpeedUpgrades = (byte)Train.SpeedUpgrades,
            Blocked = Train.IsBlocked,
            Departed = Train.HasDeparted,
            EraserX = Eraser.X,
            EraserSpeed = Eraser.Speed,
            EraserAwake = Eraser.IsActive,
            EndReason = EndReason,
            EndCause = EndCause
        };

        public void Apply(RunSnapshot snapshot) => Apply(snapshot, false);

        private void Apply(RunSnapshot snapshot, bool snap)
        {
            if (!IsReplica) return;
            Train.Apply(snapshot, snap, SnapDistance);
            Eraser.Apply(snapshot, snap, SnapDistance);
            if (snapshot.EndReason == RunEndReason.None || IsOver) return;
            EndReason = snapshot.EndReason;
            EndCause = snapshot.EndCause;
            Ended?.Invoke(EndReason);
        }

        public void ApplyTaken(int nodeId, int taken)
        {
            knownTaken[nodeId] = taken;
            var node = FindNode(nodeId);
            if (node == null || node.Taken == taken) return;
            node.Taken = taken;
            NodeChanged?.Invoke(node);
        }

        public void ApplyRepaired(int breakId)
        {
            knownRepaired.Add(breakId);
            var trackBreak = FindBreak(breakId);
            if (trackBreak == null || trackBreak.IsRepaired) return;
            trackBreak.IsRepaired = true;
            TrackRepaired?.Invoke(trackBreak);
        }

        public void ApplyItem(LooseItem item)
        {
            var known = FindItem(item.Id);
            if (known != null) SetAmount(known, item.Amount);
            else if (item.Amount > 0) Appear(item);
        }

        public PlayerState ApplyPlayer(CharacterClassDefinition characterClass, int id)
        {
            var player = new PlayerState(characterClass, Balance, id);
            players.Add(player);
            nextPlayer = Math.Max(nextPlayer, id + 1);
            return player;
        }

        /// <summary>The host is gone. This copy becomes a run of its own, with only the given player left in it.</summary>
        public void TakeOver(PlayerState player)
        {
            if (!IsReplica) return;
            IsReplica = false;
            Train.StopFollowing();
            players.Clear();
            players.Add(player);
        }

        private void GlideAlong(float deltaTime)
        {
            Train.Glide(deltaTime);
            Eraser.Glide(deltaTime);
            GlideWildlife(deltaTime);
        }
    }
}
