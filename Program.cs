using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TindaTrack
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

            // Bring an older TindaTrackDB up to the current schema before any
            // screen reads Products, Customers or CreditLedger.
            try
            {
                DatabaseSchema.Ensure();
            }
            catch (SchemaUpgradeException ex)
            {
                ThemedDialog.Error(
                    null,
                    "TindaTrack could not start",
                    ex.Message);

                return;
            }

            Application.Run(new LoginForm());
        }
    }
}
