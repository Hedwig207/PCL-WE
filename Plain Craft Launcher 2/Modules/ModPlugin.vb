Imports System.IO
Imports System.Windows

''' <summary>
''' 插件的当前状态。
''' </summary>
Public Enum PluginStatus
    ''' <summary>
    ''' 已正常加载并运行。
    ''' </summary>
    Loaded = 0
    ''' <summary>
    ''' 加载或初始化时出错。
    ''' </summary>
    Failed = 1
    ''' <summary>
    ''' 被用户在插件管理页面禁用。
    ''' </summary>
    Disabled = 2
End Enum

''' <summary>
''' 插件可以监听的钩子。
''' </summary>
Public Enum PluginHook
    ''' <summary>
    ''' 启动器界面加载完成。EventArgs.Data 为 Nothing。
    ''' </summary>
    AppReady = 0
    ''' <summary>
    ''' 页面切换完成。EventArgs.Data 为 FormMain.PageType，EventArgs.SubType 为子页面编号。
    ''' </summary>
    PageChanged = 1
    ''' <summary>
    ''' 即将启动游戏。EventArgs.Data 为版本名。
    ''' </summary>
    GameLaunch = 2
    ''' <summary>
    ''' 启动器正在退出。EventArgs.Data 为 Nothing。
    ''' </summary>
    Shutdown = 3
    ''' <summary>
    ''' 游戏窗口已出现并进入运行状态。EventArgs.Data 为版本名。
    ''' </summary>
    GameStarted = 4
    ''' <summary>
    ''' 游戏进程已退出（正常关闭或崩溃）。EventArgs.Data 为版本名。
    ''' </summary>
    GameStopped = 5
    ''' <summary>
    ''' 游戏已崩溃。EventArgs.Data 为版本名。
    ''' </summary>
    GameCrashed = 6
    ''' <summary>
    ''' 当前选择的版本发生变化。EventArgs.Data 为新的版本名，没有选中版本时为 Nothing。
    ''' </summary>
    VersionChanged = 7
End Enum

''' <summary>
''' 插件日志等级。使用该枚举可以让插件无需引用启动器内部程序集。
''' </summary>
Public Enum PluginLogLevel
    Trace = 0
    Info = 1
    Warn = 2
    [Error] = 3
End Enum

''' <summary>
''' 插件钩子事件参数。
''' </summary>
Public Class PluginEventArgs
    ''' <summary>
    ''' 触发的钩子。
    ''' </summary>
    Public ReadOnly Property Hook As PluginHook
    ''' <summary>
    ''' 附带数据。PageChanged 时为 FormMain.PageType，GameLaunch 时为版本名，其余为 Nothing。
    ''' </summary>
    Public ReadOnly Property Data As Object
    ''' <summary>
    ''' 当前右侧页面。仅 PageChanged 时有效。
    ''' </summary>
    Public ReadOnly Property Page As MyPageRight
    ''' <summary>
    ''' 当前子页面编号。仅 PageChanged 时有效，其余为 -1。
    ''' </summary>
    Public ReadOnly Property SubType As Integer
    Public Sub New(Hook As PluginHook, Optional Data As Object = Nothing, Optional Page As MyPageRight = Nothing, Optional SubType As Integer = -1)
        Me.Hook = Hook
        Me.Data = Data
        Me.Page = Page
        Me.SubType = SubType
    End Sub
End Class

''' <summary>
''' 插件注册的页面信息。
''' </summary>
Public Class PluginPageInfo
    ''' <summary>
    ''' 完整的页面 ID，格式为「插件名.页面 ID」。
    ''' </summary>
    Public Property Id As String
    ''' <summary>
    ''' 页面标题，会显示在标题栏中。
    ''' </summary>
    Public Property Title As String
    ''' <summary>
    ''' 创建页面实例的方法。仅在首次进入该页面时调用。
    ''' </summary>
    Public Property Factory As Func(Of MyPageRight)
    ''' <summary>
    ''' 页面 XAML 文件的完整路径。与 Factory 二选一。
    ''' </summary>
    Public Property XamlFile As String
    ''' <summary>
    ''' 页面中负责「返回顶部」的滚动控件名称。
    ''' </summary>
    Public Property Scroll As String
    ''' <summary>
    ''' 已创建的页面实例。
    ''' </summary>
    Public Property Instance As MyPageRight
    ''' <summary>
    ''' 注册该页面的插件。
    ''' </summary>
    Public Property Plugin As PluginInfo
End Class

''' <summary>
''' 一个已扫描到的插件的信息。
''' </summary>
Public Class PluginInfo
    Public Property Name As String
    Public Property Version As String
    Public Property Author As String
    Public Property Description As String
    ''' <summary>
    ''' 插件包（.wclp）的完整路径。
    ''' </summary>
    Public Property PackageFile As String
    ''' <summary>
    ''' 插件包的文件名（含扩展名），同时作为插件配置的存储键。
    ''' </summary>
    Public Property FileName As String
    ''' <summary>
    ''' 插件包解压后的只读资源文件夹。
    ''' </summary>
    Public Property Folder As String
    ''' <summary>
    ''' 插件专属的持久数据文件夹，可自由读写。
    ''' </summary>
    Public Property DataFolder As String
    ''' <summary>
    ''' 插件包中的清单内容。
    ''' </summary>
    Public Property Manifest As PluginManifest
    ''' <summary>
    ''' 插件脚本的运行时。没有脚本时为 Nothing。
    ''' </summary>
    Public Property Script As PluginScriptRuntime
    ''' <summary>
    ''' 插件 Lua 脚本的运行时。没有 Lua 脚本时为 Nothing。
    ''' </summary>
    Public Property Lua As LuaPluginRuntime
    Public Property Context As PluginContext
    Public Property Status As PluginStatus = PluginStatus.Loaded
    ''' <summary>
    ''' 加载失败时的错误信息。
    ''' </summary>
    Public Property ErrorMessage As String
    ''' <summary>
    ''' 该插件注册的页面 ID 列表。
    ''' </summary>
    Public Property Pages As New List(Of String)

    ''' <summary>
    ''' 插件是否带有可用的脚本。
    ''' </summary>
    Public ReadOnly Property HasScript As Boolean
        Get
            Return Script IsNot Nothing AndAlso Script.IsAvailable
        End Get
    End Property

    ''' <summary>
    ''' 插件是否带有可用的 Lua 脚本。
    ''' </summary>
    Public ReadOnly Property HasLua As Boolean
        Get
            Return Lua IsNot Nothing AndAlso Lua.IsAvailable
        End Get
    End Property

    ''' <summary>
    ''' 插件类型，用于在管理页面中显示。
    ''' </summary>
    Public ReadOnly Property TypeText As String
        Get
            If Manifest Is Nothing Then Return ""
            If HasLua AndAlso HasScript Then Return "混合脚本插件"
            If HasLua Then Return "Lua 脚本插件"
            If HasScript Then Return "脚本插件"
            If Manifest.Hooks.Count > 0 Then Return "声明式插件"
            Return "页面插件"
        End Get
    End Property

    Public ReadOnly Property StatusText As String
        Get
            Select Case Status
                Case PluginStatus.Loaded
                    Return "已加载"
                Case PluginStatus.Disabled
                    Return "已禁用"
                Case Else
                    Return "加载失败"
            End Select
        End Get
    End Property
End Class

''' <summary>
''' 提供给插件的版本信息快照。只包含只读字段，插件无法通过它改动启动器内部状态。
''' </summary>
Public Class PluginVersionInfo
    ''' <summary>
    ''' 版本文件夹名称，也是启动时使用的版本名。
    ''' </summary>
    Public Property Name As String
    ''' <summary>
    ''' 版本种类，例如 Original、Forge、Fabric、OptiFine、Error。
    ''' </summary>
    Public Property State As String
    ''' <summary>
    ''' 对应的原版版本号，例如 1.20.1。
    ''' </summary>
    Public Property VanillaName As String
    ''' <summary>
    ''' 显示的版本描述文本。
    ''' </summary>
    Public Property Info As String
    ''' <summary>
    ''' 版本图标的名称。
    ''' </summary>
    Public Property Logo As String
    ''' <summary>
    ''' 版本文件夹路径，以 \ 结尾。
    ''' </summary>
    Public Property PathVersion As String
    ''' <summary>
    ''' 应用版本隔离后该版本使用的 Minecraft 根文件夹，以 \ 结尾。
    ''' </summary>
    Public Property PathIndie As String
    ''' <summary>
    ''' 依赖的版本名，没有依赖时为空字符串。
    ''' </summary>
    Public Property InheritName As String
    ''' <summary>
    ''' 版本发布时间，格式为 yyyy-MM-dd HH:mm:ss，无法获取时为空字符串。
    ''' </summary>
    Public Property ReleaseTime As String
    ''' <summary>
    ''' 该版本是否可以安装 Mod。
    ''' </summary>
    Public Property Modable As Boolean
    ''' <summary>
    ''' 是否为收藏的版本。
    ''' </summary>
    Public Property IsStar As Boolean
End Class

''' <summary>
''' 提供给插件的上下文，是插件与启动器交互的唯一入口。
''' </summary>
Public Class PluginContext

    Friend Property Info As PluginInfo

    Public ReadOnly Property PluginName As String
        Get
            Return If(Info?.Name, "未知插件")
        End Get
    End Property
    Public ReadOnly Property PluginVersion As String
        Get
            Return If(Info?.Version, "")
        End Get
    End Property
    ''' <summary>
    ''' 该插件专属的持久数据文件夹，可用于存放配置与素材。访问时会自动创建。
    ''' </summary>
    Public ReadOnly Property PluginFolder As String
        Get
            Dim Folder As String = If(Info?.DataFolder, "")
            If Not String.IsNullOrWhiteSpace(Folder) Then DirectoryUtils.Create(Folder)
            Return Folder
        End Get
    End Property
    ''' <summary>
    ''' 插件包解压后的只读资源文件夹。
    ''' </summary>
    Public ReadOnly Property ResourceFolder As String
        Get
            Return If(Info?.Folder, "")
        End Get
    End Property

    Friend Sub New(Info As PluginInfo)
        Me.Info = Info
    End Sub

#Region "提示与日志"

    ''' <summary>
    ''' 在启动器底部弹出提示。
    ''' </summary>
    Public Sub Hint(Text As String, Optional Type As HintType = HintType.Blue)
        ModMain.Hint(Text, Type, Log:=False)
    End Sub
    ''' <summary>
    ''' 写入启动器日志。
    ''' </summary>
    Public Sub Log(Text As String, Optional Level As PluginLogLevel = PluginLogLevel.Info)
        Dim Target As LogLevel
        Select Case Level
            Case PluginLogLevel.Trace
                Target = LogLevel.Trace
            Case PluginLogLevel.Warn
                Target = LogLevel.Warn
            Case PluginLogLevel.Error
                Target = LogLevel.Error
            Case Else
                Target = LogLevel.Info
        End Select
        Logger.Log($"[插件 {PluginName}] {Text}", Target)
    End Sub
    ''' <summary>
    ''' 写入启动器错误日志。插件出错不会打断用户操作，因此只记录日志并给出轻量提示。
    ''' </summary>
    Public Sub LogError(ex As Exception, Text As String)
        Logger.Error(ex, $"[插件 {PluginName}] {Text}", LogBehavior.Toast)
    End Sub
    ''' <summary>
    ''' 弹出一个带「确定」按钮的对话框，始终等待用户点击后返回。
    ''' </summary>
    Public Function MsgBox(Text As String, Optional Title As String = Nothing) As Integer
        Dim Show As Func(Of Integer) = Function() MyMsgBox(Text, Title, ForceWait:=True)
        If RunInUi() Then Return Show()
        Return RunInUiWait(Show)
    End Function
    ''' <summary>
    ''' 弹出一个带「确定」与「取消」按钮的对话框，返回 1 表示确定、2 表示取消。
    ''' </summary>
    Public Function MsgBoxConfirm(Text As String, Optional Title As String = Nothing) As Integer
        Dim Show As Func(Of Integer) = Function() MyMsgBox(Text, Title, "确定", "取消")
        If RunInUi() Then Return Show()
        Return RunInUiWait(Show)
    End Function

#End Region

#Region "页面扩展"

    ''' <summary>
    ''' 注册一个可以被导航到的页面。返回该页面的完整 ID，可用于后续的 Navigate 调用。
    ''' 页面实例只在首次进入时创建一次，之后的切换会复用同一个实例。
    ''' </summary>
    ''' <param name="Id">页面 ID，只需在本插件内唯一。</param>
    ''' <param name="Title">页面标题，会显示在启动器标题栏中。</param>
    ''' <param name="Factory">创建页面实例的方法。</param>
    Public Function RegisterPage(Id As String, Title As String, Factory As Func(Of MyPageRight)) As String
        Return ModPlugin.RegisterPage(Info, Id, Title, Factory, Nothing, Nothing)
    End Function
    ''' <summary>
    ''' 注册一个由 XAML 文件描述的页面。返回该页面的完整 ID。
    ''' </summary>
    ''' <param name="Id">页面 ID，只需在本插件内唯一。</param>
    ''' <param name="Title">页面标题，会显示在启动器标题栏中。</param>
    ''' <param name="XamlFile">相对于插件资源文件夹的 XAML 路径。</param>
    Public Function RegisterXamlPage(Id As String, Title As String, XamlFile As String) As String
        Dim FullPath As String = If(Path.IsPathRooted(XamlFile), XamlFile, Path.Combine(ResourceFolder, XamlFile.Replace("/"c, "\"c)))
        Return ModPlugin.RegisterPage(Info, Id, Title, Nothing, FullPath, Nothing)
    End Function
    ''' <summary>
    ''' 切换到本插件或其他插件注册的页面。
    ''' </summary>
    Public Sub Navigate(PageId As String)
        ModPlugin.Navigate(PageId)
    End Sub

#End Region

#Region "钩子"

    ''' <summary>
    ''' 监听某个钩子。同一个插件可以多次监听同一个钩子，处理时会依次调用。
    ''' </summary>
    Public Sub RegisterHook(Hook As PluginHook, Handler As Action(Of PluginEventArgs))
        ModPlugin.RegisterHook(Info, Hook, Handler)
    End Sub

#End Region

#Region "配置"

    ''' <summary>
    ''' 读取本插件专属的字符串配置项。
    ''' </summary>
    Public Function GetSetting(Key As String, Optional DefaultValue As String = "") As String
        Return ModPlugin.GetPluginSetting(Info, Key, DefaultValue)
    End Function
    ''' <summary>
    ''' 写入本插件专属的字符串配置项，会立即保存到磁盘。
    ''' </summary>
    Public Sub SetSetting(Key As String, Value As String)
        ModPlugin.SetPluginSetting(Info, Key, Value)
    End Sub

#End Region

#Region "版本信息"

    ''' <summary>
    ''' 已加载的全部版本的只读信息快照。
    ''' </summary>
    Public Function GetVersions() As List(Of PluginVersionInfo)
        Dim Result As New List(Of PluginVersionInfo)
        For Each Pair In McInstanceList
            For Each Instance In Pair.Value
                If Instance Is Nothing Then Continue For
                Result.Add(ToVersionInfo(Instance))
            Next
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 按版本名获取单个版本的信息。找不到时返回 Nothing。
    ''' </summary>
    Public Function GetVersionInfo(Name As String) As PluginVersionInfo
        If String.IsNullOrWhiteSpace(Name) Then Return Nothing
        For Each Pair In McInstanceList
            For Each Instance In Pair.Value
                If Instance Is Nothing Then Continue For
                If String.Equals(Instance.Name, Name, StringComparison.OrdinalIgnoreCase) Then Return ToVersionInfo(Instance)
            Next
        Next
        Return Nothing
    End Function

    ''' <summary>
    ''' 当前选中版本的名称。没有选中版本时为空字符串。
    ''' </summary>
    Public ReadOnly Property SelectedVersion As String
        Get
            Return If(McInstanceSelected Is Nothing, "", McInstanceSelected.Name)
        End Get
    End Property

    ''' <summary>
    ''' 把内部版本对象转换成只读快照。任何字段读取失败都只影响该字段，不会中断整个转换。
    ''' </summary>
    Private Shared Function ToVersionInfo(Instance As McInstance) As PluginVersionInfo
        Dim Result As New PluginVersionInfo With {.Name = If(Instance.Name, "")}
        Try
            Result.State = Instance.State.ToString()
        Catch ex As Exception
            Result.State = ""
        End Try
        Try
            Result.Info = If(Instance.Info, "")
            Result.Logo = If(Instance.Logo, "")
            Result.PathVersion = If(Instance.PathVersion, "")
            Result.IsStar = Instance.IsStar
        Catch ex As Exception
            Logger.Warn(ex, "读取版本基础信息失败")
        End Try
        Try
            Result.PathIndie = If(Instance.PathIndie, "")
        Catch ex As Exception
            Logger.Warn(ex, "读取版本隔离路径失败")
        End Try
        Try
            Result.Modable = Instance.Modable
        Catch ex As Exception
            Logger.Warn(ex, "读取版本 Mod 兼容性失败")
        End Try
        Try
            Result.VanillaName = If(Instance.Version?.VanillaName, "")
            Result.ReleaseTime = If(Instance.ReleaseTime = Date.MinValue, "", Instance.ReleaseTime.ToString("yyyy-MM-dd HH:mm:ss"))
        Catch ex As Exception
            Logger.Warn(ex, "读取版本号失败")
        End Try
        Try
            Result.InheritName = If(Instance.InheritName, "")
        Catch ex As Exception
            Logger.Warn(ex, "读取版本依赖失败")
        End Try
        Return Result
    End Function

#End Region

#Region "启动器设置"

    ''' <summary>
    ''' 读取一个启动器全局设置项。加密设置项与版本独立设置项无法读取，此时返回默认值。
    ''' </summary>
    Public Function GetLauncherSetting(Key As String, Optional DefaultValue As String = "") As String
        If String.IsNullOrWhiteSpace(Key) Then Return DefaultValue
        Try
            Dim Entry As Settings.Setting = Nothing
            If Settings.Entries.TryGetValue(Key, Entry) AndAlso Entry.Source = Settings.Sources.Instance Then Return DefaultValue
            Dim Value As Object = Settings.GetSafe(Key)
            If Value Is Nothing Then Return DefaultValue
            Return LuaSafeText(Value)
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 读取启动器设置失败：{Key}")
            Return DefaultValue
        End Try
    End Function

    ''' <summary>
    ''' 写入一个启动器全局设置项，值会按设置项原本的类型自动转换。加密设置项无法写入。
    ''' 写入成功返回 True，设置项不存在或类型无法转换时返回 False。
    ''' </summary>
    Public Function SetLauncherSetting(Key As String, Value As String) As Boolean
        If String.IsNullOrWhiteSpace(Key) Then Return False
        Try
            Settings.SetSafe(Key, ConvertSettingValue(Key, Value))
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 写入启动器设置失败：{Key}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 判断某个启动器全局设置项是否存在且插件可以读写。加密设置项对插件视为不存在。
    ''' </summary>
    Public Function HasLauncherSetting(Key As String) As Boolean
        If String.IsNullOrWhiteSpace(Key) Then Return False
        Try
            Dim Entry As Settings.Setting = Nothing
            Return Settings.Entries.TryGetValue(Key, Entry) AndAlso Not Entry.Encrypted
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 查询启动器设置失败：{Key}")
            Return False
        End Try
    End Function

    Private Shared Function LuaSafeText(Value As Object) As String
        If Value Is Nothing Then Return ""
        If TypeOf Value Is Boolean Then Return If(DirectCast(Value, Boolean), "true", "false")
        If LuaUtils.IsNumber(Value) Then Return LuaUtils.ToDisplayString(Value)
        Return Value.ToString()
    End Function

    ''' <summary>
    ''' 把插件传入的字符串转换成设置项原本的类型，避免写入后启动器读取时类型不符。
    ''' 加密设置项、注册表设置项与版本独立设置项都拒绝写入，插件只能修改普通全局设置。
    ''' </summary>
    Private Shared Function ConvertSettingValue(Key As String, Value As String) As Object
        Dim Entry As Settings.Setting = Nothing
        If Not Settings.Entries.TryGetValue(Key, Entry) Then Throw New KeyNotFoundException("未找到设置项：" & Key)
        If Entry.Encrypted Then Throw New InvalidOperationException("禁止写入加密设置项：" & Key)
        If Entry.Source <> Settings.Sources.Normal Then Throw New InvalidOperationException("只能写入普通全局设置项：" & Key)
        Dim Raw As String = If(Value, "").Trim()
        If Entry.Type Is Nothing OrElse Entry.Type Is GetType(String) Then Return Value
        If Entry.Type Is GetType(Boolean) Then
            Select Case Raw.ToLowerInvariant()
                Case "1", "true", "yes", "on"
                    Return True
                Case Else
                    Return False
            End Select
        End If
        If Raw.Length = 0 Then Return Convert.ChangeType(0, Entry.Type, Globalization.CultureInfo.InvariantCulture)
        Return Convert.ChangeType(Raw, Entry.Type, Globalization.CultureInfo.InvariantCulture)
    End Function

#End Region

#Region "文件系统"

    ''' <summary>
    ''' 把相对路径解析为插件数据文件夹内的绝对路径。路径越出插件文件夹时抛出异常。
    ''' </summary>
    Public Function GetPluginPath(RelativePath As String) As String
        Dim Base As String = PluginFolder
        If String.IsNullOrWhiteSpace(Base) Then Throw New Exception("插件数据文件夹不可用")
        '比较时必须带结尾分隔符，否则 ..\同前缀目录 会绕过前缀检查
        Dim Root As String = Path.GetFullPath(Base).TrimEnd("\"c) & "\"c
        If String.IsNullOrWhiteSpace(RelativePath) Then Return Root.TrimEnd("\"c)
        Dim Full As String = Path.GetFullPath(Path.Combine(Root, RelativePath.Replace("/"c, "\"c)))
        If Not Full.StartsWith(Root, StringComparison.OrdinalIgnoreCase) Then
            Throw New Exception("路径超出插件数据文件夹：" & RelativePath)
        End If
        Return Full
    End Function

    ''' <summary>
    ''' 判断插件数据文件夹内是否存在指定文件。
    ''' </summary>
    Public Function FileExists(RelativePath As String) As Boolean
        Try
            Return File.Exists(GetPluginPath(RelativePath))
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 判断文件存在失败：{RelativePath}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 读取插件数据文件夹内的文本文件。文件不存在或过大时返回 Nothing。
    ''' </summary>
    Public Function ReadTextFile(RelativePath As String) As String
        Try
            Dim Full As String = GetPluginPath(RelativePath)
            If Not File.Exists(Full) Then Return Nothing
            If New FileInfo(Full).Length > 4194304 Then
                Throw New Exception("文件超过 4 MB，拒绝读取：" & RelativePath)
            End If
            Return File.ReadAllText(Full, Text.Encoding.UTF8)
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 读取文件失败：{RelativePath}")
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' 把文本写入插件数据文件夹内的文件，必要时自动创建上级文件夹。成功返回 True。
    ''' </summary>
    Public Function WriteTextFile(RelativePath As String, Content As String) As Boolean
        Try
            Dim Full As String = GetPluginPath(RelativePath)
            DirectoryUtils.Create(Path.GetDirectoryName(Full))
            FileUtils.WriteAtomic(Full, If(Content, ""))
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 写入文件失败：{RelativePath}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 删除插件数据文件夹内的文件。文件不存在时返回 False。
    ''' </summary>
    Public Function DeleteFile(RelativePath As String) As Boolean
        Try
            Dim Full As String = GetPluginPath(RelativePath)
            If Not File.Exists(Full) Then Return False
            File.Delete(Full)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 删除文件失败：{RelativePath}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 列出插件数据文件夹内某个子文件夹下的文件名，返回相对于该子文件夹的名称。
    ''' </summary>
    Public Function ListFiles(Optional RelativePath As String = "") As String()
        Try
            Dim Full As String = GetPluginPath(RelativePath)
            If Not Directory.Exists(Full) Then Return New String() {}
            Return Directory.GetFiles(Full).Select(Function(f) Path.GetFileName(f)).ToArray()
        Catch ex As Exception
            Logger.Warn(ex, $"[插件 {PluginName}] 列出文件失败：{RelativePath}")
            Return New String() {}
        End Try
    End Function

#End Region

#Region "启动器状态"

    ''' <summary>
    ''' 当前是否有正在运行的 Minecraft。
    ''' </summary>
    Public ReadOnly Property IsGameRunning As Boolean
        Get
            Return HasRunningMinecraft
        End Get
    End Property
    ''' <summary>
    ''' 当前游戏状态：loading、running、crashed、ended、canceled，没有游戏时为 none。
    ''' </summary>
    Public ReadOnly Property GameState As String
        Get
            If McLaunchWatcher Is Nothing Then Return "none"
            Return LCase(McLaunchWatcher.State.ToString())
        End Get
    End Property
    ''' <summary>
    ''' 启动器当前的版本号。
    ''' </summary>
    Public ReadOnly Property LauncherVersion As String
        Get
            Return VersionDisplay
        End Get
    End Property
    ''' <summary>
    ''' 当前主页面的编号，对应 FormMain.PageType。主窗口尚未创建时为 -1。
    ''' </summary>
    Public ReadOnly Property CurrentPageId As Integer
        Get
            If FrmMain Is Nothing Then Return -1
            Return CInt(FrmMain.PageCurrent.Page)
        End Get
    End Property
    ''' <summary>
    ''' 当前子页面的编号。主页面没有子页面时为 0，主窗口尚未创建或页面尚未切换过时为 -1。
    ''' 该属性的真实取值会创建侧栏控件，只能在 UI 线程读取，因此非 UI 线程访问时返回最近一次页面切换的缓存值，
    ''' 避免在持有插件锁时阻塞等待 UI 线程，与 UI 线程上的钩子回调互相锁死。
    ''' </summary>
    Public ReadOnly Property CurrentSubPageId As Integer
        Get
            If FrmMain Is Nothing Then Return -1
            If Not RunInUi() Then Return ModPlugin.CachedSubPageId
            Return CInt(FrmMain.PageCurrentSub)
        End Get
    End Property

#End Region

    ''' <summary>
    ''' 启动器主窗口。可以直接往其中添加控件，但应避免破坏原有布局。
    ''' </summary>
    Public ReadOnly Property MainWindow As Window
        Get
            Return FrmMain
        End Get
    End Property
    ''' <summary>
    ''' 当前显示在右侧的页面。
    ''' </summary>
    Public ReadOnly Property CurrentPage As MyPageRight
        Get
            Return FrmMain?.PageRight
        End Get
    End Property
    ''' <summary>
    ''' 在 UI 线程中执行一个操作。
    ''' </summary>
    Public Sub RunOnUi(Action As Action)
        RunInUi(Action)
    End Sub
    ''' <summary>
    ''' 在后台线程中执行一个操作。
    ''' </summary>
    Public Sub RunOnNewThread(Action As Action, Optional Name As String = Nothing)
        RunInNewThread(Action, Name)
    End Sub

End Class

''' <summary>
''' 插件系统的核心实现。
''' 插件包（.wclp）放在插件文件夹中，启动器启动时扫描并加载，无需修改主程序。
''' 插件包是一个 ZIP 文件，可以只包含声明式的 plugin.json，也可以附带 XAML 页面与 VB 脚本。
''' </summary>
Public Class ModPlugin

    ''' <summary>
    ''' 插件文件夹，位于启动器数据目录中，不随 exe 更新而丢失。
    ''' </summary>
    Public Shared ReadOnly Property Folder As String
        Get
            Return Paths.AppDataThenName & "Plugins\"
        End Get
    End Property
    ''' <summary>
    ''' 插件包解压后的存放文件夹。
    ''' </summary>
    Public Shared ReadOnly Property UnpackedFolder As String
        Get
            Return Folder & "Unpacked\"
        End Get
    End Property
    ''' <summary>
    ''' 插件持久数据的存放文件夹。
    ''' </summary>
    Public Shared ReadOnly Property DataFolder As String
        Get
            Return Folder & "Data\"
        End Get
    End Property
    Private Shared ReadOnly Property ConfigFile As String
        Get
            Return Folder & "Config.json"
        End Get
    End Property

    ''' <summary>
    ''' 已扫描到的所有插件，包括已禁用与加载失败的插件。
    ''' </summary>
    Public Shared ReadOnly Plugins As New List(Of PluginInfo)
    ''' <summary>
    ''' 已注册的页面，键为「插件名.页面 ID」。
    ''' </summary>
    Public Shared ReadOnly PageRegistry As New Dictionary(Of String, PluginPageInfo)(StringComparer.OrdinalIgnoreCase)

    Private Shared ReadOnly Hooks As New Dictionary(Of PluginHook, List(Of HookEntry))
    Private Class HookEntry
        Public Plugin As PluginInfo
        Public Handler As Action(Of PluginEventArgs)
    End Class

    '最近一次页面切换的主页面与子页面编号，只在 UI 线程写入，供非 UI 线程的插件查询使用
    Private Shared _CachedPageId As Integer = -1
    Private Shared _CachedSubPageId As Integer = -1
    ''' <summary>
    ''' 最近一次页面切换的主页面编号。尚未切换过任何页面时为 -1。
    ''' </summary>
    Friend Shared ReadOnly Property CachedPageId As Integer
        Get
            Return _CachedPageId
        End Get
    End Property
    ''' <summary>
    ''' 最近一次页面切换的子页面编号。尚未切换过任何页面时为 -1。
    ''' </summary>
    Friend Shared ReadOnly Property CachedSubPageId As Integer
        Get
            Return _CachedSubPageId
        End Get
    End Property

    ''' <summary>
    ''' 插件内部出错不应弹出要求反馈的弹窗，统一记录为轻量提示。
    ''' </summary>
    Private Shared Sub LogPluginError(ex As Exception, Message As String)
        Logger.Error(ex, Message, LogBehavior.Toast)
    End Sub

    Private Shared Config As New JObject()
    Private Shared IsLoaded As Boolean = False

#Region "加载与卸载"

    ''' <summary>
    ''' 扫描并加载插件文件夹中的所有插件。重复调用不会重复加载。
    ''' </summary>
    Public Shared Sub LoadAll()
        If IsLoaded Then Return
        IsLoaded = True
        Try
            DirectoryUtils.Create(Folder)
            DirectoryUtils.Create(UnpackedFolder)
            DirectoryUtils.Create(DataFolder)
            LoadConfig()
        Catch ex As Exception
            LogPluginError(ex, "初始化插件系统失败")
            Return
        End Try
        Dim Files As List(Of String)
        Try
            Files = DirectoryUtils.EnumerateFiles(Folder).Where(Function(f) PathUtils.GetExtension(f).ToLowerInvariant() = "wclp").OrderBy(Function(f) f).ToList()
        Catch ex As Exception
            LogPluginError(ex, "枚举插件文件失败")
            Return
        End Try
        If Files.Count = 0 Then
            Logger.Info($"未找到任何插件（插件文件夹：{Folder}）")
            Return
        End If
        For Each File In Files
            Try
                LoadPackage(File)
            Catch ex As Exception
                LogPluginError(ex, $"加载插件失败：{PathUtils.GetLastPart(File)}")
            End Try
        Next
        Dim LoadedCount As Integer = Plugins.Where(Function(p) p.Status = PluginStatus.Loaded).Count()
        Dim DisabledCount As Integer = Plugins.Where(Function(p) p.Status = PluginStatus.Disabled).Count()
        Dim FailedCount As Integer = Plugins.Where(Function(p) p.Status = PluginStatus.Failed).Count()
        Logger.Info($"插件扫描完成：共 {Plugins.Count} 个，成功 {LoadedCount} 个，禁用 {DisabledCount} 个，失败 {FailedCount} 个")
        Dim FailedPlugins = Plugins.Where(Function(p) p.Status = PluginStatus.Failed).ToList()
        If FailedPlugins.Any() Then
            Hint($"有 {FailedPlugins.Count} 个插件加载失败，详见日志或插件管理页面", HintType.Red)
        End If
    End Sub

    ''' <summary>
    ''' 卸载所有已加载的插件，并重新扫描插件文件夹。
    ''' </summary>
    Public Shared Sub Rescan()
        UnloadAll()
        Plugins.Clear()
        PageRegistry.Clear()
        Hooks.Clear()
        IsLoaded = False
        LoadAll()
    End Sub

    ''' <summary>
    ''' 卸载所有已加载的插件。
    ''' </summary>
    Public Shared Sub UnloadAll()
        For Each Info In Plugins.ToList()
            If Info.Status = PluginStatus.Loaded Then DeactivatePlugin(Info)
        Next
        Hooks.Clear()
        PageRegistry.Clear()
        IsLoaded = False
    End Sub

    Private Shared Sub LoadPackage(PackageFile As String)
        Dim Info As New PluginInfo With {.PackageFile = PackageFile, .FileName = PathUtils.GetLastPart(PackageFile)}
        Dim Manifest As PluginManifest
        Try
            Manifest = PluginPackage.ReadManifest(PackageFile)
        Catch ex As Exception
            Info.Name = PathUtils.GetFileNameWithoutExtension(Info.FileName)
            Info.Status = PluginStatus.Failed
            Info.ErrorMessage = ex.Message
            Plugins.Add(Info)
            LogPluginError(ex, $"读取插件包失败：{Info.FileName}")
            Return
        End Try
        If Manifest Is Nothing Then Return '不是有效的插件包，直接忽略
        Info.Manifest = Manifest
        Info.Name = If(String.IsNullOrWhiteSpace(Manifest.Name), PathUtils.GetFileNameWithoutExtension(Info.FileName), Manifest.Name)
        Info.Version = If(Manifest.Version, "")
        Info.Author = If(Manifest.Author, "")
        Info.Description = If(Manifest.Description, "")
        Dim SafeName As String = GetSafeFolderName(PathUtils.GetFileNameWithoutExtension(Info.FileName))
        Info.Folder = UnpackedFolder & SafeName & "\"
        Info.DataFolder = DataFolder & SafeName & "\"
        Info.Context = New PluginContext(Info)
        Plugins.Add(Info)
        If IsDisabled(Info.FileName) Then
            Info.Status = PluginStatus.Disabled
            Logger.Info($"插件已禁用，跳过加载：{Info.Name}")
            Return
        End If
        Try
            ActivatePlugin(Info)
            Info.Status = PluginStatus.Loaded
            Info.ErrorMessage = Nothing
            Logger.Info($"插件已加载：{Info.Name} {Info.Version}（作者 {Info.Author}，{Info.TypeText}）")
        Catch ex As Exception
            Info.Status = PluginStatus.Failed
            Info.ErrorMessage = If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
            LogPluginError(ex, $"插件加载失败：{Info.Name}")
        End Try
    End Sub

    ''' <summary>
    ''' 解压插件包并注册其中的页面、钩子与脚本。
    ''' </summary>
    Private Shared Sub ActivatePlugin(Info As PluginInfo)
        PluginPackage.ExtractPackage(Info.PackageFile, Info.Folder)
        DirectoryUtils.Create(Info.DataFolder)
        Dim Manifest As PluginManifest = Info.Manifest
        Dim LuaFile As String = If(Manifest.Lua, "")
        If String.IsNullOrWhiteSpace(LuaFile) AndAlso Not String.IsNullOrWhiteSpace(Manifest.Script) AndAlso
           Manifest.Script.Trim().ToLowerInvariant().EndsWith(".lua") Then LuaFile = Manifest.Script
        If Not String.IsNullOrWhiteSpace(LuaFile) Then
            Dim LuaPath As String = Path.Combine(Info.Folder, LuaFile.Replace("/"c, "\"c))
            If Not File.Exists(LuaPath) Then Throw New Exception($"Lua 脚本文件不存在：{LuaFile}")
            Info.Lua = LuaPluginRuntime.Compile(LuaPath, Info.Context)
            If Not Info.Lua.IsAvailable Then Throw New Exception($"Lua 脚本加载失败：{vbCrLf}{Info.Lua.ErrorMessage}")
        End If
        If Not String.IsNullOrWhiteSpace(Manifest.Script) AndAlso Not Manifest.Script.Trim().ToLowerInvariant().EndsWith(".lua") Then
            Dim ScriptFile As String = Path.Combine(Info.Folder, Manifest.Script.Replace("/"c, "\"c))
            Dim Source As String = FileUtils.TryReadAsString(ScriptFile)
            If String.IsNullOrWhiteSpace(Source) Then Throw New Exception($"脚本文件为空或不存在：{Manifest.Script}")
            Info.Script = PluginScriptRuntime.Compile(Source)
            If Not Info.Script.IsAvailable Then Throw New Exception($"脚本编译失败：{vbCrLf}{Info.Script.ErrorMessage}")
            Info.Script.SetContext(Info.Context)
        End If
        RegisterManifestPages(Info)
        RegisterPluginHooks(Info)
        If Info.Script IsNot Nothing Then
            Try
                Info.Script.InvokeOnLoad()
            Catch ex As Exception
                Throw New Exception($"脚本 OnLoad 执行失败：{If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)}", ex)
            End Try
        End If
        If Info.Lua IsNot Nothing Then
            Try
                Info.Lua.InvokeOnLoad()
            Catch ex As Exception
                Throw New Exception($"Lua 脚本 OnLoad 执行失败：{If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)}", ex)
            End Try
        End If
    End Sub

    ''' <summary>
    ''' 停止插件脚本并释放其注册的内容。
    ''' </summary>
    Private Shared Sub DeactivatePlugin(Info As PluginInfo)
        If Info.Script IsNot Nothing AndAlso Info.Script.IsAvailable Then
            Try
                Info.Script.InvokeOnUnload()
            Catch ex As Exception
                LogPluginError(ex, $"脚本 OnUnload 执行失败：{Info.Name}")
            End Try
        End If
        Info.Script = Nothing
        If Info.Lua IsNot Nothing AndAlso Info.Lua.IsAvailable Then
            Try
                Info.Lua.InvokeOnUnload()
            Catch ex As Exception
                LogPluginError(ex, $"Lua 脚本 OnUnload 执行失败：{Info.Name}")
            End Try
        End If
        Info.Lua = Nothing
    End Sub

    Private Shared Sub RegisterManifestPages(Info As PluginInfo)
        For Each Declaration In Info.Manifest.Pages
            If String.IsNullOrWhiteSpace(Declaration.File) Then
                Logger.Warn($"插件页面缺少 XAML 文件声明：{Declaration.Id}（{Info.Name}）")
                Continue For
            End If
            Dim XamlFile As String = Path.Combine(Info.Folder, Declaration.File.Replace("/"c, "\"c))
            RegisterPage(Info, Declaration.Id, Declaration.Title, Nothing, XamlFile, Declaration.Scroll)
        Next
    End Sub

    Private Shared Sub RegisterPluginHooks(Info As PluginInfo)
        For Each Pair In Info.Manifest.Hooks
            Dim Hook As PluginHook
            If Not TryParseHook(Pair.Key, Hook) Then
                Logger.Warn($"插件声明了未知的钩子：{Pair.Key}（{Info.Name}）")
                Continue For
            End If
            Dim Actions As List(Of PluginActionDeclaration) = Pair.Value
            RegisterHook(Info, Hook, Sub(Args) PluginPackage.RunActions(Info, Actions, Args))
        Next
        If Info.Script IsNot Nothing AndAlso Info.Script.IsAvailable Then
            For Each Value In [Enum].GetValues(GetType(PluginHook))
                Dim CurrentHook As PluginHook = CType(Value, PluginHook)
                RegisterHook(Info, CurrentHook, Sub(Args) Info.Script.InvokeHook(CurrentHook, Args))
            Next
        End If
        If Info.Lua IsNot Nothing AndAlso Info.Lua.IsAvailable Then
            For Each Value In [Enum].GetValues(GetType(PluginHook))
                Dim CurrentHook As PluginHook = CType(Value, PluginHook)
                RegisterHook(Info, CurrentHook, Sub(Args) Info.Lua.InvokeHook(CurrentHook, Args))
            Next
        End If
    End Sub

    Private Shared Function TryParseHook(Name As String, ByRef Hook As PluginHook) As Boolean
        Return [Enum].TryParse(Of PluginHook)(Name, True, Hook)
    End Function

    Private Shared Function GetSafeFolderName(Text As String) As String
        Dim Invalid As Char() = Path.GetInvalidFileNameChars()
        Dim Result As String = New String(If(Text, "").Where(Function(c) Not Invalid.Contains(c)).ToArray())
        If String.IsNullOrWhiteSpace(Result) Then Return "Plugin"
        Return Result
    End Function

#End Region

#Region "启用与禁用"

    ''' <summary>
    ''' 启用或禁用一个插件。禁用会立即停止脚本并移除该插件注册的页面与钩子。
    ''' 部分插件需要重启启动器才能完全生效。
    ''' </summary>
    Public Shared Sub SetEnabled(Info As PluginInfo, Enabled As Boolean)
        If Info Is Nothing Then Return
        Dim Arr As JArray = TryCast(Config("Disabled"), JArray)
        If Arr Is Nothing Then
            Arr = New JArray()
            Config("Disabled") = Arr
        End If
        Dim OldTokens = Arr.Where(Function(t) String.Equals(t.ToString(), Info.FileName, StringComparison.OrdinalIgnoreCase)).ToList()
        For Each Token In OldTokens
            Token.Remove()
        Next
        If Not Enabled Then Arr.Add(Info.FileName)
        SaveConfig()
        If Enabled Then
            If Info.Status = PluginStatus.Disabled Then
                Try
                    ActivatePlugin(Info)
                    Info.Status = PluginStatus.Loaded
                    Info.ErrorMessage = Nothing
                    Hint($"插件 {Info.Name} 已启用", HintType.Green)
                Catch ex As Exception
                    Info.Status = PluginStatus.Failed
                    Info.ErrorMessage = If(ex.InnerException IsNot Nothing, ex.InnerException.Message, ex.Message)
                    LogPluginError(ex, $"启用插件失败：{Info.Name}")
                End Try
            End If
        Else
            If Info.Status = PluginStatus.Loaded Then DeactivatePlugin(Info)
            RemovePluginRegistrations(Info)
            Info.Status = PluginStatus.Disabled
            Hint($"插件 {Info.Name} 已禁用", HintType.Blue)
        End If
    End Sub

    Private Shared Sub RemovePluginRegistrations(Info As PluginInfo)
        For Each PageId In Info.Pages.ToList()
            PageRegistry.Remove(PageId)
        Next
        Info.Pages.Clear()
        For Each Hook In Hooks.Keys.ToList()
            Hooks(Hook).RemoveAll(Function(Entry) Entry.Plugin Is Info)
        Next
    End Sub

    Private Shared Function IsDisabled(FileName As String) As Boolean
        Dim Arr As JArray = TryCast(Config("Disabled"), JArray)
        If Arr Is Nothing Then Return False
        Return Arr.Any(Function(t) String.Equals(t.ToString(), FileName, StringComparison.OrdinalIgnoreCase))
    End Function

#End Region

#Region "页面注册与导航"

    ''' <summary>
    ''' 注册一个插件页面，返回完整页面 ID。
    ''' </summary>
    Public Shared Function RegisterPage(Info As PluginInfo, Id As String, Title As String, Factory As Func(Of MyPageRight)) As String
        Return RegisterPage(Info, Id, Title, Factory, Nothing, Nothing)
    End Function

    ''' <summary>
    ''' 注册一个插件页面，返回完整页面 ID。
    ''' Factory 与 XamlFile 至少提供一个，XamlFile 优先。
    ''' </summary>
    Public Shared Function RegisterPage(Info As PluginInfo, Id As String, Title As String, Factory As Func(Of MyPageRight), XamlFile As String, Scroll As String) As String
        If String.IsNullOrWhiteSpace(Id) Then Id = "page"
        Dim FullId As String = $"{Info.Name}.{Id}"
        If PageRegistry.ContainsKey(FullId) Then
            Logger.Warn($"插件页面 ID 重复，后注册的页面将覆盖先前的页面：{FullId}")
        End If
        If String.IsNullOrWhiteSpace(Title) Then Title = Id
        PageRegistry(FullId) = New PluginPageInfo With {.Id = FullId, .Title = Title, .Factory = Factory, .XamlFile = XamlFile, .Scroll = Scroll, .Plugin = Info}
        If Not Info.Pages.Contains(FullId) Then Info.Pages.Add(FullId)
        Logger.Info($"插件页面已注册：{FullId}（{Title}）")
        Return FullId
    End Function

    ''' <summary>
    ''' 查找页面 ID。允许省略插件名前缀，但要求省略后在所有插件中唯一。
    ''' </summary>
    Private Shared Function ResolvePageId(Id As String) As String
        If String.IsNullOrWhiteSpace(Id) Then Return Nothing
        If PageRegistry.ContainsKey(Id) Then Return Id
        Dim Match = PageRegistry.Keys.Where(Function(k) k.EndsWith("." & Id, StringComparison.OrdinalIgnoreCase)).ToList()
        If Match.Count = 1 Then Return Match(0)
        Return Nothing
    End Function

    ''' <summary>
    ''' 获取插件页面的标题。页面未注册时返回空字符串。
    ''' </summary>
    Public Shared Function GetPageTitle(Id As String) As String
        Dim FullId = ResolvePageId(Id)
        If FullId Is Nothing Then Return ""
        Return PageRegistry(FullId).Title
    End Function

    ''' <summary>
    ''' 获取插件页面的实例，若尚未创建则按 XAML 或插件提供的方法创建。
    ''' </summary>
    Public Shared Function GetPageInstance(Id As String) As MyPageRight
        Dim FullId = ResolvePageId(Id)
        If FullId Is Nothing Then Return Nothing
        Dim Entry = PageRegistry(FullId)
        If Entry.Instance Is Nothing Then
            Try
                If Not String.IsNullOrWhiteSpace(Entry.XamlFile) Then
                    Entry.Instance = PluginPackage.CreateXamlPage(Entry)
                ElseIf Entry.Factory IsNot Nothing Then
                    Entry.Instance = Entry.Factory.Invoke()
                Else
                    Throw New Exception("页面既没有 XAML 文件也没有创建方法")
                End If
            Catch ex As Exception
                LogPluginError(ex, $"创建插件页面失败：{FullId}")
                Hint($"插件页面 {Entry.Title} 创建失败，详见日志", HintType.Red)
                Return Nothing
            End Try
        End If
        Return Entry.Instance
    End Function

    ''' <summary>
    ''' 切换到指定的插件页面。
    ''' </summary>
    Public Shared Sub Navigate(Id As String)
        Dim FullId = ResolvePageId(Id)
        If FullId Is Nothing Then
            Hint($"未找到页面：{Id}", HintType.Red)
            Return
        End If
        RunInUi(Sub()
                    Try
                        FrmMain.PageChange(New FormMain.PageStackData With {.Page = FormMain.PageType.PluginPage, .Additional = FullId})
                    Catch ex As Exception
                        LogPluginError(ex, $"切换到插件页面失败：{FullId}")
                    End Try
                End Sub)
    End Sub

#End Region

#Region "钩子"

    ''' <summary>
    ''' 为一个插件注册钩子。
    ''' </summary>
    Public Shared Sub RegisterHook(Info As PluginInfo, Hook As PluginHook, Handler As Action(Of PluginEventArgs))
        If Handler Is Nothing Then Return
        Dim List As List(Of HookEntry) = Nothing
        If Not Hooks.TryGetValue(Hook, List) Then
            List = New List(Of HookEntry)
            Hooks(Hook) = List
        End If
        List.Add(New HookEntry With {.Plugin = Info, .Handler = Handler})
    End Sub

    ''' <summary>
    ''' 触发钩子。任一处理出错都不会影响其他处理与主程序。
    ''' </summary>
    Public Shared Sub RaiseHook(Hook As PluginHook, Optional Data As Object = Nothing, Optional Page As MyPageRight = Nothing, Optional SubType As Integer = -1)
        '页面切换钩子一定在 UI 线程触发，顺手记录当前页面编号，供非 UI 线程查询
        If Hook = PluginHook.PageChanged Then
            Try
                _CachedPageId = CInt(Data)
                _CachedSubPageId = SubType
            Catch ex As Exception
                Logger.Warn(ex, "记录当前页面编号失败")
            End Try
        End If
        Dim List As List(Of HookEntry) = Nothing
        If Not Hooks.TryGetValue(Hook, List) OrElse List.Count = 0 Then Return
        Dim Args As New PluginEventArgs(Hook, Data, Page, SubType)
        For Each Entry In List.ToList()
            Try
                Entry.Handler(Args)
            Catch ex As Exception
                LogPluginError(ex, $"插件钩子处理失败（{Entry.Plugin?.Name} / {Hook}）")
            End Try
        Next
    End Sub

#End Region

#Region "示例插件"

    ''' <summary>
    ''' 在插件文件夹中生成一个示例插件包，返回生成文件的完整路径。
    ''' 示例插件演示了声明式动作、XAML 页面与 VB 脚本的组合用法，可以直接解压参考。
    ''' </summary>
    Public Shared Function CreateSamplePackage() As String
        DirectoryUtils.Create(Folder)
        Dim Target As String = Folder & "示例插件.wclp"
        PluginPackage.CreateSamplePackage(Target)
        Return Target
    End Function

#End Region

#Region "配置存储"

    Private Shared Sub LoadConfig()
        Config = New JObject()
        Try
            Dim Text As String = FileUtils.TryReadAsString(ConfigFile)
            If Not String.IsNullOrWhiteSpace(Text) Then
                Dim Parsed = JObject.Parse(Text)
                If Parsed IsNot Nothing Then Config = Parsed
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取插件配置失败，将使用默认配置")
            Config = New JObject()
        End Try
    End Sub

    Private Shared Sub SaveConfig()
        Try
            FileUtils.WriteAtomic(ConfigFile, Config.ToString(Formatting.Indented))
        Catch ex As Exception
            Logger.Warn(ex, "保存插件配置失败")
        End Try
    End Sub

    ''' <summary>
    ''' 读取某个插件的字符串配置项。
    ''' </summary>
    Public Shared Function GetPluginSetting(Info As PluginInfo, Key As String, Optional DefaultValue As String = "") As String
        If Info Is Nothing OrElse String.IsNullOrEmpty(Key) Then Return DefaultValue
        Try
            Dim All = TryCast(Config("Settings"), JObject)
            If All Is Nothing Then Return DefaultValue
            Dim Section = TryCast(All(Info.FileName), JObject)
            If Section Is Nothing Then Return DefaultValue
            Dim Token = Section(Key)
            Return If(Token Is Nothing, DefaultValue, Token.ToString())
        Catch ex As Exception
            Logger.Warn(ex, $"读取插件配置项失败（{Info.Name} / {Key}）")
            Return DefaultValue
        End Try
    End Function

    ''' <summary>
    ''' 写入某个插件的字符串配置项，并立即保存。
    ''' </summary>
    Public Shared Sub SetPluginSetting(Info As PluginInfo, Key As String, Value As String)
        If Info Is Nothing OrElse String.IsNullOrEmpty(Key) Then Return
        Try
            Dim All = TryCast(Config("Settings"), JObject)
            If All Is Nothing Then
                All = New JObject()
                Config("Settings") = All
            End If
            Dim Section = TryCast(All(Info.FileName), JObject)
            If Section Is Nothing Then
                Section = New JObject()
                All(Info.FileName) = Section
            End If
            Section(Key) = New JValue(If(Value, ""))
            SaveConfig()
        Catch ex As Exception
            Logger.Warn(ex, $"保存插件配置项失败（{Info.Name} / {Key}）")
        End Try
    End Sub

#End Region

End Class