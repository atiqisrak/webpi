; Inno Setup script for WebPi. Built by build.ps1 — or by hand:
;   ISCC.exe /DAppVersion=0.1.0 installer\WebPi.iss
; Expects the single-file release at dist\WebPi.exe.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{6F3C2A7E-5B1D-4E8A-9C4F-1D2B3A4C5E6F}
AppName=WebPi Image Converter
AppVersion={#AppVersion}
AppPublisher=WebPi
DefaultDirName={autopf}\WebPi
DefaultGroupName=WebPi
UninstallDisplayIcon={app}\WebPi.exe
OutputDir=..\dist
OutputBaseFilename=WebPi-Setup-{#AppVersion}
SetupIconFile=..\src\WebPi.App\Assets\WebPi.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
; Per-user install by default (no admin prompt); user can choose all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\WebPi.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\WebPi Image Converter"; Filename: "{app}\WebPi.exe"
Name: "{group}\Uninstall WebPi"; Filename: "{uninstallexe}"
Name: "{autodesktop}\WebPi Image Converter"; Filename: "{app}\WebPi.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WebPi.exe"; Description: "{cm:LaunchProgram,WebPi Image Converter}"; Flags: nowait postinstall skipifsilent
