; =====================================================================
;  dh2 Git — bộ cài add-in QUẢN TRỊ thư viện (upload, ghi đè, xoá family) cho Revit 2020+
;  GitHub Actions tự build (workflow "dh2 Git add-in"). Build tay: ISCC.exe dh2-git.iss
;  (cần stage\<năm>\Dh2.FamilyLibrary.dll và Newtonsoft.Json.dll)
;  Cài cho người dùng hiện tại, không cần quyền Administrator:
;     %AppData%\Autodesk\Revit\Addins\<năm>\Dh2FamilyLibrary.addin
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Git\Dh2.FamilyLibrary.dll, Newtonsoft.Json.dll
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
SetupIconFile=dh2.ico
UninstallDisplayIcon={app}\dh2.ico
UninstallDisplayName=dh2 Git (Revit add-in quản trị)
VersionInfoVersion={#AppVer}

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Cài đặt dh2 Git cho Revit
WelcomeLabel2=Add-in QUẢN TRỊ thư viện dh2: thêm tab dh2 Git trên ribbon để upload, ghi đè, xoá family trên web và xuất hàng loạt.%n%nNgười chỉ cần lấy family về dùng thì cài dh2 Library (dh2-Library-Setup.exe).%n%nHỗ trợ Revit 2020 trở lên. Không cần quyền Administrator. Đóng Revit trước khi cài.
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
#ifexist SourcePath + "stage\2020\Dh2.FamilyLibrary.dll"
Name: "r2020"; Description: "Revit 2020"; Types: auto
#endif
#ifexist SourcePath + "stage\2021\Dh2.FamilyLibrary.dll"
Name: "r2021"; Description: "Revit 2021"; Types: auto
#endif
#ifexist SourcePath + "stage\2022\Dh2.FamilyLibrary.dll"
Name: "r2022"; Description: "Revit 2022"; Types: auto
#endif
#ifexist SourcePath + "stage\2023\Dh2.FamilyLibrary.dll"
Name: "r2023"; Description: "Revit 2023"; Types: auto
#endif
#ifexist SourcePath + "stage\2024\Dh2.FamilyLibrary.dll"
Name: "r2024"; Description: "Revit 2024"; Types: auto
#endif
#ifexist SourcePath + "stage\2025\Dh2.FamilyLibrary.dll"
Name: "r2025"; Description: "Revit 2025"; Types: auto
#endif
#ifexist SourcePath + "stage\2026\Dh2.FamilyLibrary.dll"
Name: "r2026"; Description: "Revit 2026"; Types: auto
#endif
#ifexist SourcePath + "stage\2027\Dh2.FamilyLibrary.dll"
Name: "r2027"; Description: "Revit 2027"; Types: auto
#endif

[Files]
Source: "dh2.ico"; DestDir: "{app}"; Flags: ignoreversion
#ifexist SourcePath + "stage\2020\Dh2.FamilyLibrary.dll"
Source: "stage\2020\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Git"; Components: r2020; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020"; Components: r2020; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2021\Dh2.FamilyLibrary.dll"
Source: "stage\2021\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Git"; Components: r2021; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021"; Components: r2021; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2022\Dh2.FamilyLibrary.dll"
Source: "stage\2022\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Git"; Components: r2022; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022"; Components: r2022; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2023\Dh2.FamilyLibrary.dll"
Source: "stage\2023\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Git"; Components: r2023; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: r2023; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2024\Dh2.FamilyLibrary.dll"
Source: "stage\2024\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Git"; Components: r2024; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: r2024; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2025\Dh2.FamilyLibrary.dll"
Source: "stage\2025\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Git"; Components: r2025; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: r2025; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2026\Dh2.FamilyLibrary.dll"
Source: "stage\2026\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Git"; Components: r2026; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: r2026; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2027\Dh2.FamilyLibrary.dll"
Source: "stage\2027\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Git"; Components: r2027; Flags: ignoreversion
Source: "..\Dh2FamilyLibrary.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Components: r2027; Flags: ignoreversion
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

function RevitInstalled(V: String): Boolean;
begin
  Result := FileExists(ExpandConstant('{commonpf64}\Autodesk\Revit ' + V + '\Revit.exe'))
         or DirExists(ExpandConstant('{commonappdata}\Autodesk\Revit\Addins\' + V))
         or DirExists(ExpandConstant('{userappdata}\Autodesk\Revit\Autodesk Revit ' + V));
end;

function RevitRunning(): Boolean;
var
  Loc, Svc, Res: Variant;
begin
  Result := False;
  try
    Loc := CreateOleObject('WbemScripting.SWbemLocator');
    Svc := Loc.ConnectServer('.', 'root\CIMV2');
    Res := Svc.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''Revit.exe''');
    Result := Res.Count > 0;
  except
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  while RevitRunning() do
    case MsgBox('Revit đang mở. Add-in quản trị dh2 Git cần đóng Revit để thay file.' + #13#10 + 'Lưu công việc, đóng Revit rồi bấm Retry. (Bấm Ignore nếu máy chưa từng cài dh2 Git.)', mbError, MB_ABORTRETRYIGNORE) of
      IDABORT: begin Result := False; Exit; end;
      IDIGNORE: Exit;
    end;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  i: Integer;
  V: String;
  Any: Boolean;
begin
  if (CurPageID <> wpSelectComponents) or ChecksDone then Exit;
  ChecksDone := True;
  Any := False;
  for i := 0 to WizardForm.ComponentsList.Items.Count - 1 do
    if RevitInstalled(Copy(WizardForm.ComponentsList.ItemCaption[i], 7, 4)) then Any := True;
  for i := 0 to WizardForm.ComponentsList.Items.Count - 1 do
  begin
    V := Copy(WizardForm.ComponentsList.ItemCaption[i], 7, 4);
    if RevitInstalled(V) then
      WizardForm.ComponentsList.ItemSubItem[i] := 'có trên máy'
    else
      WizardForm.ComponentsList.ItemSubItem[i] := 'không thấy';
    if Any then WizardForm.ComponentsList.Checked[i] := RevitInstalled(V);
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
