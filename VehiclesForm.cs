using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using System.Data;

namespace Parking_System
{
    public partial class VehiclesForm : Form
    {
        private readonly DataSet parkingDataSet = new DataSet("ParkingDS");
        private readonly BindingSource vehiclesBinding = new BindingSource();
        private string selectedPlate = "";

        public VehiclesForm()
        {
            InitializeComponent();

            dgv.AutoGenerateColumns = false;
            colPlate.DataPropertyName = "Plate";
            colOwner.DataPropertyName = "Owner";
            colPhone.DataPropertyName = "Phone";
            colType.DataPropertyName = "Type";

            cmdFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmdFilter.Items.Clear();
            cmdFilter.Items.AddRange(new object[]
            {
                "All", "Car", "Motorbike", "Truck"
            });
            cmdFilter.SelectedIndex = 0;

            cmdType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmdType.Items.Clear();
            cmdType.Items.AddRange(new object[]
            {
                "Car", "Motorbike", "Truck"
            });
            cmdType.SelectedIndex = 0;

            BindControls();

            Load += (s, e) => LoadGrid();
            txtSearch.TextChanged += (s, e) => LoadGrid();
            cmdFilter.SelectedIndexChanged += (s, e) => LoadGrid();

            btnAdd.Click += (s, e) => AddVehicle();
            btnUpdate.Click += (s, e) => UpdateVehicle();
            btnDelete.Click += (s, e) => DeleteVehicle();
            btnClear.Click += (s, e) => ClearFields();

            ApplyDesign();
        }

        private void ApplyDesign()
        {
            this.Text = "Vehicles Management";
            this.BackColor = Color.FromArgb(241, 244, 249);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(1050, 570);
            this.Font = new Font("Segoe UI", 10);

            Label[] labels =
            {
                lblSearch, lblPlate, lblOwner, lblPhone, lblType
            };

            foreach (Label label in labels)
            {
                label.Font = new Font("Segoe UI", 10, FontStyle.Bold);
                label.ForeColor = Color.FromArgb(52, 64, 84);
            }

            lblSearch.Location = new Point(30, 25);
            txtSearch.SetBounds(100, 21, 210, 32);

            cmdFilter.SetBounds(340, 21, 150, 32);

            dgv.SetBounds(30, 80, 600, 440);
            dgv.BackgroundColor = Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.EnableHeadersVisualStyles = false;

            dgv.ColumnHeadersDefaultCellStyle.BackColor =
                Color.FromArgb(36, 52, 71);

            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;

            dgv.ColumnHeadersDefaultCellStyle.Font =
                new Font("Segoe UI", 10, FontStyle.Bold);

            dgv.ColumnHeadersHeight = 40;

            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 10);

            dgv.DefaultCellStyle.SelectionBackColor =
                Color.FromArgb(220, 235, 250);

            dgv.DefaultCellStyle.SelectionForeColor =
                Color.FromArgb(36, 52, 71);

            dgv.RowTemplate.Height = 35;
            dgv.GridColor = Color.FromArgb(225, 230, 237);
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AllowUserToAddRows = false;

            lblPlate.Location = new Point(675, 110);
            txtPlate.SetBounds(770, 105, 220, 32);

            lblOwner.Location = new Point(675, 170);
            txtOwner.SetBounds(770, 165, 220, 32);

            lblPhone.Location = new Point(675, 230);
            txtPhone.SetBounds(770, 225, 220, 32);

            lblType.Location = new Point(675, 290);
            cmdType.SetBounds(770, 285, 220, 32);

            TextBox[] textBoxes =
            {
                txtSearch, txtPlate, txtOwner, txtPhone
            };

            foreach (TextBox box in textBoxes)
            {
                box.Font = new Font("Segoe UI", 10);
                box.BorderStyle = BorderStyle.FixedSingle;
            }

            StyleButton(btnAdd, Color.FromArgb(36, 52, 71));
            StyleButton(btnUpdate, Color.FromArgb(52, 120, 180));
            StyleButton(btnDelete, Color.FromArgb(233, 83, 34));
            StyleButton(btnClear, Color.FromArgb(110, 120, 135));

            btnAdd.SetBounds(675, 360, 145, 42);
            btnUpdate.SetBounds(845, 360, 145, 42);
            btnDelete.SetBounds(675, 425, 145, 42);
            btnClear.SetBounds(845, 425, 145, 42);

            cmdFilter.Font = new Font("Segoe UI", 10);
            cmdType.Font = new Font("Segoe UI", 10);
        }

        private void StyleButton(Button button, Color color)
        {
            button.BackColor = color;
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
        }

        private void LoadGrid()
        {
            string search = txtSearch.Text.Trim();
            string type = cmdFilter.Text;

            string query = @"
        SELECT Plate, Owner, Phone, Type
        FROM Vehicles
        WHERE
            (@Search = ''
            OR Plate LIKE @SearchPattern
            OR Owner LIKE @SearchPattern
            OR Phone LIKE @SearchPattern)
            AND
            (@Type = 'All' OR Type = @Type)";

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                using (SqlDataAdapter adapter = new SqlDataAdapter(query, connection))
                {
                    adapter.SelectCommand.Parameters.AddWithValue("@Search", search);
                    adapter.SelectCommand.Parameters.AddWithValue("@SearchPattern", "%" + search + "%");
                    adapter.SelectCommand.Parameters.AddWithValue("@Type", type);

                    if (parkingDataSet.Tables.Contains("Vehicles"))
                        parkingDataSet.Tables["Vehicles"]!.Clear();

                    adapter.Fill(parkingDataSet, "Vehicles");
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        private void BindControls()
        {
            if (!parkingDataSet.Tables.Contains("Vehicles"))
            {
                DataTable table = parkingDataSet.Tables.Add("Vehicles");
                table.Columns.Add("Plate", typeof(string));
                table.Columns.Add("Owner", typeof(string));
                table.Columns.Add("Phone", typeof(string));
                table.Columns.Add("Type", typeof(string));
            }

            vehiclesBinding.DataSource = parkingDataSet;
            vehiclesBinding.DataMember = "Vehicles";

            dgv.DataSource = vehiclesBinding;

            txtPlate.DataBindings.Add("Text", vehiclesBinding, "Plate", true, DataSourceUpdateMode.Never);
            txtOwner.DataBindings.Add("Text", vehiclesBinding, "Owner", true, DataSourceUpdateMode.Never);
            txtPhone.DataBindings.Add("Text", vehiclesBinding, "Phone", true, DataSourceUpdateMode.Never);
            cmdType.DataBindings.Add("Text", vehiclesBinding, "Type", true, DataSourceUpdateMode.Never);

            vehiclesBinding.CurrentChanged += (s, e) => SyncSelectedPlate();

            dgv.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0)
                    return;

                vehiclesBinding.ResetCurrentItem();
                SyncSelectedPlate();
            };
        }

        private void SyncSelectedPlate()
        {
            selectedPlate = vehiclesBinding.Current is DataRowView row
                ? row["Plate"]?.ToString() ?? ""
                : "";
        }

        private string ValidateVehicle()
        {
            string plate = txtPlate.Text.Trim();

            if (plate.Length < 3 || plate.Length > 10)
                return "Plate must be 3 to 10 characters.";

            if (txtOwner.Text.Trim().Length < 3)
                return "Enter the owner name (3 letters or more).";

            if (!Regex.IsMatch(txtPhone.Text.Trim(), @"^01[0125][0-9]{8}$"))
                return "Phone must be 11 digits, like 01012345678.";

            if (string.IsNullOrWhiteSpace(cmdType.Text))
                return "Please select vehicle type.";

            return "";
        }

        private void AddVehicle()
        {
            string error = ValidateVehicle();

            if (error != "")
            {
                MessageBox.Show(error, "Check the data");
                return;
            }

            string query = @"
        INSERT INTO Vehicles (Plate, Owner, Phone, Type)
        VALUES (@Plate, @Owner, @Phone, @Type)";

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue(
                            "@Plate", txtPlate.Text.Trim().ToUpper());

                        command.Parameters.AddWithValue(
                            "@Owner", txtOwner.Text.Trim());

                        command.Parameters.AddWithValue(
                            "@Phone", txtPhone.Text.Trim());

                        command.Parameters.AddWithValue(
                            "@Type", cmdType.Text);

                        int rowsAffected = command.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("Vehicle saved successfully!");

                            LoadGrid();
                            ClearFields();
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2627 || ex.Number == 2601)
                {
                    MessageBox.Show(
                        "A vehicle with this plate already exists.",
                        "Duplicate");
                }
                else
                {
                    MessageBox.Show(ex.Message, "Database Error");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        private void UpdateVehicle()
        {
            if (selectedPlate == "")
            {
                MessageBox.Show("Select a vehicle from the list first.");
                return;
            }

            string error = ValidateVehicle();

            if (error != "")
            {
                MessageBox.Show(error, "Check the data");
                return;
            }

            string newPlate = txtPlate.Text.Trim().ToUpper();

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string checkQuery = @"
                SELECT COUNT(*)
                FROM Vehicles
                WHERE Plate = @NewPlate
                AND Plate <> @OldPlate";

                    using (SqlCommand checkCommand =
                           new SqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@NewPlate", newPlate);
                        checkCommand.Parameters.AddWithValue("@OldPlate", selectedPlate);

                        int count = (int)checkCommand.ExecuteScalar();

                        if (count > 0)
                        {
                            MessageBox.Show(
                                "Another vehicle already has this plate.",
                                "Duplicate");

                            return;
                        }
                    }

                    if (newPlate != selectedPlate)
                    {
                        string historyQuery = @"
                    SELECT COUNT(*)
                    FROM Tickets t
                    INNER JOIN Vehicles v
                    ON t.VehicleId = v.VehicleId
                    WHERE v.Plate = @Plate";

                        using (SqlCommand historyCommand =
                               new SqlCommand(historyQuery, connection))
                        {
                            historyCommand.Parameters.AddWithValue("@Plate", selectedPlate);

                            int historyCount = (int)historyCommand.ExecuteScalar();

                            if (historyCount > 0)
                            {
                                MessageBox.Show(
                                    "Cannot change the plate because this vehicle has parking history.");

                                return;
                            }
                        }
                    }

                    string updateQuery = @"
                UPDATE Vehicles
                SET Plate = @NewPlate,
                    Owner = @Owner,
                    Phone = @Phone,
                    Type = @Type
                WHERE Plate = @OldPlate";

                    using (SqlCommand command =
                           new SqlCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@NewPlate", newPlate);
                        command.Parameters.AddWithValue("@Owner", txtOwner.Text.Trim());
                        command.Parameters.AddWithValue("@Phone", txtPhone.Text.Trim());
                        command.Parameters.AddWithValue("@Type", cmdType.Text);
                        command.Parameters.AddWithValue("@OldPlate", selectedPlate);

                        int rowsAffected = command.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("Vehicle updated successfully!");

                            LoadGrid();
                            ClearFields();
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        private void DeleteVehicle()
        {
            if (selectedPlate == "")
            {
                MessageBox.Show("Select a vehicle from the list first.");
                return;
            }

            DialogResult result = MessageBox.Show(
                "Delete vehicle " + selectedPlate + "?",
                "Confirm",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string checkQuery = @"
                SELECT COUNT(*)
                FROM Tickets t
                INNER JOIN Vehicles v
                ON t.VehicleId = v.VehicleId
                WHERE v.Plate = @Plate";

                    using (SqlCommand checkCommand =
                           new SqlCommand(checkQuery, connection))
                    {
                        checkCommand.Parameters.AddWithValue("@Plate", selectedPlate);

                        int count = (int)checkCommand.ExecuteScalar();

                        if (count > 0)
                        {
                            MessageBox.Show(
                                "This vehicle has parking history, so it can't be deleted.");

                            return;
                        }
                    }

                    string deleteQuery = @"
                DELETE FROM Vehicles
                WHERE Plate = @Plate";

                    using (SqlCommand command =
                           new SqlCommand(deleteQuery, connection))
                    {
                        command.Parameters.AddWithValue("@Plate", selectedPlate);

                        int rowsAffected = command.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("Vehicle deleted successfully!");

                            LoadGrid();
                            ClearFields();
                        }
                        else
                        {
                            MessageBox.Show("Vehicle was not found.");
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error");
            }
        }

        private void ClearFields()
        {
            selectedPlate = "";

            txtPlate.Clear();
            txtOwner.Clear();
            txtPhone.Clear();

            cmdType.SelectedIndex = 0;

            dgv.ClearSelection();
        }
    }
}