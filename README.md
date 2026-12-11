# MUST Clinic — Clinic Management System

CS312 (ADO.NET & Complete Database-Driven Application) project, Misr University for Science & Technology (MUST).

A .NET 8 Windows Forms desktop application for a small Egyptian clinic: patient registry, doctor management, appointment booking with double-booking protection, a live waiting-room queue with printed-style tickets, and revenue/workload reports. Data is stored in SQL Server LocalDB and accessed with ADO.NET (`Microsoft.Data.SqlClient`).

Phase 3 adds multithreading and networking: a **Clinic Hub server** (`ClinicServer`) that links the reception desk, doctor-room terminals and the waiting-room display over TCP, a **terminal app** (`ClinicClient`) for doctors and displays, and background jobs with progress and cancellation in the main app.

The solution (`ClinicManagementSystem/ClinicManagementSystem.sln`) has four projects:

| Project | Type | Purpose |
|---|---|---|
| `ClinicManagementSystem` | WinForms app | The clinic app (reception, admin, doctors). Connects to the hub as the **Reception** terminal. |
| `ClinicServer` | WinForms app | The hub: accepts terminals, routes messages, answers queue-status queries from the database. |
| `ClinicClient` | WinForms app | Doctor-room terminal or waiting-room display. |
| `ClinicShared` | Class library | The message model, framing (`ClinicProtocol`) and client connection (`HubConnection`) shared by all three. |

## Documentation

The full project documentation (introduction, problem definition, proposed solution, GUI, events, visualization and database design) is in the `docs` folder:

- [docs/Project_Documentation.pdf](docs/Project_Documentation.pdf): printable version (A4)
- [docs/Project_Documentation.md](docs/Project_Documentation.md): the same content, readable on GitHub

## Requirements

- Windows 10/11
- .NET 8 SDK (or Visual Studio 2022 with the ".NET desktop development" workload)
- SQL Server Express **LocalDB** (installed with Visual Studio's "Data storage and processing" workload), or any local SQL Server (`.\SQLEXPRESS` / `localhost`)

## Build & Run

```
dotnet build ClinicManagementSystem/ClinicManagementSystem.sln
```

**Visual Studio, all apps at once:** open `ClinicManagementSystem/ClinicManagementSystem.sln`, right-click the solution → **Configure Startup Projects…** → **Multiple startup projects**, set **ClinicServer**, **ClinicManagementSystem** and **ClinicClient** to *Start* (ClinicServer first; ClinicShared stays *None*), then press **F5**. To get a second terminal (e.g. a doctor *and* a display), right-click ClinicClient → **Debug → Start New Instance**.

**Command line** (one terminal per app):

```
dotnet run --project ClinicManagementSystem/ClinicServer
dotnet run --project ClinicManagementSystem/ClinicManagementSystem
dotnet run --project ClinicManagementSystem/ClinicClient
dotnet run --project ClinicManagementSystem/ClinicClient -- --role Display --name "Waiting room display"
```

The order does not matter: the clinic app keeps working without the hub and connects to it automatically once it is started.

## Database Setup

1. If LocalDB is not installed, run `ClinicManagementSystem/ClinicManagementSystem/Install_LocalDB.bat` **as Administrator**. It downloads and installs LocalDB 2019 and starts the `MSSQLLocalDB` instance.
2. Start the clinic app. The login window appears at once with *"Connecting to database…"* while, in the background, the app starts LocalDB if needed, finds a working SQL Server instance (`(localdb)\MSSQLLocalDB` → `.\SQLEXPRESS` → `localhost`), creates the `ClinicManagementDB` database and its tables, and seeds sample Egyptian data. **Sign In** is enabled when that has finished. Running it again never duplicates data.

The full schema and sample data are also available as a standalone script: `ClinicManagementSystem/ClinicManagementSystem/Database/ClinicManagementDB.sql` (run it against `master` in SSMS or Visual Studio's SQL Server Object Explorer). ClinicServer uses the same database (read-only) for queue-status replies.

## Starting the Server (Clinic Hub)

1. Run **ClinicServer**.
2. Choose **Listen on**: `127.0.0.1 (this PC only)` when every app runs on this computer, or `0.0.0.0 (all network adapters / LAN)` to accept terminals from other PCs. Choose the **Port** (default `5050`, 1024–65535).
3. Press **Start Server**. The status pill shows *Listening on …*; the hint on the right shows this PC's LAN address for the other machines.

The server window shows the connected terminals (name, role, endpoint, connection time, messages in/out), counters (connected, total connections, messages in/out, uptime) and a colour-coded log. **Broadcast to All** sends an announcement to every terminal; **Send to Selected** sends it to the terminal selected in the grid. **Stop Server** says goodbye to every terminal, closes all connections and frees the port; it can be started again. If the port is already in use the server says so and stays stopped.

## Connecting Clients

**Reception (clinic app).** Nothing to do: after login the app connects to the hub as *"Reception – {user}"* and the pill in the header shows *Connected* / *Reconnecting* / *Offline*. While the hub is offline it retries every 5 seconds. On the **Waiting Queue**, *Call Next* / *Call Selected* send the call to every doctor terminal and display. A doctor pressing *Ready for Next Patient* appears as a banner in the clinic app. Logout and closing the app disconnect cleanly. Without the hub, all queue features still work; only the live alerts are skipped. By default it connects to `127.0.0.1:5050`; to use a hub on another PC set the environment variable `CLINIC_HUB=192.168.1.20:5050` before starting the app.

**Doctor terminal / waiting-room display (ClinicClient).** Enter the server address and port, a terminal name (e.g. *Dr. Heba – Room 3*), pick the role **Doctor** or **Display**, and press **Connect** (a connection attempt gives up after 5 seconds with a clear reason). Then:

- *Now calling* banner: shows each patient called by reception (ticket, name, room, doctor).
- **Ready for Next Patient** (Doctor): tells reception the room is free; an error is shown if no reception is connected.
- **Request Queue Status**: today's waiting / in consultation / completed / scheduled counts, read from the database by the server.
- **Send**: a short note to the other terminals.
- *Message History* lists everything sent and received; *Connected Terminals* lists who is online.

Command-line defaults are accepted: `--host`, `--port`, `--name`, `--role Doctor|Display`.

## IP Address, Port & Firewall

- Same PC: server on `127.0.0.1`, clients connect to `127.0.0.1`, port `5050`.
- Several PCs on one network: start the server with **Listen on `0.0.0.0`**, then connect clients to the server's LAN address (shown in the server window, e.g. `192.168.1.51`) and the same port. Set `CLINIC_HUB=<server-ip>:5050` for the clinic app on the other PC.
- Windows Firewall asks the first time the server listens on the network; allow it on **Private** networks. To add the rule by hand (Administrator PowerShell):

  ```
  New-NetFirewallRule -DisplayName "Clinic Hub 5050" -Direction Inbound -Protocol TCP -LocalPort 5050 -Action Allow -Profile Private
  ```
- Typical errors and their meaning: *connection refused* → the server is not started or uses another port; *timed out* → wrong IP or the firewall blocks the port; *port already in use* (server) → another program, or another server instance, is using that port.

## Demo Accounts

| Role         | Username       | Password   | Access |
|--------------|----------------|------------|--------|
| Admin        | `admin`        | `admin123` | All modules |
| Receptionist | `receptionist` | `rec123`   | Patients, Appointments, Waiting Queue (check-in, paging) |
| Doctor       | `doctor`       | `doc123`   | Appointments, Waiting Queue (call / complete), patient medical notes |

Extra seeded accounts: `reception` / `rec123` (Receptionist), `dr.tarek` / `doc123` (Doctor).

## Features

- **Authentication & roles**: SHA-256 password hashes, parameterized login via `SqlDataReader`, and a role-based sidebar (Doctors and Reports are Admin-only; doctors cannot delete patients or edit their personal details).
- **Patients / Doctors CRUD**: live search and filters, validation (Egyptian mobile numbers, email, fee > 0, date of birth), confirmation before delete, and foreign-key-aware error messages.
- **Appointments**: book, edit/reschedule, cancel and delete; double-booking checks for both doctor and patient; working-day warnings; notes.
- **Transactions**: booking, status changes, cancellation and deletion each run in a `SqlTransaction` together with a `ClinicAuditLog` entry (commit / rollback).
- **Rollback demo (Admin only)**: on the Appointments screen, tick *"Demo: simulate audit-log failure (tests Rollback)"* under the booking buttons and book an appointment. The audit-log insert then fails with a real SQL Server error 515, `tx.Rollback()` undoes the appointment insert, and neither row is saved. Untick it to book normally.
- **Rows-affected checks**: updates and deletes read the `ExecuteNonQuery()` result; if 0 rows changed (the record was removed meanwhile) the user is told and the list is reloaded.
- **Waiting queue**: check-in with sequential ticket numbers, call next / call selected, complete visit, estimated wait times.
- **GDI+ graphics**: a custom-drawn queue ticket (rounded card, gradient header, drop shadow, dashed cut lines, status pill) and a custom bar chart (gradient bars, grid lines, rotated axis title); both panels are double-buffered.
- **Async/await**: database calls run on `Task.Run` so the UI stays responsive.
- **Reports**: five KPIs in EGP (total appointments, revenue, most visited specialty, completed / cancelled, average fee of completed visits via SQL `AVG`), specialty / revenue / workload / outcome charts, and CSV export. The tabular data is filled into one `DataSet` ("ClinicReport") with two `DataTable`s: `DoctorBreakdown` and `ByStatus`.
- **Modern UI**: one shared theme (`UI/Theme.cs`) for colours, fonts, flat buttons, card panels, styled grids with status pills, and layouts that fit both a maximized window and a 1366×768 screen. Styling is applied at runtime; the Designer files are unchanged.

## Multithreading Features

- **Background export with progress and cancel** (Reports → *Export Full History…*): async ADO.NET load, totals computed in parallel, CSV written row by row on a worker thread. Progress is reported with `IProgress<int>` / `Progress<int>` to a ProgressBar, a percentage and a status line (*Ready → Processing → In progress n / total → Completed / Cancelled / Failed*). **Cancel** uses a `CancellationTokenSource`; the worker calls `ThrowIfCancellationRequested` for every row. A cancelled or failed export deletes its partial file, and the export can be run again at once. The rest of the app stays usable meanwhile. (`Services/HistoryExportService.cs`, `Forms/FrmReports.cs`)
- **Parallel processing with a lock**: `Parallel.ForEach` computes the per-status counts and per-doctor revenue on several threads; the shared totals are updated inside `lock` so no update is lost.
- **Non-blocking start-up**: the login window appears immediately; database start-up runs with `await Task.Run(...)` and *Sign In* stays disabled until it has finished. Reports and the waiting queue load their SQL off the UI thread.
- **Server threads**: one asynchronous receive loop per connected terminal (`Task.Run`), a `lock` around the shared client list, a `SemaphoreSlim` per connection so two threads never write to the same socket at once, broadcasts with `Task.WhenAll`, and an explicit background `Thread` that refreshes uptime and counters every second.
- **Safe UI updates**: every network or worker callback reaches the controls through `InvokeRequired` + `BeginInvoke` (`UI/UiThread.RunOnUi` in the clinic app, `OnUi` in the server). Cross-thread checks stay enabled; there are no blocking waits (`.Wait()`, `.Result`, `Thread.Sleep`) on a UI thread.

## Network Features

- **Protocol** (`ClinicShared`): each message is a JSON object (`ClinicMessage`) sent as one *frame*: a 4-byte big-endian length followed by that many bytes of UTF-8 JSON (maximum 64 KB). Framing is needed because TCP is a byte stream: one `Read` can return half a message or two messages together.
- **Message types**: `HELLO` / `WELCOME` (handshake with name and role), `ACK`, `ERROR`, `CALL_PATIENT` (reception → doctors and displays), `READY_FOR_NEXT` (doctor → reception), `QUEUE_STATUS` / `QUEUE_STATUS_REPLY` (database query on the server), `ANNOUNCEMENT` (server → terminals), `TEXT` (note between terminals), `CLIENT_LIST` (who is online, sent on every change), `BYE` (clean disconnect).
- **Server**: `TcpListener` with exclusive port use, many simultaneous terminals, role checks (only Reception may call patients, only a Doctor may send Ready), a 10-second limit for the `HELLO`, clean handling of abrupt disconnects, invalid or oversized frames, graceful stop and restart.
- **Clients**: connect timeout, a write lock per connection, request/reply matching by message id (`ReplyTo`) with a timeout, automatic reconnect in the clinic app, and clear messages for refused / timed out / unknown host / server closed.

## Project Structure

```
ClinicManagementSystem/
  ClinicManagementSystem.sln
  ClinicManagementSystem/   the clinic app
    Forms/      WinForms screens (Login, Main, Patients, Doctors, Appointments, WaitingQueue, Reports)
    DAL/        Data access classes + DatabaseInitializer (schema creation & seeding)
    Database/   DatabaseHelper (connection strings, hashing, error translation) + ClinicManagementDB.sql
    Models/     Entity classes (Person, Patient, Doctor, Appointment, User, report models)
    Services/   ClinicSocketService (reception link to the hub), HistoryExportService (background export)
    UI/         Theme (palette, fonts, styling helpers) + UiThread (safe UI updates from other threads)
  ClinicServer/  FrmServer (hub window), HubServer (listener, routing), ClientSession, QueueStatusRepository
  ClinicClient/  FrmClient (doctor / display terminal)
  ClinicShared/  ClinicMessage, ClinicProtocol (framing), HubConnection (client side of a connection)
```
