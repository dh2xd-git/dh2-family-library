@echo off
REM ============================================================
REM  dh2 Family Library - CAI ADD-IN (cho dong nghiep, khong can build)
REM  Giai nen goi dh2-addin-RevitXXXX.zip, dong Revit, double-click file nay.
REM ============================================================
setlocal
set REVIT=%1
if "%REVIT%"=="" if exist "%~dp0revit-version.txt" set /p REVIT=<"%~dp0revit-version.txt"
if "%REVIT%"=="" set REVIT=2020

if not exist "C:\dh2" mkdir "C:\dh2"
copy /Y "%~dp0Dh2.FamilyLibrary.dll" "C:\dh2\" >nul || goto :err
copy /Y "%~dp0Newtonsoft.Json.dll" "C:\dh2\" >nul || goto :err
set ADDINS=%APPDATA%\Autodesk\Revit\Addins\%REVIT%
if not exist "%ADDINS%" mkdir "%ADDINS%"
copy /Y "%~dp0Dh2FamilyLibrary.addin" "%ADDINS%\" >nul || goto :err
REM Go danh dau "tai tu Internet" de Revit cho phep nap DLL
powershell -NoProfile -Command "Get-ChildItem 'C:\dh2\*.dll' | Unblock-File" >nul 2>nul

echo.
echo === Da cai dh2 Family Library cho Revit %REVIT% ===
echo Mo Revit ^> tab Add-Ins ^> External Tools.
pause
exit /b 0
:err
echo [LOI] Khong copy duoc file. Hay giai nen zip truoc, dong Revit roi chay lai.
pause
exit /b 1
