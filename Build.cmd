@echo off
setlocal
cd /d "%~dp0"
call npm --prefix frontend ci --ignore-scripts || exit /b 1
call npm --prefix frontend run build || exit /b 1
dotnet publish backend\DuplicateFinder.Api -c Release -r win-x64 --self-contained true -o release || exit /b 1
xcopy /E /I /Y frontend\dist\finder\browser release\wwwroot >nul || exit /b 1
copy /Y frontend\dist\finder\3rdpartylicenses.txt release\ >nul || exit /b 1
copy /Y Start.cmd release\ >nul || exit /b 1
copy /Y README.md release\ >nul || exit /b 1
echo Ready. Run release\Start.cmd
