[Setup]
AppId=Mechrevo14x.CurveGui
AppName=Wujie 14X Fan Curves
AppVersion={#BuildVersion}
AppPublisher=Mechrevo14x Community Project
DefaultDirName={commonpf64}\Wujie 14X Fan Curves
UsePreviousAppDir=no
DisableDirPage=yes
DefaultGroupName=Wujie 14X Fan Curves
OutputDir={#OutputFolder}
OutputBaseFilename=Wujie14X-FanCurves-Setup-x64
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
SetupIconFile={#Payload}\_internal\wujie-fan.ico
UninstallDisplayIcon={app}\Mechrevo14x.CurveGui.exe
CloseApplicationsFilter=Mechrevo14x.CurveGui.exe
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "loginresume"; Description: "Restore and reapply my last verified curve at Windows sign-in"
Name: "trustcert"; Description: "Trust the project's self-signed code-signing certificate for this Windows user"; Flags: unchecked

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublicCertificate}"; DestName: "Mechrevo14x-CodeSigning.cer"; Flags: dontcopy

[Dirs]
Name: "{app}\state"; Flags: uninsneveruninstall

[Icons]
Name: "{userprograms}\Wujie 14X Fan Curves\Wujie 14X Fan Curves"; Filename: "{app}\Mechrevo14x.CurveGui.exe"; WorkingDir: "{app}"

[Code]
const
  CertThumbprint = '{#CertThumbprint}';
  CertSHA256 = '{#CertSHA256}';
  CertFilename = 'Mechrevo14x-CodeSigning.cer';
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupValue = 'Mechrevo14x.CurveGui';

function GetFileAttributes(const Filename: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function IsRedirected(const Path: String): Boolean;
var
  Attributes: LongWord;
begin
  Attributes := GetFileAttributes(Path);
  Result := (Attributes <> $FFFFFFFF) and ((Attributes and $400) <> 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{commonpf64}\Wujie 14X Fan Curves')) <> 0 then
    Result := 'The administrator login task requires the default protected Program Files folder.'
  else if IsRedirected(ExpandConstant('{app}')) or IsRedirected(ExpandConstant('{app}\backend')) or
          IsRedirected(ExpandConstant('{app}\_internal')) or IsRedirected(ExpandConstant('{app}\state')) then
    Result := 'The application install folder is redirected.';
end;

function ConfigureLogin(const Command: String): Boolean;
var
  ExitCode: Integer;
begin
  Result := Exec(ExpandConstant('{app}\Mechrevo14x.Login.exe'), Command,
    ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ExitCode) and (ExitCode = 0);
end;

function CertUtil(const Parameters: String): Boolean;
var
  ExitCode: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\certutil.exe'), '-user ' + Parameters,
    '', SW_HIDE, ewWaitUntilTerminated, ExitCode) and (ExitCode = 0);
end;

function TrustMarker: String;
begin
  Result := ExpandConstant('{app}\cert-trust-' + CertThumbprint + '.installed');
end;

function HasUserCertificate: Boolean;
begin
  Result := RegKeyExists(HKCU, 'Software\Microsoft\SystemCertificates\Root\Certificates\' + CertThumbprint);
end;

procedure CurStepChanged(Step: TSetupStep);
var
  Certificate: String;
begin
  if Step <> ssPostInstall then Exit;
  if WizardIsTaskSelected('loginresume') then
  begin
    if not ConfigureLogin('login-enable') then
      SuppressibleMsgBox('The application was installed, but the administrator login task could not be registered for the signed-in account.',
        mbError, MB_OK, IDOK);
  end;
  if WizardSilent or not WizardIsTaskSelected('trustcert') then Exit;
  if HasUserCertificate then Exit;
  if MsgBox('Trust this self-signed code-signing certificate in your Windows user account?' + #13#10 +
      'Subject: Mechrevo14x Curve GUI Code Signing' + #13#10 +
      'SHA-256 fingerprint: ' + CertSHA256, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES then Exit;
  ExtractTemporaryFile(CertFilename);
  Certificate := ExpandConstant('{tmp}\' + CertFilename);
  if CompareText(GetSHA256OfFile(Certificate), CertSHA256) <> 0 then
    RaiseException('The embedded certificate fingerprint does not match. No certificate was imported.');
  if not CertUtil('-addstore Root "' + Certificate + '"') or not HasUserCertificate then
  begin
    MsgBox('Windows did not confirm certificate import. The application was installed.', mbInformation, MB_OK);
    Exit;
  end;
  if not SaveStringToFile(TrustMarker, CertThumbprint, False) then
  begin
    CertUtil('-delstore Root ' + CertThumbprint);
    MsgBox('Could not record the certificate import. Check the current user certificate store.', mbError, MB_OK);
  end;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command: String;
  Exe: String;
begin
  if Step <> usUninstall then Exit;
  if not ConfigureLogin('login-remove-all') then
    RaiseException('The administrator login task could not be removed. The application files were preserved.');
  Exe := ExpandConstant('{app}\Mechrevo14x.CurveGui.exe');
  if RegQueryStringValue(HKCU, StartupKey, StartupValue, Command) and
    ((CompareText(Command, '"' + Exe + '" --autostart') = 0) or
     (CompareText(Command, Exe + ' --autostart') = 0) or
     (CompareText(Command, '"' + Exe + '" --autostart --resume-curve') = 0) or
     (CompareText(Command, Exe + ' --autostart --resume-curve') = 0)) then
    RegDeleteValue(HKCU, StartupKey, StartupValue);

  if FileExists(TrustMarker) then
  begin
    if not HasUserCertificate or (CertUtil('-delstore Root ' + CertThumbprint) and not HasUserCertificate) then
      DeleteFile(TrustMarker)
    else
      Log('Could not remove the current user certificate ' + CertThumbprint);
  end;
end;
