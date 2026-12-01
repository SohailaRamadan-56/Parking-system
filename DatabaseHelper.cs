using Microsoft.Data.SqlClient;
namespace Parking_System
{
    public static class DatabaseHelper
    {
        private static readonly string connectionString =
     @"Server=DESKTOP-E66V7O6\SQLEXPRESS;Database=ParkingDB;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True;";
        public static SqlConnection GetConnection()
        {
            return new SqlConnection(connectionString);
        }
    }
}
