using System;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ClinicShared;

namespace ClinicServer
{
    /// <summary>
    /// One connected terminal on the server side: its socket, who it said it is (HELLO), counters,
    /// and a write lock. The write lock matters because several tasks can send to the same client at
    /// the same moment (a broadcast, a reply, a CLIENT_LIST update); without it the bytes of two
    /// frames could interleave on the stream and the client would read a corrupted length.
    /// </summary>
    internal sealed class ClientSession
    {
        private static int _nextId;
        private long _messagesIn, _messagesOut;
        private volatile string _name = "(awaiting HELLO)";
        private volatile string _role = "?";

        public ClientSession(TcpClient tcp)
        {
            Tcp = tcp;
            Tcp.NoDelay = true;
            Stream = tcp.GetStream();
            Endpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
        }

        public int Id { get; } = Interlocked.Increment(ref _nextId);
        public TcpClient Tcp { get; }
        public NetworkStream Stream { get; }
        public string Endpoint { get; }
        public DateTime ConnectedAt { get; } = DateTime.Now;
        public SemaphoreSlim WriteLock { get; } = new SemaphoreSlim(1, 1);

        /// <summary>The per-client receive loop (Task.Run), awaited when the server stops.</summary>
        public Task ReceiveTask { get; set; }

        public string Name => _name;
        public string Role => _role;
        public bool IsIdentified { get; private set; }

        public long MessagesIn => Interlocked.Read(ref _messagesIn);
        public long MessagesOut => Interlocked.Read(ref _messagesOut);

        /// <summary>Name for logs: the terminal name once known, the endpoint before HELLO.</summary>
        public string DisplayName => IsIdentified ? $"{Name} [{Endpoint}]" : Endpoint;

        public void Identify(string name, string role)
        {
            _name = name;
            _role = role;
            IsIdentified = true;
        }

        public void CountIn() => Interlocked.Increment(ref _messagesIn);

        /// <summary>Writes one frame to this client while holding its write lock.</summary>
        public async Task SendAsync(ClinicMessage message, CancellationToken ct)
        {
            await WriteLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await ClinicProtocol.WriteMessageAsync(Stream, message, ct).ConfigureAwait(false);
                Interlocked.Increment(ref _messagesOut);
            }
            finally
            {
                WriteLock.Release();
            }
        }

        /// <summary>Closes the socket (and its stream); a pending ReadAsync then ends with an exception.</summary>
        public void Close()
        {
            try { Tcp.Close(); }
            catch (SocketException ex) { Debug.WriteLine("[ClientSession] close: " + ex.Message); }
        }

        public TerminalInfo ToTerminalInfo() => new TerminalInfo
        {
            Name = Name,
            Role = Role,
            Endpoint = Endpoint,
            ConnectedAtUtc = ConnectedAt.ToUniversalTime()
        };
    }
}
