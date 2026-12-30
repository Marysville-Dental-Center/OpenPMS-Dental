; Open PMS - Dental: the workstation installer (Inno Setup 6).
; Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
;
; Compile it with tools\Build-Release.ps1. The script builds Release x64, checks the files, stages them in one folder and passes that
; folder as StagingDir, the information page text (installer\setup-info.txt with NOTICE) as InfoFile, the License Agreement page text
; (installer\setup-license.txt: how the program is licensed as installed, then LICENSE and LICENSE-GPL-3.0.txt) as LicenseTextFile, and the 64-bit
; TWAINDSM.dll it checked against the approved download as TwainDsmFile, and the 32-bit TWAINDSM.dll of the same download as
; TwainDsm32File. Everything in the staging folder is installed as it is, with Helper32\ (the 32-bit helper and its x86 runtime); this script
; adds only FreeDentalConfig.xml, the uninstaller and the two TWAINDSM.dll (into the 64-bit and the 32-bit system folder, never the program
; folder), and on an upgrade deletes the files of an earlier release that this one no longer ships ([InstallDelete]).
; The program is 64-bit and self-contained (decisions 19 and 20 of docs/specs/net10-plan.md, package S3b-7): it carries its own .NET runtime
; (x64 beside the programs, x86 in Helper32\ for the helper), so setup installs no .NET runtime and needs none, also in a silent install. It
; installs in 64-bit mode into Program Files.
;
; Command line (besides Inno Setup's own switches, such as /SILENT, /VERYSILENT, /SUPPRESSMSGBOXES, /DIR=, /NOICONS, /TASKS=, /LOG=):
;   /DBSERVER=name      database server for FreeDentalConfig.xml (host, or host:port for a port other than 3306). Default localhost.
;   /DBNAME=name        database. Default openpms_dental.
;   /DBUSER=name        database user. Default opmsd, the program's own account in the server guide (docs/admin/db-connection-security.md,
;                       section 5); the program no longer uses root. The connection settings tool warns about root for a server
;                       over the network.
;   /DBCA=file          the office CA certificate file, for a server over the network. Blank: the root certificates Group Policy put in
;                       the computer's trusted roots (docs/specs/office-ca-from-group-policy.md).
;   /DBPFX=file         the client certificate (.pfx) to import into the computer's store, or
;   /DBTHUMBPRINT=hex   a client certificate already in LocalMachine\My. Neither: the database password is used instead.
;   /DBSECRETSFILE=file lines PfxPassword=... and DbPassword=... for a silent install. Setup only passes the path on to the connection
;                       settings tool, which reads the file and never changes it: the caller deletes it. Secrets never go on a command line.
;   /APIADDRESS=host[:port]
;                       the OpenPMS API's address (docs/specs/openpms-api-mode.md, section 3.9), optional, also on the connection page. The
;                       connection settings tool saves it (/apiaddress=, the rules of DataConnectionBase's ApiConnectionConfig): its window
;                       shows it when setup opens the window, otherwise setup runs the tool's /silent /apiaddress= on its own after the
;                       connection step. None given: the computer's address, if any, is kept (an upgrade keeps it).
;   Setup writes FreeDentalConfig.xml without a password, then runs OpenPmsDentalDbSettings.exe (the connection
;   settings tool) for a server over the network or when any of the DB* security switches is given: its window, filled from these values,
;   in an interactive install, or /silent in a silent one. For a server on this computer an interactive install opens the window in
;   password mode (the program never asks for the database password; Cancel keeps it blank). On an upgrade (FreeDentalConfig.xml exists)
;   setup never passes the connection page's defaults: with any of /DBCA, /DBPFX, /DBTHUMBPRINT, /DBSECRETSFILE it runs the tool with only
;   the switches given (/DBSERVER, /DBNAME, /DBUSER too when given), /silent in a silent install; without them it runs the tool's /check
;   and, interactive, offers its window when the settings do not meet the connection rule.
;   /PREREQS=ask|download|skip
;                       a missing Visual C++ 2015-2022 x64 runtime, the only prerequisite (Direct2dWrapper.dll imports VCRUNTIME140.dll; the
;                       .NET runtime needs none): ask (the default; a silent install skips), download and install it from Microsoft, or skip
;                       it with a warning. The connection settings tool runs from the program folder in every case, also with skip.
; The Microsoft Edge WebView2 Runtime (part of Windows 11) is only checked: when it is missing, setup tells the administrator how to install
; it (and logs it). Setup never downloads it.
; Setup always runs as administrator and installs for all users (owner decision 7 of docs/specs/net10-plan.md): it has no per-user mode,
; so {autoprograms} and {autodesktop} are the common Start menu and desktop, and the connection settings tool can always run.
; Setup adds the Windows Defender Firewall rule "Open PMS - Dental softphone" (inbound, the program, private and domain networks) for the
; softphone's incoming calls; the uninstall deletes it (docs/specs/crm.md, section 4.1.4).
; Setup never starts the program, silent or not. Adopting an Open Dental database is not part of this setup.
; Windows 11 is the baseline (decision 8): below Windows 11 (build 22000) setup warns, with Microsoft's list of the Windows versions .NET 10
; supports, and goes on when the user agrees (a silent install goes on and logs it); MinVersion is the hard floor.
; Exit code: Inno Setup's own (0 done, 1 to 8 setup did not finish), and 10 for a silent install that finished but whose connection settings
; step did not: the connection settings tool failed or could not start, or, on an upgrade without security switches, the kept settings fail
; the connection rule (/check). The files are installed; setup's /LOG has the tool's result line and exit code. Run the tool as an
; administrator to finish (docs/admin/db-connection-security.md, section 6). Interactive installs show the failure and end with 0.

#define AppVersion "0.5.3"
#define AppName "Open PMS - Dental"
#define ExeName "OpenPmsDental.exe"
#define ConfigFileName "FreeDentalConfig.xml"
#define DbSettingsExeName "OpenPmsDentalDbSettings.exe"
; UPDATE-API (docs/specs/update-through-api.md, section 6): "1" from the release whose program needs the OpenPMS API. Setup then asks for the
; API's address on an upgrade too, where the computer's settings have none, and saves an address only after the server answered there.
#define AskApiAddress "0"
; The updater service (UPDATE-SVC, docs/specs/update-service.md section 6), installed and removed by its own install and uninstall verbs.
#define UpdaterExeName "OpenPmsDentalUpdater.exe"
#define EventLogSource "OpenPMS-Dental"
#define SourceUrl "https://github.com/Marysville-Dental-Center/OpenPMS-Dental"
#ifndef StagingDir
  #define StagingDir "bin\staging"
#endif
#ifndef InfoFile
  #define InfoFile "bin\setup-info.txt"
#endif
#ifndef LicenseTextFile
  #define LicenseTextFile "bin\setup-license.txt"
#endif
#ifndef TwainDsmFile
  #define TwainDsmFile "bin\setup-files\TWAINDSM.dll"
#endif
#ifndef TwainDsm32File
  #define TwainDsm32File "bin\setup-files\x86\TWAINDSM.dll"
#endif

[Setup]
; A new id of our own: this setup never upgrades or removes an Open Dental installation.
AppId={{D5640A25-F302-4CAD-96DC-84AAA8B22F98}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Open PMS - Dental contributors
AppPublisherURL={#SourceUrl}
AppSupportURL={#SourceUrl}/issues
AppUpdatesURL={#SourceUrl}/releases
AppCopyright=Copyright (C) 2026 and later years, Open PMS - Dental contributors. Portions copyright (C) 2003 and later years, Jordan Sparks, D.M.D., Open Dental Software, Inc. and contributors. GNU AGPL v3 or later; the portions: GNU GPL v2 or later, conveyed as GNU GPL v3.
VersionInfoVersion=0.5.3.0
VersionInfoTextVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion=0.5.3.0
VersionInfoProductTextVersion={#AppVersion}
VersionInfoCompany=Open PMS - Dental contributors
VersionInfoDescription={#AppName} Setup
VersionInfoCopyright=Open PMS - Dental contributors; a fork of Open Dental (c) Open Dental Software, Inc. and contributors. GNU AGPL v3 or later; the portions: GNU GPL v2 or later, conveyed as GNU GPL v3.
; A 64-bit install (decision 19, https://jrsoftware.org/ishelp/index.php?topic=64bitinstallation): only on 64-bit Windows that runs x64
; programs (x64 or Arm64 with x64 emulation), in 64-bit mode, so {commonpf64} is Program Files, {sys} the 64-bit system folder and HKLM the
; 64-bit registry view (the uninstall entry too).
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Never Open Dental's folder. The release channel and UpdateFileCopier work on this per-machine folder (docs/develop/release-process.md).
DefaultDirName={commonpf64}\Open PMS - Dental
UsePreviousAppDir=yes
DirExistsWarning=no
DisableProgramGroupPage=yes
AllowNoIcons=yes
PrivilegesRequired=admin
; A release publishes every top-level file of the program folder to every workstation, so the uninstaller lives in a sub folder.
UninstallFilesDir={app}\uninstall
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#ExeName}
; The Open PMS - Dental logo (branding/README.md): setup's own icon and the wizard images, at 100% and 200% (Setup picks the one for the
; screen's dpi). They are part of setup only, never installed files.
SetupIconFile=..\branding\app.ico
WizardImageFile=..\branding\installer-wizard.bmp,..\branding\installer-wizard-2x.bmp
WizardSmallImageFile=..\branding\installer-small.bmp,..\branding\installer-small-2x.bmp
; The License Agreement page: the program's GNU AGPL v3 or later (LICENSE), then the GNU GPL v3 under which Open Dental's code in it is
; conveyed (LICENSE-GPL-3.0.txt), after a header that says which part has which license.
LicenseFile={#LicenseTextFile}
InfoBeforeFile={#InfoFile}
OutputDir=bin
OutputBaseFilename=OpenPmsDental-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; The hard floor: Windows 10 version 1903. Windows 11 is the baseline; below it setup warns (InitializeSetup, decision 8).
MinVersion=10.0.18362
CloseApplications=yes
; Never start the program after setup, not even one that setup closed.
RestartApplications=no
SetupLogging=yes
ShowLanguageDialog=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Files of an earlier release that this one no longer ships (ForkReleases.ListRetiredFiles). An upgrade deletes them, so the program folder
; holds only this release's files: the release channel publishes every top-level file of it. Nothing loads them any more.
; The storage library of v0.0, renamed OpenPmsDentalStorage.dll on 2026-11-02 (docs\port-notes\RENAME.md).
Type: files; Name: "{app}\OpenPmsDentalCloud.dll"
; Libraries v0.0 installed that the program no longer uses (the tier 1 library updates). tests\LibraryBindingTests checks that the release
; ships none of them.
Type: files; Name: "{app}\Tamir.SharpSSH.dll"
Type: files; Name: "{app}\Org.Mentalis.Security.dll"
Type: files; Name: "{app}\DiffieHellman.dll"
Type: files; Name: "{app}\OpenPop.dll"
; fo-dicom 4 (MS-PL), replaced by the in-house DICOM reader (docs/specs/dicom-reader.md).
Type: files; Name: "{app}\Dicom.Core.dll"
Type: files; Name: "{app}\Dicom.Native.dll"
; NDde (its own shared source licence, which does not fit the GPL), removed on 2026-11-07 (REL-FILES 2). The DentX, Dexis Integrator and
; Vipersoft program links use the in-house DDE client instead (S0-R, 2026-11-08), so a copy an older installation left is not needed.
Type: files; Name: "{app}\NDde.dll"
; PDFsharp and MigraDoc 1.2 (0.0), which PDFsharp and MigraDoc 6.5 replace under other file names (THIRD-PARTY-NOTICES.txt).
Type: files; Name: "{app}\PdfSharp.dll"
Type: files; Name: "{app}\PdfSharp.Charting.dll"
Type: files; Name: "{app}\MigraDoc.Rendering.dll"
; The spell checker: NHunspell and its native Hunspell (v0.0 shipped the x86 one only), replaced by the managed WeCantSpell.Hunspell.dll.
Type: files; Name: "{app}\NHunspell.dll"
Type: files; Name: "{app}\Hunspellx86.dll"
; SharpDX and the Tao Framework, the libraries of the DirectX and OpenGL tooth charts (retired in TC-9a; the files leave in TC-9b). The 3D
; chart needs neither them nor the DirectX End-User Runtime, which this setup has never installed.
Type: files; Name: "{app}\SharpDX.dll"
Type: files; Name: "{app}\SharpDX.Direct3D9.dll"
Type: files; Name: "{app}\SharpDX.Mathematics.dll"
Type: files; Name: "{app}\Tao.OpenGl.dll"
Type: files; Name: "{app}\Tao.Platform.Windows.dll"
; The .NET Framework settings files of the programs: on .NET the SDK writes <name>.dll.config instead (S3b-7 of the .NET 10 move); the helper
; moved into Helper32\ without one.
Type: files; Name: "{app}\OpenPmsDental.exe.config"
Type: files; Name: "{app}\ServiceManager.exe.config"
Type: files; Name: "{app}\OpenPmsDentalDbSettings.exe.config"
Type: files; Name: "{app}\OpenPmsDentalHelper32.exe.config"
; Packages of the .NET Framework build whose types are part of .NET 10 (the restore prunes them).
Type: files; Name: "{app}\Microsoft.Bcl.AsyncInterfaces.dll"
Type: files; Name: "{app}\Microsoft.Bcl.Cryptography.dll"
; The speech layer of SCRIBE-0 (v0.2 to v0.5.3), which no screen used: Whisper.net and its dependency (docs/port-notes/SCRIBE-0.md).
Type: files; Name: "{app}\Whisper.net.dll"
Type: files; Name: "{app}\Microsoft.Extensions.AI.Abstractions.dll"
; What the last update on this computer installed (written by UpdateFileCopier or the updater service). Over this setup's files it would be wrong, and the updater's install step, which compares its files with it,
; would refuse and leave the updater of the release before.
Type: files; Name: "{app}\ForkRelease.manifest"

[Files]
Source: "{#StagingDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; The 64-bit TWAIN data source manager (decision 19): the x64 program loads TWAINDSM.dll only from the 64-bit system folder
; (ImagingDeviceManager's NativeTwainDsm), never from the program folder. Installed when it is missing or older (Inno Setup compares the file
; versions; no ignoreversion), as a shared file that other TWAIN programs use too, so the uninstall leaves it in place. Build-Release takes it
; from the TWAIN Working Group's release and checks its SHA-256 and signature.
Source: "{#TwainDsmFile}"; DestDir: "{sys}"; Flags: sharedfile uninsneveruninstall restartreplace
; The 32-bit TWAIN data source manager (decision 23, package S3b-8; the owner's "32-bit TWAIN manager: yes"): a TWAIN source with only a
; 32-bit driver runs its whole session in the 32-bit helper (Helper32\), which loads TWAINDSM.dll from the 32-bit system folder (SysWOW64).
; The same TWAIN Working Group release, checked by Build-Release the same way; installed when it is missing or older, as a shared file the
; uninstall leaves in place. {sys} with the 32bit flag is the 32-bit system folder (SysWOW64) in 64-bit install mode, and counts the file in
; the 32-bit view of SharedDLLs under the path the 32-bit setups of TWAIN drivers count it under (Inno Setup's sharedfile documentation:
; never the SysWOW64 constant with sharedfile, which would make a second count for the same file).
Source: "{#TwainDsm32File}"; DestDir: "{sys}"; Flags: sharedfile uninsneveruninstall restartreplace 32bit
; Written by the [Code] below into {tmp} only when the program folder has no FreeDentalConfig.xml. It keeps the folder's rights: only an
; administrator changes the connection settings, with the connection settings tool (owner decision Q7, docs/specs/db-connection-security.md).
Source: "{tmp}\{#ConfigFileName}"; DestDir: "{app}"; Flags: external onlyifdoesntexist; Check: ShouldInstallConfig

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Check: not WizardNoIcons
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; The program's Event Log source (ProgramNames.EventLogSource). Registering a source needs administrator rights, which setup always has;
; the program's writes then need none. The uninstall deletes the key (tools\Test-Installer.ps1 checks both).
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\{#EventLogSource}"; ValueType: expandsz; ValueName: "EventMessageFile"; ValueData: "%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\EventLogMessages.dll"; Flags: uninsdeletekey

[Code]
const
  VcRedistUrl = 'https://aka.ms/vs/17/release/vc_redist.x64.exe';
  VcRedistFile = 'vc_redist.x64.exe';
  VcRedistKey = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  { Windows 11 is the baseline (decision 8): its first build. Below it setup warns. }
  Windows11Build = 22000;
  DotNetWindowsUrl = 'https://learn.microsoft.com/en-us/dotnet/core/install/windows';
  { Microsoft's Evergreen bootstrapper, for the administrator. Setup only names it and never downloads it. }
  WebView2Url = 'https://go.microsoft.com/fwlink/p/?LinkId=2124703';
  WebView2Key = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  VcRedistName = 'Microsoft Visual C++ 2015-2022 Redistributable (x64)';
  WebView2Name = 'Microsoft Edge WebView2 Runtime';
  { Setup's exit code when a silent install finished but its connection settings step did not: the tool failed or could not start, or the
    kept settings fail the connection rule (GetCustomSetupExitCode). Inno Setup's own codes are 0 to 8. }
  DbSettingsFailedExitCode = 10;
  { The local group whose members are the people who use Open PMS - Dental on this computer (ImagingFolderAcl.GroupName). Optional: an
    administrator makes it; setup never does. }
  ImagingAccessGroup = 'OpenPMS-Dental Users';
  { The softphone's Windows Defender Firewall rule (AddSoftphoneFirewallRule). }
  SoftphoneFirewallRule = 'Open PMS - Dental softphone';
  { File attributes (FindFirst): a reparse point is a junction or symbolic link. }
  AttrDirectory = $10;
  AttrReparsePoint = $400;

var
  ConfigPage: TInputQueryWizardPage;
  SecurityPage: TInputFileWizardPage;
  PrereqPage: TInputOptionWizardPage;
  WebView2Page: TOutputMsgWizardPage;
  DownloadPage: TDownloadWizardPage;
  ProgressPage: TOutputProgressWizardPage;
  ApiPage: TInputQueryWizardPage;
  NeedVcRedist: Boolean;
  NeedWebView2: Boolean;
  DownloadPrereqs: Boolean;
  ConfigWanted: Boolean;
  PrereqWarnings: String;
  DbSettingsFailed: Boolean;

{ ---------- Prerequisites ---------- }

{ The x64 redistributable's key in one registry view: installed, version 14 or later. }
function HasVcRedistKey(const RootKey: Integer): Boolean;
var
  Installed, Major: Cardinal;
begin
  Result := RegQueryDWordValue(RootKey, VcRedistKey, 'Installed', Installed) and (Installed = 1)
    and RegQueryDWordValue(RootKey, VcRedistKey, 'Major', Major) and (Major >= 14);
end;

{ Microsoft's page names the key under Wow6432Node and also says that view matters only for the x86 package; on the build PC the x64 key is
  in both views (S3b-0, item 12a). So both views are read, and either counts. }
function IsVcRedistInstalled: Boolean;
begin
  Result := HasVcRedistKey(HKLM64) or HasVcRedistKey(HKLM32);
end;

{ The warning below Windows 11 (decision 8). Empty on Windows 11 and later. }
function OldWindowsText: String;
var
  Version: TWindowsVersion;
begin
  Result := '';
  GetWindowsVersionEx(Version);
  if Version.Build < Windows11Build then
    Result := 'This computer runs Windows ' + IntToStr(Version.Major) + '.' + IntToStr(Version.Minor) + ' build ' + IntToStr(Version.Build) +
      '. {#AppName} is made for Windows 11. It runs on .NET 10, which Microsoft supports on Windows 10 only in some editions: see ' +
      DotNetWindowsUrl + ' before you go on.' + #13#10#13#10 + 'Continue the setup?';
end;

function HasWebView2Version(const RootKey: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, WebView2Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;

function IsWebView2Installed: Boolean;
begin
  { Microsoft's documented check: the pv value of the runtime's client key, per machine (the 32-bit view) or per user. }
  Result := HasWebView2Version(HKLM32) or HasWebView2Version(HKCU);
  if (not Result) and IsWin64 then
    Result := HasWebView2Version(HKLM64);
end;

function MissingPrereqText: String;
begin
  Result := '';
  if NeedVcRedist then
    Result := Result + '- ' + VcRedistName + ': Direct2dWrapper.dll, the program''s drawing, needs it.' + #13#10;
end;

{ What the administrator does when the WebView2 Runtime is missing. Setup goes on without it and downloads nothing. }
function WebView2MissingText: String;
begin
  Result := 'This computer does not have the ' + WebView2Name + '. Windows 11 includes it.' + #13#10#13#10 +
    'Every window of the program that shows a page needs it: the wiki, the email previews, PDFs in the Imaging module, and the ' +
    'pages of vendors (card entry, eRx, reports). Until it is installed, those windows say that it is missing.' + #13#10#13#10 +
    'Setup does not download it. An administrator installs it from Microsoft: run the Evergreen Bootstrapper (' + WebView2Url + '), ' +
    'or deploy Microsoft''s Evergreen Standalone Installer for the x86 or x64 runtime, or install it through Windows Update or the ' +
    'office''s device management.';
end;

procedure AddPrereqWarning(const Text: String);
begin
  Log('Prerequisite: ' + Text);
  PrereqWarnings := PrereqWarnings + #13#10 + '- ' + Text;
end;

{ True when Windows trusts the file's Authenticode signature and Microsoft Corporation signed it. }
function IsSignedByMicrosoft(const FileName: String): Boolean;
var
  ResultCode: Integer;
  Quoted: String;
begin
  Quoted := FileName;
  StringChangeEx(Quoted, '''', '''''', True);
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "$s = Get-AuthenticodeSignature -LiteralPath ''' + Quoted + '''; ' +
    'if (($s.Status -eq ''Valid'') -and ($s.SignerCertificate.Subject -like ''*O=Microsoft Corporation*'')) { exit 0 } else { exit 1 }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
  if not Result then
    Log('The signature check of ' + FileName + ' failed (' + IntToStr(ResultCode) + ').');
end;

function DownloadPrereq(const Url, FileName, Name: String): Boolean;
begin
  Result := False;
  try
    if WizardSilent then
      DownloadTemporaryFile(Url, FileName, '', nil)
    else begin
      DownloadPage.Clear;
      DownloadPage.Add(Url, FileName, '');
      DownloadPage.Show;
      try
        DownloadPage.Download;
      finally
        DownloadPage.Hide;
      end;
    end;
    Result := True;
  except
    AddPrereqWarning(Name + ': the download from ' + Url + ' failed (' + GetExceptionMessage + ').');
  end;
end;

function RunPrereq(const FileName, Params, Name: String): Boolean;
var
  ResultCode: Integer;
  Path: String;
  Started: Boolean;
begin
  Result := False;
  Path := ExpandConstant('{tmp}\') + FileName;
  if not IsSignedByMicrosoft(Path) then begin
    AddPrereqWarning(Name + ': the downloaded file has no valid Microsoft signature, so it was not run.');
    Exit;
  end;
  if not WizardSilent then begin
    ProgressPage.SetText('Installing ' + Name + '...', '');
    ProgressPage.Show;
  end;
  try
    Started := Exec(Path, Params, '', SW_SHOW, ewWaitUntilTerminated, ResultCode);
  finally
    if not WizardSilent then
      ProgressPage.Hide;
  end;
  if not Started then begin
    AddPrereqWarning(Name + ': its installer could not be started (' + SysErrorMessage(ResultCode) + ').');
    Exit;
  end;
  Log(Name + ': installer exit code ' + IntToStr(ResultCode));
  { 0 done; 3010 and 1641 done, a restart is needed; 1638 a newer version is already installed. }
  Result := (ResultCode = 0) or (ResultCode = 3010) or (ResultCode = 1641) or (ResultCode = 1638);
  if not Result then
    AddPrereqWarning(Name + ': its installer ended with code ' + IntToStr(ResultCode) + '.');
end;

{ Nested ifs, not "and": a component that is present must never be downloaded, whatever the boolean evaluation. }
procedure InstallPrereqs;
begin
  if NeedVcRedist then begin
    if DownloadPrereq(VcRedistUrl, VcRedistFile, VcRedistName) then begin
      if RunPrereq(VcRedistFile, '/install /quiet /norestart', VcRedistName) then
        NeedVcRedist := not IsVcRedistInstalled;
    end;
  end;
  if NeedVcRedist then
    AddPrereqWarning(VcRedistName + ' is still missing. Install it from ' + VcRedistUrl);
end;

{ ---------- The program folder ---------- }

function FolderIsEmpty(const Dir: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := True;
  if FindFirst(AddBackslash(Dir) + '*', FindRec) then begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then begin
          Result := False;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ Uninstalling removes the whole program folder, so the folder must be new, empty, or an earlier installation of this program. }
function CheckInstallFolder(const Dir: String): String;
begin
  Result := '';
  if Length(RemoveBackslash(Dir)) <= 2 then
    Result := 'Choose a folder, not the root of a drive: uninstalling removes the whole program folder.'
  else if DirExists(Dir) and (not FolderIsEmpty(Dir)) and (not FileExists(AddBackslash(Dir) + '{#ExeName}')) then
    Result := 'The folder ' + Dir + ' already holds other files. Choose a new or empty folder, or the folder of an earlier ' +
      '{#AppName} installation: uninstalling removes the whole program folder.';
end;

function IsLetterName(const Name: String): Boolean;
begin
  Result := (Length(Name) = 1) and (Pos(Uppercase(Name), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ') > 0);
end;

{ An A to Z images folder holds one folder per letter (A\, B\, ...) for the patients' folders. }
function HasLetterSubfolder(const Dir: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(Dir) + '*', FindRec) then begin
    try
      repeat
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and IsLetterName(FindRec.Name) then begin
          Result := True;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ Removes everything in the program folder, including files the self-update added after setup, except a folder that looks like an
  A to Z images folder (an office could have pointed DocPath into the program folder). The database is never touched. }
procedure RemoveProgramFolder;
var
  AppDir, Path, Kept: String;
  FindRec: TFindRec;
  Names: TStringList;
  Folders: TStringList;
  I: Integer;
begin
  AppDir := RemoveBackslash(ExpandConstant('{app}'));
  if (Length(AppDir) <= 2) or (not DirExists(AppDir)) then
    Exit;
  Names := TStringList.Create;
  Folders := TStringList.Create;
  try
    if FindFirst(AppDir + '\*', FindRec) then begin
      try
        repeat
          if (FindRec.Name <> '.') and (FindRec.Name <> '..') then begin
            if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
              Folders.Add(FindRec.Name)
            else
              Names.Add(FindRec.Name);
          end;
        until not FindNext(FindRec);
      finally
        FindClose(FindRec);
      end;
    end;
    for I := 0 to Names.Count - 1 do begin
      Path := AppDir + '\' + Names[I];
      if not DeleteFile(Path) then
        Log('Could not remove ' + Path);
    end;
    Kept := '';
    for I := 0 to Folders.Count - 1 do begin
      Path := AppDir + '\' + Folders[I];
      if IsLetterName(Folders[I]) or HasLetterSubfolder(Path) then begin
        Log('Kept, it looks like an A to Z images folder: ' + Path);
        Kept := Kept + #13#10 + Path;
      end
      else if not DelTree(Path, True, True, True) then
        Log('Could not remove ' + Path);
    end;
  finally
    Folders.Free;
    Names.Free;
  end;
  if not RemoveDir(AppDir) then
    Log('The program folder is not empty yet: ' + AppDir);
  if Kept <> '' then
    SuppressibleMsgBox('These folders look like an A to Z images folder, so they were not removed:' + Kept, mbInformation, MB_OK, IDOK);
end;

{ ---------- FreeDentalConfig.xml ---------- }

function XmlEscape(const S: String): String;
begin
  Result := S;
  StringChangeEx(Result, '&', '&amp;', True);
  StringChangeEx(Result, '<', '&lt;', True);
  StringChangeEx(Result, '>', '&gt;', True);
  StringChangeEx(Result, '"', '&quot;', True);
  StringChangeEx(Result, '''', '&apos;', True);
end;

{ '' when the value may go into the connection settings, otherwise why not. }
function CheckConnectionValue(const Caption, Value: String; const IsDatabase: Boolean): String;
var
  I: Integer;
  C: Char;
begin
  Result := '';
  if Value = '' then begin
    Result := Caption + ' is empty.';
    Exit;
  end;
  for I := 1 to Length(Value) do begin
    C := Value[I];
    if (Ord(C) < 32) or (C = ';') or (C = ' ') then begin
      Result := Caption + ' may not contain spaces, semicolons or control characters.';
      Exit;
    end;
    if IsDatabase and not (((C >= 'a') and (C <= 'z')) or ((C >= 'A') and (C <= 'Z')) or ((C >= '0') and (C <= '9')) or (C = '_') or (C = '$') or (C = '-')) then begin
      Result := Caption + ' may contain only letters, digits, _, $ and -.';
      Exit;
    end;
  end;
end;

function ConfigServer: String;
begin
  Result := Trim(ConfigPage.Values[0]);
end;

function ConfigDatabase: String;
begin
  Result := Trim(ConfigPage.Values[1]);
end;

function ConfigUser: String;
begin
  Result := Trim(ConfigPage.Values[2]);
end;

{ The OpenPMS API's address of the connection page, or /APIADDRESS= on an upgrade (the page is skipped, its value is the switch's); '' for
  none. }
function ConfigApiAddress: String;
begin
  Result := Trim(ConfigPage.Values[3]);
  if Trim(ApiPage.Values[0]) <> '' then
    Result := Trim(ApiPage.Values[0]);
end;

{ '' when the label (a part of a host name between dots) may be one, otherwise why not: ApiConnectionConfig.GetAddressProblem's label rules. }
function CheckApiAddressLabel(const Lab: String): String;
var
  I: Integer;
  C: Char;
begin
  Result := '';
  if (Length(Lab) = 0) or (Length(Lab) > 63) then begin
    Result := 'The server''s name is not a valid host name.';
    Exit;
  end;
  if (Lab[1] = '-') or (Lab[Length(Lab)] = '-') then begin
    Result := 'A part of the server''s name may not start or end with a hyphen.';
    Exit;
  end;
  for I := 1 to Length(Lab) do begin
    C := Lab[I];
    if not (((C >= 'a') and (C <= 'z')) or ((C >= 'A') and (C <= 'Z')) or ((C >= '0') and (C <= '9')) or (C = '-')) then begin
      Result := 'The server''s name may contain only letters, digits, hyphens and dots.';
      Exit;
    end;
  end;
end;

{ '' when the value is an OpenPMS API address (host or host:port), otherwise why not: the rules and the words of ApiConnectionConfig.GetAddressProblem
  (DataConnectionBase), so the page refuses what the connection settings tool would refuse after the install (it checks /apiaddress= again). }
function CheckApiAddress(const Value: String): String;
var
  S, HostPart, PortPart: String;
  I, P, Port, LabelStart: Integer;
  C: Char;
begin
  Result := '';
  S := Trim(Value);
  if S = '' then begin
    Result := 'The address is empty.';
    Exit;
  end;
  if Length(S) > 253 + 6 then begin
    Result := 'The address is too long.';
    Exit;
  end;
  if (Pos('://', S) > 0) or (Pos('/', S) > 0) or (Pos('@', S) > 0) or (Pos('[', S) > 0) then begin
    Result := 'Type only the server''s name and port, for example pms.example.com:8443 (no https:// and no path).';
    Exit;
  end;
  HostPart := S;
  P := Pos(':', S);
  if P > 0 then begin
    HostPart := Copy(S, 1, P - 1);
    PortPart := Copy(S, P + 1, Length(S));
    Port := 0;
    if (Length(PortPart) = 0) or (Length(PortPart) > 5) then
      Port := -1
    else
      for I := 1 to Length(PortPart) do begin
        C := PortPart[I];
        if (C < '0') or (C > '9') then begin
          Port := -1;
          Break;
        end;
        Port := Port * 10 + (Ord(C) - Ord('0'));
      end;
    if (Port < 1) or (Port > 65535) then begin
      Result := 'The port must be a number from 1 to 65535.';
      Exit;
    end;
  end;
  if (Length(HostPart) = 0) or (Length(HostPart) > 253) then begin
    Result := 'The server''s name is missing or too long.';
    Exit;
  end;
  LabelStart := 1;
  for I := 1 to Length(HostPart) + 1 do
    if (I > Length(HostPart)) or (HostPart[I] = '.') then begin
      Result := CheckApiAddressLabel(Copy(HostPart, LabelStart, I - LabelStart));
      if Result <> '' then
        Exit;
      LabelStart := I + 1;
    end;
end;

function CheckConfigValues: String;
begin
  Result := CheckConnectionValue('Server', ConfigServer, False);
  if Result = '' then
    Result := CheckConnectionValue('Database', ConfigDatabase, True);
  if Result = '' then
    Result := CheckConnectionValue('User', ConfigUser, False);
  if (Result = '') and (ConfigApiAddress <> '') then begin
    Result := CheckApiAddress(ConfigApiAddress);
    if Result <> '' then
      Result := 'OpenPMS API address: ' + Result;
  end;
end;

{ The layout the program reads (DbConnectionConfig), with no password. The connection settings tool, which setup runs after the files are
  installed (SetUpConnection), adds the office CA and the client certificate or the password stored with DPAPI; the program never asks for
  the password. NoShowOnStartup stays False as v0.0 wrote it; Release builds ignore it (they have no Choose Database). }
procedure WriteConfigToTemp;
var
  Lines: TArrayOfString;
  FileName: String;
begin
  SetArrayLength(Lines, 13);
  Lines[0] := '<?xml version="1.0" encoding="utf-8"?>';
  Lines[1] := '<ConnectionSettings>';
  Lines[2] := '    <DatabaseConnection>';
  Lines[3] := '        <ComputerName>' + XmlEscape(ConfigServer) + '</ComputerName>';
  Lines[4] := '        <Database>' + XmlEscape(ConfigDatabase) + '</Database>';
  Lines[5] := '        <User>' + XmlEscape(ConfigUser) + '</User>';
  Lines[6] := '        <Password></Password>';
  Lines[7] := '        <MySQLPassHash></MySQLPassHash>';
  Lines[8] := '        <NoShowOnStartup>False</NoShowOnStartup>';
  Lines[9] := '    </DatabaseConnection>';
  Lines[10] := '    <DatabaseType>MySql</DatabaseType>';
  Lines[11] := '    <UseDynamicMode>False</UseDynamicMode>';
  Lines[12] := '</ConnectionSettings>';
  FileName := ExpandConstant('{tmp}\{#ConfigFileName}');
  if not SaveStringsToUTF8FileWithoutBOM(FileName, Lines, False) then
    RaiseException('Could not write ' + FileName);
  Log('Wrote {#ConfigFileName}: server ' + ConfigServer + ', database ' + ConfigDatabase + ', user ' + ConfigUser);
end;

function ShouldInstallConfig: Boolean;
begin
  Result := ConfigWanted;
end;

{ ---------- The connection settings tool (docs/specs/db-connection-security.md) ---------- }

{ A server on this computer, as setup can tell without asking DNS: localhost, 127.x.x.x or ::1, with or without a port. The tool and the
  program decide with the real rule; this only decides whether setup needs the tool at all. }
function IsLoopbackServer(const Server: String): Boolean;
var
  S: String;
begin
  S := Lowercase(Trim(Server));
  Result := (S = 'localhost') or (Pos('localhost:', S) = 1) or (Pos('127.', S) = 1) or (S = '::1') or (Pos('[::1]', S) = 1);
end;

function ConfigCaFile: String;
begin
  Result := Trim(SecurityPage.Values[0]);
end;

function ConfigPfxFile: String;
begin
  Result := Trim(SecurityPage.Values[1]);
end;

function HasSecuritySwitches: Boolean;
begin
  Result := (ConfigCaFile <> '') or (ConfigPfxFile <> '') or (ExpandConstant('{param:DBTHUMBPRINT|}') <> '') or
    (ExpandConstant('{param:DBSECRETSFILE|}') <> '');
end;

{ The tool's switches with the values of the connection pages. Never a secret: those come from the secrets file or the tool's own window. }
function DbSettingsParams: String;
var
  Thumbprint, SecretsFile: String;
begin
  Result := '/server=' + AddQuotes(ConfigServer) + ' /database=' + AddQuotes(ConfigDatabase) + ' /user=' + AddQuotes(ConfigUser);
  if ConfigCaFile <> '' then
    Result := Result + ' /ca=' + AddQuotes(ConfigCaFile);
  Thumbprint := ExpandConstant('{param:DBTHUMBPRINT|}');
  if ConfigPfxFile <> '' then
    Result := Result + ' /pfx=' + AddQuotes(ConfigPfxFile)
  else if Thumbprint <> '' then
    Result := Result + ' /thumbprint=' + AddQuotes(Thumbprint);
  SecretsFile := ExpandConstant('{param:DBSECRETSFILE|}');
  if SecretsFile <> '' then
    Result := Result + ' /secretsfile=' + AddQuotes(SecretsFile);
end;

{ Runs the tool from the program folder and waits; its result line goes to setup's log. Returns its exit code, or -1 when it could not be
  started. Setup always runs elevated (PrivilegesRequired=admin), which the tool's manifest needs. }
function RunDbSettings(const Params: String; const ShowWindow: Boolean): Integer;
var
  ToolPath, LogPath, LogText: String;
  ResultCode, ShowCmd: Integer;
  ToolLog: AnsiString;
begin
  Result := -1;
  ToolPath := ExpandConstant('{app}\{#DbSettingsExeName}');
  LogPath := ExpandConstant('{tmp}\dbsettings.log');
  DeleteFile(LogPath);
  if ShowWindow then
    ShowCmd := SW_SHOW
  else
    ShowCmd := SW_HIDE;
  Log('Running {#DbSettingsExeName} ' + Params);
  if not Exec(ToolPath, Params + ' /log=' + AddQuotes(LogPath), ExpandConstant('{app}'), ShowCmd, ewWaitUntilTerminated, ResultCode) then begin
    Log('{#DbSettingsExeName} could not be started: ' + SysErrorMessage(ResultCode));
    Exit;
  end;
  Result := ResultCode;
  if LoadStringFromFile(LogPath, ToolLog) then begin
    LogText := String(ToolLog);
    Log(Trim(LogText));
  end;
  Log('{#DbSettingsExeName} exit code ' + IntToStr(ResultCode));
end;

function DbSettingsLogText: String;
var
  ToolLog: AnsiString;
begin
  Result := '';
  if LoadStringFromFile(ExpandConstant('{tmp}\dbsettings.log'), ToolLog) then
    Result := Trim(String(ToolLog));
end;

{ True when a security switch is on setup's command line. On an upgrade the security page is skipped, so only these count. }
function HasSecurityParams: Boolean;
begin
  Result := (ExpandConstant('{param:DBCA|}') <> '') or (ExpandConstant('{param:DBPFX|}') <> '') or
    (ExpandConstant('{param:DBTHUMBPRINT|}') <> '') or (ExpandConstant('{param:DBSECRETSFILE|}') <> '');
end;

{ ' /switch="value"' when setup's command line has /Param=value, else ''. }
function GivenSwitch(const Param, Switch: String): String;
var
  Value: String;
begin
  Value := Trim(ExpandConstant('{param:' + Param + '|}'));
  if Value <> '' then
    Result := ' ' + Switch + '=' + AddQuotes(Value)
  else
    Result := '';
end;

{ The tool's switches for an upgrade: only those given on setup's command line, never the connection page's defaults (localhost,
  openpms_dental, opmsd), which would replace the computer's existing connection. Never a secret. }
function UpgradeParams: String;
begin
  Result := GivenSwitch('DBSERVER', '/server') + GivenSwitch('DBNAME', '/database') + GivenSwitch('DBUSER', '/user') + GivenSwitch('DBCA', '/ca');
  if ExpandConstant('{param:DBPFX|}') <> '' then
    Result := Result + GivenSwitch('DBPFX', '/pfx')
  else
    Result := Result + GivenSwitch('DBTHUMBPRINT', '/thumbprint');
  Result := Trim(Result + GivenSwitch('DBSECRETSFILE', '/secretsfile'));
end;

{ ' /apiaddress="..."' for the tool's window, which shows the page's OpenPMS API address and saves it with the rest; '' for none. }
function ApiWindowSwitch: String;
begin
  if ConfigApiAddress <> '' then
    Result := ' /apiaddress=' + AddQuotes(ConfigApiAddress)
  else
    Result := '';
end;

{ The OpenPMS API's address (docs/specs/openpms-api-mode.md, section 3.9), when one is given and the tool's window did not show it: the tool's
  own silent run, which saves only that element (/silent /apiaddress=), with AskApiAddress only after a test (/test). A failure is reported as the connection step's are; the database
  settings are not affected. None given: the computer's address, if any, is kept. }
procedure SaveApiAddress(const ShownInWindow: Boolean);
var
  ToolExit: Integer;
  TestSwitch: String;
begin
  if (ConfigApiAddress = '') or ShownInWindow then
    Exit;
  TestSwitch := '';
  if '{#AskApiAddress}' = '1' then
    TestSwitch := ' /test';
  ToolExit := RunDbSettings('/silent /apiaddress=' + AddQuotes(ConfigApiAddress) + TestSwitch, False);
  if ToolExit <> 0 then begin
    if WizardSilent then
      DbSettingsFailed := True;
    SuppressibleMsgBox('The OpenPMS API address was not saved (' + IntToStr(ToolExit) + '): ' + DbSettingsLogText + #13#10#13#10 +
      'Set it with {#DbSettingsExeName} in the program folder, as an administrator.', mbError, MB_OK, IDOK);
  end;
end;

{ Shows (suppressibly) that the tool did not finish; its result line is in setup's log already. Cancel (6) is the user's choice. A silent
  install then ends with DbSettingsFailedExitCode. }
procedure ReportDbSettingsFailure(const ToolExit: Integer);
begin
  if (ToolExit <> 0) and (ToolExit <> 6) then begin
    if WizardSilent then
      DbSettingsFailed := True;
    SuppressibleMsgBox('The connection settings were not completed (' + IntToStr(ToolExit) + '): ' + DbSettingsLogText + #13#10#13#10 +
      'The program will not connect until an administrator runs {#DbSettingsExeName} in the program folder.', mbError, MB_OK, IDOK);
  end;
end;

{ After the files are installed. A new connection: the tool sets up the office CA and the client certificate or password (for a database on
  this computer, interactive, the password). An existing one: the tool applies the security switches given, or checks the settings
  against the connection rule of this version. The OpenPMS API's address, when one is given, goes to the tool's window when setup opens it, and
  otherwise to its own silent run (SaveApiAddress). }
procedure SetUpConnection;
var
  ToolExit: Integer;
  NeedsTool: Boolean;
begin
  if ConfigWanted then begin
    NeedsTool := (not IsLoopbackServer(ConfigServer)) or HasSecuritySwitches;
    if NeedsTool then begin
      if WizardSilent then
        ToolExit := RunDbSettings(DbSettingsParams + ' /silent', False)
      else
        ToolExit := RunDbSettings(DbSettingsParams + ApiWindowSwitch, True);
      ReportDbSettingsFailure(ToolExit);
      SaveApiAddress(not WizardSilent);
      Exit;
    end;
    { A database on this computer. Release builds have no Choose Database to ask for its password, so an interactive install opens the
      tool in password mode, to store it with DPAPI; Cancel keeps it blank. A silent one gives it with /DBSECRETSFILE= (NeedsTool above). }
    if not WizardSilent then
      ReportDbSettingsFailure(RunDbSettings(DbSettingsParams + ' /auth=password' + ApiWindowSwitch, True));
    SaveApiAddress(not WizardSilent);
    Exit;
  end;
  if HasSecurityParams then begin
    if WizardSilent then
      ToolExit := RunDbSettings(UpgradeParams + ' /silent', False)
    else
      ToolExit := RunDbSettings(UpgradeParams + ApiWindowSwitch, True);
    ReportDbSettingsFailure(ToolExit);
    SaveApiAddress(not WizardSilent);
    Exit;
  end;
  SaveApiAddress(False);
  ToolExit := RunDbSettings('/check', False);
  if ToolExit = 0 then
    Exit;
  if WizardSilent then begin
    DbSettingsFailed := True;
    if ToolExit = -1 then
      Log('The connection settings could not be checked; run {#DbSettingsExeName} as an administrator.')
    else
      Log('The connection settings do not meet the connection rule of this version; run {#DbSettingsExeName} as an administrator.');
    Exit;
  end;
  if ToolExit = -1 then
    Exit;
  if SuppressibleMsgBox('The connection settings of this computer do not meet the connection rule of this version:' + #13#10#13#10 +
    DbSettingsLogText + #13#10#13#10 + 'Set them up now?', mbConfirmation, MB_YESNO, IDYES) = IDYES then
    RunDbSettings('', True);
end;

function ConfigExistsInFolder: Boolean;
begin
  Result := FileExists(AddBackslash(WizardDirValue) + '{#ConfigFileName}');
end;

{ True where setup asks for the OpenPMS API's address on a page of its own: with AskApiAddress, on an upgrade of a computer whose settings have
  none. }
function IsApiPageShown: Boolean;
var
  Settings: AnsiString;
begin
  Result := False;
  if ('{#AskApiAddress}' = '1') and ConfigExistsInFolder then
    if LoadStringFromFile(AddBackslash(WizardDirValue) + '{#ConfigFileName}', Settings) then
      Result := Pos('<OpenPmsApi>', String(Settings)) = 0;
end;

{ ---------- Setup events ---------- }

function InitializeSetup: Boolean;
var
  OldWindows: String;
begin
  Result := True;
  { No .NET check: the program carries its own .NET runtime (decision 20). Below Windows 11 a warning; Yes goes on. A silent install takes
    the default answer, Yes, and logs the warning. }
  OldWindows := OldWindowsText;
  if OldWindows <> '' then begin
    Log('Windows below the baseline: ' + OldWindows);
    if SuppressibleMsgBox(OldWindows, mbConfirmation, MB_YESNO, IDYES) <> IDYES then begin
      Log('The user stopped the setup on this Windows version.');
      Result := False;
      Exit;
    end;
  end;
  NeedVcRedist := not IsVcRedistInstalled;
  NeedWebView2 := not IsWebView2Installed;
  if NeedVcRedist then
    Log(VcRedistName + ': missing')
  else
    Log(VcRedistName + ': installed');
  if NeedWebView2 then
    Log(WebView2Name + ': missing. Setup does not download it; the administrator installs it from ' + WebView2Url)
  else
    Log(WebView2Name + ': installed');
end;

procedure InitializeWizard;
var
  Mode: String;
begin
  ConfigPage := CreateInputQueryPage(wpSelectTasks, 'Database connection', 'Which database does this computer use?',
    'Setup writes these values to {#ConfigFileName} in the program folder. A server over the network is reached only encrypted: ' +
    'the next page asks for the office CA certificate (blank: the one Group Policy puts on this computer) and the client certificate. ' +
    'For a server on this computer the connection ' +
    'settings tool opens after the install and asks for the database password (Cancel when the user has none).' + #13#10#13#10 +
    'Server: the name the server''s certificate carries, as the computers reach it (host:port for a port other than 3306). ' +
    'User: the program''s own database account from the server set-up (opmsd in the guide), not root. ' +
    'OpenPMS API address (optional): the API server''s name, or name:port; blank leaves the API off.');
  ConfigPage.Add('&Server:', False);
  ConfigPage.Add('&Database:', False);
  ConfigPage.Add('&User:', False);
  ConfigPage.Add('OpenPMS &API address (optional):', False);
  ConfigPage.Values[0] := ExpandConstant('{param:DBSERVER|localhost}');
  ConfigPage.Values[1] := ExpandConstant('{param:DBNAME|openpms_dental}');
  ConfigPage.Values[2] := ExpandConstant('{param:DBUSER|opmsd}');
  ConfigPage.Values[3] := ExpandConstant('{param:APIADDRESS|}');

  SecurityPage := CreateInputFilePage(ConfigPage.ID, 'Encrypted connection', 'The office CA and the client certificate',
    'After the files are installed, setup opens the connection settings tool ({#DbSettingsExeName}) with these files. It asks there for ' +
    'the passwords, which never go on a command line. No client certificate: the tool asks for the database password instead.');
  SecurityPage.Add('Office &CA certificate file, blank to use the one from Group Policy:', 'Certificates (*.pem;*.crt;*.cer)|*.pem;*.crt;*.cer|All files|*.*', '.pem');
  SecurityPage.Add('Client &certificate (.pfx), blank to use a database password:', 'Client certificates (*.pfx;*.p12)|*.pfx;*.p12|All files|*.*', '.pfx');
  SecurityPage.Values[0] := ExpandConstant('{param:DBCA|}');
  SecurityPage.Values[1] := ExpandConstant('{param:DBPFX|}');

  ApiPage := CreateInputQueryPage(SecurityPage.ID, 'OpenPMS API', 'Where is the practice''s OpenPMS API?',
    'This computer has no address of the OpenPMS API yet, and the program works through it. Type the API server''s name, or name:port. ' +
    'After the install, setup checks that the server answers there and that its certificate fits, and saves the address only then.' + #13#10#13#10 +
    'Leave it blank to set it later, as an administrator, with {#DbSettingsExeName} in the program folder.');
  ApiPage.Add('OpenPMS &API address:', False);

  PrereqPage := CreateInputOptionPage(ApiPage.ID, 'Microsoft components', 'A component the program needs is missing.',
    'This computer does not have:' + #13#10 + MissingPrereqText + #13#10 +
    'Setup can download it from Microsoft and install it now (an internet connection is needed), or you can install it later.',
    True, False);
  PrereqPage.Add('Download and install it now from Microsoft');
  PrereqPage.Add('Skip it for now (the program does not work fully until it is installed)');
  WebView2Page := CreateOutputMsgPage(PrereqPage.ID, WebView2Name, 'The program''s browser windows need it.', WebView2MissingText);
  Mode := Lowercase(ExpandConstant('{param:PREREQS|ask}'));
  if Mode = 'skip' then
    PrereqPage.SelectedValueIndex := 1
  else
    PrereqPage.SelectedValueIndex := 0;

  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
  ProgressPage := CreateOutputProgressPage('Microsoft components', 'Installing the components the program needs.');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if PageID = ConfigPage.ID then
    Result := ConfigExistsInFolder
  else if PageID = SecurityPage.ID then
    { Only for a new connection to a server over the network. }
    Result := ConfigExistsInFolder or IsLoopbackServer(ConfigServer)
  else if PageID = ApiPage.ID then
    { Not where /APIADDRESS= gives one. }
    Result := (ExpandConstant('{param:APIADDRESS|}') <> '') or not IsApiPageShown
  else if PageID = PrereqPage.ID then
    Result := not NeedVcRedist
  else if PageID = WebView2Page.ID then
    Result := not NeedWebView2;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Error, Mode: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then begin
    Error := CheckInstallFolder(WizardDirValue);
    if Error <> '' then begin
      Log(Error);
      SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
      Result := False;
    end;
  end
  else if CurPageID = ConfigPage.ID then begin
    Error := CheckConfigValues;
    if Error <> '' then begin
      Log('Database connection: ' + Error);
      SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
      Result := False;
    end;
  end
  else if CurPageID = ApiPage.ID then begin
    if Trim(ApiPage.Values[0]) <> '' then begin
      Error := CheckApiAddress(Trim(ApiPage.Values[0]));
      if Error <> '' then begin
        Log('OpenPMS API address: ' + Error);
        SuppressibleMsgBox('OpenPMS API address: ' + Error, mbError, MB_OK, IDOK);
        Result := False;
      end;
    end;
  end
  else if CurPageID = PrereqPage.ID then begin
    if WizardSilent then begin
      Mode := Lowercase(ExpandConstant('{param:PREREQS|ask}'));
      DownloadPrereqs := (Mode = 'download');
    end
    else
      DownloadPrereqs := (PrereqPage.SelectedValueIndex = 0);
    if not DownloadPrereqs then begin
      Log('Prerequisites skipped: ' + MissingPrereqText);
      if not WizardSilent then
        SuppressibleMsgBox('The program does not work fully until this is installed:' + #13#10 + MissingPrereqText + #13#10 +
          'Install it later from Microsoft:' + #13#10 + VcRedistUrl, mbInformation, MB_OK, IDOK);
    end;
  end
  else if CurPageID = wpReady then begin
    if DownloadPrereqs and NeedVcRedist then begin
      InstallPrereqs;
      if (PrereqWarnings <> '') and (not WizardSilent) then
        SuppressibleMsgBox('Setup continues, but:' + PrereqWarnings, mbInformation, MB_OK, IDOK);
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  { The folder check again, for an install whose folder page was skipped (silent installs, or the folder of an earlier install). }
  Result := CheckInstallFolder(ExpandConstant('{app}'));
  if Result <> '' then
    Log(Result);
end;

{ The icacls grant for the people who use the program: the local group above when this computer has it, otherwise the local Users
  group (S-1-5-32-545). The computer name is given, so a domain group of the same name is never used. }
function ImagingAccessGrant: String;
var
  ResultCode: Integer;
begin
  if Exec(ExpandConstant('{sys}\net.exe'), 'localgroup ' + AddQuotes(ImagingAccessGroup), '', SW_HIDE, ewWaitUntilTerminated, ResultCode)
    and (ResultCode = 0) then
    Result := AddQuotes(GetComputerNameString + '\' + ImagingAccessGroup + ':(OI)(CI)M')
  else
    Result := '*S-1-5-32-545:(OI)(CI)M';
end;

{ True when the file or folder is a reparse point (a junction or symbolic link), or cannot be read. }
function IsReparsePoint(const Path: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := True;
  if FindFirst(Path, FindRec) then begin
    try
      Result := (FindRec.Attributes and AttrReparsePoint) <> 0;
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ Adds every folder under Dir to Dirs, parents before their subfolders. Returns False, and logs it, when anything under Dir is a
  reparse point: an ordinary user may put a junction there, and resetting through it would change the folder it points to. }
function ListFoldersWithoutReparsePoints(const Dir: String; Dirs: TStringList): Boolean;
var
  FindRec: TFindRec;
  Path: String;
  More: Boolean;
begin
  Result := True;
  if FindFirst(Dir + '\*', FindRec) then begin
    try
      More := True;
      while More and Result do begin
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then begin
          Path := Dir + '\' + FindRec.Name;
          if (FindRec.Attributes and AttrReparsePoint) <> 0 then begin
            Log('A junction or link is in the way: ' + Path + '.');
            Result := False;
          end
          else if (FindRec.Attributes and AttrDirectory) <> 0 then begin
            Dirs.Add(Path);
            Result := ListFoldersWithoutReparsePoints(Path, Dirs);
          end;
        end;
        if Result then
          More := FindNext(FindRec);
      end;
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ Gives one folder that holds patient images not yet filed its own access list, as ImagingFolderAcl.MakePrivate does: SYSTEM and
  Administrators Full control, the people who use the program Modify, nothing inherited from ProgramData. Then each folder inside is
  reset to inherit it (files made by the program inherit already, and Windows passes the new list on to them). Only a folder that exists
  is changed; the program sets the list on the folders it creates. icacls never gets /T, and nothing is changed when the folder, a folder
  above it up to ProgramData, or anything inside it is a junction or link, so setup never changes a folder outside these. A failure is
  logged and does not stop setup. }
procedure LimitImagingFolder(const Dir, AccessGrant: String);
var
  Icacls, Parent, Top: String;
  Dirs: TStringList;
  I, ResultCode: Integer;
begin
  if not DirExists(Dir) then
    exit;
  Top := ExpandConstant('{commonappdata}');
  Parent := Dir;
  while Length(Parent) > Length(Top) do begin
    if IsReparsePoint(Parent) then begin
      Log('Access to ' + Dir + ' not changed: ' + Parent + ' is a junction or link.');
      exit;
    end;
    Parent := ExtractFileDir(Parent);
  end;
  Dirs := TStringList.Create;
  try
    if not ListFoldersWithoutReparsePoints(Dir, Dirs) then begin
      Log('Access to ' + Dir + ' not changed: something inside it is a junction or link.');
      exit;
    end;
    Icacls := ExpandConstant('{sys}\icacls.exe');
    if not Exec(Icacls, AddQuotes(Dir) + ' /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F ' + AccessGrant + ' /Q', '',
      SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then begin
      Log('Could not limit access to ' + Dir + ' (icacls ' + IntToStr(ResultCode) + '); it keeps the access it had.');
      exit;
    end;
    Log('Access to ' + Dir + ' limited to SYSTEM, Administrators and ' + AccessGrant + '.');
    for I := 0 to Dirs.Count - 1 do
      if not Exec(Icacls, AddQuotes(Dirs[I]) + ' /reset /Q', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
        Log('icacls /reset of ' + Dirs[I] + ' ended with ' + IntToStr(ResultCode) + '; it keeps its own list.');
  finally
    Dirs.Free;
  end;
end;

{ IMG-ACL: the folders under ProgramData that hold patient images not yet filed (ImagingFolderAcl.ListPrivateRoots). }
procedure LimitImagingFolders;
var
  Imaging, AccessGrant: String;
begin
  Imaging := ExpandConstant('{commonappdata}\OpenPMS-Dental\Imaging');
  if not DirExists(Imaging) then
    exit;
  AccessGrant := ImagingAccessGrant;
  LimitImagingFolder(Imaging + '\Photos\unsaved', AccessGrant);
  LimitImagingFolder(Imaging + '\Video\recording', AccessGrant);
  LimitImagingFolder(Imaging + '\Capture', AccessGrant);
end;

(* UPDATE-CHECK (owner, 2026-12-12, "One shared folder"; docs/specs/update-check.md section 7): the programs' logs go to one folder per
  computer, {commonappdata}\OpenPMS-Dental\Logger, which every user of the computer may write: the local Users group (S-1-5-32-545) gets
  Modify on it, inherited by what is created inside. Nothing is changed when the folder or a folder above it up to ProgramData is a junction
  or link. A failure is logged and does not stop setup; the program then writes its logs under each user's own app data folder. *)
procedure OpenLoggerFolder;
var
  Logger, Parent, Top: String;
  ResultCode: Integer;
begin
  Logger := ExpandConstant('{commonappdata}\OpenPMS-Dental\Logger');
  if not ForceDirectories(Logger) then begin
    Log('Could not create ' + Logger + '; the programs keep their logs under each user''s app data folder.');
    exit;
  end;
  Top := ExpandConstant('{commonappdata}');
  Parent := Logger;
  while Length(Parent) > Length(Top) do begin
    if IsReparsePoint(Parent) then begin
      Log('Access to ' + Logger + ' not changed: ' + Parent + ' is a junction or link.');
      exit;
    end;
    Parent := ExtractFileDir(Parent);
  end;
  if not Exec(ExpandConstant('{sys}\icacls.exe'), AddQuotes(Logger) + ' /grant *S-1-5-32-545:(OI)(CI)M /Q', '', SW_HIDE,
    ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
    Log('Could not open ' + Logger + ' to the Users group (icacls ' + IntToStr(ResultCode) + ').')
  else
    Log('The Users group may write the logs in ' + Logger + '.');
end;

{ CRM-3a's softphone (docs/specs/crm.md, section 4.1.4; owner, 2026-11-29): the Windows Defender Firewall rule for incoming calls. The
  softphone's SIP transport and media take any free port, so the rule is the program's: inbound, allow, every protocol, the private and
  domain profiles only. Deleted and added again by its name and the program's path, so an upgrade leaves one rule and another
  installation's rule is never touched. A failure is logged and never stops setup or the uninstall: Windows then asks on the first start. }
procedure RemoveSoftphoneFirewallRule;
var
  ResultCode: Integer;
begin
  if Exec(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall delete rule name=' + AddQuotes(SoftphoneFirewallRule)
    + ' program=' + AddQuotes(ExpandConstant('{app}\{#ExeName}')), '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    Log('Windows Firewall rule "' + SoftphoneFirewallRule + '" deleted.')
  else
    Log('No Windows Firewall rule "' + SoftphoneFirewallRule + '" for this program was deleted (netsh exit code ' + IntToStr(ResultCode) + ').');
end;

procedure AddSoftphoneFirewallRule;
var
  ResultCode: Integer;
begin
  RemoveSoftphoneFirewallRule;
  if Exec(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall add rule name=' + AddQuotes(SoftphoneFirewallRule)
    + ' dir=in action=allow program=' + AddQuotes(ExpandConstant('{app}\{#ExeName}')) + ' enable=yes profile=private,domain edge=no', '',
    SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    Log('Windows Firewall rule "' + SoftphoneFirewallRule + '" added: inbound, private and domain networks.')
  else
    Log('The Windows Firewall rule "' + SoftphoneFirewallRule + '" could not be added (netsh exit code ' + IntToStr(ResultCode)
      + '); Windows asks on the softphone''s first start instead.');
end;

(* UPDATE-SVC (docs/specs/update-service.md section 6.2): the updater service. Its install step builds {app}\Updater from the program
  folder's files, registers and starts the service as LocalSystem, and asks an administrator to trust the office's release key when one is
  published that it does not trust yet (install-quiet in a silent setup asks nothing). A failure is logged and does not stop setup: updates
  then use the copier and UAC, as before. *)
procedure InstallUpdaterService;
var
  ResultCode, ShowCmd: Integer;
  Verb: String;
begin
  { The trust question is a message box of the updater: shown in an interactive setup. }
  if WizardSilent then begin
    Verb := 'install-quiet';
    ShowCmd := SW_HIDE;
  end
  else begin
    Verb := 'install';
    ShowCmd := SW_SHOW;
  end;
  if Exec(ExpandConstant('{app}\{#UpdaterExeName}'), Verb, ExpandConstant('{app}'), ShowCmd, ewWaitUntilTerminated, ResultCode)
    and (ResultCode = 0) then
    Log('The updater service is installed.')
  else
    Log('The updater service was not installed (exit code ' + IntToStr(ResultCode) + '); updates use the copier with UAC.');
end;

(* The uninstall removes the service and the key it trusts before the files go; RemoveProgramFolder then deletes {app}\Updater, the
  service's own folder (built by its install step, so the uninstaller did not install its files). *)
procedure UninstallUpdaterService;
var
  ResultCode: Integer;
begin
  if not FileExists(ExpandConstant('{app}\{#UpdaterExeName}')) then
    exit;
  if Exec(ExpandConstant('{app}\{#UpdaterExeName}'), 'uninstall', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode)
    and (ResultCode = 0) then
    Log('The updater service is removed.')
  else
    Log('The updater service was not removed (exit code ' + IntToStr(ResultCode) + ').');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then begin
    ConfigWanted := not FileExists(ExpandConstant('{app}\{#ConfigFileName}'));
    if ConfigWanted then
      WriteConfigToTemp
    else
      Log('{#ConfigFileName} exists already and is kept as it is.');
  end
  else if CurStep = ssPostInstall then begin
    LimitImagingFolders;
    SetUpConnection;
    AddSoftphoneFirewallRule;
    OpenLoggerFolder;
    InstallUpdaterService;
  end;
end;

{ Called when setup finished. A silent install whose connection settings step failed (ReportDbSettingsFailure, the /check of an upgrade)
  ends with DbSettingsFailedExitCode, so that a deployment script sees it; the files are installed, and setup's log has the tool's result
  line. Interactive installs showed the failure and end with 0. }
function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if DbSettingsFailed then begin
    Log('Setup exit code ' + IntToStr(DbSettingsFailedExitCode) + ': the connection settings were not completed.');
    Result := DbSettingsFailedExitCode;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    UninstallUpdaterService;
  if CurUninstallStep = usUninstall then
    RemoveSoftphoneFirewallRule
  else if CurUninstallStep = usPostUninstall then
    RemoveProgramFolder;
end;
