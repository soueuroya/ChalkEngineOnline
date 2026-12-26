using System;

namespace ChalkEngine.Core
{
    // Enemies that do not hunt like a wolf: crows and eagles from above, snakes from the grass.
    public sealed partial class RunSession
    {
        /// <summary>A flier thinks again this often, so that a guest needs only a few messages.</summary>
        private const float TurnSeconds = 0.5f;
        /// <summary>A crow gets ready this far to the side of its target.</summary>
        private const float SwoopDistance = 3f;
        /// <summary>It gives up a swoop at somebody who has got this far away.</summary>
        private const float SwoopReach = 8f;
        /// <summary>An eagle strikes from this close to straight above.</summary>
        private const float DiveWidth = 0.5f;
        /// <summary>Fliers stay at least this far above the feet of their target.</summary>
        private const float Headroom = 2.6f;

        private float FlyingHeight(Creature creature, PlayerState prey) =>
            Math.Max(creature.Definition.altitude, prey == null ? 0f : prey.Y - HalfPlayer + Headroom);

        private float CarriedWith(PlayerState prey) => prey != null && prey.Deck > 0 ? Train.Velocity : 0f;

        /// <summary>Under a roof nothing comes from above.</summary>
        public bool IsSheltered(PlayerState player) => player.Deck == 1 && RoofAt(player.X) != null;

        /// <summary>
        /// Crows wait to one side, shout, and swoop at where somebody is right then, up again on the other side.
        /// Eagles hang over a spot long enough to leave it, drop like a stone, and sit there winded.
        /// </summary>
        private void Raid(Creature creature)
        {
            var kind = creature.Definition;
            bool dives = kind.attack == AttackStyle.Dive;
            switch (creature.Mood)
            {
                case CreatureMood.Flee:
                    return;
                case CreatureMood.Crouch:
                    if (creature.Age < kind.crouchSeconds) return;
                    if (dives) Dive(creature);
                    else Swoop(creature);
                    return;
                case CreatureMood.Leap:
                    if (Peck(creature)) return;
                    if (creature.VelocityY < 0f && creature.Y > creature.GoalY) return;
                    if (dives)
                    {
                        Touchdown(creature);
                        return;
                    }
                    if (creature.VelocityY < 0f)
                    {
                        Become(creature, CreatureMood.Leap, creature.VelocityX, -creature.VelocityY * 0.8f, creature.Facing);
                        return;
                    }
                    if (creature.Y < kind.altitude) return;
                    creature.Patience = kind.restSeconds + wildRandom.Range(0f, 1.2f);
                    break;
                case CreatureMood.Rest:
                    if (creature.Age > 0.15f) Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
                    if (creature.Age < creature.RestFor) return;
                    creature.Patience = 0f;
                    break;
            }

            bool roused = creature.IsAngry || creature.Mood == CreatureMood.Chase || creature.Mood == CreatureMood.Leap || creature.Mood == CreatureMood.Rest;
            var prey = creature.X < FrontierX ? NearestInTheOpen(creature, roused ? kind.giveUpRange : kind.noticeRange) : null;
            if (prey == null)
            {
                Patrol(creature, roused);
                return;
            }
            if (!roused) creature.Patience = wildRandom.Range(0.2f, 1.2f); // A flock does not strike as one.
            creature.Deck = 0;
            float height = FlyingHeight(creature, prey);
            float side = dives ? 0f : creature.X < prey.X ? -SwoopDistance : SwoopDistance;
            float goal = prey.X + side, across = goal - creature.X, up = height - creature.Y;
            bool isThere = Math.Abs(up) < 0.5f && Math.Abs(across) < (dives ? DiveWidth : 1f);
            if (isThere && creature.Mood == CreatureMood.Chase && creature.Age >= creature.Patience)
            {
                creature.GoalDeck = prey.Deck;
                Become(creature, CreatureMood.Crouch, CarriedWith(prey), 0f, prey.X < creature.X ? -1 : 1);
                return;
            }
            if (creature.Mood == CreatureMood.Chase && creature.Turn > 0f) return;
            Steer(creature, CreatureMood.Chase, across, up, kind.runSpeed, CarriedWith(prey), prey.X < creature.X ? -1 : 1);
        }

        /// <summary>Nobody to bother: back to pecking at the ground, or round and round up there.</summary>
        private void Patrol(Creature creature, bool wasHunting)
        {
            creature.IsAngry = creature.IsBraced = false;
            if (wasHunting)
            {
                creature.Home = creature.X;
                creature.Deck = 0;
                creature.Turn = 0f;
            }
            else if (creature.Y <= 0.01f && creature.Definition.attack == AttackStyle.Swoop)
            {
                Wander(creature);
                return;
            }
            if (creature.Turn > 0f) return;
            float range = creature.Definition.roamRange;
            if (creature.Goal <= creature.Home) creature.Goal = creature.Home + range;
            else creature.Goal = creature.Home - range;
            float across = creature.Goal - creature.X;
            Steer(creature, CreatureMood.Stroll, across, creature.Definition.altitude - creature.Y, creature.Definition.walkSpeed, 0f, across < 0f ? -1 : 1);
            creature.Turn = Math.Abs(across) / Math.Max(0.1f, creature.Definition.walkSpeed);
        }

        /// <summary>Sets a course that gets it there, or half a second closer.</summary>
        private void Steer(Creature creature, CreatureMood mood, float across, float up, float speed, float carried, int facing)
        {
            float distance = (float)Math.Sqrt(across * across + up * up), pace = Math.Min(speed, distance / TurnSeconds);
            creature.Turn = TurnSeconds;
            if (distance < 0.05f) Become(creature, mood, carried, 0f, facing);
            else Become(creature, mood, across / distance * pace + carried, up / distance * pace, facing);
        }

        private void Swoop(Creature creature)
        {
            var prey = NearestInTheOpen(creature, SwoopReach);
            if (prey == null)
            {
                creature.Patience = creature.Definition.restSeconds;
                Become(creature, CreatureMood.Chase, 0f, 0f, creature.Facing);
                return;
            }
            creature.HasBitten = false;
            creature.GoalY = prey.Y - creature.Definition.size.y * 0.5f;
            float across = prey.X - creature.X, down = Math.Min(-0.5f, creature.GoalY - creature.Y);
            float seconds = (float)Math.Sqrt(across * across + down * down) / creature.Definition.leapSpeed;
            Become(creature, CreatureMood.Leap, across / seconds + CarriedWith(prey), down / seconds, across < 0f ? -1 : 1);
        }

        private void Dive(Creature creature)
        {
            bool aboard = creature.GoalDeck > 0 && creature.X > Train.RearX && creature.X < Train.EngineRearX + EngineFloor;
            creature.GoalDeck = !aboard ? 0 : RoofAt(creature.X) != null ? 2 : 1;
            creature.GoalY = creature.GoalDeck == 0 ? 0f : DeckHeight(creature.GoalDeck, creature.X);
            creature.HasBitten = false;
            Become(creature, CreatureMood.Leap, aboard ? Train.Velocity : 0f, -creature.Definition.leapSpeed, creature.Facing);
        }

        private void Touchdown(Creature creature)
        {
            creature.Y = creature.GoalY;
            creature.Deck = creature.GoalDeck;
            creature.IsBraced = false;
            creature.RestFor = creature.Definition.restSeconds;
            Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
        }

        /// <summary>True if it got hold of something and is off with it.</summary>
        private bool Peck(Creature creature)
        {
            if (creature.HasBitten) return false;
            var size = creature.Definition.size;
            float middle = creature.Y + size.y * 0.5f;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced || IsSheltered(player)) continue;
                if (Math.Abs(player.Y - middle) > HalfPlayer + size.y * 0.3f || Math.Abs(player.X - creature.X) > size.x * 0.5f + 0.2f) continue;
                creature.HasBitten = true;
                // The bag first: a bite that is one too many empties it.
                if (creature.Definition.steals) Snatch(creature, player);
                Wound(creature, player);
                return creature.Loot != null;
            }
            return false;
        }

        /// <summary>One gold if there is any, else one of whatever was picked up last.</summary>
        private void Snatch(Creature creature, PlayerState player)
        {
            var bag = player.Inventory;
            ResourceDefinition loot = null;
            for (int i = 0; i < bag.SlotCount; i++)
                if (!bag[i].IsEmpty && (loot == null || loot != Currency)) loot = bag[i].Resource;
            if (loot == null) return;
            bag.Remove(loot, 1);
            creature.Loot = loot;
            creature.LootIndex = IndexOf(loot) + 1;
            Flee(creature, creature.Facing);
        }

        private void Wound(Creature creature, PlayerState player)
        {
            var kind = creature.Definition;
            if (player.TakeDamage((int)Math.Ceiling(kind.biteDamage * (Mode == null ? 1f : Mode.playerDamage)), Balance)) player.Tire(kind.venom);
        }

        /// <summary>The closest crew member who can be reached from above.</summary>
        private PlayerState NearestInTheOpen(Creature creature, float range)
        {
            PlayerState nearest = null;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced || IsSheltered(player)) continue;
                if (player.Deck == 0 && (player.IsAboard || Math.Abs(player.Y - HalfPlayer) > OtherFloor)) continue;
                float distance = Math.Abs(player.X - creature.X);
                if (distance > range) continue;
                range = distance;
                nearest = player;
            }
            return nearest;
        }

        /// <summary>A snake stays where it is. It rattles at whoever comes too close, strikes once, and needs a while to coil up again.</summary>
        private void Lurk(Creature creature)
        {
            var kind = creature.Definition;
            switch (creature.Mood)
            {
                case CreatureMood.Crouch:
                    if (creature.Age < kind.crouchSeconds) return;
                    creature.HasBitten = false;
                    Become(creature, CreatureMood.Leap, creature.Facing * kind.leapSpeed, 0f, creature.Facing);
                    return;
                case CreatureMood.Leap:
                    Bite(creature);
                    if (creature.Age < kind.leapSeconds) return;
                    creature.IsBraced = false;
                    creature.RestFor = kind.restSeconds;
                    Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
                    return;
                case CreatureMood.Rest:
                    if (creature.Age > 0.15f) Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
                    if (creature.Age < creature.RestFor) return;
                    break;
            }
            var prey = creature.X < FrontierX ? NearestPrey(creature, kind.noticeRange) : null;
            if (prey != null && prey.Deck > 0) prey = null;
            if (prey == null)
            {
                creature.IsAngry = creature.IsBraced = false;
                if (creature.Mood == CreatureMood.Rest) Become(creature, CreatureMood.Calm, 0f, 0f, creature.Facing);
                else Wander(creature);
                return;
            }
            int towards = prey.X < creature.X ? -1 : 1;
            bool isClose = Math.Abs(prey.X - creature.X) <= kind.leapRange;
            Become(creature, isClose ? CreatureMood.Crouch : CreatureMood.Calm, 0f, 0f, towards);
        }
    }
}
