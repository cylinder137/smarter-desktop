#define AppName "SmartDesktop"
#ifndef AppVersion
#define AppVersion "0.1.0"
#endif
#define PublishDir "..\artifacts\publish\win-x64"

[Setup]
AppId={{7B5AD3A2-5C13-4F86-9E3C-0C28C2280C06}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=SmartDesktop
DefaultDirName={localappdata}\Programs\SmartDesktop
DefaultGroupName=SmartDesktop
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
OutputDir=..\artifacts\installer
OutputBaseFilename=SmartDesktop-Setup-{#AppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\SmartDesktop.App.exe
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=SmartDesktop
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}.0
CloseApplications=yes
RestartApplications=no

; 本机 Inno Setup 6.7.3 未附带 ChineseSimplified.isl。按 8.2「不引入第三方依赖」约束，
; 不额外分发语言文件，改用内置 Default.isl，并在 [Messages] 覆盖向导常见文案为中文。
; 文件保存为 UTF-8 with BOM，Inno Setup 6.3+ 据此按 UTF-8 读取，避免 GBK 乱码。
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
SetupWindowTitle=安装 - %1
SetupLdrStartupMessage=即将安装 %1，是否继续？
ErrorTitle=错误
ExitSetupMessage=安装尚未完成。现在退出将不会安装本程序。%n%n以后可以重新运行安装程序完成安装。%n%n退出安装？
ButtonBack=< 上一步(&B)
ButtonNext=下一步(&N) >
ButtonInstall=安装(&I)
ButtonCancel=取消
ButtonFinish=完成(&F)
ButtonOK=确定
ButtonYes=是(&Y)
ButtonNo=否(&N)
ButtonBrowse=浏览(&B)...
ClickNext=单击“下一步”继续，或单击“取消”退出安装。
WelcomeLabel1=欢迎使用 [name] 安装向导
WelcomeLabel2=本向导将在你的计算机上安装 [name/ver]。%n%n建议先关闭其他所有应用程序再继续。
WizardSelectTasks=选择附加任务
SelectTasksLabel2=选择安装 [name] 时要执行的附加任务，然后单击“下一步”。
SelectDirLabel3=安装程序将把 [name] 安装到以下文件夹。
SelectDirBrowseLabel=要继续，请单击“下一步”。若要选择其他文件夹，请单击“浏览”。
WizardReady=准备安装
ReadyLabel1=安装程序已准备好在你的计算机上安装 [name]。
ReadyLabel2a=单击“安装”继续安装，或单击“上一步”复查或修改设置。
ReadyLabel2b=单击“安装”继续安装。
CannotContinue=安装程序无法继续，请单击“取消”退出。
WizardInstalling=正在安装
InstallingLabel=请稍候，安装程序正在你的计算机上安装 [name]。
SetupAborted=安装未完成。%n%n请修正问题后重新运行安装程序。
FinishedHeadingLabel=正在完成 [name] 安装向导
FinishedLabelNoIcons=安装程序已在你的计算机上安装 [name]。
FinishedLabel=安装程序已在你的计算机上安装 [name]。可通过已安装的快捷方式启动应用程序。
ConfirmUninstall=确定要完全删除 %1 及其所有组件吗？
UninstallStatusLabel=请稍候，正在从你的计算机中删除 %1。

[Tasks]
Name: "autostart"; Description: "开机自启"; GroupDescription: "安装选项:"; Flags: checkedonce
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "安装选项:"; Flags: checkedonce

[Files]
Source: "{#PublishDir}\SmartDesktop.App.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\SmartDesktop"; Filename: "{app}\SmartDesktop.App.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\SmartDesktop"; Filename: "{app}\SmartDesktop.App.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\SmartDesktop"; Filename: "{app}\SmartDesktop.App.exe"; Parameters: "--tray"; WorkingDir: "{app}"; Tasks: autostart

[Run]
Filename: "{app}\SmartDesktop.App.exe"; Description: "启动 SmartDesktop"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; 兜底清理程序运行时创建的自启项；仓库与本地数据绝不在此登记。
Type: files; Name: "{userstartup}\SmartDesktop.lnk"

[Code]
var
    RepositoryRoot: String;
    LocalDataDirectory: String;
    StartupShortcutPath: String;
    DeleteDataRequested: Boolean;
    DataPathWarning: String;

function ReadPathValue(const Report, WantedKey: String): String;
var
    Lines: TStringList;
    LineText: String;
    KeyText: String;
    SeparatorIndex: Integer;
    I: Integer;
begin
    Result := '';
    Lines := TStringList.Create();
    try
        Lines.Text := Report;
        for I := 0 to Lines.Count - 1 do
        begin
            LineText := Lines[I];
            if (Length(LineText) > 0) and (LineText[1] = #$FEFF) then
                Delete(LineText, 1, 1);
            SeparatorIndex := Pos('=', LineText);
            if SeparatorIndex <= 0 then
                Continue;
            KeyText := Copy(LineText, 1, SeparatorIndex - 1);
            if SameText(KeyText, WantedKey) then
            begin
                Result := Copy(LineText, SeparatorIndex + 1, MaxInt);
                Exit;
            end;
        end;
    finally
        Lines.Free();
    end;
end;

procedure LoadDataPaths();
var
    ExecutablePath: String;
    OutputPath: String;
    Report: String;
    RawReport: AnsiString;
    ExitCode: Integer;
    ExecStarted: Boolean;
begin
    RepositoryRoot := '';
    LocalDataDirectory := ExpandConstant('{localappdata}\SmartDesktop');
    StartupShortcutPath := ExpandConstant('{userstartup}\SmartDesktop.lnk');
    DataPathWarning := '';
    ExecutablePath := ExpandConstant('{app}\SmartDesktop.App.exe');
    OutputPath := ExpandConstant('{localappdata}\Temp\SmartDesktop-uninstall-data-paths.txt');

    if FileExists(OutputPath) then
        DeleteFile(OutputPath);

    if not FileExists(ExecutablePath) then
    begin
        DataPathWarning := '主程序文件不存在，未能读取仓库位置。';
        Log(DataPathWarning);
        DeleteFile(OutputPath);
        Exit;
    end;

    ExecStarted := Exec(
        ExecutablePath,
        '--print-data-paths --out "' + OutputPath + '"',
        ExtractFileDir(ExecutablePath),
        SW_HIDE,
        ewWaitUntilTerminated,
        ExitCode);
    if (not ExecStarted) or (ExitCode <> 0) then
    begin
        DataPathWarning := '读取数据位置失败（退出码 ' + IntToStr(ExitCode) + '）。';
        Log(DataPathWarning);
        DeleteFile(OutputPath);
        Exit;
    end;

    { --print-data-paths 按 UTF-8 with BOM 写文件；LoadStringFromFile 返回原始字节的 AnsiString，
      必须 Utf8Decode 后用 Unicode String 解析，否则中文仓库路径会按系统 ANSI 代码页变成乱码。 }
    if not LoadStringFromFile(OutputPath, RawReport) then
    begin
        DataPathWarning := '数据位置报告无法读取。';
        Log(DataPathWarning);
        DeleteFile(OutputPath);
        Exit;
    end;
    Report := Utf8Decode(RawReport);

    RepositoryRoot := ReadPathValue(Report, 'repositoryRoot');
    if ReadPathValue(Report, 'localDataDirectory') <> '' then
        LocalDataDirectory := ReadPathValue(Report, 'localDataDirectory');
    if ReadPathValue(Report, 'startupShortcut') <> '' then
        StartupShortcutPath := ReadPathValue(Report, 'startupShortcut');
    DeleteFile(OutputPath);
end;

function ConfirmDataChoice(): Boolean;
var
    Form: TSetupForm;
    Explanation: TLabel;
    RepositoryLabel: TLabel;
    LocalDataLabel: TLabel;
    WarningLabel: TLabel;
    DeleteCheck: TCheckBox;
    OkButton: TButton;
    CancelButton: TButton;
    RepositoryText: String;
begin
    RepositoryText := RepositoryRoot;
    if RepositoryText = '' then
        RepositoryText := '未记录（可能尚未完成初始化）';

    { 6.6.0 起 CreateCustomForm 必须 upfront 指定宽高，ClientWidth/ClientHeight 变为只读。 }
    Form := CreateCustomForm(560, 360, False, False);
    try
        Form.Caption := '卸载 SmartDesktop';

        Explanation := TLabel.Create(Form);
        Explanation.Parent := Form;
        Explanation.Left := 16;
        Explanation.Top := 16;
        Explanation.Width := 528;
        Explanation.Height := 56;
        Explanation.AutoSize := False;
        Explanation.WordWrap := True;
        Explanation.Caption :=
            '默认只删除程序、桌面快捷方式和开机自启项，不会删除你的桌面仓库或设置数据。' +
            '数据位置如下，卸载后可手动处理：';

        RepositoryLabel := TLabel.Create(Form);
        RepositoryLabel.Parent := Form;
        RepositoryLabel.Left := 16;
        RepositoryLabel.Top := 80;
        RepositoryLabel.Width := 528;
        RepositoryLabel.Height := 58;
        RepositoryLabel.AutoSize := False;
        RepositoryLabel.WordWrap := True;
        RepositoryLabel.Caption := '桌面仓库：' + RepositoryText;

        LocalDataLabel := TLabel.Create(Form);
        LocalDataLabel.Parent := Form;
        LocalDataLabel.Left := 16;
        LocalDataLabel.Top := 144;
        LocalDataLabel.Width := 528;
        LocalDataLabel.Height := 58;
        LocalDataLabel.AutoSize := False;
        LocalDataLabel.WordWrap := True;
        LocalDataLabel.Caption := '本地设置与日志：' + LocalDataDirectory;

        WarningLabel := TLabel.Create(Form);
        WarningLabel.Parent := Form;
        WarningLabel.Left := 16;
        WarningLabel.Top := 208;
        WarningLabel.Width := 528;
        WarningLabel.Height := 34;
        WarningLabel.AutoSize := False;
        WarningLabel.WordWrap := True;
        WarningLabel.Caption := DataPathWarning;

        DeleteCheck := TCheckBox.Create(Form);
        DeleteCheck.Parent := Form;
        DeleteCheck.Left := 16;
        DeleteCheck.Top := 250;
        DeleteCheck.Width := 528;
        DeleteCheck.Height := 40;
        DeleteCheck.Checked := False;
        DeleteCheck.Caption := '同时删除数据目录（仅勾选后执行，删除后不可恢复）';

        OkButton := TButton.Create(Form);
        OkButton.Parent := Form;
        OkButton.Left := 304;
        OkButton.Top := 312;
        OkButton.Width := 112;
        OkButton.Height := 32;
        OkButton.Caption := '继续卸载';
        OkButton.ModalResult := mrOk;
        OkButton.Default := True;

        CancelButton := TButton.Create(Form);
        CancelButton.Parent := Form;
        CancelButton.Left := 432;
        CancelButton.Top := 312;
        CancelButton.Width := 112;
        CancelButton.Height := 32;
        CancelButton.Caption := '取消';
        CancelButton.ModalResult := mrCancel;
        CancelButton.Cancel := True;

        Result := Form.ShowModal() = mrOk;
        if Result then
            DeleteDataRequested := DeleteCheck.Checked;
    finally
        Form.Free();
    end;
end;

function RunApplication(const Arguments: String; var ExitCode: Integer): Boolean;
var
    ExecutablePath: String;
begin
    ExecutablePath := ExpandConstant('{app}\SmartDesktop.App.exe');
    Result := Exec(
        ExecutablePath,
        Arguments,
        ExtractFileDir(ExecutablePath),
        SW_HIDE,
        ewWaitUntilTerminated,
        ExitCode);
    if not Result then
        Log('无法启动 ' + ExecutablePath + ' ' + Arguments);
end;

function StopRunningApplication(): Boolean;
var
    ExecutablePath: String;
    ExitCode: Integer;
    Response: Integer;
begin
    Result := False;
    ExecutablePath := ExpandConstant('{app}\SmartDesktop.App.exe');
    if not FileExists(ExecutablePath) then
    begin
        Result := True;
        Exit;
    end;

    while True do
    begin
        if RunApplication('--exit', ExitCode) and (ExitCode = 0) then
        begin
            Result := True;
            Exit;
        end;

        Response := MsgBox(
            'SmartDesktop 尚未退出。请先关闭主窗口和悬浮球，再选择“重试”。' + #13#10 +
            '选择“取消”将中止卸载，程序和数据不会被删除。',
            mbConfirmation,
            MB_RETRYCANCEL);
        if Response = IDCANCEL then
            Exit;
    end;
end;

function RestoreApplicationState(): Boolean;
var
    ExecutablePath: String;
    ExitCode: Integer;
begin
    Result := False;
    ExecutablePath := ExpandConstant('{app}\SmartDesktop.App.exe');

    if not FileExists(ExecutablePath) then
    begin
        Result := MsgBox(
            '主程序文件不存在，无法自动还原桌面路径。' + #13#10 +
            '仍要继续删除剩余程序文件吗？',
            mbConfirmation,
            MB_YESNO) = IDYES;
        Exit;
    end;

    if not RunApplication('--uninstall-restore', ExitCode) then
        ExitCode := -1;

    if ExitCode = 1 then
    begin
        MsgBox(
            '桌面路径还原失败，卸载已中止。' + #13#10 +
            '请先关闭可能占用桌面设置的程序，再重新运行卸载。',
            mbError,
            MB_OK);
        Exit;
    end;

    if ExitCode = 5 then
        MsgBox(
            '程序报告开机自启项清理失败。安装器将尝试直接删除该快捷方式。',
            mbError,
            MB_OK)
    else if (ExitCode <> 0) and (ExitCode <> 2) and (ExitCode <> 3) and (ExitCode <> 5) then
    begin
        MsgBox(
            '卸载还原命令执行失败（退出码 ' + IntToStr(ExitCode) + '），卸载已中止。',
            mbError,
            MB_OK);
        Exit;
    end;

    if (StartupShortcutPath <> '') and FileExists(StartupShortcutPath) then
        DeleteFile(StartupShortcutPath);

    if (StartupShortcutPath <> '') and FileExists(StartupShortcutPath) then
    begin
        MsgBox(
            '开机自启快捷方式仍未删除：' + StartupShortcutPath + #13#10 +
            '卸载已中止，请检查文件权限后重试。',
            mbError,
            MB_OK);
        Exit;
    end;

    Result := True;
end;

function IsSafeDeletionTarget(const Path: String): Boolean;
var
    NormalizedPath: String;
    Drive: String;
begin
    Result := False;
    NormalizedPath := RemoveBackslashUnlessRoot(Path);
    Drive := ExtractFileDrive(NormalizedPath);
    if Drive = '' then
        Exit;
    if Length(NormalizedPath) <= Length(Drive) + 1 then
        Exit;
    if SameText(NormalizedPath, RemoveBackslashUnlessRoot(ExpandConstant('{userprofile}'))) then
        Exit;
    if SameText(NormalizedPath, RemoveBackslashUnlessRoot(ExpandConstant('{localappdata}'))) then
        Exit;
    if SameText(NormalizedPath, RemoveBackslashUnlessRoot(ExpandConstant('{appdata}'))) then
        Exit;
    Result := True;
end;

function DeleteDirectoryTree(const Path: String): Boolean;
begin
    Result := True;
    if (Path = '') or (not DirExists(Path)) then
        Exit;
    if not IsSafeDeletionTarget(Path) then
    begin
        Result := False;
        Exit;
    end;

    Result := DelTree(Path, True, True, True);
    if DirExists(Path) then
        RemoveDir(Path);
    if DirExists(Path) then
        Result := False;
end;

procedure DeleteSelectedData();
var
    Failures: String;
begin
    if not DeleteDataRequested then
        Exit;

    Failures := '';
    if (RepositoryRoot <> '') and (not DeleteDirectoryTree(RepositoryRoot)) then
        Failures := Failures + '桌面仓库：' + RepositoryRoot + #13#10;
    if (LocalDataDirectory <> '') and (not DeleteDirectoryTree(LocalDataDirectory)) then
        Failures := Failures + '本地设置与日志：' + LocalDataDirectory + #13#10;

    if Failures <> '' then
        MsgBox(
            '以下数据目录未能完全删除，请手动检查：' + #13#10 + Failures,
            mbError,
            MB_OK);
end;

function InitializeUninstall(): Boolean;
begin
    Result := False;
    DeleteDataRequested := False;

    { 顺序由 E 轨进程契约约定：取路径 -> 等退出 -> 还原 -> 删程序 -> 可选删数据。 }
    LoadDataPaths();
    if not ConfirmDataChoice() then
        Exit;
    if not StopRunningApplication() then
        Exit;
    if not RestoreApplicationState() then
        Exit;

    Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
    if CurUninstallStep = usPostUninstall then
        DeleteSelectedData();
end;
