using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ChalkEngine.Tests
{
    /// <summary>A bad connection: passes packets between one guest and the host, late, unevenly and not always.</summary>
    internal sealed class SlowLine : IDisposable
    {
        private readonly Socket guestSide = Open();
        private readonly Socket hostSide = Open();
        private readonly EndPoint host;
        private readonly int delay, jitter;
        private readonly double loss;
        private readonly Random random = new Random(5);
        private readonly List<(long due, byte[] data, bool toHost)> waiting = new List<(long, byte[], bool)>();
        private readonly Thread thread;
        private EndPoint guest;
        private volatile bool open = true;

        public ushort Port => (ushort)((IPEndPoint)guestSide.LocalEndPoint).Port;

        /// <param name="delay">Milliseconds in each direction.</param>
        public SlowLine(ushort hostPort, int delay, int jitter, double loss)
        {
            host = new IPEndPoint(IPAddress.Loopback, hostPort);
            this.delay = delay;
            this.jitter = jitter;
            this.loss = loss;
            thread = new Thread(Work) { IsBackground = true };
            thread.Start();
        }

        public void Dispose()
        {
            open = false;
            thread.Join();
            guestSide.Dispose();
            hostSide.Dispose();
        }

        private static Socket Open()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return socket;
        }

        private void Work()
        {
            var buffer = new byte[4096];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (open)
            {
                Receive(guestSide, buffer, clock, true);
                Receive(hostSide, buffer, clock, false);
                for (int i = waiting.Count - 1; i >= 0; i--)
                {
                    var (due, data, toHost) = waiting[i];
                    if (due > clock.ElapsedMilliseconds) continue;
                    waiting.RemoveAt(i);
                    if (toHost) hostSide.SendTo(data, host);
                    else if (guest != null) guestSide.SendTo(data, guest);
                }
                Thread.Sleep(1);
            }
        }

        private void Receive(Socket socket, byte[] buffer, System.Diagnostics.Stopwatch clock, bool toHost)
        {
            try
            {
                while (socket.Available > 0)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int size = socket.ReceiveFrom(buffer, ref from);
                    if (toHost) guest = from;
                    if (random.NextDouble() < loss) continue;
                    waiting.Add((clock.ElapsedMilliseconds + delay + random.Next(jitter), buffer.AsSpan(0, size).ToArray(), toHost));
                }
            }
            catch (SocketException)
            {
                // The other end closed; Windows reports that on the next read.
            }
        }
    }
}
