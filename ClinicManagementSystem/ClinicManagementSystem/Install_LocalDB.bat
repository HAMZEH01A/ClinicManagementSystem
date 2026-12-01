@echo off
setlocal
echo =====================================================================
echo  Installing Microsoft SQL Server Express LocalDB 2019
echo =====================================================================
echo.

:: 0. Already installed? Then just make sure the instance is running.
where sqllocaldb >nul 2>&1
if %ERRORLEVEL% EQU 0 (
    echo LocalDB is already installed. Starting MSSQLLocalDB...
    sqllocaldb create MSSQLLocalDB >nul 2>&1
    sqllocaldb start MSSQLLocalDB
    sqllocaldb info MSSQLLocalDB
    echo.
    echo You can now launch ClinicManagementSystem.
    pause
    exit /b 0
)

:: 1. Check if running with Administrator privileges
net session >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] This installer requires Administrator privileges.
    echo Please right-click this script and select "Run as administrator".
    echo.
    pause
    exit /b 1
)

:: 2. Locate the installer: next to this script, in %%TEMP%%, or download it from Microsoft
set "MSI=%~dp0SqlLocalDB.msi"
if not exist "%MSI%" set "MSI=%TEMP%\SqlLocalDB.msi"
if not exist "%MSI%" (
    echo [1/4] Downloading SqlLocalDB.msi from Microsoft ^(about 55 MB^)...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol='Tls12'; Invoke-WebRequest -UseBasicParsing -Uri 'https://download.microsoft.com/download/7/c/1/7c14e92e-bdcb-4f89-b7cf-93543e7112d1/SqlLocalDB.msi' -OutFile '%MSI%'"
)
if not exist "%MSI%" (
    echo [ERROR] Could not download SqlLocalDB.msi.
    echo Install "SQL Server Express LocalDB" from the Visual Studio Installer
    echo ^(Individual components^), then run this script again.
    pause
    exit /b 1
)

:: 3. Install SqlLocalDB.msi
echo [2/4] Installing LocalDB runtime from "%MSI%" ...
msiexec.exe /i "%MSI%" /qn /norestart IACCEPTSQLLOCALDBLICENSETERMS=YES
if errorlevel 1 (
    echo [ERROR] Installation failed. Run the script again or install LocalDB from the Visual Studio Installer.
    pause
    exit /b 1
)
echo       LocalDB installed successfully!
echo.

:: 4. Update PATH in current session
set "PATH=%ProgramFiles%\Microsoft SQL Server\150\Tools\Binn;%ProgramFiles%\Microsoft SQL Server\160\Tools\Binn;%PATH%"

:: 5. Create and start MSSQLLocalDB instance
echo [3/4] Creating and starting MSSQLLocalDB instance...
sqllocaldb create MSSQLLocalDB >nul 2>&1
sqllocaldb start MSSQLLocalDB
echo.

:: 6. Verify status
echo [4/4] Checking MSSQLLocalDB status:
sqllocaldb info MSSQLLocalDB
echo.
echo =====================================================================
echo  LocalDB is running and ready! You can now launch ClinicManagementSystem.
echo =====================================================================
pause
