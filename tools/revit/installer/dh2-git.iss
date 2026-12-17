; =====================================================================
;  dh2 Git — bộ cài add-in QUẢN TRỊ thư viện (upload, ghi đè, xoá family) cho Revit 2020+
;  GitHub Actions tự build (workflow "dh2 Git add-in"). Build tay: ISCC.exe dh2-git.iss
;  (cần stage\<năm>\Dh2.GitLoader.dll và stage\<năm>\core\*.dll)
;  Cài cho người dùng hiện tại, không cần quyền Administrator, KHÔNG CẦN TẮT REVIT:
;     %AppData%\Autodesk\Revit\Addins\<năm>\Dh2FamilyLibrary.addin
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Git\Dh2.GitLoader.dll                  (Revit nạp; đang khoá thì giữ bản cũ)
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Git\core\Dh2.FamilyLibrary.dll, Newtonsoft.Json.dll (đọc vào bộ nhớ)
; =====================================================================
#ifndef AppVer
  #define AppVer "1.1.0"
#endif

[Setup]
AppId={{9B1C2E54-6A0F-4D3B-9E1A-7C55D2F0A3B1}
AppName=dh2 Git (Revit add-in quản trị)
AppVersion={#AppVer}
AppVerName=dh2 Git {#AppVer}
AppPublisher=dh2
AppPublisherURL=https://dh2xd-git.github.io/dh2-family-library/
AppUpdatesURL=https://github.com/dh2xd-git/dh2-family-library/releases/tag/git-addin
DefaultDirName={userappdata}\dh2\GitAddin
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=output
OutputBaseFilename=dh2-Git-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
SetupIconFile=dh2.ico
UninstallDisplayIcon={app}\dh2.ico
UninstallDisplayName=dh2 Git (Revit add-in quản trị)
VersionInfoVersion={#AppVer}

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Cài đặt dh2 Git cho Revit
WelcomeLabel2=Add-in QUẢN TRỊ thư viện dh2: thêm tab dh2 Git trên ribbon để upload, ghi đè, xoá family trên web và xuất hàng loạt.%n%nNgười chỉ cần lấy family về dùng thì cài dh2 Library (dh2-Library-Setup.exe).%n%nHỗ trợ Revit 2020 trở lên. Không cần quyền Administrator và không cần tắt Revit: cài xong, Revit báo có bản mới, bấm Nạp lại là dùng luôn.
SelectComponentsLabel2=Chọn phiên bản Revit cần cài. Các phiên bản tìm thấy trên máy đã được chọn sẵn.
FinishedHeadingLabel=Đã cài xong dh2 Git
FinishedLabelNoIcons=Mở Revit: tab dh2 Git nằm trên ribbon. Lần đầu upload cần dán GitHub token (xem README).%n%nNếu Revit hỏi về add-in chưa ký số: chọn Always Load.
ButtonNext=&Tiếp >
ButtonBack=< &Lùi
ButtonInstall=&Cài đặt
ButtonFinish=&Xong
ButtonCancel=Huỷ

[Types]
Name: "auto"; Description: "Phiên bản Revit trên máy"; Flags: iscustom

[Components]
#ifexist SourcePath + "stage\2020\Dh2.GitLoader.dll"
Name: "r2020"; Description: "Revit 2020"; Types: auto
#endif
#ifexist SourcePath + "stage\2021\Dh2.GitLoader.dll"
Name: "r2021"; Description: "Revit 2021"; Types: auto
#endif
#ifexist SourcePath + "stage\2022\Dh2.GitLoader.dll"
Name: "r2022"; Description: "Revit 2022"; Types: auto
#endif
#ifexist SourcePath + "stage\2023\Dh2.GitLoader.dll"
Name: "r2023"; Description: "Revit 2023"; Types: auto
#endif
#ifexist SourcePath + "stage\2024\Dh2.GitLoader.dll"
Name: "r2024"; Description: "Revit 2024"; Types: auto
#endif
#ifexist SourcePath + "stage\2025\Dh2.GitLoader.dll"
Name: "r2025"; Description: "Revit 2025"; Types: auto
#endif
#ifexist SourcePath + "stage\2026\Dh2.GitLoader.dll"
Name: "r2026"; Description: "Revit 2026"; Types: auto
#endif
#ifexist SourcePath + "stage\2027\Dh2.GitLoader.dll"
Name: "r2027"; Description: "Revit 2027"; Types: auto
#endif

[Files]
Source: "dh2.ico"; DestDir: "{app}"; Flags: ignoreversion
#ifexist SourcePath + "stage\2020\Dh2.GitLoader.dll"
Source: "stage\2020\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git\core"; Components: r2020; Flags: ignoreversion
Source: "stage\2020\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git"; Components: r2020; Flags: ignoreversion; Check: LoaderWritable('2020')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020"; Components: r2020; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2021\Dh2.GitLoader.dll"
Source: "stage\2021\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git\core"; Components: r2021; Flags: ignoreversion
Source: "stage\2021\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git"; Components: r2021; Flags: ignoreversion; Check: LoaderWritable('2021')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021"; Components: r2021; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2022\Dh2.GitLoader.dll"
Source: "stage\2022\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git\core"; Components: r2022; Flags: ignoreversion
Source: "stage\2022\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git"; Components: r2022; Flags: ignoreversion; Check: LoaderWritable('2022')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022"; Components: r2022; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2023\Dh2.GitLoader.dll"
Source: "stage\2023\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git\core"; Components: r2023; Flags: ignoreversion
Source: "stage\2023\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git"; Components: r2023; Flags: ignoreversion; Check: LoaderWritable('2023')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: r2023; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2024\Dh2.GitLoader.dll"
Source: "stage\2024\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git\core"; Components: r2024; Flags: ignoreversion
Source: "stage\2024\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git"; Components: r2024; Flags: ignoreversion; Check: LoaderWritable('2024')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: r2024; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2025\Dh2.GitLoader.dll"
Source: "stage\2025\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git\core"; Components: r2025; Flags: ignoreversion
Source: "stage\2025\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git"; Components: r2025; Flags: ignoreversion; Check: LoaderWritable('2025')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: r2025; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2026\Dh2.GitLoader.dll"
Source: "stage\2026\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git\core"; Components: r2026; Flags: ignoreversion
Source: "stage\2026\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git"; Components: r2026; Flags: ignoreversion; Check: LoaderWritable('2026')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: r2026; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2027\Dh2.GitLoader.dll"
Source: "stage\2027\core\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git\core"; Components: r2027; Flags: ignoreversion
Source: "stage\2027\Dh2.GitLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git"; Components: r2027; Flags: ignoreversion; Check: LoaderWritable('2027')
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Components: r2027; Flags: ignoreversion
#endif

[InstallDelete]
; bản 1.x để DLL ngay trong dh2Git (Revit đang khoá thì bỏ qua)
#ifexist SourcePath + "stage\2020\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2020
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git\Newtonsoft.Json.dll"; Components: r2020
#endif
#ifexist SourcePath + "stage\2021\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2021
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git\Newtonsoft.Json.dll"; Components: r2021
#endif
#ifexist SourcePath + "stage\2022\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2022
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git\Newtonsoft.Json.dll"; Components: r2022
#endif
#ifexist SourcePath + "stage\2023\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2023
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git\Newtonsoft.Json.dll"; Components: r2023
#endif
#ifexist SourcePath + "stage\2024\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2024
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git\Newtonsoft.Json.dll"; Components: r2024
#endif
#ifexist SourcePath + "stage\2025\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2025
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git\Newtonsoft.Json.dll"; Components: r2025
#endif
#ifexist SourcePath + "stage\2026\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2026
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git\Newtonsoft.Json.dll"; Components: r2026
#endif
#ifexist SourcePath + "stage\2027\Dh2.GitLoader.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git\Dh2.FamilyLibrary.dll"; Components: r2027
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git\Newtonsoft.Json.dll"; Components: r2027
#endif

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git"

[Code]
var
  ChecksDone: Boolean;
  RunningYears: String;   { các năm Revit đang mở, vd "2024 2026 " }
  HotYears: String;       { đã có loader trước khi cài -> nạp lại ngay được }

function AddinDir(V: String): String;
begin
  Result := ExpandConstant('{userappdata}\Autodesk\Revit\Addins\' + V);
end;

function RevitInstalled(V: String): Boolean;
begin
  Result := FileExists(ExpandConstant('{commonpf64}\Autodesk\Revit ' + V + '\Revit.exe'))
         or DirExists(ExpandConstant('{commonappdata}\Autodesk\Revit\Addins\' + V))
         or DirExists(ExpandConstant('{userappdata}\Autodesk\Revit\Autodesk Revit ' + V));
end;

{ Năm của các Revit đang chạy, lấy từ đường dẫn Revit.exe }
function FindRunningYears(): String;
var
  Loc, Svc, Res, P: Variant;
  i, k: Integer;
  Path: String;
begin
  Result := '';
  try
    Loc := CreateOleObject('WbemScripting.SWbemLocator');
    Svc := Loc.ConnectServer('.', 'root\CIMV2');
    Res := Svc.ExecQuery('SELECT ExecutablePath FROM Win32_Process WHERE Name = ''Revit.exe''');
    for i := 0 to Res.Count - 1 do
    begin
      P := Res.ItemIndex(i);
      Path := '';
      try
        Path := P.ExecutablePath;
      except
      end;
      k := Pos('Revit 20', Path);
      if k > 0 then Result := Result + Copy(Path, k + 6, 4) + ' '
      else Result := Result + '? ';
    end;
  except
  end;
end;

function IsLocked(F: String): Boolean;
var
  S: TFileStream;
begin
  Result := False;
  if not FileExists(F) then Exit;
  try
    S := TFileStream.Create(F, fmOpenReadWrite or fmShareDenyNone);
    S.Free;
  except
    Result := True;
  end;
end;

{ Loader đang được Revit dùng thì giữ nguyên (loader hầu như không đổi); phần chính vẫn được cập nhật }
function LoaderWritable(V: String): Boolean;
begin
  Result := not IsLocked(AddinDir(V) + '\dh2Git\Dh2.GitLoader.dll');
end;

function InitializeSetup(): Boolean;
var
  V: Integer;
begin
  Result := True;
  RunningYears := FindRunningYears();
  HotYears := '';
  for V := 2020 to 2035 do
    if FileExists(AddinDir(IntToStr(V)) + '\dh2Git\Dh2.GitLoader.dll') then
      HotYears := HotYears + IntToStr(V) + ' ';
end;

procedure CurPageChanged(CurPageID: Integer);
var
  i: Integer;
  V, Hot, First, Msg: String;
  Any: Boolean;
begin
  if (CurPageID = wpSelectComponents) and not ChecksDone then
  begin
    ChecksDone := True;
    Any := False;
    for i := 0 to WizardForm.ComponentsList.Items.Count - 1 do
      if RevitInstalled(Copy(WizardForm.ComponentsList.ItemCaption[i], 7, 4)) then Any := True;
    for i := 0 to WizardForm.ComponentsList.Items.Count - 1 do
    begin
      V := Copy(WizardForm.ComponentsList.ItemCaption[i], 7, 4);
      if Pos(V, RunningYears) > 0 then
        WizardForm.ComponentsList.ItemSubItem[i] := 'đang mở'
      else if RevitInstalled(V) then
        WizardForm.ComponentsList.ItemSubItem[i] := 'có trên máy'
      else
        WizardForm.ComponentsList.ItemSubItem[i] := 'không thấy';
      if Any then WizardForm.ComponentsList.Checked[i] := RevitInstalled(V);
    end;
  end;

  if CurPageID = wpFinished then
  begin
    Hot := '';
    First := '';
    for i := 2020 to 2035 do
    begin
      V := IntToStr(i);
      if WizardIsComponentSelected('r' + V) and ((Pos(V, RunningYears) > 0) or (Pos('?', RunningYears) > 0)) then
      begin
        if Pos(V, HotYears) > 0 then Hot := Hot + ' ' + V else First := First + ' ' + V;
      end;
    end;
    if (Hot = '') and (First = '') then
      Msg := 'Mở Revit: tab dh2 Git nằm trên ribbon. Bấm Thư viện để bắt đầu.' + #13#10#13#10 + 'Lần đầu mở Revit có thể hỏi về add-in chưa ký số: chọn Always Load.'
    else
    begin
      Msg := '';
      if Hot <> '' then
        Msg := Msg + 'Quay lại Revit' + Hot + ': sẽ hiện thông báo "Đã cài dh2 Git". Bấm "Nạp lại ngay (Reload)" là dùng luôn, không cần tắt Revit.' + #13#10 + '(Lỡ bấm "Để sau" thì bản mới tự nạp khi bấm một nút trên tab dh2 Git.)' + #13#10#13#10;
      if First <> '' then
        Msg := Msg + 'Revit' + First + ' đang mở nhưng chưa có bộ nạp mới: riêng lần cài này cần mở lại Revit một lần. Từ lần cập nhật sau, cài lúc Revit đang mở vẫn dùng được ngay.';
    end;
    WizardForm.FinishedLabel.Caption := Msg;
    WizardForm.AdjustLabelHeight(WizardForm.FinishedLabel);
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectComponents) and (WizardSelectedComponents(False) = '') then
  begin
    MsgBox('Chọn ít nhất một phiên bản Revit.', mbInformation, MB_OK);
    Result := False;
  end;
end;

