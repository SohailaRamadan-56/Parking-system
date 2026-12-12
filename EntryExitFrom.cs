using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public partial class EntryExitFrom : Form
    {
        private const decimal RatePerHour = 50;
        public EntryExitFrom()
        {
            InitializeComponent();
            comboBox1.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox2.DropDownStyle = ComboBoxStyle.DropDownList;

            btnEntry.Click += (s, e) => RegisterEntry();
            btnExit.Click += (s, e) => ProcessExit();

            Load += (s, e) => RefreshData();
            Activated += (s, e) => RefreshData();

            ApplyDesign();
        }

        private void ApplyDesign()
        {
            this.Text = "Vehicle Entry and Exit";
            this.BackColor = Color.FromArgb(241, 244, 249);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(1050, 600);
            this.Font = new Font("Segoe UI", 10);

            grpEntry.BackColor = Color.White;
            grpEntry.ForeColor = Color.FromArgb(36, 52, 71);
            grpEntry.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            grpEntry.SetBounds(30, 25, 990, 145);

            grpExit.BackColor = Color.White;
            grpExit.ForeColor = Color.FromArgb(36, 52, 71);
            grpExit.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            grpExit.SetBounds(30, 190, 990, 100);

            lblVehicle.SetBounds(30, 45, 100, 30);
            comboBox1.SetBounds(140, 42, 230, 32);

            lblSlot.SetBounds(410, 45, 100, 30);
            comboBox2.SetBounds(520, 42, 200, 32);

            btnEntry.SetBounds(760, 40, 180, 42);

            btnExit.SetBounds(30, 35, 300, 42);

            lblRate.SetBounds(380, 40, 250, 35);
            lblRate.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            lblRate.ForeColor = Color.FromArgb(36, 52, 71);

            StyleButton(btnEntry, Color.FromArgb(36, 52, 71));
            StyleButton(btnExit, Color.FromArgb(233, 83, 34));

            comboBox1.Font = new Font("Segoe UI", 10);
            comboBox2.Font = new Font("Segoe UI", 10);

            dgv.SetBounds(30, 320, 990, 240);

            dgv.BackgroundColor = Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.EnableHeadersVisualStyles = false;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;

            dgv.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;

            dgv.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            dgv.ColumnHeadersDefaultCellStyle.BackColor =
                Color.FromArgb(36, 52, 71);

            dgv.ColumnHeadersDefaultCellStyle.ForeColor =
                Color.White;

            dgv.ColumnHeadersDefaultCellStyle.Font =
                new Font("Segoe UI", 10, FontStyle.Bold);

            dgv.ColumnHeadersHeight = 40;

            dgv.DefaultCellStyle.Font =
                new Font("Segoe UI", 9);

            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(220, 235, 250);
            dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(36, 52, 71);
            dgv.RowTemplate.Height = 35;
            dgv.GridColor = Color.FromArgb(225, 230, 237);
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
        private void RefreshData()
        {
            LoadVehicles();
            LoadFreeSlots();
            LoadActiveTickets();
        }

        private void LoadVehicles()
        {
            comboBox1.Items.Clear();

            try
            {
                string query = "SELECT Plate FROM Vehicles ORDER BY Plate";

                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                comboBox1.Items.Add(reader["Plate"].ToString());
                            }
                        }
                    }
                }

                if (comboBox1.Items.Count > 0)
                    comboBox1.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }
        private void LoadFreeSlots()
        {
            comboBox2.Items.Clear();

            try
            {
                string query = @"
            SELECT SlotNumber
            FROM Slots
            WHERE Status = 'Free'
            ORDER BY SlotNumber";

                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                comboBox2.Items.Add(reader["SlotNumber"].ToString());
                            }
                        }
                    }
                }

                if (comboBox2.Items.Count > 0)
                    comboBox2.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }
        private void RegisterEntry()
        {
            if (comboBox1.SelectedItem == null)
            {
                MessageBox.Show("Please select a vehicle.");
                return;
            }

            if (comboBox2.SelectedItem == null)
            {
                MessageBox.Show("No free parking slots available.");
                return;
            }

            string plate = comboBox1.SelectedItem.ToString()!;
            string slotNumber = comboBox2.SelectedItem.ToString()!;

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            string vehicleQuery = @"
                        SELECT VehicleId
                        FROM Vehicles
                        WHERE Plate = @Plate";

                            int vehicleId;

                            using (SqlCommand command = new SqlCommand(vehicleQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@Plate", plate);

                                object? result = command.ExecuteScalar();

                                if (result == null)
                                {
                                    MessageBox.Show("Vehicle not found.");
                                    transaction.Rollback();
                                    return;
                                }

                                vehicleId = Convert.ToInt32(result);
                            }

                            string activeQuery = @"
                        SELECT COUNT(*)
                        FROM Tickets
                        WHERE VehicleId = @VehicleId
                        AND ExitTime IS NULL";

                            using (SqlCommand command = new SqlCommand(activeQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@VehicleId", vehicleId);

                                int count = Convert.ToInt32(command.ExecuteScalar());

                                if (count > 0)
                                {
                                    MessageBox.Show("This vehicle is already inside the parking.");
                                    transaction.Rollback();
                                    return;
                                }
                            }

                            string slotQuery = @"
                        SELECT SlotId
                        FROM Slots
                        WHERE SlotNumber = @SlotNumber
                        AND Status = 'Free'";

                            int slotId;

                            using (SqlCommand command = new SqlCommand(slotQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@SlotNumber", slotNumber);

                                object? result = command.ExecuteScalar();

                                if (result == null)
                                {
                                    MessageBox.Show("This slot is no longer available.");
                                    transaction.Rollback();
                                    RefreshData();
                                    return;
                                }

                                slotId = Convert.ToInt32(result);
                            }

                            string insertQuery = @"
                        INSERT INTO Tickets
                        (VehicleId, SlotId, EntryTime, Fee, Paid)
                        VALUES
                        (@VehicleId, @SlotId, @EntryTime, 0, 0)";

                            using (SqlCommand command = new SqlCommand(insertQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@VehicleId", vehicleId);
                                command.Parameters.AddWithValue("@SlotId", slotId);
                                command.Parameters.AddWithValue("@EntryTime", DateTime.Now);

                                command.ExecuteNonQuery();
                            }

                            string updateSlotQuery = @"
                        UPDATE Slots
                        SET Status = 'Occupied'
                        WHERE SlotId = @SlotId AND Status = 'Free'";

                            using (SqlCommand command = new SqlCommand(updateSlotQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@SlotId", slotId);

                                if (command.ExecuteNonQuery() == 0)
                                    throw new InvalidOperationException("This slot is no longer available.");
                            }

                            transaction.Commit();

                            MessageBox.Show(
                                "Vehicle entry registered successfully!",
                                "Success",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information
                            );

                            RefreshData();
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            MessageBox.Show(ex.Message, "Entry Error");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }
        private void LoadActiveTickets()
        {
            dgv.Rows.Clear();

            try
            {
                string query = @"
            SELECT
                t.TicketId,
                v.Plate,
                s.SlotNumber,
                t.EntryTime
            FROM Tickets t
            INNER JOIN Vehicles v
                ON t.VehicleId = v.VehicleId
            INNER JOIN Slots s
                ON t.SlotId = s.SlotId
            WHERE t.ExitTime IS NULL
            ORDER BY t.EntryTime";

                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime entryTime = Convert.ToDateTime(reader["EntryTime"]);

                                TimeSpan duration = DateTime.Now - entryTime;

                                decimal fee = Math.Ceiling(
                                    (decimal)duration.TotalHours) * RatePerHour;

                                dgv.Rows.Add(
                                    reader["TicketId"],
                                    reader["Plate"],
                                    reader["SlotNumber"],
                                    entryTime.ToString("g"),
                                    FormatDuration(duration),
                                    fee.ToString("0.00") + " EGP"
                                );
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }
        private string FormatDuration(TimeSpan duration)
        {
            int totalHours = (int)duration.TotalHours;

            return totalHours + "h " +
                   duration.Minutes + "m";
        }
        private void ProcessExit()
        {
            if (dgv.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a vehicle from the table.");
                return;
            }

            int ticketId = Convert.ToInt32(
                dgv.SelectedRows[0].Cells[0].Value
            );

            int slotId;
            DateTime entryTime;

            // First: Get ticket information
            try
            {
                string query = @"
            SELECT SlotId, EntryTime
            FROM Tickets
            WHERE TicketId = @TicketId
            AND ExitTime IS NULL";

                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@TicketId", ticketId);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                MessageBox.Show("Active ticket not found.");
                                RefreshData();
                                return;
                            }

                            slotId = Convert.ToInt32(reader["SlotId"]);
                            entryTime = Convert.ToDateTime(reader["EntryTime"]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
                return;
            }

            // Second: Calculate fee
            DateTime exitTime = DateTime.Now;
            TimeSpan duration = exitTime - entryTime;

            decimal finalFee =
                Math.Ceiling((decimal)duration.TotalHours) * RatePerHour;

            DialogResult result = MessageBox.Show(
                $"Duration: {FormatDuration(duration)}\n" +
                $"Total Fee: {finalFee:0.00} EGP\n\n" +
                "Confirm vehicle exit?",
                "Exit Confirmation",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
                return;

            // Third: Update ticket and slot using transaction
            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            string updateTicketQuery = @"
                        UPDATE Tickets
                        SET ExitTime = @ExitTime,
                            Fee = @Fee
                        WHERE TicketId = @TicketId
                        AND ExitTime IS NULL";

                            using (SqlCommand command = new SqlCommand(
                                updateTicketQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@ExitTime", exitTime);
                                command.Parameters.AddWithValue("@Fee", finalFee);
                                command.Parameters.AddWithValue("@TicketId", ticketId);

                                int rowsAffected = command.ExecuteNonQuery();

                                if (rowsAffected == 0)
                                {
                                    throw new Exception("This ticket is no longer active.");
                                }
                            }

                            string updateSlotQuery = @"
                        UPDATE Slots
                        SET Status = 'Free'
                        WHERE SlotId = @SlotId";

                            using (SqlCommand command = new SqlCommand(
                                updateSlotQuery, connection, transaction))
                            {
                                command.Parameters.AddWithValue("@SlotId", slotId);
                                command.ExecuteNonQuery();
                            }

                            transaction.Commit();

                            MessageBox.Show(
                                $"Vehicle exited successfully!\nTotal Fee: {finalFee:0.00} EGP",
                                "Success",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information
                            );

                            RefreshData();
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            MessageBox.Show(ex.Message, "Exit Error");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }
        private void lblRate_Click(object? sender, EventArgs e)
        {
        }

    }
}