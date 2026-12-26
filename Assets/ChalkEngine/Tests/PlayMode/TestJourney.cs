using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChalkEngine.Core;
using ChalkEngine.Game;
using Object = UnityEngine.Object;

namespace ChalkEngine.Tests
{
    /// <summary>Shorter or simpler roads for tests. The shipped assets stay as they are.</summary>
    public static class TestJourney
    {
        private static readonly Dictionary<CreatureDefinition, float> chances = new Dictionary<CreatureDefinition, float>();

        /// <summary>Starts the run over on a changed copy of its journey.</summary>
        public static void Use(RunController run, Action<JourneyDefinition> edit)
        {
            var field = typeof(RunController).GetField("journey", BindingFlags.NonPublic | BindingFlags.Instance);
            var journey = Object.Instantiate((JourneyDefinition)field.GetValue(run));
            edit(journey);
            field.SetValue(run, journey);
            run.Restart();
        }

        /// <summary>Starts in this land, with this as its only secret.</summary>
        public static void Hide(JourneyDefinition journey, string land, string secret)
        {
            journey.biomes = journey.biomes.OrderByDescending(b => b.name == land).ToArray();
            var biome = journey.biomes[0] = Object.Instantiate(journey.biomes[0]);
            biome.secrets = biome.secrets.Where(s => s.name == secret).ToArray();
            journey.places = new PlaceDefinition[0];
        }

        /// <summary>Stations with everything they can have, and nothing on the way there.</summary>
        public static void Complete(JourneyDefinition journey)
        {
            journey.firstStretch = 2;
            journey.completeStation = 1f;
            journey.places = new PlaceDefinition[0];
        }

        /// <summary>Only this kind of place, and no broken track.</summary>
        public static void Only(JourneyDefinition journey, PlaceKind kind)
        {
            journey.places = journey.places.Where(p => p.kind == kind).ToArray();
            journey.biomes = new[] { Object.Instantiate(journey.biomes[0]), journey.biomes[1] };
            journey.biomes[0].brokenTrackChance = 0f;
        }

        /// <summary>Room for a train of any length. To be called while a journey is set up.</summary>
        public static void KeepEraserAway(RunController run)
        {
            var field = typeof(RunController).GetField("balance", BindingFlags.NonPublic | BindingFlags.Instance);
            var balance = Object.Instantiate((GameBalance)field.GetValue(run));
            balance.eraserStartGap = 80f;
            field.SetValue(run, balance);
        }

        /// <summary>No wolf strikes first until this is called with null.</summary>
        public static void CalmWolves(RunController run)
        {
            foreach (var pair in chances) pair.Key.firstStrikeChance = pair.Value;
            chances.Clear();
            if (run == null) return;
            foreach (var wolf in run.Session.CreatureKinds.Where(c => c.IsHostile))
            {
                chances[wolf] = wolf.firstStrikeChance;
                wolf.firstStrikeChance = 0f;
            }
        }
    }
}
