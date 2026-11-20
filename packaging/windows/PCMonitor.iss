; Inno Setup 6 script for PC Monitor (Windows 10/11 x64)
; Builds PCMonitor-Setup-<Version>.exe with optional autonomous tray-only Windows startup.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\..\publish-win"
#endif

#ifndef OutputDirPath
  #define OutputDirPath "..\.."
#endif

[Setup]
AppId={{8D6B4F9A-7C2E-4E21-9A3F-5F1A4B7E9C12}
AppName=PC Monitor
AppVersion={#AppVersion}
AppPublisher=Wic907
AppPublisherURL=https://github.com/Wic907/PCMonitor
AppSupportURL=https://github.com/Wic907/PCMonitor
DefaultDirName={autopf}\PCMonitor
DefaultGroupName=PC Monitor
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir={#OutputDirPath}
OutputBaseFilename=PCMonitor-Setup-{#AppVersion}
SetupIconFile=..\..\src\PCMonitor\Assets\pc-monitor.ico
UninstallDisplayIcon={app}\PCMonitor.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=force

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.AutostartTask=Iniciar PC Monitor automáticamente al arrancar Windows (solo iconos en la barra)
english.AutostartTask=Start PC Monitor automatically on Windows logon (tray icons only)
spanish.DesktopIconTask=Crear un acceso directo en el Escritorio
english.DesktopIconTask=Create a Desktop shortcut
spanish.LaunchMinimized=Iniciar PC Monitor ahora (solo iconos en la barra)
english.LaunchMinimized=Launch PC Monitor now (tray icons only)
spanish.LaunchNormal=Abrir la ventana de PC Monitor ahora
english.LaunchNormal=Open PC Monitor window now

[Tasks]
Name: "autostart"; Description: "{cm:AutostartTask}"; GroupDescription: "Inicio automático:"; Flags: checkedonce
Name: "desktopicon"; Description: "{cm:DesktopIconTask}"; GroupDescription: "Accesos directos:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\PCMonitor.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PC Monitor"; Filename: "{app}\PCMonitor.exe"; WorkingDir: "{app}"; IconFilename: "{app}\PCMonitor.exe"
Name: "{autoprograms}\PC Monitor (Solo iconos en barra)"; Filename: "{app}\PCMonitor.exe"; Parameters: "--minimized"; WorkingDir: "{app}"; IconFilename: "{app}\PCMonitor.exe"
Name: "{autodesktop}\PC Monitor"; Filename: "{app}\PCMonitor.exe"; WorkingDir: "{app}"; IconFilename: "{app}\PCMonitor.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PCMonitor.exe"; Parameters: "--minimized"; WorkingDir: "{app}"; Description: "{cm:LaunchMinimized}"; Flags: nowait postinstall skipifsilent shellexec
Filename: "{app}\PCMonitor.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchNormal}"; Flags: nowait postinstall skipifsilent unchecked shellexec

[UninstallRun]
Filename: "{app}\PCMonitor.exe"; Parameters: "--unregister-autostart"; WorkingDir: "{app}"; Flags: runhidden; RunOnceId: "UnregisterPCMonitorAutostart"
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""PCMonitorAutostart"" /F"; Flags: runhidden; RunOnceId: "DeletePCMonitorAutostartTask"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ExePath: string;
  WorkDir: string;
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    ExePath := ExpandConstant('{app}\PCMonitor.exe');
    WorkDir := ExpandConstant('{app}');
    if WizardIsTaskSelected('autostart') then
      Exec(ExePath, '--register-autostart', WorkDir, SW_HIDE, ewWaitUntilTerminated, ResultCode)
    else
      Exec(ExePath, '--unregister-autostart', WorkDir, SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;
