# Live Discussion Notes — CS312 Clinic Management System

Paths are relative to `ClinicManagementSystem/ClinicManagementSystem/`.

## 1. ExecuteReader vs ExecuteScalar vs ExecuteNonQuery

| Method | Returns | Used here |
|---|---|---|
| `ExecuteReader()` | a forward-only, read-only `SqlDataReader` stream of rows | Login (`Forms/FrmLogin.cs:131`), doctor/patient combo lookups (`Forms/FrmAppointments.cs:79`, `:100`), specialty filter list (`Forms/FrmDoctors.cs:114`) |
| `ExecuteScalar()` | the first column of the first row | Report KPI counts and revenue (`Forms/FrmReports.cs:109-137`), double-booking count (`DAL/AppointmentDAL.cs:121`), new IDs: `OUTPUT INSERTED.AppointmentId` (`DAL/AppointmentDAL.cs:186`) and `SELECT SCOPE_IDENTITY()` (`DAL/DoctorDAL.cs:119`, `DAL/PatientDAL.cs:119`) |
| `ExecuteNonQuery()` | number of rows affected | INSERT / UPDATE / DELETE: patients and doctors save/delete, appointment update, audit-log inserts |

## 2. Connected vs disconnected architecture

- **Connected** (`SqlDataReader`): keeps the connection open while reading. Best for small, one-pass reads. Login reads at most one row, so a reader is the lightest option, and the connection is closed right after (`using`).
- **Disconnected** (`SqlDataAdapter.Fill(DataTable)`): the adapter opens the connection, copies every row into memory, then closes it. The grid works on the in-memory `DataTable` with no open connection, so it supports sorting, binding and re-binding. Used for all main grids (`Forms/FrmPatients.cs:112`, `Forms/FrmDoctors.cs:80`, `Forms/FrmAppointments.cs:178`, `Forms/FrmReports.cs:158`).

## 3. Parameterized queries and SQL injection

All user input goes through typed parameters, e.g. `cmd.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;` (`Forms/FrmLogin.cs`). SQL Server receives the SQL text and the values separately, so a value can never change the query's structure.
Demo: logging in with username `admin' --` or `' OR 1=1 --` fails. The input is compared literally as a username, not executed as SQL. The only interpolated SQL fragments are compile-time constants (`ActiveStatusList`, the column name in `CountActive`), never user input.

## 4. `AppointmentDAL.Insert()` transaction walkthrough (`DAL/AppointmentDAL.cs:143`)

1. Open the connection, then `conn.BeginTransaction()`.
2. Inside the transaction, count active appointments for the same doctor/date/slot. If the slot is taken, `Rollback()` and return 0.
3. Command 1: `INSERT INTO Appointments ... OUTPUT INSERTED.AppointmentId`, which reads back the new ID.
4. Command 2: `INSERT INTO ClinicAuditLog` ("Appointment Booked", the logged-in user).
5. `tx.Commit()`. Both rows become permanent together.
6. On any exception: `tx.Rollback()` undoes Command 1 as well, then a friendly message is thrown (via `TranslateSqlException`).

Tested by forcing the audit insert to fail on a test database: no appointment row was left behind. `ChangeStatus` (`:272`) and `Cancel` (`:347`) follow the same pattern.

## 5. `SCOPE_IDENTITY()` vs `OUTPUT INSERTED`

- `SCOPE_IDENTITY()` returns the last identity value created **in the current scope** (unlike `@@IDENTITY`, it ignores IDs created by triggers). It needs a second statement after the INSERT (Doctors/Patients `Insert`).
- `OUTPUT INSERTED.Col` returns columns from the inserted row(s) as part of the INSERT statement itself. It can return several columns or rows and needs no second statement (`AppointmentDAL.Insert`). One caveat: a plain `OUTPUT` (without `INTO`) is not allowed on a table that has enabled triggers.

## 6. How BindingSource links DataTable and DataGridView

`DataTable → BindingSource → DataGridView` (`Forms/FrmPatients.cs:116-118`). The `BindingSource` is a middle layer that tracks the **current row** (`_bindingSource.Current` returns a `DataRowView`, used to fill the edit form when a row is selected), and supports filtering, sorting and change notification. After each Insert/Update/Delete the table is re-filled and re-bound, so the grid refreshes immediately.

## 7. SQL error numbers (`Database/DatabaseHelper.cs:184`)

| # | Meaning | Message shown |
|---|---|---|
| 2627 | Violation of a PRIMARY KEY / UNIQUE **constraint** (e.g. duplicate username) | "Duplicate record detected." |
| 2601 | Duplicate key in a UNIQUE **index** | same |
| 547 | FOREIGN KEY / CHECK constraint conflict (e.g. deleting a doctor who has appointments) | "Cannot delete this record because it is linked to existing appointments." |
| 4060 | Cannot open the requested database (doesn't exist / no access) | "Unable to connect to SQL Server LocalDB…" |
| 2, 53, -1 | Server not found / network or instance error | same |

## 8. Why unsalted SHA-256 is not production-grade

SHA-256 is fast and deterministic: the same password always gives the same hash. Attackers can precompute rainbow tables, spot users who share a password, and test billions of guesses per second on a GPU. Production systems use a **unique random salt per user** plus a **deliberately slow, tunable** algorithm: bcrypt, PBKDF2 (`Rfc2898DeriveBytes` in .NET, with 100k+ iterations) or Argon2.

## 9. Double-buffering and GDI+ flicker

Without double-buffering, each GDI+ call (background, shadow, gradient, text…) draws straight to the screen, so the user sees the partial frames: flicker. With `DoubleBuffered = true`, WinForms draws everything to an off-screen bitmap first and copies the finished frame to the screen in one step. `Panel.DoubleBuffered` is protected, so it is set through reflection (`Forms/FrmWaitingQueue.cs:52`, `Forms/FrmReports.cs:42`). The panels also call `Invalidate()` on resize and on data change to trigger a repaint.

## 10. Role-based UI hiding (`Forms/FrmMain.cs:45` ApplyUserSession)

After login, `FrmMain` receives the `User` (with the role from the database). `ApplyUserSession()` sets the role badge, hides `btnNavDoctors` and `btnNavReports` for non-admins, then `RestackSidebar()` (`:92`) moves the remaining buttons up so no gaps are left. The quick-action cards are built per role. Each child form adds its own checks, e.g. the doctor view of the Waiting Queue hides Check-In and Notify, and the doctor view of Patients hides Delete/New and makes personal fields read-only. `EnsureAdmin()` also blocks the Admin-only modules even when they are opened from code.

## 11. Startup: how the app gets a database on any machine (`DAL/DatabaseInitializer.cs`)

1. `TryStartLocalDb()` (`:26`) runs `sqllocaldb create` then `sqllocaldb start` with a hidden window and waits up to 15 s for each. A deleted instance gets recreated. `sqllocaldb` returns exit code 0 even on failure, so the code doesn't trust the exit code; it checks by actually connecting.
2. `GetWorkingServer()` (`Database/DatabaseHelper.cs:39`) tries LocalDB 5 times, 1 s apart (a cold start can take a few seconds), then `.\SQLEXPRESS`, `localhost`, `.`, `(localdb)\ProjectModels`. The "Database Notice" dialog appears only if all of them fail.
3. `EnsureDatabase()` (`:209`): database already exists → nothing to do. Its `.mdf` is still on disk (e.g. the instance was recreated) → `CREATE DATABASE … FOR ATTACH`, which brings the old data back (`FOR ATTACH_REBUILD_LOG` if the `.ldf` is gone). Otherwise `CREATE DATABASE`. If old files block that → create with time-stamped file names.
4. Why are the names in `CREATE DATABASE` not `@parameters`? T-SQL doesn't allow parameters for database names or file paths in DDL. So the values are escaped (`[name]`, `N'path'` with quotes doubled), and they never come from user input. Queries that *can* use parameters do (`SELECT DB_ID(@db)`).
5. `InitializeDatabase()` runs once per app run (no second dialog). `ResetResolvedServer()` clears that flag so a deliberate retry really probes again.
