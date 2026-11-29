@echo off
setlocal
echo =====================================================================
echo  Installing Microsoft SQL Server Express LocalDB 2019
echo =====================================================================
echo.

:: 1. Check if running with Administrator privileges
net session >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] This installer requires Administrator privileges.
    echo Please right-click this script and select "Run as administrator".
    echo.
    pause
    exit /b 1
)

:: 2. Install SqlLocalDB.msi
echo [1/3] Installing LocalDB runtime from %TEMP%\SqlLocalDB.msi ...
msiexec.exe /i "%TEMP%\SqlLocalDB.msi" /qn /norestart IACCEPTSQLLOCALDBLICENSETERMS=YES
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Installation failed with error code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
echo       LocalDB installed successfully!
echo.

:: 3. Update PATH in current session
set "PATH=%ProgramFiles%\Microsoft SQL Server\150\Tools\Binn;%ProgramFiles%\Microsoft SQL Server\160\Tools\Binn;%PATH%"

:: 4. Create and start MSSQLLocalDB instance
echo [2/3] Creating and starting MSSQLLocalDB instance...
sqllocaldb create MSSQLLocalDB
sqllocaldb start MSSQLLocalDB
echo.

:: 5. Verify status
echo [3/3] Checking MSSQLLocalDB status:
sqllocaldb info MSSQLLocalDB
echo.
echo =====================================================================
echo  LocalDB is running and ready! You can now launch ClinicManagementSystem.
echo =====================================================================
pause
