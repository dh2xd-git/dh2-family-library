@echo off
REM ============================================================
REM  dh2 Family Library - build + cai add-in cho Revit
REM  Cach dung: double-click (mac dinh Revit 2020)
REM             hoac: build_and_install.bat 2024
REM  Can: .NET SDK 8 (https://dotnet.microsoft.com/download)
REM ============================================================
setlocal
set REVIT=%1
if "%REVIT%"=="" set REVIT=2020

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [LOI] Chua cai .NET SDK. Tai ".NET 8 SDK" tai https://dotnet.microsoft.com/download roi chay lai.
  pause & exit /b 1
)

echo === Build cho Revit %REVIT% ===
dotnet build "%~dp0Dh2.FamilyLibrary.csproj" -c Release -p:RevitVersion=%REVIT%
if errorlevel 1 ( echo [LOI] Build that bai - xem thong bao phia tren. & pause & exit /b 1 )

if not exist "C:\dh2" mkdir "C:\dh2"
copy /Y "%~dp0bin\Release\Revit%REVIT%\Dh2.FamilyLibrary.dll" "C:\dh2\" >nul
copy /Y "%~dp0bin\Release\Revit%REVIT%\Newtonsoft.Json.dll" "C:\dh2\" >nul

set ADDINS=%APPDATA%\Autodesk\Revit\Addins\%REVIT%
if not exist "%ADDINS%" mkdir "%ADDINS%"
copy /Y "%~dp0Dh2FamilyLibrary.addin" "%ADDINS%\" >nul

echo.
echo === XONG ===
echo   DLL   : C:\dh2\Dh2.FamilyLibrary.dll
echo   .addin: %ADDINS%\Dh2FamilyLibrary.addin
echo Dong Revit (neu dang mo) roi mo lai. Lenh nam o tab Add-Ins ^> External Tools.
pause
