# Clinic Management System: Project Documentation

**Modern Development Tools** · **CS312** · **Team 13**

The printable version of this document is [Project_Documentation.pdf](Project_Documentation.pdf).

## Table of Contents

1. [Introduction](#1-introduction)
2. [Problem Definition](#2-problem-definition)
3. [Proposed Solution](#3-proposed-solution)
4. [Delivered Phases](#4-delivered-phases)
   - [4.1 GUI (Graphical User Interface)](#41-gui-graphical-user-interface)
   - [4.2 Events](#42-events)
   - [4.3 Visualization](#43-visualization)
   - [4.4 Database Design](#44-database-design)
5. [Conclusion](#5-conclusion)

## 1. Introduction

The **Clinic Management System** is a desktop application for a small Egyptian outpatient clinic. It replaces paper registers and spreadsheets with one shared database and one application. The receptionist, the doctors and the clinic administrator all work in it, each with their own permissions.

**Users and roles**

| Role | What the role does in the system |
|---|---|
| **Admin** | Full access: manages doctors (profiles, specialties, working days, fees), patients and appointments, and reads the reports and statistics. |
| **Receptionist** | Registers patients, books and cancels appointments, checks patients in on arrival and runs the waiting-room queue. |
| **Doctor** | Sees the day's appointments and the queue, calls the next patient, completes visits and updates patients' medical notes (but cannot edit personal details or delete records). |

**Main capabilities**

- Sign-in with role-based access (the sidebar and the buttons depend on the role).
- Patients registry and doctors directory with search, filters, validation and safe delete.
- Appointment booking, rescheduling and cancellation with double-booking protection for both the doctor and the patient.
- A live waiting-room queue with sequential ticket numbers and a printed-style ticket drawn with GDI+.
- Reports and clinic statistics: KPI cards, a GDI+ bar chart and CSV export, including a background export with progress and cancellation.
- The **Clinic Hub**: a TCP server that links the reception desk, doctor-room terminals and a waiting-room display in real time.

**Technologies used**

| Area | Technology |
|---|---|
| Language and platform | C# on .NET 8 |
| User interface | Windows Forms with a shared theme (`UI/Theme.cs`) |
| Custom graphics | GDI+ (`System.Drawing`, `System.Drawing.Drawing2D`) |
| Database | SQL Server Express **LocalDB** (`ClinicManagementDB`) |
| Data access | ADO.NET (`Microsoft.Data.SqlClient`): `SqlConnection`, parameterized `SqlCommand`, `SqlDataReader`, `SqlTransaction`, `DataSet` / `DataTable` |
| Networking | TCP sockets (`TcpListener`, `TcpClient`) with a length-prefixed JSON protocol |
| Concurrency | `async` / `await`, `Task.Run`, `Parallel.ForEach` with `lock`, `CancellationTokenSource`, `IProgress<T>`, a background `Thread` on the server |

The solution has four projects: `ClinicManagementSystem` (main application), `ClinicServer` (hub), `ClinicClient` (terminal or display) and `ClinicShared` (shared protocol).

## 2. Problem Definition

A small clinic that works on paper or in spreadsheets runs into the same problems every day:

1. **Lost or duplicated patient records.** Patient cards are kept in folders or in several spreadsheet copies. The same patient is registered twice with different spellings, a phone number changes in one copy but not in the other, and medical notes are hard to find when the patient is in the room.
2. **Double-booked doctors.** When appointments are written in a notebook, two receptionists can give the same doctor the same time slot, or one patient can be booked with two doctors at the same time. The mistake is found only when both patients arrive.
3. **No live waiting-room queue.** Patients do not know their position or how long they will wait. Reception cannot see at a glance who has arrived, who is with a doctor and who has finished.
4. **Slow communication between reception and doctors.** Reception has to walk to the doctor's room or phone to say that the next patient is waiting, and the doctor has no simple way to say "I am ready for the next patient". Announcements to all rooms are made by hand.
5. **No reliable statistics.** Without structured data the clinic cannot answer simple questions: How many appointments did each doctor have this month? How much revenue did each specialty bring in? How many appointments were cancelled? Counting by hand is slow and error-prone.
6. **No access control between staff roles.** A shared spreadsheet gives every user the same rights. A receptionist can change a doctor's fee, and anyone can delete or overwrite medical notes, with no record of who changed what.

The clinic needs one system that keeps a single correct copy of the data, prevents booking conflicts, shows the queue live, connects reception with the doctors' rooms, produces statistics on demand and gives each role only the access it needs.

## 3. Proposed Solution

The Clinic Management System addresses each problem with a specific feature:

| Problem | How the system solves it |
|---|---|
| Lost or duplicated records | One central SQL Server database (`ClinicManagementDB`) with primary keys, foreign keys, `CHECK` and `UNIQUE` constraints. Forms validate input (required fields, Egyptian mobile numbers, e-mail format, fee > 0, date of birth) before anything is saved. Live search finds a patient by name or phone before a new record is created. |
| Double-booked doctors | Before a booking is saved the application checks both the doctor (`DoctorHasConflict`) and the patient (`PatientHasConflict`) for the same date and time slot. Booking, status changes, cancellation and deletion each run in a `SqlTransaction` together with an audit-log entry, so either both rows are written or neither is. |
| No live queue | The **Waiting Room Queue** screen: Check-In gives the patient the next ticket number (#01, #02, …), *Call Next* moves the lowest waiting ticket to *In Consultation*, *Complete* finishes the visit. KPI cards show waiting, in consultation and completed counts; a printed-style ticket is drawn with GDI+. |
| Slow reception ↔ doctor communication | The **Clinic Hub** (`ClinicServer`) connects the main application (as *Reception*), doctor-room terminals and the waiting-room display over TCP. Calls, *Ready for Next Patient*, notes, announcements and queue-status requests travel instantly. |
| No statistics | The **Reports & Clinic Statistics** screen: five KPI cards, four chart types drawn with GDI+, a per-specialty / per-doctor breakdown and CSV export. A background export writes the full history with a progress bar and a Cancel button. |
| No access control | Sign-in with SHA-256 password hashes and three roles. The sidebar, the buttons and the editable fields depend on the role (for example, Doctors and Reports are Admin-only; a doctor can only update medical notes). Every appointment action is recorded in `ClinicAuditLog` with the user name. |
| Slow, frozen screens | Database work runs off the UI thread (`async` / `await`, `Task.Run`), so the window stays responsive. The login window appears at once and shows *Connecting to database…* while the database is prepared in the background. |

**Architecture.** Figure 1 shows how the parts fit together. The WinForms application talks to SQL Server LocalDB through its data-access layer (ADO.NET). The same application also connects as the *Reception* terminal to the Clinic Hub server, which relays messages between the reception desk, the doctor-room terminals and the waiting-room display. The hub reads the database (read-only) to answer queue-status requests. All three programs share the message format and the framing code in `ClinicShared`.

![Figure 1: System architecture](images/architecture.svg)

*Figure 1: System architecture. The WinForms application uses ADO.NET to reach SQL Server LocalDB, and the Clinic Hub links it with the terminals over TCP.*

## 4. Delivered Phases

The project was delivered in three phases. Each phase builds on the previous one:

- **Phase 1: GUI and event-driven design.** All Windows Forms screens, the shared theme, role-based navigation, input validation and the GDI+ visualizations (queue ticket and bar chart).
- **Phase 2: Database-driven application.** The SQL Server database with constraints, the ADO.NET data-access layer (parameterized commands, readers, `DataSet` / `DataTable`), transactions with commit and rollback, audit logging and the reports.
- **Phase 3: Multithreading and networking.** Asynchronous database access, the background export with progress and cancellation, parallel totals with a `lock`, and the TCP Clinic Hub with its server and client terminals.

The following subsections describe the delivered work by topic: the GUI (4.1), the events (4.2), the visualizations (4.3) and the database design (4.4).

### 4.1 GUI (Graphical User Interface)

All screenshots in this section were taken from the Release build with fictional sample data.

#### 4.1.1 Login

![Figure 2: Login screen while connecting to the database](images/login_connecting.png)

*Figure 2: Login screen in the "Connecting to database…" state.*

- **Purpose:** identifies the user and his or her role before any data is shown.
- **Main controls:** `txtUsername`, `txtPassword`, `chkShowPassword` (Show password), `btnLogin` (Sign In), `lblStatus` (status and error line).
- **Behaviour:** the window appears immediately. In the background the application starts LocalDB if needed, finds a working SQL Server instance, creates or attaches the database and seeds sample data. Meanwhile the status line says *Connecting to database…* and *Sign In* is disabled (Figure 2). Pressing Enter in either text box also signs in. Wrong credentials show *Invalid username or password.*
- **Who uses it:** everyone (Admin, Doctor, Receptionist).

#### 4.1.2 Main window and dashboard

![Figure 3: Main window with the Admin dashboard](images/main_dashboard_admin.png)

*Figure 3: Main window (Admin). Sidebar on the left, header with the live-alerts pill, and the dashboard with KPI cards, quick actions and today's appointments.*

- **Purpose:** the shell of the application. All modules open inside its content area, so the user never juggles several windows.
- **Sidebar:** the clinic name and the navigation buttons grouped as *Main Modules* (Dashboard, Doctors, Patients Registry) and *Clinic Operations* (Appointments, Waiting Queue, Reports & Statistics), with **Logout** at the bottom. The active module is highlighted in teal. Buttons the role may not use are hidden (Section 4.1.10).
- **Header:** the application title and the **live-alerts pill**, which shows the state of the link to the Clinic Hub: *Connected to 127.0.0.1:5050* (green), *Reconnecting* or *Offline – server not running*. The date, a live clock and *Logged in as …* appear on wider screens.
- **Dashboard:** four **KPI cards** (Today's Appointments, Waiting in Queue, Completed Today, and Active Doctors for the Admin or Registered Patients for the other roles), role-specific **quick-action cards** with an *Open* button, and the **Today's Appointments & Queue Status** grid with coloured status pills. Double-clicking a row opens the Waiting Queue (for a patient who is waiting or in consultation) or the Appointments screen.
- **Live alerts:** messages from the hub appear as a banner under the header (Figure 4): a doctor's *Ready for next patient*, a note, or an announcement from the server. Clicking the banner dismisses it; it also hides itself after 10 seconds (`timerBanner`).
- **Who uses it:** all roles; the content depends on the role.

![Figure 4: Live alert banner](images/live_alert_banner.png)

*Figure 4: A live announcement from the Clinic Hub shown as a banner under the header (here on the Waiting Queue screen).*

#### 4.1.3 Patients Registry

![Figure 5: Patients Registry (Admin)](images/patients_admin.png)

*Figure 5: Patients Registry as seen by the Admin or Receptionist. The selected record is loaded into the form on the right.*

- **Purpose:** register patients and keep their personal and medical information up to date.
- **Main controls:** search box (`txtSearch`, by name or phone), gender filter (`cmbFilterGender`), **Reset**, **Add Patient**, **Refresh**, the patients grid (`dgvPatients`) and the *Patient Details* form: full name, gender, date of birth, phone, address and medical history notes, with **Save / Update Patient**, **Delete** and **Clear**. The total count is shown at the top right.
- **Validation:** required fields, an Egyptian mobile number (`01` + 0/1/2/5 + 8 digits) and a valid date of birth. Delete asks for confirmation and explains when the patient still has appointments (foreign key).
- **Who uses it:** Admin and Receptionist (full editing). Doctors get the restricted view in Figure 6.

![Figure 6: Patients Registry, Doctor view](images/patients_doctor_view.png)

*Figure 6: Doctor view of the Patients Registry. Name, gender, date of birth, phone and address are read-only, there is no Add or Delete, and the save button becomes "Update Notes".*

#### 4.1.4 Doctors Directory

![Figure 7: Doctors Directory](images/doctors_directory.png)

*Figure 7: Doctors Directory (Admin only).*

- **Purpose:** manage the clinic's medical staff.
- **Main controls:** search box (name or phone), specialty filter (`cmbFilterSpecialty`), **Reset**, **Add Doctor**, **Refresh**, the doctors grid (`dgvDoctors`) and the form: full name, specialty, phone, e-mail, working days and consultation fee (EGP), with **Save Doctor**, **Delete** and **Clear**.
- **Validation:** required fields, phone and e-mail format, fee greater than zero. A doctor with appointments cannot be deleted; the user is told why.
- **Who uses it:** Admin only.

#### 4.1.5 Appointments Booking & Cancellation

![Figure 8: Appointments Booking & Cancellation](images/appointments.png)

*Figure 8: Appointments screen with the status pills in the grid and the "Book New Appointment" form.*

- **Purpose:** book, reschedule, cancel and review appointments.
- **Main controls:** search by patient or doctor name, status filter (`cmbFilterStatus`), date filter (check box + date picker), **Reset**, **Book Appointment**, **Cancel Selected**, **Refresh**, and the appointments grid (`dgvAppointments`) with ID, patient, doctor, specialty, date, time slot, status and fee.
- **Booking form:** patient, doctor, date, time slot, status and *Reason for Visit / Notes*, with **Confirm Booking**, **Cancel** and **Clear**. Selecting a row loads it into the form for editing or rescheduling.
- **Status pills:** each status has its own colour: *Scheduled* blue, *Waiting* amber, *In Consultation* teal, *Completed* green, *Cancelled* red (Section 4.3.4).
- **Safety:** the doctor and the patient are both checked for conflicts before saving, a warning is shown if the doctor does not work on the chosen day, and each change is saved in a transaction with an audit-log entry. An Admin-only check box (*Demo: simulate audit-log failure*) shows the rollback in action.
- **Who uses it:** all roles; only the rollback demo check box is limited to the Admin.

#### 4.1.6 Waiting Room Queue

![Figure 9: Waiting Room Queue with a ticket preview](images/waiting_queue.png)

*Figure 9: Live Waiting Room Queue (Receptionist / Admin view) with the GDI+ ticket preview of the selected patient.*

- **Purpose:** run today's queue from arrival to the end of the visit.
- **Main controls:** **Check-In** (Scheduled → Waiting, assigns the next ticket number), **Call Next** (lowest waiting ticket → In Consultation and a live call to the terminals), **In Consultation** (calls the selected waiting patient out of order), **Complete** (In Consultation → Completed), **Notify Doctor** (sends a note to the doctor-room terminals), **Refresh**.
- **KPI cards:** *Currently Waiting*, *In Consultation* (ticket and name) and *Completed Today*.
- **Grid:** ticket number, patient, doctor, arrival time, estimated wait (*Now*, *Next*, *~15 min*, …) and status.
- **Ticket preview:** the selected patient's ticket, drawn with GDI+ (Section 4.3.1).
- **Hub status line:** the result of each live call, for example *Live alert: #02 … called. Call sent to 1 terminal(s).*
- **Who uses it:** Receptionist and Admin (all buttons). Doctors get the *Doctor View* in Figure 10, without Check-In.

![Figure 10: Waiting Room Queue, Doctor view](images/waiting_queue_doctor.png)

*Figure 10: Waiting Room Queue (Doctor View). Check-In and Notify Doctor are not shown.*

#### 4.1.7 Reports & Clinic Statistics

![Figure 11: Reports & Clinic Statistics](images/reports_specialty.png)

*Figure 11: Reports & Clinic Statistics with the KPI cards, the "Appointments by Specialty" chart and the per-specialty / per-doctor breakdown.*

- **Purpose:** give the administrator statistics on workload, outcomes and revenue for any date range.
- **Main controls:** **From** / **To** date pickers, **Report Type** (`cmbReportType`: Appointments by Specialty, Revenue per Doctor (EGP), Doctor Workload, Completed vs Cancelled), **Generate Report**, **Export / Print Summary** (CSV of the current report), the chart panel (`pnlChartCanvas`) and the breakdown grid (`dgvReportBreakdown`).
- **KPI cards:** Total Appointments, Est. Revenue (Completed), Most Visited Specialty, Completed / Cancelled and Avg Fee (Completed). Their meaning is explained in Section 4.3.3.
- **Background export:** the bar at the bottom holds **Export Full History…**, **Cancel**, a progress bar, a percentage and a status line. The export runs on worker threads while the rest of the application stays usable (Figures 12 and 13).
- **Who uses it:** Admin only.

![Figure 12: Background export in progress](images/reports_export_progress.png)

*Figure 12: "Export Full History" running in the background: progress bar, percentage and "In progress: 11 / 19 rows (58%)". Cancel is available.*

![Figure 13: Background export completed](images/reports_export_done.png)

*Figure 13: The export has finished. The status line shows the file name, the time taken and the totals computed in parallel.*

#### 4.1.8 ClinicServer (Clinic Hub)

![Figure 14: ClinicServer window](images/clinic_server.png)

*Figure 14: ClinicServer with three connected terminals (reception, a doctor room and the waiting-room display).*

- **Purpose:** the central TCP server that connects the clinic's terminals.
- **Main controls:** **Listen on** (`cmbBind`: *127.0.0.1 (this PC only)* or *0.0.0.0* for the local network), **Port** (`nudPort`, default 5050), **Start Server**, **Stop Server**, a hint with this PC's addresses, and the status pill (*Listening on …*).
- **KPI cards:** Status / Uptime, Connected Terminals, Total Connections, Messages In and Messages Out (refreshed every second by a background thread).
- **Connected Terminals grid:** terminal name, role, endpoint, connection time and messages in/out.
- **Broadcast Announcement:** a text box with **Broadcast to All** and **Send to Selected**.
- **Server Log:** a colour-coded, owner-drawn log of every connection and message, with **Clear Log**.
- **Who uses it:** clinic IT or the administrator, on the PC that hosts the hub.

#### 4.1.9 ClinicClient terminal (Doctor and Display)

![Figure 15: ClinicClient as a doctor-room terminal](images/client_doctor.png)

*Figure 15: ClinicClient as a doctor-room terminal (role Doctor) showing a "Now calling" banner, the queue status and the message history.*

![Figure 16: ClinicClient as the waiting-room display](images/client_display.png)

*Figure 16: ClinicClient as the waiting-room display (role Display): the patient's ticket, name, room and doctor.*

- **Purpose:** the doctor-room terminal and the waiting-room screen.
- **Connection panel:** server address, port, terminal name, role (**Doctor** or **Display**), **Connect** and **Disconnect**, plus a status pill (*Connected to …* / *Disconnected*).
- **Now Calling banner:** a large teal banner with the ticket number, the patient's name, the room and the doctor each time reception calls a patient (dark *Waiting for the next call…* when idle).
- **Actions:** **Ready for Next Patient** (Doctor role only; tells reception the room is free) and **Request Queue Status** (waiting / in consultation / completed counts read from the database by the server).
- **Message History and Connected Terminals:** everything sent and received, colour-coded by kind, and who is online. **Send** sends a short note to the other terminals.
- **Who uses it:** doctors in their rooms; the display runs on a screen in the waiting room.

#### 4.1.10 Sidebar differences per role

![Figure 17: Sidebar per role](images/sidebar_roles.png)

*Figure 17: Sidebar for the Admin (left), the Doctor (middle) and the Receptionist (right).*

The Admin sees all six modules. The Doctor and the Receptionist see the same four (Dashboard, Patients Registry, Appointments, Waiting Queue). **Doctors** and **Reports & Statistics** are Admin-only. The Doctor and the Receptionist differ inside the screens:

| Screen | Admin | Receptionist | Doctor |
|---|---|---|---|
| Doctors Directory | Full access | Not available | Not available |
| Patients Registry | Add, edit, delete | Add, edit, delete | Read-only personal data, **Update Notes** only |
| Appointments | Book, edit, cancel, plus the rollback demo check box | Book, edit, cancel | Same screen as the Receptionist |
| Waiting Queue | All actions | All actions | Call Next, In Consultation, Complete (no Check-In) |
| Reports & Statistics | Full access | Not available | Not available |

### 4.2 Events

Windows Forms programs are **event-driven**: after start-up the application waits in a message loop, and the code runs only when something happens, such as a click, a key press, a selection change, a timer tick, a window that needs repainting or a form that is about to close. Each control raises .NET events (`Click`, `TextChanged`, `SelectionChanged`, `Paint`, …), and the form subscribes a **handler** method to each one, usually in the `*.Designer.cs` file (`btnLogin.Click += btnLogin_Click;`) or in code. A handler receives the `sender` and an `EventArgs` object with the details (for example `PaintEventArgs.Graphics` for drawing). Handlers that do database or network work are `async`, so the UI thread is never blocked while they wait.

The table lists the main events of the system. Every handler name is taken from the source code.

| Screen | Control | Event | Handler (method) | What happens |
|---|---|---|---|---|
| Login | `FrmLogin` | `Load` | `FrmLogin_Load` | Shows *Connecting to database…*, prepares the database with `await Task.Run(...)`, then enables Sign In. |
| Login | `btnLogin` | `Click` | `btnLogin_Click` | Hashes the password (SHA-256), checks it with a parameterized query and opens the main window for that role. |
| Login | `txtPassword` | `KeyDown` | `txtPassword_KeyDown` | Enter signs in without using the mouse. |
| Login | `chkShowPassword` | `CheckedChanged` | `chkShowPassword_CheckedChanged` | Shows or hides the password characters. |
| Main | `FrmMain` | `Load` | `FrmMain_Load` | Applies the role (sidebar, badge), starts the clock, connects to the hub and shows the dashboard. |
| Main | `btnNavDashboard` | `Click` | `btnNavDashboard_Click` | Shows the dashboard and reloads its KPIs and today's grid. |
| Main | `btnNavPatients`, `btnNavDoctors`, `btnNavAppointments`, `btnNavQueue`, `btnNavReports` | `Click` | `btnNavPatients_Click`, `btnNavDoctors_Click`, `btnNavAppointments_Click`, `btnNavQueue_Click`, `btnNavReports_Click` | Module switching: `ShowModule` opens the module inside the content panel (built once per login, then reused). |
| Main | `dgvTodayOverview` | `CellDoubleClick` | `dgvTodayOverview_CellDoubleClick` | Opens the Waiting Queue or the Appointments screen, depending on the status of the double-clicked row. |
| Main | `timerClock` | `Tick` | `timerClock_Tick` | Updates the clock in the header every second. |
| Main | `lblLiveBanner` | `Click` | `lblLiveBanner_Click` | Dismisses the live-alert banner. |
| Main | `btnLogout`, `btnHeaderLogout` | `Click` | `btnLogout_Click` | Asks for confirmation, sends BYE to the hub, closes the modules and returns to the login window. |
| Main | `FrmMain` | `FormClosing` | `FrmMain_FormClosing` | Closes the hub connection cleanly before the application exits. |
| Patients | `FrmPatients` | `Load` | `FrmPatients_Load` | Applies the role rules and loads the patients. |
| Patients | `txtSearch` | `TextChanged` | `txtSearch_TextChanged` | Live search by name or phone while the user types. |
| Patients | `cmbFilterGender` | `SelectedIndexChanged` | `cmbFilterGender_SelectedIndexChanged` | Filters the grid by gender. |
| Patients | `dgvPatients` | `SelectionChanged` | `dgvPatients_SelectionChanged` | Copies the selected record into the form fields (record → fields). |
| Patients | `btnSave` | `Click` | `btnSave_Click` | Validates, then inserts or updates the patient (doctors: updates only the notes). |
| Patients | `btnDelete` | `Click` | `btnDelete_Click` | Confirms, deletes and reports a foreign-key conflict in plain words. |
| Patients | `btnCancel` | `Click` | `btnCancel_Click` | Clears the form (*Clear*). |
| Doctors | `cmbFilterSpecialty` | `SelectedIndexChanged` | `cmbFilterSpecialty_SelectedIndexChanged` | Filters the doctors by specialty. |
| Doctors | `btnSave` | `Click` | `btnSave_Click` | Validates and saves the doctor. |
| Appointments | `FrmAppointments` | `Load` | `FrmAppointments_Load` | Loads appointments, patients and doctors off the UI thread. |
| Appointments | `cmbFilterStatus` | `SelectedIndexChanged` | `cmbFilterStatus_SelectedIndexChanged` | Filters the grid by status. |
| Appointments | `dgvAppointments` | `SelectionChanged` | `dgvAppointments_SelectionChanged` | Loads the selected appointment into the booking form for editing. |
| Appointments | `btnConfirmBooking` | `Click` | `btnConfirmBooking_Click` | Validates, checks doctor and patient conflicts and saves in a transaction with an audit entry. |
| Appointments | `btnCancelSelected` | `Click` | `btnCancelSelected_Click` | Confirms and sets the selected appointment to *Cancelled* (transaction + audit). |
| Appointments | `dgvAppointments` | `CellPainting` | handler in `Theme.AttachStatusPills` | Draws the coloured status pill in the Status column. |
| Waiting Queue | `dgvWaitingQueue` | `SelectionChanged` | `dgvWaitingQueue_SelectionChanged` | Updates the ticket preview and enables only the buttons that fit the selected status. |
| Waiting Queue | `btnCheckIn` | `Click` | `btnCheckIn_Click` | Scheduled → Waiting with the next ticket number. |
| Waiting Queue | `btnCallNext` | `Click` | `btnCallNext_Click` | Lowest waiting ticket → In Consultation and a `CALL_PATIENT` message to the hub. |
| Waiting Queue | `btnMarkCompleted` | `Click` | `btnMarkCompleted_Click` | In Consultation → Completed. |
| Waiting Queue | `pnlTicketPreview` | `Paint` | `pnlTicketPreview_Paint` | Draws the queue ticket with GDI+. |
| Reports | `btnGenerateReport` | `Click` | `btnGenerateReport_Click` | Loads the report for the date range into a `DataSet` and refreshes KPIs, chart and grid. |
| Reports | `cmbReportType` | `SelectedIndexChanged` | `cmbReportType_SelectedIndexChanged` | Repaints the chart for the chosen report type. |
| Reports | `pnlChartCanvas` | `Paint` | `pnlChartCanvas_Paint` | Draws the bar chart with GDI+. |
| Reports | `btnExportHistory` | `Click` | `btnExportHistory_Click` | Starts the background export with progress (`IProgress<int>`). |
| Reports | `btnCancelExport` | `Click` | `btnCancelExport_Click` | Cancels the export through the `CancellationTokenSource`; the partial file is deleted. |
| Server | `btnStart` / `btnStop` | `Click` | `btnStart_Click` / `btnStop_Click` | Starts listening on the chosen address and port / says goodbye to every terminal and frees the port. |
| Server | `btnBroadcast` | `Click` | `btnBroadcast_Click` | Sends the announcement to every connected terminal. |
| Server | `lstLog` | `DrawItem` | `lstLog_DrawItem` | Owner-draws each log line in its colour. |
| Client | `btnConnect` / `btnDisconnect` | `Click` | `btnConnect_Click` / `btnDisconnect_Click` | Connects (HELLO with name and role, 5-second timeout) / disconnects cleanly (BYE). |
| Client | `btnSend` | `Click` | `btnSend_Click` | Sends a text note to the other terminals. |
| Client | `btnReady` | `Click` | `btnReady_Click` | Doctor tells reception that the room is free (`READY_FOR_NEXT`). |
| Client | `pnlNowCalling` | `Paint` | `pnlNowCalling_Paint` | Draws the rounded, gradient *Now calling* banner. |

**A typical event handler.** The Check-In button of the waiting queue shows the usual pattern: it checks the selection, runs the database work asynchronously and reloads the queue. Errors are handled inside `RunActionAsync`, which also disables the buttons while the action runs.

```csharp
/// <summary>Scheduled -> Waiting, assigning the next sequential ticket (#01, #02, ...).</summary>
private async void btnCheckIn_Click(object sender, EventArgs e)
{
    Appointment a = SelectedAppointment;
    if (a == null || a.Status != Appointment.StatusScheduled)
    {
        MessageBox.Show("Select a Scheduled patient to check in.", "Check-In",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
    }

    await RunActionAsync(async () =>
    {
        string user = _currentUser?.Username ?? "Staff";
        bool ok = await _dal.CheckInAsync(a.AppointmentID, user);
        if (!ok) ShowStale();
        await LoadQueueAsync(a.AppointmentID);
    });
}
```

### 4.3 Visualization

The custom graphics are drawn with **GDI+** in `Paint` and `CellPainting` handlers. Each handler receives a `Graphics` object and draws shapes, gradients and text on it. The `Graphics` features used in the code are:

| Feature | Used for |
|---|---|
| `SmoothingMode.AntiAlias` | Smooth edges for rounded cards, pills and bars. |
| `TextRenderingHint.ClearTypeGridFit` | Sharp text on the ticket and the chart. |
| `GraphicsPath` + `AddArc` / `CloseFigure` | Rounded rectangles (ticket card, status pills, KPI accent bars). |
| `FillPath`, `DrawPath` | Filling and outlining the rounded shapes. |
| `FillRectangle`, `DrawRectangle` | Bars, bar shadows and bar edges. |
| `LinearGradientBrush` | Gradient ticket header, gradient bars, gradient *Now calling* banner. |
| `Pen` with `DashStyle.Dash` | Dashed "cut here" lines on the ticket. |
| `DrawLine` | Chart grid lines and axes. |
| `DrawString` + `StringFormat`, `MeasureString` | Centred and right-aligned text, sizing the status pill. |
| `Save` / `Restore`, `SetClip` | Clipping the gradient header to the rounded card; restoring state after drawing. |
| `TranslateTransform` + `RotateTransform(-90)` | The vertical Y-axis title of the chart. |
| `Clear` | Clearing the chart background. |

#### 4.3.1 GDI+ queue ticket

![Figure 18: GDI+ queue ticket](images/ticket_closeup.png)

*Figure 18: The queue ticket drawn by `pnlTicketPreview_Paint` in `FrmWaitingQueue`.*

The ticket preview (Figure 18) imitates a printed ticket. `pnlTicketPreview_Paint` draws it in layers:

1. **Drop shadow:** a rounded rectangle offset by a few pixels and filled with a transparent black (`Color.FromArgb(30, 0, 0, 0)`).
2. **Card:** a white rounded rectangle (`RoundedRect` builds a `GraphicsPath` from four arcs) with a 2-pixel teal border.
3. **Gradient header:** a horizontal `LinearGradientBrush` from dark teal to teal, clipped to the card with `SetClip` so the top corners stay rounded, with the clinic name and subtitle in white.
4. **Dashed cut-lines:** `DrawDashedLine` uses a `Pen` with `DashStyle.Dash` to separate the header, the ticket number and the footer.
5. **Ticket number:** large bold text (`#03`), or `--` and *NOT CHECKED IN* before check-in.
6. **Details:** patient, doctor, specialty, booked slot and check-in time (`DrawTicketRow`, with an ellipsis for long text).
7. **Status badge:** a pill measured with `MeasureString`, filled with the status colour from `Theme.StatusColor` and labelled in white.

The panel is **double-buffered** (its protected `DoubleBuffered` property is set by reflection), so the ticket repaints without flicker when the selection changes or the window is resized. Any drawing error is caught and shown inside the panel instead of crashing the form.

```csharp
using (GraphicsPath body = RoundedRect(card, 14))
{
    using (var white = new SolidBrush(Color.White))
        g.FillPath(white, body);

    // Gradient header, clipped to the rounded card so its top corners stay rounded
    var header = new RectangleF(card.X, card.Y, card.Width, 52);
    GraphicsState state = g.Save();
    g.SetClip(body);
    using (var grad = new LinearGradientBrush(header, Teal, TealLight, LinearGradientMode.Horizontal))
        g.FillRectangle(grad, header);
    g.Restore(state);
    ...
}
```

#### 4.3.2 GDI+ bar chart

![Figure 19: Revenue per Doctor chart](images/reports_revenue.png)

*Figure 19: "Revenue per Doctor (EGP)" drawn by `pnlChartCanvas_Paint` in `FrmReports`.*

`pnlChartCanvas_Paint` draws the report chart from scratch on every repaint:

- **Anti-aliasing** and ClearType text are switched on, and the canvas is cleared to white.
- **Title and date range** are drawn at the top left.
- **Plot area:** fixed margins (top 45, bottom 55, left 78, right 20 pixels) around a plot rectangle whose size follows the panel, so the chart stretches with the window.
- **Axis scale:** `NiceStep` picks a "nice" step (1, 2, 2.5, 5 or 10 × a power of ten) and the axis maximum is rounded up above the largest value, so the labels are round numbers.
- **Grid lines** and **Y tick labels** (compact money values such as *1.5k*) are drawn for every step.
- **Bars:** the width adapts to the number of bars (at most 56 pixels). Each bar has a soft shadow, a vertical `LinearGradientBrush` from a lighter to the full colour from `Theme.ChartColors`, and a thin darker edge. The value is written above the bar and the category below it.
- **Axes and axis titles:** the X title is centred under the plot. The Y title is rotated with `TranslateTransform` + `RotateTransform(-90)` between `Save` and `Restore`.
- **Empty state:** *No appointments in this date range.* when there is nothing to show.

The chart shows four report types, selected with **Report Type**: *Appointments by Specialty* (Figure 11), *Revenue per Doctor (EGP)* (Figure 19), *Doctor Workload* (Figure 20) and *Completed vs Cancelled* (Figure 21, taken from the `ByStatus` table of the report `DataSet`).

![Figure 20: Doctor Workload chart](images/reports_workload.png)

*Figure 20: "Doctor Workload (Appointments)".*

![Figure 21: Completed vs Cancelled chart](images/reports_outcome.png)

*Figure 21: "Appointments by Outcome" (Completed, Cancelled, Open / Upcoming).*

#### 4.3.3 KPI cards

The KPI cards are white rounded cards (`Theme.MakeCard`, `Theme.StyleKpiCard`) with a coloured accent bar on the left, a small upper-case title and a large value.

| Screen | KPI | Meaning |
|---|---|---|
| Dashboard | Today's Appointments | Today's appointments that are not cancelled. |
| Dashboard | Waiting in Queue | Today's appointments with status *Waiting*. |
| Dashboard | Completed Today | Today's appointments with status *Completed*. |
| Dashboard | Active Doctors (Admin) / Registered Patients (other roles) | Number of doctors / number of patients in the database. |
| Waiting Queue | Currently Waiting / In Consultation / Completed Today | Live queue counts; *In Consultation* shows the ticket and name when one patient is inside. |
| Reports | Total Appointments | All appointments in the selected date range. |
| Reports | Est. Revenue (Completed) | Sum of the consultation fees of completed appointments, in EGP. |
| Reports | Most Visited Specialty | The specialty with the most appointments in the range. |
| Reports | Completed / Cancelled | Number of completed and number of cancelled appointments. |
| Reports | Avg Fee (Completed) | Average fee of completed visits, computed with SQL `AVG`. |
| ClinicServer | Status / Uptime, Connected Terminals, Total Connections, Messages In, Messages Out | Live server counters, refreshed every second. |

#### 4.3.4 Status pills

![Figure 22: Status pills in the appointments grid](images/appointments_grid_pills.png)

*Figure 22: Status pills in the Appointments grid.*

The Status column shows each value as a small rounded "pill" (Figure 22). `Theme.AttachStatusPills` subscribes to the grid's `CellPainting` event. For cells of the status column it paints the normal background and selection, builds a rounded rectangle as high as the pill font needs, fills it with a light tint of the status colour (`Theme.Blend` with white, 14 %) and writes the text in a dark shade of the same colour. The cell value itself is not changed. The `Graphics` state is saved and restored so the anti-aliasing does not leak into the rest of the grid. The colours come from one function, `Theme.StatusColor`:

| Status | Colour | Theme name |
|---|---|---|
| Scheduled | Blue `#2563EB` | `Info` |
| Waiting | Amber `#D97706` | `Warning` |
| In Consultation | Teal `#0D9488` | `Primary` |
| Completed | Green `#16A34A` | `Success` |
| Cancelled | Red `#DC2626` | `Danger` |

The same pills appear on the dashboard (Figure 3) and the waiting queue (Figure 9), and the ticket badge uses the same colours.

#### 4.3.5 Theme

`UI/Theme.cs` holds the palette, the fonts and the styling helpers used by every screen:

| Name | Colour | Used for |
|---|---|---|
| `Primary` | `#0D9488` (teal) | Main buttons, active sidebar item, headings, In Consultation |
| `PrimaryHover` | `#0F766E` | Hover state, ticket header start |
| `Sidebar` | `#0F172A` (dark navy) | Sidebar background |
| `Background` | `#F8FAFC` | Page background |
| `Surface` | `#FFFFFF` | Cards, grids, forms |
| `Border` | `#E2E8F0` | Card and grid borders, chart grid lines |
| `TextPrimary` / `TextMuted` | `#0F172A` / `#64748B` | Main text / labels and hints |
| `Info`, `Warning`, `Success`, `Danger` | `#2563EB`, `#D97706`, `#16A34A`, `#DC2626` | Status colours, KPI accents, delete buttons |

The fonts are Segoe UI and Segoe UI Semibold in fixed sizes (body 10 pt, page titles 18 pt, grid 9.5 pt, KPI titles 8.5 pt). Sizes are scaled for the screen's DPI with `Theme.S`.

**Why one theme:** every screen looks and behaves the same, so users learn the application once. Colours carry meaning (red is always destructive or cancelled, green always completed). Dark text on light surfaces keeps the screens readable on clinic monitors. A colour or font is changed in one place, and the styling is applied at runtime, so the Designer files stay simple.

### 4.4 Database Design

The data lives in one SQL Server database, **`ClinicManagementDB`**, with five tables. Figure 23 shows the tables, their keys and their relationships.

![Figure 23: Entity-Relationship diagram](images/er_diagram.svg)

*Figure 23: Entity-Relationship diagram of `ClinicManagementDB`.*

#### 4.4.1 Tables

**Users:** the login accounts.

| Column | SQL type | Null | Key | Constraint | Description |
|---|---|---|---|---|---|
| UserId | INT IDENTITY(1,1) | NOT NULL | PK | | Account number |
| Username | NVARCHAR(50) | NOT NULL | UNIQUE | | Login name |
| PasswordHash | NVARCHAR(100) | NOT NULL | | | SHA-256 hash of the password (64 hex characters) |
| Role | NVARCHAR(20) | NOT NULL | | CHECK (`Admin`, `Receptionist`, `Doctor`) | Decides what the user may do |

**Doctors:** the clinic's medical staff.

| Column | SQL type | Null | Key | Constraint | Description |
|---|---|---|---|---|---|
| DoctorId | INT IDENTITY(1,1) | NOT NULL | PK | | Doctor number |
| FullName | NVARCHAR(100) | NOT NULL | | | Doctor's name |
| Specialty | NVARCHAR(80) | NOT NULL | | | Medical specialty |
| Phone | NVARCHAR(15) | NOT NULL | | | Contact number |
| Email | NVARCHAR(100) | NULL | | | E-mail address |
| WorkingDays | NVARCHAR(100) | NULL | | | Days in the clinic, e.g. *Sun, Tue, Thu* |
| ConsultationFee | DECIMAL(10,2) | NOT NULL | | CHECK (`ConsultationFee >= 0`) | Fee per visit in EGP |

**Patients:** registered patients.

| Column | SQL type | Null | Key | Constraint | Description |
|---|---|---|---|---|---|
| PatientId | INT IDENTITY(1,1) | NOT NULL | PK | | Patient number |
| FullName | NVARCHAR(100) | NOT NULL | | | Patient's name |
| Gender | NVARCHAR(10) | NOT NULL | | CHECK (`Male`, `Female`, `Other`) | Gender |
| DateOfBirth | DATE | NOT NULL | | | Date of birth (age is computed) |
| Phone | NVARCHAR(15) | NOT NULL | | | Contact number |
| Address | NVARCHAR(200) | NOT NULL | | | Address / city |
| MedicalHistory | NVARCHAR(500) | NULL | | | Medical notes (editable by doctors) |

**Appointments:** scheduled visits; the link between patients and doctors.

| Column | SQL type | Null | Key | Constraint | Description |
|---|---|---|---|---|---|
| AppointmentId | INT IDENTITY(1,1) | NOT NULL | PK | | Appointment number (shown as APT-nnn) |
| PatientId | INT | NOT NULL | FK → Patients(PatientId) | ON DELETE NO ACTION | The patient |
| DoctorId | INT | NOT NULL | FK → Doctors(DoctorId) | ON DELETE NO ACTION | The doctor |
| AppointmentDate | DATE | NOT NULL | | | Day of the visit |
| TimeSlot | NVARCHAR(20) | NOT NULL | | | Time, e.g. *09:30 AM* |
| Status | NVARCHAR(20) | NOT NULL | | DEFAULT `'Scheduled'`; CHECK (`Scheduled`, `Waiting`, `In Consultation`, `Completed`, `Cancelled`) | Where the visit is in its life cycle |
| TicketNumber | INT | NULL | | | Queue ticket, set at check-in |
| Notes | NVARCHAR(500) | NULL | | | Reason for visit / notes |
| CreatedAt | DATETIME | NULL | | DEFAULT `GETDATE()` | When the booking was made |

**ClinicAuditLog:** a record of every appointment action.

| Column | SQL type | Null | Key | Constraint | Description |
|---|---|---|---|---|---|
| LogId | INT IDENTITY(1,1) | NOT NULL | PK | | Log entry number |
| AppointmentId | INT | NOT NULL | FK → Appointments(AppointmentId) | ON DELETE NO ACTION | The appointment concerned |
| ActionTaken | NVARCHAR(100) | NOT NULL | | | What was done (booked, checked in, cancelled, …) |
| PerformedBy | NVARCHAR(50) | NOT NULL | | | User name of the staff member |
| LoggedAt | DATETIME | NULL | | DEFAULT `GETDATE()` | When it happened |

#### 4.4.2 Relationships

- **One patient has many appointments** (Patients 1 : N Appointments, through `Appointments.PatientId`).
- **One doctor has many appointments** (Doctors 1 : N Appointments, through `Appointments.DoctorId`). Together these make Appointments the link table of a many-to-many relationship between patients and doctors, with its own data (date, slot, status, ticket, notes).
- **One appointment has many audit-log entries** (Appointments 1 : N ClinicAuditLog, through `ClinicAuditLog.AppointmentId`).
- **Users** has no foreign keys. It holds the login accounts; the user name is written into `ClinicAuditLog.PerformedBy`.

All three foreign keys use **`ON DELETE NO ACTION`**. SQL Server refuses to delete a patient or doctor who still has appointments, or an appointment that still has audit entries, so no appointment can point to a missing patient or doctor and the history is never lost by accident. The application catches this error and tells the user in plain words why the record cannot be deleted.

#### 4.4.3 Constraints and why they exist

| Constraint | Table.column | Why |
|---|---|---|
| PRIMARY KEY (IDENTITY) | every table | Each row has a unique number generated by SQL Server; other tables refer to it. |
| UNIQUE | Users.Username | Two accounts with the same login name would make sign-in ambiguous. |
| CHECK Role IN (…) | Users.Role | Only the three known roles exist; the access rules depend on them. |
| CHECK Gender IN (…) | Patients.Gender | Keeps the values consistent for filtering. |
| CHECK Status IN (…) | Appointments.Status | Only the five states of the visit life cycle are allowed; the queue logic relies on them. |
| DEFAULT 'Scheduled' | Appointments.Status | A new booking starts as Scheduled even if the status is not given. |
| CHECK ConsultationFee >= 0 | Doctors.ConsultationFee | A fee can never be negative, so revenue figures stay correct. |
| DEFAULT GETDATE() | Appointments.CreatedAt, ClinicAuditLog.LoggedAt | The server records the time, so it cannot be forgotten or faked by the client. |
| FOREIGN KEY … ON DELETE NO ACTION | Appointments.PatientId, Appointments.DoctorId, ClinicAuditLog.AppointmentId | Referential integrity: no orphan appointments or log entries. |
| NOT NULL | required columns | A patient without a name or an appointment without a date cannot be saved. |

The application adds its own checks on top (Egyptian phone format, e-mail format, fee > 0, booking conflicts), and every query uses **parameters** (`@name`), never string concatenation, which protects against SQL injection.

**Passwords** are never stored in plain text. `DatabaseHelper.HashPassword` computes a **SHA-256** hash of the password (UTF-8) and stores it as 64 hexadecimal characters in `Users.PasswordHash`. At sign-in the entered password is hashed the same way and compared with the stored hash.

#### 4.4.4 Sample data

A new database is filled with fictional Egyptian sample data so the system can be demonstrated at once:

| Table | Rows | Content |
|---|---|---|
| Users | 5 | 1 Admin, 2 Receptionist and 2 Doctor accounts (hashed passwords) |
| Doctors | 5 | Cardiology, Pediatrics, Orthopedics, Dermatology, Internal Medicine |
| Patients | 7 | Fictional patients from Cairo, Giza and 6th of October City |
| Appointments | 16 (application) / 12 (SQL script) | Past completed and cancelled visits, today's appointments and upcoming ones; dates are relative to the current day |
| ClinicAuditLog | 0 | Filled as staff book, check in, call, complete and cancel |

#### 4.4.5 How the database is created

There are two ways:

1. **Automatically, on first run.** When the login window opens, `DatabaseInitializer.Initialize()` runs on a worker thread. It starts the LocalDB instance (`sqllocaldb create/start MSSQLLocalDB`), finds a working server (`(localdb)\MSSQLLocalDB`, then `.\SQLEXPRESS`, `localhost`), and makes sure the database exists. If it is missing but its `.mdf` file is still on disk, the file is attached again so old data comes back; otherwise the database is created. Then each table is created only if it does not exist (`IF OBJECT_ID(...) IS NULL`), a missing `Notes` column is added to older databases, and each table is seeded only if it is empty. Running it again never duplicates data.
2. **With the SQL script.** `ClinicManagementSystem/Database/ClinicManagementDB.sql` creates the same database, tables, constraints and sample data. It can be run against `master` in SQL Server Management Studio or Visual Studio's SQL Server Object Explorer.

#### 4.4.6 Normalization

The design follows the **third normal form (3NF)**:

- Each column holds a single value (1NF), and every non-key column depends on the whole primary key of its table (2NF; all keys are single-column).
- **Appointments stores `PatientId` and `DoctorId`, not names.** The patient's name, phone and the doctor's specialty and fee are stored once, in their own tables, and are read with a `JOIN` when needed. If a patient's phone number or a doctor's fee changes, it is changed in one row and every appointment shows the new value. Copies cannot drift apart, which was one of the original problems (Section 2).
- Facts about a doctor (specialty, fee, working days) depend only on the doctor, not on an appointment, so they are not repeated per appointment (3NF).
- The audit log is a separate table with its own key, so any number of actions can be recorded per appointment without changing the Appointments table.

## 5. Conclusion

The Clinic Management System replaces paper and spreadsheets with one consistent database protected by keys, constraints and transactions. It prevents double bookings, gives each staff role only the access it needs and records who did what. The live waiting queue, the printed-style tickets and the TCP Clinic Hub connect reception, the doctors' rooms and the waiting-room display in real time. The reports and the GDI+ chart turn the stored data into workload and revenue statistics, and background processing keeps the application responsive throughout.
