# MUST Clinic — Clinic Management System

CS312 – Modern Development Tools: Final Integrated Project (Team 13), Misr University for Science & Technology (MUST).

## Table of Contents

**A. Problem Definition & Requirements**
[Project Name](#project-name) ·
[Project Description](#project-description) ·
[Problem Definition](#problem-definition) ·
[Project Objectives](#project-objectives) ·
[Target Users & Main Actors](#target-users--main-actors) ·
[Main Functional Requirements](#main-functional-requirements)

**B. Technical Documentation**
[Main Project Modules & Features](#main-project-modules--features) ·
[Technologies Used](#technologies-used) ·
[Requirements](#requirements) ·
[Build & Run Instructions](#build--run-instructions) ·
[Database Setup Instructions](#database-setup-instructions) ·
[Server Startup Instructions](#server-startup-instructions) ·
[Client Connection Instructions](#client-connection-instructions) ·
[Required IP Address & Port Configuration](#required-ip-address--port-configuration) ·
[Multithreading & Asynchronous Programming Features](#multithreading--asynchronous-programming-features) ·
[Network Application Features](#network-application-features) ·
[Demo Accounts](#demo-accounts) ·
[Quick Test for Evaluators](#quick-test-for-evaluators) ·
[Documentation](#documentation) ·
[Project Structure](#project-structure)

---

# A. Problem Definition & Requirements

## Project Name

**MUST Clinic — Clinic Management System**

## Project Description

A .NET 8 Windows Forms desktop application for a small Egyptian clinic: patient registry, doctor management, appointment booking with double-booking protection, a live waiting-room queue with printed-style tickets, and revenue/workload reports. Data is stored in SQL Server LocalDB and accessed with ADO.NET (`Microsoft.Data.SqlClient`).

A **Clinic Hub server** (`ClinicServer`) links the reception desk, doctor-room terminals and the waiting-room display over TCP, a **terminal app** (`ClinicClient`) serves doctors and displays, and background jobs with progress and cancellation keep the main app responsive.

## Problem Definition

A small clinic that works on paper or in spreadsheets has the same problems every day (full text: [docs/Project_Documentation.md, section 2](docs/Project_Documentation.md#2-problem-definition)):

- **Lost or duplicated patient records**: several copies of the same patient, outdated phone numbers, medical notes that are hard to find.
- **Double-booked doctors**: two receptionists can give the same doctor (or the same patient) the same time slot; the mistake is found only when both patients arrive.
- **No live waiting-room queue**: patients don't know their position, and reception can't see who has arrived, who is with a doctor and who has finished.
- **Slow reception ↔ doctor communication**: walking or phoning to say the next patient is waiting; no simple way for a doctor to say "ready".
- **No reliable statistics**: appointments per doctor, revenue per specialty and cancellations are counted by hand.
- **No access control**: a shared spreadsheet gives every user the same rights and keeps no record of who changed what.

The clinic needs one system that keeps a single correct copy of the data, prevents booking conflicts, shows the queue live, connects reception with the doctors' rooms, produces statistics on demand and gives each role only the access it needs.

## Project Objectives

- Keep **one central, consistent database** of patients, doctors and appointments, protected by keys, constraints and input validation.
- **Prevent double bookings** for both the doctor and the patient, and make every appointment change **atomic and audited** (transactions + audit log).
- Run a **live waiting-room queue** with ticket numbers, call-next and completion, and a printed-style ticket.
- **Connect reception, doctor rooms and the waiting-room display in real time** over TCP.
- Give the administrator **reports and statistics** (KPIs, charts, CSV export) without blocking the user interface.
- Enforce **role-based access** (Admin, Receptionist, Doctor) with hashed passwords.
- Stay **responsive and reliable**: database and network work runs off the UI thread, and every error is shown as a clear message instead of a crash.

## Target Users & Main Actors

| Actor | What it can do in the system | Where the rule is enforced |
|---|---|---|
| **Admin** | Everything: Doctors directory (add / edit / delete), Patients (add / edit / delete), Appointments (book / edit / cancel / delete cancelled) **plus the Rollback demo check box**, Waiting Queue (all actions), Reports & Statistics (KPIs, charts, CSV export, background history export). | `Forms/FrmMain.cs:189-191` (Doctors & Reports buttons visible only for Admin), `FrmMain.cs:594`, `FrmMain.cs:615` (`EnsureAdmin`), `Forms/FrmAppointments.cs:107` (demo check box) |
| **Receptionist** | Patients (add / edit / delete), Appointments (book / edit / cancel / delete cancelled), Waiting Queue: Check-In, Call Next, In Consultation, Complete, Notify Doctor. No Doctors directory, no Reports. | `FrmMain.cs:189-191`; queue buttons in `Forms/FrmWaitingQueue.cs:255-262` |
| **Doctor** | Patients: view, **Update Notes** only (personal details read-only, no add / delete). Appointments: same screen as the Receptionist. Waiting Queue: Call Next, In Consultation, Complete (no Check-In, no Notify Doctor). No Doctors directory, no Reports. | `Forms/FrmPatients.cs:23-50`, `Forms/FrmWaitingQueue.cs:45-51`, `FrmMain.cs:189-191` |
| **Doctor-room terminal** (`ClinicClient`, role *Doctor*) | Receives *Now calling* alerts, sends **Ready for Next Patient** to reception, requests the queue status, sends short notes. | `ClinicClient/FrmClient.cs:370-372`; server role check `ClinicServer/HubServer.cs:270` |
| **Waiting-room display** (`ClinicClient`, role *Display*) | Shows each patient called by reception (ticket, name, room, doctor), requests the queue status, sends short notes. Cannot send *Ready*. | `FrmClient.cs:370`; `HubServer.cs:270` |
| **Hub operator** (whoever runs `ClinicServer`) | Starts / stops the hub, sees connected terminals and the log, sends **Broadcast to All** and **Send to Selected** announcements (terminals cannot send announcements). | `ClinicServer/FrmServer.cs`; `HubServer.cs:329-331` |
| **Patients** (beneficiaries, not users) | Benefit from no double bookings, a numbered ticket, a visible queue on the display and kept medical notes. | – |

Only a Reception terminal may call patients (`HubServer.cs:252`) and only a Doctor terminal may send *Ready* (`HubServer.cs:270`).

## Main Functional Requirements

1. **Login with roles**: sign-in with SHA-256 password hashes; the sidebar, buttons and editable fields depend on the role (Admin / Receptionist / Doctor).
2. **Patients CRUD**: register, edit, delete (with confirmation), live search by name / phone / address, gender filter, validation (Egyptian mobile numbers, date of birth, required fields); a patient linked to appointments cannot be deleted.
3. **Doctors CRUD** (Admin): add, edit, delete, search and specialty filter, validation (phone, e-mail, fee > 0, working days).
4. **Appointments**: book, edit / reschedule, cancel, delete cancelled records; **double-booking protection** for both the doctor and the patient; working-day warning; notes; search and status / date filters.
5. **Transactions & audit**: every appointment change is written together with a `ClinicAuditLog` row in one `SqlTransaction` (commit / rollback), with an Admin-only rollback demo.
6. **Waiting queue / check-in**: Check-In gives the next ticket number, *Call Next* / *In Consultation* / *Complete* move the patient on, KPI cards and estimated waits, a GDI+ printed-style ticket.
7. **Reports**: five KPIs, four GDI+ chart views, a per-specialty / per-doctor breakdown and CSV export (Admin).
8. **Background export with progress and Cancel**: the full appointment history is exported on a worker thread with a progress bar; Cancel stops it and deletes the partial file.
9. **Live Clinic Hub**: TCP server + doctor / display terminals; *Now calling* alerts, *Ready for Next Patient*, queue status from the database, notes, announcements, live list of connected terminals, automatic reconnect of the reception desk.
10. **Reliability**: friendly error messages for database and network failures; the app keeps working when the hub is offline.

---

# B. Technical Documentation

## Main Project Modules & Features

The solution (`ClinicManagementSystem/ClinicManagementSystem.sln`) has four projects:

| Project | Type | Purpose |
|---|---|---|
| `ClinicManagementSystem` | WinForms app | The clinic app (reception, admin, doctors). Connects to the hub as the **Reception** terminal. |
| `ClinicServer` | WinForms app | The hub: accepts terminals, routes messages, answers queue-status queries from the database. |
| `ClinicClient` | WinForms app | Doctor-room terminal or waiting-room display. |
| `ClinicShared` | Class library | The message model, framing (`ClinicProtocol`) and client connection (`HubConnection`) shared by all three. |

**Features**

- **Authentication & roles**: SHA-256 password hashes, parameterized login via `SqlDataReader`, and a role-based sidebar (Doctors and Reports are Admin-only; doctors cannot delete patients or edit their personal details).
- **Patients / Doctors CRUD**: live search and filters, validation (Egyptian mobile numbers, email, fee > 0, date of birth), confirmation before delete, and foreign-key-aware error messages.
- **Appointments**: book, edit/reschedule, cancel and delete; double-booking checks for both doctor and patient; working-day warnings; notes.
- **Transactions**: booking, status changes, cancellation and deletion each run in a `SqlTransaction` together with a `ClinicAuditLog` entry (commit / rollback).
- **Rollback demo (Admin only)**: on the Appointments screen, tick *"Demo: simulate audit-log failure (tests Rollback)"* under the booking buttons and book an appointment. The audit-log insert then fails with a real SQL Server error 515, `tx.Rollback()` undoes the appointment insert, and neither row is saved. Untick it to book normally.
- **Rows-affected checks**: updates and deletes read the `ExecuteNonQuery()` result; if 0 rows changed (the record was removed meanwhile) the user is told and the list is reloaded.
- **Waiting queue**: check-in with sequential ticket numbers, *Call Next* (lowest waiting ticket) / *In Consultation* (the selected waiting patient, e.g. an urgent case), *Complete*, estimated wait times.
- **GDI+ graphics**: a custom-drawn queue ticket (rounded card, gradient header, drop shadow, dashed cut lines, status pill) and a custom bar chart (gradient bars, grid lines, rotated axis title); both panels are double-buffered.
- **Async/await**: database calls run on `Task.Run` so the UI stays responsive.
- **Reports**: five KPIs in EGP (total appointments, revenue, most visited specialty, completed / cancelled, average fee of completed visits via SQL `AVG`), specialty / revenue / workload / outcome charts, and CSV export. The tabular data is filled into one `DataSet` ("ClinicReport") with two `DataTable`s: `DoctorBreakdown` and `ByStatus`.
- **Modern UI**: one shared theme (`UI/Theme.cs`) for colours, fonts, flat buttons, card panels, styled grids with status pills, and layouts that fit both a maximized window and a 1366×768 screen. Styling is applied at runtime; the Designer files are unchanged.

## Technologies Used

| Area | Technology (versions from the `.csproj` / `.sln` files) |
|---|---|
| Language & framework | C#, **.NET 8** (`net8.0-windows` for the three apps, `net8.0` for `ClinicShared`) |
| User interface | **Windows Forms** (`UseWindowsForms`), custom theme, owner-draw, double buffering |
| Graphics | **GDI+** (`System.Drawing`, `System.Drawing.Drawing2D`): `LinearGradientBrush`, `GraphicsPath`, transforms |
| Database | **SQL Server Express LocalDB** (`(localdb)\MSSQLLocalDB`, database `ClinicManagementDB`); fallback `.\SQLEXPRESS` / `localhost` |
| Data access | **ADO.NET** with **`Microsoft.Data.SqlClient` 5.2.2** (NuGet; `ClinicManagementSystem` and `ClinicServer`): `SqlConnection`, parameterized `SqlCommand`, `SqlDataReader`, `SqlDataAdapter`, `DataSet` / `DataTable`, `SqlTransaction`, `BindingSource` |
| Networking | **TCP**: `TcpListener` / `TcpClient`, `NetworkStream`, length-prefixed frames |
| Serialization | **JSON** with `System.Text.Json` (part of .NET 8, no extra package) |
| Concurrency | `async` / `await`, `Task` / `Task.Run`, `Task.WhenAll`, `Thread` (background monitor), `Parallel.ForEach` + `lock`, `SemaphoreSlim`, `CancellationToken` / `CancellationTokenSource`, `IProgress<int>` / `Progress<int>` |
| Tools | **Visual Studio 2022** (solution format 12.00, VS version 17), .NET SDK CLI (`dotnet build` / `dotnet run`), **Git / GitHub** |

## Requirements

- Windows 10/11
- .NET 8 SDK (or Visual Studio 2022 with the ".NET desktop development" workload)
- SQL Server Express **LocalDB** (installed with Visual Studio's "Data storage and processing" workload), or any local SQL Server (`.\SQLEXPRESS` / `localhost`)

## Build & Run Instructions

From the repository root:

```
dotnet build ClinicManagementSystem/ClinicManagementSystem.sln
```

**Visual Studio, all apps at once:** open `ClinicManagementSystem/ClinicManagementSystem.sln`, right-click the solution → **Configure Startup Projects…** → **Multiple startup projects**, set **ClinicServer**, **ClinicManagementSystem** and **ClinicClient** to *Start* (ClinicServer first; ClinicShared stays *None*), then press **F5**. To get a second terminal (e.g. a doctor *and* a display), right-click ClinicClient → **Debug → Start New Instance**.

**Command line** (one terminal per app, from the repository root):

```
dotnet run --project ClinicManagementSystem/ClinicServer
dotnet run --project ClinicManagementSystem/ClinicManagementSystem
dotnet run --project ClinicManagementSystem/ClinicClient
dotnet run --project ClinicManagementSystem/ClinicClient -- --role Display --name "Waiting room display"
```

The order does not matter: the clinic app keeps working without the hub and connects to it automatically once it is started.

## Database Setup Instructions

1. If LocalDB is not installed, run `ClinicManagementSystem/ClinicManagementSystem/Install_LocalDB.bat` **as Administrator**. It downloads and installs LocalDB 2019 and starts the `MSSQLLocalDB` instance.
2. Start the clinic app. The login window appears at once with *"Connecting to database…"* while, in the background, the app starts LocalDB if needed, finds a working SQL Server instance (`(localdb)\MSSQLLocalDB` → `.\SQLEXPRESS` → `localhost`), creates the `ClinicManagementDB` database and its tables, and seeds sample Egyptian data. **Sign In** is enabled when that has finished. Running it again never duplicates data.

The full schema and sample data are also available as a standalone script: `ClinicManagementSystem/ClinicManagementSystem/Database/ClinicManagementDB.sql` (run it against `master` in SSMS or Visual Studio's SQL Server Object Explorer). ClinicServer uses the same database (read-only) for queue-status replies.

## Server Startup Instructions

1. Run **ClinicServer**.
2. Choose **Listen on**: `127.0.0.1 (this PC only)` when every app runs on this computer, or `0.0.0.0 (all network adapters / LAN)` to accept terminals from other PCs. Choose the **Port** (default `5050`, 1024–65535).
3. Press **Start Server**. The status pill shows *Listening on …*; the hint on the right shows this PC's LAN address for the other machines.

The server window shows the connected terminals (name, role, endpoint, connection time, messages in/out), counters (connected, total connections, messages in/out, uptime) and a colour-coded log. **Broadcast to All** sends an announcement to every terminal; **Send to Selected** sends it to the terminal selected in the grid. **Stop Server** says goodbye to every terminal, closes all connections and frees the port; it can be started again. If the port is already in use the server says so and stays stopped.

## Client Connection Instructions

**Reception (clinic app).** Nothing to do: after login the app connects to the hub as *"Reception – {user}"* and the pill in the header shows *Connected* / *Reconnecting* / *Offline*. While the hub is offline it retries every 5 seconds. On the **Waiting Queue**, *Call Next* and *In Consultation* (call the selected waiting patient) send the call to every doctor terminal and display. A doctor pressing *Ready for Next Patient* appears as a banner in the clinic app. Logout and closing the app disconnect cleanly. Without the hub, all queue features still work; only the live alerts are skipped. By default it connects to `127.0.0.1:5050`; to use a hub on another PC set the environment variable `CLINIC_HUB=192.168.1.20:5050` before starting the app.

**Doctor terminal / waiting-room display (ClinicClient).** Enter the server address and port, a terminal name (e.g. *Dr. Heba – Room 3*), pick the role **Doctor** or **Display**, and press **Connect** (a connection attempt gives up after 5 seconds with a clear reason). Then:

- *Now calling* banner: shows each patient called by reception (ticket, name, room, doctor).
- **Ready for Next Patient** (Doctor): tells reception the room is free; an error is shown if no reception is connected.
- **Request Queue Status**: today's waiting / in consultation / completed counts, read from the database by the server.
- **Send**: a short note to the other terminals.
- *Message History* lists everything sent and received; *Connected Terminals* lists who is online.

Command-line defaults are accepted: `--host`, `--port`, `--name`, `--role Doctor|Display`.

## Required IP Address & Port Configuration

- Same PC: server on `127.0.0.1`, clients connect to `127.0.0.1`, port `5050`.
- Several PCs on one network: start the server with **Listen on `0.0.0.0`**, then connect clients to the server's LAN address (shown in the server window, e.g. `192.168.1.51`) and the same port. Set `CLINIC_HUB=<server-ip>:5050` for the clinic app on the other PC.
- Windows Firewall asks the first time the server listens on the network; allow it on **Private** networks. To add the rule by hand (Administrator PowerShell):

  ```
  New-NetFirewallRule -DisplayName "Clinic Hub 5050" -Direction Inbound -Protocol TCP -LocalPort 5050 -Action Allow -Profile Private
  ```
- Typical errors and their meaning: *connection refused* → the server is not started or uses another port; *timed out* → wrong IP or the firewall blocks the port; *port already in use* (server) → another program, or another server instance, is using that port.

## Multithreading & Asynchronous Programming Features

- **Background export with progress and cancel** (Reports → *Export Full History…*): async ADO.NET load, totals computed in parallel, CSV written row by row on a worker thread. Progress is reported with `IProgress<int>` / `Progress<int>` to a ProgressBar, a percentage and a status line (*Ready → Processing → In progress n / total → Completed / Cancelled / Failed*). **Cancel** uses a `CancellationTokenSource`; the worker calls `ThrowIfCancellationRequested` for every row. A cancelled or failed export deletes its partial file, and the export can be run again at once. The rest of the app stays usable meanwhile. (`Services/HistoryExportService.cs`, `Forms/FrmReports.cs`)
- **Parallel processing with a lock**: `Parallel.ForEach` computes the per-status counts and per-doctor revenue on several threads; the shared totals are updated inside `lock` so no update is lost.
- **Non-blocking start-up**: the login window appears immediately; database start-up runs with `await Task.Run(...)` and *Sign In* stays disabled until it has finished. Reports and the waiting queue load their SQL off the UI thread.
- **Server threads**: one asynchronous receive loop per connected terminal (`Task.Run`), a `lock` around the shared client list, a `SemaphoreSlim` per connection so two threads never write to the same socket at once, broadcasts with `Task.WhenAll`, and an explicit background `Thread` that refreshes uptime and counters every second.
- **Safe UI updates**: every network or worker callback reaches the controls through `InvokeRequired` + `BeginInvoke` (`UI/UiThread.RunOnUi` in the clinic app, `OnUi` in the server). Cross-thread checks stay enabled; there are no blocking waits (`.Wait()`, `.Result`, `Thread.Sleep`) on a UI thread.

## Network Application Features

- **Protocol** (`ClinicShared`): each message is a JSON object (`ClinicMessage`) sent as one *frame*: a 4-byte big-endian length followed by that many bytes of UTF-8 JSON (maximum 64 KB). Framing is needed because TCP is a byte stream: one `Read` can return half a message or two messages together.
- **Message types**: `HELLO` / `WELCOME` (handshake with name and role), `ACK`, `ERROR`, `CALL_PATIENT` (reception → doctors and displays), `READY_FOR_NEXT` (doctor → reception), `QUEUE_STATUS` / `QUEUE_STATUS_REPLY` (database query on the server), `ANNOUNCEMENT` (server → terminals), `TEXT` (note between terminals), `CLIENT_LIST` (who is online, sent on every change), `BYE` (clean disconnect).
- **Server**: `TcpListener` with exclusive port use, many simultaneous terminals, role checks (only Reception may call patients, only a Doctor may send Ready), a 10-second limit for the `HELLO`, clean handling of abrupt disconnects, invalid or oversized frames, graceful stop and restart.
- **Clients**: connect timeout, a write lock per connection, request/reply matching by message id (`ReplyTo`) with a timeout, automatic reconnect in the clinic app, and clear messages for refused / timed out / unknown host / server closed.

## Demo Accounts

| Role         | Username       | Password   | Access |
|--------------|----------------|------------|--------|
| Admin        | `admin`        | `admin123` | All modules |
| Receptionist | `receptionist` | `rec123`   | Patients, Appointments, Waiting Queue (check-in, paging) |
| Doctor       | `doctor`       | `doc123`   | Appointments, Waiting Queue (call / complete), patient medical notes |

Extra seeded accounts: `reception` / `rec123` (Receptionist), `dr.tarek` / `doc123` (Doctor).

## Quick Test for Evaluators

About 5 minutes, everything on one PC:

1. Start **ClinicServer**, keep *Listen on* `127.0.0.1` and port `5050`, press **Start Server**.
2. Start **ClinicManagementSystem**, wait until **Sign In** is enabled, log in as `admin` / `admin123`. The header pill turns *Connected* and the server lists *Reception – admin*.
3. Start **ClinicClient** twice: one with role **Doctor** (name e.g. *Dr. Hossam – Room 5*), one with role **Display**; press **Connect** in each. Both appear in *Connected Terminals* in the server and in each terminal.
4. In the clinic app: **Appointments** → pick a patient and **Dr. Hossam Badawy** (works every day except Friday, so no working-day warning), today's date and a free time slot → **Confirm Booking**.
5. **Waiting Queue** → select that patient → **Check-In** (a ticket number is given and drawn on the ticket) → **Call Next**. Both terminals show *Now calling …*.
6. In the Doctor terminal press **Ready for Next Patient** → a green banner appears in the clinic app.
7. In either terminal press **Request Queue Status** → waiting / in consultation / completed counts for today.
8. In the server type a message → **Broadcast to All** → it appears in both terminals and as a banner in the clinic app.
9. In the clinic app: **Reports & Statistics** → **Export Full History…** → choose a file → while the progress bar runs, the rest of the app stays usable → press **Cancel**: status *Cancelled* and the partial file is deleted. Run it again to completion.
10. Optional: **Stop Server** → the clinic app shows *Reconnecting*; **Start Server** → it reconnects by itself within about 5 seconds.

## Documentation

The full project documentation (introduction, problem definition, proposed solution, GUI, events, visualization and database design) is in the `docs` folder:

- [docs/Project_Documentation.pdf](docs/Project_Documentation.pdf): printable version (A4)
- [docs/Project_Documentation.md](docs/Project_Documentation.md): the same content, readable on GitHub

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
