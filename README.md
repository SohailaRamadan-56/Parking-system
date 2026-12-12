# Parking System

A Windows Forms parking management system (C#, .NET 8, SQL Server). It manages vehicles, parking slots and tickets (entry, exit, fee calculation), provides reports with charts, and includes a TCP client/server module so several gates can work against one central server.

**Project name:** Parking Management System (CS312 - Modern Development Tools, Team 28)

## Problem Definition and Requirements

**Problem.** Parking lots that record vehicles, slots and payments on paper lose track of which slots are free, calculate fees inconsistently and cannot produce reliable daily statistics. When the lot has several gates, each gate also needs to know the current number of free slots.

**Goal.** A desktop application that manages vehicles, parking slots and tickets in one SQL Server database, calculates the parking fee automatically and shows reports, and lets several entry/exit gates work against one central server over TCP.

**Target users and main actors.** The parking administrator (main application) and gate operators (gate client). The control room runs the server.

**Main requirements.**
1. Log in before using the system.
2. Manage vehicles: add, update, delete, search by plate, owner or phone, and filter by vehicle type, with input validation.
3. View parking slots as a visual map and filter them by status (Free / Occupied).
4. Register vehicle entry (the operator chooses a free slot in the main application; the server assigns one automatically for gates) and exit (calculates the fee: 50 EGP per started hour) inside a database transaction.
5. View, filter, pay and delete tickets.
6. Reports: revenue, number of cars that exited, average stay, current occupancy, daily revenue and daily exits charts, and CSV export.
7. Keep the interface responsive during long operations (export, live occupancy), with progress and cancellation.
8. Let several gates register entries and exits through a central TCP server without booking the same slot twice.

## Project Objectives

- Replace paper records with one database for vehicles, slots and tickets.
- Calculate parking fees automatically and consistently (50 EGP per started hour).
- Show which slots are free at any time.
- Provide revenue and usage reports with charts and CSV export.
- Let several gates work against one central server.

## Technologies Used

- C# on .NET 8, Windows Forms, GDI+ (`System.Drawing`)
- Microsoft SQL Server Express, ADO.NET (`Microsoft.Data.SqlClient` 5.2.2)
- TCP sockets (`TcpListener`, `TcpClient`)
- `Thread`, `Task`, `async/await`, `lock`, `SemaphoreSlim`, `CancellationToken`
- Visual Studio 2022, Git and GitHub

## Main Modules and Features

| Module | Features |
|---|---|
| Login | Username and password check, show password |
| Dashboard | Total, occupied and free slots, revenue, navigation |
| Vehicles | Add, update, delete, search, filter by type, validation |
| Slots | Search, filter by zone and status, GDI+ parking map |
| Entry / Exit | Register entry and exit, fee calculation, transactions |
| Tickets | Filter by plate, status and date, pay, delete completed tickets |
| Reports | Statistics, GDI+ charts, live occupancy, CSV export |
| Server and Client | Several gates working against one central server |

## Database Setup

1. Install SQL Server Express and SQL Server Management Studio.
2. Open `ParkingDB.sql` in SSMS and execute it. It creates the `ParkingDB` database with the `Vehicles`, `Slots` and `Tickets` tables and sample data. Run it on a server that does not already have a `ParkingDB` database.
3. The connection string is in `DatabaseHelper.cs`:
   `Server=.\SQLEXPRESS;Database=ParkingDB;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True;`
   If your SQL Server instance has a different name, change the `Server` value (examples: `localhost`, `(localdb)\MSSQLLocalDB`, `YOUR-PC\SQLEXPRESS`). There is only one `DatabaseHelper.cs`; the `ParkingServer` project links to the same file, so changing it once is enough.

## Building and Running

Requirements: Visual Studio 2022, .NET 8 SDK, SQL Server Express.

1. Open `Parking System.sln` in Visual Studio.
2. Build > Rebuild Solution. The solution contains three projects:
   - `Parking System`: the main Windows Forms application.
   - `ParkingServer`: the TCP server (control room).
   - `ParkingClient`: the TCP client (entry/exit gate).
3. Set `Parking System` as the startup project and run (F5).

## IP Address and Port Configuration

| Setting | Value |
|---|---|
| Server listens on | All network interfaces of the server computer |
| Default port | `5000` (the server accepts 1024 to 65535) |
| Client address, same computer | `127.0.0.1` |
| Client address, another computer | The server's IPv4 address (run `ipconfig` on the server) |

Allow the port in Windows Firewall on the server computer when gates run on other computers. Only the server and the main application connect to SQL Server; the gate client does not.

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

## Database Design (ERD)

```
Vehicles (1) ----< Tickets >---- (1) Slots
```

| Table | Columns |
|---|---|
| **Vehicles** | `VehicleId` (PK, identity), `Plate`, `Owner`, `Phone`, `Type` |
| **Slots** | `SlotId` (PK, identity), `SlotNumber`, `Zone`, `Status` (Free / Occupied) |
| **Tickets** | `TicketId` (PK, identity), `VehicleId` (FK to Vehicles), `SlotId` (FK to Slots), `EntryTime`, `ExitTime` (null while the vehicle is inside), `Fee`, `Paid` |

- One vehicle can have many tickets, and one slot can appear on many tickets over time.
- Foreign keys: `FK_Tickets_Vehicles` and `FK_Tickets_Slots`.
- Entry and exit run inside `SqlTransaction` (ticket, slot status and fee are saved together or not at all).

## Project Structure

| File / folder | Responsibility |
|---|---|
| `Program.cs`, `loginForm.cs` | Application start and login |
| `MainForm.cs` | Dashboard (totals, revenue) and navigation menu |
| `VehiclesForm.cs` | Vehicle CRUD, search and filter, data binding (`DataSet`, `BindingSource`) |
| `SlotsForm.cs`, `Slot.cs` | Slot model and GDI+ parking map with status filter |
| `EntryExitFrom.cs` | Vehicle entry and exit with database transactions and fee calculation |
| `TicketsForm.cs` | Tickets list (`SqlDataAdapter`), filter, pay and delete |
| `ReportForm.cs`, `ReportForm.Designer.cs` | Statistics, GDI+ bar charts, live occupancy label |
| `ReportExport.cs` | Async CSV export with progress and cancellation |
| `OccupancyMonitor.cs` | Dedicated worker thread that polls slot occupancy |
| `DatabaseHelper.cs` | Single place for the database connection string |
| `ParkingDB.sql` | Database creation script with sample data |
| `Network/ParkingServer` | TCP server: `ServerForm` (GUI), `ParkingService` (entry/exit logic), `Framing` (message framing) |
| `Network/ParkingClient` | TCP gate client (`ClientForm`) |

The server and the client share `Framing.cs`, and the server project links to the same `DatabaseHelper.cs` as the main application, so all three programs work on one database.

## Testing

| # | Test | Expected result | Result |
|---|---|---|---|
| 1 | Login with a wrong password | Error message, no access | Pass |
| 2 | Add a vehicle with an invalid phone number | Validation message, nothing saved | Pass |
| 3 | Add, update and delete a vehicle | Grid and database stay in sync | Pass |
| 4 | Search by plate, owner and phone; filter by type | Grid shows only matching rows | Pass |
| 5 | Register entry for a registered vehicle | Slot assigned and marked Occupied | Pass |
| 6 | Register entry for a vehicle that is already inside | Rejected with a message | Pass |
| 7 | Register exit | Fee calculated, slot becomes Free | Pass |
| 8 | Tickets: filter Paid / Unpaid, pay, delete | List and database updated | Pass |
| 9 | Reports: change the date range and press Generate | Numbers, table and charts update | Pass |
| 10 | Export CSV to completion | Progress bar reaches 100% and the file opens correctly | Pass |
| 11 | Export CSV, then press Cancel | Status shows Cancelled, partial file removed, export can be started again | Pass |
| 12 | Keep Reports open and register an entry elsewhere | Occupancy label updates by itself within 5 seconds | Pass |
| 13 | Start the server on a port that is already in use | Clear error message, no crash | Pass |
| 14 | Connect with a wrong address or port | "Connection Failed" message, interface restored | Pass |
| 15 | Connect two clients and send ENTRY from one | The other client receives the new free-slot count | Pass |
| 16 | Disconnect one client | The other client keeps working, server list updated | Pass |
| 17 | Stop the server while clients are connected | Clients show "Server closed the connection" | Pass |
| 18 | Start the server again and reconnect the clients | Communication works again | Pass |
| 19 | Server broadcast message | All connected clients show the announcement | Pass |