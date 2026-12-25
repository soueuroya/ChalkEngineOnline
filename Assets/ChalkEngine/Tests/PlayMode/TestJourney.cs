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
