using System.Data;
using Microsoft.Data.SqlClient;

namespace Project.Data
{
    public static class DatabaseHelper
    {
        private static readonly string ConnectionString = 
            "Server=DESKTOP-44MO1B2\\SQLEXPRESS;Database=RealEstateDB;Integrated Security=true;TrustServerCertificate=true;";

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(ConnectionString);
        }

        public static bool TestConnection()
        {
            try
            {
                using var connection = GetConnection();
                connection.Open();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Database connection error: {ex.Message}");
                return false;
            }
        }

        public static string GetConnectionError()
        {
            try
            {
                using var connection = GetConnection();
                connection.Open();
                return string.Empty;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}

