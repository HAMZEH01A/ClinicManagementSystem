using System;
using System.Windows.Forms;

namespace ClinicClient
{
    internal static class Program
    {
        /// <summary>
        /// Optional arguments pre-fill the connection form, handy for opening several terminals:
        ///   ClinicClient.exe --name "Waiting room" --role Display --host 127.0.0.1 --port 5050
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FrmClient(ClientOptions.Parse(args)));
        }
    }

    /// <summary>Start-up values for the connection form (from the command line, or the defaults).</summary>
    internal sealed class ClientOptions
    {
        public string Host = "127.0.0.1";
        public int Port = ClinicShared.ClinicProtocol.DefaultPort;
        public string Name = "Dr. Heba – Room 3";
        public string Role = ClinicShared.TerminalRoles.Doctor;

        public static ClientOptions Parse(string[] args)
        {
            var o = new ClientOptions();
            for (int i = 0; i + 1 < args.Length; i += 2)
            {
                string value = args[i + 1];
                switch (args[i].ToLowerInvariant())
                {
                    case "--host": o.Host = value; break;
                    case "--name": o.Name = value; break;
                    case "--role": o.Role = value; break;
                    case "--port": if (int.TryParse(value, out int p)) o.Port = p; break;
                }
            }
            return o;
        }
    }
}
