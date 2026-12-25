using System;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace ChalkEngine.Online
{
    /// <summary>Something went wrong that a player can be told about.</summary>
    public sealed class RelayProblem : Exception
    {
        public RelayProblem(string message, Exception cause = null) : base(message, cause) { }
    }

    /// <summary>A meeting point on the internet, so that nobody has to open their router.</summary>
    public interface IRelay
    {
        /// <summary>Reserves a meeting point, points the transport at it and returns the code for friends.</summary>
        Task<string> Open(UnityTransport transport, int guests);
        /// <summary>Points the transport at the meeting point behind a friend's code.</summary>
        Task Find(UnityTransport transport, string code);
    }

    /// <summary>Unity Relay. Players are signed in without a name or an account.</summary>
    public sealed class UnityRelay : IRelay
    {
        private const string Encrypted = "dtls";

        public async Task<string> Open(UnityTransport transport, int guests)
        {
            await SignIn();
            try
            {
                var place = await RelayService.Instance.CreateAllocationAsync(guests);
                string code = await RelayService.Instance.GetJoinCodeAsync(place.AllocationId);
                transport.SetRelayServerData(place.ToRelayServerData(Encrypted));
                return code;
            }
            catch (RelayServiceException problem)
            {
                throw Explain(problem);
            }
        }

        public async Task Find(UnityTransport transport, string code)
        {
            await SignIn();
            try
            {
                var place = await RelayService.Instance.JoinAllocationAsync(code);
                transport.SetRelayServerData(place.ToRelayServerData(Encrypted));
            }
            catch (RelayServiceException problem)
            {
                throw Explain(problem);
            }
        }

        private static async Task SignIn()
        {
            // Without this the services would fail with a message meant for developers.
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                throw new RelayProblem("This game is not linked to Unity's online services");
            try
            {
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
            catch (Exception problem) when (problem is RequestFailedException || problem is ServicesInitializationException)
            {
                throw new RelayProblem("The online service cannot be reached", problem);
            }
        }

        private static RelayProblem Explain(RelayServiceException problem) => new RelayProblem(problem.Reason switch
        {
            RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.EntityNotFound or RelayExceptionReason.AllocationNotFound
                or RelayExceptionReason.InvalidRequest or RelayExceptionReason.InvalidArgument
                => "No crew has that code. Check it with the host",
            RelayExceptionReason.InactiveProject or RelayExceptionReason.Forbidden or RelayExceptionReason.Unauthorized
                => "The online service is not switched on for this game",
            RelayExceptionReason.RateLimited => "Too many tries. Wait a moment",
            _ => "The online service cannot be reached"
        }, problem);
    }
}
