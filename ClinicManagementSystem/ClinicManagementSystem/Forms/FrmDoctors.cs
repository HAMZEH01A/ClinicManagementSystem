using System;
using System.Collections.Generic;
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
    public partial class FrmDoctors : Form, IModuleScreen
    {
        private BindingSource _bindingSource;
        private DataTable _doctorsTable;
        private int _editingDoctorId = 0;
        private bool _isEditing = false;

        public FrmDoctors()
        {
            InitializeComponent();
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

            Theme.StyleInput(txtSearch, cmbFilterSpecialty);
            Theme.StyleSecondaryButton(btnClearSearch);
            Theme.StylePrimaryButton(btnNew);
            Theme.StyleSecondaryButton(btnRefresh);
            Theme.UseToolbarLayout(pnlTop, lblPageTitle, lblCount,
                Theme.Field(lblSearchLabel, txtSearch, 240),
                Theme.Field(lblFilterLabel, cmbFilterSpecialty, 180),
                Theme.Item(btnClearSearch), Theme.Item(btnNew), Theme.Item(btnRefresh));

            Theme.StyleGrid(dgvDoctors);
            Theme.AttachGridMessage(dgvDoctors, "No doctors found");
            // Short columns fit their content; the text-heavy ones share the remaining width.
            colName.FillWeight = 130; colSpecialty.FillWeight = 100; colEmail.FillWeight = 150; colDays.FillWeight = 120;
            Theme.UseCompactColumns(dgvDoctors, colPhone, colFee);

            int gutter = Theme.S(this, 16);
            pnlForm.Width = Theme.S(this, 350);
            pnlForm.Padding = Padding.Empty;
            Theme.MakeCard(pnlForm, gutter);
            Theme.StyleInput(txtName, cmbSpecialty, txtPhone, txtEmail, txtWorkDays, txtFee);
            Theme.StylePrimaryButton(btnSave);
            Theme.StyleDangerButton(btnDelete);
            btnCancel.Text = "Clear";   // the Designer never gave this button a label (it showed blank)
            Theme.StyleSecondaryButton(btnCancel);
            Theme.UseStackLayout(pnlForm, gutter, lblFormTitle,
                new Control[] { lblName, txtName, lblSpecialty, cmbSpecialty, lblPhone, txtPhone,
                                lblEmail, txtEmail, lblWorkDays, txtWorkDays, lblFee, txtFee },
                new[] { btnSave, btnDelete, btnCancel });
        }

        private async void FrmDoctors_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            ConfigureGridColumns();
            LoadDoctors();   // the one first load of the list
            // Fill the lookups without the filter's change handler, which would load the list a
            // second time (the LoadDoctors() above is the one first load).
            await LoadSpecialtiesLookupAsync(suppressFilterEvent: true);   // never throws
        }

        private void ConfigureGridColumns()
        {
            dgvDoctors.AutoGenerateColumns = false;
            colID.DataPropertyName = "DoctorId";
            colName.DataPropertyName = "FullName";
            colSpecialty.DataPropertyName = "Specialty";
            colPhone.DataPropertyName = "Phone";
            colEmail.DataPropertyName = "Email";
            colDays.DataPropertyName = "WorkingDays";
            colFee.DataPropertyName = "FeeDisplay";
        }

        // ── Disconnected Data Access (SqlDataAdapter + DataTable + BindingSource) ──
        private int _loadDoctorsVersion;   // newest load wins (fast typing in Search)

        private async void LoadDoctors()
        {
            int version = ++_loadDoctorsVersion;
            SetLoading(true, "Loading doctors...");

            string keyword = txtSearch.Text.Trim();
            string specialty = cmbFilterSpecialty.SelectedIndex > 0
                ? cmbFilterSpecialty.SelectedItem.ToString()
                : null;

            string query = @"
                SELECT DoctorId, FullName, Specialty, Phone,
                       ISNULL(Email, '') AS Email,
                       ISNULL(WorkingDays, '') AS WorkingDays,
                       ConsultationFee,
                       CAST(CAST(ConsultationFee AS DECIMAL(10,2)) AS VARCHAR(20)) + ' EGP' AS FeeDisplay
                FROM   Doctors
                WHERE  (@keyword IS NULL OR FullName LIKE @keyword
                                         OR Specialty LIKE @keyword
                                         OR Phone LIKE @keyword)
                  AND  (@specialty IS NULL OR Specialty = @specialty)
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
                    cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value =
                        string.IsNullOrWhiteSpace(specialty) ? (object)DBNull.Value : specialty;

                    using var adapter = new SqlDataAdapter(cmd);
                    var table = new DataTable();
                    adapter.Fill(table);
                    return table;
                });
                if (IsDisposed || version != _loadDoctorsVersion) return;   // a newer load already started
                _doctorsTable = loaded;

                _bindingSource = new BindingSource();
                _bindingSource.DataSource = _doctorsTable;
                dgvDoctors.DataSource = _bindingSource;

                lblCount.Text = $"Total Doctors: {_doctorsTable.Rows.Count}";
                dgvDoctors.ClearSelection();
                ResetForm();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Loading Doctors");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading doctors from database:\n" + DatabaseHelper.FriendlyMessage(ex),
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _loadDoctorsVersion && !IsDisposed) SetLoading(false);
            }
        }

        private int _loadSpecialtiesVersion;   // newest load wins

        /// <summary>
        /// Reads the specialties on a worker thread (await Task.Run), then fills both specialty dropdowns on
        /// the UI thread. With suppressFilterEvent the filter's change handler is detached while the filter
        /// list is refilled. Never throws: an error is logged and the lists stay as they were.
        /// </summary>
        private async Task LoadSpecialtiesLookupAsync(bool suppressFilterEvent = false)
        {
            int version = ++_loadSpecialtiesVersion;
            try
            {
                List<string> specialties = await Task.Run(() =>
                {
                    var list = new List<string>();
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    conn.Open();
                    using var cmd = new SqlCommand("SELECT DISTINCT Specialty FROM Doctors ORDER BY Specialty;", conn);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read()) list.Add(reader.GetString(0));
                    return list;
                });
                if (IsDisposed || version != _loadSpecialtiesVersion) return;   // closed, or a newer load started

                // Back on the UI thread: fill the controls
                if (suppressFilterEvent) cmbFilterSpecialty.SelectedIndexChanged -= cmbFilterSpecialty_SelectedIndexChanged;
                try
                {
                    FillSpecialtyLists(specialties);
                }
                finally
                {
                    if (suppressFilterEvent) cmbFilterSpecialty.SelectedIndexChanged += cmbFilterSpecialty_SelectedIndexChanged;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Specialty load error: " + ex.Message);
            }
        }

        private void FillSpecialtyLists(List<string> specialties)
        {
            cmbFilterSpecialty.Items.Clear();
            cmbFilterSpecialty.Items.Add("All Specialties");

            cmbSpecialty.Items.Clear();
            string[] defaults = {
                "Cardiology", "Dermatology", "Endocrinology", "Gastroenterology",
                "General Practice", "Gynecology", "Internal Medicine", "Neurology",
                "Oncology", "Ophthalmology", "Orthopedics", "Pediatrics",
                "Psychiatry", "Pulmonology", "Radiology", "Urology"
            };
            foreach (var d in defaults) cmbSpecialty.Items.Add(d);

            foreach (string spec in specialties)
            {
                cmbFilterSpecialty.Items.Add(spec);
                if (cmbSpecialty.FindStringExact(spec) < 0)
                    cmbSpecialty.Items.Add(spec);
            }
            cmbFilterSpecialty.SelectedIndex = 0;
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadDoctors();
        }

        private void cmbFilterSpecialty_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (DesignMode) return;
            LoadDoctors();
        }

        private void btnClearSearch_Click(object sender, EventArgs e)
        {
            txtSearch.Clear();
            if (cmbFilterSpecialty.Items.Count > 0)
                cmbFilterSpecialty.SelectedIndex = 0;
            LoadDoctors();
        }

        // ── Synchronize selection via BindingSource.Current (DataRowView) ─────
        private void dgvDoctors_SelectionChanged(object sender, EventArgs e)
        {
            if (_bindingSource == null || _bindingSource.Current == null)
                return;

            if (_bindingSource.Current is DataRowView drv)
            {
                _editingDoctorId = Convert.ToInt32(drv["DoctorId"]);
                txtName.Text = drv["FullName"]?.ToString() ?? "";

                string spec = drv["Specialty"]?.ToString() ?? "";
                int specIdx = cmbSpecialty.FindStringExact(spec);
                if (specIdx >= 0) cmbSpecialty.SelectedIndex = specIdx;
                else
                {
                    cmbSpecialty.Items.Add(spec);
                    cmbSpecialty.SelectedItem = spec;
                }

                txtPhone.Text = drv["Phone"]?.ToString() ?? "";
                txtEmail.Text = drv["Email"]?.ToString() ?? "";
                txtWorkDays.Text = drv["WorkingDays"]?.ToString() ?? "";

                txtFee.Text = drv["ConsultationFee"]?.ToString() ?? "0";

                _isEditing = true;
                lblFormTitle.Text = "Doctor Details";
                btnSave.Text = "Update Doctor";
                btnDelete.Enabled = true;
                errorProvider.Clear();
            }
        }

        private void btnNew_Click(object sender, EventArgs e)
        {
            ResetForm();
        }

        private void ResetForm()
        {
            _editingDoctorId = 0;
            _isEditing = false;
            txtName.Clear();
            cmbSpecialty.SelectedIndex = -1;
            cmbSpecialty.Text = string.Empty;
            txtPhone.Clear();
            txtEmail.Clear();
            txtWorkDays.Clear();
            txtFee.Clear();
            lblFormTitle.Text = "Add New Doctor";
            btnSave.Text = "Save Doctor";
            btnDelete.Enabled = false;
            errorProvider.Clear();
            dgvDoctors.ClearSelection();
            txtName.Focus();
        }

        // ── Pre-Database Input Validation ─────────────────────────────────────
        private bool ValidateForm()
        {
            bool isValid = true;
            errorProvider.Clear();

            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                errorProvider.SetError(txtName, "Full Name is required.");
                isValid = false;
            }
            else if (txtName.Text.Trim().Length < 3)
            {
                errorProvider.SetError(txtName, "Name must be at least 3 characters.");
                isValid = false;
            }

            string specialty = cmbSpecialty.SelectedIndex >= 0
                ? cmbSpecialty.SelectedItem.ToString()
                : cmbSpecialty.Text.Trim();
            if (string.IsNullOrWhiteSpace(specialty))
            {
                errorProvider.SetError(cmbSpecialty, "Specialty is required.");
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
                errorProvider.SetError(txtPhone, "Please enter an 11-digit Egyptian mobile number (e.g. 01001122334).");
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(txtEmail.Text))
            {
                errorProvider.SetError(txtEmail, "Email address is required.");
                isValid = false;
            }
            else if (!Regex.IsMatch(txtEmail.Text.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                errorProvider.SetError(txtEmail, "Invalid email address format (e.g. doctor@mustclinic.eg).");
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(txtWorkDays.Text))
            {
                errorProvider.SetError(txtWorkDays, "Working Days are required (e.g. Sun, Tue, Thu).");
                isValid = false;
            }

            if (string.IsNullOrWhiteSpace(txtFee.Text))
            {
                errorProvider.SetError(txtFee, "Consultation Fee in EGP is required.");
                isValid = false;
            }
            else if (!decimal.TryParse(txtFee.Text.Trim(), out decimal fee) || fee <= 0)
            {
                errorProvider.SetError(txtFee, "Consultation fee must be greater than 0 EGP.");
                isValid = false;
            }

            return isValid;
        }

        // ── CRUD: INSERT / UPDATE (Re-fill immediately) ───────────────────────
        private async void btnSave_Click(object sender, EventArgs e)
        {
            if (_actionRunning) return;
            if (!ValidateForm())
                return;

            string name = txtName.Text.Trim();
            string specialty = cmbSpecialty.SelectedIndex >= 0
                ? cmbSpecialty.SelectedItem.ToString()
                : cmbSpecialty.Text.Trim();
            string phone = txtPhone.Text.Trim().Replace(" ", "").Replace("-", "");
            string email = txtEmail.Text.Trim();
            string workDays = txtWorkDays.Text.Trim();
            decimal fee = decimal.Parse(txtFee.Text.Trim());

            bool isEditing = _isEditing;            // read on the UI thread, used by the worker
            int doctorId = _editingDoctorId;
            Action restoreButtons = DisableActions();
            SetLoading(true, isEditing ? "Updating doctor..." : "Saving doctor...");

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
                            UPDATE Doctors SET
                                FullName        = @name,
                                Specialty       = @specialty,
                                Phone           = @phone,
                                Email           = @email,
                                WorkingDays     = @days,
                                ConsultationFee = @fee
                            WHERE DoctorId = @id;";

                        using var cmd = new SqlCommand(updateSql, conn);
                        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                        cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value = specialty;
                        cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 15).Value = phone;
                        cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = email;
                        cmd.Parameters.Add("@days", SqlDbType.NVarChar, 100).Value = workDays;
                        cmd.Parameters.Add("@fee", SqlDbType.Decimal).Value = fee;
                        cmd.Parameters.Add("@id", SqlDbType.Int).Value = doctorId;
                        return cmd.ExecuteNonQuery();   // number of affected rows
                    }
                    else
                    {
                        string insertSql = @"
                            INSERT INTO Doctors (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee)
                            VALUES (@name, @specialty, @phone, @email, @days, @fee);";

                        using var cmd = new SqlCommand(insertSql, conn);
                        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                        cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value = specialty;
                        cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 15).Value = phone;
                        cmd.Parameters.Add("@email", SqlDbType.NVarChar, 100).Value = email;
                        cmd.Parameters.Add("@days", SqlDbType.NVarChar, 100).Value = workDays;
                        cmd.Parameters.Add("@fee", SqlDbType.Decimal).Value = fee;
                        return cmd.ExecuteNonQuery();
                    }
                });
                if (IsDisposed) return;

                if (isEditing && rows == 0)
                {
                    MessageBox.Show("This record no longer exists. The list will be refreshed.",
                        "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadDoctors();
                    return;
                }
                MessageBox.Show(isEditing ? "Doctor record updated successfully!" : "Doctor registered successfully!", "Success",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Re-fill the specialty lists, then rebind DataTable / BindingSource (same order of
                // effects as before: the lists are filled before the reloaded grid resets the form)
                await LoadSpecialtiesLookupAsync();
                if (IsDisposed) return;
                LoadDoctors();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Saving Doctor");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save doctor:\n" + DatabaseHelper.FriendlyMessage(ex), "Save Error",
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

        // ── CRUD: DELETE (Re-fill immediately) ─────────────────────────────────
        private async void btnDelete_Click(object sender, EventArgs e)
        {
            if (_actionRunning || _editingDoctorId == 0) return;

            DialogResult confirm = MessageBox.Show(
                $"Are you sure you want to remove '{txtName.Text}' from doctors?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            int doctorId = _editingDoctorId;
            SetLoading(true, "Deleting doctor...");
            Action restoreButtons = DisableActions();

            try
            {
                int rows = await Task.Run(() =>
                {
                    using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
                    conn.Open();

                    string deleteSql = "DELETE FROM Doctors WHERE DoctorId = @id;";
                    using var cmd = new SqlCommand(deleteSql, conn);
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = doctorId;
                    return cmd.ExecuteNonQuery();   // number of affected rows
                });
                if (IsDisposed) return;
                if (rows == 0)
                {
                    MessageBox.Show("This record no longer exists. The list will be refreshed.",
                        "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    LoadDoctors();
                    return;
                }

                MessageBox.Show("Doctor deleted successfully.", "Deleted",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Re-fill and rebind DataTable / BindingSource immediately
                LoadDoctors();
            }
            catch (SqlException ex)
            {
                HandleSqlException(ex, "Deleting Doctor");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to delete doctor:\n" + DatabaseHelper.FriendlyMessage(ex), "Delete Error",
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
            LoadDoctors();
        }

        // Revisit from the sidebar: same as the Refresh button.
        void IModuleScreen.RefreshData() => LoadDoctors();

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
            Theme.SetGridLoading(dgvDoctors, isLoading);
            progressBar.Visible = isLoading;
            lblLoadingStatus.Visible = isLoading;
            lblLoadingStatus.Text = status;
        }
    }
}
