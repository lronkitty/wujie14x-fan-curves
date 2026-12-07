[Setup]
AppId=Mechrevo14x.CurveGui
AppName=Wujie 14X Fan Curves
AppVersion={#BuildVersion}
AppPublisher=Mechrevo14x Community Project
DefaultDirName={localappdata}\Programs\Wujie 14X Fan Curves
DefaultGroupName=Wujie 14X Fan Curves
OutputDir={#OutputFolder}
OutputBaseFilename=Wujie14X-FanCurves-Setup-x64
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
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
Name: "trustcert"; Description: "Trust the project's self-signed code-signing certificate for this Windows user"; Flags: unchecked

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublicCertificate}"; DestName: "Mechrevo14x-CodeSigning.cer"; Flags: dontcopy

[Icons]
Name: "{group}\Wujie 14X Fan Curves"; Filename: "{app}\Mechrevo14x.CurveGui.exe"; WorkingDir: "{app}"

[Code]
const
  CertThumbprint = '{#CertThumbprint}';
  CertSHA256 = '{#CertSHA256}';
  CertFilename = 'Mechrevo14x-CodeSigning.cer';
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupValue = 'Mechrevo14x.CurveGui';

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
  if (Step <> ssPostInstall) or WizardSilent or not WizardIsTaskSelected('trustcert') then Exit;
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
  Exe := ExpandConstant('{app}\Mechrevo14x.CurveGui.exe');
  if RegQueryStringValue(HKCU, StartupKey, StartupValue, Command) and
    ((CompareText(Command, '"' + Exe + '" --autostart') = 0) or
     (CompareText(Command, Exe + ' --autostart') = 0)) then
    RegDeleteValue(HKCU, StartupKey, StartupValue);

  if FileExists(TrustMarker) then
  begin
    if not HasUserCertificate or (CertUtil('-delstore Root ' + CertThumbprint) and not HasUserCertificate) then
      DeleteFile(TrustMarker)
    else
      Log('Could not remove the current user certificate ' + CertThumbprint);
  end;
end;
