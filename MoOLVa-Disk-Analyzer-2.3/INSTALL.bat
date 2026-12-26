@echo off
setlocal
call "%~dp0BUILD.bat"
if errorlevel 1 (
 echo Build failed.
 pause
 exit /b 1
)
set "TARGET=%LOCALAPPDATA%\MoOLVa\DiskAnalyzer\App"
if not exist "%TARGET%" mkdir "%TARGET%"
copy /y "%~dp0MoOLVa_Disk_Analyzer_2.3.exe" "%TARGET%\MoOLVa_Disk_Analyzer_2.3.exe" >nul
if errorlevel 1 (
 echo Close the running application and try again.
 pause
 exit /b 1
)
copy /y "%~dp0UNINSTALL.bat" "%TARGET%\UNINSTALL.bat" >nul
powershell.exe -NoProfile -Command "$w=New-Object -ComObject WScript.Shell; $p=Join-Path ([Environment]::GetFolderPath('Desktop')) 'MoOLVa Disk Analyzer.lnk'; $s=$w.CreateShortcut($p); $s.TargetPath=Join-Path $env:TARGET 'MoOLVa_Disk_Analyzer_2.3.exe'; $s.WorkingDirectory=$env:TARGET; $s.Save()"
if errorlevel 1 echo Shortcut could not be created.
start "" "%TARGET%\MoOLVa_Disk_Analyzer_2.3.exe"
