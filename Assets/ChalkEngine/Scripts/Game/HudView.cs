using System;
using ChalkEngine.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ChalkEngine.Game
{
    /// <summary>Reads the session and shows it. Holds no rules.</summary>
    public sealed class HudView : MonoBehaviour
    {
        [Serializable]
        public struct ResourceCounter
        {
            public ResourceDefinition[] resources;
            public Text label;
            public Image icon;
        }

        [Serializable]
        public struct SlotWidget
        {
            public Image frame;
            public Image icon;
            public Text amount;
        }

        private const float ToastSeconds = 2.2f, ToastSecondsPerLetter = 0.055f;
        private static readonly Color Faded = new Color(1f, 1f, 1f, 0.18f);
        private static readonly Color Missing = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color Danger = new Color(1f, 0.42f, 0.32f);
        private static readonly Color Selected = new Color(1f, 0.85f, 0.35f);

        [SerializeField] private RunController run;
        [SerializeField] private ObjectiveGuide objectives;

        [Header("Train")]
        [SerializeField] private Image[] trainBars;
        [SerializeField] private Image fuelFill;
        [SerializeField] private Text speedLabel;
        [SerializeField] private ResourceCounter[] counters;
        [SerializeField] private Text distanceLabel;

        [Header("Eraser")]
        [SerializeField] private Image eraserFill;
        [SerializeField] private Text eraserLabel;

        [Header("Player")]
        [SerializeField] private GameObject playerPanel;
        [SerializeField] private Image portrait;
        [SerializeField] private Image[] hearts;
        [SerializeField] private Image[] energy;
        [SerializeField] private SlotWidget[] slots;
        [SerializeField] private Text itemHint;

        [Header("Floating prompt")]
        [SerializeField] private Camera view;
        [SerializeField] private RectTransform prompt;
        [SerializeField] private Text promptTitle;
        [SerializeField] private Text promptKeys;
        [SerializeField] private Text promptDetails;
        [SerializeField] private GameObject holdBar;
        [SerializeField] private Image holdFill;

        [Header("Messages")]
        [SerializeField] private Text objective;
        [SerializeField] private Text toast;
        [SerializeField] private Text banner;
        [Tooltip("What the crew has promised to do.")]
        [SerializeField] private Text jobs;

        private float toastUntil;

        private void Awake()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].frame.GetComponent<SlotButton>().Pressed += () =>
                {
                    if (run.LocalPlayer != null) run.LocalPlayer.SelectSlot(slot);
                };
            }
        }

        private void OnEnable() => run.Message += ShowToast;
        private void OnDisable() => run.Message -= ShowToast;

        private void ShowToast(string message)
        {
            toast.text = message;
            toastUntil = Time.time + Mathf.Max(ToastSeconds, message.Length * ToastSecondsPerLetter);
        }

        private void LateUpdate()
        {
            var session = run.Session;
            var player = run.LocalPlayer;
            toast.enabled = Time.time < toastUntil;
            UpdateTrain(session, player);
            UpdateEraser(session);
            playerPanel.SetActive(player != null);
            Set(objective, player != null && !session.IsOver ? objectives.Current(session, player.State) : "");
            Set(jobs, player != null && !session.IsOver ? Jobs(session, player.State) : "");
            if (player != null) UpdatePlayer(player);
            UpdateBanner(session, player);
        }

        private static string Jobs(RunSession session, PlayerState player)
        {
            string text = "";
            foreach (var quest in session.Quests)
            {
                if (quest.Status != QuestStatus.Active) continue;
                var plan = quest.Plan;
                int have = plan.Kind == QuestKind.Bring ? Mathf.Min(plan.Amount, session.Available(player, plan.Resource)) : quest.Progress;
                bool ready = plan.Kind == QuestKind.Relic || plan.Kind != QuestKind.Escort && have >= plan.Amount;
                string count = plan.Kind == QuestKind.Bring || plan.Kind == QuestKind.Hunt ? $"  {have}/{plan.Amount}" : "";
                text += (ready ? $"<color=#A8E8B0>{plan.Text}{count}</color>" : plan.Text + count) + "\n";
            }
            return text;
        }

        private void UpdateTrain(RunSession session, PlayerAgent player)
        {
            var train = session.Train;
            for (int i = 0; i < trainBars.Length; i++) trainBars[i].color = i < train.Health ? Color.white : Faded;
            SetFill(fuelFill, train.FuelFraction);
            Set(speedLabel, train.Fuel <= 0f ? "NO FUEL"
                : train.IsBlocked ? "BLOCKED" : TrainStation.SpeedName(train.Notch).ToUpperInvariant());
            Set(distanceLabel, $"{Mathf.FloorToInt(train.FrontX)} m");
            foreach (var counter in counters)
            {
                int total = 0;
                foreach (var resource in counter.resources)
                    total += session.Stored(resource)
                        + (player != null ? player.State.Inventory.Count(resource) : 0);
                Set(counter.label, total.ToString());
                counter.icon.color = counter.label.color = total > 0 ? Color.white : Missing;
            }
        }

        private void UpdateEraser(RunSession session)
        {
            float gap = Mathf.Max(0f, session.EraserGap);
            bool warning = session.Eraser.IsActive && gap < session.Balance.eraserWarningGap;
            SetFill(eraserFill, 1f - gap / session.Balance.eraserCatchUpGap);
            bool blink = warning && Mathf.Repeat(Time.time, 0.5f) < 0.2f;
            eraserFill.color = blink ? Color.white : Danger;
            eraserLabel.color = warning ? Danger : Color.white;
            Set(eraserLabel, session.Eraser.IsActive ? $"ERASER  {Mathf.CeilToInt(gap)} m behind" : "ERASER  asleep");
        }

        private void UpdatePlayer(PlayerAgent player)
        {
            var state = player.State;
            portrait.sprite = state.Class.portrait;
            for (int i = 0; i < hearts.Length; i++) hearts[i].color = i < state.Health ? Danger : Faded;
            for (int i = 0; i < energy.Length; i++) energy[i].color = i < state.Energy ? Selected : Faded;

            for (int i = 0; i < slots.Length; i++)
            {
                var item = state.Inventory[i];
                slots[i].frame.color = i == player.SelectedSlot ? Selected : Color.white;
                slots[i].icon.enabled = !item.IsEmpty;
                if (!item.IsEmpty)
                {
                    slots[i].icon.sprite = item.Resource.icon;
                    slots[i].icon.color = item.Resource.tint;
                }
                Set(slots[i].amount, item.IsEmpty ? "" : item.Amount.ToString());
            }

            Set(itemHint, ItemHint(player));
            UpdatePrompt(player);
        }

        private void UpdatePrompt(PlayerAgent player)
        {
            var target = player.Target;
            string keys = target != null ? target.Prompt(player.State) : "";
            bool visible = keys.Length > 0 && !player.State.IsErased;
            if (prompt.gameObject.activeSelf != visible) prompt.gameObject.SetActive(visible);
            if (!visible) return;

            var area = ((RectTransform)prompt.parent).rect;
            Vector2 point = view.WorldToViewportPoint(target.PromptPosition);
            prompt.anchoredPosition = new Vector2(point.x * area.width, point.y * area.height);
            var allowed = target.CanInteract(player.State);
            bool refused = !allowed.Success && !string.IsNullOrEmpty(allowed.Message);
            Set(promptTitle, target.Title);
            Set(promptKeys, keys);
            Set(promptDetails, refused ? allowed.Message : target.Details(player.State));
            promptDetails.color = refused ? Danger : Selected;
            holdBar.SetActive(player.HoldProgress > 0f);
            SetFill(holdFill, player.HoldProgress);
        }

        private string ItemHint(PlayerAgent player)
        {
            var item = player.State.Inventory[player.SelectedSlot];
            if (item.IsEmpty) return "";
            if (!item.Resource.IsFood) return "[G] drop";
            return run.Session.CanEat(player.State, player.SelectedSlot).Success
                ? "[F] eat   [G] drop" : "<color=#FFFFFF60>[F] eat</color>   [G] drop";
        }

        private void UpdateBanner(RunSession session, PlayerAgent player)
        {
            string text = "";
            if (player != null && !session.IsOver)
            {
                var trackBreak = session.NextBreak();
                var station = session.NextStation();
                if (player.State.IsErased)
                    text = $"ERASED - redrawn in {Mathf.CeilToInt(player.State.RespawnRemaining)}";
                else if (trackBreak != null && trackBreak.X < session.FrontierX)
                    text = session.Train.IsBlocked
                        ? "TRACK BROKEN - repair it to move on"
                        : $"BROKEN TRACK in {Mathf.CeilToInt(trackBreak.X - session.Train.FrontX)} m - stop before it!";
                else if (station != null && station.StartX < session.FrontierX)
                    text = $"<color=#FFD96B>{station.Shop.displayName.ToUpperInvariant()} in {Mathf.CeilToInt(station.StartX - session.Train.FrontX)} m - stop before it to trade</color>";
            }
            Set(banner, text);
        }

        private static void Set(Text label, string value)
        {
            if (label.text != value) label.text = value;
        }

        private static void SetFill(Image fill, float amount) =>
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
    }
}
