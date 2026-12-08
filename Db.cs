using System.Configuration;

namespace TindaTrack
{
    /// <summary>
    /// Single source of truth for the TindaTrackDB connection string.
    ///
    /// The value comes from the "TindaTrackDB" entry in App.config so a shop
    /// can point the app at another SQL Server instance without recompiling.
    /// The LocalDB default is kept as a fallback for design-time runs.
    /// </summary>
    internal static class Db
    {
        private const string Fallback =
            @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=TindaTrackDB;Integrated Security=True;";

        public static string ConnectionString
        {
            get
            {
                ConnectionStringSettings settings =
                    ConfigurationManager.ConnectionStrings["TindaTrackDB"];

                if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                {
                    return Fallback;
                }

                return settings.ConnectionString;
            }
        }
    }
}
