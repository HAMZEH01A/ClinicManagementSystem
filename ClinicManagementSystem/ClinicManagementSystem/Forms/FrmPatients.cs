using System;
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.UI;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmPatients : Form, IModuleScreen
    {
        private BindingSource _bindingSource;
        private DataTable _patientsTable;
        private int _editingPatientId = 0;
        private bool _isEditing = false;
        private readonly User _currentUser;

        /// <summary>Doctors can view patients and update medical notes only: no registering, editing details or deleting.</summary>
        private bool IsDoctorView => _currentUser != null && _currentUser.IsDoctor;
        private bool CanDelete => !IsDoctorView;

        public FrmPatients() : this(null) { }

        public FrmPatients(User currentUser)
        {
            InitializeComponent();
            _currentUser = currentUser;

            if (!CanDelete)
            {
                btnDelete.Visible = false;
                btnCancel.Left = btnDelete.Left;
            }

            if (IsDoctorView)
            {
                // Personal and contact details are front-desk data; the doctor only edits medical notes.
                txtName.ReadOnly = true;
                txtPhone.ReadOnly = true;
                txtAddress.ReadOnly = true;
                cmbGender.Enabled = false;
                dtpDOB.Enabled = false;
                btnNew.Visible = false;
                lblNotes.Text = "Medical History Notes (editable)";
            }

            Theme.BatchLayout(ApplyTheme, this, pnlTop, pnlForm);
        }

        // ── Look only: palette, card panel, grid and toolbar layout (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Padding = new Padding(Theme.S(this, 24), Theme.S(this, 4), Theme.S(this, 24), Theme.S(this, 20));
            lblLoadingStatus.BackColor = Theme.PrimaryTint;
            lblLoadingStatus.ForeColor = Theme.PrimaryHover;

            Theme.StyleInput(txtSearch, cmbFilterGender);
            Theme.StyleSecondaryButton(btnClearSearch);
            Theme.StylePrimaryButton(btnNew);
            Theme.StyleSecondaryButton(btnRefresh);
            Theme.UseToolbarLayout(pnlTop, lblPageTitle, lblCount,
                Theme.Field(lblSearchLabel, txtSearch, 240),
                Theme.Field(lblFilterLabel, cmbFilterGender, 150),
                Theme.Item(btnClearSearch), Theme.Item(btnNew), Theme.Item(btnRefresh));

            Theme.StyleGrid(dgvPatients);
            Theme.AttachGridMessage(dgvPatients, "No patients found");
            // Short columns fit their content; name, address and notes share the remaining width.
            colName.FillWeight = 120; colAddress.FillWeight = 120; colNotes.FillWeight = 160;
            Theme.UseCompactColumns(dgvPatients, colGender, colDOB, colAge, colPhone);

            int gutter = Theme.S(this, 16);
            pnlForm.Width = Theme.S(this, 350);
            pnlForm.Padding = Padding.Empty;
            Theme.MakeCard(pnlForm, gutter);
            Theme.StyleInput(txtName, cmbGender, dtpDOB, txtPhone, txtAddress, txtNotes);
            Theme.StylePrimaryButton(btnSave);
            Theme.StyleDangerButton(btnDelete);
            Theme.StyleSecondaryButton(btnCancel);
            Theme.UseStackLayout(pnlForm, gutter, lblFormTitle,
                new Control[] { lblName, txtName, lblGender, cmbGender, lblDOB, dtpDOB,
                                lblPhone, txtPhone, lblAddress, txtAddress, lblNotes, txtNotes },
                new[] { btnSave, btnDelete, btnCancel });
        }

        private void btnCancel_Click(object sender, EventArgs e) => ResetForm();

        private void FrmPatients_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ConfigureGridColumns();

            cmbGender.SelectedIndex = 0;
            // Set the initial filter without firing its change handler, which would load the list
            // a second time (the explicit LoadPatients() below is the one first load).
            cmbFilterGender.SelectedIndexChanged -= cmbFilterGender_SelectedIndexChanged;
            cmbFilterGender.SelectedIndex = 0;
            cmbFilterGender.SelectedIndexChanged += cmbFilterGender_SelectedIndexChanged;
            dtpDOB.MinDate = new DateTime(1900, 1, 1);
            dtpDOB.MaxDate = DateTime.Today;
            dtpDOB.Value = DateTime.Today.AddYears(-25);

            LoadPatients();
        }

        private void ConfigureGridColumns()
        {
            dgvPatients.AutoGenerateColumns = false;
            colID.DataPropertyName = "PatientId";
            colName.DataPropertyName = "FullName";
            colGender.DataPropertyName = "Gender";
            colDOB.DataPropertyName = "DateOfBirthFormatted";
            colAge.DataPropertyName = "Age";
            colPhone.DataPropertyName = "Phone";
            colAddress.DataPropertyName = "Address";
            colNotes.DataPropertyName = "MedicalHistory";
        }

        // ── Disconnected Data Access (SqlDataAdapter + DataTable + BindingSource) ──
        private int _loadPatientsVersion;   // newest load wins (fast typing in Search)

        private async void LoadPatients()
        {
            int version = ++_loadPatientsVersion;
            SetLoading(true, "Loading patients...");

            string keyword = txtSearch.Text.Trim();
            string gender = cmbFilterGender.SelectedIndex > 0 ? cmbFilterGender.SelectedItem.ToString() : null;

            string query = @"
                SELECT PatientId, FullName, Gender, DateOfBirth,
                       FORMAT(DateOfBirth, 'yyyy-MM-dd') AS DateOfBirthFormatted,
                       DATEDIFF(YEAR, DateOfBirth, GETDATE()) -
                       CASE WHEN DATEADD(YEAR, DATEDIFF(YEAR, DateOfBirth, GETDATE()), DateOfBirth) > GETDATE() THEN 1 ELSE 0 END AS Age,
                       Phone, Address, ISNULL(MedicalHistory, 'None') AS MedicalHistory
                FROM   Patients
                WHERE  (@keyword IS NULL OR FullName LIKE @keyword
                                         OR Phone LIKE @keyword
                                         OR Address LIKE @keyword)
                  AND  (@gender  IS NULL OR Gender = @gender)
                ORDER  BY FullName ASC;";

            try
            {
                // Query + Fill on a worker thread (same SQL and parameters); binding stays on the UI thread.
                DataTable loaded = await Task.Run(() =>
                {
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    using var cmd = new SqlCommand(query, conn);

                    cmd.Parameters.Add("@keyword", SqlDbType.NVarChar, 200).Value =
                        string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword}%";
                    cmd.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value =
                        string.IsNullOrWhiteSpace(gender) ? (object)DBNull.Value : gender;

                    using var adapter = new SqlDataAdapter(cmd);
                    var table = new DataTable();
                    adapter.Fill(table);
                    return table;
                });
                if (IsDisposed || version != _loadPatientsVersion) return;   // a newer load already started
                _patientsTable = loaded;

                _bindingSource = new BindingSource();
                _bindingSource.DataSource = _patientsTable;
                dgvPatients.DataSource = _bindingSource;

                lblCount.Text = $"Total Patients: {_patientsTable.Rows.Count}";
                dgvPatients.ClearSelection();
                ResetForm();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Loading Patients");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading patients from database:\n" + DatabaseHelper.FriendlyMessage(ex),
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _loadPatientsVersion && !IsDisposed) SetLoading(false);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadPatients();
        }

        private void cmbFilterGender_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (DesignMode) return;
            LoadPatients();
        }

        private void btnClearSearch_Click(object sender, EventArgs e)
        {
            txtSearch.Clear();
            cmbFilterGender.SelectedIndex = 0;
            LoadPatients();
        }

        // ── Synchronize selection via BindingSource.Current (DataRowView) ─────
        private void dgvPatients_SelectionChanged(object sender, EventArgs e)
        {
            if (_bindingSource == null || _bindingSource.Current == null)
                return;

            if (_bindingSource.Current is DataRowView drv)
            {
                _editingPatientId = Convert.ToInt32(drv["PatientId"]);
                txtName.Text = drv["FullName"]?.ToString() ?? "";

                string gender = drv["Gender"]?.ToString() ?? "Male";
                int gIdx = cmbGender.FindStringExact(gender);
                if (gIdx >= 0) cmbGender.SelectedIndex = gIdx;

                if (DateTime.TryParse(drv["DateOfBirth"]?.ToString(), out DateTime dob))
                {
                    if (dob < dtpDOB.MinDate) dob = dtpDOB.MinDate;
                    else if (dob > dtpDOB.MaxDate) dob = dtpDOB.MaxDate;
                    dtpDOB.Value = dob;
                }

                txtPhone.Text = drv["Phone"]?.ToString() ?? "";
                txtAddress.Text = drv["Address"]?.ToString() ?? "";

                string notes = drv["MedicalHistory"]?.ToString() ?? "";
                txtNotes.Text = notes == "None" ? "" : notes;

                _isEditing = true;
                lblFormTitle.Text = "Patient Details";
                btnSave.Text = IsDoctorView ? "Update Notes" : "Update Patient";
                btnSave.Enabled = true;
                btnDelete.Enabled = CanDelete;
                errorProvider.Clear();
            }
        }

        private void btnNew_Click(object sender, EventArgs e)
        {
            ResetForm();
        }

        private void ResetForm()
        {
            _editingPatientId = 0;
            _isEditing = false;
            txtName.Clear();
            cmbGender.SelectedIndex = 0;
            dtpDOB.Value = DateTime.Today.AddYears(-25);
            txtPhone.Clear();
            txtAddress.Clear();
            txtNotes.Clear();
            lblFormTitle.Text = IsDoctorView ? "Select a patient to update notes" : "Register New Patient";
            btnSave.Text = IsDoctorView ? "Update Notes" : "Save Patient";
            btnSave.Enabled = !IsDoctorView;   // doctors cannot register patients
            btnDelete.Enabled = false;
            errorProvider.Clear();
            dgvPatients.ClearSelection();
            txtName.Focus();
        }

        // ── Pre-Database Input Validation ─────────────────────────────────────
        private bool ValidateForm()
        {
            bool isValid = true;
            errorProvider.Clear();

            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                errorProvider.SetError(txtName, "Patient Full Name is required.");
                isValid = false;
            }
            else if (txtName.Text.Trim().Length < 3)
            {
                errorProvider.SetError(txtName, "Name must be at least 3 characters.");
                isValid = false;
            }

            if (cmbGender.SelectedIndex < 0)
            {
                errorProvider.SetError(cmbGender, "Please select a gender.");
                isValid = false;
            }

            if (dtpDOB.Value.Date >= DateTime.Today)
            {
                errorProvider.SetError(dtpDOB, "Date of birth must be in the past.");
                isValid = false;
            }
            else if (dtpDOB.Value.Date < DateTime.Today.AddYears(-125))
            {
                errorProvider.SetError(dtpDOB, "Please enter a realistic date of birth.");
                isValid = false;
            }

            string phone = txtPhone.Text.Trim().Replace(" ", "").Replace("-", "");
            if (string.IsNullOrWhiteSpace(phone))
            {
                errorProvider.SetError(txtPhone, "Phone number is required.");
                isValid = false;
            }
            else if (!Regex.IsMatch(phone, @"^01[0125][0-9]{8}$"))
            {
                errorProvider.SetError(txtPhone, "Please enter an 11-digit Egyptian mobile number (e.g. 01012345678).");
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(txtAddress.Text))
            {
                errorProvider.SetError(txtAddress, "Address is required (e.g. Cairo, Giza, 6th of October).");
                isValid = false;
            }

            return isValid;
        }

        // ── CRUD: INSERT / UPDATE (Re-fill immediately) ───────────────────────
        private async void btnSave_Click(object sender, EventArgs e)
        {
            if (_actionRunning) return;
            if (IsDoctorView)
            {
                await SaveDoctorNotesAsync();
                return;
            }

            if (!ValidateForm())
                return;

            string name = txtName.Text.Trim();
            string gender = cmbGender.SelectedItem.ToString();
            DateTime dob = dtpDOB.Value.Date;
            string phone = txtPhone.Text.Trim().Replace(" ", "").Replace("-", "");
            string address = txtAddress.Text.Trim();
            string notes = string.IsNullOrWhiteSpace(txtNotes.Text) ? null : txtNotes.Text.Trim();

            bool isEditing = _isEditing;            // read on the UI thread, used by the worker
            int patientId = _editingPatientId;
            Action restoreButtons = DisableActions();
            SetLoading(true, isEditing ? "Updating patient..." : "Saving patient...");

            try
            {
                // The SQL runs on a worker thread (await Task.Run), so the window stays responsive;
                // MessageBoxes and the grid reload below run on the UI thread again.
                int rows = await Task.Run(() =>
                {
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    conn.Open();

                    if (isEditing)
                    {
                        string updateSql = @"
                            UPDATE Patients SET
                                FullName       = @name,
                                Gender         = @gender,
                                DateOfBirth    = @dob,
                                Phone          = @phone,
                                Address        = @address,
                                MedicalHistory = @notes
                            WHERE PatientId = @id;";

                        using var cmd = new SqlCommand(updateSql, conn);
                        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                        cmd.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value = gender;
                        cmd.Parameters.Add("@dob", SqlDbType.Date).Value = dob;
                        cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 15).Value = phone;
                        cmd.Parameters.Add("@address", SqlDbType.NVarChar, 200).Value = address;
                        cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = (object)notes ?? DBNull.Value;
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = patientId;
                        return cmd.ExecuteNonQuery();   // number of affected rows
                    }
                    else
                    {
                        string insertSql = @"
                            INSERT INTO Patients (FullName, Gender, DateOfBirth, Phone, Address, MedicalHistory)
                            VALUES (@name, @gender, @dob, @phone, @address, @notes);";

                        using var cmd = new SqlCommand(insertSql, conn);
                        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                        cmd.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value = gender;
                        cmd.Parameters.Add("@dob", SqlDbType.Date).Value = dob;
                        cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 15).Value = phone;
                        cmd.Parameters.Add("@address", SqlDbType.NVarChar, 200).Value = address;
                        cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = (object)notes ?? DBNull.Value;
                        return cmd.ExecuteNonQuery();
                    }
                });
                if (IsDisposed) return;

                if (isEditing && rows == 0)
                {
                    MessageBox.Show("This record no longer exists. The list will be refreshed.",
                        "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadPatients();
                    return;
                }
                MessageBox.Show(isEditing ? "Patient record updated successfully!" : "Patient registered successfully!", "Success",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Re-fill and rebind DataTable / BindingSource immediately
                LoadPatients();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Saving Patient");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save patient:\n" + DatabaseHelper.FriendlyMessage(ex), "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    restoreButtons();
                    btnSave.Enabled = true;
                    SetLoading(false);
                }
            }
        }

        /// <summary>Doctor view: updates only the MedicalHistory column of the selected patient.</summary>
        private async Task SaveDoctorNotesAsync()
        {
            if (!_isEditing || _editingPatientId == 0)
            {
                MessageBox.Show("Select a patient first.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string notes = string.IsNullOrWhiteSpace(txtNotes.Text) ? null : txtNotes.Text.Trim();
            if (notes != null && notes.Length > 500)
            {
                errorProvider.SetError(txtNotes, "Notes cannot be longer than 500 characters.");
                return;
            }

            int patientId = _editingPatientId;
            Action restoreButtons = DisableActions();
            SetLoading(true, "Updating medical notes...");
            try
            {
                int rows = await Task.Run(() => DatabaseHelper.ExecuteNonQuery(
                    "UPDATE Patients SET MedicalHistory = @notes WHERE PatientId = @id;",
                    cmd =>
                    {
                        cmd.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = (object)notes ?? DBNull.Value;
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = patientId;
                    }));
                if (IsDisposed) return;
                if (rows == 0)
                {
                    MessageBox.Show("This record no longer exists. The list will be refreshed.",
                        "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadPatients();
                    return;
                }

                MessageBox.Show("Medical notes updated successfully!", "Success",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadPatients();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Updating Notes");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to update notes:\n" + DatabaseHelper.FriendlyMessage(ex), "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    restoreButtons();
                    btnSave.Enabled = _isEditing;
                    SetLoading(false);
                }
            }
        }

        // ── CRUD: DELETE (Re-fill immediately) ─────────────────────────────────
        private async void btnDelete_Click(object sender, EventArgs e)
        {
            if (_actionRunning || _editingPatientId == 0 || !CanDelete) return;

            DialogResult confirm = MessageBox.Show(
                $"Are you sure you want to delete patient record for '{txtName.Text}'?",
                "Confirm Deletion",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            int patientId = _editingPatientId;
            SetLoading(true, "Deleting patient...");
            Action restoreButtons = DisableActions();

            try
            {
                int rows = await Task.Run(() =>
                {
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    conn.Open();

                    string deleteSql = "DELETE FROM Patients WHERE PatientId = @id;";
                    using var cmd = new SqlCommand(deleteSql, conn);
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = patientId;
                    return cmd.ExecuteNonQuery();   // number of affected rows
                });
                if (IsDisposed) return;
                if (rows == 0)
                {
                    MessageBox.Show("This record no longer exists. The list will be refreshed.",
                        "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadPatients();
                    return;
                }

                MessageBox.Show("Patient record deleted successfully.", "Deleted",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Re-fill and rebind DataTable / BindingSource immediately
                LoadPatients();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Deleting Patient");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to delete patient:\n" + DatabaseHelper.FriendlyMessage(ex), "Delete Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    restoreButtons();
                    btnDelete.Enabled = true;
                    SetLoading(false);
                }
            }
        }

        // ── Action buttons while a database call runs ─────────────────────────
        private bool _actionRunning;

        /// <summary>
        /// Disables the action buttons while a save / delete runs on a worker thread (no double clicks,
        /// no second action meanwhile). Returns the action that puts back their previous states; callers
        /// run it in finally.
        /// </summary>
        private Action DisableActions()
        {
            _actionRunning = true;
            Button[] buttons = { btnSave, btnDelete, btnNew, btnCancel };
            bool[] wasEnabled = Array.ConvertAll(buttons, b => b.Enabled);
            foreach (Button b in buttons) b.Enabled = false;
            return () =>
            {
                for (int i = 0; i < buttons.Length; i++) buttons[i].Enabled = wasEnabled[i];
                _actionRunning = false;
            };
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            LoadPatients();
        }

        // Revisit from the sidebar: same as the Refresh button.
        void IModuleScreen.RefreshData() => LoadPatients();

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

        private void SetLoading(bool isLoading, string status = "")
        {
            Theme.SetGridLoading(dgvPatients, isLoading);
            progressBar.Visible = isLoading;
            lblLoadingStatus.Visible = isLoading;
            lblLoadingStatus.Text = status;
        }
    }
}
