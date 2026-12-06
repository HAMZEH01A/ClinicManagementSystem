# MUST Clinic — Clinic Management System

CS312 (ADO.NET & Complete Database-Driven Application) project, Misr University for Science & Technology (MUST).

A .NET 8 Windows Forms desktop application for a small Egyptian clinic: patient registry, doctor management, appointment booking with double-booking protection, a live waiting-room queue with printed-style tickets, and revenue/workload reports. Data is stored in SQL Server LocalDB and accessed with ADO.NET (`Microsoft.Data.SqlClient`).

## Requirements

- Windows 10/11
- .NET 8 SDK (or Visual Studio 2022 with the ".NET desktop development" workload)
- SQL Server Express **LocalDB** (installed with Visual Studio's "Data storage and processing" workload), or any local SQL Server (`.\SQLEXPRESS` / `localhost`)

## Setup & Run

1. Clone the repository and open `ClinicManagementSystem/ClinicManagementSystem.sln` in Visual Studio.
2. If LocalDB is not installed, run `ClinicManagementSystem/ClinicManagementSystem/Install_LocalDB.bat` **as Administrator**. It downloads and installs LocalDB 2019 and starts the `MSSQLLocalDB` instance.
3. Press **F5** (or run `dotnet run --project ClinicManagementSystem/ClinicManagementSystem`).

On first launch the app starts LocalDB if needed, finds a working SQL Server instance (`(localdb)\MSSQLLocalDB` → `.\SQLEXPRESS` → `localhost`), creates the `ClinicManagementDB` database and its tables, and seeds sample Egyptian data. Running it again never duplicates data.

The full schema and sample data are also available as a standalone script: `ClinicManagementSystem/ClinicManagementSystem/Database/ClinicManagementDB.sql` (run it against `master` in SSMS or Visual Studio's SQL Server Object Explorer).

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
- **TCP client-server**: a `TcpListener` notification server on `127.0.0.1:5050` shows live "Now calling…" banners; the Waiting Queue sends messages with `TcpClient`.
- **Async/await**: database calls run on `Task.Run` so the UI stays responsive.
- **Reports**: five KPIs in EGP (total appointments, revenue, most visited specialty, completed / cancelled, average fee of completed visits via SQL `AVG`), specialty / revenue / workload / outcome charts, and CSV export. The tabular data is filled into one `DataSet` ("ClinicReport") with two `DataTable`s: `DoctorBreakdown` and `ByStatus`.
- **Modern UI**: one shared theme (`UI/Theme.cs`) for colours, fonts, flat buttons, card panels, styled grids with status pills, and layouts that fit both a maximized window and a 1366×768 screen. Styling is applied at runtime; the Designer files are unchanged.

## Project Structure

```
ClinicManagementSystem/ClinicManagementSystem/
  Forms/      WinForms screens (Login, Main, Patients, Doctors, Appointments, WaitingQueue, Reports)
  DAL/        Data access classes + DatabaseInitializer (schema creation & seeding)
  Database/   DatabaseHelper (connection strings, hashing, error translation) + ClinicManagementDB.sql
  Models/     Entity classes (Person, Patient, Doctor, Appointment, User, report models)
  Services/   ClinicSocketService (TCP notification server/client)
  UI/         Theme (palette, fonts and styling/layout helpers used by every form)
```
