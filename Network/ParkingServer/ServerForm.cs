using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Sockets;

namespace Parking_System.Network;

public class ServerForm : Form
{
    private readonly TextBox txtPort = new() { Text = "5000", Width = 70 };
    private readonly Button btnStart = new() { Text = "Start Server", Width = 110 };
    private readonly Button btnStop = new() { Text = "Stop Server", Width = 110, Enabled = false };
    private readonly Label lblStatus = new() { Text = "Status: Stopped", AutoSize = true };
    private readonly Label lblStats = new() { Text = "Entries: 0 | Exits: 0", AutoSize = true };
    private readonly ListBox lstClients = new() { Dock = DockStyle.Fill };
    private readonly TextBox txtLog = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly TextBox txtBroadcast = new() { Dock = DockStyle.Fill };
    private readonly Button btnBroadcast = new() { Text = "Broadcast", Width = 100, Enabled = false };

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private readonly List<ClientSession> _clients = new();
    private readonly object _clientsLock = new();
    private readonly ParkingService _service = new();
    private bool _closing;

    private sealed class ClientSession
    {
        public required TcpClient Tcp { get; init; }
        public required NetworkStream Stream { get; init; }
        public required string Endpoint { get; init; }
        public string Name { get; set; } = "Unknown";
        public SemaphoreSlim WriteLock { get; } = new(1, 1);
        public string Display => $"{Name} ({Endpoint})";
    }

    public ServerForm()
    {
        Text = "Parking System - Control Room Server";
        Width = 760;
        Height = 560;
        StartPosition = FormStartPosition.CenterScreen;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 0, 0) };
        top.Controls.AddRange(new Control[]
        {
            new Label { Text = "Port:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) },
            txtPort, btnStart, btnStop, lblStatus
        });

        var stats = new Panel { Dock = DockStyle.Top, Height = 26, Padding = new Padding(10, 4, 0, 0) };
        stats.Controls.Add(lblStats);

        var left = new GroupBox { Text = "Connected gates", Dock = DockStyle.Left, Width = 230 };
        left.Controls.Add(lstClients);

        var logBox = new GroupBox { Text = "Server log", Dock = DockStyle.Fill };
        logBox.Controls.Add(txtLog);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 36, ColumnCount = 2 };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        bottom.Controls.Add(txtBroadcast, 0, 0);
        bottom.Controls.Add(btnBroadcast, 1, 0);

        Controls.Add(logBox);
        Controls.Add(left);
        Controls.Add(bottom);
        Controls.Add(stats);
        Controls.Add(top);

        btnStart.Click += async (s, e) => await StartServerAsync();
        btnStop.Click += async (s, e) => await StopServerAsync();
        btnBroadcast.Click += async (s, e) => await BroadcastFromServerAsync();
        FormClosing += async (s, e) => await OnClosingAsync(e);
    }

    private void UI(Action action)
    {
        if (_closing || IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    private void Log(string text)
    {
        UI(() => txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}"));
    }

    private void RefreshClientList()
    {
        string[] items;
        lock (_clientsLock) items = _clients.Select(c => c.Display).ToArray();

        UI(() =>
        {
            lstClients.BeginUpdate();
            lstClients.Items.Clear();
            lstClients.Items.AddRange(items);
            lstClients.EndUpdate();
        });
    }

    private void RefreshStats()
    {
        var (entries, exits) = _service.GetStats();
        UI(() => lblStats.Text = $"Entries: {entries} | Exits: {exits}");
    }

    private void SetRunningState(bool running)
    {
        UI(() =>
        {
            btnStart.Enabled = !running;
            btnStop.Enabled = running;
            txtPort.Enabled = !running;
            btnBroadcast.Enabled = running;
        });
    }

    private async Task StartServerAsync()
    {
        if (_listener != null)
        {
            MessageBox.Show("Server is already running.");
            return;
        }

        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1024 || port > 65535)
        {
            MessageBox.Show("Port must be a number between 1024 and 65535.", "Invalid port",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
        }
        catch (SocketException ex)
        {
            _listener = null;
            string msg = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                ? $"Port {port} is already in use."
                : "Could not start the server: " + ex.Message;
            Log("Network Error: " + msg);
            MessageBox.Show(msg, "Start failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _cts = new CancellationTokenSource();
        lblStatus.Text = $"Status: Listening on port {port}";
        SetRunningState(true);
        Log($"Server Started. Listening on port {port}.");

        _acceptTask = AcceptLoopAsync(_listener, _cts.Token);
        await Task.CompletedTask;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient tcp = await listener.AcceptTcpClientAsync(ct);
                var session = new ClientSession
                {
                    Tcp = tcp,
                    Stream = tcp.GetStream(),
                    Endpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "?"
                };

                lock (_clientsLock) _clients.Add(session);
                RefreshClientList();
                Log("Client Connected: " + session.Endpoint);

                _ = Task.Run(() => HandleClientAsync(session, ct), ct);
            }
        }
        catch (OperationCanceledException)
        {
            Log("Server Listening stopped.");
        }
        catch (ObjectDisposedException)
        {
            Log("Server Listening stopped.");
        }
        catch (SocketException ex)
        {
            Log("Network Error (accept): " + ex.Message);
        }
    }

    private async Task StopServerAsync()
    {
        if (_listener == null) return;

        Log("Stopping server...");
        _cts?.Cancel();
        _listener.Stop();

        ClientSession[] snapshot;
        lock (_clientsLock) snapshot = _clients.ToArray();

        foreach (var c in snapshot)
        {
            await TrySendAsync(c, "SERVERMSG|Server is shutting down", CancellationToken.None);
            CloseSession(c);
        }
        RefreshClientList();

        if (_acceptTask != null) await _acceptTask;

        _cts?.Dispose();
        _cts = null;
        _listener = null;
        _acceptTask = null;

        UI(() => lblStatus.Text = "Status: Stopped");
        SetRunningState(false);
        Log("Server Stopped.");
    }

    private async Task OnClosingAsync(FormClosingEventArgs e)
    {
        if (_listener == null) return;

        e.Cancel = true;
        await StopServerAsync();
        _closing = true;
        Close();
    }

    private async Task HandleClientAsync(ClientSession session, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                string? msg = await Framing.ReadMessageAsync(session.Stream, ct);
                if (msg == null) break;

                Log($"Message Received from {session.Display}: {msg}");

                string reply;
                try
                {
                    reply = await ProcessAsync(session, msg);
                }
                catch (SqlException ex)
                {
                    Log("Database Error: " + ex.Message);
                    reply = "ERR|Database is not available";
                }
                if (reply.Length > 0)
                {
                    await SendAsync(session, reply, ct);
                    Log($"Message Sent to {session.Display}: {reply}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            Log($"Stopped serving {session.Display}.");
        }
        catch (IOException ex)
        {
            Log($"Network Error with {session.Display}: {ex.Message}");
        }
        catch (SocketException ex)
        {
            Log($"Network Error with {session.Display}: {ex.Message}");
        }
        catch (ObjectDisposedException)
        {
            Log($"Connection closed: {session.Display}");
        }
        finally
        {
            bool removed;
            lock (_clientsLock) removed = _clients.Remove(session);
            CloseSession(session);

            if (removed)
            {
                Log("Client Disconnected: " + session.Display);
                RefreshClientList();
            }
        }
    }

    private async Task<string> ProcessAsync(ClientSession session, string msg)
    {
        string[] parts = msg.Split('|');
        string cmd = parts[0].ToUpperInvariant();

        switch (cmd)
        {
            case "HELLO":
                session.Name = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : "Gate";
                RefreshClientList();
                int free = await Task.Run(_service.CountFreeSlots);
                return $"WELCOME|{session.Name}|{free}";

            case "FREE":
                return "FREE|" + await Task.Run(_service.CountFreeSlots);

            case "ENTRY":
            case "EXIT":
                if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[1]))
                    return "ERR|Plate is required";

                string plate = parts[1].Trim();
                string result = await Task.Run(() => cmd == "ENTRY" ? _service.Entry(plate) : _service.Exit(plate));
                RefreshStats();

                if (result.StartsWith("OK"))
                {
                    int nowFree = await Task.Run(_service.CountFreeSlots);
                    await BroadcastAsync($"FREE|{nowFree}", null);
                }
                return $"{cmd}_{result}";

            case "MSG":
                return "ECHO|" + (parts.Length > 1 ? string.Join("|", parts.Skip(1)) : "");

            default:
                return "ERR|Unknown command";
        }
    }

    private static async Task SendAsync(ClientSession c, string message, CancellationToken ct)
    {
        await c.WriteLock.WaitAsync(ct);
        try
        {
            await Framing.WriteMessageAsync(c.Stream, message, ct);
        }
        finally
        {
            c.WriteLock.Release();
        }
    }

    private async Task TrySendAsync(ClientSession c, string message, CancellationToken ct)
    {
        try
        {
            await SendAsync(c, message, ct);
        }
        catch (IOException ex)
        {
            Log($"Could not send to {c.Display}: {ex.Message}");
        }
        catch (ObjectDisposedException ex)
        {
            Log($"Could not send to {c.Display}: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            Log($"Send to {c.Display} cancelled.");
        }
    }

    private async Task BroadcastAsync(string message, ClientSession? except)
    {
        ClientSession[] snapshot;
        lock (_clientsLock) snapshot = _clients.ToArray();

        await Task.WhenAll(snapshot
            .Where(c => c != except)
            .Select(c => TrySendAsync(c, message, CancellationToken.None)));

        Log($"Broadcast to {snapshot.Length} client(s): {message}");
    }

    private async Task BroadcastFromServerAsync()
    {
        string text = txtBroadcast.Text.Trim();
        if (text.Length == 0)
        {
            MessageBox.Show("Type a message first.", "Empty message",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await BroadcastAsync("BROADCAST|" + text, null);
        txtBroadcast.Clear();
    }

    private static void CloseSession(ClientSession c)
    {
        c.Stream.Close();
        c.Tcp.Close();
    }
}