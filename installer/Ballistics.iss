; The graphical installer for players, built with Inno Setup 6.7.
; README.md says how to build it. It does what installer\Install Ballistics.bat does.
;
; Build with: ISCC /DFiles=<unzipped release zip> /DArt=<folder with the pictures> Ballistics.iss

#ifndef Version
  #define Version "1.10.2"
#endif
#define GameExe "Iron Nest Heavy Turret Simulator.exe"
#define MelonUrl "https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip"
#define MelonHash "5b2b2f3d1cd42b59ec886c5bdc2663edae87a0097a4f4a8f58c0965a99dda416"
#define ModLoaderPage "https://www.nexusmods.com/ironnest/mods/109"
#define DotNetPage "https://dotnet.microsoft.com/en-us/download/dotnet/6.0"

[Setup]
AppId=IronNestBallistics.Ballistics
AppName=Ballistics
AppVersion={#Version}
AppPublisher=Ballistics contributors
DefaultDirName={code:FindGame}
AppendDefaultDirName=no
DirExistsWarning=no
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
; Steam's folder can be written without administrator rights.
PrivilegesRequired=lowest
UninstallFilesDir={app}\Ballistics-uninstall
WizardStyle=modern
WizardImageFile={#Art}\wizard.bmp
WizardSmallImageFile={#Art}\wizard-small.bmp
OutputBaseFilename=Ballistics-Setup-{#Version}
Compression=lzma2
SolidCompression=yes

[Messages]
SelectDirLabel3=The mod goes into the IRON NEST game folder. It was filled in if Steam has the game.
SelectDirBrowseLabel=If it's wrong: in Steam, right-click the game, then Manage, then Browse local files.

[Types]
Name: "full"; Description: "Ballistics and ModLoader"
Name: "custom"; Description: "Choose"; Flags: iscustom

[Components]
Name: "ballistics"; Description: "Ballistics"; Types: full custom; Flags: fixed
Name: "modloader"; Description: "ModLoader: turn mods on and off from the game's settings"; Types: full

[Files]
; A mod that ModLoader turned off stays off.
Source: "{#Files}\Mods\Ballistics.Mod.dll"; DestDir: "{app}\Mods"; Flags: ignoreversion; Check: not IsTurnedOff
Source: "{#Files}\Mods\Ballistics.Mod.dll"; DestDir: "{app}\Mods"; DestName: "Ballistics.Mod.dll.disabled"; Flags: ignoreversion; Check: IsTurnedOff
Source: "{#Files}\UserLibs\Ballistics.Core.dll"; DestDir: "{app}\UserLibs"; Flags: ignoreversion
; ModLoader stays when Ballistics is removed, and a copy that is already there may be newer.
Source: "{#Files}\ModLoader\Plugins\ModLoader.Mod.dll"; DestDir: "{app}\Plugins"; Components: modloader; Flags: ignoreversion uninsneveruninstall skipifsourcedoesntexist; Check: NeedsModLoader
Source: "{#Files}\ModLoader\UserLibs\ModLoader.Core.dll"; DestDir: "{app}\UserLibs"; Components: modloader; Flags: ignoreversion uninsneveruninstall skipifsourcedoesntexist; Check: NeedsModLoader
Source: "{#Files}\ModLoader\Uninstall ModLoader.bat"; DestDir: "{app}"; Components: modloader; Flags: ignoreversion uninsneveruninstall skipifsourcedoesntexist; Check: NeedsModLoader

[UninstallDelete]
; ModLoader may have renamed the mod since it was installed.
Type: files; Name: "{app}\Mods\Ballistics.Mod.dll"
Type: files; Name: "{app}\Mods\Ballistics.Mod.dll.disabled"

[Code]
var
  { Decided before any file is copied, so that the three ModLoader files agree. }
  ModLoaderWasThere: Boolean;
  TurnedOff: Boolean;

function HasGame(Folder: String): Boolean;
begin
  Result := FileExists(AddBackslash(Folder) + '{#GameExe}');
end;

{ The game in Steam's own folder or in one of its other libraries. }
function FindGame(Param: String): String;
var
  Steam, Line, Common: String;
  Lines: TArrayOfString;
  Number, Start: Integer;
begin
  Common := '\steamapps\common\Iron Nest Heavy Turret Simulator';
  if not RegQueryStringValue(HKCU, 'Software\Valve\Steam', 'SteamPath', Steam) then
    Steam := ExpandConstant('{commonpf32}\Steam');
  StringChangeEx(Steam, '/', '\', True);
  Result := Steam + Common;
  if HasGame(Result) then
    exit;
  if not LoadStringsFromFile(Steam + '\steamapps\libraryfolders.vdf', Lines) then
    exit;
  for Number := 0 to GetArrayLength(Lines) - 1 do
  begin
    { A library line looks like:  "path"    "D:\\SteamLibrary" }
    Line := Trim(Lines[Number]);
    if Pos('"path"', Line) <> 1 then
      continue;
    Delete(Line, 1, Length('"path"'));
    Start := Pos('"', Line);
    Line := Copy(Line, Start + 1, Length(Line) - Start - 1);
    StringChangeEx(Line, '\\', '\', True);
    if HasGame(Line + Common) then
    begin
      Result := Line + Common;
      exit;
    end;
  end;
end;

function IsTurnedOff: Boolean;
begin
  Result := TurnedOff;
end;

function NeedsModLoader: Boolean;
begin
  Result := not ModLoaderWasThere;
end;

function GameIsRunning: Boolean;
var
  Code: Integer;
begin
  { Only the start of the name, because some tasklist versions cut long names short. }
  Result := Exec(ExpandConstant('{cmd}'),
    '/C tasklist /FO CSV | findstr /I /C:"Iron Nest Heavy Turret"', '', SW_HIDE,
    ewWaitUntilTerminated, Code) and (Code = 0);
end;

{ Why the mod can't go into this folder, or an empty text if it can. }
function Problem: String;
var
  Game: String;
begin
  Result := '';
  Game := ExpandConstant('{app}');
  if not HasGame(Game) then
    Result := '"{#GameExe}" is not in that folder.'
  else if DirExists(Game + '\BepInEx') then
    Result := 'This game folder has BepInEx, another mod loader. MelonLoader can''t run beside it. Remove BepInEx first.'
  else if GameIsRunning then
    Result := 'The game is running. Close it first.'
  else if not DirExists(Game + '\MelonLoader') and FileExists(Game + '\version.dll') then
    Result := 'The game folder already has a version.dll that isn''t from a MelonLoader install, so nothing was changed.';
end;

function NeedsMelonLoader: Boolean;
var
  Game: String;
begin
  Game := ExpandConstant('{app}');
  Result := not DirExists(Game + '\MelonLoader') or
    (not FileExists(Game + '\version.dll') and not FileExists(Game + '\version.dll.off'));
end;

function InstallMelonLoader: String;
var
  Code: Integer;
begin
  Result := '';
  try
    { Fails if the download is not the file we expect. }
    DownloadTemporaryFile('{#MelonUrl}', 'MelonLoader.zip', '{#MelonHash}', nil);
  except
    Result := 'MelonLoader could not be downloaded: ' + GetExceptionMessage;
    exit;
  end;
  if not Exec(ExpandConstant('{sys}\tar.exe'),
    '-xf "' + ExpandConstant('{tmp}\MelonLoader.zip') + '" -C "' + ExpandConstant('{app}') + '"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
    Result := 'MelonLoader could not be unpacked into the game folder.';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Why: String;
begin
  Result := True;
  if CurPageID <> wpSelectDir then
    exit;
  Why := Problem;
  if Why <> '' then
  begin
    SuppressibleMsgBox(Why, mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Game: String;
begin
  Game := ExpandConstant('{app}');
  Result := Problem;
  if Result <> '' then
    exit;
  ModLoaderWasThere := FileExists(Game + '\Plugins\ModLoader.Mod.dll');
  TurnedOff := FileExists(Game + '\Mods\Ballistics.Mod.dll.disabled') and
    not FileExists(Game + '\Mods\Ballistics.Mod.dll');
  if NeedsMelonLoader then
    Result := InstallMelonLoader;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo + NewLine + NewLine + MemoComponentsInfo;
  if NeedsMelonLoader then
    Result := Result + NewLine + NewLine + 'MelonLoader is not installed. The mod needs it, so this downloads' +
      NewLine + 'MelonLoader 0.7.3 (about 20 MB) from its official page on GitHub.';
  if FileExists(ExpandConstant('{app}') + '\Plugins\ModLoader.Mod.dll') then
    Result := Result + NewLine + NewLine + 'ModLoader is already installed, so it stays as it is.';
end;

procedure OpenPage(Url: String);
var
  Code: Integer;
begin
  ShellExecAsOriginalUser('open', Url, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure ModLoaderLinkClick(Sender: TObject);
begin
  OpenPage('{#ModLoaderPage}');
end;

procedure DotNetLinkClick(Sender: TObject);
begin
  OpenPage('{#DotNetPage}');
end;

function AddLink(Page: TWinControl; Caption: String; Top: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := Page;
  Result.Caption := Caption;
  Result.Top := Top;
  Result.Cursor := crHand;
  Result.Font.Color := clHotLight;
  Result.Font.Style := [fsUnderline];
end;

var
  DotNetLink: TNewStaticText;

procedure InitializeWizard;
var
  Link: TNewStaticText;
  Page: TWinControl;
begin
  Page := WizardForm.ComponentsList.Parent;
  WizardForm.ComponentsList.Height := WizardForm.ComponentsList.Height - ScaleY(24);
  Link := AddLink(Page, 'About ModLoader (Nexus Mods)',
    WizardForm.ComponentsList.Top + WizardForm.ComponentsList.Height + ScaleY(8));
  Link.Left := WizardForm.ComponentsList.Left;
  Link.OnClick := @ModLoaderLinkClick;

  Link := AddLink(WizardForm.FinishedPage, 'About ModLoader (Nexus Mods)',
    WizardForm.FinishedPage.Height - ScaleY(30));
  Link.Left := WizardForm.FinishedLabel.Left;
  Link.OnClick := @ModLoaderLinkClick;

  DotNetLink := AddLink(WizardForm.FinishedPage, 'Download the .NET 6 Runtime',
    WizardForm.FinishedPage.Height - ScaleY(56));
  DotNetLink.Left := WizardForm.FinishedLabel.Left;
  DotNetLink.OnClick := @DotNetLinkClick;
  DotNetLink.Visible := False;
end;

{ The game is x64. Windows on Arm keeps the x64 runtime in its own folder. }
function HasDotNet: Boolean;
var
  Folder: String;
  Found: TFindRec;
begin
  Folder := ExpandConstant('{commonpf64}\dotnet');
  if IsArm64 then
    Folder := Folder + '\x64';
  Result := FindFirst(Folder + '\shared\Microsoft.NETCore.App\6.*', Found);
  if Result then
    FindClose(Found);
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Text: String;
begin
  if CurPageID <> wpFinished then
    exit;
  Text := 'Ballistics is installed. Start the game. The first start with MelonLoader can take a few minutes.';
  if TurnedOff then
    Text := Text + #13#10#13#10 + 'The mod is turned off. Turn it on in the Mods tab.';
  if not HasDotNet then
  begin
    Text := Text + #13#10#13#10 + 'One more step: MelonLoader needs the .NET 6 Runtime, which was not found. ' +
      'Download "x64" under ".NET Runtime 6" and run it.';
    DotNetLink.Visible := True;
  end;
  WizardForm.FinishedLabel.Caption := Text;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Settings: String;
begin
  if CurUninstallStep <> usPostUninstall then
    exit;
  Settings := ExpandConstant('{app}\UserData\Ballistics');
  if not DirExists(Settings) then
    exit;
  if SuppressibleMsgBox('Also delete the Ballistics settings in UserData\Ballistics?',
    mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
    DelTree(Settings, True, True, True);
end;
