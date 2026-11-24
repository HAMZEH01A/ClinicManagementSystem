namespace ClinicManagementSystem.Forms
{
    partial class FrmLogin
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            pnlBackground = new System.Windows.Forms.Panel();
            pnlCard = new System.Windows.Forms.Panel();
            lblTitle = new System.Windows.Forms.Label();
            lblSubtitle = new System.Windows.Forms.Label();
            lblUser = new System.Windows.Forms.Label();
            txtUsername = new System.Windows.Forms.TextBox();
            lblPass = new System.Windows.Forms.Label();
            txtPassword = new System.Windows.Forms.TextBox();
            chkShowPassword = new System.Windows.Forms.CheckBox();
            lblDemoHint = new System.Windows.Forms.Label();
            btnLogin = new System.Windows.Forms.Button();
            lblStatus = new System.Windows.Forms.Label();
            picLoading = new System.Windows.Forms.PictureBox();
            lblVersion = new System.Windows.Forms.Label();
            pnlBackground.SuspendLayout();
            pnlCard.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picLoading).BeginInit();
            SuspendLayout();
            // 
            // pnlBackground
            // 
            pnlBackground.BackColor = System.Drawing.Color.FromArgb(15, 118, 110);
            pnlBackground.Controls.Add(pnlCard);
            pnlBackground.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlBackground.Location = new System.Drawing.Point(0, 0);
            pnlBackground.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            pnlBackground.Name = "pnlBackground";
            pnlBackground.Size = new System.Drawing.Size(627, 885);
            pnlBackground.TabIndex = 0;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = System.Drawing.Color.White;
            pnlCard.Controls.Add(lblTitle);
            pnlCard.Controls.Add(lblSubtitle);
            pnlCard.Controls.Add(lblUser);
            pnlCard.Controls.Add(txtUsername);
            pnlCard.Controls.Add(lblPass);
            pnlCard.Controls.Add(txtPassword);
            pnlCard.Controls.Add(chkShowPassword);
            pnlCard.Controls.Add(lblDemoHint);
            pnlCard.Controls.Add(btnLogin);
            pnlCard.Controls.Add(lblStatus);
            pnlCard.Controls.Add(picLoading);
            pnlCard.Controls.Add(lblVersion);
            pnlCard.Location = new System.Drawing.Point(60, 69);
            pnlCard.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new System.Drawing.Size(507, 746);
            pnlCard.TabIndex = 0;
            // 
            // lblTitle
            // 
            lblTitle.Font = new System.Drawing.Font("Segoe UI", 16F, System.Drawing.FontStyle.Bold);
            lblTitle.ForeColor = System.Drawing.Color.FromArgb(15, 118, 110);
            lblTitle.Location = new System.Drawing.Point(0, 37);
            lblTitle.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new System.Drawing.Size(507, 55);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "Doctor Appointment System";
            lblTitle.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            lblTitle.Click += lblTitle_Click;
            // 
            // lblSubtitle
            // 
            lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
            lblSubtitle.ForeColor = System.Drawing.Color.Gray;
            lblSubtitle.Location = new System.Drawing.Point(0, 95);
            lblSubtitle.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblSubtitle.Name = "lblSubtitle";
            lblSubtitle.Size = new System.Drawing.Size(507, 31);
            lblSubtitle.TabIndex = 1;
            lblSubtitle.Text = "Sign in to your account";
            lblSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lblUser
            // 
            lblUser.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblUser.ForeColor = System.Drawing.Color.FromArgb(60, 60, 60);
            lblUser.Location = new System.Drawing.Point(53, 148);
            lblUser.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblUser.Name = "lblUser";
            lblUser.Size = new System.Drawing.Size(400, 31);
            lblUser.TabIndex = 2;
            lblUser.Text = "Username";
            // 
            // txtUsername
            // 
            txtUsername.Font = new System.Drawing.Font("Segoe UI", 10F);
            txtUsername.Location = new System.Drawing.Point(53, 182);
            txtUsername.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new System.Drawing.Size(399, 30);
            txtUsername.TabIndex = 0;
            txtUsername.KeyDown += txtUsername_KeyDown;
            // 
            // lblPass
            // 
            lblPass.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblPass.ForeColor = System.Drawing.Color.FromArgb(60, 60, 60);
            lblPass.Location = new System.Drawing.Point(53, 240);
            lblPass.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblPass.Name = "lblPass";
            lblPass.Size = new System.Drawing.Size(400, 31);
            lblPass.TabIndex = 3;
            lblPass.Text = "Password";
            // 
            // txtPassword
            // 
            txtPassword.Font = new System.Drawing.Font("Segoe UI", 10F);
            txtPassword.Location = new System.Drawing.Point(53, 274);
            txtPassword.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            txtPassword.Name = "txtPassword";
            txtPassword.Size = new System.Drawing.Size(399, 30);
            txtPassword.TabIndex = 1;
            txtPassword.UseSystemPasswordChar = true;
            txtPassword.KeyDown += txtPassword_KeyDown;
            // 
            // chkShowPassword
            // 
            chkShowPassword.AutoSize = true;
            chkShowPassword.Font = new System.Drawing.Font("Segoe UI", 8F);
            chkShowPassword.ForeColor = System.Drawing.Color.Gray;
            chkShowPassword.Location = new System.Drawing.Point(53, 323);
            chkShowPassword.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            chkShowPassword.Name = "chkShowPassword";
            chkShowPassword.Size = new System.Drawing.Size(126, 23);
            chkShowPassword.TabIndex = 2;
            chkShowPassword.Text = "Show password";
            chkShowPassword.CheckedChanged += chkShowPassword_CheckedChanged;
            // 
            // lblDemoHint
            // 
            lblDemoHint.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Italic);
            lblDemoHint.ForeColor = System.Drawing.Color.FromArgb(15, 118, 110);
            lblDemoHint.Location = new System.Drawing.Point(53, 545);
            lblDemoHint.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblDemoHint.Name = "lblDemoHint";
            lblDemoHint.Size = new System.Drawing.Size(400, 75);
            lblDemoHint.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            lblDemoHint.TabIndex = 4;
            lblDemoHint.Text = "Test accounts";
            // 
            // btnLogin
            // 
            btnLogin.BackColor = System.Drawing.Color.FromArgb(15, 118, 110);
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnLogin.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            btnLogin.ForeColor = System.Drawing.Color.White;
            btnLogin.Location = new System.Drawing.Point(53, 394);
            btnLogin.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            btnLogin.Name = "btnLogin";
            btnLogin.Size = new System.Drawing.Size(400, 65);
            btnLogin.TabIndex = 3;
            btnLogin.Text = "Sign In";
            btnLogin.UseVisualStyleBackColor = false;
            btnLogin.Click += btnLogin_Click;
            // 
            // lblStatus
            // 
            lblStatus.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            lblStatus.ForeColor = System.Drawing.Color.Red;
            lblStatus.Location = new System.Drawing.Point(40, 474);
            lblStatus.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new System.Drawing.Size(427, 60);
            lblStatus.TabIndex = 5;
            lblStatus.TextAlign = System.Drawing.ContentAlignment.TopCenter;
            // 
            // picLoading
            // 
            picLoading.Location = new System.Drawing.Point(233, 628);
            picLoading.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            picLoading.Name = "picLoading";
            picLoading.Size = new System.Drawing.Size(35, 40);
            picLoading.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            picLoading.TabIndex = 6;
            picLoading.TabStop = false;
            picLoading.Visible = false;
            // 
            // lblVersion
            // 
            lblVersion.Font = new System.Drawing.Font("Segoe UI", 8F);
            lblVersion.ForeColor = System.Drawing.Color.DarkGray;
            lblVersion.Location = new System.Drawing.Point(0, 689);
            lblVersion.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            lblVersion.Name = "lblVersion";
            lblVersion.Size = new System.Drawing.Size(507, 31);
            lblVersion.TabIndex = 7;
            lblVersion.Text = "v1.0 - CS312";
            lblVersion.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // FrmLogin
            // 
            AcceptButton = btnLogin;
            AutoScaleDimensions = new System.Drawing.SizeF(8F, 20F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(627, 885);
            Controls.Add(pnlBackground);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            MaximizeBox = false;
            Name = "FrmLogin";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "Doctor Appointment System - Login";
            Load += FrmLogin_Load;
            pnlBackground.ResumeLayout(false);
            pnlCard.ResumeLayout(false);
            pnlCard.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)picLoading).EndInit();
            ResumeLayout(false);
        }

        private System.Windows.Forms.Panel      pnlBackground;
        private System.Windows.Forms.Panel      pnlCard;
        private System.Windows.Forms.Label      lblTitle;
        private System.Windows.Forms.Label      lblSubtitle;
        private System.Windows.Forms.Label      lblUser;
        private System.Windows.Forms.TextBox    txtUsername;
        private System.Windows.Forms.Label      lblPass;
        private System.Windows.Forms.TextBox    txtPassword;
        private System.Windows.Forms.CheckBox   chkShowPassword;
        private System.Windows.Forms.Label      lblDemoHint;
        private System.Windows.Forms.Button     btnLogin;
        private System.Windows.Forms.Label      lblStatus;
        private System.Windows.Forms.PictureBox picLoading;
        private System.Windows.Forms.Label      lblVersion;
    }
}
