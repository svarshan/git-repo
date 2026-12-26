@echo off
setlocal
set "TARGET=%LOCALAPPDATA%\MoOLVa\DiskAnalyzer\App"
echo Close MoOLVa Disk Analyzer before removal.
choice /C YN /M "Remove installed EXE and shortcut (keep settings and history)"
if errorlevel 2 exit /b
if exist "%TARGET%\MoOLVa_Disk_Analyzer_2.6.exe" del "%TARGET%\MoOLVa_Disk_Analyzer_2.6.exe"
if exist "%TARGET%\MoOLVa_Disk_Analyzer_2.6.exe" (
 echo Application is still running or file could not be deleted.
 pause
 exit /b 1
)
powershell.exe -NoProfile -Command "$p=Join-Path ([Environment]::GetFolderPath('Desktop')) 'MoOLVa Disk Analyzer.lnk'; if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p -Force}"
echo Finished. Settings and history retained.
pause
