using System;

namespace ChalkEngine.Core
{
    public sealed class EraserState
    {
        /// <summary>Without an eraser the board is still wiped, this much farther back, where nobody can see it.</summary>
        private const float OutOfSight = 20f;

        private readonly GameBalance balance;
        private float hostX;

        /// <summary>False in a mode without one. Nothing ever wakes up then.</summary>
        public readonly bool Exists;
        /// <summary>How close somebody on foot can get to it from the start.</summary>
        public float Margin => Exists ? 1.5f : OutOfSight;

        /// <summary>Everything to the left of X has been erased.</summary>
        public float X { get; private set; }
        public float Speed { get; private set; }
        public bool IsActive { get; private set; }
        /// <summary>A barricade is in its way.</summary>
        public bool IsHeld => IsActive && Speed <= 0f;
        private float heldFor;

        public EraserState(GameBalance balance, float trainRearX, bool exists = true)
        {
            this.balance = balance;
            Exists = exists;
            X = trainRearX - balance.eraserStartGap - (exists ? 0f : OutOfSight);
        }

        /// <summary>In place of Tick when there is no eraser: whatever lies far behind the train and the whole crew is forgotten.</summary>
        internal void Trail(float last) => X = Math.Max(X, last - balance.eraserStartGap - OutOfSight);

        internal void Hold(float x, float seconds)
        {
            X = x;
            Speed = 0f;
            heldFor = seconds;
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
            if (!Exists) return;
            if (!IsActive && train.HasDeparted) IsActive = true;
            if (!IsActive) return;
            if (heldFor > 0f)
            {
                heldFor -= deltaTime;
                Speed = 0f;
                return;
            }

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
