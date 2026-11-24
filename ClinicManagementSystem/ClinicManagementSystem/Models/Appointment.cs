using System;
using System.Globalization;

namespace ClinicManagementSystem.Models
{
    /// <summary>
    /// Represents an Appointment record.
    /// </summary>
    public class Appointment
    {
        // Status values (must match the CHECK constraint on Appointments.Status)
        public const string StatusScheduled      = "Scheduled";
        public const string StatusWaiting        = "Waiting";
        public const string StatusInConsultation = "In Consultation";
        public const string StatusCompleted      = "Completed";
        public const string StatusCancelled      = "Cancelled";

        public static readonly string[] AllStatuses =
        {
            StatusScheduled, StatusWaiting, StatusInConsultation, StatusCompleted, StatusCancelled
        };

        public int      AppointmentID   { get; set; }
        public int      PatientID       { get; set; }
        public int      DoctorID        { get; set; }
        public DateTime AppointmentDate { get; set; }
        public string   TimeSlot        { get; set; }
        public string   Status          { get; set; } = StatusScheduled;
        public int?     QueueNumber     { get; set; }
        public DateTime? CheckInTime    { get; set; }
        public string   Notes           { get; set; }
        public DateTime CreatedAt       { get; set; } = DateTime.Now;

        // Joined display fields
        public string  PatientName     { get; set; }
        public string  DoctorName      { get; set; }
        public string  Specialty       { get; set; }
        public decimal ConsultationFee { get; set; }

        public Appointment() { }

        public Appointment(int patientId, int doctorId,
                           DateTime appointmentDate, string timeSlot)
        {
            PatientID       = patientId;
            DoctorID        = doctorId;
            AppointmentDate = appointmentDate;
            TimeSlot        = timeSlot;
        }

        /// <summary>Display code for the grid, e.g. APT-007.</summary>
        public string DisplayCode => $"APT-{AppointmentID:000}";

        /// <summary>Queue ticket label, e.g. #04 (empty until checked in).</summary>
        public string TicketLabel => QueueNumber.HasValue ? $"#{QueueNumber.Value:00}" : "";

        /// <summary>Time slot as a TimeSpan for correct chronological sorting ("01:00 PM" after "09:00 AM").</summary>
        public TimeSpan SlotTime =>
            DateTime.TryParseExact(TimeSlot, "hh:mm tt", CultureInfo.InvariantCulture,
                                   DateTimeStyles.None, out DateTime t)
                ? t.TimeOfDay
                : TimeSpan.Zero;

        /// <summary>True for statuses that occupy the doctor's time slot.</summary>
        public static bool IsActiveStatus(string status) =>
            status == StatusScheduled || status == StatusWaiting || status == StatusInConsultation;

        public override string ToString() =>
            $"Appt #{AppointmentID} | {PatientName} -> {DoctorName} | {AppointmentDate:d} {TimeSlot} | {Status}";
    }
}
