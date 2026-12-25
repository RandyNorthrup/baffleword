; SPDX-FileCopyrightText: 2025-2026 Randy Northrup
; SPDX-License-Identifier: MIT
;
; The Windows installer, for Inno Setup 7. build/installer.py compiles it and sets GameFolder and Version, and Signed
; when the uninstaller comes with a signature.
;
; It installs for one player and never asks for an administrator. /ALLUSERS on the command line installs for everyone.

[Setup]
AppId=Baffleword
AppName=Baffleword
AppVersion={#Version}
AppVerName=Baffleword {#Version}
AppPublisher=Randy Northrup
AppPublisherURL=https://baffleword.com
AppSupportURL=https://baffleword.com/support/
AppUpdatesURL=https://baffleword.com/#download
AppCopyright=© 2025–2026 Randy Northrup
VersionInfoVersion={#Version}

; Not %LOCALAPPDATA%\Baffleword: the saved game and the logs are there.
DefaultDirName={autopf}\Baffleword
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
; The game holds this mutex while it runs (Program.cs), so that nobody replaces or removes a running game.
AppMutex=Baffleword.Running

DisableWelcomePage=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
WizardStyle=modern dynamic
WizardImageFile=side.png
WizardImageFileDynamicDark=side.png
WizardSmallImageFile=icon.png
WizardSmallImageFileDynamicDark=icon.png
SetupIconFile=..\..\src\Baffleword.App\Assets\Icons\app_icon.ico
UninstallDisplayIcon={app}\Baffleword.exe
UninstallDisplayName=Baffleword

Compression=lzma2/max
SolidCompression=yes
TimeStampsInUTC=yes
OutputBaseFilename=Baffleword-windows-x64-setup
#ifdef Signed
SignedUninstaller=yes
SignedUninstallerDir={#SignedUninstallerDir}
#endif

[Messages]
WelcomeLabel1=Welcome to Baffleword
WelcomeLabel2=This installs [name/ver] for you on this computer.%n%nIf you have an older version, your high scores, achievements and settings carry over.
WizardSelectTasks=Shortcuts
SelectTasksDesc=Where do you want to find Baffleword?
SelectTasksLabel2=Baffleword always goes in the Start menu.
FinishedHeadingLabel=Baffleword is ready
FinishedLabel=You can start it from the Start menu.
SetupAppRunningError=%1 is still running.%n%nClose the game, then click OK to go on.
UninstallAppRunningError=%1 is still running.%n%nClose the game, then click OK to go on.
ConfirmUninstall=Do you want to remove %1 from this computer?%n%nYour high scores, achievements and settings stay in your user profile, in case you come back.

[Tasks]
Name: desktop; Description: "Put it on the desktop too"

[InstallDelete]
; The game reads its art folder by folder, so an update must not leave old art behind.
Type: filesandordirs; Name: "{app}\Assets"; Check: IsUpdate

[Files]
Source: "{#GameFolder}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Baffleword"; Filename: "{app}\Baffleword.exe"
Name: "{autodesktop}\Baffleword"; Filename: "{app}\Baffleword.exe"; Tasks: desktop

[Run]
Filename: "{app}\Baffleword.exe"; Description: "Start Baffleword"; Flags: nowait postinstall skipifsilent

[Code]
function IsUpdate: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\unins000.exe'));
end;

{ Versions 1.0.0 to 1.5.7 came with an installer that put the game beside the saved game, and removing one of them
  removes that whole folder. So take the old game out here, its entry in Windows' list of apps too, and leave the save. }
procedure RemoveOldGame;
var
  Folder: String;
begin
  Folder := ExpandConstant('{localappdata}\Baffleword');
  if not FileExists(Folder + '\Update.exe') or not DelTree(Folder + '\current', True, True, True) then
    exit;
  DelTree(Folder + '\packages', True, True, True);
  DeleteFile(Folder + '\Baffleword.exe');
  DeleteFile(Folder + '\Update.exe');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Baffleword');
  DeleteFile(ExpandConstant('{userprograms}\Baffleword.lnk'));
  DeleteFile(ExpandConstant('{userdesktop}\Baffleword.lnk'));
end;

{ The shortcuts are the last question. Without the "ready" page after it, Setup would call the button Next. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID in [wpSelectTasks, wpReady] then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall)
  else if CurPageID = wpFinished then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonFinish)
  else
    WizardForm.NextButton.Caption := SetupMessage(msgButtonNext);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssInstall) and not IsAdminInstallMode then
    RemoveOldGame;
end;
