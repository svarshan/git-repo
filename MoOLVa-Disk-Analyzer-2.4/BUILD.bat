@echo off
setlocal
cd /d "%~dp0"
set "EXE=%~dp0MoOLVa_Disk_Analyzer_2.4.exe"
if exist "%EXE%" exit /b 0
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo .NET Framework compiler not found. Enable .NET Framework 4.8.
 exit /b 1
)
for %%D in ("%CSC%") do set "FRAMEWORK=%%~dpD"
echo Building MoOLVa Disk Analyzer 2.4 locally...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /langversion:5 /codepage:65001 /win32manifest:"%~dp0MoOLVa.manifest" /win32icon:"%~dp0MoOLVa.ico" /out:"%EXE%" /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:"%FRAMEWORK%Microsoft.VisualBasic.dll" "%~dp0MoOLVa_Disk_Analyzer.cs" "%~dp0ProModules.cs" "%~dp0Selection.cs" "%~dp0SelfTest.cs" "%~dp0Winter.cs" "%~dp0SoftControls.cs" "%~dp0SnowLayer.cs"
if errorlevel 1 exit /b 1
exit /b 0
