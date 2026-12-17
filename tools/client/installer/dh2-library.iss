; =====================================================================
;  dh2 Library — bộ cài add-in người dùng cho Revit 2020 trở lên (Inno Setup 6)
;  Build:  ISCC.exe dh2-library.iss            (cần stage\<năm>\Dh2.LibraryLoader.dll và Dh2.LibraryClient.dll)
;          build_installer.bat làm hết: build từng phiên bản Revit -> stage -> ISCC
;  Cài cho NGƯỜI DÙNG HIỆN TẠI, không cần quyền Administrator, KHÔNG CẦN TẮT REVIT:
;     %AppData%\Autodesk\Revit\Addins\<năm>\Dh2LibraryClient.addin
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Library\Dh2.LibraryLoader.dll       (Revit nạp; đang khoá thì giữ bản cũ)
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Library\core\Dh2.LibraryClient.dll (loader đọc vào bộ nhớ -> luôn ghi đè được)
; =====================================================================
#ifndef AppVer
  #define AppVer "1.0.0"
#endif

[Setup]
AppId={{5FCE7EF2-70C2-4049-A88B-D8AB7A8D180A}
AppName=dh2 Library (Revit add-in)
AppVersion={#AppVer}
AppVerName=dh2 Library {#AppVer}
AppPublisher=dh2
AppPublisherURL=https://dh2xd-git.github.io/dh2-family-library/
AppSupportURL=https://github.com/dh2xd-git/dh2-family-library
AppUpdatesURL=https://github.com/dh2xd-git/dh2-family-library/releases/tag/client
DefaultDirName={userappdata}\dh2\LibraryAddin
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=output
OutputBaseFilename=dh2-Library-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
SetupIconFile=dh2.ico
UninstallDisplayIcon={app}\dh2.ico
UninstallDisplayName=dh2 Library (Revit add-in)
VersionInfoVersion={#AppVer}
VersionInfoDescription=dh2 Library - add-in Revit lay family tu thu vien web

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Cài đặt dh2 Library cho Revit
WelcomeLabel2=Add-in thêm tab dh2 Library trên ribbon Revit: tìm family trong thư viện dh2, xem ảnh, chọn type rồi đặt thẳng vào dự án.%n%nHỗ trợ Revit 2020 trở lên. Không cần quyền Administrator và không cần tắt Revit: cài xong, Revit báo có bản mới, bấm Nạp lại là dùng luôn.
SelectComponentsLabel2=Chọn phiên bản Revit cần cài add-in. Các phiên bản tìm thấy trên máy đã được chọn sẵn.
FinishedHeadingLabel=Đã cài xong dh2 Library
FinishedLabelNoIcons=Mở Revit: tab dh2 Library nằm trên ribbon. Bấm Thư viện để bắt đầu.%n%nLần đầu mở Revit có thể hỏi về add-in chưa ký số: chọn Always Load.
ButtonNext=&Tiếp >
ButtonBack=< &Lùi
ButtonInstall=&Cài đặt
ButtonFinish=&Xong
ButtonCancel=Huỷ

[Types]
Name: "auto"; Description: "Phiên bản Revit trên máy"; Flags: iscustom

[Components]
#ifexist SourcePath + "stage\2020\Dh2.LibraryClient.dll"
Name: "r2020"; Description: "Revit 2020"; Types: auto
#endif
#ifexist SourcePath + "stage\2021\Dh2.LibraryClient.dll"
Name: "r2021"; Description: "Revit 2021"; Types: auto
#endif
#ifexist SourcePath + "stage\2022\Dh2.LibraryClient.dll"
Name: "r2022"; Description: "Revit 2022"; Types: auto
#endif
#ifexist SourcePath + "stage\2023\Dh2.LibraryClient.dll"
Name: "r2023"; Description: "Revit 2023"; Types: auto
#endif
#ifexist SourcePath + "stage\2024\Dh2.LibraryClient.dll"
Name: "r2024"; Description: "Revit 2024"; Types: auto
#endif
#ifexist SourcePath + "stage\2025\Dh2.LibraryClient.dll"
Name: "r2025"; Description: "Revit 2025"; Types: auto
#endif
#ifexist SourcePath + "stage\2026\Dh2.LibraryClient.dll"
Name: "r2026"; Description: "Revit 2026"; Types: auto
#endif
#ifexist SourcePath + "stage\2027\Dh2.LibraryClient.dll"
Name: "r2027"; Description: "Revit 2027"; Types: auto
#endif

[Files]
Source: "dh2.ico"; DestDir: "{app}"; Flags: ignoreversion
#ifexist SourcePath + "stage\2020\Dh2.LibraryClient.dll"
Source: "stage\2020\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Library\core"; Components: r2020; Flags: ignoreversion
Source: "stage\2020\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Library"; Components: r2020; Flags: ignoreversion; Check: LoaderWritable('2020')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020"; Components: r2020; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2021\Dh2.LibraryClient.dll"
Source: "stage\2021\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Library\core"; Components: r2021; Flags: ignoreversion
Source: "stage\2021\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Library"; Components: r2021; Flags: ignoreversion; Check: LoaderWritable('2021')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021"; Components: r2021; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2022\Dh2.LibraryClient.dll"
Source: "stage\2022\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Library\core"; Components: r2022; Flags: ignoreversion
Source: "stage\2022\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Library"; Components: r2022; Flags: ignoreversion; Check: LoaderWritable('2022')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022"; Components: r2022; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2023\Dh2.LibraryClient.dll"
Source: "stage\2023\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Library\core"; Components: r2023; Flags: ignoreversion
Source: "stage\2023\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Library"; Components: r2023; Flags: ignoreversion; Check: LoaderWritable('2023')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: r2023; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2024\Dh2.LibraryClient.dll"
Source: "stage\2024\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Library\core"; Components: r2024; Flags: ignoreversion
Source: "stage\2024\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Library"; Components: r2024; Flags: ignoreversion; Check: LoaderWritable('2024')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: r2024; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2025\Dh2.LibraryClient.dll"
Source: "stage\2025\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Library\core"; Components: r2025; Flags: ignoreversion
Source: "stage\2025\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Library"; Components: r2025; Flags: ignoreversion; Check: LoaderWritable('2025')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: r2025; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2026\Dh2.LibraryClient.dll"
Source: "stage\2026\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Library\core"; Components: r2026; Flags: ignoreversion
Source: "stage\2026\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Library"; Components: r2026; Flags: ignoreversion; Check: LoaderWritable('2026')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: r2026; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2027\Dh2.LibraryClient.dll"
Source: "stage\2027\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Library\core"; Components: r2027; Flags: ignoreversion
Source: "stage\2027\Dh2.LibraryLoader.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Library"; Components: r2027; Flags: ignoreversion; Check: LoaderWritable('2027')
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Components: r2027; Flags: ignoreversion
#endif

[InstallDelete]
; bản 1.0.x để DLL chính ngay trong dh2Library (Revit đang khoá thì bỏ qua)
#ifexist SourcePath + "stage\2020\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Library\Dh2.LibraryClient.dll"; Components: r2020
#endif
#ifexist SourcePath + "stage\2021\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Library\Dh2.LibraryClient.dll"; Components: r2021
#endif
#ifexist SourcePath + "stage\2022\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Library\Dh2.LibraryClient.dll"; Components: r2022
#endif
#ifexist SourcePath + "stage\2023\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Library\Dh2.LibraryClient.dll"; Components: r2023
#endif
#ifexist SourcePath + "stage\2024\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Library\Dh2.LibraryClient.dll"; Components: r2024
#endif
#ifexist SourcePath + "stage\2025\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Library\Dh2.LibraryClient.dll"; Components: r2025
#endif
#ifexist SourcePath + "stage\2026\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Library\Dh2.LibraryClient.dll"; Components: r2026
#endif
#ifexist SourcePath + "stage\2027\Dh2.LibraryClient.dll"
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Library\Dh2.LibraryClient.dll"; Components: r2027
#endif

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Library"
Type: filesandordirs; Name: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Library"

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
  Result := not IsLocked(AddinDir(V) + '\dh2Library\Dh2.LibraryLoader.dll');
end;

function InitializeSetup(): Boolean;
var
  V: Integer;
begin
  Result := True;
  RunningYears := FindRunningYears();
  HotYears := '';
  for V := 2020 to 2035 do
    if FileExists(AddinDir(IntToStr(V)) + '\dh2Library\Dh2.LibraryLoader.dll') then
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
      Msg := 'Mở Revit: tab dh2 Library nằm trên ribbon. Bấm Thư viện để bắt đầu.' + #13#10#13#10 + 'Lần đầu mở Revit có thể hỏi về add-in chưa ký số: chọn Always Load.'
    else
    begin
      Msg := '';
      if Hot <> '' then
        Msg := Msg + 'Quay lại Revit' + Hot + ': sẽ hiện thông báo "Đã cài dh2 Library". Bấm "Nạp lại ngay (Reload)" là dùng luôn, không cần tắt Revit.' + #13#10 + '(Lỡ bấm "Để sau" thì bản mới tự nạp khi bấm một nút trên tab dh2 Library.)' + #13#10#13#10;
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
