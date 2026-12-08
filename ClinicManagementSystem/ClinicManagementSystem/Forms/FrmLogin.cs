using System;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.UI;
using Microsoft.Data.SqlClient;

namespace ClinicManagementSystem.Forms
{
    public partial class FrmLogin : Form
    {
        public static User CurrentUser { get; private set; }

        public FrmLogin()
        {
            InitializeComponent();
            // A login window opened after "Log Out" is not the application's main form, so closing it
            // with X would otherwise leave the process running invisibly. (Hide() does not raise this.)
            this.FormClosed += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing) Application.Exit();
            };
            Theme.BatchLayout(ApplyTheme, this, pnlBackground, pnlCard);
        }

        // ── Look only: centred white card on the light page background (no behaviour) ──
        private void ApplyTheme()
        {
            DoubleBuffered = true;
            pnlBackground.BackColor = Theme.Background;
            Theme.MakeCard(pnlCard, 0, 12);

            // Full-width labels would paint over the card's 1px border: inset them slightly.
            foreach (Label l in new[] { lblTitle, lblSubtitle, lblVersion })
                l.SetBounds(Theme.S(this, 2), l.Top, pnlCard.Width - Theme.S(this, 4), l.Height);
            lblTitle.Font = Theme.PageTitle;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblSubtitle.Font = Theme.Body;
            lblSubtitle.ForeColor = Theme.TextMuted;
            Theme.StyleFieldLabel(lblUser);
            Theme.StyleFieldLabel(lblPass);
            Theme.StyleInput(txtUsername, txtPassword, chkShowPassword);
            // The painted input box extends around the text box: keep the box flush with the labels.
            foreach (TextBox t in new[] { txtUsername, txtPassword })
            {
                Padding pad = Theme.InputPad(t);
                t.SetBounds(lblUser.Left + pad.Left, t.Top + pad.Top, lblUser.Width - pad.Horizontal, t.Height);
            }
            chkShowPassword.Top = txtPassword.Bottom + Theme.InputPad(txtPassword).Bottom + Theme.S(this, 10);

            Theme.StylePrimaryButton(btnLogin);
            btnLogin.SetBounds(lblUser.Left, chkShowPassword.Bottom + Theme.S(this, 22), lblUser.Width, Theme.S(this, 48));
            Theme.RoundCorners(btnLogin, 8);
            lblStatus.Top = btnLogin.Bottom + Theme.S(this, 12);
            lblStatus.ForeColor = Theme.Danger;

            lblDemoHint.Font = Theme.Small;
            lblDemoHint.ForeColor = Theme.TextMuted;
            lblVersion.Font = Theme.Small;
            lblVersion.ForeColor = Theme.TextMuted;
        }

        /// <summary>The setup notice is shown once per run, not again after every logout.</summary>
        private static bool _setupNoticeShown;

        /// <summary>
        /// The window is already on screen when this runs. Database start-up (LocalDB start, server probing,
        /// create/seed) can take several seconds, so it runs on a worker thread with 'await Task.Run':
        /// the form stays responsive and movable, and Login is disabled until it has finished.
        /// After a logout the result is cached, so this completes immediately.
        /// </summary>
        private async void FrmLogin_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            lblDemoHint.Text = "Test accounts" + Environment.NewLine +
                               "Admin: admin / admin123   |   Receptionist: receptionist / rec123" + Environment.NewLine +
                               "Doctor: doctor / doc123";
            txtUsername.Focus();

            btnLogin.Enabled = false;
            picLoading.Visible = true;
            lblStatus.ForeColor = Theme.TextMuted;
            lblStatus.Text = "Connecting to database…";

            bool initialized = false;
            string error = null;
            try
            {
                initialized = await Task.Run(() => DatabaseHelper.InitializeDatabase());
            }
            catch (Exception ex)
            {
                error = "Database notice: " + DatabaseHelper.FriendlyMessage(ex);
            }
            if (IsDisposed) return;

            picLoading.Visible = false;
            btnLogin.Enabled = true;   // also after a failure: a login attempt then reports the database error
            if (initialized)
            {
                lblStatus.Text = string.Empty;
                lblStatus.ForeColor = Theme.Danger;
                return;
            }

            lblStatus.Text = error ?? "SQL Server not active. Please ensure SQL Server is running.";
            lblStatus.ForeColor = Theme.Warning;
            string notice = DatabaseInitializer.LastNotice;
            if (notice != null && !_setupNoticeShown)
            {
                _setupNoticeShown = true;
                MessageBox.Show(this, notice, "Database Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            // Enter in the password box calls this directly: respect the disabled state
            // (database still starting, or a login already running).
            if (!btnLogin.Enabled) return;

            lblStatus.Text = string.Empty;
            lblStatus.ForeColor = Theme.Danger;

            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            // Pre-Database Input Validation
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                lblStatus.Text = "Please enter both username and password.";
                return;
            }

            btnLogin.Enabled = false;
            picLoading.Visible = true;

            try
            {
                User user = await Task.Run(() => AuthenticateUser(username, password));

                if (user != null)
                {
                    CurrentUser = user;
                    FrmMain mainForm = new FrmMain(user);
                    mainForm.Show();
                    this.Hide();
                }
                else
                {
                    lblStatus.Text = "Invalid username or password.";
                    txtPassword.Clear();
                    txtPassword.Focus();
                }
            }
            catch (SqlException ex)
            {
                string friendly = DatabaseHelper.TranslateSqlException(ex);
                lblStatus.Text = friendly;
                MessageBox.Show(friendly, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Login error: " + DatabaseHelper.FriendlyMessage(ex);
                MessageBox.Show("Login error:\n" + DatabaseHelper.FriendlyMessage(ex), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnLogin.Enabled = true;
                picLoading.Visible = false;
            }
        }

        /// <summary>
        /// Connected Access: Uses SqlCommand.ExecuteReader() with SqlParameters to verify user credentials.
        /// </summary>
        private User AuthenticateUser(string username, string password)
        {
            string hash = DatabaseHelper.HashPassword(password);

            string sql = @"SELECT TOP 1 UserId, Username, Role
                           FROM   Users
                           WHERE  LOWER(Username) = LOWER(@user)
                             AND  PasswordHash = @hash;";

            using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
                    cmd.Parameters.Add("@hash", SqlDbType.NVarChar, 100).Value = hash;

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new User(
                                reader.GetInt32(reader.GetOrdinal("UserId")),
                                reader.GetString(reader.GetOrdinal("Username")),
                                reader.GetString(reader.GetOrdinal("Role")));
                        }
                    }
                }
            }
            return null;
        }

        private void txtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) btnLogin_Click(sender, e);
        }

        private void txtUsername_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) txtPassword.Focus();
        }

        private void chkShowPassword_CheckedChanged(object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;
        }

        /// <summary>Ends the current session (called on logout).</summary>
        public static void ClearSession() => CurrentUser = null;

        private void lblTitle_Click(object sender, EventArgs e)
        {
        }
    }
}
