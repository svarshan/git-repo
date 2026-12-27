[Setup]
AppId=MoOLVa.PCCleaner5
AppName=MoOLVa PC Cleaner
AppVersion=5.0
DefaultDirName={localappdata}\Programs\MoOLVa PC Cleaner 5
DefaultGroupName=MoOLVa PC Cleaner
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
OutputDir=out
OutputBaseFilename=MoOLVa_PC_Cleaner_5.0_Setup_x64
SetupIconFile=MoOLVa.ico
UninstallDisplayIcon={app}\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe
Compression=lzma2
WizardStyle=modern
[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Tasks]
Name: desktopicon; Description: "Создать ярлык на рабочем столе"
[Files]
Source: "out\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\MoOLVa PC Cleaner"; Filename: "{app}\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe"
Name: "{autodesktop}\MoOLVa PC Cleaner"; Filename: "{app}\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe"; Description: "Открыть MoOLVa PC Cleaner"; Flags: postinstall nowait skipifsilent

