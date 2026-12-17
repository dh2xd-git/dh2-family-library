; =====================================================================
;  dh2 Library — bộ cài add-in người dùng cho Revit 2020 trở lên (Inno Setup 6)
;  Build:  ISCC.exe dh2-library.iss            (cần thư mục stage\<năm>\Dh2.LibraryClient.dll)
;          build_installer.bat làm hết: build từng phiên bản Revit -> stage -> ISCC
;  Cài cho NGƯỜI DÙNG HIỆN TẠI, không cần quyền Administrator:
;     %AppData%\Autodesk\Revit\Addins\<năm>\Dh2LibraryClient.addin
;     %AppData%\Autodesk\Revit\Addins\<năm>\dh2Library\Dh2.LibraryClient.dll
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
UninstallDisplayName=dh2 Library (Revit add-in)
VersionInfoVersion={#AppVer}
VersionInfoDescription=dh2 Library - add-in Revit lay family tu thu vien web

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Cài đặt dh2 Library cho Revit
WelcomeLabel2=Add-in thêm tab dh2 Library trên ribbon Revit: tìm family trong thư viện dh2, xem ảnh, chọn type rồi đặt thẳng vào dự án.%n%nHỗ trợ Revit 2020 trở lên. Không cần quyền Administrator.%n%nĐóng Revit trước khi cài.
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
#ifexist SourcePath + "stage\2020\Dh2.LibraryClient.dll"
Source: "stage\2020\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020\dh2Library"; Components: r2020; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2020"; Components: r2020; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2021\Dh2.LibraryClient.dll"
Source: "stage\2021\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021\dh2Library"; Components: r2021; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2021"; Components: r2021; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2022\Dh2.LibraryClient.dll"
Source: "stage\2022\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022\dh2Library"; Components: r2022; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2022"; Components: r2022; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2023\Dh2.LibraryClient.dll"
Source: "stage\2023\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\dh2Library"; Components: r2023; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: r2023; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2024\Dh2.LibraryClient.dll"
Source: "stage\2024\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\dh2Library"; Components: r2024; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: r2024; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2025\Dh2.LibraryClient.dll"
Source: "stage\2025\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\dh2Library"; Components: r2025; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: r2025; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2026\Dh2.LibraryClient.dll"
Source: "stage\2026\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\dh2Library"; Components: r2026; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: r2026; Flags: ignoreversion
#endif
#ifexist SourcePath + "stage\2027\Dh2.LibraryClient.dll"
Source: "stage\2027\Dh2.LibraryClient.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\dh2Library"; Components: r2027; Flags: ignoreversion
Source: "..\Dh2LibraryClient.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Components: r2027; Flags: ignoreversion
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
    case MsgBox('Revit đang mở. Lưu công việc và đóng Revit rồi bấm Retry.' + #13#10 + 'Bấm Ignore để vẫn cài (add-in có hiệu lực khi mở lại Revit).', mbError, MB_ABORTRETRYIGNORE) of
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
