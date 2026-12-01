using System;
using System.Windows.Forms;

namespace Parking_System
{
    public class DatabaseTest
    {
        public static void TestConnection()
        {
            try
            {
                using (var connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    MessageBox.Show(
                        "Database Connected Successfully!",
                        "Success",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Connection Error");
            }
        }
    }
}