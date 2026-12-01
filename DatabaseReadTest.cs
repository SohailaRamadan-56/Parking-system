using System;
using System.Data;
using System.Text;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public class DatabaseReadTest
    {
        public static void TestReadData()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    // First: Read all vehicles using SqlDataReader
                    string query = "SELECT Plate, Owner, Phone, Type FROM Vehicles";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        StringBuilder result = new StringBuilder();

                        while (reader.Read())
                        {
                            result.AppendLine(
                                "Plate: " + reader["Plate"] +
                                " | Owner: " + reader["Owner"] +
                                " | Phone: " + reader["Phone"] +
                                " | Type: " + reader["Type"]
                            );
                        }

                        MessageBox.Show(
                            result.ToString(),
                            "Vehicles Data"
                        );
                    }

                    // Second: Count vehicles using ExecuteScalar
                    string countQuery = "SELECT COUNT(*) FROM Vehicles";

                    using (SqlCommand countCommand =
                           new SqlCommand(countQuery, connection))
                    {
                        int count = (int)countCommand.ExecuteScalar();

                        MessageBox.Show(
                            "Total Vehicles: " + count,
                            "Vehicles Count"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Reading Error");
            }
        }
        public static void TestDataTable()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    string query = "SELECT * FROM Vehicles";

                    using (SqlDataAdapter adapter = new SqlDataAdapter(query, connection))
                    {
                        DataTable table = new DataTable();

                        adapter.Fill(table);

                        MessageBox.Show(
                            "Rows Loaded: " + table.Rows.Count +
                            "\nColumns: " + table.Columns.Count,
                            "DataTable Test"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "DataTable Error");
            }
        }
        public static void TestDataSet()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    string query = "SELECT * FROM Vehicles";

                    using (SqlDataAdapter adapter = new SqlDataAdapter(query, connection))
                    {
                        DataSet dataSet = new DataSet();

                        adapter.Fill(dataSet, "Vehicles");

                        DataTable table = dataSet.Tables["Vehicles"]!;

                        MessageBox.Show(
                            "Tables: " + dataSet.Tables.Count +
                            "\nVehicles Rows: " + table.Rows.Count,
                            "DataSet Test"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "DataSet Error");
            }
        }
        public static void TestDataBinding()
        {
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    string query = "SELECT * FROM Vehicles";

                    using (SqlDataAdapter adapter = new SqlDataAdapter(query, connection))
                    {
                        DataTable table = new DataTable();

                        adapter.Fill(table);

                        Form form = new Form();
                        form.Text = "Vehicles From Database";
                        form.Size = new System.Drawing.Size(800, 450);
                        form.StartPosition = FormStartPosition.CenterScreen;

                        DataGridView grid = new DataGridView();
                        grid.Dock = DockStyle.Fill;
                        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                        grid.ReadOnly = true;
                        grid.AllowUserToAddRows = false;

                        BindingSource bindingSource = new BindingSource();
                        bindingSource.DataSource = table;

                        grid.DataSource = bindingSource;

                        form.Controls.Add(grid);

                        form.ShowDialog();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Data Binding Error");
            }
        }
    }
}