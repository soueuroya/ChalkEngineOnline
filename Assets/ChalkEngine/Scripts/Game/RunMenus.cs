using ChalkEngine.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChalkEngine.Game
{
    /// <summary>Class selection before the run and the summary after it.</summary>
    public sealed class RunMenus : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private GameObject selectPanel;
        [SerializeField] private Button[] classButtons;
        [SerializeField] private Image[] classFigures;
        [SerializeField] private Button[] modeButtons;
        [SerializeField] private Text modeText;
        [SerializeField] private Color chosenMode = Color.yellow;
        [SerializeField] private GameObject endPanel;
        [SerializeField] private Text endTitle;
        [SerializeField] private Text endReason;
        [SerializeField] private Text endAdvice;
        [SerializeField] private Text endDetails;
        [SerializeField] private Button restartButton;

        private void Start()
        {
            for (int i = 0; i < classButtons.Length; i++)
            {
                int index = i;
                classButtons[i].onClick.AddListener(() => Choose(index));
            }
            for (int i = 0; i < modeButtons.Length; i++)
            {
                int index = i;
                modeButtons[i].onClick.AddListener(() => ChooseMode(index));
            }
            restartButton.onClick.AddListener(run.Restart);
            run.RunStarted += ShowSelect;
            run.PlaceRefused += () => selectPanel.SetActive(!run.Session.IsOver);
            ShowSelect();
        }

        private void ShowSelect()
        {
            run.Session.Ended += ShowEnd;
            selectPanel.SetActive(true);
            endPanel.SetActive(false);
            // Somebody may join a crew whose run is already over.
            if (run.Session.IsOver) ShowEnd(run.Session.EndReason);
        }

        private void Update()
        {
            if (run.LocalPlayer != null && selectPanel.activeSelf) selectPanel.SetActive(false);
            if (endPanel.activeSelf) ShowWhatNext();
            if (selectPanel.activeSelf)
            {
                AnimateFigures();
                if (HasModes) ShowModes();
            }
            var keyboard = Keyboard.current;
            if (keyboard == null || IsTyping) return;
            if (selectPanel.activeSelf)
            {
                for (int i = 0; i < classButtons.Length; i++)
                    if (classButtons[i].interactable && keyboard[Key.Digit1 + i].wasPressedThisFrame) Choose(i);
                if (HasModes && selectPanel.activeSelf && keyboard.mKey.wasPressedThisFrame) ChooseMode((run.Mode + 1) % modeButtons.Length);
            }
            else if (endPanel.activeSelf && keyboard.rKey.wasPressedThisFrame) run.Restart();
        }

        /// <summary>Digits belong to a text field while somebody is typing in it.</summary>
        private static bool IsTyping
        {
            get
            {
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                return selected != null && selected.TryGetComponent(out InputField field) && field.isFocused;
            }
        }

        private void AnimateFigures()
        {
            for (int i = 0; i < classFigures.Length; i++)
            {
                var idle = run.Classes[i].animations.Find(CharacterMotion.Idle);
                float time = Time.unscaledTime * idle.framesPerSecond + i * 3f;
                classFigures[i].sprite = idle.frames[(int)time % idle.frames.Length];
                // One of each: whoever a friend plays already cannot be picked.
                bool taken = run.Session.IsInCrew(run.Classes[i]);
                classButtons[i].interactable = !taken;
                classFigures[i].color = taken ? new Color(1f, 1f, 1f, 0.25f) : Color.white;
            }
        }

        /// <summary>Not in a scene from before there were any. The editor offers to rebuild that.</summary>
        private bool HasModes => modeButtons.Length > 0 && run.Modes.Length > 0;

        private void ShowModes()
        {
            modeText.text = run.Modes[run.Mode].description + (run.IsGuest ? "   (the host chooses)" : "");
            for (int i = 0; i < modeButtons.Length; i++)
            {
                modeButtons[i].interactable = i == run.Mode || run.CanChooseMode;
                modeButtons[i].targetGraphic.color = i == run.Mode ? chosenMode : Color.white;
            }
        }

        private void ChooseMode(int index)
        {
            // A button that was clicked would take the next key press.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (!run.CanChooseMode || index == run.Mode) return;
            run.Audio.Play(Sound.Click);
            run.ChooseMode(index);
        }

        private void Choose(int index)
        {
            selectPanel.SetActive(false);
            run.Audio.Play(Sound.Click);
            run.StartRun(run.Classes[index]);
        }

        private void ShowEnd(RunEndReason reason)
        {
            selectPanel.SetActive(false);
            endPanel.SetActive(true);
            endTitle.text = reason == RunEndReason.TrainErased ? "THE TRAIN WAS ERASED" : "THE TRAIN WAS DESTROYED";
            (endReason.text, endAdvice.text) = Explain(run.Session);
        }

        /// <summary>Only the host can start over. That may change while this is on screen, if the host leaves.</summary>
        private void ShowWhatNext()
        {
            restartButton.gameObject.SetActive(!run.IsGuest);
            int jobs = run.Session.QuestsDone;
            endDetails.text = $"You travelled {Mathf.FloorToInt(run.Session.Train.FrontX)} m   -   "
                + (HasModes ? $"{run.Modes[run.Mode].displayName} mode   -   " : "")
                + (jobs > 0 ? $"{jobs} job{(jobs > 1 ? "s" : "")} done   -   " : "")
                + (run.IsGuest ? "the host can draw a new run" : "press [R] to draw a new run");
        }

        /// <summary>Why the run ended, and what to do about it next time.</summary>
        private static (string reason, string advice) Explain(RunSession session)
        {
            string track = RunSession.Describe(session.Balance.trackRepairCost);
            string bar = RunSession.Describe(session.Balance.trainRepairCost);
            switch (session.EndCause)
            {
                case RunEndCause.DroveIntoBrokenTrack:
                    return ("You drove into broken track with only one cowcatcher bar left.",
                        $"Pull the lever back to stop before the red gap, then fix it with {track}. "
                        + $"Every crash costs a bar; new bars cost {bar}.");
                case RunEndCause.BridgeGaveWay:
                    return ("A weak bridge gave way below the train, with only one cowcatcher bar left.",
                        "Cross weak bridges slowly, or brace them with planks first. "
                        + $"New bars cost {bar}.");
                case RunEndCause.StuckAtBrokenTrack:
                    return ("The eraser caught up while the train was held by broken track.",
                        $"Keep {track} on the train, so that you can fix a gap as soon as you reach it.");
                case RunEndCause.OutOfFuel:
                    return ("The train ran out of fuel and the eraser caught up.",
                        "Keep spare logs on the pile.\nBurn one before the needle reaches E.");
                case RunEndCause.StoodStill:
                    return ("The train stood still for too long and the eraser caught up.",
                        "The eraser never rests. Keep stops short and watch its bar at the top right.");
                default:
                    return ("The eraser was faster than the train.",
                        "Pull the lever to fast when the eraser gets close. It speeds up the farther you travel.");
            }
        }
    }
}
