using System;

namespace ClinicManagementSystem.Models
{
    /// <summary>
    /// Represents an authenticated system user (Admin, Receptionist, or Doctor).
    /// </summary>
    public class User
    {
        // ── Properties ────────────────────────────────────────────────────────
        public int      UserID       { get; set; }
        public string   Username     { get; set; }
        public string   PasswordHash { get; set; }
        public string   Role         { get; set; }
        public bool     IsActive     { get; set; } = true;
        public DateTime CreatedAt    { get; set; } = DateTime.Now;

        // ── Constructors ──────────────────────────────────────────────────────
        public User() { }

        public User(int userId, string username, string role)
        {
            UserID   = userId;
            Username = username;
            Role     = role;
        }

        // ── Role Helpers ──────────────────────────────────────────────────────
        // Case-insensitive so a role stored as "doctor" or "ADMIN" is still recognised.
        public bool IsAdmin        => string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase);
        public bool IsReceptionist => string.Equals(Role, "Receptionist", StringComparison.OrdinalIgnoreCase);
        public bool IsDoctor       => string.Equals(Role, "Doctor", StringComparison.OrdinalIgnoreCase);

        public override string ToString() => $"{Username} ({Role})";
    }
}
