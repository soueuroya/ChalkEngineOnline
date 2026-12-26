using System;
using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Creates runs, steps the simulation and connects it to the scene. All crew actions pass through here.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class RunController : MonoBehaviour
    {
        [Header("Rules")]
        [SerializeField] private GameBalance balance;
        [SerializeField] private JourneyDefinition journey;
        [SerializeField] private CharacterClassDefinition[] classes;
        [Tooltip("What can be chosen before a run.")]
        [SerializeField] private GameModeDefinition[] modes = Array.Empty<GameModeDefinition>();
        [Tooltip("The one that is chosen when the game starts.")]
        [SerializeField, Min(0)] private int mode;
        [Tooltip("0 picks a new world every run.")]
        [SerializeField] private int fixedSeed;

        [Header("Scene")]
        [SerializeField] private TrainView train;
        [SerializeField] private WorldView world;
        [SerializeField] private CameraRig cameraRig;
        [SerializeField] private PlayerAgent playerPrefab;
        [SerializeField] private GameAudio sounds;

        private const float NearSight = 12f, FarSight = 25f;

        private readonly List<ICrewMember> crew = new List<ICrewMember>();
        private readonly List<PlayerAgent> agents = new List<PlayerAgent>();
        private readonly Dictionary<PlayerAgent, HandBrain> brains = new Dictionary<PlayerAgent, HandBrain>();
        private ICoop coop;
        private bool passengerLeft;
        private DevicePlayerInput deviceInput;
        private IPlayerInput pendingInput;

        public RunSession Session { get; private set; }
        public PlayerAgent LocalPlayer { get; private set; }
        public TrainView Train => train;
        public WorldView World => world;
        public GameAudio Audio => sounds;
        public CameraRig View => cameraRig;
        /// <summary>Everybody this machine plays: the local player and hired hands.</summary>
        public IReadOnlyList<PlayerAgent> Agents => agents;
        public bool IsMenuOpen { get; private set; }
        public CharacterClassDefinition[] Classes => classes;
        public GameModeDefinition[] Modes => modes;
        /// <summary>The position of this run's mode. A guest plays the host's.</summary>
        public int Mode { get; private set; }
        /// <summary>Only before anybody has come aboard, and only the host.</summary>
        public bool CanChooseMode => !IsGuest && crew.Count == 0;
        /// <summary>Everybody who can be seen, the local player included.</summary>
        public IReadOnlyList<ICrewMember> Crew => crew;
        /// <summary>Null while playing alone.</summary>
        public ICoop Coop
        {
            get => coop;
            set
            {
                coop = value;
                Session.TravelsAlone = coop == null;
                if (coop != null) DismissHands();
            }
        }
        public bool IsGuest => Coop != null && Coop.IsGuest;

        /// <summary>Short feedback for the local player.</summary>
        public event Action<string> Message;
        /// <summary>A fresh run is on the board, and nobody of this machine is in it yet.</summary>
        public event Action RunStarted;
        public event Action<PlayerAgent> LocalPlayerEntered;
        /// <summary>The host turned down the class that was picked.</summary>
        public event Action PlaceRefused;

        private void Awake()
        {
            sounds.Bind(this);
            Begin(NewRun());
        }

        private void OnDestroy() => deviceInput?.Dispose();

        /// <summary>The local player picks a class and enters the run, or asks the host to be let in.</summary>
        public void StartRun(CharacterClassDefinition characterClass, IPlayerInput input = null)
        {
            if (LocalPlayer != null) return;
            pendingInput = input ?? (deviceInput ??= new DevicePlayerInput(cameraRig.GetComponent<Camera>()));
            if (Session.IsInCrew(characterClass)) RefusePlace($"This crew already has a {characterClass.displayName}. Pick somebody else");
            else if (IsGuest) Coop.RequestPlace(Array.IndexOf(classes, characterClass));
            else Enter(Session.AddPlayer(characterClass));
        }

        public void RefusePlace(string reason)
        {
            PlaceRefused?.Invoke();
            Report(ActionResult.Fail(reason));
        }

        /// <summary>Puts the local player on the train.</summary>
        public void Enter(PlayerState state)
        {
            LocalPlayer = Instantiate(playerPrefab, transform);
            LocalPlayer.Setup(this, state, pendingInput ?? (deviceInput ??= new DevicePlayerInput(cameraRig.GetComponent<Camera>())));
            agents.Add(LocalPlayer);
            AddCrew(LocalPlayer);
            LocalPlayerEntered?.Invoke(LocalPlayer);
        }

        public PlayerAgent AgentOf(PlayerState state) => agents.Find(agent => agent.State == state);

        /// <summary>The inventory slot that somebody of this machine has in hand.</summary>
        public int SlotOf(PlayerState state) => AgentOf(state) is { } agent ? agent.SelectedSlot : 0;

        // ---------------------------------------------------------------- hired hands

        private void OnHandHired(PlayerState state, StationPlan station)
        {
            var hand = Instantiate(playerPrefab, transform);
            var brain = new HandBrain(this, hand);
            state.IsOnTheirOwn = true;
            hand.Setup(this, state, brain);
            hand.PlaceAt(new Vector2(station.StartX + StationStand.HandX, 0.8f));
            brains[hand] = brain;
            agents.Add(hand);
            AddCrew(hand);
            sounds.Play(Sound.Join, hand.Position);
        }

        /// <summary>Takes over the next crew member. The one left behind looks after themself.</summary>
        public void SwitchPlayer()
        {
            if (agents.Count < 2 || LocalPlayer == null || Session.IsOver) return;
            var from = LocalPlayer;
            var to = agents[(agents.IndexOf(from) + 1) % agents.Count];
            var controls = from.Input;
            from.Input = brains[from] = new HandBrain(this, from);
            brains.Remove(to);
            to.Input = controls;
            from.State.IsOnTheirOwn = true;
            to.State.IsOnTheirOwn = false;
            LocalPlayer = to;
            sounds.Play(Sound.Click);
            Notify("You are the " + to.State.Class.displayName + " now");
        }

        /// <summary>Friends take their places. What they carried stays on the train.</summary>
        private void DismissHands()
        {
            if (brains.Count == 0) return;
            foreach (var hand in new List<PlayerAgent>(brains.Keys))
            {
                Session.RemovePlayer(hand.State, hand.Position.x, hand.Position.y);
                agents.Remove(hand);
                RemoveCrew(hand);
                hand.gameObject.SetActive(false);
                Destroy(hand.gameObject);
            }
            brains.Clear();
            Notify("Your hired hands make room for your friends");
        }

        /// <summary>Alone, the world waits while a menu is open. A crew does not.</summary>
        public void OpenMenu(bool open)
        {
            if (IsMenuOpen == open) return;
            IsMenuOpen = open;
            bool wait = open && Coop == null;
            if (wait || Time.timeScale == 0f) Time.timeScale = wait ? 0f : 1f;
            AudioListener.pause = wait;
        }

        private void Update()
        {
            foreach (var brain in brains.Values) brain.Think();
            if (LocalPlayer != null && !IsMenuOpen && LocalPlayer.Input.SwitchPressed) SwitchPlayer();
        }

        public void AddCrew(ICrewMember member) => crew.Add(member);
        public void RemoveCrew(ICrewMember member) => crew.Remove(member);

        /// <summary>A new world. In co-op only the host draws one, and the guests follow.</summary>
        public void Restart()
        {
            if (!IsGuest) Begin(NewRun());
        }

        /// <summary>The world depends on the mode, so this draws a new one. It stays chosen for the runs after this one.</summary>
        public void ChooseMode(int index)
        {
            if (!CanChooseMode || index == Mode || index < 0 || index >= modes.Length) return;
            mode = index;
            Restart();
        }

        private RunSession NewRun()
        {
            Mode = mode;
            return new RunSession(balance, journey, NewSeed(), ModeAt(mode));
        }

        private GameModeDefinition ModeAt(int index) => index >= 0 && index < modes.Length ? modes[index] : null;

        public void FollowHost(int seed, int hostMode, RunSnapshot start)
        {
            Mode = hostMode;
            Begin(RunSession.Follow(balance, journey, seed, start, ModeAt(hostMode)));
        }

        /// <summary>
        /// Does what a crew member of this machine asks for. A guest sees the effect at once if it should work,
        /// while the host has the last word and the only say over what it yields.
        /// </summary>
        public ActionResult Request(PlayerState player, RunCommand command)
        {
            Vector2 position = AgentOf(player) is { } agent ? agent.Position : Vector2.zero;
            if (!Session.IsReplica) return Perform(player, command, position);
            var allowed = Session.Check(player, command);
            if (!allowed.Success) return allowed;
            if (Coop == null) return ActionResult.Fail(null);
            Coop.Send(command);
            if (command.Kind != CommandKind.Erase) Show(command, position);
            return ActionResult.Ok();
        }

        /// <summary>Carries out a command with authority. Used for the local player and, by a host, for its guests.</summary>
        public ActionResult Perform(PlayerState player, RunCommand command, Vector2 position)
        {
            var result = Session.Execute(player, command);
            if (!result.Success) return result;
            bool ownErasure = command.Kind == CommandKind.Erase && AgentOf(player) != null;
            if (!ownErasure) Show(command, position);
            Coop?.Broadcast(player, command, position);
            return result;
        }

        /// <summary>What an action looks and sounds like, no matter whose it was.</summary>
        public void Show(RunCommand command, Vector2 position)
        {
            switch (command.Kind)
            {
                case CommandKind.Gather: world.Strike(command.Target, position); break;
                case CommandKind.FeedFurnace: sounds.Play(Sound.FeedFire, StationAt(TrainStation.Kind.Furnace)); break;
                case CommandKind.Store: sounds.Play(Sound.LogStore, position); break;
                case CommandKind.Take: sounds.Play(Sound.Pickup, position); break;
                case CommandKind.Shift: sounds.Play(Sound.Lever, StationAt(TrainStation.Kind.Lever)); break;
                case CommandKind.RepairTrain:
                case CommandKind.RepairTrack: sounds.Play(Sound.Repaired, position); break;
                case CommandKind.PickUp: sounds.Play(Sound.Pickup, position); break;
                case CommandKind.Eat: sounds.Play(Sound.Eat, position); break;
                case CommandKind.Shoot:
                    sounds.Play(Sound.BowShoot, position);
                    world.ShootArrow(new Vector2(command.X, command.Y), new Vector2(command.VelocityX, command.VelocityY));
                    break;
                case CommandKind.Swing: sounds.Play(Sound.Swing, position); break;
                case CommandKind.Cook:
                    sounds.Play(Sound.Sizzle, StationAt(TrainStation.Kind.Furnace));
                    world.Dust(StationAt(TrainStation.Kind.Furnace) + new Vector2(0.9f, 0.3f), 5);
                    break;
                case CommandKind.Buy:
                case CommandKind.Sell:
                case CommandKind.BuySpeed:
                case CommandKind.BuyCart: sounds.Play(Sound.Coin, position); break;
                case CommandKind.Craft: ShowCraft(command, position); break;
                case CommandKind.OpenDoor: world.StrikeDoor(command.Target); break;
                case CommandKind.OpenChest:
                    sounds.Play(Sound.Chest, position);
                    world.Dust(position, 8);
                    break;
                case CommandKind.UsePlace:
                    sounds.Play(command.Target % RunSession.Address(1, 0) == 1 ? Sound.RockCrumble : Sound.Repaired, position);
                    world.Dust(position, 10);
                    break;
                case CommandKind.UpgradeWeapon:
                    sounds.Play(Sound.Anvil, position);
                    world.Dust(position, 8);
                    break;
                case CommandKind.Hire: sounds.Play(Sound.Coin, position); break;
                case CommandKind.Erase:
                    world.Dust(position, 14);
                    sounds.Play(Sound.Erased, position);
                    break;
            }
        }

        private void ShowCraft(RunCommand command, Vector2 position)
        {
            int kind = command.Target / RunSession.Address(1, 0);
            if (kind < 0 || kind >= Session.CartKinds.Count) return;
            var cart = Session.CartKinds[kind];
            var view = train.Find(cart);
            if (view != null) position = view.Station.transform.position;
            sounds.Play(cart.action switch
            {
                ActionKind.Cook => Sound.Sizzle,
                ActionKind.Chop => Sound.Saw,
                _ => Sound.Anvil
            }, position);
            world.Dust(position + new Vector2(0.2f, 0.1f), 6);
        }

        /// <summary>Tells the local player how it went. A refusal without a reason stays silent.</summary>
        public void Report(ActionResult result)
        {
            if (string.IsNullOrEmpty(result.Message)) return;
            Notify(result.Message);
            if (!result.Success) sounds.Play(Sound.Denied);
        }

        public void Notify(string message)
        {
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message);
        }

        private void Begin(RunSession session)
        {
            foreach (var agent in agents)
            {
                agent.gameObject.SetActive(false);
                Destroy(agent.gameObject);
            }
            agents.Clear();
            brains.Clear();
            passengerLeft = false;
            LocalPlayer = null;
            crew.Clear();
            Session = session;
            session.TravelsAlone = Coop == null;
            world.Bind(this);
            train.Bind(this);
            session.Train.Crashed += _ =>
            {
                cameraRig.Shake();
                sounds.Play(Sound.Crash);
                Notify("CRASH! That cost a bar" + (passengerLeft ? ", and your passenger jumped off" : ". Stop before broken track and fix it"));
                passengerLeft = false;
            };
            session.HandHired += OnHandHired;
            session.QuestChanged += OnQuestChanged;
            cameraRig.Snap(train.SpawnPosition.x);
            RunStarted?.Invoke();
        }

        /// <summary>Everybody hears about the crew's jobs, no matter who took them.</summary>
        private void OnQuestChanged(QuestState quest)
        {
            if (LocalPlayer == null) return;
            var plan = quest.Plan;
            if (quest.Status == QuestStatus.Done)
            {
                Notify("Job done: " + plan.Text);
                sounds.Play(Sound.JobDone);
            }
            else if (quest.Status == QuestStatus.Failed)
            {
                Notify("Job failed: " + plan.Text);
                passengerLeft |= plan.Kind == QuestKind.Escort;
                sounds.Play(Sound.Denied);
            }
            else if (quest.Progress == 0) Notify("New job: " + plan.Text);
            else Notify(quest.Progress >= plan.Amount ? $"{plan.Text}: done! Collect the gold at any station" : $"{plan.Text}: {quest.Progress}/{plan.Amount}");
        }

        private int NewSeed() => fixedSeed != 0 ? fixedSeed : Guid.NewGuid().GetHashCode();

        private Vector2 StationAt(TrainStation.Kind kind) => train.Station(kind).transform.position;

        private void FixedUpdate()
        {
            foreach (var member in crew)
            {
                if (!member.State.IsErased) member.State.MoveTo(member.Position.x, member.Position.y, member.IsAboard);
                if (ReferenceEquals(member, LocalPlayer)) member.State.Look(cameraRig.Left, cameraRig.Right);
                else if (!(member is PlayerAgent))
                {
                    // Somebody else's screen can only be guessed. It is widest at the lever.
                    float reach = member.IsAboard ? FarSight : NearSight;
                    member.State.Look(member.Position.x - reach, member.Position.x + reach);
                }
            }
            Session.Tick(Time.fixedDeltaTime);
            train.Follow();
        }
    }
}
