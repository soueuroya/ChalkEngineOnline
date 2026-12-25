using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ChalkEngine.Core;
using ChalkEngine.Game;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ChalkEngine.Online
{
    public enum CoopStatus
    {
        Alone,
        /// <summary>Asking for a join code. The host can play in the meantime.</summary>
        Opening,
        Connecting,
        Hosting,
        Visiting
    }

    /// <summary>
    /// Opens the run to friends or joins theirs. The host's run is the real one; guests follow it.
    /// Nothing of the network exists until somebody hosts or joins, so solo play never touches it.
    /// </summary>
    public sealed class CoopSession : MonoBehaviour, ICoop
    {
        public const ushort DefaultPort = 7777;
        public const int MaxCrew = 4;
        private const int RelayPatienceMs = 20000;
        /// <summary>Unity Relay leaves out everything that is easily misread or spells words.</summary>
        private const string CodeLetters = "6789BCDFGHJKLMNPQRTW";
        private const string Full = "That crew is full";
        private const string OtherVersion = "That crew plays another version of the game";

        [SerializeField] private RunController run;
        [SerializeField] private RunLink runPrefab;
        [SerializeField] private CrewLink crewPrefab;

        private readonly Dictionary<ulong, string> names = new Dictionary<ulong, string>();
        private readonly List<CrewLink> crew = new List<CrewLink>();
        private NetworkManager manager;
        private RunLink link;
        private string refusal;
        private int wantedClass = -1;
        private bool lost;
        private int attempt;

        public CoopStatus Status { get; private set; }
        /// <summary>The last thing that went wrong, or empty.</summary>
        public string Problem { get; private set; } = "";
        /// <summary>What friends type to join over the internet. Empty when the run is only open on this network.</summary>
        public string Code { get; private set; } = "";
        public IRelay Relay { get; set; } = new UnityRelay();
        public RunController Run => run;
        public NetworkManager Network => manager;
        public bool IsGuest => Status == CoopStatus.Connecting || Status == CoopStatus.Visiting;
        /// <summary>A guest's copy of the run is up and crew members can be put into it.</summary>
        internal bool HasRun => link != null;
        /// <summary>The crew member that is being spawned right now.</summary>
        internal PlayerState Arriving { get; private set; }

        private void OnEnable()
        {
            run.RunStarted += OnRunStarted;
            run.LocalPlayerEntered += OnLocalPlayerEntered;
        }

        private void OnDisable()
        {
            run.RunStarted -= OnRunStarted;
            run.LocalPlayerEntered -= OnLocalPlayerEntered;
        }

        private void OnDestroy() => Close();

        /// <summary>
        /// Lets friends from anywhere into the current run, with a code. Without the online service, the run
        /// is opened on this network instead.
        /// </summary>
        public async Task HostOnline(ushort fallbackPort = DefaultPort, string fallbackListenOn = "0.0.0.0")
        {
            if (Status != CoopStatus.Alone) return;
            var transport = Open();
            Status = CoopStatus.Opening;
            int mine = attempt;
            string problem = "";
            try
            {
                string code = await Within(Relay.Open(transport, MaxCrew - 1));
                if (mine != attempt) return;
                if (StartHosting())
                {
                    Code = code;
                    return;
                }
                problem = "The online service cannot be reached";
            }
            catch (Exception exception)
            {
                if (mine != attempt) return;
                problem = Explain(exception);
            }
            Close();
            if (Host(fallbackPort, fallbackListenOn)) Problem = problem;
        }

        /// <summary>Lets friends on this network into the current run. Works at any moment.</summary>
        /// <param name="listenOn">The network to accept friends from. Everything by default.</param>
        public bool Host(ushort port = DefaultPort, string listenOn = "0.0.0.0")
        {
            if (Status != CoopStatus.Alone) return false;
            Open().SetConnectionData(true, "127.0.0.1", port, listenOn);
            if (StartHosting()) return true;
            Close();
            Problem = "Could not open the run. Is another one already open on this computer?";
            return false;
        }

        private bool StartHosting()
        {
            var current = manager;
            manager.ConnectionApprovalCallback = Admit;
            manager.OnClientDisconnectCallback += OnGuestLeft;
            manager.OnServerStopped += _ => lost |= manager == current;
            if (!manager.StartHost()) return false;
            Status = CoopStatus.Hosting;
            run.Coop = this;
            OnRunStarted();
            if (run.LocalPlayer != null) OnLocalPlayerEntered(run.LocalPlayer);
            return true;
        }

        /// <param name="address">A code from the host, or the host's address on this network.</param>
        public bool Join(string address, ushort port = DefaultPort)
        {
            if (Status != CoopStatus.Alone) return false;
            if (IsCode(address, out string code))
            {
                _ = JoinWithCode(code);
                return true;
            }
            if (!TryParse(address, ref port, out string host))
            {
                Problem = "Type the code the host sees on their screen";
                return false;
            }
            Open().SetConnectionData(true, host, port);
            if (StartVisiting()) return true;
            Close();
            Problem = "Could not reach that address";
            return false;
        }

        private async Task JoinWithCode(string code)
        {
            var transport = Open();
            // Already a guest: a class picked while waiting is passed on once the host answers.
            Status = CoopStatus.Connecting;
            run.Coop = this;
            int mine = attempt;
            string problem;
            try
            {
                await Within(Relay.Find(transport, code));
                if (mine != attempt || StartVisiting()) return;
                problem = "Could not reach that crew";
            }
            catch (Exception exception)
            {
                if (mine != attempt) return;
                problem = Explain(exception);
            }
            Close();
            Problem = problem;
            run.Restart();
        }

        private bool StartVisiting()
        {
            var current = manager;
            manager.OnClientDisconnectCallback += _ => refusal = current.DisconnectReason;
            // Only when it was not this side that hung up.
            manager.OnClientStopped += _ => lost |= manager == current;
            if (!manager.StartClient()) return false;
            Status = CoopStatus.Connecting;
            run.Coop = this;
            return true;
        }

        /// <summary>Back to playing alone. A host keeps the run; a guest starts a new one.</summary>
        public void Leave()
        {
            if (Status == CoopStatus.Alone) return;
            bool guest = IsGuest;
            Close();
            Problem = "";
            if (guest) run.Restart();
        }

        public void RequestPlace(int classIndex)
        {
            wantedClass = classIndex;
            AskForPlace();
        }

        public void Send(RunCommand command)
        {
            foreach (var member in crew)
                if (member.IsOwner) member.Send(command);
        }

        public void Broadcast(PlayerState actor, RunCommand command, Vector2 position)
        {
            if (Status == CoopStatus.Hosting && link != null) link.Show(actor.Id, command, position);
        }

        internal void Register(CrewLink member) => crew.Add(member);
        internal void Unregister(CrewLink member) => crew.Remove(member);

        /// <summary>Guest: the host's run has arrived, on joining or because the host drew a new one.</summary>
        internal void Follow(RunLink hostRun)
        {
            link = hostRun;
            Status = CoopStatus.Visiting;
            Problem = "";
            run.FollowHost(hostRun.Seed, hostRun.Mode, hostRun.Snapshot);
            AskForPlace();
        }

        internal void Detach(RunLink hostRun)
        {
            if (link == hostRun) link = null;
        }

        /// <summary>Host: a guest picked a class.</summary>
        internal void Admit(ulong clientId, int classIndex)
        {
            if (classIndex < 0 || classIndex >= run.Classes.Length || run.Session.IsOver) return;
            foreach (var member in crew)
                if (member.OwnerClientId == clientId) return;
            string name = run.Classes[classIndex].displayName;
            if (run.Session.IsInCrew(run.Classes[classIndex]))
            {
                link.Refuse(clientId, $"This crew already has a {name}. Pick somebody else");
                return;
            }
            SpawnCrew(run.Session.AddPlayer(run.Classes[classIndex]), clientId);
            names[clientId] = name;
            Announce($"The {name} came aboard");
        }

        private void AskForPlace()
        {
            if (link == null || wantedClass < 0) return;
            link.RequestPlace(wantedClass);
            wantedClass = -1;
        }

        private void Update()
        {
            if (!lost) return;
            lost = false;
            if (Status == CoopStatus.Hosting) LoseGuests();
            else LoseHost();
        }

        /// <summary>The line of the host went dead. The run is on this machine, so it simply goes on.</summary>
        private void LoseGuests()
        {
            Close();
            Problem = "The connection to your crew was lost";
            run.Notify("The connection to your crew was lost. You play on alone");
        }

        /// <summary>The guest keeps playing: the copy of the run becomes a run of its own.</summary>
        private void LoseHost()
        {
            bool visiting = Status == CoopStatus.Visiting;
            var player = run.LocalPlayer;
            Close();
            Problem = visiting ? "The host left"
                : refusal == Full || refusal == OtherVersion ? refusal : "Nobody answered";
            if (player == null)
            {
                run.Restart();
                return;
            }
            run.Session.TakeOver(player.State);
            if (!run.Session.IsOver) run.Notify("The host left. The train is yours now!");
        }

        private void OnRunStarted()
        {
            if (Status != CoopStatus.Hosting) return;
            foreach (var member in crew.ToArray()) member.NetworkObject.Despawn();
            if (link != null) link.NetworkObject.Despawn();
            link = Spawn(runPrefab, NetworkManager.ServerClientId);
        }

        private void OnLocalPlayerEntered(PlayerAgent agent)
        {
            if (Status == CoopStatus.Hosting) SpawnCrew(agent.State, NetworkManager.ServerClientId);
        }

        private void SpawnCrew(PlayerState state, ulong clientId)
        {
            Arriving = state;
            Spawn(crewPrefab, clientId);
            Arriving = null;
        }

        private T Spawn<T>(T prefab, ulong owner) where T : NetworkBehaviour => manager.SpawnManager
            .InstantiateAndSpawn(prefab.GetComponent<NetworkObject>(), owner).GetComponent<T>();

        private void Admit(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            bool sameVersion = Encoding.UTF8.GetString(request.Payload ?? Array.Empty<byte>()) == Application.version;
            bool room = request.ClientNetworkId == NetworkManager.ServerClientId || manager.ConnectedClientsIds.Count < MaxCrew;
            response.Approved = sameVersion && room;
            response.Reason = response.Approved ? "" : sameVersion ? Full : OtherVersion;
        }

        private void OnGuestLeft(ulong clientId)
        {
            if (names.Remove(clientId, out string name)) Announce($"The {name} left. The train keeps what they carried");
        }

        private void Announce(string text)
        {
            run.Notify(text);
            if (link != null) link.Announce(text);
        }

        private UnityTransport Open()
        {
            Close();
            Problem = refusal = "";
            wantedClass = -1;
            var root = new GameObject("Network");
            root.SetActive(false);
            var transport = root.AddComponent<UnityTransport>();
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 8;
            transport.DisconnectTimeoutMS = 8000;
            manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                ConnectionData = Encoding.UTF8.GetBytes(Application.version),
                EnableSceneManagement = false,
                TickRate = 30
            };
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = runPrefab.gameObject });
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = crewPrefab.gameObject });
            root.AddComponent<CoopAnchor>().Session = this;
            root.SetActive(true);
            return transport;
        }

        private void Close()
        {
            Status = CoopStatus.Alone;
            attempt++;
            Code = "";
            if (run.Coop == (ICoop)this) run.Coop = null;
            names.Clear();
            link = null;
            lost = false;
            if (manager == null) return;
            var closing = manager;
            manager = null;
            closing.Shutdown();
            Destroy(closing.gameObject, 0.5f);
        }

        private static async Task Within(Task work)
        {
            if (await Task.WhenAny(work, Task.Delay(RelayPatienceMs)) != work)
            {
                // Nobody waits for it any more, so a late failure must not go unobserved.
                _ = work.ContinueWith(late => late.Exception, TaskContinuationOptions.OnlyOnFaulted);
                throw new RelayProblem("The online service does not answer");
            }
            await work;
        }

        private static async Task<T> Within<T>(Task<T> work)
        {
            await Within((Task)work);
            return work.Result;
        }

        private static string Explain(Exception exception)
        {
            Debug.LogWarning("Co-op: " + (exception.InnerException ?? exception));
            return exception is RelayProblem ? exception.Message : "The online service cannot be reached";
        }

        private static bool IsCode(string text, out string code)
        {
            code = (text ?? "").Trim().ToUpperInvariant();
            if (code.Length < 6 || code.Length > 12) return false;
            foreach (char letter in code)
                if (CodeLetters.IndexOf(letter) < 0) return false;
            return true;
        }

        /// <summary>"192.168.0.12", "192.168.0.12:7000" or a computer name.</summary>
        private static bool TryParse(string text, ref ushort port, out string host)
        {
            host = (text ?? "").Trim();
            int colon = host.IndexOf(':');
            if (colon < 0 || colon != host.LastIndexOf(':')) return host.Length > 0 && host.IndexOf(' ') < 0;
            bool valid = ushort.TryParse(host.Substring(colon + 1), out port);
            host = host.Substring(0, colon);
            return valid && host.Length > 0;
        }
    }
}
