using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmAppointments : Form
    {
        private static readonly Font StatusFont = new Font("Segoe UI", 9F, FontStyle.Bold);

        private readonly AppointmentDAL _dal = new AppointmentDAL();
        private readonly DoctorDAL _doctorDal = new DoctorDAL();
        private readonly PatientDAL _patientDal = new PatientDAL();

        private List<Doctor> _doctors = new List<Doctor>();
        private int _editingId = 0;          // 0 = booking a new appointment
        private int _loadVersion = 0;        // discards out-of-order search results while typing
        private bool _suppressFilterEvents = false;
        private bool _binding = false;

        public FrmAppointments()
        {
            InitializeComponent();
        }

        private async void FrmAppointments_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            dtpAppointmentDate.MinDate = new DateTime(2000, 1, 1);
            dtpAppointmentDate.MaxDate = new DateTime(2035, 12, 31);
            dtpAppointmentDate.Value = DateTime.Today;
            dtpFilterDate.Value = DateTime.Today;

            await LoadLookupsAsync();
            SetNewBookingMode();
            await LoadAppointmentsAsync();
        }

        // ── Lookups (dropdowns) ───────────────────────────────────────────────
        private async Task LoadLookupsAsync()
        {
            try
            {
                Task<List<Doctor>> doctorsTask = _doctorDal.GetAllAsync();
                Task<List<Patient>> patientsTask = _patientDal.GetAllAsync();
                await Task.WhenAll(doctorsTask, patientsTask);

                _doctors = doctorsTask.Result;

                cmbDoctor.BeginUpdate();
                cmbDoctor.Items.Clear();
                foreach (Doctor d in _doctors)
                    cmbDoctor.Items.Add(new ComboItem(d.DoctorID, $"{d.FullName} - {d.Specialty}"));
                cmbDoctor.EndUpdate();

                cmbPatient.BeginUpdate();
                cmbPatient.Items.Clear();
                foreach (Patient p in patientsTask.Result)
                    cmbPatient.Items.Add(new ComboItem(p.PatientID, $"{p.FullName} ({p.Phone})"));
                cmbPatient.EndUpdate();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load doctors and patients:\n" + ex.Message,
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void SelectComboById(ComboBox combo, int id, string fallbackText)
        {
            for (int i = 0; i < combo.Items.Count; i++)
            {
                if (combo.Items[i] is ComboItem item && item.Id == id)
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            // The doctor/patient was deactivated after booking; keep the history editable.
            var inactive = new ComboItem(id, fallbackText + " (inactive)");
            combo.Items.Add(inactive);
            combo.SelectedItem = inactive;
        }

        // ── Load / Search / Filter (parameterized SQL) ────────────────────────
        private async Task LoadAppointmentsAsync()
        {
            int version = ++_loadVersion;

            string keyword = txtSearch.Text.Trim();
            string status = cmbFilterStatus.SelectedIndex > 0 ? cmbFilterStatus.SelectedItem.ToString() : null;
            DateTime? date = chkFilterDate.Checked ? dtpFilterDate.Value.Date : (DateTime?)null;

            lblCount.Text = "Loading...";
            UseWaitCursor = true;
            try
            {
                List<Appointment> list = await _dal.SearchAsync(keyword, status, date);
                if (version != _loadVersion || IsDisposed) return;   // a newer search superseded this one
                BindGrid(list);
            }
            catch (Exception ex)
            {
                if (version != _loadVersion || IsDisposed) return;
                lblCount.Text = "Load failed";
                MessageBox.Show("Error loading appointments:\n" + ex.Message,
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _loadVersion && !IsDisposed) UseWaitCursor = false;
            }
        }

        private void BindGrid(List<Appointment> list)
        {
            _binding = true;
            try
            {
                dgvAppointments.Rows.Clear();
                foreach (Appointment a in list)
                {
                    int idx = dgvAppointments.Rows.Add(
                        a.DisplayCode,
                        a.PatientName,
                        a.DoctorName,
                        a.Specialty,
                        a.AppointmentDate.ToString("yyyy-MM-dd"),
                        a.TimeSlot,
                        a.Status,
                        a.ConsultationFee.ToString("N0") + " EGP");

                    DataGridViewRow row = dgvAppointments.Rows[idx];
                    row.Tag = a;
                    row.Cells["colStatus"].Style.ForeColor = StatusColor(a.Status);
                    row.Cells["colStatus"].Style.Font = StatusFont;
                }
                dgvAppointments.ClearSelection();
                lblCount.Text = $"Total Appointments: {list.Count}";
            }
            finally
            {
                _binding = false;
            }
            UpdateCancelButton(null);
        }

        private static Color StatusColor(string status)
        {
            switch (status)
            {
                case Appointment.StatusScheduled:      return Color.FromArgb(41, 128, 185);
                case Appointment.StatusWaiting:        return Color.FromArgb(230, 126, 34);
                case Appointment.StatusInConsultation: return Color.FromArgb(15, 118, 110);
                case Appointment.StatusCompleted:      return Color.FromArgb(39, 174, 96);
                case Appointment.StatusCancelled:      return Color.FromArgb(192, 57, 43);
                default:                               return Color.FromArgb(30, 41, 59);
            }
        }

        private async void txtSearch_TextChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents) return;
            await LoadAppointmentsAsync();
        }

        private async void cmbFilterStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents || DesignMode) return;
            await LoadAppointmentsAsync();
        }

        private async void dtpFilterDate_ValueChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents || !chkFilterDate.Checked) return;
            await LoadAppointmentsAsync();
        }

        private async void chkFilterDate_CheckedChanged(object sender, EventArgs e)
        {
            dtpFilterDate.Enabled = chkFilterDate.Checked;
            if (_suppressFilterEvents) return;
            await LoadAppointmentsAsync();
        }

        private async void btnResetFilter_Click(object sender, EventArgs e)
        {
            _suppressFilterEvents = true;
            try
            {
                txtSearch.Clear();
                cmbFilterStatus.SelectedIndex = 0;
                chkFilterDate.Checked = false;
                dtpFilterDate.Value = DateTime.Today;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
            await LoadAppointmentsAsync();
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await LoadLookupsAsync();
            await LoadAppointmentsAsync();
        }

        // ── Selection -> edit panel ───────────────────────────────────────────
        private Appointment SelectedAppointment =>
            dgvAppointments.SelectedRows.Count > 0 ? dgvAppointments.SelectedRows[0].Tag as Appointment : null;

        private void dgvAppointments_SelectionChanged(object sender, EventArgs e)
        {
            if (_binding) return;

            Appointment a = SelectedAppointment;
            UpdateCancelButton(a);
            if (a == null) return;

            _editingId = a.AppointmentID;
            SelectComboById(cmbPatient, a.PatientID, a.PatientName);
            SelectComboById(cmbDoctor, a.DoctorID, $"{a.DoctorName} - {a.Specialty}");

            DateTime date = a.AppointmentDate;
            if (date < dtpAppointmentDate.MinDate) date = dtpAppointmentDate.MinDate;
            else if (date > dtpAppointmentDate.MaxDate) date = dtpAppointmentDate.MaxDate;
            dtpAppointmentDate.Value = date;

            int sIdx = cmbTimeSlot.FindStringExact(a.TimeSlot);
            if (sIdx < 0) sIdx = cmbTimeSlot.Items.Add(a.TimeSlot);
            cmbTimeSlot.SelectedIndex = sIdx;

            int stIdx = cmbStatus.FindStringExact(a.Status);
            if (stIdx >= 0) cmbStatus.SelectedIndex = stIdx;
            cmbStatus.Enabled = true;

            txtNotes.Text = a.Notes ?? "";

            lblBookingTitle.Text = $"Edit Appointment {a.DisplayCode}";
            btnConfirmBooking.Text = "Update Appointment";
        }

        private void UpdateCancelButton(Appointment a)
        {
            if (a != null && a.Status == Appointment.StatusCancelled)
            {
                btnCancelSelected.Text = "Delete Record";
                btnCancelSelected.Enabled = true;
            }
            else
            {
                btnCancelSelected.Text = "Cancel Selected";
                btnCancelSelected.Enabled = a != null && Appointment.IsActiveStatus(a.Status);
            }
        }

        private void btnBookAppointment_Click(object sender, EventArgs e)
        {
            SetNewBookingMode();
            cmbPatient.Focus();
        }

        private void btnCancelBooking_Click(object sender, EventArgs e) => SetNewBookingMode();

        private void btnClearBooking_Click(object sender, EventArgs e) => SetNewBookingMode();

        private void SetNewBookingMode()
        {
            _editingId = 0;
            cmbPatient.SelectedIndex = -1;
            cmbDoctor.SelectedIndex = -1;
            dtpAppointmentDate.Value = DateTime.Today;
            if (cmbTimeSlot.Items.Count > 0) cmbTimeSlot.SelectedIndex = 0;
            cmbStatus.SelectedIndex = cmbStatus.FindStringExact(Appointment.StatusScheduled);
            cmbStatus.Enabled = false;   // new bookings always start as Scheduled
            txtNotes.Clear();
            lblBookingTitle.Text = "Book New Appointment";
            btnConfirmBooking.Text = "Confirm Booking";

            _binding = true;
            dgvAppointments.ClearSelection();
            _binding = false;
            UpdateCancelButton(null);
        }

        // ── Cancel / Delete ───────────────────────────────────────────────────
        private async void btnCancelSelected_Click(object sender, EventArgs e)
        {
            Appointment a = SelectedAppointment;
            if (a == null)
            {
                MessageBox.Show("Please select an appointment first.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnCancelSelected.Enabled = false;
            try
            {
                if (a.Status == Appointment.StatusCancelled)
                {
                    if (MessageBox.Show($"Permanently delete cancelled appointment {a.DisplayCode} for {a.PatientName}?",
                            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                        return;

                    bool deleted = await _dal.DeleteCancelledAsync(a.AppointmentID);
                    MessageBox.Show(deleted ? "Appointment record deleted." : "The record could not be deleted (it may have changed).",
                        "Delete", MessageBoxButtons.OK, deleted ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
                else
                {
                    if (MessageBox.Show($"Cancel appointment {a.DisplayCode} for {a.PatientName} with {a.DoctorName} " +
                                        $"on {a.AppointmentDate:yyyy-MM-dd} at {a.TimeSlot}?",
                            "Confirm Cancel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;

                    bool cancelled = await _dal.CancelAsync(a.AppointmentID);
                    MessageBox.Show(cancelled ? "Appointment marked as Cancelled." : "Only Scheduled / Waiting / In Consultation appointments can be cancelled.",
                        "Cancel", MessageBoxButtons.OK, cancelled ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }

                SetNewBookingMode();
                await LoadAppointmentsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Operation failed:\n" + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UpdateCancelButton(SelectedAppointment);
            }
        }

        // ── Book / Update ─────────────────────────────────────────────────────
        private async void btnConfirmBooking_Click(object sender, EventArgs e)
        {
            if (!(cmbPatient.SelectedItem is ComboItem patient) || !(cmbDoctor.SelectedItem is ComboItem doctor))
            {
                MessageBox.Show("Please select a Patient and a Doctor.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (cmbTimeSlot.SelectedIndex < 0)
            {
                MessageBox.Show("Please select a time slot.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool isNew = _editingId == 0;
            var appt = new Appointment
            {
                AppointmentID   = _editingId,
                PatientID       = patient.Id,
                DoctorID        = doctor.Id,
                AppointmentDate = dtpAppointmentDate.Value.Date,
                TimeSlot        = cmbTimeSlot.SelectedItem.ToString(),
                Status          = isNew ? Appointment.StatusScheduled : cmbStatus.SelectedItem?.ToString() ?? Appointment.StatusScheduled,
                Notes           = txtNotes.Text
            };
            bool active = Appointment.IsActiveStatus(appt.Status);

            if (active && appt.AppointmentDate < DateTime.Today)
            {
                MessageBox.Show("An active appointment cannot be scheduled in the past. Choose today or a future date.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (appt.Status == Appointment.StatusCompleted && appt.AppointmentDate > DateTime.Today)
            {
                MessageBox.Show("A future appointment cannot be marked as Completed.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Doctor doc = _doctors.FirstOrDefault(d => d.DoctorID == doctor.Id);
            if (active && doc != null && !WorksOn(doc.WorkingDays, appt.AppointmentDate.DayOfWeek))
            {
                if (MessageBox.Show($"{doc.FullName} normally works: {doc.WorkingDays}.\n" +
                                    $"{appt.AppointmentDate:dddd} is outside these days. Book anyway?",
                        "Doctor Availability", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            btnConfirmBooking.Enabled = false;
            UseWaitCursor = true;
            try
            {
                if (active)
                {
                    // Double-booking validation (doctor, then patient)
                    if (await _dal.DoctorHasConflictAsync(appt.DoctorID, appt.AppointmentDate, appt.TimeSlot, appt.AppointmentID))
                    {
                        MessageBox.Show($"{doctor.Text} already has an active appointment on " +
                                        $"{appt.AppointmentDate:yyyy-MM-dd} at {appt.TimeSlot}.\n\nPlease choose another time slot or date.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (await _dal.PatientHasConflictAsync(appt.PatientID, appt.AppointmentDate, appt.TimeSlot, appt.AppointmentID))
                    {
                        MessageBox.Show($"This patient already has another appointment on " +
                                        $"{appt.AppointmentDate:yyyy-MM-dd} at {appt.TimeSlot}.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                if (isNew)
                {
                    int newId = await _dal.InsertAsync(appt);
                    if (newId == 0)
                    {
                        MessageBox.Show("That slot was just taken by another booking. Please choose a different time.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    MessageBox.Show($"Appointment APT-{newId:000} booked!\n\nPatient : {patient.Text}\nDoctor  : {doctor.Text}\n" +
                                    $"Date    : {appt.AppointmentDate:yyyy-MM-dd}\nSlot    : {appt.TimeSlot}",
                        "Booking Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    bool updated = await _dal.UpdateAsync(appt);
                    if (!updated)
                    {
                        MessageBox.Show("The appointment could not be updated: the slot is taken or the record no longer exists.",
                            "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    MessageBox.Show("Appointment updated successfully.", "Updated",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                SetNewBookingMode();
                await LoadAppointmentsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save appointment:\n" + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnConfirmBooking.Enabled = true;
                UseWaitCursor = false;
            }
        }

        /// <summary>
        /// Interprets WorkingDays text such as "Sun, Tue, Thu" or "Daily except Fri".
        /// Unrecognised text is treated as "works every day" so it never blocks a booking.
        /// </summary>
        private static bool WorksOn(string workingDays, DayOfWeek day)
        {
            if (string.IsNullOrWhiteSpace(workingDays)) return true;
            string abbrev = day.ToString().Substring(0, 3).ToLowerInvariant();
            string text = workingDays.ToLowerInvariant();

            if (text.StartsWith("daily"))
                return !(text.Contains("except") && text.Substring(text.IndexOf("except")).Contains(abbrev));

            string[] tokens = text.Split(new[] { ',', ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries);
            string[] known = { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };
            var days = tokens.Where(t => t.Length >= 3 && known.Contains(t.Substring(0, 3)))
                             .Select(t => t.Substring(0, 3)).ToList();
            return days.Count == 0 || days.Contains(abbrev);
        }
    }
}
