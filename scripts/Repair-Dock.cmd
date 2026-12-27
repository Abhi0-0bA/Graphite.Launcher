@echo off
rem Publisher: Abhiraj Singh
rem Run the built-in repair on demand. The editor handles consent, backup and validation.
setlocal
set "CPU=x64"
if /I "%PROCESSOR_ARCHITECTURE%"=="ARM64" set "CPU=arm64"
if /I "%PROCESSOR_ARCHITEW6432%"=="ARM64" set "CPU=arm64"
set "EXE=%~dp0..\GraphiteLauncher\bin\%CPU%\Release\net10.0-windows10.0.26100.0\win-%CPU%\GraphiteLauncher.exe"
if not exist "%EXE%" (
    echo Build the %CPU% Release project first. See Development in README.md.
    if /I not "%~1"=="--check" pause
    exit /b 1
)
if /I "%~1"=="--check" (
    echo Found %CPU% repair tool.
    exit /b 0
)
"%EXE%" --repair-dock
