[Setup]
AppName=KUBECZKI
AppVersion=4.0.0
AppPublisher=OGŚ
DefaultDirName={autopf}\KUBECZKI
DefaultGroupName=KUBECZKI
OutputDir=Installer
OutputBaseFilename=Kubeczki-Setup-4.0.0-x64
SetupIconFile=app.ico
UninstallDisplayIcon={app}\Kubeczki.exe
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern

[Languages]
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "Utwórz ikonę na pulpicie"; GroupDescription: "Dodatkowe ikony:"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\KUBECZKI 4.0.0"; Filename: "{app}\Kubeczki.exe"
Name: "{autodesktop}\KUBECZKI 4.0.0"; Filename: "{app}\Kubeczki.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Kubeczki.exe"; Description: "Uruchom KUBECZKI 4.0.0"; Flags: nowait postinstall skipifsilent
