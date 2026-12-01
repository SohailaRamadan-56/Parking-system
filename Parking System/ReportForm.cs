using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public partial class ReportForm : Form
    {
        public ReportForm()
        {
            InitializeComponent();

            dtpFrom.Value = DateTime.Today.AddDays(-30);
            dtpTo.Value = DateTime.Today;

            pnlChart1.Paint += PnlChart1_Paint;
            pnlChart2.Paint += PnlChart2_Paint;

            Activated += (s, e) => GenerateReport();
        }

        private void Form7_Load(object? sender, EventArgs e)
        {
            ApplyDesign();
            GenerateReport();
        }

        private void ApplyDesign()
        {
            this.Text = "Parking Reports";
            this.BackColor = Color.FromArgb(241, 244, 249);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Segoe UI", 10);

            Label[] labels =
            {
                lblFrom, lblTo, lblRevenue,
                lblAverage, lblOccupancy
            };

            foreach (Label label in labels)
            {
                label.Font = new Font("Segoe UI", 10, FontStyle.Bold);
                label.ForeColor = Color.FromArgb(36, 52, 71);
            }


            dtpFrom.Font = new Font("Segoe UI", 10);
            dtpTo.Font = new Font("Segoe UI", 10);


            lblNumRevenue.Font =new Font("Segoe UI", 16, FontStyle.Bold);
            lblNumCars.Font =new Font("Segoe UI", 16, FontStyle.Bold);
            lblAverageStay.Font = new Font("Segoe UI", 16, FontStyle.Bold);
            lblOccupancynow.Font = new Font("Segoe UI", 16, FontStyle.Bold);

            lblNumRevenue.ForeColor = Color.FromArgb(36, 52, 71);
            lblNumCars.ForeColor = Color.FromArgb(36, 52, 71);
            lblAverageStay.ForeColor = Color.FromArgb(36, 52, 71);
            lblOccupancynow.ForeColor = Color.FromArgb(36, 52, 71);

            StyleButton(btnGenerate, Color.FromArgb(36, 52, 71));
            StyleButton(btnExport, Color.FromArgb(52, 120, 180));

            dgvReports.BackgroundColor = Color.White;
            dgvReports.BorderStyle = BorderStyle.None;
            dgvReports.EnableHeadersVisualStyles = false;
            dgvReports.RowHeadersVisible = false;
            dgvReports.AllowUserToAddRows = false;
            dgvReports.ReadOnly = true;
            dgvReports.SelectionMode =  DataGridViewSelectionMode.FullRowSelect;

            dgvReports.AutoSizeColumnsMode =DataGridViewAutoSizeColumnsMode.Fill;
            dgvReports.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(36, 52, 71);
            dgvReports.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;

            dgvReports.ColumnHeadersDefaultCellStyle.Font =new Font("Segoe UI", 9, FontStyle.Bold);

            dgvReports.ColumnHeadersHeight = 38;

            dgvReports.DefaultCellStyle.Font =new Font("Segoe UI", 9);

            dgvReports.DefaultCellStyle.SelectionBackColor =Color.FromArgb(220, 235, 250);

            dgvReports.DefaultCellStyle.SelectionForeColor = Color.FromArgb(36, 52, 71);

            dgvReports.RowTemplate.Height = 32;
            dgvReports.GridColor = Color.FromArgb(225, 230, 237);

            pnlChart1.BackColor = Color.White;
            pnlChart2.BackColor = Color.White;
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

        private void btnGenerate_Click(object? sender, EventArgs e)
        {
            GenerateReport();
        }

        private void GenerateReport()
        {
            DateTime fromDate = dtpFrom.Value.Date;
            DateTime toDate = dtpTo.Value.Date.AddDays(1);

            if (fromDate >= toDate)
            {
                MessageBox.Show(
                    "The From date must be before or equal to the To date.",
                    "Invalid Date Range",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    string reportQuery = @"
                SELECT
                    COUNT(CASE WHEN ExitTime IS NOT NULL THEN 1 END) AS ExitedCars,
                    ISNULL(SUM(CASE WHEN ExitTime IS NOT NULL THEN Fee ELSE 0 END), 0) AS TotalRevenue,
                    ISNULL(
                        AVG(
                            CASE
                                WHEN ExitTime IS NOT NULL
                                THEN CAST(DATEDIFF(MINUTE, EntryTime, ExitTime) AS FLOAT) / 60
                            END
                        ), 0
                    ) AS AverageHours
                FROM Tickets
                WHERE EntryTime >= @FromDate
                AND EntryTime < @ToDate";

                    decimal totalRevenue;
                    int exitedCars;
                    double averageHours;

                    using (SqlCommand command = new SqlCommand(reportQuery, connection))
                    {
                        command.Parameters.AddWithValue("@FromDate", fromDate);
                        command.Parameters.AddWithValue("@ToDate", toDate);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            reader.Read();

                            exitedCars = Convert.ToInt32(reader["ExitedCars"]);
                            totalRevenue = Convert.ToDecimal(reader["TotalRevenue"]);
                            averageHours = Convert.ToDouble(reader["AverageHours"]);
                        }
                    }

                    string slotsQuery = @"
                SELECT
                    COUNT(*) AS TotalSlots,
                    SUM(CASE WHEN Status = 'Occupied' THEN 1 ELSE 0 END) AS OccupiedSlots
                FROM Slots";

                    int totalSlots;
                    int occupiedSlots;

                    using (SqlCommand command = new SqlCommand(slotsQuery, connection))
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        reader.Read();

                        totalSlots = Convert.ToInt32(reader["TotalSlots"]);
                        occupiedSlots = Convert.ToInt32(reader["OccupiedSlots"]);
                    }

                    int averageWholeHours = (int)averageHours;
                    int averageMinutes = (int)((averageHours - averageWholeHours) * 60);

                    double occupancyPercentage = totalSlots > 0
                        ? (double)occupiedSlots / totalSlots * 100
                        : 0;

                    lblNumRevenue.Text = totalRevenue.ToString("0.00") + " EGP";
                    lblNumCars.Text = exitedCars.ToString();
                    lblAverageStay.Text = averageWholeHours + "h " + averageMinutes + "m";

                    lblOccupancynow.Text =
                        occupiedSlots + " / " + totalSlots +
                        " (" + occupancyPercentage.ToString("0.0") + "%)";

                    LoadReportTableFromDatabase(fromDate, toDate);
                }

                pnlChart1.Invalidate();
                pnlChart2.Invalidate();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Database Error");
            }
        }

        private void LoadReportTableFromDatabase(DateTime fromDate, DateTime toDate)
        {
            dgvReports.Rows.Clear();
            dgvReports.Columns.Clear();

            dgvReports.Columns.Add("colTicket", "Ticket ID");
            dgvReports.Columns.Add("colPlate", "Plate");
            dgvReports.Columns.Add("colSlot", "Slot");
            dgvReports.Columns.Add("colEntry", "Entry Time");
            dgvReports.Columns.Add("colExit", "Exit Time");
            dgvReports.Columns.Add("colDuration", "Duration");
            dgvReports.Columns.Add("colFee", "Fee");
            dgvReports.Columns.Add("colStatus", "Status");

            string query = @"
        SELECT
            t.TicketId,
            v.Plate,
            s.SlotNumber,
            t.EntryTime,
            t.ExitTime,
            t.Fee
        FROM Tickets t
        INNER JOIN Vehicles v ON t.VehicleId = v.VehicleId
        INNER JOIN Slots s ON t.SlotId = s.SlotId
        WHERE t.EntryTime >= @FromDate
        AND t.EntryTime < @ToDate
        ORDER BY t.EntryTime DESC";

            using (SqlConnection connection = DatabaseHelper.GetConnection())
            {
                connection.Open();

                using (SqlCommand command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@FromDate", fromDate);
                    command.Parameters.AddWithValue("@ToDate", toDate);

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int ticketId = Convert.ToInt32(reader["TicketId"]);

                            string plate = reader["Plate"].ToString()!;
                            string slotNumber = reader["SlotNumber"].ToString()!;

                            DateTime entryTime =
                                Convert.ToDateTime(reader["EntryTime"]);

                            DateTime? exitTime = reader["ExitTime"] == DBNull.Value
                                ? null
                                : Convert.ToDateTime(reader["ExitTime"]);

                            decimal fee = Convert.ToDecimal(reader["Fee"]);

                            TimeSpan duration = exitTime.HasValue
                                ? exitTime.Value - entryTime
                                : DateTime.Now - entryTime;

                            string durationText =
                                ((int)duration.TotalHours) + "h " +
                                duration.Minutes + "m";

                            string exitText = exitTime.HasValue
                                ? exitTime.Value.ToString("g")
                                : "Still Inside";

                            string status = exitTime.HasValue
                                ? "Completed"
                                : "Active";

                            dgvReports.Rows.Add(
                                ticketId,
                                plate,
                                slotNumber,
                                entryTime.ToString("g"),
                                exitText,
                                durationText,
                                fee.ToString("0.00") + " EGP",
                                status
                            );
                        }
                    }
                }
            }
        }


        private void PnlChart1_Paint(object? sender, PaintEventArgs e)
        {
            if (pnlChart1.Width <= 0 || pnlChart1.Height <= 0)
                return;

            e.Graphics.Clear(Color.White);

            DateTime fromDate = dtpFrom.Value.Date;
            DateTime toDate = dtpTo.Value.Date.AddDays(1);

            List<string> labels = new List<string>();
            List<double> values = new List<double>();

            string query = @"
        SELECT
            CAST(EntryTime AS DATE) AS ReportDate,
            SUM(Fee) AS Revenue
        FROM Tickets
        WHERE ExitTime IS NOT NULL
        AND EntryTime >= @FromDate
        AND EntryTime < @ToDate
        GROUP BY CAST(EntryTime AS DATE)
        ORDER BY ReportDate";

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@FromDate", fromDate);
                        command.Parameters.AddWithValue("@ToDate", toDate);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime date = Convert.ToDateTime(reader["ReportDate"]);
                                double revenue = Convert.ToDouble(reader["Revenue"]);

                                labels.Add(date.ToString("dd/MM"));
                                values.Add(revenue);
                            }
                        }
                    }
                }

                DrawChart(
                    e.Graphics,
                    pnlChart1.ClientRectangle,
                    labels,
                    values,
                    "Daily Revenue (EGP)",
                    Color.SteelBlue
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Chart Database Error");
            }
        }


        private void PnlChart2_Paint(object? sender, PaintEventArgs e)
        {
            if (pnlChart2.Width <= 0 || pnlChart2.Height <= 0)
                return;

            e.Graphics.Clear(Color.White);

            DateTime fromDate = dtpFrom.Value.Date;
            DateTime toDate = dtpTo.Value.Date.AddDays(1);

            List<string> labels = new List<string>();
            List<double> values = new List<double>();

            string query = @"
        SELECT
            CAST(ExitTime AS DATE) AS ReportDate,
            COUNT(*) AS ExitCount
        FROM Tickets
        WHERE ExitTime IS NOT NULL
        AND ExitTime >= @FromDate
        AND ExitTime < @ToDate
        GROUP BY CAST(ExitTime AS DATE)
        ORDER BY ReportDate";

            try
            {
                using (SqlConnection connection = DatabaseHelper.GetConnection())
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@FromDate", fromDate);
                        command.Parameters.AddWithValue("@ToDate", toDate);

                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime date = Convert.ToDateTime(reader["ReportDate"]);
                                double count = Convert.ToDouble(reader["ExitCount"]);

                                labels.Add(date.ToString("dd/MM"));
                                values.Add(count);
                            }
                        }
                    }
                }

                DrawChart(
                    e.Graphics,
                    pnlChart2.ClientRectangle,
                    labels,
                    values,
                    "Daily Exits",
                    Color.SeaGreen
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Chart Database Error");
            }
        }


        private void DrawChart(
            Graphics graphics,
            Rectangle area,
            List<string> labels,
            List<double> values,
            string title,
            Color barColor)
        {
            using Font titleFont =
                new Font("Segoe UI", 10, FontStyle.Bold);

            using Font labelFont =
                new Font("Segoe UI", 8);

            using Brush textBrush =
                new SolidBrush(Color.FromArgb(36, 52, 71));

            using Brush barBrush =
                new SolidBrush(barColor);

            using Pen axisPen =
                new Pen(Color.LightGray, 1);

            graphics.DrawString(
                title,
                titleFont,
                textBrush,
                10,
                8);

            if (values.Count == 0 || area.Width < 80 || area.Height < 80)
            {
                graphics.DrawString(
                    "No data available",
                    labelFont,
                    Brushes.Gray,
                    15,
                    45);

                return;
            }

            int left = 40;
            int top = 40;
            int bottom = area.Height - 35;
            int right = area.Width - 15;

            int chartHeight = bottom - top;
            int chartWidth = right - left;

            if (chartHeight <= 0 || chartWidth <= 0)
                return;

            double maxValue = values.Max();

            if (maxValue <= 0)
                maxValue = 1;

            graphics.DrawLine(
                axisPen,
                left,
                top,
                left,
                bottom);

            graphics.DrawLine(
                axisPen,
                left,
                bottom,
                right,
                bottom);

            int count = values.Count;
            int spacing = chartWidth / count;

            int barWidth = Math.Max(
                5,
                Math.Min(35, spacing / 2));

            for (int i = 0; i < count; i++)
            {
                int barHeight = (int)(
                    values[i] / maxValue * (chartHeight - 10));

                int x = left + i * spacing +
                    (spacing - barWidth) / 2;

                int y = bottom - barHeight;

                graphics.FillRectangle(
                    barBrush,
                    x,
                    y,
                    barWidth,
                    barHeight);

                string valueText = values[i].ToString("0");

                SizeF valueSize = graphics.MeasureString(
                    valueText,
                    labelFont);

                graphics.DrawString(
                    valueText,
                    labelFont,
                    textBrush,
                    x + (barWidth - valueSize.Width) / 2,
                    Math.Max(top, y - 18));

                if (count <= 12 || i % 2 == 0)
                {
                    graphics.DrawString(
                        labels[i],
                        labelFont,
                        textBrush,
                        x - 8,
                        bottom + 5);
                }
            }
        }


        private void s(object? sender, EventArgs e)
        {
            if (dgvReports.Rows.Count == 0)
            {
                MessageBox.Show(
                    "There is no report data to export.",
                    "Export",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            using SaveFileDialog saveDialog = new SaveFileDialog();

            saveDialog.Filter = "CSV File (*.csv)|*.csv";
            saveDialog.FileName = "Parking_Report.csv";
            saveDialog.Title = "Export Parking Report";

            if (saveDialog.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                using StreamWriter writer = new StreamWriter(
                    saveDialog.FileName,
                    false,
                    new UTF8Encoding(true));


                List<string> headers = new List<string>();

                foreach (DataGridViewColumn column in dgvReports.Columns)
                {
                    headers.Add(EscapeCsv(column.HeaderText));
                }

                writer.WriteLine(string.Join(",", headers));

                foreach (DataGridViewRow row in dgvReports.Rows)
                {
                    if (row.IsNewRow)
                        continue;

                    List<string> values = new List<string>();

                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        values.Add(
                            EscapeCsv(cell.Value?.ToString() ?? ""));
                    }

                    writer.WriteLine(string.Join(",", values));
                }

                MessageBox.Show(
                    "Report exported successfully!",
                    "Export Completed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Could not export the report.\n" + ex.Message,
                    "Export Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private string EscapeCsv(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }


        private void dgvReports_CellContentClick(
            object? sender, DataGridViewCellEventArgs e)
        {
        }

        private void lblOccupancy_Click(object? sender, EventArgs e)
        {
        }
    }
}