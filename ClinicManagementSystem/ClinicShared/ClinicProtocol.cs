using System;
using System.Buffers.Binary;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ClinicShared
{
    /// <summary>
    /// Reads and writes <see cref="ClinicMessage"/>s on a TCP <see cref="NetworkStream"/>.
    ///
    /// WHY FRAMING IS NEEDED
    /// TCP is a byte stream, not a message stream. It guarantees the bytes arrive in order, but not
    /// that one WriteAsync on the sender arrives as one ReadAsync on the receiver: two messages can
    /// arrive glued together in one read, and one message can be split over several reads (large
    /// messages, slow networks, Nagle's algorithm). The receiver therefore needs a rule that says
    /// where each message ends. We use a LENGTH PREFIX:
    ///
    ///     ┌──────────────────────────┬───────────────────────────────────────┐
    ///     │ 4 bytes: payload length N │ N bytes: the message as UTF-8 JSON     │
    ///     │ (big-endian Int32)        │                                       │
    ///     └──────────────────────────┴───────────────────────────────────────┘
    ///
    /// The reader first reads exactly 4 bytes, learns N, then reads exactly N bytes: that is one
    /// whole message, no matter how TCP chopped it up. Big-endian ("network byte order") is the
    /// convention for numbers on the wire, so every platform agrees on how to read the 4 bytes.
    /// Frames larger than <see cref="MaxFrameBytes"/> are refused, so a broken or hostile peer
    /// can't make us allocate an enormous buffer.
    /// </summary>
    public static class ClinicProtocol
    {
        /// <summary>The hub's default TCP port.</summary>
        public const int DefaultPort = 5050;

        /// <summary>Largest payload accepted (64 KB is far more than any clinic message needs).</summary>
        public const int MaxFrameBytes = 64 * 1024;

        private const int HeaderBytes = 4;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Serializes the message and writes it as ONE frame: [4-byte length][UTF-8 JSON].
        /// Not thread-safe on its own: callers that may write from several tasks must hold a
        /// per-connection write lock, otherwise two frames could interleave and corrupt the stream.
        /// </summary>
        public static async Task WriteMessageAsync(NetworkStream stream, ClinicMessage message, CancellationToken ct)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (message == null) throw new ArgumentNullException(nameof(message));

            string json = JsonSerializer.Serialize(message, JsonOptions);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            if (payload.Length > MaxFrameBytes)
                throw new InvalidDataException($"Message is {payload.Length} bytes; the limit is {MaxFrameBytes}.");

            // Header and payload go out in a single write, so the frame leaves as one unit.
            byte[] frame = new byte[HeaderBytes + payload.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, HeaderBytes), payload.Length);
            Buffer.BlockCopy(payload, 0, frame, HeaderBytes, payload.Length);

            await stream.WriteAsync(frame, 0, frame.Length, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Reads exactly one frame and returns its message.
        /// Returns null when the remote side closed the connection cleanly between messages
        /// (ReadAsync returned 0 bytes): this is how a disconnect is detected.
        /// Throws <see cref="IOException"/> if the connection drops in the middle of a frame,
        /// <see cref="InvalidDataException"/> for an impossible length (the stream can't be trusted
        /// any more, so the caller must close it), and <see cref="JsonException"/> when the frame
        /// was complete but its JSON is malformed (the stream is still in sync; the caller may continue).
        /// </summary>
        public static async Task<ClinicMessage> ReadMessageAsync(NetworkStream stream, CancellationToken ct)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            byte[] header = new byte[HeaderBytes];
            int got = await ReadExactlyAsync(stream, header, ct).ConfigureAwait(false);
            if (got == 0) return null;   // closed cleanly at a message boundary
            if (got < HeaderBytes) throw new IOException("Connection closed in the middle of a message header.");

            int length = BinaryPrimitives.ReadInt32BigEndian(header);
            if (length <= 0 || length > MaxFrameBytes)
                throw new InvalidDataException($"Invalid frame length {length} (allowed 1..{MaxFrameBytes}).");

            byte[] payload = new byte[length];
            got = await ReadExactlyAsync(stream, payload, ct).ConfigureAwait(false);
            if (got < length) throw new IOException("Connection closed in the middle of a message.");

            string json = Encoding.UTF8.GetString(payload);
            ClinicMessage message = JsonSerializer.Deserialize<ClinicMessage>(json, JsonOptions);
            if (message == null || string.IsNullOrWhiteSpace(message.Type))
                throw new JsonException("The frame does not contain a message with a Type.");
            return message;
        }

        /// <summary>
        /// Keeps calling ReadAsync until the buffer is full or the stream ends.
        /// One ReadAsync may return fewer bytes than asked for (that is normal on TCP), hence the loop.
        /// Returns the number of bytes read: buffer.Length when complete, less when the stream ended.
        /// </summary>
        private static async Task<int> ReadExactlyAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
        {
            int total = 0;
            while (total < buffer.Length)
            {
                int n = await stream.ReadAsync(buffer, total, buffer.Length - total, ct).ConfigureAwait(false);
                if (n == 0) break;   // remote closed its side
                total += n;
            }
            return total;
        }
    }
}
