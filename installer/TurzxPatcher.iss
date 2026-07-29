; ============================================================================
; TurzxPatcher + TurzxSensorBridge Installer
; ============================================================================
; Combines both projects into a single installer:
;   - TurzxPatcher.exe     -> next to TURZX.exe
;   - patches\PatchModule.dll + patches\SensorService\* -> TURZX directory
;   - SensorConfig.exe     -> Program Files\TurzxSensorBridge (Start Menu entry)
;
; Features:
;   - TURZX path auto-detection (registry + common paths + browse)
;   - Display type selection (Lian Li 8.8" A088 vs natively supported display)
;   - .NET Framework 4.8 check
;   - Admin privileges required
;   - Optional Start Menu shortcut for SensorConfig
;   - Optional Desktop shortcut for TurzxPatcher
;   - Optional Windows autostart (with correct flags based on display type)
;
; Build:  powershell -ExecutionPolicy Bypass -File installer\build.ps1
; Manual: ISCC.exe installer\TurzxPatcher.iss
; ============================================================================

[Setup]
AppName=TurzxPatcher + TurzxSensorBridge
AppVersion=2.4.0
AppPublisher=breacasu
AppPublisherURL=https://github.com/breacasu
AppSupportURL=https://github.com/breacasu/TurzxPatcher/issues
AppUpdatesURL=https://github.com/breacasu/TurzxPatcher/releases
LicenseFile=..\LICENSE
DefaultDirName={commonpf}\TurzxSensorBridge
DefaultGroupName=TurzxSensorBridge
OutputDir=output
OutputBaseFilename=TurzxPatcherSetup-{#SetupSetting("AppVersion")}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
DisableProgramGroupPage=no
UninstallDisplayIcon={app}\SensorConfig\SensorConfig.exe

; .NET 4.8 detection: Release >= 528040 means 4.8+ on Windows 10/11
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Types]
Name: "full";   Description: "Full installation (TurzxPatcher + TurzxSensorBridge)"
Name: "patcher"; Description: "TurzxPatcher only (no sensor support)"
Name: "custom";  Description: "Custom"; Flags: iscustom

[Components]
Name: "patcher";     Description: "TurzxPatcher (A088 display patch + plugin host)"; Types: full patcher custom; Flags: fixed
Name: "sensorbridge"; Description: "TurzxSensorBridge (custom hardware sensors for TURZX)"; Types: full custom

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut for TurzxPatcher"; GroupDescription: "Additional shortcuts:"
Name: "startmenu";   Description: "Create a &Start Menu shortcut for SensorConfig"; GroupDescription: "Additional shortcuts:"
Name: "autostart";   Description: "Start TurzxPatcher &automatically with Windows"; GroupDescription: "Additional shortcuts:"

[Files]
; --- TurzxPatcher (always installed, goes into TURZX dir) ---
Source: "build\TurzxPatcher.exe";        DestDir: "{code:GetTurzxDir}"; Components: patcher; Flags: ignoreversion
Source: "build\TurzxPatcher.exe.config"; DestDir: "{code:GetTurzxDir}"; Components: patcher; Flags: ignoreversion onlyifdoesntexist

; --- PatchModule (plugin DLL, goes into TURZX\patches\) ---
Source: "build\patches\PatchModule.dll"; DestDir: "{code:GetTurzxDir}\patches"; Components: sensorbridge; Flags: ignoreversion

; --- SensorService (goes into TURZX\patches\SensorService\) ---
Source: "build\patches\SensorService\*"; DestDir: "{code:GetTurzxDir}\patches\SensorService"; Components: sensorbridge; Flags: ignoreversion recursesubdirs

; --- SensorConfig (standalone WPF app, goes into Program Files) ---
Source: "build\SensorConfig\*"; DestDir: "{app}\SensorConfig"; Components: sensorbridge; Flags: ignoreversion recursesubdirs

[Icons]
; Start Menu: SensorConfig
Name: "{group}\SensorConfig"; Filename: "{app}\SensorConfig\SensorConfig.exe"; Components: sensorbridge; Tasks: startmenu
Name: "{group}\Uninstall TurzxSensorBridge"; Filename: "{uninstallexe}"
; Desktop: TurzxPatcher (in TURZX dir) — with --no-a088 if sensor-only mode
Name: "{commondesktop}\TurzxPatcher"; Filename: "{code:GetTurzxDir}\TurzxPatcher.exe"; Parameters: "{code:GetA088Flag}"; Components: patcher; Tasks: desktopicon

[Run]
; Launch TurzxPatcher after install (optional checkbox) — with --no-a088 if sensor-only mode
Filename: "{code:GetTurzxDir}\TurzxPatcher.exe"; Parameters: "{code:GetA088Flag}"; Description: "Launch TurzxPatcher now"; Flags: postinstall nowait skipifsilent runascurrentuser

[UninstallDelete]
Type: filesandordirs; Name: "{app}\SensorConfig"
Type: files; Name: "{code:GetTurzxDir}\patches\PatchModule.dll"
Type: filesandordirs; Name: "{code:GetTurzxDir}\patches\SensorService"
Type: files; Name: "{code:GetTurzxDir}\TurzxPatcher.exe"
Type: files; Name: "{code:GetTurzxDir}\TurzxPatcher.exe.config"

[Code]
// ---------------------------------------------------------------------------
// .NET Framework 4.8 detection
// ---------------------------------------------------------------------------
function IsDotNet48Installed: Boolean;
var
  releaseKey: Cardinal;
begin
  Result := False;
  // Release >= 528040 = .NET 4.8 on Windows 10 1809+ / Windows 11
  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', releaseKey) then
  begin
    if releaseKey >= 528040 then
      Result := True;
  end;
end;

// ---------------------------------------------------------------------------
// TURZX directory auto-detection
// ---------------------------------------------------------------------------
var
  TurzxDirPage: TInputDirWizardPage;
  DisplayTypePage: TInputOptionWizardPage;

function FindTurzxDir: String;
var
  regPath: String;
begin
  Result := '';

  // 1. Try registry (TURZX might register its install path)
  if RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\TURZX', 'InstallLocation', regPath) then
  begin
    if FileExists(AddBackslash(regPath) + 'TURZX.exe') then
    begin
      Result := regPath;
      Exit;
    end;
  end;
  if RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\TURZX', 'InstallLocation', regPath) then
  begin
    if FileExists(AddBackslash(regPath) + 'TURZX.exe') then
    begin
      Result := regPath;
      Exit;
    end;
  end;

  // 2. Try common installation paths
  if FileExists('C:\Program Files\TURZX\TURZX.exe') then
    Result := 'C:\Program Files\TURZX'
  else if FileExists('C:\Program Files (x86)\TURZX\TURZX.exe') then
    Result := 'C:\Program Files (x86)\TURZX'
  else if FileExists('C:\TURZX\TURZX.exe') then
    Result := 'C:\TURZX'
  else if FileExists(ExpandConstant('{userdocs}') + '\Universal-Screen-Themes\TURZX-V3.1.0-ENG\TURZX.exe') then
    Result := ExpandConstant('{userdocs}') + '\Universal-Screen-Themes\TURZX-V3.1.0-ENG';
end;

// ---------------------------------------------------------------------------
// Script entry points
// ---------------------------------------------------------------------------
function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;

  if not IsDotNet48Installed() then
  begin
    if MsgBox('.NET Framework 4.8 is not installed.' #13#10 #13#10
              'TURZX and all TurzxPatcher components require .NET Framework 4.8.' #13#10
              'Do you want to open the download page now?',
              mbConfirmation, MB_YESNO) = IDYES then
    begin
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework/net48', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
    end;
    Result := False;
    Exit;
  end;
end;

procedure InitializeWizard;
var
  detectedDir: String;
begin
  detectedDir := FindTurzxDir();
  if detectedDir = '' then
    detectedDir := 'C:\Program Files\TURZX';

  TurzxDirPage := CreateInputDirPage(wpSelectDir,
    'Select TURZX Installation Directory',
    'TurzxPatcher.exe and the patches\ folder must be placed inside your TURZX installation directory (where TURZX.exe is located).',
    'TURZX installation directory:',
    False,
    '');
  TurzxDirPage.Add('');
  TurzxDirPage.Values[0] := detectedDir;

  // Display type selection page (after TURZX dir, before components)
  DisplayTypePage := CreateInputOptionPage(TurzxDirPage.ID,
    'Select Display Type',
    'Choose your display type to configure TurzxPatcher correctly.',
    'Which display are you using?',
    True,
    False);
  DisplayTypePage.Add('Lian Li 8.8" Universal Screen (A088) — applies display patch + loads plugins');
  DisplayTypePage.Add('Natively supported TURZX display — skips display patch, loads plugins only (e.g. custom sensors)');
  DisplayTypePage.SelectedValueIndex := 0;  // Default: A088
end;

// Returns '--no-a088' if the user selected a natively supported display,
// empty string otherwise. Used in [Icons] Parameters and [Run] Parameters.
function GetA088Flag(Param: String): String;
begin
  if Assigned(DisplayTypePage) and (DisplayTypePage.SelectedValueIndex = 1) then
    Result := '--no-a088'
  else
    Result := '';
end;

function GetTurzxDir(Param: String): String;
begin
  if Assigned(TurzxDirPage) then
    Result := TurzxDirPage.Values[0]
  else
    Result := 'C:\Program Files\TURZX';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  // Skip the default Program Files directory page — we use our custom TURZX dir page
  if PageID = wpSelectDir then
    Result := True
  else
    Result := False;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  DisplayInfo: String;
begin
  if Assigned(DisplayTypePage) and (DisplayTypePage.SelectedValueIndex = 1) then
    DisplayInfo := 'Display type:' + Space + 'Natively supported (sensor-only mode)' + NewLine
  else
    DisplayInfo := 'Display type:' + Space + 'Lian Li 8.8" Universal Screen (A088)' + NewLine;

  Result := MemoTypeInfo + MemoComponentsInfo + NewLine +
            'TURZX directory:' + Space + GetTurzxDir('') + NewLine +
            DisplayInfo + NewLine +
            MemoGroupInfo + MemoTasksInfo;
end;

// ---------------------------------------------------------------------------
// Autostart (HKCU Run) management
// ---------------------------------------------------------------------------
procedure CurStepChanged(CurStep: TSetupStep);
var
  runValue: String;
  a088Flag: String;
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('autostart') then
    begin
      a088Flag := GetA088Flag('');
      if a088Flag <> '' then
        runValue := '"' + GetTurzxDir('') + '\TurzxPatcher.exe" --worker "' + GetTurzxDir('') + '" ' + a088Flag
      else
        runValue := '"' + GetTurzxDir('') + '\TurzxPatcher.exe" --worker "' + GetTurzxDir('') + '"';
      RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TurzxPatcher', runValue);
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'TurzxPatcher');
    RegDeleteKeyIfEmpty(HKCU, 'Software\TurzxPatcher');
  end;
end;
