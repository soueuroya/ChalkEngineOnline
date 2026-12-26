using System;
using System.Collections.Generic;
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

        [Serializable]
        public struct MarkerWidget
        {
            public RectTransform root;
            public RectTransform pointer;
            public Text distance;
        }

        /// <summary>From where the train stops to the middle of the gap.</summary>
        private const float BreakMiddle = 0.6f;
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

        [Header("What lies in the cart somebody stands on")]
        [SerializeField] private RectTransform shelf;
        [SerializeField] private SlotWidget[] shelfSlots;
        [SerializeField] private Text shelfTitle;
        [Tooltip("Above the prompt of the cart.")]
        [SerializeField] private float shelfOffset = 128f;

        [Header("Broken track ahead")]
        [SerializeField] private MarkerWidget[] markers;
        [Tooltip("From the right edge of the screen to the middle of a marker, and from one marker to the next.")]
        [SerializeField] private float markerInset = 100f, markerStep = 170f;
        [Tooltip("Height above the rails, once the break itself is on screen.")]
        [SerializeField] private float markerHeight = 3f;

        [Header("Messages")]
        [SerializeField] private Text objective;
        [SerializeField] private Text toast;
        [SerializeField] private Text banner;
        [Tooltip("What the crew has promised to do.")]
        [SerializeField] private Text jobs;

        private float toastUntil;
        private readonly List<ResourceDefinition> onShelf = new List<ResourceDefinition>();
        private int shelfStock;
        private RunSession known;
        private TrackBreak firstBreak;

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
            for (int i = 0; i < shelfSlots.Length; i++)
            {
                int place = i;
                shelfSlots[i].frame.GetComponent<SlotButton>().Pressed += () =>
                {
                    if (run.LocalPlayer != null && place < onShelf.Count) run.LocalPlayer.TakeOut(onShelf[place], shelfStock);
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
            UpdateMarkers(session, player);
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
                : train.IsBlocked ? "BLOCKED" : TrainStation.SpeedName(train.Notch).ToUpperInvariant()
                + (train.SpeedUpgrades > 0 && train.Notch > 0 ? $"  +{Mathf.RoundToInt(train.ExtraSpeed * 100f)}%" : ""));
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
            var pressure = eraserFill.transform.parent.parent.gameObject;
            if (pressure.activeSelf != session.Eraser.Exists) pressure.SetActive(session.Eraser.Exists);
            if (!session.Eraser.Exists)
            {
                Set(eraserLabel, "NO ERASER");
                eraserLabel.color = Color.white;
                return;
            }
            float gap = Mathf.Max(0f, session.EraserGap);
            bool warning = session.Eraser.IsActive && gap < session.Balance.eraserWarningGap;
            SetFill(eraserFill, 1f - gap / session.Balance.eraserCatchUpGap);
            bool blink = warning && Mathf.Repeat(Time.time, 0.5f) < 0.2f;
            eraserFill.color = blink ? Color.white : Danger;
            eraserLabel.color = warning ? Danger : Color.white;
            Set(eraserLabel, session.Eraser.IsHeld ? "ERASER  held up" : session.Eraser.IsActive ? $"ERASER  {Mathf.CeilToInt(gap)} m behind" : "ERASER  asleep");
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
            UpdateShelf(player);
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

        /// <summary>Everything in the cart below the player's feet. A click takes one of it.</summary>
        private void UpdateShelf(PlayerAgent player)
        {
            var session = run.Session;
            var cart = player.IsOnTrain && !player.State.IsErased ? run.Train.CartAt(player.Position.x) : null;
            onShelf.Clear();
            if (cart != null)
            {
                shelfStock = session.StockIndex(cart.Cart);
                foreach (var resource in session.Resources)
                    if (session.StockAt(shelfStock).Count(resource) > 0 && onShelf.Count < shelfSlots.Length) onShelf.Add(resource);
            }
            bool visible = onShelf.Count > 0;
            if (shelf.gameObject.activeSelf != visible) shelf.gameObject.SetActive(visible);
            if (!visible) return;

            var area = ((RectTransform)shelf.parent).rect;
            var middle = cart.transform.position + new Vector3(cart.Cart.length * 0.5f, 0f, 0f);
            middle.y = cart.Station.PromptPosition.y;
            Vector2 point = view.WorldToViewportPoint(middle);
            shelf.anchoredPosition = new Vector2(point.x * area.width, point.y * area.height + shelfOffset);
            Set(shelfTitle, $"{cart.Cart.displayName.ToLowerInvariant()} - click to take");
            var next = cart.Station.NextOut(player.State);
            for (int i = 0; i < shelfSlots.Length; i++)
            {
                var slot = shelfSlots[i];
                bool used = i < onShelf.Count;
                if (slot.frame.gameObject.activeSelf != used) slot.frame.gameObject.SetActive(used);
                if (!used) continue;
                var place = slot.frame.rectTransform;
                place.anchoredPosition = new Vector2((i - (onShelf.Count - 1) * 0.5f) * (place.rect.width + 6f), 0f);
                slot.frame.color = onShelf[i] == next ? Selected : Color.white;
                slot.icon.sprite = onShelf[i].icon;
                slot.icon.color = onShelf[i].tint;
                Set(slot.amount, session.StockAt(shelfStock).Count(onShelf[i]).ToString());
            }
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
                var bridge = session.NextWeakBridge();
                if (bridge != null && bridge.Start >= session.FrontierX) bridge = null;
                if (player.State.IsErased)
                    text = $"ERASED - redrawn in {Mathf.CeilToInt(player.State.RespawnRemaining)}";
                else if (IsFirst(session, trackBreak) && trackBreak.X < session.FrontierX)
                    text = session.Train.IsBlocked
                        ? "TRACK BROKEN - repair it to move on"
                        : $"BROKEN TRACK in {Mathf.CeilToInt(trackBreak.X - session.Train.FrontX)} m - stop before it!";
                else if (bridge != null)
                    text = bridge.Start > session.Train.FrontX
                        ? $"WEAK BRIDGE in {Mathf.CeilToInt(bridge.Start - session.Train.FrontX)} m - go slow, or brace it with {RunSession.Describe(bridge.Definition.price)}"
                        : "WEAK BRIDGE - stay slow until the last cart is across";
                else if (station != null && station.StartX < session.FrontierX)
                    text = $"<color=#FFD96B>{station.Name.ToUpperInvariant()} in {Mathf.CeilToInt(station.StartX - session.Train.FrontX)} m{(station.Lacks.Length > 0 ? " - " + station.Lacks : "")}</color>";
            }
            Set(banner, text);
        }

        /// <summary>Broken track is only explained once a run. After that, the markers will do.</summary>
        private bool IsFirst(RunSession session, TrackBreak trackBreak)
        {
            if (known != session) firstBreak = null;
            known = session;
            firstBreak ??= trackBreak;
            return trackBreak != null && trackBreak == firstBreak;
        }

        /// <summary>One for every break ahead: at the right edge as long as it is further than that, and above it from then on.</summary>
        private void UpdateMarkers(RunSession session, PlayerAgent player)
        {
            int used = 0, waiting = 0;
            if (player != null && !session.IsOver)
                foreach (var trackBreak in session.Breaks)
                {
                    if (trackBreak.IsRepaired || trackBreak.X >= session.FrontierX || used == markers.Length) continue;
                    // The prompt says it all to whoever is about to fix it.
                    if (player.Target is BrokenTrack target && target.State == trackBreak) continue;
                    Show(markers[used++], trackBreak.X + BreakMiddle, Mathf.Max(0f, trackBreak.X - session.Train.FrontX), ref waiting);
                }
            for (int i = 0; i < markers.Length; i++)
                if (markers[i].root.gameObject.activeSelf != i < used) markers[i].root.gameObject.SetActive(i < used);
        }

        private void Show(MarkerWidget marker, float x, float distance, ref int waiting)
        {
            var area = ((RectTransform)marker.root.parent).rect;
            Vector2 point = view.WorldToViewportPoint(new Vector3(x, markerHeight, 0f));
            point = new Vector2(point.x * area.width, point.y * area.height);
            float edge = area.width - markerInset;
            bool isOutside = point.x > edge;
            if (isOutside) point = new Vector2(edge, area.height * 0.5f + waiting++ * markerStep);
            marker.root.anchoredPosition = point;
            marker.pointer.anchoredPosition = isOutside ? new Vector2(74f, 0f) : new Vector2(0f, -74f);
            marker.pointer.localRotation = Quaternion.Euler(0f, 0f, isOutside ? 0f : -90f);
            // Below the circle, or above it when the pointer is there.
            marker.distance.rectTransform.anchoredPosition = new Vector2(0f, isOutside ? -76f : 76f);
            Set(marker.distance, $"{Mathf.CeilToInt(distance)} m");
        }

        private static void Set(Text label, string value)
        {
            if (label.text != value) label.text = value;
        }

        private static void SetFill(Image fill, float amount) =>
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
    }
}
