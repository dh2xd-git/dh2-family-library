@echo off
chcp 65001 >nul
REM ============================================================
REM  dh2 Library (add-in nguoi dung) - build tat ca phien ban Revit + dong goi bo cai
REM  Can: .NET 8 SDK (va .NET 10 SDK cho Revit 2027)  (https://dotnet.microsoft.com/download)
REM       Inno Setup 6 (https://jrsoftware.org/isdl.php)  - de tao file Setup.exe
REM  Ket qua: installer\output\dh2-Library-Setup.exe
REM  (GitHub Actions cung tu chay cac buoc nay moi khi tools\client thay doi.)
REM ============================================================
setlocal enabledelayedexpansion
cd /d "%~dp0"
where dotnet >nul 2>nul || ( echo [LOI] Chua cai .NET 8 SDK. & pause & exit /b 1 )

if exist installer\stage rmdir /s /q installer\stage
set BUILT=
for %%V in (2020 2021 2022 2023 2024 2025 2026 2027) do (
  echo.
  echo === Revit %%V ===
  if exist obj rmdir /s /q obj
  if exist loader\obj rmdir /s /q loader\obj
  dotnet build Dh2.LibraryClient.csproj -c Release -p:RevitVersion=%%V -p:UseNuGetRevit=true -nologo -v:q && dotnet build loader\Dh2.LibraryLoader.csproj -c Release -p:RevitVersion=%%V -p:UseNuGetRevit=true -nologo -v:q
  if errorlevel 1 (
    echo [bo qua] Khong build duoc cho Revit %%V
  ) else (
    mkdir installer\stage\%%V >nul 2>nul
    copy /Y bin\Release\Revit%%V\Dh2.LibraryClient.dll installer\stage\%%V\ >nul
    copy /Y loader\bin\Release\Revit%%V\Dh2.LibraryLoader.dll installer\stage\%%V\ >nul
    set BUILT=!BUILT! %%V
  )
)
echo.
echo Da build:%BUILT%

set ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" set ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" (
  echo [chu y] Chua cai Inno Setup 6 nen chua tao duoc file Setup.exe.
  echo         Cai tai https://jrsoftware.org/isdl.php roi chay lai file nay.
  pause & exit /b 0
)
for /f "tokens=3 delims=<>" %%A in ('findstr /c:"<Version>" Dh2.LibraryClient.csproj') do set VER=%%A
"%ISCC%" /Qp /DAppVer=%VER% installer\dh2-library.iss
if errorlevel 1 ( echo [LOI] Inno Setup bao loi. & pause & exit /b 1 )
echo.
echo === XONG: installer\output\dh2-Library-Setup.exe ===
pause
