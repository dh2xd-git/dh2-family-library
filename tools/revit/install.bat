@echo off
chcp 65001 >nul
REM ============================================================
REM  dh2 Git - cai tay tu goi zip (khong can build). Nen dung dh2-Git-Setup.exe.
REM  Giai nen dh2-Git-addin-files.zip, dong Revit, double-click file nay.
REM ============================================================
setlocal enabledelayedexpansion
set N=0
for /d %%D in ("%~dp020*") do (
  set V=%%~nxD
  if exist "%ProgramW6432%\Autodesk\Revit !V!\Revit.exe" (
    set ADDINS=%APPDATA%\Autodesk\Revit\Addins\!V!
    if not exist "!ADDINS!" mkdir "!ADDINS!"
    xcopy /E /Y /I /Q "%%D" "!ADDINS!" >nul && set /a N+=1 && echo Da cai cho Revit !V!
  )
)
powershell -NoProfile -Command "Get-ChildItem -Recurse \"$env:APPDATA\Autodesk\Revit\Addins\*\dh2Git\*.dll\" | Unblock-File" >nul 2>nul
if %N%==0 echo [CHU Y] Khong tim thay Revit 2020-2027 tren may.
pause
