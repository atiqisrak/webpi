; Inno Setup script for Contwist. Built by build.ps1 — or by hand:
;   ISCC.exe /DAppVersion=0.1.0 installer\WebPi.iss
; Expects the single-file release at dist\Contwist.exe.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{6F3C2A7E-5B1D-4E8A-9C4F-1D2B3A4C5E6F}
AppName=Contwist Image Converter
AppVersion={#AppVersion}
AppPublisher=Contwist
DefaultDirName={autopf}\Contwist
DefaultGroupName=Contwist
UninstallDisplayIcon={app}\Contwist.exe
OutputDir=..\dist
OutputBaseFilename=Contwist-Setup-{#AppVersion}
SetupIconFile=..\src\WebPi.App\Assets\Contwist.ico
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
Source: "..\dist\Contwist.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Contwist Image Converter"; Filename: "{app}\Contwist.exe"
Name: "{group}\Uninstall Contwist"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Contwist Image Converter"; Filename: "{app}\Contwist.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Contwist.exe"; Description: "{cm:LaunchProgram,Contwist Image Converter}"; Flags: nowait postinstall skipifsilent
