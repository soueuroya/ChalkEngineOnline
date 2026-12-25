using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChalkEngine.Game
{
    /// <summary>Settings, and a rest when playing alone. With a crew the run goes on behind it.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private const float Step = 0.1f;

        [SerializeField] private RunController run;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text title;
        [SerializeField] private Button resume, restart, quit;
        [SerializeField] private Button soundDown, soundUp, musicDown, musicUp, shake, repair;
        [SerializeField] private Image soundFill, musicFill;
        [SerializeField] private Text shakeLabel, repairLabel;

        public bool IsOpen => panel.activeSelf;

        private void Start()
        {
            resume.onClick.AddListener(() => Open(false));
            restart.onClick.AddListener(() =>
            {
                Open(false);
                run.Restart();
            });
            quit.onClick.AddListener(Application.Quit);
            soundDown.onClick.AddListener(() => Change(() => GameSettings.SoundVolume = Mathf.Clamp01(GameSettings.SoundVolume - Step)));
            soundUp.onClick.AddListener(() => Change(() => GameSettings.SoundVolume = Mathf.Clamp01(GameSettings.SoundVolume + Step)));
            musicDown.onClick.AddListener(() => Change(() => GameSettings.MusicVolume = Mathf.Clamp01(GameSettings.MusicVolume - Step)));
            musicUp.onClick.AddListener(() => Change(() => GameSettings.MusicVolume = Mathf.Clamp01(GameSettings.MusicVolume + Step)));
            shake.onClick.AddListener(() => Change(() => GameSettings.Shake = !GameSettings.Shake));
            repair.onClick.AddListener(() => Change(() => GameSettings.TapToRepair = !GameSettings.TapToRepair));
        }

        private void OnDestroy()
        {
            if (run != null && run.IsMenuOpen) Open(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame || pad != null && pad.startButton.wasPressedThisFrame) Open(!IsOpen);
        }

        public void Open(bool open)
        {
            if (open) Show();
            panel.SetActive(open);
            run.OpenMenu(open);
        }

        private void Change(Action change)
        {
            change();
            Show();
            run.Audio.Play(Sound.Click);
        }

        private void Show()
        {
            title.text = run.Coop == null ? "PAUSED" : "SETTINGS";
            restart.gameObject.SetActive(!run.IsGuest);
            soundFill.rectTransform.anchorMax = new Vector2(GameSettings.SoundVolume, 1f);
            musicFill.rectTransform.anchorMax = new Vector2(GameSettings.MusicVolume, 1f);
            shakeLabel.text = "Camera shake: " + (GameSettings.Shake ? "on" : "off");
            repairLabel.text = "Repairs: " + (GameSettings.TapToRepair ? "one tap" : "hold the key");
        }
    }
}
