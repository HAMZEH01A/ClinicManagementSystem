using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.DAL;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.UI;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmAppointments : Form, IModuleScreen
    {
        private static readonly Font StatusFont = Theme.GridCellBold;

        private readonly AppointmentDAL _dal = new AppointmentDAL();
        private BindingSource _bindingSource;
        private DataTable _appointmentsTable;

        private List<Doctor> _doctors = new List<Doctor>();
        private int _editingId = 0;          // 0 = booking a new appointment
        private bool _suppressFilterEvents = false;
        private bool _isSelecting = false;

        // Admin-only demo switch: makes the audit-log insert fail so the examiner can see tx.Rollback().
        private CheckBox chkSimulateAuditFailure;

        public FrmAppointments()
        {
            InitializeComponent();
            CreateRollbackDemoCheckBox();
            Theme.BatchLayout(ApplyTheme, this, pnlTop, pnlBooking);
        }

        // ── Look only: palette, card panel, grid and toolbar layout (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Padding = new Padding(Theme.S(this, 24), Theme.S(this, 4), Theme.S(this, 24), Theme.S(this, 20));

            Theme.StyleInput(txtSearch, cmbFilterStatus, chkFilterDate, dtpFilterDate);
            Theme.StyleSecondaryButton(btnResetFilter);
            Theme.StylePrimaryButton(btnBookAppointment);
            Theme.StyleDangerButton(btnCancelSelected);
            Theme.StyleSecondaryButton(btnRefresh);
            Theme.UseToolbarLayout(pnlTop, lblPageTitle, lblCount,
                Theme.Field(lblSearchLbl, txtSearch, 220),
                Theme.Field(lblStatusLbl, cmbFilterStatus, 160),
                Theme.Field(chkFilterDate, dtpFilterDate, 130),
                Theme.Item(btnResetFilter), Theme.Item(btnBookAppointment),
                Theme.Item(btnCancelSelected), Theme.Item(btnRefresh));

            Theme.StyleGrid(dgvAppointments);
            Theme.AttachGridMessage(dgvAppointments, "No appointments found");
            Theme.AttachStatusPills(dgvAppointments, colStatus.Name);
            colPatientName.FillWeight = 130; colDoctorName.FillWeight = 130; colSpecialty.FillWeight = 100;
            Action refitColumns = Theme.UseCompactColumns(dgvAppointments, colApptID, colDate, colTimeSlot, colStatus, colFee);

            int gutter = Theme.S(this, 16);
            // Small screens (e.g. 1366x768): narrower booking card and tighter cell padding,
            // so every column, Fee included, fits without a horizontal scrollbar.
            bool? narrowNow = null;
            void FitToWidth()
            {
                bool narrow = ClientSize.Width < Theme.S(this, 1150);
                if (narrow == narrowNow) return;
                narrowNow = narrow;
                pnlBooking.Width = Theme.S(this, narrow ? 290 : 340);
                int pad = Theme.S(this, narrow ? 5 : 8);
                dgvAppointments.DefaultCellStyle.Padding = new Padding(pad, 0, pad, 0);
                dgvAppointments.ColumnHeadersDefaultCellStyle.Padding = new Padding(pad, 0, pad, 0);
                refitColumns();
            }
            Resize += (s, e) => FitToWidth();
            FitToWidth();
            pnlBooking.Padding = Padding.Empty;
            Theme.MakeCard(pnlBooking, gutter);
            Theme.StyleInput(cmbPatient, cmbDoctor, dtpAppointmentDate, cmbTimeSlot, cmbStatus, txtNotes);
            Theme.StylePrimaryButton(btnConfirmBooking);
            Theme.StyleDangerButton(btnCancelBooking);
            Theme.StyleSecondaryButton(btnClearBooking);
            chkSimulateAuditFailure.Font = Theme.Small;
            chkSimulateAuditFailure.ForeColor = Theme.Danger;
            Theme.UseStackLayout(pnlBooking, gutter, lblBookingTitle,
                new Control[] { lblPatientLbl, cmbPatient, lblDoctorLbl, cmbDoctor, lblDateLbl, dtpAppointmentDate,
                                lblTimeLbl, cmbTimeSlot, lblStatusBookLbl, cmbStatus, lblNotesLbl, txtNotes },
                new[] { btnConfirmBooking, btnCancelBooking, btnClearBooking },
                chkSimulateAuditFailure);
        }

        // Created in code (not in the Designer), placed under the booking buttons.
        private void CreateRollbackDemoCheckBox()
        {
            chkSimulateAuditFailure = new CheckBox
            {
                Text      = "Demo: simulate audit-log failure (tests Rollback)",
                Font      = new Font("Segoe UI", 8.5F),
                ForeColor = Theme.Danger,
                Location  = new Point(btnConfirmBooking.Left, btnConfirmBooking.Bottom + 10),
                Size      = new Size(285, 36),
                Checked   = false,
                Visible   = FrmLogin.CurrentUser?.IsAdmin == true,
                TabIndex  = 9
            };
            pnlBooking.Controls.Add(chkSimulateAuditFailure);
        }

        private async void FrmAppointments_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ConfigureGridColumns();

            dtpAppointmentDate.MinDate = new DateTime(2000, 1, 1);
            dtpAppointmentDate.MaxDate = new DateTime(2035, 12, 31);
            dtpAppointmentDate.Value = DateTime.Today;

            dtpFilterDate.MinDate = new DateTime(2000, 1, 1);
            dtpFilterDate.MaxDate = new DateTime(2035, 12, 31);
            dtpFilterDate.Value = DateTime.Today;

            await LoadLookupsAsync();   // never throws; dropdowns are filled before the grid can be selected
            if (IsDisposed) return;
            SetNewBookingMode();
            LoadAppointments();
        }

        private void ConfigureGridColumns()
        {
            dgvAppointments.AutoGenerateColumns = false;
            colApptID.DataPropertyName = "DisplayCode";
            colPatientName.DataPropertyName = "PatientName";
            colDoctorName.DataPropertyName = "DoctorName";
            colSpecialty.DataPropertyName = "Specialty";
            colDate.DataPropertyName = "AppointmentDateFormatted";
            colTimeSlot.DataPropertyName = "TimeSlot";
            colStatus.DataPropertyName = "Status";
            colFee.DataPropertyName = "FeeDisplay";
        }

        // ── Connected Access: SqlDataReader for populating ComboBox lookups ───
        private int _loadLookupsVersion;   // newest load wins (e.g. Refresh pressed twice)

        /// <summary>
        /// Reads the doctors and patients on a worker thread (await Task.Run), then fills the two dropdowns
        /// and _doctors on the UI thread in one step. Never throws: errors are shown to the user here.
        /// </summary>
        private async Task LoadLookupsAsync()
        {
            int version = ++_loadLookupsVersion;
            try
            {
                var (doctors, patients) = await Task.Run(() =>
                {
                    var docs = new List<Doctor>();
                    var pats = new List<ComboItem>();
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    conn.Open();

                    // 1. Doctors lookup
                    string docSql = "SELECT DoctorId, FullName, Specialty, WorkingDays, ConsultationFee FROM Doctors ORDER BY FullName ASC;";
                    using (var cmd = new SqlCommand(docSql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int id = reader.GetInt32(0);
                            string name = reader.GetString(1);
                            string spec = reader.GetString(2);
                            string days = reader.IsDBNull(3) ? "" : reader.GetString(3);
                            decimal fee = reader.GetDecimal(4);

                            docs.Add(new Doctor { DoctorID = id, FullName = name, Specialty = spec, WorkingDays = days, ConsultationFee = fee });
                        }
                    }

                    // 2. Patients lookup
                    string patSql = "SELECT PatientId, FullName, Phone FROM Patients ORDER BY FullName ASC;";
                    using (var cmd = new SqlCommand(patSql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int id = reader.GetInt32(0);
                            string name = reader.GetString(1);
                            string phone = reader.GetString(2);
                            pats.Add(new ComboItem(id, $"{name} ({phone})"));
                        }
                    }
                    return (docs, pats);
                });
                if (IsDisposed || version != _loadLookupsVersion) return;   // closed, or a newer load started

                // Back on the UI thread: fill the controls
                _doctors = doctors;
                cmbDoctor.BeginUpdate();
                cmbDoctor.Items.Clear();
                foreach (Doctor d in doctors)
                    cmbDoctor.Items.Add(new ComboItem(d.DoctorID, $"{d.FullName} - {d.Specialty}"));
                cmbDoctor.EndUpdate();

                cmbPatient.BeginUpdate();
                cmbPatient.Items.Clear();
                foreach (ComboItem p in patients) cmbPatient.Items.Add(p);
                cmbPatient.EndUpdate();
            }
            catch (SqlException ex)
            {
                if (IsDisposed) return;
                HandleSqlException(ex, "Loading Lookups");
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                MessageBox.Show("Could not load doctors and patients:\n" + DatabaseHelper.FriendlyMessage(ex),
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
            var inactive = new ComboItem(id, fallbackText + " (inactive)");
            combo.Items.Add(inactive);
            combo.SelectedItem = inactive;
        }

        // ── Disconnected Access (SqlDataAdapter + DataTable + BindingSource) ──
        private int _loadAppointmentsVersion;   // newest load wins (fast typing in Search)

        private async void LoadAppointments()
        {
            int version = ++_loadAppointmentsVersion;
            string keyword = txtSearch.Text.Trim();
            string status = cmbFilterStatus.SelectedIndex > 0 ? cmbFilterStatus.SelectedItem.ToString() : null;
            DateTime? date = chkFilterDate.Checked ? dtpFilterDate.Value.Date : (DateTime?)null;

            lblCount.Text = "Loading...";
            UseWaitCursor = true;
            Theme.SetGridLoading(dgvAppointments, true);

            string query = @"
                SELECT a.AppointmentId,
                       'APT-' + RIGHT('000' + CAST(a.AppointmentId AS VARCHAR(10)), 3) AS DisplayCode,
                       a.PatientId, a.DoctorId,
                       a.AppointmentDate,
                       FORMAT(a.AppointmentDate, 'yyyy-MM-dd') AS AppointmentDateFormatted,
                       a.TimeSlot, a.Status, a.TicketNumber, a.Notes,
                       p.FullName AS PatientName,
                       d.FullName AS DoctorName, d.Specialty,
                       CAST(CAST(d.ConsultationFee AS DECIMAL(10,2)) AS VARCHAR(20)) + ' EGP' AS FeeDisplay
                FROM   Appointments a
                JOIN   Patients p ON p.PatientId = a.PatientId
                JOIN   Doctors  d ON d.DoctorId  = a.DoctorId
                WHERE  (@kw IS NULL OR p.FullName LIKE @kw OR d.FullName LIKE @kw OR d.Specialty LIKE @kw)
                  AND  (@status IS NULL OR a.Status = @status)
                  AND  (@date IS NULL OR a.AppointmentDate = @date)
                ORDER  BY a.AppointmentDate DESC, TRY_CAST(a.TimeSlot AS TIME) ASC;";

            try
            {
                // Query + Fill on a worker thread (same SQL and parameters); binding stays on the UI thread.
                DataTable loaded = await Task.Run(() =>
                {
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    using var cmd = new SqlCommand(query, conn);

                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 200).Value =
                        string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword.Trim()}%";
                    cmd.Parameters.Add("@status", SqlDbType.NVarChar, 20).Value =
                        string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status;
                    cmd.Parameters.Add("@date", SqlDbType.Date).Value =
                        date.HasValue ? (object)date.Value.Date : DBNull.Value;

                    using var adapter = new SqlDataAdapter(cmd);
                    var table = new DataTable();
                    adapter.Fill(table);
                    return table;
                });
                if (IsDisposed || version != _loadAppointmentsVersion) return;   // a newer load already started
                _appointmentsTable = loaded;

                _bindingSource = new BindingSource();
                _bindingSource.DataSource = _appointmentsTable;
                dgvAppointments.DataSource = _bindingSource;

                // Colorize rows based on status
                foreach (DataGridViewRow row in dgvAppointments.Rows)
                {
                    if (row.DataBoundItem is DataRowView drv)
                    {
                        string st = drv["Status"].ToString();
                        row.Cells["colStatus"].Style.ForeColor = StatusColor(st);
                        row.Cells["colStatus"].Style.Font = StatusFont;
                    }
                }

                lblCount.Text = $"Total Appointments: {_appointmentsTable.Rows.Count}";
                dgvAppointments.ClearSelection();
                SetNewBookingMode();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Loading Appointments");
            }
            catch (Exception ex)
            {
                lblCount.Text = "Load failed";
                MessageBox.Show("Error loading appointments:\n" + DatabaseHelper.FriendlyMessage(ex),
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _loadAppointmentsVersion && !IsDisposed)
                {
                    UseWaitCursor = false;
                    Theme.SetGridLoading(dgvAppointments, false);
                }
            }
        }

        private static Color StatusColor(string status) => Theme.StatusColor(status);

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents) return;
            LoadAppointments();
        }

        private void cmbFilterStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents || DesignMode) return;
            LoadAppointments();
        }

        private void dtpFilterDate_ValueChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents || !chkFilterDate.Checked) return;
            LoadAppointments();
        }

        private void chkFilterDate_CheckedChanged(object sender, EventArgs e)
        {
            dtpFilterDate.Enabled = chkFilterDate.Checked;
            if (_suppressFilterEvents) return;
            LoadAppointments();
        }

        private void btnResetFilter_Click(object sender, EventArgs e)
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
            LoadAppointments();
        }

        private async void btnRefresh_Click(object sender, EventArgs e) => await RefreshAllAsync();

        // Revisit from the sidebar: same as the Refresh button (patients/doctors lists and appointments).
        async void IModuleScreen.RefreshData() => await RefreshAllAsync();

        /// <summary>Lookups first (as before), then the grid. Never throws: both loads handle their own errors.</summary>
        private async Task RefreshAllAsync()
        {
            await LoadLookupsAsync();
            if (IsDisposed) return;
            LoadAppointments();
        }

        // ── Selection -> Detail Panel via BindingSource.Current (DataRowView) ─
        private DataRowView CurrentDataRow =>
            _bindingSource?.Current is DataRowView drv ? drv : null;

        private void dgvAppointments_SelectionChanged(object sender, EventArgs e)
        {
            if (_isSelecting) return;

            DataRowView row = CurrentDataRow;
            UpdateCancelButton(row);
            if (row == null) return;

            _editingId = Convert.ToInt32(row["AppointmentId"]);
            SelectComboById(cmbPatient, Convert.ToInt32(row["PatientId"]), row["PatientName"].ToString());
            SelectComboById(cmbDoctor, Convert.ToInt32(row["DoctorId"]), $"{row["DoctorName"]} - {row["Specialty"]}");

            if (DateTime.TryParse(row["AppointmentDate"].ToString(), out DateTime date))
            {
                if (date < dtpAppointmentDate.MinDate) date = dtpAppointmentDate.MinDate;
                else if (date > dtpAppointmentDate.MaxDate) date = dtpAppointmentDate.MaxDate;
                dtpAppointmentDate.Value = date;
            }

            string slot = row["TimeSlot"].ToString();
            int sIdx = cmbTimeSlot.FindStringExact(slot);
            if (sIdx < 0) sIdx = cmbTimeSlot.Items.Add(slot);
            cmbTimeSlot.SelectedIndex = sIdx;

            string status = row["Status"].ToString();
            int stIdx = cmbStatus.FindStringExact(status);
            if (stIdx >= 0) cmbStatus.SelectedIndex = stIdx;
            cmbStatus.Enabled = true;

            txtNotes.Text = row["Notes"] == DBNull.Value ? "" : row["Notes"].ToString();

            lblBookingTitle.Text = $"Edit Appointment {row["DisplayCode"]}";
            btnConfirmBooking.Text = "Update Appointment";
        }

        private void UpdateCancelButton(DataRowView row)
        {
            if (row != null && row["Status"].ToString() == Appointment.StatusCancelled)
            {
                btnCancelSelected.Text = "Delete Record";
                btnCancelSelected.Enabled = true;
            }
            else
            {
                btnCancelSelected.Text = "Cancel Selected";
                btnCancelSelected.Enabled = row != null && Appointment.IsActiveStatus(row["Status"].ToString());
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
            cmbStatus.Enabled = false;
            txtNotes.Clear();
            lblBookingTitle.Text = "Book New Appointment";
            btnConfirmBooking.Text = "Confirm Booking";

            _isSelecting = true;
            dgvAppointments.ClearSelection();
            _isSelecting = false;
            UpdateCancelButton(null);
        }

        // ── Cancel / Delete Selected ──────────────────────────────────────────
        private async void btnCancelSelected_Click(object sender, EventArgs e)
        {
            if (_actionRunning) return;
            DataRowView row = CurrentDataRow;
            if (row == null)
            {
                MessageBox.Show("Please select an appointment first.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int apptId = Convert.ToInt32(row["AppointmentId"]);
            string status = row["Status"].ToString();
            string displayCode = row["DisplayCode"].ToString();

            Action restoreButtons = DisableActions();
            try
            {
                // Each DAL call runs on a worker thread (await Task.Run); MessageBoxes and the reload stay on the UI thread.
                if (status == Appointment.StatusCancelled)
                {
                    if (MessageBox.Show($"Permanently delete cancelled appointment {displayCode} for {row["PatientName"]}?",
                            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                        return;

                    bool deleted = await Task.Run(() => _dal.DeleteCancelled(apptId));
                    if (IsDisposed) return;
                    MessageBox.Show(deleted ? "Appointment record deleted." : "The record could not be deleted.",
                        "Delete", MessageBoxButtons.OK, deleted ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
                else
                {
                    if (MessageBox.Show($"Cancel appointment {displayCode} for {row["PatientName"]} with {row["DoctorName"]} " +
                                        $"on {Convert.ToDateTime(row["AppointmentDate"]):yyyy-MM-dd} at {row["TimeSlot"]}?",
                            "Confirm Cancel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;

                    string user = FrmLogin.CurrentUser?.Username ?? "System";
                    bool cancelled = await Task.Run(() => _dal.Cancel(apptId, user));
                    if (IsDisposed) return;
                    MessageBox.Show(cancelled ? "Appointment marked as Cancelled." : "Only active appointments can be cancelled.",
                        "Cancel", MessageBoxButtons.OK, cancelled ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }

                // Re-fill and rebind DataTable / BindingSource immediately
                LoadAppointments();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Cancel/Delete Appointment");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Operation failed:\n" + DatabaseHelper.FriendlyMessage(ex), "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    restoreButtons();
                    UpdateCancelButton(CurrentDataRow);
                }
            }
        }

        // ── Book / Update with SqlTransaction ─────────────────────────────────
        private async void btnConfirmBooking_Click(object sender, EventArgs e)
        {
            if (_actionRunning) return;
            // Pre-Database Input Validation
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
                Notes           = txtNotes.Text.Trim(),
                Status          = isNew ? Appointment.StatusScheduled : cmbStatus.SelectedItem?.ToString() ?? Appointment.StatusScheduled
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

            Action restoreButtons = DisableActions();
            UseWaitCursor = true;
            try
            {
                // Each DAL call runs on a worker thread (await Task.Run); MessageBoxes and the reload stay on the UI thread.
                // Connected Access: Check for conflicts using ExecuteScalar
                if (active)
                {
                    bool doctorBusy = await Task.Run(() =>
                        _dal.DoctorHasConflict(appt.DoctorID, appt.AppointmentDate, appt.TimeSlot, appt.AppointmentID));
                    if (IsDisposed) return;
                    if (doctorBusy)
                    {
                        MessageBox.Show($"{doctor.Text} already has an active appointment on " +
                                        $"{appt.AppointmentDate:yyyy-MM-dd} at {appt.TimeSlot}.\n\nPlease choose another time slot or date.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    bool patientBusy = await Task.Run(() =>
                        _dal.PatientHasConflict(appt.PatientID, appt.AppointmentDate, appt.TimeSlot, appt.AppointmentID));
                    if (IsDisposed) return;
                    if (patientBusy)
                    {
                        MessageBox.Show($"This patient already has another appointment on " +
                                        $"{appt.AppointmentDate:yyyy-MM-dd} at {appt.TimeSlot}.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                string currentUser = FrmLogin.CurrentUser?.Username ?? "System";

                if (isNew)
                {
                    // Executes inside a multi-step SqlTransaction with ClinicAuditLog
                    bool simulateFailure = chkSimulateAuditFailure.Visible && chkSimulateAuditFailure.Checked;
                    int newId;
                    try
                    {
                        newId = await Task.Run(() => _dal.Insert(appt, currentUser, simulateFailure));
                    }
                    catch (Exception ex) when (simulateFailure && ex.InnerException is SqlException sqlEx)
                    {
                        if (IsDisposed) return;
                        // The DAL already called tx.Rollback(): the appointment row from Command 1 is undone.
                        MessageBox.Show("Audit log insert failed, so the transaction was rolled back. " +
                                        "The appointment was NOT saved.\n\nSQL Server error " + sqlEx.Number + ": " + sqlEx.Message,
                            "Transaction Rolled Back", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        LoadAppointments();   // grid shows no new row
                        return;
                    }
                    if (IsDisposed) return;
                    if (newId == 0)
                    {
                        MessageBox.Show("That slot was just taken by another booking. Please choose a different time.",
                            "Double Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    MessageBox.Show($"Appointment APT-{newId:000} booked successfully!\n\nPatient : {patient.Text}\nDoctor  : {doctor.Text}\n" +
                                    $"Date    : {appt.AppointmentDate:yyyy-MM-dd}\nSlot    : {appt.TimeSlot}",
                        "Booking Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    bool updated = await Task.Run(() => _dal.Update(appt));
                    if (IsDisposed) return;
                    if (!updated)
                    {
                        MessageBox.Show("The appointment could not be updated: the slot is taken or the record no longer exists.",
                            "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    MessageBox.Show("Appointment updated successfully.", "Updated",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                // Re-fill and rebind DataTable / BindingSource immediately
                LoadAppointments();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Saving Appointment");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save appointment:\n" + DatabaseHelper.FriendlyMessage(ex), "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    restoreButtons();
                    btnConfirmBooking.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        // ── Action buttons while a database call runs ─────────────────────────
        private bool _actionRunning;

        /// <summary>
        /// Disables the action buttons while a booking / cancel / delete runs on a worker thread (no double
        /// clicks, no second action meanwhile). Returns the action that puts back their previous states;
        /// callers run it in finally.
        /// </summary>
        private Action DisableActions()
        {
            _actionRunning = true;
            Button[] buttons = { btnConfirmBooking, btnCancelSelected, btnBookAppointment, btnClearBooking, btnCancelBooking };
            bool[] wasEnabled = Array.ConvertAll(buttons, b => b.Enabled);
            foreach (Button b in buttons) b.Enabled = false;
            return () =>
            {
                for (int i = 0; i < buttons.Length; i++) buttons[i].Enabled = wasEnabled[i];
                _actionRunning = false;
            };
        }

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

        // ── Explicit SqlException Handler ─────────────────────────────────────
        private void HandleSqlException(SqlException ex, string operation)
        {
            switch (ex.Number)
            {
                case 2627:
                case 2601:
                    MessageBox.Show("Duplicate record detected. This entry already exists.",
                        "Duplicate Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
                case 547:
                    MessageBox.Show("Cannot delete this record because it is linked to existing appointments.",
                        "Foreign Key Constraint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    break;
                case 2:
                case -1:
                case 53:
                case 4060:
                    MessageBox.Show("Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running.",
                        "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
                default:
                    MessageBox.Show($"{operation} failed: " + ex.Message,
                        "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
            }
        }
    }
}
