# دليل شرح الكود — مناقشة CS312 Phase 2

**المشروع:** ClinicManagementSystem — .NET 8 WinForms + `Microsoft.Data.SqlClient` + SQL Server LocalDB + GDI+

> **تنبيه:** أسماء الأعضاء هنا مؤقتة (العضو 1 … العضو 6) لأن كل الـ commits باسم شخص واحد. استبدلها بالأسماء الحقيقية.

## توزيع الأجزاء

| العضو | الأجزاء التي يشرحها |
|---|---|
| العضو 1 | (1) الاتصال بقاعدة البيانات + (2) إنشاء القاعدة والـ Seeding |
| العضو 2 | (3) تسجيل الدخول وكلمات المرور + (4) الصلاحيات (Roles) |
| العضو 3 | (5) المرضى CRUD |
| العضو 4 | (6) الأطباء CRUD |
| العضو 5 | (7) المواعيد + Transaction |
| العضو 6 | (8) طابور الانتظار + تذكرة GDI+ و (9) التقارير + رسم GDI+ |

## الصورة الكبيرة (كل الأعضاء لازم يحفظوها)

- **Database** = مخزن المطعم: فيه المرضى، الأطباء، المواعيد.
- **Connection string** = العنوان: يقول للبرنامج أين القاعدة وكيف يدخل (server, database name, login method). **ليس** هو القاعدة نفسها.
- **SqlDataReader** = تقرأ القائمة سطرًا سطرًا وأنت واقف عند باب المخزن المفتوح: forward-only, read-only, سريع.
- **SqlDataAdapter** = الجرسون الذي يملأ صينية كاملة في رحلة واحدة ثم يغلق الباب (`Fill`).
- **DataTable** = الصينية: البيانات محفوظة في الذاكرة.
- **BindingSource** = الوصلة بين الصينية (DataTable) والجدول على الشاشة (DataGridView)، ويعرف الصف المختار.
- السلسلة: **DataAdapter يملأ الـ DataTable ← BindingSource يربطه ← DataGridView يعرضه.**
- **ExecuteScalar** = سؤال جوابه قيمة واحدة ("كم مريض؟" ← 20).
- **ExecuteNonQuery** = Insert/Update/Delete، يرجع **عدد الصفوف** التي تغيّرت وليس الصفوف نفسها.
- **Transaction** = عمليتان تنجحان معًا أو لا تنجح أي منهما. كله تمام ← `Commit`. أي خطأ ← `Rollback`.
- **Parameters** = صناديق مقفولة (`@user`): أي شيء يكتبه المستخدم يبقى قيمة ولا يُنفَّذ كـ SQL أبدًا.

<div class="page-break"></div>

# العضو 1 — الاتصال بقاعدة البيانات + إنشاء القاعدة

### (1) الاتصال بقاعدة البيانات  —  `Database/DatabaseHelper.cs`
**Who explains it:** العضو 1

**What it does (one sentence):** يجد SQL Server شغال على الجهاز، يبني الـ connection string، ويترجم أخطاء SQL لرسائل مفهومة.

**The code:**   (`Database/DatabaseHelper.cs:17-26`, `39-60`, `84-85`)
```csharp
internal static string LocalDbInstance = "MSSQLLocalDB";
internal static string DatabaseName = "ClinicManagementDB";
public static string LocalDbServer => @"(localdb)\" + LocalDbInstance;

private const int LocalDbProbeAttempts = 5;     // a just-started LocalDB can need a few seconds
private static readonly TimeSpan LocalDbProbeDelay = TimeSpan.FromSeconds(1);
// ...
public static string GetWorkingServer()
{
    if (!string.IsNullOrEmpty(_resolvedServer))
        return _resolvedServer;

    for (int attempt = 1; attempt <= LocalDbProbeAttempts; attempt++)
    {
        if (CanConnect(LocalDbServer, timeoutSeconds: 5))
            return _resolvedServer = LocalDbServer;
        if (attempt < LocalDbProbeAttempts)
            System.Threading.Thread.Sleep(LocalDbProbeDelay);
    }

    foreach (string server in new[] { @".\SQLEXPRESS", "localhost", ".", @"(localdb)\ProjectModels" })
    {
        if (CanConnect(server, timeoutSeconds: 3))
            return _resolvedServer = server;
    }
    return _resolvedServer = LocalDbServer;
}
// ...
public static string ConnectionString =>
    $"Server={GetWorkingServer()};Database={DatabaseName};Integrated Security=True;TrustServerCertificate=True;";
```

**Line by line:**
- سطر 17–23: أسماء ثابتة في مكان واحد: اسم الـ LocalDB instance واسم القاعدة.
- سطر 25–26: نجرب LocalDB **5 مرات** بين كل مرة **ثانية واحدة**، لأنه ممكن يكون لسه بيشتغل.
- سطر 41–42: لو لقينا server قبل كده نرجعه فورًا (cache) بدل ما نجرب تاني.
- سطر 44–50: نجرب `(localdb)\MSSQLLocalDB` بـ timeout خمس ثواني.
- سطر 52–56: لو فشل، نجرب بالترتيب: `.\SQLEXPRESS` ← `localhost` ← `.` ← `(localdb)\ProjectModels`، كل واحد مرة واحدة بـ timeout 3 ثواني.
- سطر 59: لو لا شيء رد، نرجع LocalDB والشاشة تعرض رسالة الإعداد.
- سطر 84–85: الـ connection string: `Server` = أين، `Database` = أي قاعدة، `Integrated Security=True` = ادخل بحساب Windows (بدون username/password).

**تأكيد النجاح بالاتصال الفعلي:**   (`Database/DatabaseHelper.cs:63-77`)
```csharp
private static bool CanConnect(string server, int timeoutSeconds)
{
    try
    {
        using var conn = new SqlConnection(
            $"Server={server};Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout={timeoutSeconds};");
        conn.Open();
        return true;
    }
    catch (Exception ex)
    {
        System.Diagnostics.Debug.WriteLine($"[DatabaseHelper] {server} not reachable: {ex.Message}");
        return false;
    }
}
```
- لا نثق في أي "رسالة نجاح"؛ نفتح اتصال حقيقي بـ `master`. لو `Open()` نجح ← السيرفر شغال فعلًا.

**`TryStartLocalDb()` — موجودة في `DAL/DatabaseInitializer.cs:26-52` (وليس في DatabaseHelper):**
```csharp
private static void TryStartLocalDb()
{
    string instance = DatabaseHelper.LocalDbInstance;
    RunSqlLocalDb($"create \"{instance}\"");
    RunSqlLocalDb($"start \"{instance}\"");
}
// ...
var psi = new ProcessStartInfo("sqllocaldb", arguments)
{
    CreateNoWindow = true,
    UseShellExecute = false
};
using Process proc = Process.Start(psi);
if (proc != null && !proc.WaitForExit(15000))   // a cold LocalDB start can take several seconds
```
- نشغّل الأمر `sqllocaldb create` ثم `start` بدون نافذة، وننتظر حتى 15 ثانية.
- `sqllocaldb` يرجع exit code 0 حتى لو فشل، لذلك **لا نعتمد عليه**؛ النجاح يتأكد فقط عن طريق `CanConnect`.

**`TranslateSqlException()`:**   (`Database/DatabaseHelper.cs:184-201`)
```csharp
public static string TranslateSqlException(SqlException ex)
{
    switch (ex.Number)
    {
        case 2627:
        case 2601:
            return "Duplicate record detected. This entry already exists.";
        case 547:
            return "Cannot delete this record because it is linked to existing appointments.";
        case 2:
        case -1:
        case 53:
        case 4060:
            return "Unable to connect to SQL Server LocalDB. Please ensure LocalDB is running.";
        default:
            return ex.Message;
    }
}
```
- كل `SqlException` له رقم (`ex.Number`). نحوّل الرقم لجملة يفهمها المستخدم.

**Explain it simply (say this out loud):**
الـ connection string هو العنوان الذي يوصلنا للمخزن، وليس المخزن نفسه. البرنامج يجرب LocalDB خمس مرات لأنه ممكن يكون لسه بيفتح، وبعدين يجرب سيرفرات تانية. نتأكد من النجاح بفتح اتصال حقيقي، وليس بالثقة في أي أمر. ولو حصل خطأ، نترجم رقمه لرسالة واضحة.

**Likely examiner questions:**
- Q: ما الفرق بين الـ connection string والـ database؟
  A: الـ connection string مجرد نص فيه العنوان وطريقة الدخول. القاعدة هي المخزن نفسه الموجود على السيرفر.
- Q: ليه بتجرب LocalDB أكثر من مرة؟
  A: لأن LocalDB يبدأ عند أول طلب، وأحيانًا يحتاج ثواني. فنجرب 5 مرات بينها ثانية.
- Q: معنى `Integrated Security=True`؟
  A: الدخول بحساب Windows الحالي، فلا نحتاج username/password في الكود.
- Q: ليه `_resolvedServer`؟
  A: Cache: نجرب السيرفرات مرة واحدة فقط، وبعدها كل connection string يستخدم نفس النتيجة.

**Possible live edit:** "خلّي محاولات LocalDB ثلاثة بدل خمسة" ← `DatabaseHelper.cs:25`:
`private const int LocalDbProbeAttempts = 5;` ← `private const int LocalDbProbeAttempts = 3;`

---

### (2) إنشاء القاعدة والـ Seeding  —  `DAL/DatabaseInitializer.cs` + `Database/ClinicManagementDB.sql`
**Who explains it:** العضو 1

**What it does (one sentence):** عند تشغيل البرنامج يتأكد أن القاعدة موجودة (أو يرجع ملف `.mdf` قديم أو ينشئها)، ثم ينشئ الجداول بالقيود ويضيف بيانات تجريبية مرة واحدة فقط.

**The code — الجداول والقيود:**   (`DAL/DatabaseInitializer.cs:142-167`)
```sql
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

IF OBJECT_ID('dbo.ClinicAuditLog', 'U') IS NULL
CREATE TABLE ClinicAuditLog (
    LogId          INT            IDENTITY(1,1) PRIMARY KEY,
    AppointmentId  INT            NOT NULL
        FOREIGN KEY REFERENCES Appointments(AppointmentId) ON DELETE NO ACTION,
    // ...
```

**Line by line:**
- `IF OBJECT_ID(...) IS NULL`: أنشئ الجدول فقط لو مش موجود، فتشغيل البرنامج مرة ثانية لا يمسح شيئًا.
- `IDENTITY(1,1) PRIMARY KEY`: رقم فريد يزيد تلقائيًا (1، 2، 3...).
- `FOREIGN KEY REFERENCES Patients(PatientId)`: الموعد لازم يشاور على مريض موجود فعلًا.
- `ON DELETE NO ACTION`: لا يمكن حذف مريض عنده مواعيد ← خطأ 547.
- `CHECK (Status IN (...))`: الحالة لازم تكون واحدة من 5 فقط.
- قيود أخرى في نفس الملف: `Users.Username ... UNIQUE` (سطر 112)، `CHECK (Role IN ('Admin','Receptionist','Doctor'))` (سطر 115)، `CHECK (ConsultationFee >= 0)` (سطر 127)، `CHECK (Gender IN ('Male','Female','Other'))` (سطر 135).
- نفس التعريفات موجودة في `Database/ClinicManagementDB.sql` (سطر 23–94) للتشغيل اليدوي في SSMS.

**إرجاع ملف `.mdf` موجود (Attach):**   (`DAL/DatabaseInitializer.cs:213-238`)
```csharp
using (var check = new SqlCommand("SELECT DB_ID(@db);", master))
{
    check.Parameters.Add("@db", System.Data.SqlDbType.NVarChar, 128).Value = db;
    if (check.ExecuteScalar() != DBNull.Value) return;                       // case 1
}

string dataDir = ServerProperty(master, "InstanceDefaultDataPath");
// ...
if (File.Exists(mdf))
{
    string attach = File.Exists(ldf)
        ? $"CREATE DATABASE {Name(db)} ON (FILENAME = {Text(mdf)}), (FILENAME = {Text(ldf)}) FOR ATTACH;"
        : $"CREATE DATABASE {Name(db)} ON (FILENAME = {Text(mdf)}) FOR ATTACH_REBUILD_LOG;";
    if (TryExecute(master, attach)) return;
}
// ...
if (TryExecute(master, $"CREATE DATABASE {Name(db)};")) return;              // case 3
```
- `DB_ID` بـ `ExecuteScalar`: هل القاعدة مسجلة؟ لو نعم ← لا نفعل شيئًا.
- لو ملف `.mdf` القديم موجود على الديسك (مثلًا بعد حذف instance الـ LocalDB) ← `FOR ATTACH` فترجع البيانات القديمة.
- لو مافيش ملف ← `CREATE DATABASE` عادي.

**`InitializeDatabase()` تشتغل مرة واحدة:**   (`Database/DatabaseHelper.cs:110-119`)
```csharp
public static bool InitializeDatabase()
{
    lock (_initLock)
    {
        if (_initAttempted) return _isInitialized;
        _initAttempted = true;
        _isInitialized = DatabaseInitializer.Initialize();
        return _isInitialized;
    }
}
```
- تُستدعى من `Program.cs:21` ومن `FrmLogin.cs:37`. المرة الثانية ترجع النتيجة المحفوظة فقط، فلا تظهر رسالة التحذير مرتين.

**`SeedAppointments()` داخل Transaction:**   (`DAL/DatabaseInitializer.cs:381-385`, `439-464`)
```csharp
using (var cmd = new SqlCommand("SELECT COUNT(1) FROM Appointments;", conn))
{
    int count = (int)cmd.ExecuteScalar();
    if (count > 0) return;
}
// ...
using (var tx = conn.BeginTransaction())
{
    try
    {
        foreach (var r in rows)
        {
            using (var ins = new SqlCommand(
                @"INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, TimeSlot, Status)
                  VALUES (@p, @d, @date, @slot, @status);", conn, tx))
            {
                // ...
                ins.ExecuteNonQuery();
            }
        }
        tx.Commit();
    }
    catch
    {
        tx.Rollback();
        throw;
    }
}
```
- لو فيه مواعيد أصلًا ← نخرج (Seed مرة واحدة فقط).
- التواريخ نسبية لليوم (`DateTime.Today.AddDays(offset)`، سطر 417)، فيظهر دائمًا مواعيد "النهارده" في الطابور.
- كل الـ 16 موعد في Transaction واحدة: إما كلهم يدخلوا أو ولا واحد.

**Explain it simply (say this out loud):**
أول ما البرنامج يفتح، يتأكد أن المخزن موجود. لو الملف القديم موجود على الجهاز يرجعه، ولو لا ينشئ مخزن جديد. بعدها ينشئ الرفوف (الجداول) بقواعد واضحة: PK و FK و CHECK. وبعدين يحط بيانات تجريبية مرة واحدة بس، لو الجداول فاضية.

**Likely examiner questions:**
- Q: ما الفرق بين PK و FK؟
  A: PK يميّز كل صف (رقم فريد). FK يربط صف بصف في جدول تاني، مثلًا الموعد مربوط بمريض موجود.
- Q: لو شغلت البرنامج مرتين، الداتا هتتكرر؟
  A: لا. كل Seed يبدأ بـ `SELECT COUNT(1)` ولو فيه صفوف يخرج، والجداول محمية بـ `IF OBJECT_ID(...) IS NULL`.
- Q: ليه `CREATE DATABASE` مش بـ parameters؟
  A: SQL Server لا يقبل parameters لأسماء القواعد ومسارات الملفات، فالكود يعمل escape بـ `Name()` و `Text()` (سطر 257–258)، والقيم تأتي من الكود والسيرفر وليس من المستخدم.
- Q: ليه Seed المواعيد في Transaction؟
  A: علشان ما يدخلش نصهم بس لو حصل خطأ في النص.

**Possible live edit:** "ضيف CHECK إن رسوم الكشف أكبر من صفر" ← `DatabaseInitializer.cs:127`:
`CHECK (ConsultationFee >= 0)` ← `CHECK (ConsultationFee > 0)`
(ملاحظة: يطبَّق على قاعدة جديدة فقط، لأن الجدول الموجود لا يُعاد إنشاؤه.)

<div class="page-break"></div>

# العضو 2 — تسجيل الدخول + الصلاحيات

### (3) تسجيل الدخول وكلمات المرور  —  `Forms/FrmLogin.cs`
**Who explains it:** العضو 2

**What it does (one sentence):** يأخذ username و password، يحوّل الباسورد لـ SHA-256 hash، ويبحث عن المستخدم بـ `SqlDataReader` وبـ parameters.

**The code:**   (`Forms/FrmLogin.cs:114-144`)
```csharp
private User AuthenticateUser(string username, string password)
{
    string hash = DatabaseHelper.HashPassword(password);

    string sql = @"SELECT TOP 1 UserId, Username, Role
                   FROM   Users
                   WHERE  LOWER(Username) = LOWER(@user)
                     AND  PasswordHash = @hash;";

    using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
    {
        conn.Open();
        using (var cmd = new SqlCommand(sql, conn))
        {
            cmd.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = username;
            cmd.Parameters.Add("@hash", SqlDbType.NVarChar, 100).Value = hash;

            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    return new User(
                        reader.GetInt32(reader.GetOrdinal("UserId")),
                        reader.GetString(reader.GetOrdinal("Username")),
                        reader.GetString(reader.GetOrdinal("Role")));
                }
            }
        }
    }
    return null;
}
```

**Line by line:**
- سطر 116: نحوّل الباسورد لـ hash. لا نقارن الباسورد نفسه أبدًا.
- سطر 118–121: الاستعلام يقارن الـ username (بدون فرق بين حروف كبيرة وصغيرة بسبب `LOWER`) والـ hash.
- سطر 123–125: نفتح الاتصال. `using` يقفله تلقائيًا حتى لو حصل خطأ.
- سطر 128–129: الـ parameters: `@user` و `@hash` صناديق مقفولة.
- سطر 131: `ExecuteReader()` يرجع `SqlDataReader`.
- سطر 133: `reader.Read()` = هل فيه صف؟ لو نعم ← المستخدم صحيح.
- سطر 135–138: نقرأ الأعمدة ونبني object `User` فيه الـ Role.
- سطر 143: مافيش صف ← `null` ← "Invalid username or password."

**SHA-256:**   (`Database/DatabaseHelper.cs:122-133`)
```csharp
public static string HashPassword(string plainText)
{
    if (plainText == null) plainText = string.Empty;
    using (SHA256 sha = SHA256.Create())
    {
        byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(plainText));
        StringBuilder sb = new StringBuilder();
        foreach (byte b in bytes)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }
}
```
- الباسورد ← bytes ← 32 byte hash ← نص hex طوله 64 حرف. نفس الباسورد يعطي دائمًا نفس الـ hash، ولا يمكن الرجوع من الـ hash للباسورد.

**تشغيل الـ login بدون تجميد الشاشة:**   (`Forms/FrmLogin.cs:72-77`)
```csharp
btnLogin.Enabled = false;
picLoading.Visible = true;

try
{
    User user = await Task.Run(() => AuthenticateUser(username, password));
```
- `Task.Run` يشغّل الاستعلام في thread تاني، فالشاشة لا تتجمد.

**Explain it simply (say this out loud):**
استخدمنا `SqlDataReader` لأننا محتاجين صف واحد بسرعة؛ كأنك واقف عند باب المخزن وبتبص على سطر واحد. الباسورد لا يُخزَّن كما هو، نخزن الـ SHA-256 hash فقط. وكل ما يكتبه المستخدم يدخل في parameters، فلو كتب `admin' --` أو `' OR 1=1 --` يُعامل كاسم عادي ولا يتنفذ كـ SQL.

**Likely examiner questions:**
- Q: ليه `SqlDataReader` مش `SqlDataAdapter`؟
  A: محتاجين صف واحد للقراءة فقط. الـ Reader أسرع وأخف (forward-only, read-only). الـ Adapter يملأ DataTable كامل في الذاكرة.
- Q: إيه اللي يحصل لو كتبت `' OR 1=1 --` في الـ username؟
  A: لا شيء. القيمة تدخل كنص داخل `@user`، فالسيرفر يبحث عن مستخدم اسمه حرفيًا `' OR 1=1 --` ولا يجده.
- Q: ليه hash مش encryption؟
  A: الـ hash طريق في اتجاه واحد. حتى لو حد سرق الجدول، مش هيعرف الباسورد الأصلي بسهولة.
- Q: إيه فايدة `using`؟
  A: يقفل الـ connection والـ reader تلقائيًا ويرجع الاتصال للـ pool، حتى لو حصل exception.

**Possible live edit:** "خلّي الـ username حساس لحالة الأحرف" ← `FrmLogin.cs:120`:
`WHERE  LOWER(Username) = LOWER(@user)` ← `WHERE  Username = @user COLLATE Latin1_General_CS_AS`
أو أسهل: "غيّر رسالة الخطأ" ← سطر 88: `lblStatus.Text = "Invalid username or password.";`

---

### (4) الصلاحيات (Roles)  —  `Forms/FrmMain.cs` + `FrmPatients.cs` + `FrmWaitingQueue.cs`
**Who explains it:** العضو 2

**What it does (one sentence):** حسب الـ Role الذي جاء من القاعدة عند الـ login، نخفي الأزرار التي لا يحق للمستخدم استخدامها ونعيد ترتيب القائمة الجانبية.

**The code:**   (`Forms/FrmMain.cs:80-106`)
```csharp
// Doctors management and Reports & Statistics are Admin-only: Doctor and Receptionist
// users simply don't see them.
bool admin = IsAdmin;
btnNavDoctors.Visible = admin;
btnNavReports.Visible = admin;
RestackSidebar();
// ...
private void RestackSidebar()
{
    const int buttonStep = 44, sectionGap = 12, headerStep = 20;
    int y = lblNavSectionCore.Top + headerStep;

    foreach (Button b in new[] { btnNavDashboard, btnNavDoctors, btnNavPatients })
        if (b.Visible) { b.Top = y; y += buttonStep; }

    y += sectionGap;
    lblNavSectionModules.Top = y;
    y += headerStep;

    foreach (Button b in new[] { btnNavAppointments, btnNavQueue, btnNavReports })
        if (b.Visible) { b.Top = y; y += buttonStep; }
}
```

**Line by line:**
- سطر 29: `IsAdmin => _currentUser != null && _currentUser.IsAdmin;` (والـ `IsAdmin` في `Models/User.cs:30` يقارن الـ Role بـ "Admin").
- سطر 53–73 (في `ApplyUserSession`): لكل Role لون badge مختلف، والـ label يعرض الـ Role المقروء من القاعدة.
- سطر 83–84: Doctors و Reports للـ Admin فقط.
- سطر 92–106: `RestackSidebar` ينزل من فوق لتحت ويحط كل زر **ظاهر** تحت اللي قبله، فلا تبقى فراغات مكان الأزرار المخفية.
- حماية إضافية: `btnNavDoctors_Click` (سطر 434–437) يستدعي `EnsureAdmin(...)` قبل فتح الشاشة.

**إخفاء Delete للطبيب:**   (`Forms/FrmPatients.cs:22-23`, `32-36`)
```csharp
private bool IsDoctorView => _currentUser != null && _currentUser.IsDoctor;
private bool CanDelete => !IsDoctorView;
// ...
if (!CanDelete)
{
    btnDelete.Visible = false;
    btnCancel.Left = btnDelete.Left;
}
```
- الطبيب لا يرى زر Delete، وزر Cancel ياخد مكانه. وكمان بيانات المريض الشخصية read-only (سطر 41–46)، والطبيب يعدل الملاحظات الطبية فقط.

**إخفاء check-in و paging للطبيب:**   (`Forms/FrmWaitingQueue.cs:43-49`)
```csharp
if (IsDoctorView)
{
    // Check-in and paging the doctor are front-desk tasks.
    btnCheckIn.Visible = false;
    btnSendNotification.Visible = false;
    lblPageTitle.Text = "Waiting Room Queue (Doctor View)";
}
```
- وفي `UpdateButtons` (سطر 191، 194) فيه `!IsDoctorView` كمان، فحتى لو الزر ظهر بطريقة ما يفضل disabled.

**Explain it simply (say this out loud):**
عند الـ login بنقرأ الـ Role من القاعدة. الـ Admin يشوف كل حاجة. الـ Receptionist ما يشوفش Doctors ولا Reports. الـ Doctor كمان ما يقدرش يمسح مريض ولا يعمل check-in. بعد ما نخفي الأزرار، `RestackSidebar` يرتب الباقي بدون فراغات.

**Likely examiner questions:**
- Q: الـ Role بيتحدد منين؟
  A: من عمود `Role` في جدول `Users`، نقرأه بالـ `SqlDataReader` في `AuthenticateUser`، ونبعته لـ `FrmMain` في الـ constructor.
- Q: لو أخفيت الزر بس، ده كفاية أمنيًا؟
  A: في الـ UI أضفنا حماية تانية: `EnsureAdmin` قبل فتح الشاشات، و `!CanDelete` في `btnDelete_Click` (سطر 415). في نظام حقيقي نتأكد كمان على مستوى السيرفر.
- Q: ليه محتاجين `RestackSidebar`؟
  A: الأزرار ليها مكان ثابت في الـ Designer. لو أخفينا واحد يفضل مكانه فاضي، فبنعيد حساب `Top` لكل زر ظاهر.

**Possible live edit:** "اخفي المواعيد عن الطبيب" ← في `FrmMain.cs` بعد سطر 84 أضف:
`btnNavAppointments.Visible = !(_currentUser?.IsDoctor ?? false);`
والسطر 85 `RestackSidebar();` هيرتب الباقي تلقائيًا.

<div class="page-break"></div>

# العضو 3 — المرضى (CRUD)

### (5) المرضى CRUD  —  `Forms/FrmPatients.cs` (+ `DAL/PatientDAL.cs`)
**Who explains it:** العضو 3

**What it does (one sentence):** يعرض المرضى في جدول عن طريق DataAdapter ← DataTable ← BindingSource ← DataGridView، ويعمل بحث وفلترة وإضافة وتعديل وحذف.

> **مهم:** `FrmPatients` يتصل بالقاعدة **مباشرة** ولا يستخدم `PatientDAL`. من `PatientDAL` يُستخدم فقط `GetCount()` في `FrmMain.cs:354`.

**The code — التحميل:**   (`Forms/FrmPatients.cs:96-118`)
```csharp
WHERE  (@keyword IS NULL OR FullName LIKE @keyword
                         OR Phone LIKE @keyword
                         OR Address LIKE @keyword)
  AND  (@gender  IS NULL OR Gender = @gender)
ORDER  BY FullName ASC;";
// ...
using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
using var cmd = new SqlCommand(query, conn);

cmd.Parameters.Add("@keyword", SqlDbType.NVarChar, 200).Value =
    string.IsNullOrWhiteSpace(keyword) ? (object)DBNull.Value : $"%{keyword}%";
cmd.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value =
    string.IsNullOrWhiteSpace(gender) ? (object)DBNull.Value : gender;

using var adapter = new SqlDataAdapter(cmd);
_patientsTable = new DataTable();
adapter.Fill(_patientsTable);

_bindingSource = new BindingSource();
_bindingSource.DataSource = _patientsTable;
dgvPatients.DataSource = _bindingSource;
```

**Line by line:**
- سطر 96–99: البحث: لو `@keyword` = NULL ← رجّع الكل. لو فيه كلمة ← ابحث بـ `LIKE` في الاسم والتليفون والعنوان.
- سطر 107–108: نحط `%` حول الكلمة علشان "يحتوي على". لو فاضي نبعت `DBNull.Value`.
- سطر 112–114: الـ DataAdapter يفتح الاتصال، يملأ الـ DataTable، ويقفل الاتصال لوحده.
- سطر 116–118: BindingSource يربط الـ DataTable بالـ DataGridView.
- البحث بيشتغل من `txtSearch_TextChanged` (سطر 139–142) و `cmbFilterGender_SelectedIndexChanged` (سطر 144–148): كل تغيير يعيد `LoadPatients()`.
- **ملاحظة:** البحث والفلترة بيتعملوا في SQL (WHERE)، **وليس** بـ `BindingSource.Filter`.

**اختيار صف بالـ BindingSource:**   (`Forms/FrmPatients.cs:163-166`)
```csharp
if (_bindingSource.Current is DataRowView drv)
{
    _editingPatientId = Convert.ToInt32(drv["PatientId"]);
    txtName.Text = drv["FullName"]?.ToString() ?? "";
```
- `BindingSource.Current` = الصف المختار حاليًا، فنملأ الفورم منه.

**الحذف بـ ExecuteNonQuery + إعادة الربط:**   (`Forms/FrmPatients.cs:430-442`)
```csharp
using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
conn.Open();

string deleteSql = "DELETE FROM Patients WHERE PatientId = @id;";
using var cmd = new SqlCommand(deleteSql, conn);
cmd.Parameters.Add("@id", SqlDbType.Int).Value = _editingPatientId;
cmd.ExecuteNonQuery();

MessageBox.Show("Patient record deleted successfully.", "Deleted",
    MessageBoxButtons.OK, MessageBoxIcon.Information);

// Re-fill and rebind DataTable / BindingSource immediately
LoadPatients();
```
- Insert (سطر 327–338) و Update (سطر 302–320) بنفس الفكرة: SQL بـ parameters ← `ExecuteNonQuery()` ← `LoadPatients()`.
- لو المريض عنده مواعيد ← FK يرفض ← `SqlException` رقم 547 ← `HandleSqlException` (سطر 475–478) يعرض "linked to existing appointments".
- التحقق قبل القاعدة في `ValidateForm` (سطر 219–271): الاسم ≥ 3 حروف، تليفون مصري بالـ Regex `^01[0125][0-9]{8}$`.

**Explain it simply (say this out loud):**
الـ DataAdapter هو الجرسون: يروح المخزن، يملأ الصينية (DataTable) في رحلة واحدة، ويقفل الباب. الـ BindingSource يربط الصينية بالجدول اللي على الشاشة. وبعد أي إضافة أو تعديل أو حذف بـ `ExecuteNonQuery`، بنعيد التحميل فورًا علشان الشاشة تعرض آخر بيانات.

**Likely examiner questions:**
- Q: إيه اللي بيرجعه `ExecuteNonQuery`؟
  A: عدد الصفوف التي تغيّرت. لو حذفنا مريض واحد يرجع 1. (في الكود الحالي ما بنستخدمش القيمة.)
- Q: ليه بنعيد `LoadPatients()` بعد كل تغيير؟
  A: الـ DataTable نسخة في الذاكرة (disconnected). القاعدة اتغيرت، فلازم نملأ الصينية من جديد.
- Q: الـ BindingSource متوصل بالـ DataAdapter؟
  A: لا. متوصل بالـ DataTable. الـ DataAdapter دوره يملأ الـ DataTable فقط.
- Q: إيه اللي يحصل لو حذفت مريض عنده موعد؟
  A: القاعدة ترفض بسبب الـ FOREIGN KEY (خطأ 547)، ونعرض رسالة واضحة ولا يتحذف شيء.

**Possible live edit:** "اعرض عدد الصفوف المحذوفة" ← `FrmPatients.cs:436-438`:
`cmd.ExecuteNonQuery();` ← `int rows = cmd.ExecuteNonQuery();`
و `"Patient record deleted successfully."` ← `$"{rows} patient record(s) deleted."`

<div class="page-break"></div>

# العضو 4 — الأطباء (CRUD)

### (6) الأطباء CRUD  —  `DAL/DoctorDAL.cs` + `Forms/FrmDoctors.cs`
**Who explains it:** العضو 4

**What it does (one sentence):** إدارة الأطباء (للـ Admin فقط): عرض، بحث بالتخصص، إضافة، تعديل، حذف، وقائمة تخصصات تُقرأ من القاعدة.

> **مهم:** `FrmDoctors` لا يستخدم `DoctorDAL`؛ يتصل بالقاعدة مباشرة. `DoctorDAL.Insert()` مع `SCOPE_IDENTITY()` موجودة لكن **لا تُستدعى من أي فورم**. من `DoctorDAL` يُستخدم `GetAll()` فقط في `FrmMain.cs:354`.

**The code — `Insert()` مع `SCOPE_IDENTITY()`:**   (`DAL/DoctorDAL.cs:113-133`)
```csharp
public int Insert(Doctor doctor)
{
    string sql = @"INSERT INTO Doctors
                       (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee)
                   VALUES
                       (@name, @specialty, @phone, @email, @days, @fee);
                   SELECT SCOPE_IDENTITY();";
    try
    {
        object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
        {
            cmd.Parameters.Add("@name",      SqlDbType.NVarChar, 100).Value = doctor.FullName ?? "";
            cmd.Parameters.Add("@specialty", SqlDbType.NVarChar, 80).Value = doctor.Specialty ?? "";
            cmd.Parameters.Add("@phone",     SqlDbType.NVarChar, 15).Value = doctor.Phone ?? "";
            cmd.Parameters.Add("@email",     SqlDbType.NVarChar, 100).Value =
                string.IsNullOrWhiteSpace(doctor.Email) ? (object)DBNull.Value : doctor.Email;
            // ...
            cmd.Parameters.Add("@fee",       SqlDbType.Decimal).Value = doctor.ConsultationFee;
        });
        return Convert.ToInt32(result);
    }
```

**Line by line:**
- سطر 115–118: INSERT عادي بـ parameters.
- سطر 119: `SELECT SCOPE_IDENTITY();` يرجع الـ ID الجديد الذي أنشأه `IDENTITY` في **نفس الـ scope**.
- سطر 122: نستخدم `ExecuteScalar` (وليس NonQuery) لأننا محتاجين قيمة واحدة: الـ ID الجديد.
- سطر 127–128: Email فاضي ← نخزن `NULL` بدل نص فاضي.
- سطر 133: نحول النتيجة لـ int ونرجعها.

**`LoadSpecialtiesLookup()` بـ `SqlDataReader`:**   (`Forms/FrmDoctors.cs:111-135`)
```csharp
using var conn = new SqlConnection(DatabaseHelper.ConnectionString);
conn.Open();
using var cmd = new SqlCommand("SELECT DISTINCT Specialty FROM Doctors ORDER BY Specialty;", conn);
using var reader = cmd.ExecuteReader();

cmbFilterSpecialty.Items.Clear();
cmbFilterSpecialty.Items.Add("All Specialties");
// ...
while (reader.Read())
{
    string spec = reader.GetString(0);
    cmbFilterSpecialty.Items.Add(spec);
    if (cmbSpecialty.FindStringExact(spec) < 0)
        cmbSpecialty.Items.Add(spec);
}
cmbFilterSpecialty.SelectedIndex = 0;
```
- `SELECT DISTINCT` = كل تخصص مرة واحدة.
- `while (reader.Read())` = نمشي صف صف ونضيف للـ ComboBox. الـ Reader مناسب لأننا بنقرأ مرة واحدة للأمام فقط.
- في `cmbSpecialty` قائمة ثابتة (سطر 120–126)، ونضيف أي تخصص جديد من القاعدة مش موجود فيها.

**الحفظ في الفورم:**   (`Forms/FrmDoctors.cs:339-350`, `357-358`)
```csharp
string insertSql = @"
    INSERT INTO Doctors (FullName, Specialty, Phone, Email, WorkingDays, ConsultationFee)
    VALUES (@name, @specialty, @phone, @email, @days, @fee);";
// ...
cmd.ExecuteNonQuery();
// ...
LoadDoctors();
LoadSpecialtiesLookup();
```
- بعد الحفظ نعيد تحميل الجدول **والتخصصات**، علشان لو أضفنا تخصص جديد يظهر في الفلتر.
- الرسوم تظهر بـ EGP من SQL نفسه: `+ ' EGP' AS FeeDisplay` (سطر 62).

**Explain it simply (say this out loud):**
لما نضيف طبيب، `SCOPE_IDENTITY()` يرجّع لنا رقم الطبيب الجديد اللي القاعدة عملته، وبنقرأه بـ `ExecuteScalar` لأنه قيمة واحدة. قائمة التخصصات بنقرأها بـ `SqlDataReader` صف صف، زي ما تقرا ورقة وانت واقف على باب المخزن. وبعد أي حفظ بنعيد التحميل.

**Likely examiner questions:**
- Q: الفرق بين `SCOPE_IDENTITY()` و `@@IDENTITY`؟
  A: `SCOPE_IDENTITY()` يرجع آخر ID اتعمل في نفس الـ scope (الأمر بتاعنا). `@@IDENTITY` ممكن يرجع ID من trigger في جدول تاني.
- Q: ليه `ExecuteScalar` مع الـ Insert هنا؟
  A: لأن الأمر بيرجع قيمة واحدة في الآخر (الـ ID الجديد).
- Q: ليه `FrmDoctors` مش بيستخدم `DoctorDAL`؟
  A: (إجابة صريحة) الفورم مكتوب يعرض ADO.NET مباشرة (DataAdapter + BindingSource). الـ DAL موجود كطبقة جاهزة وبيستخدمه الـ Dashboard. ممكن نوحّدهم لاحقًا.
- Q: ليه Reader في التخصصات و Adapter في الجدول؟
  A: التخصصات قراءة سريعة مرة واحدة لـ ComboBox. الجدول محتاج DataTable في الذاكرة علشان الـ BindingSource والاختيار.

**Possible live edit:** "اعرض رقم الطبيب الجديد بعد الإضافة" ← `FrmDoctors.cs:341` و `350`:
أضف `SELECT CAST(SCOPE_IDENTITY() AS INT);` بعد الـ `VALUES (...)`، وغيّر `cmd.ExecuteNonQuery();` إلى
`int newId = Convert.ToInt32(cmd.ExecuteScalar());` ثم `MessageBox.Show($"Doctor #{newId} registered successfully!");`

<div class="page-break"></div>

# العضو 5 — المواعيد + Transaction

### (7) المواعيد  —  `DAL/AppointmentDAL.cs` + `Forms/FrmAppointments.cs`
**Who explains it:** العضو 5

**What it does (one sentence):** يحجز موعدًا ويسجّل الحدث في `ClinicAuditLog` داخل Transaction واحدة، ويمنع الحجز المزدوج، ويغيّر حالة الموعد.

**The code — `Insert()` بالـ Transaction:**   (`DAL/AppointmentDAL.cs:145-203`)
```csharp
using (var conn = new SqlConnection(DatabaseHelper.ConnectionString))
{
    conn.Open();
    using (SqlTransaction tx = conn.BeginTransaction())
    {
        try
        {
            // ... (double-booking check inside the transaction, lines 153-167)
            string insertSql = @"
                INSERT INTO Appointments (PatientId, DoctorId, AppointmentDate, TimeSlot, Status, TicketNumber, Notes)
                OUTPUT INSERTED.AppointmentId
                VALUES (@p, @d, @date, @slot, @status, @ticket, @notes);";

            int newId;
            using (var cmd1 = new SqlCommand(insertSql, conn, tx))
            {
                // ... parameters
                newId = Convert.ToInt32(cmd1.ExecuteScalar());
            }

            string auditSql = @"
                INSERT INTO ClinicAuditLog (AppointmentId, ActionTaken, PerformedBy)
                VALUES (@appId, @action, @user);";

            using (var cmd2 = new SqlCommand(auditSql, conn, tx))
            {
                cmd2.Parameters.Add("@appId", SqlDbType.Int).Value = newId;
                cmd2.Parameters.Add("@action", SqlDbType.NVarChar, 100).Value = "Appointment Booked";
                cmd2.Parameters.Add("@user", SqlDbType.NVarChar, 50).Value = performedBy;
                cmd2.ExecuteNonQuery();
            }

            tx.Commit();
            return newId;
        }
```
وفي الـ catch (سطر 205–213):
```csharp
catch (SqlException ex)
{
    try { tx.Rollback(); } catch { /* ... */ }
    throw new Exception(DatabaseHelper.TranslateSqlException(ex), ex);
}
```

**Line by line:**
- سطر 148: `BeginTransaction()` = نبدأ "صفقة".
- سطر 156 و 176 و 194: `new SqlCommand(sql, conn, tx)`: الـ parameter التالت هو الـ Transaction. (هذا نفس `cmd.Transaction = tx;`.) لو نسيناه ← exception.
- سطر 153–167: نعد المواعيد النشطة لنفس الطبيب ونفس الوقت **داخل** الـ Transaction. لو موجود ← `Rollback` ونرجع 0.
- سطر 172: `OUTPUT INSERTED.AppointmentId` يرجع الـ ID الجديد مباشرة من الـ INSERT، فنقرأه بـ `ExecuteScalar` (سطر 186).
- سطر 190–200: الأمر التاني: سجل في الـ Audit Log بالـ ID الجديد.
- سطر 202: الاتنين نجحوا ← `Commit`.
- سطر 205–213: أي خطأ ← `Rollback`، فلا يبقى موعد بدون سجل.

**`CountActive()` بـ `ExecuteScalar` لمنع الحجز المزدوج:**   (`DAL/AppointmentDAL.cs:101-128`)
```csharp
public bool DoctorHasConflict(int doctorId, DateTime date, string timeSlot, int excludeAppointmentId = 0)
    => CountActive("DoctorId", doctorId, date, timeSlot, excludeAppointmentId) > 0;
// ...
private int CountActive(string column, int id, DateTime date, string timeSlot, int excludeId)
{
    // column is one of two compile-time constants, never user input.
    string sql = $@"SELECT COUNT(1) FROM Appointments
                    WHERE {column} = @id AND AppointmentDate = @date AND TimeSlot = @slot
                      AND Status IN {ActiveStatusList} AND AppointmentId <> @exclude;";
    try
    {
        object result = DatabaseHelper.ExecuteScalar(sql, cmd =>
        {
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            // ...
        });
        return Convert.ToInt32(result);
```
- سؤال جوابه رقم واحد: "كم موعد نشط لنفس الطبيب في نفس اليوم والساعة؟" لو > 0 ← تعارض.
- `{column}` ثابت من الكود ("DoctorId" أو "PatientId")، وليس من المستخدم، فلا خطر SQL injection.
- `AppointmentId <> @exclude`: وقت التعديل لا نعتبر الموعد نفسه تعارضًا.
- يُستدعى من `FrmAppointments.cs:476` و `483` قبل الحفظ.

**`ChangeStatus()`:**   (`DAL/AppointmentDAL.cs:282-306`)
```csharp
string updateSql = @"
    UPDATE Appointments SET
        Status       = @to,
        TicketNumber = CASE
            WHEN @to IN ('Waiting','In Consultation') AND TicketNumber IS NULL
                THEN (SELECT ISNULL(MAX(a2.TicketNumber), 0) + 1
                      FROM Appointments a2 WHERE a2.AppointmentDate = Appointments.AppointmentDate)
            WHEN @to = 'Scheduled' THEN NULL
            ELSE TicketNumber END
    WHERE AppointmentId = @id AND Status = @from;";
// ...
    rows = cmd1.ExecuteNonQuery();
}

if (rows == 0)
{
    tx.Rollback();
    return false;
}
```
- `WHERE ... AND Status = @from`: نغير الحالة فقط لو لسه على الحالة القديمة. لو حد غيرها قبلنا ← 0 صفوف ← `Rollback`.
- لما الحالة تبقى Waiting ← رقم تذكرة = أكبر رقم النهارده + 1.
- بعدها (سطر 309–320) سجل Audit: `"Status changed: {fromStatus} → {toStatus}"` ثم `Commit`.

**`LoadLookups()` بالـ Reader:**   (`Forms/FrmAppointments.cs:77-90`)
```csharp
string docSql = "SELECT DoctorId, FullName, Specialty, WorkingDays, ConsultationFee FROM Doctors ORDER BY FullName ASC;";
using (var cmd = new SqlCommand(docSql, conn))
using (var reader = cmd.ExecuteReader())
{
    while (reader.Read())
    {
        int id = reader.GetInt32(0);
        string name = reader.GetString(1);
        string spec = reader.GetString(2);
        string days = reader.IsDBNull(3) ? "" : reader.GetString(3);
        decimal fee = reader.GetDecimal(4);
        // ...
        cmbDoctor.Items.Add(new ComboItem(id, $"{name} - {spec}"));
```
- نملأ ComboBox الأطباء والمرضى بـ Reader. `ComboItem` يحفظ الـ Id ويعرض النص.
- `IsDBNull(3)`: WorkingDays ممكن تكون NULL.

**Explain it simply (say this out loud):**
الحجز عمليتين: نضيف الموعد ونكتب سجل في الـ Audit Log. الاتنين لازم ينجحوا مع بعض، ولو واحد فشل نعمل Rollback ومافيش حاجة تتسجل. قبل الحجز بنسأل القاعدة بـ `ExecuteScalar`: "فيه موعد تاني للدكتور ده في نفس الوقت؟"، ولو الإجابة أكتر من صفر بنرفض.

**Likely examiner questions:**
- Q: إيه اللي يحصل لو الـ audit insert فشل؟
  A: يروح للـ catch ← `tx.Rollback()` ← الموعد نفسه يتلغي كأنه ما اتعملش.
- Q: لو نسيت تربط الـ command بالـ transaction؟
  A: يطلع `InvalidOperationException`: الـ connection عليه transaction مفتوحة والـ command مش مربوط بيها.
- Q: ليه `OUTPUT INSERTED.AppointmentId` مش `SCOPE_IDENTITY()`؟
  A: الاتنين ينفعوا. `OUTPUT` يرجّع الـ ID من نفس الـ INSERT مباشرة، وده مناسب جدًا داخل الـ Transaction.
- Q: ليه بنتأكد من التعارض مرتين (في الفورم وفي الـ Insert)؟
  A: الأول في الفورم علشان نعرض رسالة واضحة للدكتور أو المريض. التاني جوه الـ Transaction علشان لو حد حجز في نفس اللحظة.

**Possible live edit:** "غيّر النص المكتوب في الـ Audit Log" ← `AppointmentDAL.cs:197`:
`.Value = "Appointment Booked";` ← `.Value = "Appointment Booked by " + performedBy;`

<div class="page-break"></div>

# العضو 6 — طابور الانتظار (GDI+) + التقارير (GDI+)

### (8) طابور الانتظار + تذكرة GDI+  —  `Forms/FrmWaitingQueue.cs`
**Who explains it:** العضو 6

**What it does (one sentence):** يرسم تذكرة الطابور بنفسه بـ GDI+: ظل، حواف دائرية، header متدرج، خطوط قص متقطعة، رقم كبير، وشارة الحالة.

**The code — الحواف الدائرية + الظل + الـ gradient:**   (`Forms/FrmWaitingQueue.cs:359-369`, `377-400`)
```csharp
private static GraphicsPath RoundedRect(RectangleF r, float radius)
{
    float d = radius * 2;
    var path = new GraphicsPath();
    path.AddArc(r.X, r.Y, d, d, 180, 90);
    path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
    path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    path.CloseFigure();
    return path;
}
// ...
g.SmoothingMode = SmoothingMode.AntiAlias;
// ...
using (GraphicsPath shadow = RoundedRect(new RectangleF(card.X + 3, card.Y + 4, card.Width, card.Height), 14))
using (var shadowBrush = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
    g.FillPath(shadowBrush, shadow);

using (GraphicsPath body = RoundedRect(card, 14))
{
    using (var white = new SolidBrush(Color.White))
        g.FillPath(white, body);

    var header = new RectangleF(card.X, card.Y, card.Width, 52);
    GraphicsState state = g.Save();
    g.SetClip(body);
    using (var grad = new LinearGradientBrush(header, Teal, TealLight, LinearGradientMode.Horizontal))
        g.FillRectangle(grad, header);
    g.Restore(state);
```

**Line by line:**
- سطر 359–369: 4 أقواس (ربع دائرة لكل ركن) = مستطيل بحواف دائرية.
- سطر 377: `AntiAlias` = حواف ناعمة بدل الحواف المسننة.
- سطر 385–387: الظل = نفس الشكل مزاح 3–4 pixels، بلون أسود شفاف (alpha = 30 من 255).
- سطر 389–392: جسم التذكرة أبيض.
- سطر 396–400: `SetClip(body)` يقص الـ gradient على شكل الكارت، فالأركان العلوية تفضل دائرية. `Save/Restore` ترجع الـ clip زي ما كان.
- سطر 398: `LinearGradientBrush` من Teal لـ TealLight أفقيًا.

**الخط المتقطع + الشارة (badge):**   (`Forms/FrmWaitingQueue.cs:488-492`, `453-464`)
```csharp
private static void DrawDashedLine(Graphics g, RectangleF card, float y)
{
    using (var dashPen = new Pen(Color.FromArgb(200, 200, 200), 1) { DashStyle = DashStyle.Dash })
        g.DrawLine(dashPen, card.X + 12, y, card.Right - 12, y);
}
// ...
Color pill = _ticket.Status == Appointment.StatusInConsultation ? Teal
           : _ticket.Status == Appointment.StatusWaiting ? Color.FromArgb(230, 126, 34)
           : Color.FromArgb(41, 128, 185);
using (var pillFont = new Font("Segoe UI", 8.5F, FontStyle.Bold))
{
    SizeF sz = g.MeasureString(_ticket.Status.ToUpperInvariant(), pillFont);
    var pr = new RectangleF(card.X + (card.Width - sz.Width - 24) / 2, y + 4, sz.Width + 24, 24);
    using (GraphicsPath pp = RoundedRect(pr, 12))
    using (var pb = new SolidBrush(pill))
        g.FillPath(pb, pp);
```
- `DashStyle.Dash` = خط القص المتقطع (يتكرر 3 مرات: سطر 424، 440، 469).
- الشارة: اللون حسب الحالة، `MeasureString` يقيس عرض النص علشان الشارة تبقى على قده، ونصف القطر 12 = نصف الارتفاع 24 ← شكل كبسولة.

**Double buffering + إعادة الرسم:**   (`Forms/FrmWaitingQueue.cs:51-57`, `353-357`)
```csharp
// Panel.DoubleBuffered is protected; enable it so the GDI+ ticket repaints without flicker.
typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
             ?.SetValue(pnlTicketPreview, true);
// ...
private void pnlTicketPreview_Resize(object sender, EventArgs e) => pnlTicketPreview.Invalidate();
// ...
private void RenderTicketPreview(Appointment a)
{
    _ticket = a;
    pnlTicketPreview.Invalidate();
}
```
- Double buffering: نرسم في صورة في الذاكرة الأول، وبعدين نعرضها مرة واحدة ← مافيش رعشة (flicker). `DoubleBuffered` خاصية protected، فنفعّلها بـ Reflection.
- `Invalidate()` = "ارسم تاني" ← ويندوز ينادي `pnlTicketPreview_Paint`.

**ملاحظة عن البيانات:** الطابور لا يستخدم BindingSource. `BindGrid` (سطر 93–162) يضيف الصفوف واحد واحد بـ `dgvWaitingQueue.Rows.Add(...)` ويحفظ الموعد في `row.Tag`. البيانات نفسها من `AppointmentDAL.GetTodayQueue()` (DataAdapter + DataTable).

**Explain it simply (say this out loud):**
التذكرة مش صورة جاهزة؛ إحنا بنرسمها بالكود في حدث `Paint`. بنرسم ظل شفاف، وبعدين كارت أبيض بحواف دائرية، وheader بلون متدرج، وخطوط قص متقطعة زي التذكرة الحقيقية. كل ما نختار مريض بنعمل `Invalidate()` فتترسم من جديد، والـ double buffering يمنع الرعشة.

**Likely examiner questions:**
- Q: إمتى بيتنادى `pnlTicketPreview_Paint`؟
  A: لما ويندوز يحتاج يرسم البانل: أول ظهور، تغيير الحجم، أو لما نعمل `Invalidate()`.
- Q: ليه `using` مع كل Brush و Pen و Font؟
  A: دي GDI objects بتاخد موارد من ويندوز، لازم تتعمل لها Dispose وإلا يحصل memory/handle leak.
- Q: إزاي عملت الحواف الدائرية؟
  A: `GraphicsPath` فيه 4 `AddArc`، كل واحد 90 درجة في ركن.
- Q: ليه الطابور مش BindingSource؟
  A: قرار مقصود: كل صف محتاج حسابات (وقت الانتظار المتوقع، لون الحالة) وحفظ object الموعد في `Tag`، فبنبنيه صف صف.

**Possible live edit:** "خلّي الحواف أكثر دائرية" ← `FrmWaitingQueue.cs:385` و `389`:
`RoundedRect(..., 14)` ← `RoundedRect(..., 24)` في السطرين.
أو "غيّر ألوان الـ header" ← سطر 398: `Teal, TealLight` ← `Color.Navy, Color.SteelBlue`.

---

### (9) التقارير + رسم GDI+  —  `Forms/FrmReports.cs`
**Who explains it:** العضو 6

**What it does (one sentence):** يحسب مؤشرات (KPIs) بـ `ExecuteScalar`، يعرض جدول تفصيلي بـ DataAdapter + BindingSource، ويرسم bar chart بـ GDI+.

**The code — الـ KPIs والإيراد بالجنيه:**   (`Forms/FrmReports.cs:104-110`, `128-137`, `205`)
```csharp
string kpiApptSql = "SELECT COUNT(1) FROM Appointments WHERE AppointmentDate BETWEEN @from AND @to;";
using (var cmdAppt = new SqlCommand(kpiApptSql, conn))
{
    cmdAppt.Parameters.Add("@from", SqlDbType.Date).Value = from;
    cmdAppt.Parameters.Add("@to", SqlDbType.Date).Value = to;
    _report.Summary.TotalAppointments = Convert.ToInt32(cmdAppt.ExecuteScalar());
}
// ...
string kpiRevSql = @"
    SELECT ISNULL(SUM(d.ConsultationFee), 0)
    FROM   Appointments a
    JOIN   Doctors d ON d.DoctorId = a.DoctorId
    WHERE  a.Status = 'Completed' AND a.AppointmentDate BETWEEN @from AND @to;";
using (var cmdRev = new SqlCommand(kpiRevSql, conn))
{
    // ... @from, @to
    _report.Summary.RevenueEgp = Convert.ToDecimal(cmdRev.ExecuteScalar());
}
// ...
lblKpiRevenueValue.Text = s.RevenueEgp.ToString("N0") + " EGP";
```

**Line by line:**
- سطر 104–110: "كم موعد في الفترة؟" ← رقم واحد ← `ExecuteScalar`.
- سطر 112–126: بنفس الطريقة: عدد Completed وعدد Cancelled.
- سطر 128–132: الإيراد = مجموع رسوم الكشف للمواعيد **المكتملة** فقط. `JOIN Doctors` لأن الرسوم موجودة في جدول الأطباء.
- `ISNULL(..., 0)`: لو مافيش مواعيد، `SUM` يرجع NULL، فنحوله لـ 0.
- سطر 205: نعرض الرقم بفواصل الآلاف + " EGP".
- كل الأوامر على **نفس الـ connection** (سطر 99–101) بدل ما نفتح اتصال لكل سؤال.
- الجدول التفصيلي: `SqlDataAdapter.Fill(rawDt)` (سطر 158–161) ثم `BindingSource` (سطر 245–247).

**الرسم — `pnlChartCanvas_Paint`:**   (`Forms/FrmReports.cs:306`, `341-352`, `374-383`, `408-412`)
```csharp
g.SmoothingMode = SmoothingMode.AntiAlias;
// ...
using (var gridPen = new Pen(Color.FromArgb(226, 232, 240), 1))
// ...
{
    for (double v = 0; v <= axisMax + step / 2; v += step)
    {
        float yy = (float)(plot.Bottom - v / axisMax * plot.Height);
        g.DrawLine(gridPen, plot.Left, yy, plot.Right, yy);
        // ... tick label
    }
}
// ...
if (barH >= 1)
{
    var barRect = new RectangleF(barX, barY, barW, barH);
    using (var shadow = new SolidBrush(Color.FromArgb(25, 0, 0, 0)))
        g.FillRectangle(shadow, barX + 3, barY + 3, barW, barH - 3);
    using (var grad = new LinearGradientBrush(barRect, ControlPaint.Light(c, 0.35f), c, LinearGradientMode.Vertical))
        g.FillRectangle(grad, barRect);
    using (var edge = new Pen(ControlPaint.Dark(c, 0.05f), 1))
        g.DrawRectangle(edge, barX, barY, barW, barH);
}
// ...
GraphicsState state = g.Save();
g.TranslateTransform(14, plot.Top + plot.Height / 2f);
g.RotateTransform(-90);
g.DrawString(series.yAxis, axFont, axBrush, new RectangleF(-plot.Height / 2f, -9, plot.Height, 18), center);
g.Restore(state);
```

**Line by line:**
- سطر 306: Anti-aliasing = خطوط ونصوص ناعمة.
- سطر 336–338: أكبر قيمة ← `NiceStep` يختار خطوة "حلوة" (1، 2، 2.5، 5، 10…) ← أعلى المحور = أكبر قيمة + 10% تقريبًا.
- سطر 346–351: خطوط الشبكة الأفقية بلون رمادي فاتح، وكل خط عليه رقمه.
- سطر 369–371: ارتفاع العمود = (القيمة ÷ أعلى المحور) × ارتفاع منطقة الرسم. Y بيبدأ من فوق في الشاشة، فنطرح من `plot.Bottom`.
- سطر 377–378: ظل شفاف للعمود.
- سطر 379–380: Gradient عمودي من لون فاتح (`ControlPaint.Light`) للون الأصلي.
- سطر 408–412: عنوان محور Y بالطول: `TranslateTransform` ننقل نقطة الأصل، `RotateTransform(-90)` ندور، نكتب، ثم `Restore`.
- تغيير نوع التقرير (`cmbReportType`) يعمل `Invalidate()` فقط (سطر 438)، بدون ما يسأل القاعدة تاني.

**Explain it simply (say this out loud):**
الأرقام الكبيرة فوق (عدد المواعيد والإيراد) كل واحد فيها سؤال جوابه قيمة واحدة، فبنستخدم `ExecuteScalar`. الإيراد هو مجموع رسوم الكشف للمواعيد المكتملة بس، بالجنيه. والرسم البياني بنرسمه بنفسنا: خطوط شبكة، أعمدة بلون متدرج وظل، وعنوان محور Y بنلفه 90 درجة.

**Likely examiner questions:**
- Q: ليه `ExecuteScalar` للـ KPIs؟
  A: كل KPI رقم واحد (COUNT أو SUM)، فمش محتاجين DataTable ولا Reader.
- Q: إزاي الإيراد بيتحسب؟
  A: `SUM(d.ConsultationFee)` للمواعيد اللي حالتها `Completed` في الفترة، مع JOIN على الأطباء.
- Q: إزاي كتبت النص بالطول؟
  A: `Save` ← `TranslateTransform` ← `RotateTransform(-90)` ← `DrawString` ← `Restore`.
- Q: ليه `ISNULL`؟
  A: `SUM` على صفر صفوف يرجع NULL، و `Convert.ToDecimal(DBNull)` يعمل exception.

**Possible live edit:** "خلّي الأعمدة أرفع" ← `FrmReports.cs:358`:
`float barW = Math.Min(56f, slot * 0.62f);` ← `float barW = Math.Min(36f, slot * 0.45f);`
أو "غيّر لون الشبكة" ← سطر 341: `Color.FromArgb(226, 232, 240)` ← `Color.LightGray`.

<div class="page-break"></div>

# ترتيب العرض (Demo) — 5 إلى 7 دقائق

**الحسابات:** `admin / admin123` — `doctor / doc123` — `receptionist / rec123`

1. **أوقف LocalDB:** في الـ terminal: `sqllocaldb stop MSSQLLocalDB`.
2. **شغّل البرنامج:** لا تظهر أي رسالة خطأ، لأن `TryStartLocalDb()` يشغّله و `GetWorkingServer()` يجرب 5 مرات.
3. **ادخل admin:** الـ badge يظهر "Logged in as: admin (Admin)"، والقائمة فيها كل الأزرار.
4. **Patients:** أضف مريض جديد ← يظهر فورًا ← اكتب جزء من اسمه في البحث ← يتفلتر.
5. **Appointments:** احجز موعد لطبيب ← رسالة "APT-0xx booked successfully".
6. **حجز مزدوج:** نفس الطبيب، نفس اليوم، نفس الوقت ← رسالة "Double Booking" (مرفوض).
7. **Waiting Queue:** اختر مريض Scheduled ← Check In ← يأخذ رقم تذكرة ← التذكرة المرسومة بـ GDI+ تتحدث.
8. **Reports:** الـ KPIs + الإيراد بالـ EGP + الرسم البياني. غيّر نوع التقرير ← الرسم يتغير.
9. **Log out ← doctor:** لا يوجد Doctors ولا Reports. في Patients لا يوجد Delete. في الطابور لا يوجد Check In.
10. **Log out ← receptionist:** لا يوجد Doctors ولا Reports، لكن يقدر يعمل Delete و Check In.

<div class="page-break"></div>

# إجابات صريحة على الأسئلة المحرجة

- **SHA-256 بدون salt؟**
  مناسب لمشروع جامعي. في نظام حقيقي نستخدم bcrypt أو PBKDF2 أو Argon2 مع salt، لأن SHA-256 سريع جدًا ونفس الباسورد يعطي نفس الـ hash (لاحظ أن `receptionist` و `reception` لهم نفس الـ hash في الـ seed).
- **دوال في الـ DAL غير مستخدمة؟**
  نعم. `PatientDAL` و `DoctorDAL` فيهم Insert/Update/Delete/Search، لكن `FrmPatients` و `FrmDoctors` يتصلوا بالقاعدة مباشرة لعرض ADO.NET بوضوح (DataAdapter ← DataTable ← BindingSource). المستخدم فعلًا: `PatientDAL.GetCount()` و `DoctorDAL.GetAll()` في الـ Dashboard. `AppointmentDAL` مستخدم بالكامل.
- **الطابور ليه مش بـ BindingSource؟**
  مقصود: كل صف فيه حسابات (وقت الانتظار المتوقع، لون الحالة) ونحفظ الموعد في `row.Tag`، فبنبنيه صف صف بـ `Rows.Add`.
- **حجز مزدوج في نفس اللحظة بالضبط (race condition)؟**
  الفحص موجود داخل الـ Transaction (`AppointmentDAL.cs:153-167`)، لكن مستوى العزل الافتراضي `READ COMMITTED` لا يقفل الصفوف، فطلبين في نفس الملّي ثانية ممكن ينجحوا الاتنين. الحل: unique filtered index على (DoctorId, AppointmentDate, TimeSlot) للحالات النشطة، أو `WITH (UPDLOCK, HOLDLOCK)` في الفحص.
- **رسالة الخطأ 547:**
  الرسالة دائمًا "linked to existing appointments"، لكن 547 يطلع كمان عند كسر CHECK constraint. في الواقع الفورمز تتحقق قبل الحفظ (`ValidateForm`) فنادرًا ما يحصل.
- **البحث في الشاشات:**
  بيتعمل بإعادة الاستعلام من SQL (WHERE + LIKE + parameters)، وليس بـ `BindingSource.Filter`.
- **قيمة `ExecuteNonQuery` في المرضى والأطباء:**
  الكود لا يستخدم عدد الصفوف الراجع. في `AppointmentDAL` بنستخدمه (`rows == 0` ← Rollback).

# أرقام أخطاء SQL

| الرقم | المعنى | الرسالة في البرنامج |
|---|---|---|
| 2627 / 2601 | تكرار (UNIQUE / PRIMARY KEY) — مثلًا username موجود | Duplicate record detected |
| 547 | كسر FOREIGN KEY أو CHECK — مثلًا حذف مريض عنده مواعيد | Cannot delete... linked to existing appointments |
| 2 / -1 / 53 | لا يمكن الوصول للسيرفر (مش شغال / timeout / network) | Unable to connect to SQL Server LocalDB |
| 4060 | السيرفر شغال لكن القاعدة غير موجودة أو مفيش صلاحية | Unable to connect to SQL Server LocalDB |

الترجمة كلها في `DatabaseHelper.TranslateSqlException()` (`Database/DatabaseHelper.cs:184-201`)، وكل فورم فيه `HandleSqlException` بنفس الأرقام.
