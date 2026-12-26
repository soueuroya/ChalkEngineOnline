using System;

namespace ChalkEngine.Core
{
    public sealed class PlayerState
    {
        /// <summary>Tells crew members apart; the same on every machine.</summary>
        public readonly int Id;
        public readonly CharacterClassDefinition Class;
        public readonly Inventory Inventory;
        public readonly int MaxHealth;
        public readonly int MaxEnergy;

        public int Health { get; private set; }
        public int Energy { get; private set; }
        public bool IsErased { get; private set; }
        /// <summary>From the weapons cart. It is theirs for the rest of the run, whatever becomes of the cart.</summary>
        public bool HasBetterWeapon { get; set; }
        /// <summary>How often the eraser got them.</summary>
        public int Erasures { get; private set; }
        public float RespawnRemaining { get; private set; }

        /// <summary>Where they are, as last reported by the game. The height is that of the middle of the body.</summary>
        public float X { get; private set; }
        public float Y { get; private set; }
        public bool IsAboard { get; private set; }
        public bool IsPlaced { get; private set; }
        /// <summary>0 on the ground, 1 on the lower floor of the train, 2 on top of it. A jump does not count.</summary>
        public int Deck { get; internal set; }
        internal float DeckFor;
        /// <summary>A hired hand whom nobody is playing at the moment.</summary>
        public bool IsOnTheirOwn { get; set; }
        /// <summary>What the person who plays them has on screen, as last reported by the game.</summary>
        internal float SeesFrom { get; private set; }
        internal float SeesTo { get; private set; }
        internal bool HasView { get; private set; }
        private float hurtPause, attackPause;

        /// <summary>Still recovering from the last blow or shot. A little shorter than what the player's own game enforces,
        /// so that a message that arrives early is not lost.</summary>
        public bool IsRecovering => attackPause > 0f;

        internal void Recover(GameBalance balance) => attackPause = Math.Max(0f, balance.attackDelay - 0.35f);

        public event Action Hurt;
        public event Action Erased;
        public event Action Respawned;

        public PlayerState(CharacterClassDefinition characterClass, GameBalance balance, int id = 0)
        {
            Id = id;
            Class = characterClass;
            Inventory = new Inventory(balance.inventorySlots);
            MaxHealth = Health = balance.playerMaxHealth;
            MaxEnergy = Energy = balance.playerMaxEnergy;
        }

        public void MoveTo(float x, float y, bool aboard)
        {
            X = x;
            Y = y;
            IsAboard = aboard;
            IsPlaced = true;
        }

        public void Look(float from, float to)
        {
            SeesFrom = from;
            SeesTo = to;
            HasView = true;
        }

        public void Restore(int health, int energy)
        {
            Health = Math.Min(MaxHealth, Health + health);
            Energy = Math.Min(MaxEnergy, Energy + energy);
        }

        public bool SpendEnergy(int amount)
        {
            if (Energy < amount) return false;
            Energy -= amount;
            return true;
        }

        /// <summary>False if it did not get through.</summary>
        public bool TakeDamage(int amount, GameBalance balance)
        {
            if (IsErased || amount <= 0 || hurtPause > 0f) return false;
            hurtPause = balance.hurtPause;
            Health = Math.Max(0, Health - amount);
            Hurt?.Invoke();
            if (Health == 0) Erase(balance);
            return true;
        }

        public void Tire(int energy)
        {
            if (!IsErased) Energy = Math.Max(0, Energy - energy);
        }

        public void Erase(GameBalance balance)
        {
            if (IsErased) return;
            IsErased = true;
            Erasures++;
            Health = 0;
            RespawnRemaining = balance.respawnDelay;
            if (balance.loseCarriedItems) Inventory.Clear();
            Erased?.Invoke();
            if (RespawnRemaining <= 0f) Respawn(balance);
        }

        public void Tick(float deltaTime, GameBalance balance)
        {
            hurtPause = Math.Max(0f, hurtPause - deltaTime);
            attackPause = Math.Max(0f, attackPause - deltaTime);
            if (!IsErased) return;
            RespawnRemaining -= deltaTime;
            if (RespawnRemaining <= 0f) Respawn(balance);
        }

        /// <summary>Takes over what the host says about this player.</summary>
        public void Apply(int health, int energy, int erasures, bool erased)
        {
            bool caught = erasures != Erasures, hurt = health < Health;
            Erasures = erasures;
            Health = health;
            Energy = energy;
            if (caught)
            {
                IsErased = true;
                Erased?.Invoke();
            }
            else if (hurt) Hurt?.Invoke();
            if (!IsErased || erased) return;
            IsErased = false;
            Respawned?.Invoke();
        }

        private void Respawn(GameBalance balance)
        {
            RespawnRemaining = 0f;
            IsErased = false;
            IsPlaced = false; // Until the game has put them back on the train.
            Health = Math.Min(MaxHealth, balance.respawnHealth);
            Energy = Math.Min(MaxEnergy, balance.respawnEnergy);
            Respawned?.Invoke();
        }
    }
}
