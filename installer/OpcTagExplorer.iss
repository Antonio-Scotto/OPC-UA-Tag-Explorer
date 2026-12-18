#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif
#ifndef InstallerOutput
  #define InstallerOutput "."
#endif

[Setup]
AppId={{DE7CA45E-D5CC-4BC7-9A11-AAB1D7029E56}
AppName=OPC UA Tag Explorer
AppVersion={#AppVersion}
AppVerName=OPC UA Tag Explorer {#AppVersion}
DefaultDirName={localappdata}\Programs\OpcTagExplorer
DefaultGroupName=OPC UA Tag Explorer
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#InstallerOutput}
OutputBaseFilename=OPC-UA-Tag-Explorer-{#AppVersion}-win-x64-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\OPC.ico
UninstallDisplayIcon={app}\OpcTagExplorer.exe
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
LicenseFile=..\LICENSE

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Crea un collegamento sul desktop"; Flags: unchecked

[Files]
Source: "{#PublishDir}\OpcTagExplorer.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\docs\licenses\*"; DestDir: "{app}\docs\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublishDir}\docs\screenshots\*"; DestDir: "{app}\docs\screenshots"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\OPC UA Tag Explorer"; Filename: "{app}\OpcTagExplorer.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\OPC UA Tag Explorer"; Filename: "{app}\OpcTagExplorer.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\OpcTagExplorer.exe"; Description: "Avvia OPC UA Tag Explorer"; Flags: nowait postinstall skipifsilent
