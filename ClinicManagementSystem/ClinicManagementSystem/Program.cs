using System;
using System.Windows.Forms;
using ClinicManagementSystem.Forms;

namespace ClinicManagementSystem
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // The database is NOT initialized here any more: that probing can take several seconds
            // (LocalDB start-up, retries) and would block the UI thread before any window appears.
            // FrmLogin shows itself at once and runs DatabaseHelper.InitializeDatabase() on a worker
            // thread (await Task.Run), with the Login button disabled until it has finished.
            Application.Run(new FrmLogin());
        }
    }
}
