using System;
using UnityEngine;
using UnityEngine.UI;

namespace ChalkEngine.Game
{
    /// <summary>Who travels along when there are hired hands: portraits, health, and whose turn is next.</summary>
    public sealed class CrewStrip : MonoBehaviour
    {
        [Serializable]
        public struct Card
        {
            public Image frame;
            public Image portrait;
            public Text label;
        }

        [SerializeField] private RunController run;
        [SerializeField] private GameObject strip;
        [SerializeField] private Card[] cards;

        private static readonly Color Active = new Color(1f, 0.85f, 0.35f);

        private void LateUpdate()
        {
            var agents = run.Agents;
            bool visible = agents.Count > 1 && !run.Session.IsOver;
            if (strip.activeSelf != visible) strip.SetActive(visible);
            if (!visible) return;
            for (int i = 0; i < cards.Length; i++)
            {
                bool used = i < agents.Count;
                if (cards[i].frame.gameObject.activeSelf != used) cards[i].frame.gameObject.SetActive(used);
                if (!used) continue;
                var state = agents[i].State;
                cards[i].frame.color = agents[i] == run.LocalPlayer ? Active : Color.white;
                cards[i].portrait.sprite = state.Class.portrait;
                string text = $"{state.Health}/{state.MaxHealth}";
                if (cards[i].label.text != text) cards[i].label.text = text;
                cards[i].label.color = state.Health <= 2 ? CharacterView.Pain : Color.white;
            }
        }
    }
}
