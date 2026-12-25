using System.Net;
using System.Net.Sockets;
using ChalkEngine.Game;
using UnityEngine;
using UnityEngine.UI;

namespace ChalkEngine.Online
{
    /// <summary>The "play together" row on the class screen, and a small crew note during a run.</summary>
    public sealed class CoopMenu : MonoBehaviour
    {
        private const string AddressKey = "ChalkEngine.LastAddress";

        [SerializeField] private RunController run;
        [SerializeField] private CoopSession coop;
        [SerializeField] private GameObject aloneRow;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private InputField address;
        [SerializeField] private Button leaveButton;
        [SerializeField] private Button copyButton;
        [SerializeField] private Text status;
        [SerializeField] private Button leaveAtEndButton;
        [SerializeField] private Text crewNote;

        private string ownAddress = "";

        private void Start()
        {
            address.text = PlayerPrefs.GetString(AddressKey, "");
            hostButton.onClick.AddListener(Host);
            joinButton.onClick.AddListener(Join);
            address.onSubmit.AddListener(_ => Join());
            copyButton.onClick.AddListener(Copy);
            leaveButton.onClick.AddListener(Leave);
            leaveAtEndButton.onClick.AddListener(Leave);
        }

        private void Host()
        {
            run.Audio.Play(Sound.Click);
            _ = coop.HostOnline();
        }

        private void Copy()
        {
            run.Audio.Play(Sound.Click);
            GUIUtility.systemCopyBuffer = coop.Code;
        }

        private void Join()
        {
            run.Audio.Play(Sound.Click);
            if (!coop.Join(address.text)) return;
            PlayerPrefs.SetString(AddressKey, address.text.Trim());
        }

        private void Leave()
        {
            run.Audio.Play(Sound.Click);
            coop.Leave();
        }

        private void Update()
        {
            bool alone = coop.Status == CoopStatus.Alone;
            if (alone) ownAddress = "";
            else if (ownAddress.Length == 0) ownAddress = OwnAddress();
            Show(aloneRow, alone);
            Show(copyButton.gameObject, coop.Code.Length > 0);
            Show(leaveButton.gameObject, !alone);
            Show(leaveAtEndButton.gameObject, !alone);
            Set(status, coop.Status switch
            {
                CoopStatus.Opening => "Getting a code for your friends...",
                CoopStatus.Hosting => coop.Code.Length > 0
                    ? $"Your run is open. Friends join with the code  <b>{coop.Code}</b>"
                    : $"{(coop.Problem.Length > 0 ? coop.Problem + ". " : "")}Friends on your network can join with  <b>{ownAddress}</b>",
                CoopStatus.Connecting => "Looking for that crew...",
                CoopStatus.Visiting => "You found the crew! Pick your crew member to climb aboard",
                _ => coop.Problem
            });
            string key = coop.Code.Length > 0 ? "code " + coop.Code : "join with " + ownAddress;
            Set(crewNote, alone || coop.Status == CoopStatus.Opening || run.LocalPlayer == null ? ""
                : coop.Status == CoopStatus.Hosting ? $"Crew {run.Crew.Count}/{CoopSession.MaxCrew}   -   {key}"
                : $"Crew {run.Crew.Count}/{CoopSession.MaxCrew}");
        }

        /// <summary>The address of the network card that leads outside. Nothing is sent to find it.</summary>
        private static string OwnAddress()
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect("192.0.2.1", 9);
                return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
            }
            catch (SocketException)
            {
                return "127.0.0.1";
            }
        }

        private static void Show(GameObject target, bool visible)
        {
            if (target.activeSelf != visible) target.SetActive(visible);
        }

        private static void Set(Text label, string value)
        {
            if (label.text != value) label.text = value;
        }
    }
}
