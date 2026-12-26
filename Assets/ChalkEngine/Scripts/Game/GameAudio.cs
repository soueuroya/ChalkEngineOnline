using ChalkEngine.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace ChalkEngine.Game
{
    /// <summary>
    /// Plays one-shots placed in the 2D view and keeps the train, fire, eraser and wind loops in step with the run.
    /// Every sound goes through its channel of the mixer, where the player's volume settings apply.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        private const int Voices = 14;
        private const float WhistleEvery = 20f;
        private const float EraserHeardFrom = 20f;

        [SerializeField] private SoundBank bank;
        [SerializeField] private Camera view;
        [SerializeField] private AudioMixer mixer;
        [Tooltip("In the order of the channels.")]
        [SerializeField] private AudioMixerGroup[] groups;

        private RunController run;
        private AudioSource[] voices;
        private int next;
        private AudioSource train, fire, eraser, wind;

        /// <summary>The music of one land in two layers that run in step.</summary>
        private sealed class Tune
        {
            public AudioSource Calm, Combat;
            public BiomeDefinition Land;
            public float Level;
        }

        private const float FightRange = 13f;
        private const float FightLasts = 3.5f;
        private const float CrossfadeSeconds = 4f;
        /// <summary>The one that plays, and the one that is on its way out.</summary>
        private Tune tune = new Tune(), oldTune = new Tune();
        private float fight, foughtAt = float.NegativeInfinity;

        /// <summary>How much of the combat layer is heard.</summary>
        public float Fight => fight;
        public BiomeDefinition MusicOf => tune.Land;
        private TrackBreak warnedAbout;
        private StationPlan announced;
        private bool wasMoving;
        private float whistleReady;

        public void Bind(RunController controller)
        {
            run = controller;
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = Source(true);
            train = Loop(Sound.TrainLoop);
            fire = Loop(Sound.FireLoop);
            eraser = Loop(Sound.EraserLoop);
            wind = Loop(Sound.WindLoop);
            foreach (var layers in new[] { tune, oldTune })
            {
                layers.Calm = Source(true);
                layers.Combat = Source(true);
                foreach (var source in new[] { layers.Calm, layers.Combat })
                {
                    source.outputAudioMixerGroup = GroupOf(Sound.Music);
                    source.loop = true;
                    source.volume = 0f;
                }
            }
            run.RunStarted += OnRunStarted;
        }

        // A mixer ignores what it is told before the first frame.
        private void Start() => ApplyVolumes();

        /// <summary>Hands the player's settings to the mixer.</summary>
        public void ApplyVolumes()
        {
            foreach (AudioChannel channel in System.Enum.GetValues(typeof(AudioChannel)))
                mixer.SetFloat(channel + "Volume", Decibels(GameSettings.Volume(channel)));
        }

        public static float Decibels(float volume) => volume < 0.001f ? -80f : 20f * Mathf.Log10(volume);

        private AudioMixerGroup GroupOf(Sound sound) => groups[(int)SoundBank.ChannelOf(sound)];

        private void OnRunStarted()
        {
            warnedAbout = null;
            announced = null;
            wasMoving = false;
            run.Session.Ended += reason =>
            {
                if (reason == RunEndReason.TrainErased) Play(Sound.Erased);
                Play(Sound.GameOver, 0.5f);
            };
        }

        /// <summary>Straight to the speakers: interface sounds and things that concern everybody.</summary>
        public void Play(Sound sound, float delay = 0f) => Play(sound, view.transform.position, delay);

        /// <summary>Panned and faded by where it happens relative to the view.</summary>
        public void Play(Sound sound, Vector2 position, float delay = 0f, float volume = 1f)
        {
            var entry = bank.Find(sound);
            if (entry == null || entry.clips.Length == 0) return;
            float loudness = entry.volume * volume * bank.masterVolume * Nearness(position.x);
            if (loudness < 0.005f) return;
            var voice = voices[next];
            next = (next + 1) % Voices;
            voice.clip = entry.clips[Random.Range(0, entry.clips.Length)];
            voice.volume = loudness;
            voice.outputAudioMixerGroup = GroupOf(sound);
            voice.pitch = 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation);
            voice.panStereo = Pan(position.x);
            voice.PlayDelayed(delay);
        }

        private void Update()
        {
            if (run == null) return;
            var session = run.Session;
            var state = session.Train;
            bool playing = !session.IsOver;
            float centre = (state.RearX + state.FrontX) * 0.5f;
            float pace = state.Speed / state.SpeedAt(state.MaxNotch);

            Blend(train, Sound.TrainLoop, playing ? Mathf.Sqrt(pace) * Nearness(centre) : 0f, centre);
            train.pitch = Mathf.Lerp(0.75f, 1.2f, pace);
            Blend(fire, Sound.FireLoop, playing && state.Fuel > 0f ? Nearness(centre) : 0f, centre);
            // Heard before it is seen: it grows from silence as the eraser closes in on the player.
            float listener = run.LocalPlayer != null ? run.LocalPlayer.transform.position.x : centre;
            float threat = 1f - Mathf.Clamp01((listener - session.Eraser.X) / EraserHeardFrom);
            Blend(eraser, Sound.EraserLoop, playing && session.Eraser.IsActive ? threat : 0f, session.Eraser.X);
            Blend(wind, Sound.WindLoop, 1f, view.transform.position.x);
            PlayMusic(playing ? 1f - 0.7f * (session.Eraser.IsActive ? threat : 0f) : 0.35f);

            bool moving = state.Speed > 0f;
            if (moving && !wasMoving && Time.time >= whistleReady)
            {
                Play(Sound.Whistle, new Vector2(centre, 0f));
                whistleReady = Time.time + WhistleEvery;
            }
            wasMoving = moving;

            var trackBreak = session.NextBreak();
            if (playing && trackBreak != null && trackBreak != warnedAbout && trackBreak.X < session.FrontierX)
            {
                warnedAbout = trackBreak;
                Play(Sound.Warning);
            }

            var station = session.NextStation();
            if (playing && station != null && station != announced && station.StartX < session.FrontierX)
            {
                announced = station;
                Play(Sound.Bell);
            }
        }

        /// <summary>Steps back when the eraser gets close, so that it can be heard.</summary>
        private void PlayMusic(float amount)
        {
            var entry = bank.Find(Sound.Music);
            if (entry == null) return;
            var land = run.Session.BiomeAt(view.transform.position.x);
            if (land != tune.Land && (tune.Land == null || oldTune.Level <= 0f)) ChangeTune(land);
            // Once the old one is out, there is room for the next.
            tune.Level = Mathf.MoveTowards(tune.Level, 1f, Time.unscaledDeltaTime / CrossfadeSeconds);
            oldTune.Level = Mathf.MoveTowards(oldTune.Level, 0f, Time.unscaledDeltaTime / CrossfadeSeconds);

            if (!run.Session.IsOver && IsFighting()) foughtAt = Time.time;
            bool fights = !run.Session.IsOver && Time.time - foughtAt < FightLasts;
            fight = Mathf.MoveTowards(fight, fights ? 1f : 0f, Time.unscaledDeltaTime / (fights ? 0.7f : 3f));
            backing = Mathf.MoveTowards(backing, amount, Time.unscaledDeltaTime);
            float loudness = backing * entry.volume * bank.masterVolume;
            foreach (var layers in new[] { tune, oldTune })
            {
                layers.Calm.volume = loudness * layers.Level;
                layers.Combat.volume = loudness * layers.Level * fight;
                if (layers.Level <= 0f && layers.Calm.isPlaying)
                {
                    layers.Calm.Stop();
                    layers.Combat.Stop();
                }
            }
        }

        private float backing;

        private void ChangeTune(BiomeDefinition land)
        {
            (tune, oldTune) = (oldTune, tune);
            tune.Land = land;
            tune.Level = 0f;
            var usual = bank.Find(Sound.Music);
            tune.Calm.clip = land.music != null ? land.music : usual.clips.Length > 0 ? usual.clips[0] : null;
            tune.Combat.clip = land.music != null ? land.combatMusic : null;
            // On the same tick of the audio clock, so that the drums of the second layer fall on the beat of the first.
            double start = AudioSettings.dspTime + 0.25;
            foreach (var source in new[] { tune.Calm, tune.Combat })
            {
                source.Stop();
                if (source.clip != null) source.PlayScheduled(start);
            }
        }

        /// <summary>Something nearby is after the crew.</summary>
        private bool IsFighting()
        {
            if (run.LocalPlayer == null) return false;
            float x = run.LocalPlayer.transform.position.x;
            foreach (var creature in run.Session.Creatures)
                if (creature.Definition.IsHostile && creature.X < run.Session.FrontierX && Mathf.Abs(creature.X - x) < FightRange
                    && (creature.Mood == CreatureMood.Chase || creature.Mood == CreatureMood.Crouch || creature.Mood == CreatureMood.Leap)) return true;
            return false;
        }

        private void Blend(AudioSource source, Sound sound, float amount, float x)
        {
            var entry = bank.Find(sound);
            float wanted = entry == null ? 0f : amount * entry.volume * bank.masterVolume;
            source.volume = Mathf.MoveTowards(source.volume, wanted, Time.deltaTime * 0.8f);
            source.panStereo = Pan(x);
        }

        private float HalfWidth => view.orthographicSize * view.aspect;
        private float Pan(float x) => Mathf.Clamp((x - view.transform.position.x) / HalfWidth, -1f, 1f) * 0.5f;

        /// <summary>Full volume on screen, gone one more screen away.</summary>
        private float Nearness(float x) =>
            1f - Mathf.Clamp01((Mathf.Abs(x - view.transform.position.x) / HalfWidth - 0.8f) / 1.4f);

        private AudioSource Source(bool always = false)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = always;
            return source;
        }

        private AudioSource Loop(Sound sound, bool always = false)
        {
            var source = Source(always);
            var entry = bank.Find(sound);
            if (entry == null || entry.clips.Length == 0) return source;
            source.outputAudioMixerGroup = GroupOf(sound);
            source.clip = entry.clips[0];
            source.loop = true;
            source.volume = 0f;
            source.time = Random.Range(0f, source.clip.length * 0.5f);
            source.Play();
            return source;
        }
    }
}
