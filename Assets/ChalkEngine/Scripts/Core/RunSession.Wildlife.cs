using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // Animals, arrows and blows. The host decides; a copy only moves things along between messages.
    public sealed partial class RunSession
    {
        /// <summary>Downward pull on an arrow, shared with the arrow that is drawn.</summary>
        public const float ArrowGravity = 5.9f;
        /// <summary>Longer than one that was shot straight up takes to come down.</summary>
        private const float ArrowSeconds = 5f;
        private const float AimSeconds = 1.05f;
        private const float GoneHeight = 9f;
        /// <summary>From the ground to the middle of a crew member.</summary>
        private const float HalfPlayer = 0.75f;
        /// <summary>Feet this much higher or lower are out of reach: on another floor, or in the middle of a jump.</summary>
        private const float BiteHeight = 0.6f;
        private const float StaggerSeconds = 0.7f;
        /// <summary>Something that runs off is gone once it is this far outside the picture.</summary>
        private const float OffScreen = 1f;
        /// <summary>Somebody this much higher or lower is on another floor. More than anybody can jump.</summary>
        private const float OtherFloor = 3f;

        /// <summary>Heights of the floors of the train, as drawn. The upper one of the engine is a little lower than the roof of a cart.</summary>
        public const float LowerDeck = 0.92f, UpperDeck = 3.02f, CartRoof = 3.2f;
        /// <summary>From the rear of the engine to the end of its floors.</summary>
        private const float EngineFloor = 6.2f;
        /// <summary>An enemy that has just jumped aboard gives everybody a moment to see it.</summary>
        private const float LandingSeconds = 0.5f;
        /// <summary>Longer than anybody stays in the air.</summary>
        private const float JumpSeconds = 0.8f;

        private struct Arrow
        {
            public float X, Y, VelocityX, VelocityY, Age, Floor;
            public CharacterClassDefinition Archer;
            public bool IsUpgraded;
        }

        private readonly Dictionary<int, Creature> creatures = new Dictionary<int, Creature>();
        private readonly HashSet<int> goneCreatures = new HashSet<int>();
        private readonly List<Creature> herd = new List<Creature>();
        private readonly List<Arrow> arrows = new List<Arrow>();
        private DeterministicRandom wildRandom;

        /// <summary>Every animal there is on this journey. Snapshots refer to them by position.</summary>
        public IReadOnlyList<CreatureDefinition> CreatureKinds => generator.Creatures;
        public IReadOnlyCollection<Creature> Creatures => creatures.Values;

        public IReadOnlyCollection<int> GoneCreatures => goneCreatures;

        public event Action<Creature> CreatureAppeared;
        /// <summary>It changed its mind, speed or health.</summary>
        public event Action<Creature> CreatureChanged;
        public event Action<Creature> CreatureHurt;
        /// <summary>Caught, erased or flown away. Health is 0 only if it was caught.</summary>
        public event Action<Creature> CreatureGone;

        public Creature FindCreature(int id) => creatures.TryGetValue(id, out var creature) ? creature : null;

        /// <summary>Everything about this creature's birthplace has been erased, so nobody can meet it there again.</summary>
        public bool IsForgotten(int creatureId) =>
            (creatureId / WorldGenerator.CreaturesPerSegment + 1) * generator.SegmentLength < Eraser.X - 2f;

        /// <summary>Drawn already, and not hidden behind the engine.</summary>
        public bool CanBeHit(Creature creature) =>
            creature.X < FrontierX && (creature.Definition.IsHostile || !IsBehindEngine(creature.X));

        public Creature CreatureAt(float x, float y)
        {
            const float Slack = 0.1f;
            foreach (var creature in creatures.Values)
            {
                var size = creature.Definition.size;
                if (Math.Abs(x - creature.X) <= size.x * 0.5f + Slack && y >= creature.Y - Slack && y <= creature.Y + size.y + Slack
                    && CanBeHit(creature)) return creature;
            }
            return null;
        }

        /// <summary>
        /// Upward speed that carries an arrow to the nearest animal in front of the archer, or the usual arc if there is none.
        /// It aims where the animal is, not where it will be. Only what flies is led, or it would never be hit.
        /// </summary>
        public float Aim(float x, float y, float velocityX, float usual)
        {
            float best = AimSeconds, rise = usual;
            foreach (var creature in creatures.Values)
            {
                bool flies = creature.Definition.Flies && creature.Y > 1f;
                float time = (creature.X - x) / (velocityX - (flies || creature.Definition.rolls ? creature.VelocityX : 0f));
                if (time <= 0.02f || time >= best || !CanBeHit(creature)) continue;
                bool below = y < Underground;
                if (below != creature.Y < Underground || below && Math.Abs(creature.Y - y) > OtherFloor) continue;
                best = time;
                float height = creature.Y + creature.Definition.size.y * 0.5f - y + (flies ? creature.VelocityY * time : 0f);
                rise = Math.Max(-18f, Math.Min(creature.Definition.Flies ? 15f : 7f, height / time + 0.5f * ArrowGravity * time));
            }
            return rise;
        }

        public ActionResult CanSwing(PlayerState player, float facing) =>
            IsOver || player.IsErased || player.Class.canShoot || player.IsRecovering || Math.Abs(facing) != 1f ? ActionResult.Fail(null) : ActionResult.Ok();

        /// <summary>A blow with whatever tool is at hand. Free for everybody, so nobody is ever defenceless.</summary>
        private ActionResult TrySwing(PlayerState player, RunCommand command)
        {
            player.Recover(Balance);
            Creature best = null;
            float nearest = float.PositiveInfinity;
            foreach (var creature in creatures.Values)
            {
                float ahead = (creature.X - command.X) * command.VelocityX;
                float half = creature.Definition.size.x * 0.5f;
                if (ahead < -half || ahead > Balance.swingReach + half || !CanBeHit(creature)) continue;
                float above = creature.Y - (command.Y - HalfPlayer);
                // What comes from above can be hit as high as an arm and a tool reach.
                if (above < -creature.Definition.size.y - 0.3f || above > (creature.Definition.Flies ? 2f : creature.Definition.size.y + 0.3f)) continue;
                if (Math.Abs(ahead) >= nearest) continue;
                nearest = Math.Abs(ahead);
                best = creature;
            }
            if (best != null) Hurt(best, Damage(player.Class, best.Definition, player.HasBetterWeapon), command.X);
            return ActionResult.Ok();
        }

        /// <param name="upgraded">With a weapon from the weapons cart it takes one hit less.</param>
        public static int HitsNeeded(CharacterClassDefinition attacker, CreatureDefinition target, bool upgraded = false)
        {
            int hits = target.maxHealth == 1 ? 1
                : target.IsHostile ? (int)Math.Round(attacker.hitsPerEnemy * target.toughness, MidpointRounding.AwayFromZero) : attacker.hitsPerAnimal;
            return Math.Max(1, upgraded ? hits - 1 : hits);
        }

        /// <summary>A share of its health, so that a crew can finish together what one of them started.</summary>
        public static int Damage(CharacterClassDefinition attacker, CreatureDefinition target, bool upgraded = false)
        {
            int hits = HitsNeeded(attacker, target, upgraded);
            return (target.maxHealth + hits - 1) / hits;
        }

        /// <summary>Takes health from a creature. It runs, or turns on whoever is near.</summary>
        public void Hurt(Creature creature, int damage, float fromX)
        {
            if (IsReplica || creature.Health <= 0) return;
            creature.Health = Math.Max(0, creature.Health - damage);
            CreatureHurt?.Invoke(creature);
            if (creature.Health == 0)
            {
                var drop = creature.Definition.drop;
                Remove(creature);
                CountKill(creature.Definition);
                if (creature.Loot != null) Toss(new ResourceAmount(creature.Loot, 1), creature.X, creature.Y, 0f, 1f, false);
                // On the train it would fall between the wheels, so whoever is closest picks it up at once.
                int kept = creature.Deck > 0 && drop.resource != null ? NearestAboard(creature.X)?.Inventory.Add(drop.resource, drop.amount) ?? 0 : 0;
                for (int i = kept; drop.resource != null && i < drop.amount; i++)
                    Toss(new ResourceAmount(drop.resource, 1), creature.X, creature.Y + 0.5f,
                        wildRandom.Range(-0.9f, 0.9f), wildRandom.Range(2.6f, 3.4f), false);
                var lucky = creature.Definition.randomDrops;
                if (lucky.Length > 0)
                    Toss(new ResourceAmount(lucky[wildRandom.Index(lucky.Length)], 1), creature.X, creature.Y + 0.5f, 0f, 3f, false);
                return;
            }
            int away = creature.X < fromX ? -1 : 1;
            if (!creature.Definition.IsHostile)
            {
                Flee(creature, away);
                return;
            }
            creature.IsAngry = true;
            // The first hit throws it back. After that it strikes back, and further hits hurt but do not stop it.
            if (creature.IsBraced || creature.IsHopping) return;
            creature.IsBraced = true;
            // A winded eagle does not get its breath back from being hit.
            bool isDown = creature.Definition.Flies && creature.Mood == CreatureMood.Rest;
            creature.RestFor = isDown ? Math.Max(StaggerSeconds, creature.RestFor - creature.Age) : StaggerSeconds;
            Become(creature, CreatureMood.Rest, away * 2.5f, 0f, -away);
        }

        // ---------------------------------------------------------------- host

        private void Shoot(PlayerState player, RunCommand command) => arrows.Add(new Arrow
        {
            Archer = player.Class, IsUpgraded = player.HasBetterWeapon,
            X = command.X, Y = command.Y, VelocityX = command.VelocityX, VelocityY = command.VelocityY,
            Floor = command.Y < Underground ? command.Y - 2f : 0f
        });

        private void Populate(SegmentPlan plan)
        {
            foreach (var placement in plan.Creatures)
                if (!creatures.ContainsKey(placement.Id) && !goneCreatures.Contains(placement.Id))
                    Welcome(new Creature(placement.Id, placement.Kind, generator.Creatures[placement.Kind], placement.X)
                    {
                        Y = placement.Y, HostY = placement.Y, MinX = placement.MinX, MaxX = placement.MaxX
                    });
        }

        private void Welcome(Creature creature)
        {
            creatures.Add(creature.Id, creature);
            CreatureAppeared?.Invoke(creature);
        }

        private void Remove(Creature creature)
        {
            if (!creatures.Remove(creature.Id)) return;
            goneCreatures.Add(creature.Id);
            CreatureGone?.Invoke(creature);
        }

        private void TickWildlife(float deltaTime)
        {
            MoveArrows(deltaTime);
            herd.Clear();
            herd.AddRange(creatures.Values);
            foreach (var creature in herd)
            {
                creature.Age += deltaTime;
                creature.Turn -= deltaTime;
                creature.X = Math.Max(creature.MinX, Math.Min(creature.MaxX, creature.X + (creature.VelocityX + Carried(creature)) * deltaTime));
                creature.Y += creature.VelocityY * deltaTime;
                if (creature.Deck > 0) StayAboard(creature);
                if (creature.X < Eraser.X || creature.Y > GoneHeight || HasLeft(creature)) Remove(creature);
                else if (creature.Definition.rolls) Roll(creature);
                else if (!creature.Definition.IsHostile) Graze(creature);
                else if (creature.Definition.attack == AttackStyle.Leap) Hunt(creature);
                else if (creature.Definition.attack == AttackStyle.Ambush) Lurk(creature);
                else Raid(creature);
            }
        }

        /// <summary>It was on screen and is not any more. What the crew has yet to reach stays, and so do the guards of a secret.</summary>
        private bool HasLeft(Creature creature)
        {
            if (!float.IsInfinity(creature.MinX)) return false;
            float left = creature.X - creature.Definition.size.x * 0.5f, right = creature.X + creature.Definition.size.x * 0.5f;
            bool passed = false, shown = false;
            foreach (var player in players)
            {
                if (player.IsOnTheirOwn || !player.HasView) continue;
                creature.WasSeen |= right > player.SeesFrom && left < player.SeesTo;
                if (right > player.SeesFrom - OffScreen && left < player.SeesTo + OffScreen) shown = true;
                else passed |= right < player.SeesFrom || creature.VelocityX > 0f;
            }
            return creature.WasSeen && passed && !shown;
        }

        private void MoveArrows(float deltaTime)
        {
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                var arrow = arrows[i];
                arrow.Age += deltaTime;
                arrow.X += arrow.VelocityX * deltaTime;
                arrow.Y += arrow.VelocityY * deltaTime;
                arrow.VelocityY -= ArrowGravity * deltaTime;
                arrows[i] = arrow;
                var hit = CreatureAt(arrow.X, arrow.Y);
                if (hit != null) Hurt(hit, Damage(arrow.Archer, hit.Definition, arrow.IsUpgraded), arrow.X - Math.Sign(arrow.VelocityX) * 2f);
                if (hit != null || arrow.Y < arrow.Floor || arrow.Age > ArrowSeconds) arrows.RemoveAt(i);
            }
        }

        /// <summary>Lies still until somebody comes near. Then the wind takes it past them, always to the left.</summary>
        private void Roll(Creature creature)
        {
            if (creature.Mood != CreatureMood.Calm) return;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced || Math.Abs(player.X - creature.X) > creature.Definition.noticeRange) continue;
                Become(creature, CreatureMood.Stroll, -creature.Definition.runSpeed * wildRandom.Range(0.8f, 1.25f), 0f, -1);
                return;
            }
        }

        private void Graze(Creature creature)
        {
            var kind = creature.Definition;
            bool fleeing = creature.Mood == CreatureMood.Flee;
            if (fleeing && kind.Flies) return;
            var threat = NearestOnFoot(creature, fleeing ? kind.noticeRange + 4f : kind.noticeRange);
            if (threat != null) Flee(creature, creature.X < threat.X ? -1 : 1);
            else if (!fleeing) Wander(creature);
            else if (creature.Age > 1.2f)
            {
                creature.Home = creature.X;
                Become(creature, CreatureMood.Calm, 0f, 0f, creature.Facing);
            }
        }

        private void Flee(Creature creature, int direction) => Become(creature, CreatureMood.Flee,
            direction * creature.Definition.runSpeed, creature.Definition.climbSpeed, direction);

        private void Hunt(Creature creature)
        {
            var kind = creature.Definition;
            switch (creature.Mood)
            {
                case CreatureMood.Crouch:
                    if (creature.Age < (creature.IsQuick ? kind.quickCrouchSeconds : kind.crouchSeconds)) return;
                    creature.HasBitten = false;
                    Become(creature, CreatureMood.Leap, creature.Facing * kind.leapSpeed, 0f, creature.Facing);
                    return;
                case CreatureMood.Leap:
                    Bite(creature);
                    if (creature.Age < kind.leapSeconds) return;
                    if (creature.IsHopping)
                    {
                        Land(creature);
                        return;
                    }
                    creature.IsBraced = false;
                    creature.RestFor = kind.restSeconds;
                    Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
                    return;
                case CreatureMood.Rest:
                    if (creature.Age > 0.15f) Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
                    if (creature.Age < creature.RestFor) return;
                    break;
            }

            bool roused = creature.IsAngry || creature.Mood == CreatureMood.Chase || creature.Mood == CreatureMood.Rest;
            var prey = creature.X < FrontierX ? NearestPrey(creature, roused ? kind.giveUpRange : kind.noticeRange) : null;
            if (prey == null)
            {
                creature.IsAngry = creature.IsBraced = false;
                if (creature.Deck > 0)
                {
                    Hop(creature, creature.Deck - 1, creature.X + creature.Facing * 0.8f);
                    return;
                }
                if (creature.Mood == CreatureMood.Calm || creature.Mood == CreatureMood.Stroll) Wander(creature);
                else Become(creature, CreatureMood.Calm, 0f, 0f, creature.Facing);
                return;
            }
            int towards = prey.X < creature.X ? -1 : 1;
            if (prey.Deck != creature.Deck)
            {
                if (ChangeFloor(creature, prey, towards)) return;
            }
            else if (Math.Abs(prey.X - creature.X) <= kind.leapRange)
            {
                creature.IsQuick = !creature.IsBraced && wildRandom.Value() < kind.firstStrikeChance;
                Become(creature, CreatureMood.Crouch, 0f, 0f, towards);
                return;
            }
            Become(creature, CreatureMood.Chase, towards * kind.runSpeed, 0f, towards);
        }

        // ---------------------------------------------------------------- enemies on the train

        /// <summary>Follows somebody up or down, one floor at a time. False if it has to get closer first.</summary>
        private bool ChangeFloor(Creature creature, PlayerState prey, int towards)
        {
            float away = Math.Abs(prey.X - creature.X), beside = prey.X - towards * Math.Min(away, 0.7f);
            if (prey.Deck < creature.Deck)
            {
                Hop(creature, creature.Deck - 1, creature.X + towards * Math.Min(away, 1.2f));
                return true;
            }
            if (away > creature.Definition.leapRange) return false;
            Hop(creature, creature.Deck + 1, creature.Deck == 0 || RoofAt(beside) != null ? beside : prey.X);
            return true;
        }

        /// <param name="x">Where on the train, or beside it, it wants to land.</param>
        private void Hop(Creature creature, int deck, float x)
        {
            float seconds = creature.Definition.leapSeconds, height = deck == 0 ? 0f : DeckHeight(deck, x);
            // On its way from or to the ground nothing carries it along.
            bool carried = deck > 0 && creature.Deck > 0;
            float speed = (x - creature.X) / seconds + (carried ? 0f : Train.Velocity);
            creature.Deck = Math.Min(creature.Deck, deck);
            creature.GoalDeck = deck;
            creature.IsHopping = creature.HasBitten = true;
            Become(creature, CreatureMood.Leap, speed, (height - creature.Y) / seconds, x < creature.X ? -1 : 1);
        }

        private void Land(Creature creature)
        {
            creature.IsHopping = false;
            creature.Deck = creature.GoalDeck;
            creature.Y = creature.Deck == 0 ? 0f : DeckHeight(creature.Deck, creature.X);
            creature.Home = creature.X;
            creature.RestFor = LandingSeconds;
            Become(creature, CreatureMood.Rest, 0f, 0f, creature.Facing);
        }

        private float Carried(Creature creature) => creature.Deck > 0 ? Train.Velocity : 0f;

        /// <summary>Keeps it from running off the ends of the train. Where the roof stops, it drops to the lower floor.</summary>
        private void StayAboard(Creature creature)
        {
            creature.X = Math.Max(Train.RearX + 0.2f, Math.Min(Train.EngineRearX + EngineFloor, creature.X));
            if (creature.Deck < 2 || creature.IsHopping || RoofAt(creature.X) != null) return;
            creature.Deck = 1;
            creature.Y = LowerDeck;
            CreatureChanged?.Invoke(creature);
        }

        /// <summary>Height of the upper floor or roof here, or null if there is none.</summary>
        private float? RoofAt(float x)
        {
            float rear = Train.EngineRearX;
            if (x >= rear) return x <= rear + EngineFloor ? UpperDeck : (float?)null;
            foreach (var cart in Train.Carts)
            {
                rear -= cart.length;
                if (x >= rear) return cart.hasRoof ? CartRoof : (float?)null;
            }
            return null;
        }

        private float DeckHeight(int deck, float x) => deck == 2 ? RoofAt(x) ?? LowerDeck : LowerDeck;

        /// <summary>Somebody who jumps on the lower floor is not on the roof yet.</summary>
        private static void FindDeck(PlayerState player, float deltaTime)
        {
            int deck = !player.IsAboard || !player.IsPlaced ? 0 : player.Y - HalfPlayer > UpperDeck - 0.6f ? 2 : 1;
            player.DeckFor = deck == player.Deck ? 0f : player.DeckFor + deltaTime;
            if (deck == 0 || player.Deck == 0 && deck == 1 || player.DeckFor > JumpSeconds) player.Deck = deck;
        }

        private PlayerState NearestAboard(float x)
        {
            PlayerState nearest = null;
            foreach (var player in players)
                if (!player.IsErased && player.IsAboard && (nearest == null || Math.Abs(player.X - x) < Math.Abs(nearest.X - x))) nearest = player;
            return nearest;
        }

        /// <summary>The closest crew member an enemy can get at. The guards of a secret never leave it.</summary>
        private PlayerState NearestPrey(Creature creature, float range)
        {
            bool roams = float.IsInfinity(creature.MinX);
            float floor = creature.Deck > 0 ? 0f : creature.Y;
            PlayerState nearest = null;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced) continue;
                if (player.Deck > 0 ? !roams : player.IsAboard || Math.Abs(player.Y - HalfPlayer - floor) > OtherFloor) continue;
                float distance = Math.Abs(player.X - creature.X);
                if (distance > range) continue;
                range = distance;
                nearest = player;
            }
            return nearest;
        }

        private void Bite(Creature creature)
        {
            if (creature.HasBitten) return;
            float half = creature.Definition.size.x * 0.5f;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced || Math.Abs(player.Y - HalfPlayer - creature.Y) > BiteHeight) continue;
                float ahead = (player.X - creature.X) * creature.Facing;
                if (ahead < -0.3f || ahead > half + 0.3f) continue;
                creature.HasBitten = true;
                Wound(creature, player);
                return;
            }
        }

        /// <summary>A few steps, a rest, a few steps back. Never far from home.</summary>
        private void Wander(Creature creature)
        {
            if (creature.Mood == CreatureMood.Stroll)
            {
                if ((creature.Goal - creature.X) * creature.VelocityX > 0f) return;
                creature.Patience = wildRandom.Range(2f, 6f);
                Become(creature, CreatureMood.Calm, 0f, 0f, creature.Facing);
                return;
            }
            if (creature.Age < creature.Patience) return;
            float range = creature.Definition.roamRange;
            creature.Goal = Math.Max(creature.MinX, Math.Min(creature.MaxX, creature.Home + wildRandom.Range(-range, range)));
            int direction = creature.Goal < creature.X ? -1 : 1;
            Become(creature, CreatureMood.Stroll, direction * creature.Definition.walkSpeed, 0f, direction);
        }

        /// <summary>The closest crew member who scares a shy animal: not aboard the train, nor on another floor, nor a hired hand.</summary>
        private PlayerState NearestOnFoot(Creature creature, float range)
        {
            PlayerState nearest = null;
            foreach (var player in players)
            {
                if (player.IsErased || !player.IsPlaced || player.IsAboard || player.IsOnTheirOwn) continue;
                if (Math.Abs(player.Y - HalfPlayer - creature.Y) > OtherFloor) continue;
                float distance = Math.Abs(player.X - creature.X);
                if (distance > range) continue;
                range = distance;
                nearest = player;
            }
            return nearest;
        }

        private void Become(Creature creature, CreatureMood mood, float velocityX, float velocityY, int facing)
        {
            if (creature.Mood == mood && creature.VelocityX == velocityX && creature.VelocityY == velocityY && creature.Facing == facing) return;
            // Being hit again starts the stagger over; coming to a stop during it does not.
            if (creature.Mood != mood || mood == CreatureMood.Rest && velocityX != 0f) creature.Age = 0f;
            creature.Mood = mood;
            creature.VelocityX = velocityX;
            creature.VelocityY = velocityY;
            creature.Facing = facing;
            CreatureChanged?.Invoke(creature);
        }

        // ---------------------------------------------------------------- guest

        public void ApplyCreature(CreatureSnapshot host)
        {
            if (host.Kind >= generator.Creatures.Count) return;
            var creature = FindCreature(host.Id);
            if (host.Health == 0)
            {
                goneCreatures.Add(host.Id);
                if (creature == null) return;
                creature.Health = 0;
                CreatureHurt?.Invoke(creature);
                Remove(creature);
                return;
            }
            bool isNew = creature == null;
            if (isNew)
            {
                if (goneCreatures.Contains(host.Id)) return;
                creature = new Creature(host.Id, host.Kind, generator.Creatures[host.Kind], host.X) { Y = host.Y, HostY = host.Y };
            }
            bool hurt = host.Health < creature.Health;
            if (creature.Mood != host.Mood) creature.Age = 0f;
            creature.Health = host.Health;
            creature.Mood = host.Mood;
            creature.Facing = host.Facing;
            creature.Deck = host.Deck;
            creature.LootIndex = host.Loot;
            creature.Loot = FindResource(host.Loot - 1);
            creature.VelocityX = host.VelocityX;
            creature.VelocityY = host.VelocityY;
            creature.HostX = creature.Goal = host.X;
            creature.HostY = host.Y;
            if (Math.Abs(creature.X - host.X) > SnapDistance) creature.X = host.X;
            if (isNew) Welcome(creature);
            CreatureChanged?.Invoke(creature);
            if (hurt && !isNew) CreatureHurt?.Invoke(creature);
        }

        /// <summary>The host's word that a creature is no longer there, without anybody having caught it.</summary>
        public void ApplyCreatureGone(int id)
        {
            goneCreatures.Add(id);
            if (FindCreature(id) is { } creature) Remove(creature);
        }

        private void GlideWildlife(float deltaTime)
        {
            herd.Clear();
            herd.AddRange(creatures.Values);
            foreach (var creature in herd)
            {
                creature.Age += deltaTime;
                float speed = creature.VelocityX + Carried(creature);
                creature.HostX += speed * deltaTime;
                creature.HostY += creature.VelocityY * deltaTime;
                float pull = 1f - (float)Math.Exp(-10f * deltaTime);
                creature.X += speed * deltaTime;
                creature.Y += creature.VelocityY * deltaTime;
                creature.X += (creature.HostX - creature.X) * pull;
                creature.Y += (creature.HostY - creature.Y) * pull;
            }
        }
    }
}
