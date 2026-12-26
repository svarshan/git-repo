# MoOLVa Disk Analyzer 2.1 PRO

Windows 10/11, portable Windows Forms, Russian interface. Source backup and reproducible GitHub Actions build. Version 2.1 adds background cancellable filtering, double-buffered file grid, persistent file-selection checkboxes, bulk recycling with explicit confirmation and protection against deleting every member of a verified duplicate group. Select files with checkboxes or Space, mark displayed files, clear selection, or recycle selected files. Marks persist across filters within one scan.

All deletion requests are validated against the original path, metadata, anti-reparse and system-folder safeguards. Nothing is deleted automatically. If Windows proposes permanent deletion, cancel. Logical size does not necessarily equal space recovered. Model detection is heuristic. No direct MFT, complete SMART, network access or telemetry. Scan limit 1.5 million objects, table 10,000 rows, direct file scan rather than NTFS MFT. 

## Build / recovery
GitHub Actions workflow builds the executable using the Windows .NET Framework C# compiler, runs a temporary-directory smoke test (scanner, category, snapshot comparison and form constructor), and uploads portable EXE, SHA-256, test result, and source archive. Download the artifact from the successful run. No installation needed; Windows .NET Framework 4.5+ required (normally 4.8 on Windows 10/11). The compiled EXE is unsigned. Local build: decode icon.base64 into MoOLVa.ico and run BUILD.bat, then run generated EXE. The backup branch holds source and build recipe; artifacts have limited retention.
