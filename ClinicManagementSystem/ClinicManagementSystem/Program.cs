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

            // Automatically detects the active SQL Server instance, creates ClinicManagementDB,
            // and seeds Egyptian records. If no engine is running, displays clear setup guidance.
            DatabaseInitializer.Initialize();

            Application.Run(new FrmLogin());
        }
    }
}
