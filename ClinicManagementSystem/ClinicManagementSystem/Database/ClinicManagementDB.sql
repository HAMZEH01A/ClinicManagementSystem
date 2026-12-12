-- ============================================================
-- CS312 – Modern Development Tools – Clinic Management System (Team 13)
-- SQL Server LocalDB Database Setup Script
-- CS312 – Modern Development Tools – Clinic Management System (Team 13)
-- Misr University for Science & Technology (MUST), Egypt
-- ============================================================

-- ============================================================
-- 1. Create the database (run against master)
-- ============================================================
IF DB_ID('ClinicManagementDB') IS NULL
    CREATE DATABASE ClinicManagementDB;
GO

USE ClinicManagementDB;
GO

-- ============================================================
-- 2. Create Tables with PK, FK, UNIQUE, CHECK, DEFAULT
-- ============================================================

-- Table: Users – system login accounts
IF OBJECT_ID('dbo.Users', 'U') IS NULL
CREATE TABLE Users (
    UserId       INT           IDENTITY(1,1) PRIMARY KEY,
    Username     NVARCHAR(50)  NOT NULL UNIQUE,
    PasswordHash NVARCHAR(100) NOT NULL,
    Role         NVARCHAR(20)  NOT NULL
        CHECK (Role IN ('Admin', 'Receptionist', 'Doctor'))
);
GO

-- Table: Doctors – clinic medical staff
IF OBJECT_ID('dbo.Doctors', 'U') IS NULL
CREATE TABLE Doctors (
    DoctorId        INT            IDENTITY(1,1) PRIMARY KEY,
    FullName        NVARCHAR(100)  NOT NULL,
    Specialty       NVARCHAR(80)   NOT NULL,
    Phone           NVARCHAR(15)   NOT NULL,
    Email           NVARCHAR(100),
    WorkingDays     NVARCHAR(100),
    ConsultationFee DECIMAL(10,2)  NOT NULL
        CHECK (ConsultationFee >= 0)
);
GO

-- Table: Patients – registered patients
IF OBJECT_ID('dbo.Patients', 'U') IS NULL
CREATE TABLE Patients (
    PatientId       INT            IDENTITY(1,1) PRIMARY KEY,
    FullName        NVARCHAR(100)  NOT NULL,
    Gender          NVARCHAR(10)   NOT NULL
        CHECK (Gender IN ('Male', 'Female', 'Other')),
    DateOfBirth     DATE           NOT NULL,
    Phone           NVARCHAR(15)   NOT NULL,
    Address         NVARCHAR(200)  NOT NULL,
    MedicalHistory  NVARCHAR(500)
);
GO

-- Table: Appointments – scheduled visits
IF OBJECT_ID('dbo.Appointments', 'U') IS NULL
CREATE TABLE Appointments (
    AppointmentId   INT            IDENTITY(1,1) PRIMARY KEY,
    PatientId       INT            NOT NULL
        FOREIGN KEY REFERENCES Patients(PatientId) ON DELETE NO ACTION,
    DoctorId        INT            NOT NULL
        FOREIGN KEY REFERENCES Doctors(DoctorId)   ON DELETE NO ACTION,
    AppointmentDate DATE           NOT NULL,
    TimeSlot        NVARCHAR(20)   NOT NULL,
    Status          NVARCHAR(20)   NOT NULL
        DEFAULT 'Scheduled'
        CHECK (Status IN ('Scheduled','Waiting','In Consultation','Completed','Cancelled')),
    TicketNumber    INT            NULL,
    Notes           NVARCHAR(500)  NULL,
    CreatedAt       DATETIME       DEFAULT GETDATE()
);
GO

-- Upgrade databases created before the Notes column existed
IF COL_LENGTH('dbo.Appointments', 'Notes') IS NULL
    ALTER TABLE Appointments ADD Notes NVARCHAR(500) NULL;
GO

-- Table: ClinicAuditLog – tracks appointment-related actions
IF OBJECT_ID('dbo.ClinicAuditLog', 'U') IS NULL
CREATE TABLE ClinicAuditLog (
    LogId          INT            IDENTITY(1,1) PRIMARY KEY,
    AppointmentId  INT            NOT NULL
        FOREIGN KEY REFERENCES Appointments(AppointmentId) ON DELETE NO ACTION,
    ActionTaken    NVARCHAR(100)  NOT NULL,
    PerformedBy    NVARCHAR(50)   NOT NULL,
    LoggedAt       DATETIME       DEFAULT GETDATE()
);
GO

-- ============================================================
-- 3. Seed Data – Egyptian Localization
-- ============================================================

-- 3a. Seed Users (passwords hashed with SHA-256)
-- admin / admin123  |  receptionist / rec123  |  doctor / doc123
IF NOT EXISTS (SELECT 1 FROM Users)
BEGIN
    INSERT INTO Users (Username, PasswordHash, Role) VALUES
    ('admin',        '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9', 'Admin'),
    ('receptionist', '1270ddbd388e309b1234f4e500ea78a83c9d111040fa6cce86c31df0144a3659', 'Receptionist'),
    ('reception',    '1270ddbd388e309b1234f4e500ea78a83c9d111040fa6cce86c31df0144a3659', 'Receptionist'),
    ('doctor',       'c3362e4da49c24d379b72152ae6c99f1fa035f52829dceed715a7bf8bb464b98', 'Doctor'),
    ('dr.tarek',     'c3362e4da49c24d379b72152ae6c99f1fa035f52829dceed715a7bf8bb464b98', 'Doctor');
END
GO

-- 3b. Seed Doctors – Egyptian medical staff at MUST Clinic
IF NOT EXISTS (SELECT 1 FROM Doctors)
BEGIN
    INSERT INTO Doctors (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee) VALUES
    ('Dr. Tarek El-Gendy',   'Cardiology',        '01001122334', 't.elgendy@mustclinic.eg',   'Sun, Tue, Thu',    500.00),
    ('Dr. Heba Abdelaziz',   'Pediatrics',        '01112233445', 'h.abdelaziz@mustclinic.eg', 'Sat, Mon, Wed',    350.00),
    ('Dr. Karim El-Shazly',  'Orthopedics',       '01223344556', 'k.elshazly@mustclinic.eg',  'Sun, Mon, Wed',    450.00),
    ('Dr. Mariam Farouk',    'Dermatology',       '01554433221', 'm.farouk@mustclinic.eg',    'Sat, Tue, Thu',    400.00),
    ('Dr. Hossam Badawy',    'Internal Medicine', '01066778899', 'h.badawy@mustclinic.eg',    'Daily except Fri', 300.00);
END
GO

-- 3c. Seed Patients – Cairo / Giza / 6th of October City
IF NOT EXISTS (SELECT 1 FROM Patients)
BEGIN
    INSERT INTO Patients (FullName, Gender, DateOfBirth, Phone, Address, MedicalHistory) VALUES
    ('Ahmed Mahmoud El-Sayed',    'Male',   '1985-03-15', '01012345678', 'Al-Motamayez District, 6th of October City', 'Hypertension, regular medication'),
    ('Nourhan Tarek Ibrahim',     'Female', '1992-07-22', '01123456789', 'Sheikh Zayed City, District 4, Giza',        'No known allergies'),
    ('Mohamed Abdelrahman Ali',   'Male',   '1965-09-12', '01234567890', 'Dokki, Mossadak St, Giza',                   'Knee arthroscopy (2020)'),
    ('Sara Khaled Mostafa',       'Female', '2001-05-30', '01551234567', 'Nasr City, Makram Ebeid St, Cairo',           'Seasonal asthma'),
    ('Youssef Adel Hassan',       'Male',   '1978-11-08', '01098765432', 'Maadi, Road 9, Cairo',                        'Type 2 Diabetes'),
    ('Mona Hany Soliman',         'Female', '1990-01-25', '01187654321', 'Heliopolis, El-Merghany St, Cairo',           'Routine checkup, healthy'),
    ('Omar Sherif Mansour',       'Male',   '2010-06-18', '01276543210', 'First Settlement, New Cairo',                 'Childhood vaccinations current');
END
GO

-- 3d. Seed Appointments – the same 16 rows as DatabaseInitializer.SeedAppointments.
--     Dates are relative to today (DayOffset days from the day the script runs), and patients and
--     doctors are looked up by name, so the rows are correct whatever IDs the seed rows received.
IF NOT EXISTS (SELECT 1 FROM Appointments)
BEGIN
    INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, TimeSlot, Status)
    SELECT p.PatientId, d.DoctorId,
           DATEADD(DAY, s.DayOffset, CAST(GETDATE() AS DATE)), s.TimeSlot, s.Status
    FROM (VALUES
        ('Ahmed Mahmoud El-Sayed',  'Dr. Tarek El-Gendy',  -20, '09:00 AM', 'Completed'),
        ('Youssef Adel Hassan',     'Dr. Hossam Badawy',   -18, '10:00 AM', 'Completed'),
        ('Nourhan Tarek Ibrahim',   'Dr. Mariam Farouk',   -15, '11:00 AM', 'Completed'),
        ('Mohamed Abdelrahman Ali', 'Dr. Karim El-Shazly', -12, '01:00 PM', 'Completed'),
        ('Omar Sherif Mansour',     'Dr. Heba Abdelaziz',  -10, '09:30 AM', 'Completed'),
        ('Sara Khaled Mostafa',     'Dr. Hossam Badawy',    -8, '02:30 PM', 'Cancelled'),
        ('Mona Hany Soliman',       'Dr. Tarek El-Gendy',   -6, '09:00 AM', 'Completed'),
        ('Ahmed Mahmoud El-Sayed',  'Dr. Hossam Badawy',    -4, '04:00 PM', 'Cancelled'),
        ('Mohamed Abdelrahman Ali', 'Dr. Karim El-Shazly',  -2, '10:00 AM', 'Completed'),
        ('Ahmed Mahmoud El-Sayed',  'Dr. Tarek El-Gendy',    0, '09:00 AM', 'Scheduled'),
        ('Nourhan Tarek Ibrahim',   'Dr. Heba Abdelaziz',    0, '09:30 AM', 'Scheduled'),
        ('Sara Khaled Mostafa',     'Dr. Hossam Badawy',     0, '10:00 AM', 'Scheduled'),
        ('Youssef Adel Hassan',     'Dr. Hossam Badawy',     0, '11:00 AM', 'Scheduled'),
        ('Mona Hany Soliman',       'Dr. Mariam Farouk',     0, '01:00 PM', 'Scheduled'),
        ('Omar Sherif Mansour',     'Dr. Heba Abdelaziz',    1, '09:30 AM', 'Scheduled'),
        ('Mohamed Abdelrahman Ali', 'Dr. Karim El-Shazly',   2, '02:30 PM', 'Scheduled')
    ) AS s (PatientName, DoctorName, DayOffset, TimeSlot, Status)
    JOIN Patients p ON p.FullName = s.PatientName
    JOIN Doctors  d ON d.FullName = s.DoctorName;
END
GO

-- ============================================================
-- End of Script
-- ============================================================
