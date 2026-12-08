# Parking System

A Windows Forms parking management system (C#, .NET 8, SQL Server). It manages vehicles, parking slots and tickets (entry, exit, fee calculation), provides reports with charts, and includes a TCP client/server module so several gates can work against one central server.

## Database Setup

1. Install SQL Server Express and SQL Server Management Studio.
2. Open `ParkingDB.sql` in SSMS and execute it. It creates the `ParkingDB` database with the `Vehicles`, `Slots` and `Tickets` tables and sample data.
3. The connection string is in `DatabaseHelper.cs`:
   `Server=.\SQLEXPRESS;Database=ParkingDB;Trusted_Connection=True;`
   If your SQL Server instance has a different name, change the `Server` value (examples: `localhost`, `(localdb)\MSSQLLocalDB`, `YOUR-PC\SQLEXPRESS`). There is only one `DatabaseHelper.cs`; the `ParkingServer` project links to the same file, so changing it once is enough.

## Building and Running

Requirements: Visual Studio 2022, .NET 8 SDK, SQL Server Express.

1. Open `Parking System.sln` in Visual Studio.
2. Build > Rebuild Solution. The solution contains three projects:
   - `Parking System`: the main Windows Forms application.
   - `ParkingServer`: the TCP server (control room).
   - `ParkingClient`: the TCP client (entry/exit gate).
3. Set `Parking System` as the startup project and run (F5).

## Login

Username: `admin`
Password: `123`

## Multithreading and Asynchronous Programming

Implemented in `ReportExport.cs`, `OccupancyMonitor.cs` and `ReportForm.cs` (Reports screen):

- **Background work:** the CSV export runs with `Task.Run` and `async/await` (`OpenAsync`, `ExecuteReaderAsync`, `ReadAsync`), so the UI stays responsive.
- **Progress reporting:** `Progress<T>` / `IProgress<T>` updates a ProgressBar and a status label (Ready, Processing, In Progress, Completed, Cancelled, Failed) from the real number of rows written.
- **Cancellation:** `CancellationTokenSource` and `ThrowIfCancellationRequested`. The Cancel button stops the export, removes the partial file and re-enables the controls so the export can be started again.
- **Synchronization:** `lock` protects the "export running" flag so two exports cannot start at the same time.
- **Exception handling:** `try/catch/finally` with separate handling of `OperationCanceledException`, `SqlException` and `IOException`. The GUI is restored in `finally`.
- **Explicit worker thread:** `OccupancyMonitor.cs` starts a dedicated background `Thread` that polls slot occupancy every 5 seconds. The Reports screen updates its occupancy label live through `BeginInvoke`. The thread stops cooperatively with a `CancellationToken` and a `Join` when the form closes. The latest snapshot is shared through a `lock`.
- **Safe shutdown:** closing the Reports screen stops the monitor thread and cancels any running export.
- **No needless UI blocking:** the Reports screen does not re-run its queries while an export is running, and not more than once every 3 seconds when the window is re-activated.

## Network Application (TCP Client/Server)

### Starting the server
1. Run `ParkingServer` (Debug > Start New Instance, or run `ParkingServer.exe`).
2. Keep the default port `5000` (or enter another port between 1024 and 65535).
3. Click **Start Server**. The log shows `Server Started. Listening on port 5000.`

### Connecting a client
1. Run `ParkingClient` (you can run several instances).
2. Server address: `127.0.0.1` (same computer) or the server computer's IP on the same network.
3. Port: `5000`. Gate: a name for the gate (for example `Gate-1`, `Gate-2`).
4. Click **Connect**. To use another computer, allow the port in Windows Firewall.

### Features
- `TcpListener` / `TcpClient` with `AcceptTcpClientAsync`, `ConnectAsync`, `ReadAsync`, `WriteAsync`, UTF-8 encoding.
- **Message framing:** each message is a 4-byte length prefix followed by the UTF-8 payload (`Framing.cs`).
- **Multi-client:** every client is served by its own Task. One client disconnecting does not affect the others.
- **Synchronization:** `lock` protects the connected-clients list, the statistics and the slot-booking section (no two gates can get the same slot). A `SemaphoreSlim` per client prevents concurrent writes from corrupting the stream.
- **Bidirectional communication:** requests and replies, plus a continuous asynchronous receive loop on both sides.
- **Broadcast:** after every successful entry or exit the server broadcasts the new free-slot count to all gates. The server window can also broadcast messages.
- **Logging and status:** the server log shows started, listening, stopped, client connected/disconnected, messages sent/received and network errors.
- **Thread-safe GUI:** all UI updates from network tasks go through `InvokeRequired` / `BeginInvoke`.
- **Graceful shutdown:** cancellation tokens stop the accept and receive loops, connections are closed, and the server can be restarted and clients can reconnect.
- **Validation and errors:** empty address, invalid port, empty plate or message, sending without a connection, starting a running server, port already in use, server not running, unexpected disconnections.

### Protocol (fields separated by `|`)

| Client to Server | Server to Client |
|---|---|
| `HELLO\|gate` | `WELCOME\|gate\|freeSlots` |
| `ENTRY\|plate` | `ENTRY_OK\|slot\|ticketId` or `ENTRY_ERR\|reason` |
| `EXIT\|plate` | `EXIT_OK\|slot\|fee` or `EXIT_ERR\|reason` |
| `FREE` | `FREE\|n` (also broadcast to all gates) |
| `MSG\|text` | `ECHO\|text` |
| | `BROADCAST\|text`, `SERVERMSG\|text` |