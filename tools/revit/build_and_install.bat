@echo off
chcp 65001 >nul
REM ============================================================
REM  dh2 Git (add-in quan tri) - build tu ma nguon + cai cho Revit
REM  Double-click: tu tim cac ban Revit co tren may va cai cho tat ca.
REM  Hoac chi dinh: build_and_install.bat 2024
REM  Can: .NET 8 SDK (https://dotnet.microsoft.com/download)
REM  KHONG muon build? Dung bo cai dh2-Git-Setup.exe (xem README).
REM ============================================================
setlocal enabledelayedexpansion
set YEARS=%*
if "%YEARS%"=="" (
  for %%V in (2020 2021 2022 2023 2024 2025 2026 2027) do (
    if exist "%ProgramW6432%\Autodesk\Revit %%V\Revit.exe" set YEARS=!YEARS! %%V
  )
)
if "%YEARS%"=="" (
  echo [LOI] Khong tim thay Revit tren may. Chi dinh nam, vd: build_and_install.bat 2024
  pause & exit /b 1
)
where dotnet >nul 2>nul || ( echo [LOI] Chua cai .NET 8 SDK: https://dotnet.microsoft.com/download & pause & exit /b 1 )
tasklist /FI "IMAGENAME eq Revit.exe" 2>nul | find /I "Revit.exe" >nul && (
  echo [CHU Y] Revit dang mo: dong Revit truoc de file DLL khong bi khoa.
  pause
)

for %%V in (%YEARS%) do (
  echo.
  echo === Revit %%V ===
  if exist "%~dp0obj" rmdir /s /q "%~dp0obj"
  dotnet build "%~dp0Dh2.FamilyLibrary.csproj" -c Release -p:RevitVersion=%%V -nologo -v:q
  if errorlevel 1 ( echo [LOI] Build cho Revit %%V that bai. & pause & exit /b 1 )
  set ADDINS=%APPDATA%\Autodesk\Revit\Addins\%%V
  if not exist "!ADDINS!\dh2Git" mkdir "!ADDINS!\dh2Git"
  copy /Y "%~dp0bin\Release\Revit%%V\Dh2.FamilyLibrary.dll" "!ADDINS!\dh2Git\" >nul || ( echo [LOI] Khong ghi duoc DLL - Revit %%V dang mo? & pause & exit /b 1 )
  copy /Y "%~dp0bin\Release\Revit%%V\Newtonsoft.Json.dll" "!ADDINS!\dh2Git\" >nul
  copy /Y "%~dp0Dh2FamilyLibrary.addin" "!ADDINS!\" >nul
  echo   Da cai vao !ADDINS!
)
echo.
echo === XONG: mo Revit ^> tab dh2 Git ===
pause
