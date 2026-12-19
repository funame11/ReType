; ReType installer (Inno Setup 6). Build with scripts/build-installer.ps1
#define MyAppName "ReType"
#ifndef MyAppVersion
  ; placeholder - build-installer.ps1 overrides via /DMyAppVersion from the git tag.
  ; The #ifndef guard matters: an unconditional #define would clobber the /D value.
  #define MyAppVersion "0.0.0"
#endif
#define MyAppPublisher "makomo-oss"

[Setup]
AppId={{B4D9F1D6-3C5E-4A2B-9E7A-1C2D3E4F5A6B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppSupportURL=https://github.com/makomo-oss/ReType
DefaultDirName={userpf}\{#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=NOTICE.txt
OutputDir=..\dist
OutputBaseFilename=ReType-Setup-{#MyAppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\ReType.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Tasks]
Name: "autostart"; Description: "Windows の起動時に ReType を自動的に開始する"
Name: "contextmenu"; Description: "エクスプローラーの右クリックメニューに「ReType で変換」を追加する"
Name: "desktopicon"; Description: "デスクトップにショートカットを作成する"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion; Excludes: "*.pdb"

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\ReType.exe"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\ReType.exe"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
    ValueName: "ReType"; ValueData: """{app}\ReType.exe"""; Tasks: autostart; Flags: uninsdeletevalue

[Code]
// Explorer context menu: one "ReType で変換" entry per supported extension,
// converting to the category's default target via ReType.Cli (original kept).
// Written under HKCU\Software\Classes\SystemFileAssociations (per-user, no admin).

function ContextMenuTarget(Ext: string): string;
begin
  if (Ext = '.jpg') or (Ext = '.jpeg') or (Ext = '.jfif') or (Ext = '.png') or
     (Ext = '.webp') or (Ext = '.bmp') or (Ext = '.gif') or (Ext = '.tif') or
     (Ext = '.tiff') then
    Result := '.webp'
  else if (Ext = '.mp4') or (Ext = '.m4v') or (Ext = '.mkv') or (Ext = '.mov') or
          (Ext = '.webm') or (Ext = '.avi') or (Ext = '.ts') or (Ext = '.m2ts') or
          (Ext = '.mts') or (Ext = '.mpg') or (Ext = '.mpeg') or (Ext = '.wmv') or
          (Ext = '.flv') or (Ext = '.3gp') or (Ext = '.ogv') or (Ext = '.asf') or
          (Ext = '.f4v') or (Ext = '.3g2') or (Ext = '.nut') then
    Result := '.mp4'
  else if (Ext = '.mp3') or (Ext = '.wav') or (Ext = '.flac') or (Ext = '.m4a') or
          (Ext = '.aac') or (Ext = '.ogg') or (Ext = '.opus') or (Ext = '.wma') or
          (Ext = '.mka') or (Ext = '.ac3') or (Ext = '.aif') or (Ext = '.aiff') or
          (Ext = '.m4b') or (Ext = '.caf') or (Ext = '.au') or (Ext = '.oga') then
    Result := '.mp3'
  else if (Ext = '.md') or (Ext = '.markdown') or (Ext = '.mdown') or (Ext = '.mkd') or
          (Ext = '.mdwn') or (Ext = '.html') or (Ext = '.htm') or (Ext = '.txt') or
          (Ext = '.text') or (Ext = '.docx') or (Ext = '.odt') or (Ext = '.fodt') or
          (Ext = '.epub') or (Ext = '.pptx') or (Ext = '.rst') or (Ext = '.rtf') or
          (Ext = '.tex') or (Ext = '.latex') or (Ext = '.ipynb') or (Ext = '.asciidoc') or
          (Ext = '.adoc') or (Ext = '.dokuwiki') or (Ext = '.opml') or (Ext = '.textile') or
          (Ext = '.org') or (Ext = '.t2t') or (Ext = '.wiki') or (Ext = '.dj') or
          (Ext = '.typ') then
    Result := '.docx'
  else
    Result := '';
end;

function ContextMenuExts: array of string;
begin
  Result := ['.jpg', '.jpeg', '.jfif', '.png', '.webp', '.bmp', '.gif', '.tif', '.tiff',
             '.mp4', '.m4v', '.mkv', '.mov', '.webm', '.avi', '.ts', '.m2ts', '.mts',
             '.mpg', '.mpeg', '.wmv', '.flv', '.3gp', '.ogv', '.asf', '.f4v', '.3g2', '.nut',
             '.mp3', '.wav', '.flac', '.m4a', '.aac', '.ogg', '.opus', '.wma',
             '.mka', '.ac3', '.aif', '.aiff', '.m4b', '.caf', '.au', '.oga',
             '.md', '.markdown', '.mdown', '.mkd', '.mdwn', '.html', '.htm', '.txt', '.text',
             '.docx', '.odt', '.fodt', '.epub', '.pptx', '.rst', '.rtf', '.tex', '.latex', '.ipynb',
             '.asciidoc', '.adoc', '.dokuwiki', '.opml', '.textile', '.org', '.t2t', '.wiki', '.dj', '.typ'];
end;

procedure RegisterContextMenu;
var
  Exts: array of string;
  I: Integer;
  Ext, Target: string;
begin
  Exts := ContextMenuExts;
  for I := 0 to High(Exts) do
  begin
    Ext := Exts[I];
    Target := ContextMenuTarget(Ext);
    // Skip extensions whose default target is themselves (no real conversion).
    if (Target <> '') and (Target <> Ext) then
    begin
      RegWriteConst(HKCU, 'Software\Classes\SystemFileAssociations\' + Ext + '\shell\ReTypeConvert', '', 'sz',
        'ReType で変換 (' + Target + ' に)');
      RegWriteConst(HKCU, 'Software\Classes\SystemFileAssociations\' + Ext + '\shell\ReTypeConvert\command', '', 'sz',
        '"""' + ExpandConstant('{app}') + '\ReType.Cli.exe"" convert "%1" ' + Target);
    end;
  end;
end;

procedure UnregisterContextMenu;
var
  Exts: array of string;
  I: Integer;
begin
  Exts := ContextMenuExts;
  for I := 0 to High(Exts) do
    RegDeleteKeyAndSubkeys(HKCU, 'Software\Classes\SystemFileAssociations\' + Exts[I] + '\shell\ReTypeConvert');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssInstall) and WizardIsTaskSelected('contextmenu') then
    RegisterContextMenu
  else if CurStep = ssUninstall then
    UnregisterContextMenu;
end;

[Run]
Filename: "{app}\ReType.exe"; Description: "ReType を起動する"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM ReType.exe /F"; Flags: runhidden; RunOnceId: "KillReType"
