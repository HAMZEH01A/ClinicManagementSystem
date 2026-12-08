using System;
using System.Collections.Generic;

namespace ClinicShared
{
    /// <summary>Every message type of the hub protocol (the value of <see cref="ClinicMessage.Type"/>).</summary>
    public static class MessageTypes
    {
        /// <summary>Client → server, first message on a new connection: who am I (From) and what am I (Role).</summary>
        public const string Hello = "HELLO";
        /// <summary>Server → client: reply to HELLO, the connection is accepted.</summary>
        public const string Welcome = "WELCOME";
        /// <summary>Server → client: the request with Id = ReplyTo was handled.</summary>
        public const string Ack = "ACK";
        /// <summary>Server → client: the request with Id = ReplyTo was refused; Text says why.</summary>
        public const string Error = "ERROR";
        /// <summary>Reception → server → every other terminal: a patient is called to a room.</summary>
        public const string CallPatient = "CALL_PATIENT";
        /// <summary>Doctor → server → reception desks: the doctor can take the next patient.</summary>
        public const string ReadyForNext = "READY_FOR_NEXT";
        /// <summary>Any client → server: ask for today's queue numbers (request).</summary>
        public const string QueueStatus = "QUEUE_STATUS";
        /// <summary>Server → that client only: the numbers, in Data (reply).</summary>
        public const string QueueStatusReply = "QUEUE_STATUS_REPLY";
        /// <summary>Server operator → every client: free-text announcement.</summary>
        public const string Announcement = "ANNOUNCEMENT";
        /// <summary>Client → server → every other terminal: a free-text note from one terminal.</summary>
        public const string Text = "TEXT";
        /// <summary>Server → every client: the current list of connected terminals.</summary>
        public const string ClientList = "CLIENT_LIST";
        /// <summary>Either side: I am closing this connection on purpose.</summary>
        public const string Bye = "BYE";
    }

    /// <summary>The role a terminal announces in its HELLO.</summary>
    public static class TerminalRoles
    {
        public const string Reception = "Reception";
        public const string Doctor    = "Doctor";
        public const string Display   = "Display";
        public const string Server    = "Server";

        public static bool IsValid(string role) =>
            role == Reception || role == Doctor || role == Display;
    }

    /// <summary>Keys used in <see cref="ClinicMessage.Data"/> of a QUEUE_STATUS_REPLY.</summary>
    public static class QueueStatusKeys
    {
        public const string Waiting        = "Waiting";
        public const string InConsultation = "InConsultation";
        public const string Completed      = "Completed";
        public const string Date           = "Date";
    }

    /// <summary>One connected terminal, as listed in a CLIENT_LIST message.</summary>
    public class TerminalInfo
    {
        public string Name { get; set; }
        public string Role { get; set; }
        public string Endpoint { get; set; }
        public DateTime ConnectedAtUtc { get; set; }

        public override string ToString() => $"{Name}  ({Role})  {Endpoint}";
    }

    /// <summary>
    /// One message of the Clinic Live Communication Hub protocol.
    /// It travels as UTF-8 JSON inside a length-prefixed frame (see <see cref="ClinicProtocol"/>).
    /// Only the fields that make sense for the message type are filled; the rest stay null.
    /// </summary>
    public class ClinicMessage
    {
        /// <summary>One of <see cref="MessageTypes"/>.</summary>
        public string Type { get; set; }

        /// <summary>Short unique id, so a reply (ACK / ERROR / QUEUE_STATUS_REPLY) can point back to its request.</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 12);

        /// <summary>For replies: the Id of the request being answered.</summary>
        public string ReplyTo { get; set; }

        /// <summary>Terminal name of the sender, e.g. "Dr. Heba – Room 3" or "Server".</summary>
        public string From { get; set; }

        /// <summary>Role of the sender (<see cref="TerminalRoles"/>).</summary>
        public string Role { get; set; }

        public string TicketNo { get; set; }
        public string PatientName { get; set; }
        public string DoctorName { get; set; }
        public string Room { get; set; }

        /// <summary>Free text: announcement, note, or the reason of an ERROR.</summary>
        public string Text { get; set; }

        /// <summary>Named values, e.g. the queue numbers of a QUEUE_STATUS_REPLY.</summary>
        public Dictionary<string, string> Data { get; set; }

        /// <summary>Connected terminals (CLIENT_LIST only).</summary>
        public List<TerminalInfo> Terminals { get; set; }

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

        public ClinicMessage() { }

        public ClinicMessage(string type, string text = null)
        {
            Type = type;
            Text = text;
        }

        /// <summary>An ACK or ERROR that answers <paramref name="request"/>.</summary>
        public static ClinicMessage ReplyFor(ClinicMessage request, string type, string text) =>
            new ClinicMessage(type, text) { ReplyTo = request?.Id };

        /// <summary>Reads a number from <see cref="Data"/> (0 when missing).</summary>
        public int GetInt(string key) =>
            Data != null && Data.TryGetValue(key, out string v) && int.TryParse(v, out int n) ? n : 0;

        /// <summary>One readable line for logs and history lists.</summary>
        public string Describe()
        {
            switch (Type)
            {
                case MessageTypes.Hello:
                    return $"HELLO from {From} ({Role})";
                case MessageTypes.Welcome:
                case MessageTypes.Ack:
                case MessageTypes.Error:
                case MessageTypes.Announcement:
                case MessageTypes.Bye:
                    return string.IsNullOrEmpty(Text) ? Type : $"{Type}: {Text}";
                case MessageTypes.CallPatient:
                    return $"CALL_PATIENT {TicketNo} {PatientName} → {DoctorName}, {Room}";
                case MessageTypes.ReadyForNext:
                    return $"READY_FOR_NEXT from {From}";
                case MessageTypes.QueueStatus:
                    return "QUEUE_STATUS request";
                case MessageTypes.QueueStatusReply:
                    return $"QUEUE_STATUS_REPLY: waiting {GetInt(QueueStatusKeys.Waiting)}, " +
                           $"in consultation {GetInt(QueueStatusKeys.InConsultation)}, " +
                           $"completed {GetInt(QueueStatusKeys.Completed)}";
                case MessageTypes.Text:
                    return $"TEXT from {From}: {Text}";
                case MessageTypes.ClientList:
                    return $"CLIENT_LIST ({Terminals?.Count ?? 0} terminal(s))";
                default:
                    return Type ?? "(no type)";
            }
        }
    }
}
