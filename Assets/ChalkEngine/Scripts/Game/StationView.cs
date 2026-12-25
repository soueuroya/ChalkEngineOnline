using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A station: a house, a keeper who buys, stands with goods and boards with carts. Origin is its left end.</summary>
    public sealed class StationView : MonoBehaviour
    {
        [SerializeField] private StationStand[] stands;
        [Tooltip("Waits here while nobody has offered them a place.")]
        [SerializeField] private SpriteRenderer passenger;
        [SerializeField] private Sprite[] passengerFrames;

        private RunController run;
        private QuestPlan escort;

        public void Setup(RunController run, StationPlan station)
        {
            this.run = run;
            escort = System.Array.Find(station.Quests, quest => quest.Kind == QuestKind.Escort);
            Update();
            foreach (var stand in stands) stand.Setup(run, station);
            foreach (var art in GetComponentsInChildren<SpriteRenderer>()) Sketch.Hide(art, run);
        }

        private void Update()
        {
            passenger.enabled = escort != null && run.Session.FindQuest(escort.Id) == null;
            passenger.sprite = passengerFrames[(int)(Time.time * 8f) % passengerFrames.Length];
        }
    }
}
