using System.Net.Sockets;

namespace Parking_System.Network;

public class ClientForm : Form
{
    private readonly TextBox txtHost = new() { Text = "127.0.0.1", Width = 110 };
    private readonly TextBox txtPort = new() { Text = "5000", Width = 60 };
    private readonly TextBox txtGate = new() { Text = "Gate-1", Width = 80 };
    private readonly Button btnConnect = new() { Text = "Connect", Width = 90 };
    private readonly Button btnDisconnect = new() { Text = "Disconnect", Width = 90, Enabled = false };
    private readonly Label lblStatus = new() { Text = "Status: Disconnected", AutoSize = true };
    private readonly Label lblFree = new() { Text = "Free slots: -", AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
    private readonly TextBox txtPlate = new() { Width = 140 };
    private readonly Button btnEntry = new() { Text = "Vehicle Entry", Width = 110, Enabled = false };
    private readonly Button btnExit = new() { Text = "Vehicle Exit", Width = 110, Enabled = false };
    private readonly Button btnFree = new() { Text = "Check Free Slots", Width = 130, Enabled = false };
    private readonly TextBox txtMessage = new() { Width = 260 };
    private readonly Button btnSend = new() { Text = "Send Message", Width = 110, Enabled = false };
    private readonly TextBox txtLog = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };

    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private bool _connected;
    private bool _closing;

    public ClientForm()
    {
        Text = "Parking System - Gate Client";
        Width = 720;
        Height = 520;
        StartPosition = FormStartPosition.CenterScreen;

        var row1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 0, 0) };
        row1.Controls.AddRange(new Control[]
        {
            new Label { Text = "Server:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, txtHost,
            new Label { Text = "Port:", AutoSize = true, Margin = new Padding(8, 6, 0, 0) }, txtPort,
            new Label { Text = "Gate:", AutoSize = true, Margin = new Padding(8, 6, 0, 0) }, txtGate,
            btnConnect, btnDisconnect
        });

        var row2 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(8, 4, 0, 0) };
        row2.Controls.AddRange(new Control[] { lblStatus, lblFree });
        lblFree.Margin = new Padding(40, 0, 0, 0);

        var row3 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 0, 0) };
        row3.Controls.AddRange(new Control[]
        {
            new Label { Text = "Plate:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, txtPlate,
            btnEntry, btnExit, btnFree
        });

        var row4 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 0, 0) };
        row4.Controls.AddRange(new Control[]
        {
            new Label { Text = "Message:", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, txtMessage, btnSend
        });

        Controls.Add(txtLog);
        Controls.Add(row4);
        Controls.Add(row3);
        Controls.Add(row2);
        Controls.Add(row1);

        btnConnect.Click += async (s, e) => await ConnectAsync();
        btnDisconnect.Click += async (s, e) => await DisconnectAsync("Disconnected by user.");
        btnEntry.Click += async (s, e) => await SendPlateCommandAsync("ENTRY");
        btnExit.Click += async (s, e) => await SendPlateCommandAsync("EXIT");
        btnFree.Click += async (s, e) => await SendCommandAsync("FREE");
        btnSend.Click += async (s, e) => await SendChatAsync();
        FormClosing += OnFormClosing;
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

    private void SetConnectedState(bool connected)
    {
        _connected = connected;
        UI(() =>
        {
            btnConnect.Enabled = !connected;
            btnDisconnect.Enabled = connected;
            txtHost.Enabled = !connected;
            txtPort.Enabled = !connected;
            txtGate.Enabled = !connected;
            btnEntry.Enabled = connected;
            btnExit.Enabled = connected;
            btnFree.Enabled = connected;
            btnSend.Enabled = connected;
            lblStatus.Text = connected ? "Status: Connected" : "Status: Disconnected";
            if (!connected) lblFree.Text = "Free slots: -";
        });
    }

    private async Task ConnectAsync()
    {
        if (_connected)
        {
            MessageBox.Show("Already connected.");
            return;
        }

        string host = txtHost.Text.Trim();
        if (host.Length == 0)
        {
            MessageBox.Show("Server address is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
        {
            MessageBox.Show("Port must be a number between 1 and 65535.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string gate = txtGate.Text.Trim().Replace("|", "");
        if (gate.Length == 0) gate = "Gate";

        btnConnect.Enabled = false;
        lblStatus.Text = "Status: Connecting...";
        _cts = new CancellationTokenSource();
        _tcp = new TcpClient();

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await _tcp.ConnectAsync(host, port, timeout.Token);
            _stream = _tcp.GetStream();
        }
        catch (OperationCanceledException)
        {
            Log("Connection Failed: timed out.");
            CleanupConnection();
            SetConnectedState(false);
            return;
        }
        catch (SocketException ex)
        {
            Log($"Connection Failed: {ex.Message} (is the server running?)");
            MessageBox.Show("Could not connect: " + ex.Message, "Connection failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            CleanupConnection();
            SetConnectedState(false);
            return;
        }

        SetConnectedState(true);
        Log($"Connected to {host}:{port}");
        _receiveTask = ReceiveLoopAsync(_stream, _cts.Token);
        await SendCommandAsync("HELLO|" + gate);
    }

    private async Task DisconnectAsync(string reason)
    {
        if (_tcp == null) return;

        _cts?.Cancel();
        CleanupConnection();

        if (_receiveTask != null)
        {
            await _receiveTask;
            _receiveTask = null;
        }

        SetConnectedState(false);
        Log(reason);
    }

    private void CleanupConnection()
    {
        _stream?.Close();
        _tcp?.Close();
        _stream = null;
        _tcp = null;
        _cts?.Dispose();
        _cts = null;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        _cts?.Cancel();
        CleanupConnection();
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        string? endReason = null;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                string? msg = await Framing.ReadMessageAsync(stream, ct);
                if (msg == null)
                {
                    endReason = "Server closed the connection.";
                    break;
                }
                HandleServerMessage(msg);
            }
        }
        catch (OperationCanceledException)
        {
            Log("Receive loop stopped.");
        }
        catch (IOException ex)
        {
            endReason = "Network Error: " + ex.Message;
        }
        catch (ObjectDisposedException)
        {
            Log("Connection closed.");
        }

        if (endReason != null && !_closing)
        {
            UI(() =>
            {
                if (_cts != null && !_cts.IsCancellationRequested)
                {
                    _cts.Cancel();
                    CleanupConnection();
                    SetConnectedState(false);
                    Log(endReason);
                }
            });
        }
    }

    private void HandleServerMessage(string msg)
    {
        Log("Received: " + msg);
        string[] p = msg.Split('|');

        switch (p[0])
        {
            case "WELCOME" when p.Length >= 3:
                UI(() => lblFree.Text = "Free slots: " + p[2]);
                break;
            case "FREE" when p.Length >= 2:
                UI(() => lblFree.Text = "Free slots: " + p[1]);
                break;
            case "ENTRY_OK" when p.Length >= 3:
                Log($"==> Entry accepted. Go to slot {p[1]} (ticket #{p[2]}).");
                break;
            case "EXIT_OK" when p.Length >= 3:
                Log($"==> Exit accepted. Slot {p[1]} released. Fee: {p[2]} EGP.");
                break;
            case "ENTRY_ERR":
            case "EXIT_ERR":
            case "ERR":
                Log("==> Rejected: " + (p.Length > 1 ? p[1] : "unknown"));
                break;
            case "BROADCAST":
                Log("==> Announcement: " + (p.Length > 1 ? p[1] : ""));
                break;
            case "SERVERMSG":
                Log("==> Server: " + (p.Length > 1 ? p[1] : ""));
                break;
        }
    }

    private async Task SendPlateCommandAsync(string cmd)
    {
        string plate = txtPlate.Text.Trim().Replace("|", "");
        if (plate.Length == 0)
        {
            MessageBox.Show("Enter a plate number first.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await SendCommandAsync($"{cmd}|{plate}");
    }

    private async Task SendChatAsync()
    {
        string text = txtMessage.Text.Trim();
        if (text.Length == 0)
        {
            MessageBox.Show("Message is empty.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await SendCommandAsync("MSG|" + text);
        txtMessage.Clear();
    }

    private async Task SendCommandAsync(string message)
    {
        if (!_connected || _stream == null || _cts == null)
        {
            MessageBox.Show("Not connected to a server.", "Not connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            await _writeLock.WaitAsync(_cts.Token);
            try
            {
                await Framing.WriteMessageAsync(_stream, message, _cts.Token);
            }
            finally
            {
                _writeLock.Release();
            }
            Log("Sent: " + message);
        }
        catch (OperationCanceledException)
        {
            Log("Send cancelled.");
        }
        catch (IOException ex)
        {
            Log("Network Error while sending: " + ex.Message);
            await DisconnectAsync("Connection lost.");
        }
        catch (ObjectDisposedException)
        {
            Log("Connection already closed.");
        }
    }
}