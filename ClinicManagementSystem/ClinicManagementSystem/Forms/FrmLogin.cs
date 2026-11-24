using System;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClinicManagementSystem.Database;
using ClinicManagementSystem.Models;
using Microsoft.Data.Sqlite;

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
                DatabaseHelper.InitializeDatabase();
                lblStatus.Text = string.Empty;
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Database initialization error: " + ex.Message;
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
            catch (Exception ex)
            {
                lblStatus.Text = "Login error: " + ex.Message;
            }
            finally
            {
                btnLogin.Enabled = true;
                picLoading.Visible = false;
            }
        }

        private User AuthenticateUser(string username, string password)
        {
            string hash = DatabaseHelper.HashPassword(password);

            string sql = @"SELECT UserID, Username, Role
                            FROM   Users
                            WHERE  LOWER(Username) = LOWER(@user)
                              AND  PasswordHash = @hash
                              AND  IsActive = 1
                            LIMIT 1;";
            try
            {
                DataTable dt = DatabaseHelper.GetDataTable(sql, cmd =>
                {
                    cmd.Parameters.AddWithValue("@user", username);
                    cmd.Parameters.AddWithValue("@hash", hash);
                });

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    return new User(
                        Convert.ToInt32(row["UserID"]),
                        row["Username"].ToString(),
                        row["Role"].ToString());
                }
                return null;
            }
            catch (Exception ex)
            {
                throw new Exception("Authentication failed: " + ex.Message, ex);
            }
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
