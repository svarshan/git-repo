@echo off
setlocal
cd /d "%~dp0"
set "EXE=%~dp0MoOLVa_PC_Cleaner_3.0_RC_Portable_x64.exe"
if exist "%EXE%" del /q "%EXE%"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo .NET Framework compiler not found. Enable .NET Framework 4.8.
 exit /b 1
)
for %%D in ("%CSC%") do set "FRAMEWORK=%%~dpD"
if not exist "%~dp0MoOLVa.ico" powershell -NoProfile -Command "[IO.File]::WriteAllBytes((Join-Path $PWD 'MoOLVa.ico'),[Convert]::FromBase64String((Get-Content icon.base64 -Raw).Trim()))"
if not exist "%~dp0NightDrive.jpg" powershell -NoProfile -Command "[IO.File]::WriteAllBytes((Join-Path $PWD 'NightDrive.jpg'),[Convert]::FromBase64String((Get-Content photo.base64 -Raw).Trim()))"
echo Building MoOLVa PC Cleaner 3.0 RC locally...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /langversion:5 /codepage:65001 /resource:"%~dp0NightDrive.jpg",NightDrivePhoto /win32manifest:"%~dp0MoOLVa.manifest" /win32icon:"%~dp0MoOLVa.ico" /out:"%EXE%" /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:"%FRAMEWORK%Microsoft.VisualBasic.dll" "%~dp0MoOLVa_Disk_Analyzer.cs" "%~dp0ProModules.cs" "%~dp0Selection.cs" "%~dp0SelfTest.cs" "%~dp0Winter.cs" "%~dp0SoftControls.cs" "%~dp0SnowLayer.cs" "%~dp0NightDesign.cs" "%~dp0Quarantine.cs"
if errorlevel 1 exit /b 1
exit /b 0
