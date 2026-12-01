using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public partial class TicketsForm : Form
    {
        private const decimal RatePerHour = 50;

        public TicketsForm()
        {
            InitializeComponent();

            ApplyDesign();

            cmdStatus.Items.Clear();
            cmdStatus.Items.AddRange(new object[]
            {
                "All",
                "Active",
                "Completed",
                "Paid",
                "Unpaid"
            });

            cmdStatus.SelectedIndex = 0;

            dtpFrom.Value = DateTime.Today.AddDays(-30);
            dtpTo.Value = DateTime.Today;

            textBox1.TextChanged += (s, e) => LoadTickets();

            cmdStatus.SelectedIndexChanged += (s, e) => LoadTickets();

            dtpFrom.ValueChanged += (s, e) => LoadTickets();
            dtpTo.ValueChanged += (s, e) => LoadTickets();

            Activated += (s, e) => LoadTickets();

            Button btnPay = new Button();
            btnPay.Text = "Pay ticket";
            btnPay.Size = new Size(94, 29);
            btnPay.Location = new Point(871, 45);
            btnPay.BackColor = Color.FromArgb(52, 120, 180);
            btnPay.ForeColor = Color.White;
            btnPay.FlatStyle = FlatStyle.Flat;
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.Cursor = Cursors.Hand;
            btnPay.Click += (s, e) => MarkSelectedTicketAsPaid();
            Controls.Add(btnPay);

            LoadTickets();
        }

        private void ApplyDesign()
        {
            BackColor = Color.FromArgb(241, 244, 249);
            Font = new Font("Segoe UI", 10);

            dgv.BackgroundColor = Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersDefaultCellStyle.BackColor =
                Color.FromArgb(36, 52, 71);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.Font =
                new Font("Segoe UI", 10, FontStyle.Bold);

            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9);
            dgv.DefaultCellStyle.SelectionBackColor =
                Color.FromArgb(220, 235, 250);
            dgv.DefaultCellStyle.SelectionForeColor = Color.Black;

            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;

            btnDelete.BackColor = Color.FromArgb(233, 83, 34);
            btnDelete.ForeColor = Color.White;
            btnDelete.FlatStyle = FlatStyle.Flat;
            btnDelete.FlatAppearance.BorderSize = 0;
            btnDelete.Cursor = Cursors.Hand;
        }

        private void LoadTickets()
        {
            if (dgv.Columns.Count == 0)
                return;

            dgv.Rows.Clear();

            string searchPlate = textBox1.Text.Trim();
            string selectedStatus = cmdStatus.SelectedItem?.ToString() ?? "All";

            DateTime fromDate = dtpFrom.Value.Date;
            DateTime toDate = dtpTo.Value.Date.AddDays(1);

            string query = @"
        SELECT
            t.TicketId,
            v.Plate,
            s.SlotNumber,
            t.EntryTime,
            t.ExitTime,
            t.Fee,
            t.Paid
        FROM Tickets t
        INNER JOIN Vehicles v ON t.VehicleId = v.VehicleId
        INNER JOIN Slots s ON t.SlotId = s.SlotId
        WHERE
            t.EntryTime >= @FromDate
            AND t.EntryTime < @ToDate
            AND (@Search = '' OR v.Plate LIKE @SearchPattern)
            AND
            (
                @Status = 'All'
                OR (@Status = 'Active' AND t.ExitTime IS NULL)
                OR (@Status = 'Completed' AND t.ExitTime IS NOT NULL)
                OR (@Status = 'Paid' AND t.Paid = 1)
                OR (@Status = 'Unpaid' AND t.Paid = 0)
            )
        ORDER BY t.EntryTime DESC";

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@FromDate", fromDate);
                        command.Parameters.AddWithValue("@ToDate", toDate);
                        command.Parameters.AddWithValue("@Search", searchPlate);
                        command.Parameters.AddWithValue("@SearchPattern", "%" + searchPlate + "%");
                        command.Parameters.AddWithValue("@Status", selectedStatus);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime entryTime =
                                    Convert.ToDateTime(reader["EntryTime"]);

                                DateTime? exitTime = reader["ExitTime"] == DBNull.Value
                                    ? null
                                    : Convert.ToDateTime(reader["ExitTime"]);

                                TimeSpan duration = exitTime.HasValue
                                    ? exitTime.Value - entryTime
                                    : DateTime.Now - entryTime;

                                decimal fee;

                                if (exitTime.HasValue)
                                {
                                    fee = Convert.ToDecimal(reader["Fee"]);
                                }
                                else
                                {
                                    double hours = Math.Ceiling(duration.TotalHours);
                                    fee = (decimal)Math.Max(1, hours) * RatePerHour;
                                }

                                string exitText = exitTime.HasValue
                                    ? exitTime.Value.ToString("yyyy-MM-dd hh:mm tt")
                                    : "Active";

                                bool paid = Convert.ToBoolean(reader["Paid"]);

                                dgv.Rows.Add(
                                    reader["TicketId"],
                                    reader["Plate"],
                                    reader["SlotNumber"],
                                    entryTime.ToString("yyyy-MM-dd hh:mm tt"),
                                    exitText,
                                    fee.ToString("0.00"),
                                    paid ? "Paid" : "Unpaid"
                                );
                            }
                        }
                    }
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show("Database error: " + ex.Message, "Database Error");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }

        private void DeleteSelectedTicket()
        {
            if (dgv.CurrentRow == null)
            {
                MessageBox.Show(
                    "Please select a ticket first.",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            object? cellValue = dgv.CurrentRow.Cells["colTicket"].Value;

            if (cellValue == null ||
                !int.TryParse(cellValue.ToString(), out int ticketId))
            {
                MessageBox.Show("Invalid ticket selection.");
                return;
            }

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string checkQuery = @"
                SELECT ExitTime
                FROM Tickets
                WHERE TicketId = @TicketId";

                    using (SqlCommand command = new SqlCommand(checkQuery, connection))
                    {
                        command.Parameters.AddWithValue("@TicketId", ticketId);

                        object? result = command.ExecuteScalar();

                        if (result == null)
                        {
                            MessageBox.Show("Ticket not found.");
                            LoadTickets();
                            return;
                        }

                        if (result == DBNull.Value)
                        {
                            MessageBox.Show(
                                "You cannot delete an active ticket. Process the exit first.",
                                "Warning",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);

                            return;
                        }
                    }

                    DialogResult resultConfirm = MessageBox.Show(
                        "Are you sure you want to delete this ticket?",
                        "Confirm Delete",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);

                    if (resultConfirm != DialogResult.Yes)
                        return;

                    string deleteQuery = @"
                DELETE FROM Tickets
                WHERE TicketId = @TicketId
                AND ExitTime IS NOT NULL";

                    using (SqlCommand command = new SqlCommand(deleteQuery, connection))
                    {
                        command.Parameters.AddWithValue("@TicketId", ticketId);

                        int rowsAffected = command.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show(
                                "Ticket deleted successfully.",
                                "Success",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show("Ticket could not be deleted.");
                        }
                    }
                }

                LoadTickets();
            }
            catch (SqlException ex)
            {
                MessageBox.Show("Database error: " + ex.Message, "Database Error");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }

        private void MarkSelectedTicketAsPaid()
        {
            if (dgv.CurrentRow == null)
            {
                MessageBox.Show(
                    "Please select a ticket first.",
                    "Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            if (!int.TryParse(
                    dgv.CurrentRow.Cells["colTicket"].Value?.ToString(),
                    out int ticketId))
            {
                MessageBox.Show("Invalid ticket selection.");
                return;
            }

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    bool exited;
                    bool alreadyPaid;

                    string checkQuery = @"
                SELECT ExitTime, Paid
                FROM Tickets
                WHERE TicketId = @TicketId";

                    using (SqlCommand check = new SqlCommand(checkQuery, connection))
                    {
                        check.Parameters.AddWithValue("@TicketId", ticketId);

                        using (SqlDataReader reader = check.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                MessageBox.Show("Ticket not found.");
                                LoadTickets();
                                return;
                            }

                            exited = !reader.IsDBNull(0);
                            alreadyPaid = reader.GetBoolean(1);
                        }
                    }

                    if (!exited)
                    {
                        MessageBox.Show(
                            "This ticket is still active. Process the exit first.",
                            "Warning",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);

                        return;
                    }

                    if (alreadyPaid)
                    {
                        MessageBox.Show("This ticket is already paid.");
                        return;
                    }

                    string updateQuery = @"
                UPDATE Tickets
                SET Paid = 1
                WHERE TicketId = @TicketId
                AND ExitTime IS NOT NULL
                AND Paid = 0";

                    using (SqlCommand update = new SqlCommand(updateQuery, connection))
                    {
                        update.Parameters.AddWithValue("@TicketId", ticketId);

                        int rowsAffected = update.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show(
                                "Ticket marked as paid.",
                                "Success",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show("Ticket could not be updated.");
                        }
                    }
                }

                LoadTickets();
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

        private void btnGenerate_Click(object? sender, EventArgs e)
        {
            DeleteSelectedTicket();
        }

        private void dtpFrom_ValueChanged(object? sender, EventArgs e)
        {
            LoadTickets();
        }

        private void dtpTo_ValueChanged(object? sender, EventArgs e)
        {
            LoadTickets();
        }

        private void lblFrom_Click(object? sender, EventArgs e)
        {
        }

        private void lblTo_Click(object? sender, EventArgs e)
        {
        }
    }
}