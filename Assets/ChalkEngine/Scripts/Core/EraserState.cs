using System;

namespace ChalkEngine.Core
{
    public sealed class EraserState
    {
        private readonly GameBalance balance;
        private float hostX;

        /// <summary>Everything to the left of X has been erased.</summary>
        public float X { get; private set; }
        public float Speed { get; private set; }
        public bool IsActive { get; private set; }

        public EraserState(GameBalance balance, float trainRearX)
        {
            this.balance = balance;
            X = trainRearX - balance.eraserStartGap;
        }

        internal void Apply(RunSnapshot host, bool snap, float snapDistance)
        {
            hostX = host.EraserX;
            Speed = host.EraserSpeed;
            IsActive = host.EraserAwake;
            if (snap || Math.Abs(hostX - X) > snapDistance) X = hostX;
        }

        internal void Glide(float deltaTime)
        {
            hostX += Speed * deltaTime;
            X += (Speed + Math.Max(-2f, Math.Min(2f, (hostX - X) * 5f))) * deltaTime;
        }

        public void Tick(float deltaTime, TrainState train)
        {
            // Grace period: the eraser wakes up when the train first moves, then never stops.
            if (!IsActive && train.HasDeparted) IsActive = true;
            if (!IsActive) return;

            // Slow at first, gently rising to full speed: time to get warmed up.
            float t = Math.Max(0f, Math.Min(1f, train.FrontX / balance.eraserFullSpeedAt));
            float eased = t * t * (3f - 2f * t);
            Speed = balance.eraserStartSpeed + (balance.eraserMaxSpeed - balance.eraserStartSpeed) * eased;
            // Hurrying after a train far ahead also builds up, so an early lead stays a lead.
            if (train.RearX - X > balance.eraserCatchUpGap) Speed *= 1f + (balance.eraserCatchUpMultiplier - 1f) * t;
            X += Speed * deltaTime;
        }
    }
}
