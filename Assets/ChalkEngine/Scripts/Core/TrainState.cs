using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    public sealed class TrainState
    {
        private readonly GameBalance balance;
        private readonly List<CartDefinition> carts = new List<CartDefinition>();
        private float cartsLength;
        private bool following;
        private float hostX;
        private float glide;

        /// <summary>World X of the front of the engine. Also the distance travelled, as runs start at 0.</summary>
        public float FrontX { get; private set; }
        public float EngineRearX => FrontX - balance.trainLength;
        /// <summary>The end of the last cart.</summary>
        public float RearX => EngineRearX - cartsLength;
        public float Speed { get; private set; }
        /// <summary>How fast the floor really moves. Differs from Speed only while a guest's copy catches up with the host.</summary>
        public float Velocity => following ? glide : Speed;
        /// <summary>Broken tracks driven into so far.</summary>
        public int Crashes { get; private set; }
        public float Fuel { get; private set; }
        public int Health { get; private set; }
        public int Notch { get; private set; }
        public bool IsBlocked { get; private set; }
        public bool HasDeparted { get; private set; }

        /// <summary>From the engine backwards.</summary>
        public IReadOnlyList<CartDefinition> Carts => carts;
        public bool HasCart(CartDefinition cart) => carts.Contains(cart);

        public int MaxHealth => balance.trainMaxHealth;
        public int MaxNotch => balance.notchSpeeds.Length - 1;
        public float FuelFraction => Fuel / balance.fuelCapacity;

        public int SpeedUpgrades { get; private set; }
        public bool CanSpeedUp => SpeedUpgrades < balance.maxSpeedUpgrades;
        /// <summary>What the upgrades have added to the speed it started with, as a share.</summary>
        public float ExtraSpeed => balance.speedUpgrade * SpeedUpgrades;

        /// <summary>How fast it goes at this notch.</summary>
        public float SpeedAt(int notch) => balance.notchSpeeds[notch] * (1f + ExtraSpeed);

        public event Action<int> Crashed;

        public TrainState(GameBalance balance)
        {
            this.balance = balance;
            Health = Math.Min(balance.trainStartHealth, balance.trainMaxHealth);
            Fuel = Math.Min(balance.startFuel, balance.fuelCapacity);
        }

        public bool SetNotch(int notch)
        {
            notch = Math.Max(0, Math.Min(MaxNotch, notch));
            if (notch == Notch) return false;
            Notch = notch;
            return true;
        }

        public bool CanAcceptFuel => Fuel < balance.fuelCapacity - 0.5f;

        public void AddFuel(float amount) => Fuel = Math.Min(balance.fuelCapacity, Fuel + amount);

        public bool Repair(int amount = 1)
        {
            if (Health >= MaxHealth) return false;
            Health = Math.Min(MaxHealth, Health + amount);
            return true;
        }

        /// <summary>One of each kind.</summary>
        internal bool AddCart(CartDefinition cart)
        {
            if (HasCart(cart)) return false;
            carts.Add(cart);
            cartsLength += cart.length;
            return true;
        }

        /// <summary>The last one comes off. Null if there is none.</summary>
        internal CartDefinition DropCart()
        {
            if (carts.Count == 0) return null;
            var cart = carts[carts.Count - 1];
            carts.RemoveAt(carts.Count - 1);
            cartsLength -= cart.length;
            if (carts.Count == 0) cartsLength = 0f;
            return cart;
        }

        internal bool SpeedUp()
        {
            if (!CanSpeedUp) return false;
            SpeedUpgrades++;
            return true;
        }

        public void TakeDamage(int amount) => Health = Math.Max(0, Health - amount);

        /// <param name="blockX">X of the next unrepaired track break, or infinity.</param>
        public void Tick(float deltaTime, float blockX)
        {
            if (IsBlocked && FrontX < blockX - 0.01f) IsBlocked = false;
            if (IsBlocked)
            {
                Speed = 0f;
                return;
            }

            float target = Fuel > 0f ? SpeedAt(Notch) : 0f;
            float step = balance.trainAcceleration * deltaTime;
            Speed = Speed < target ? Math.Min(target, Speed + step) : Math.Max(target, Speed - step);
            if (Speed <= 0f) return;

            HasDeparted = true;
            float distance = Speed * deltaTime;
            if (FrontX + distance >= blockX)
            {
                distance = Math.Max(0f, blockX - FrontX);
                Stop(blockX);
            }
            FrontX += distance;
            Fuel = Math.Max(0f, Fuel - distance * balance.notchBurn[Notch] * (1f + balance.cartBurn * carts.Count));
        }

        internal void Apply(RunSnapshot host, bool snap, float snapDistance)
        {
            following = true;
            hostX = host.TrainX;
            Speed = host.TrainSpeed;
            Fuel = host.Fuel;
            Health = host.Health;
            Notch = host.Notch;
            IsBlocked = host.Blocked;
            HasDeparted = host.Departed;
            SpeedUpgrades = host.SpeedUpgrades;
            if (snap || Math.Abs(hostX - FrontX) > snapDistance) FrontX = hostX;
            bool crashed = Crashes != host.Crashes;
            Crashes = host.Crashes;
            if (crashed && !snap) Crashed?.Invoke(balance.crashDamage);
        }

        /// <summary>Keeps rolling between two messages from the host, easing towards where the host says it is.</summary>
        internal void Glide(float deltaTime)
        {
            hostX += Speed * deltaTime;
            float error = hostX - FrontX;
            glide = Math.Abs(error) < 0.004f ? Speed : Speed + Math.Max(-2f, Math.Min(2f, error * 5f));
            // Too far ahead of a rolling train: wait for the host. A train never rolls backwards.
            if (Speed > 0f) glide = Math.Max(0f, glide);
            FrontX += glide * deltaTime;
        }

        internal void StopFollowing() => following = false;

        private void Stop(float blockX)
        {
            IsBlocked = true;
            Speed = 0f;
            Notch = 0;
            Crashes++;
            TakeDamage(balance.crashDamage);
            Crashed?.Invoke(balance.crashDamage);
        }
    }
}
