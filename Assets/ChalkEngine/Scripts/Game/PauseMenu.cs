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

        [Serializable]
        private struct VolumeRow
        {
            public AudioChannel channel;
            public Button down, up;
            public Image fill;
            public Text percent;
        }

        [SerializeField] private RunController run;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text title;
        [SerializeField] private Button resume, restart, quit;
        [SerializeField] private VolumeRow[] volumes;
        [SerializeField] private Button shake, repair;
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
            foreach (var row in volumes)
            {
                var channel = row.channel;
                row.down.onClick.AddListener(() => Turn(channel, -Step));
                row.up.onClick.AddListener(() => Turn(channel, Step));
            }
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
            else PlayerPrefs.Save();
            panel.SetActive(open);
            run.OpenMenu(open);
        }

        private void Turn(AudioChannel channel, float step) => Change(() =>
        {
            GameSettings.SetVolume(channel, GameSettings.Volume(channel) + step);
            run.Audio.ApplyVolumes();
        });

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
            foreach (var row in volumes)
            {
                float volume = GameSettings.Volume(row.channel);
                row.fill.rectTransform.anchorMax = new Vector2(volume, 1f);
                row.percent.text = Mathf.RoundToInt(volume * 100f) + "%";
            }
            shakeLabel.text = "Camera shake: " + (GameSettings.Shake ? "on" : "off");
            repairLabel.text = "Repairs: " + (GameSettings.TapToRepair ? "one tap" : "hold the key");
        }
    }
}
