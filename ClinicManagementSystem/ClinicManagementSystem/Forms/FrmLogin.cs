using System;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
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
        }

        private void FrmLogin_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;

            lblDemoHint.Text = "Test accounts" + Environment.NewLine +
                               "Admin: admin / admin123   |   Receptionist: receptionist / rec123" + Environment.NewLine +
                               "Doctor: doctor / doc123";

            try
            {
                bool initialized = DatabaseHelper.InitializeDatabase();
                if (initialized)
                {
                    lblStatus.Text = string.Empty;
                }
                else
                {
                    lblStatus.Text = "SQL Server not active. Please ensure SQL Server is running.";
                    lblStatus.ForeColor = Color.DarkOrange;
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Database notice: " + DatabaseHelper.FriendlyMessage(ex);
                lblStatus.ForeColor = Color.DarkOrange;
            }

            txtUsername.Focus();
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            lblStatus.Text = string.Empty;
            lblStatus.ForeColor = Color.Red;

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
