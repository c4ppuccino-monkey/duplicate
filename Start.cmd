@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0"
if not exist "DuplicateFinder.Api.exe" (
    echo Run Start.cmd from the extracted release folder. See README.md for build steps.
    pause
    exit /b 1
)
if not defined Scan__AllowedRoots__0 (
    echo Enter an existing local test folder without quotes, or leave blank for S3 or archive only.
    set /p "Scan__AllowedRoots__0=Folder: "
)
echo Once the server is listening, open http://127.0.0.1:5080/duplicates
echo Press Ctrl+C here to stop.
DuplicateFinder.Api.exe
if errorlevel 1 (
    echo Startup failed. Check the folder and whether port 5080 is free.
    pause
    exit /b 1
)
