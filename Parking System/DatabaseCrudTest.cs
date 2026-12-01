using System;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public class DatabaseCrudTest
    {
        public static void TestInsert()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string query = @"INSERT INTO Vehicles
                                     (Plate, Owner, Phone, Type)
                                     VALUES
                                     (@Plate, @Owner, @Phone, @Type)";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Plate", "TEST-001");
                        command.Parameters.AddWithValue("@Owner", "Test User");
                        command.Parameters.AddWithValue("@Phone", "01000000000");
                        command.Parameters.AddWithValue("@Type", "Car");

                        int rowsAffected = command.ExecuteNonQuery();

                        MessageBox.Show(
                            rowsAffected + " Vehicle Added Successfully!",
                            "Insert Test"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Insert Error");
            }
        }
        public static void TestUpdate()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string query = @"UPDATE Vehicles
                             SET Owner = @Owner,
                                 Phone = @Phone
                             WHERE Plate = @Plate";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Owner", "Updated User");
                        command.Parameters.AddWithValue("@Phone", "01111111111");
                        command.Parameters.AddWithValue("@Plate", "TEST-001");

                        int rowsAffected = command.ExecuteNonQuery();

                        MessageBox.Show(
                            rowsAffected + " Vehicle Updated Successfully!",
                            "Update Test"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Update Error");
            }
        }
        public static void TestDelete()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string query = @"DELETE FROM Vehicles
                             WHERE Plate = @Plate";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Plate", "TEST-001");

                        int rowsAffected = command.ExecuteNonQuery();

                        MessageBox.Show(
                            rowsAffected + " Vehicle Deleted Successfully!",
                            "Delete Test"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Delete Error");
            }
        }
    }
}