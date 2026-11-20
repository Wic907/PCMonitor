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
Name: "{autoprograms}\PC Monitor"; Filename: "{app}\PCMonitor.exe"; IconFilename: "{app}\PCMonitor.exe"
Name: "{autoprograms}\PC Monitor (Solo iconos en barra)"; Filename: "{app}\PCMonitor.exe"; Parameters: "--minimized"; IconFilename: "{app}\PCMonitor.exe"
Name: "{autodesktop}\PC Monitor"; Filename: "{app}\PCMonitor.exe"; IconFilename: "{app}\PCMonitor.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PCMonitor.exe"; Parameters: "--minimized"; Description: "{cm:LaunchMinimized}"; Flags: nowait postinstall skipifsilent shellexec
Filename: "{app}\PCMonitor.exe"; Description: "{cm:LaunchNormal}"; Flags: nowait postinstall skipifsilent unchecked shellexec

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /TN ""PCMonitorAutostart"" /F"; Flags: runhidden; RunOnceId: "DeletePCMonitorAutostartTask"

[Code]
function XmlEscape(const Value: string): string;
begin
  Result := Value;
  StringChangeEx(Result, '&', '&amp;', True);
  StringChangeEx(Result, '<', '&lt;', True);
  StringChangeEx(Result, '>', '&gt;', True);
  StringChangeEx(Result, '"', '&quot;', True);
  StringChangeEx(Result, '''', '&apos;', True);
end;

procedure RegisterAutostartTask();
var
  ExePath: string;
  XmlPath: string;
  XmlContent: string;
  ResultCode: Integer;
begin
  ExePath := ExpandConstant('{app}\PCMonitor.exe');
  XmlPath := ExpandConstant('{tmp}\pcmonitor-autostart-task.xml');

  XmlContent :=
    '<?xml version="1.0" encoding="UTF-8"?>' + #13#10 +
    '<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">' + #13#10 +
    '  <RegistrationInfo>' + #13#10 +
    '    <Description>Inicia PC Monitor automaticamente al arrancar Windows.</Description>' + #13#10 +
    '  </RegistrationInfo>' + #13#10 +
    '  <Triggers>' + #13#10 +
    '    <LogonTrigger>' + #13#10 +
    '      <Enabled>true</Enabled>' + #13#10 +
    '    </LogonTrigger>' + #13#10 +
    '  </Triggers>' + #13#10 +
    '  <Principals>' + #13#10 +
    '    <Principal id="Author">' + #13#10 +
    '      <GroupId>S-1-5-32-545</GroupId>' + #13#10 +
    '      <RunLevel>HighestAvailable</RunLevel>' + #13#10 +
    '    </Principal>' + #13#10 +
    '  </Principals>' + #13#10 +
    '  <Settings>' + #13#10 +
    '    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>' + #13#10 +
    '    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>' + #13#10 +
    '    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>' + #13#10 +
    '    <AllowHardTerminate>true</AllowHardTerminate>' + #13#10 +
    '    <StartWhenAvailable>false</StartWhenAvailable>' + #13#10 +
    '    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>' + #13#10 +
    '    <IdleSettings>' + #13#10 +
    '      <StopOnIdleEnd>false</StopOnIdleEnd>' + #13#10 +
    '      <RestartOnIdle>false</RestartOnIdle>' + #13#10 +
    '    </IdleSettings>' + #13#10 +
    '    <AllowStartOnDemand>true</AllowStartOnDemand>' + #13#10 +
    '    <Enabled>true</Enabled>' + #13#10 +
    '    <Hidden>false</Hidden>' + #13#10 +
    '    <RunOnlyIfIdle>false</RunOnlyIfIdle>' + #13#10 +
    '    <WakeToRun>false</WakeToRun>' + #13#10 +
    '    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>' + #13#10 +
    '    <Priority>7</Priority>' + #13#10 +
    '  </Settings>' + #13#10 +
    '  <Actions Context="Author">' + #13#10 +
    '    <Exec>' + #13#10 +
    '      <Command>' + XmlEscape(ExePath) + '</Command>' + #13#10 +
    '      <Arguments>--minimized</Arguments>' + #13#10 +
    '    </Exec>' + #13#10 +
    '  </Actions>' + #13#10 +
    '</Task>' + #13#10;

  if SaveStringToFile(XmlPath, XmlContent, False) then
  begin
    Exec('schtasks.exe', '/Create /TN "PCMonitorAutostart" /XML "' + XmlPath + '" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    DeleteFile(XmlPath);
  end;
end;

procedure RemoveAutostartTask();
var
  ResultCode: Integer;
begin
  Exec('schtasks.exe', '/Delete /TN "PCMonitorAutostart" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('autostart') then
      RegisterAutostartTask()
    else
      RemoveAutostartTask();
  end;
end;
