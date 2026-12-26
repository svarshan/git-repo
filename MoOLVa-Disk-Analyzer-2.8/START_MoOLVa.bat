@echo off
call "%~dp0BUILD.bat"
if errorlevel 1 (
 echo Build failed. Send a screenshot.
 pause
 exit /b 1
)
start "" "%~dp0MoOLVa_Disk_Analyzer_2.8.exe" %*
