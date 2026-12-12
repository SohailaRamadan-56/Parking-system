using Microsoft.Data.SqlClient;

namespace Parking_System
{
    public sealed class OccupancyMonitor
    {
        public readonly record struct Snapshot(int Total, int Occupied, DateTime Time);

        private readonly TimeSpan _interval;
        private readonly object _lock = new();
        private Snapshot _latest_V2;
        private Snapshot _latest;

        private Thread? _thread;
        private CancellationTokenSource? _cts;

        public event Action<Snapshot>? Updated;
        public event Action<string>? Failed;

        public OccupancyMonitor(TimeSpan interval)
        {
            _interval = interval;
        }

        public bool IsRunning => _thread is { IsAlive: true };

        public Snapshot GetLatest()
        {
            lock (_lock)
            {
                return _latest;
            }
        }

        public void Start()
        {
            if (IsRunning) return;

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;

            _thread = new Thread(() => Run(token))
            {
                IsBackground = true,
                Name = "OccupancyMonitor"
            };
            _thread.Start();
        }

        public void Stop()
        {
            _cts?.Cancel();

            Thread? thread = _thread;
            bool finished = thread == null || !thread.IsAlive || thread.Join(3000);

            if (finished)
            {
                _cts?.Dispose();
                _cts = null;
                _thread = null;
            }
        }

        private void Run(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    Snapshot snapshot = ReadSnapshot();

                    lock (_lock)
                    {
                        _latest = snapshot;
                    }

                    Updated?.Invoke(snapshot);
                }
                catch (SqlException ex)
                {
                    Failed?.Invoke("database error: " + ex.Message);
                }

                if (token.WaitHandle.WaitOne(_interval))
                    break;
            }
        }

        private static Snapshot ReadSnapshot()
        {
            const string query = @"
                SELECT
                    COUNT(*) AS TotalSlots,
                    ISNULL(SUM(CASE WHEN Status = 'Occupied' THEN 1 ELSE 0 END), 0) AS OccupiedSlots
                FROM Slots";

            using SqlConnection connection = DatabaseHelper.GetConnection();
            connection.Open();

            using SqlCommand command = new(query, connection);
            using SqlDataReader reader = command.ExecuteReader();
            reader.Read();

            return new Snapshot(
                Convert.ToInt32(reader["TotalSlots"]),
                Convert.ToInt32(reader["OccupiedSlots"]),
                DateTime.Now);
        }
    }
}