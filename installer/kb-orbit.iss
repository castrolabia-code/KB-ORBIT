; KB - ORBIT installer (Inno Setup 6). Built by scripts/ci/build-installer.ps1.
; Per-user install: no administrator rights, no services, no drivers, no shell extensions.
; The installer is NOT code-signed (no certificate is available); see docs/security/smartscreen.md.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef AppInfoVersion
  #define AppInfoVersion AppVersion
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

[Setup]
AppId={{6A1B3C2E-0B7F-4E4A-9A0E-4B42C0B17ABE}
AppName=KB - ORBIT
AppVersion={#AppInfoVersion}
AppVerName=KB - ORBIT {#AppInfoVersion}
AppPublisher=Castro Labs
AppCopyright=© Castro Labs
VersionInfoVersion={#AppVersion}
VersionInfoProductName=KB - ORBIT
VersionInfoCompany=Castro Labs
VersionInfoDescription=KB - ORBIT Setup
DefaultDirName={localappdata}\Programs\KB-ORBIT
DefaultGroupName=KB - ORBIT
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=KB-ORBIT-{#AppInfoVersion}-win-x64-setup
SetupIconFile=..\assets\icons\orbit.ico
UninstallDisplayIcon={app}\KB-ORBIT.exe
UninstallDisplayName=KB - ORBIT
WizardStyle=modern
WizardImageFile=wizard-large.bmp,wizard-large@2x.bmp
WizardSmallImageFile=wizard-small.bmp,wizard-small@2x.bmp
Compression=lzma2/max
SolidCompression=yes
LicenseFile=..\LICENSE
; Closes a running instance before upgrading (same mutex the app uses for single-instance).
AppMutex=Local\KB-ORBIT-CastroLabs
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
es.Autostart=Iniciar KB - ORBIT con Windows
en.Autostart=Start KB - ORBIT with Windows
es.RemoveData=¿Eliminar también tus datos de KB - ORBIT (espacios, paneles, cápsulas del tiempo y ajustes)?%n%nTus archivos personales no se ven afectados en ningún caso.
en.RemoveData=Also remove your KB - ORBIT data (spaces, panels, Time Capsules and settings)?%n%nYour personal files are not affected in any case.
es.LaunchNow=Iniciar KB - ORBIT
en.LaunchNow=Launch KB - ORBIT
es.SafeMode=KB - ORBIT (modo seguro)
en.SafeMode=KB - ORBIT (safe mode)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:Autostart}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\KB - ORBIT"; Filename: "{app}\KB-ORBIT.exe"
Name: "{autoprograms}\{cm:SafeMode}"; Filename: "{app}\KB-ORBIT.exe"; Parameters: "--safe-mode"
Name: "{autodesktop}\KB - ORBIT"; Filename: "{app}\KB-ORBIT.exe"; Tasks: desktopicon

[Registry]
; Same value the app writes from Studio › General; removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "KB-ORBIT"; ValueData: """{app}\KB-ORBIT.exe"" --autostart"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\KB-ORBIT.exe"; Description: "{cm:LaunchNow}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\portable.flag"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    { The app may have registered autostart itself: always remove the value. }
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'KB-ORBIT');
    if not UninstallSilent then
      if MsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(ExpandConstant('{localappdata}\CastroLabs\KB-ORBIT'), True, True, True);
  end;
end;
