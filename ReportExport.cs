using System.Text;
using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public partial class ReportForm
    {
        private ProgressBar _exportProgress = null!;
        private Label _exportStatus = null!;
        private Button _btnCancelExport = null!;
        private CancellationTokenSource? _exportCts;

        private readonly object _exportStateLock = new();
        private bool _exportRunning;

        private sealed record ExportProgress(int Percent, int Rows, int Total, string Message);

        private void InitAsyncUi()
        {
            _exportProgress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100 };
            _exportStatus = new Label { Text = "Ready", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _btnCancelExport = new Button { Text = "Cancel", Dock = DockStyle.Fill, Enabled = false };
            _btnCancelExport.Click += (s, e) => _exportCts?.Cancel();

            var panel = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 34, ColumnCount = 3, Padding = new Padding(6, 3, 6, 3) };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            panel.Controls.Add(_exportProgress, 0, 0);
            panel.Controls.Add(_exportStatus, 1, 0);
            panel.Controls.Add(_btnCancelExport, 2, 0);

            Controls.Add(panel);
            panel.SendToBack();
        }

        private async Task ExportReportAsync()
        {
            DateTime fromDate = dtpFrom.Value.Date;
            DateTime toDate = dtpTo.Value.Date.AddDays(1);

            if (fromDate >= toDate)
            {
                MessageBox.Show("The From date must be before or equal to the To date.",
                    "Invalid Date Range", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using SaveFileDialog dialog = new()
            {
                Filter = "CSV File (*.csv)|*.csv",
                FileName = "Parking_Report.csv",
                Title = "Export Parking Report"
            };
            if (dialog.ShowDialog() != DialogResult.OK) return;
            string path = dialog.FileName;

            lock (_exportStateLock)
            {
                if (_exportRunning) return;
                _exportRunning = true;
            }

            _exportCts = new CancellationTokenSource();
            CancellationToken token = _exportCts.Token;

            var progress = new Progress<ExportProgress>(p =>
            {
                _exportProgress.Value = Math.Clamp(p.Percent, 0, 100);
                _exportStatus.Text = p.Message;
            });

            SetExportUiRunning(true);
            _exportStatus.Text = "Processing...";
            _exportProgress.Value = 0;

            try
            {
                int rows = await Task.Run(() => ExportToCsvAsync(path, fromDate, toDate, progress, token), token);

                _exportProgress.Value = 100;
                _exportStatus.Text = $"Completed: {rows} rows exported.";
                MessageBox.Show($"Report exported successfully ({rows} rows).",
                    "Export Completed", MessageBoxButtons.OK, MessageBoxIcon.Information);

            }
            catch (OperationCanceledException)
            {
                _exportStatus.Text = "Cancelled.";
                _exportProgress.Value = 0;
                TryDeletePartialFile(path);
            }
            catch (SqlException ex)
            {
                _exportStatus.Text = "Failed (database error).";
                MessageBox.Show("Database error during export:\n" + ex.Message,
                    "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                TryDeletePartialFile(path);
            }
            catch (IOException ex)
            {
                _exportStatus.Text = "Failed (file error).";
                MessageBox.Show("Could not write the file:\n" + ex.Message,
                    "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                _exportStatus.Text = "Failed.";
                MessageBox.Show("Unexpected error:\n" + ex.Message,
                    "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                TryDeletePartialFile(path);
            }
            finally
            {
                _exportCts?.Dispose();
                _exportCts = null;
                lock (_exportStateLock) _exportRunning = false;
                SetExportUiRunning(false);
            }
        }

        private static async Task<int> ExportToCsvAsync(
            string path, DateTime fromDate, DateTime toDate,
            IProgress<ExportProgress> progress, CancellationToken ct)
        {
            using SqlConnection connection = DatabaseHelper.GetConnection();
            await connection.OpenAsync(ct);

            int total;
            using (SqlCommand count = new(
                "SELECT COUNT(*) FROM Tickets WHERE EntryTime >= @F AND EntryTime < @T", connection))
            {
                count.Parameters.AddWithValue("@F", fromDate);
                count.Parameters.AddWithValue("@T", toDate);
                total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
            }

            const string query = @"
                SELECT t.TicketId, v.Plate, s.SlotNumber, t.EntryTime, t.ExitTime, t.Fee, t.Paid
                FROM Tickets t
                INNER JOIN Vehicles v ON t.VehicleId = v.VehicleId
                INNER JOIN Slots s ON t.SlotId = s.SlotId
                WHERE t.EntryTime >= @F AND t.EntryTime < @T
                ORDER BY t.EntryTime DESC";

            using SqlCommand cmd = new(query, connection);
            cmd.Parameters.AddWithValue("@F", fromDate);
            cmd.Parameters.AddWithValue("@T", toDate);

            int rows = 0;
            using SqlDataReader reader = await cmd.ExecuteReaderAsync(ct);
            using StreamWriter writer = new(path, false, new UTF8Encoding(true));

            await writer.WriteLineAsync("Ticket ID,Plate,Slot,Entry Time,Exit Time,Fee,Status");

            while (await reader.ReadAsync(ct))
            {
                ct.ThrowIfCancellationRequested();

                bool hasExit = !reader.IsDBNull(4);
                string status = hasExit ? (reader.GetBoolean(6) ? "Paid" : "Unpaid") : "Active";

                await writer.WriteLineAsync(string.Join(",",
                    Csv(reader.GetInt32(0).ToString()),
                    Csv(reader.GetString(1)),
                    Csv(reader.GetString(2)),
                    Csv(reader.GetDateTime(3).ToString("yyyy-MM-dd HH:mm")),
                    Csv(hasExit ? reader.GetDateTime(4).ToString("yyyy-MM-dd HH:mm") : ""),
                    Csv(reader.GetDecimal(5).ToString("0.00")),
                    Csv(status)));

                rows++;
                if (rows % 200 == 0 || rows == total)
                {
                    int percent = total == 0 ? 100 : rows * 100 / total;
                    progress.Report(new ExportProgress(percent, rows, total, $"In Progress: {rows}/{total} ({percent}%)"));
                }
            }

            await writer.FlushAsync(ct);
            return rows;
        }

        private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

        private void SetExportUiRunning(bool running)
        {
            btnExport.Enabled = !running;
            btnGenerate.Enabled = !running;
            _btnCancelExport.Enabled = running;
        }

        private void TryDeletePartialFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException ex)
            {
                _exportStatus.Text += " (partial file could not be removed: " + ex.Message + ")";
            }
        }
    }
}