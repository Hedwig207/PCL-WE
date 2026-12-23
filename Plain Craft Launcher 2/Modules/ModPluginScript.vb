Imports System.CodeDom.Compiler
Imports System.Diagnostics
Imports System.Reflection
Imports Microsoft.VisualBasic

''' <summary>
''' 供插件脚本使用的公开 API。
''' 脚本中通过 Plugin 属性访问本类的实例，例如 Plugin.Hint("你好")。
''' </summary>
Public Class PluginScriptApi

    Private ReadOnly Context As PluginContext

    Public Sub New(Context As PluginContext)
        Me.Context = Context
    End Sub

    ''' <summary>
    ''' 当前插件名称。
    ''' </summary>
    Public ReadOnly Property Name As String
        Get
            Return Context.PluginName
        End Get
    End Property

    ''' <summary>
    ''' 当前插件版本。
    ''' </summary>
    Public ReadOnly Property Version As String
        Get
            Return Context.PluginVersion
        End Get
    End Property

    ''' <summary>
    ''' 插件专属的持久数据文件夹，可自由读写。
    ''' </summary>
    Public ReadOnly Property Folder As String
        Get
            Return Context.PluginFolder
        End Get
    End Property

    ''' <summary>
    ''' 插件包解压后的只读资源文件夹。
    ''' </summary>
    Public ReadOnly Property ResourceFolder As String
        Get
            Return Context.ResourceFolder
        End Get
    End Property

    ''' <summary>
    ''' 在窗口左下角弹出提示。Type 可取 blue、green、red。
    ''' </summary>
    Public Sub Hint(Text As String, Optional Type As String = "blue")
        Select Case LCase(If(Type, ""))
            Case "green"
                Context.Hint(Text, HintType.Green)
            Case "red"
                Context.Hint(Text, HintType.Red)
            Case Else
                Context.Hint(Text, HintType.Blue)
        End Select
    End Sub

    ''' <summary>
    ''' 写入启动器日志。Level 可取 trace、info、warn、error。
    ''' </summary>
    Public Sub Log(Text As String, Optional Level As String = "info")
        Select Case LCase(If(Level, ""))
            Case "trace"
                Context.Log(Text, PluginLogLevel.Trace)
            Case "warn"
                Context.Log(Text, PluginLogLevel.Warn)
            Case "error"
                Context.Log(Text, PluginLogLevel.Error)
            Case Else
                Context.Log(Text, PluginLogLevel.Info)
        End Select
    End Sub

    ''' <summary>
    ''' 记录一条错误日志。
    ''' </summary>
    Public Sub LogError(Text As String)
        Context.LogError(New Exception(Text), "脚本报告错误")
    End Sub

    ''' <summary>
    ''' 弹出只有一个确定按钮的提示窗口，返回点击的按钮编号。
    ''' </summary>
    Public Function MsgBox(Text As String, Optional Title As String = Nothing) As Integer
        Return Context.MsgBox(Text, Title)
    End Function

    ''' <summary>
    ''' 弹出带确定与取消的确认窗口，点击确定返回 True。
    ''' </summary>
    Public Function Confirm(Text As String, Optional Title As String = Nothing) As Boolean
        Return Context.MsgBoxConfirm(Text, Title) = 1
    End Function

    ''' <summary>
    ''' 跳转到指定页面。可以使用插件注册时的完整 ID 或短 ID。
    ''' </summary>
    Public Sub Navigate(PageId As String)
        Context.Navigate(PageId)
    End Sub

    ''' <summary>
    ''' 读取插件专属配置。
    ''' </summary>
    Public Function GetSetting(Key As String, Optional DefaultValue As String = "") As String
        Return Context.GetSetting(Key, DefaultValue)
    End Function

    ''' <summary>
    ''' 写入插件专属配置。
    ''' </summary>
    Public Sub SetSetting(Key As String, Value As String)
        Context.SetSetting(Key, Value)
    End Sub

    ''' <summary>
    ''' 用系统默认浏览器打开网址。
    ''' </summary>
    Public Sub OpenUrl(Url As String)
        OpenWebsite(Url)
    End Sub

    ''' <summary>
    ''' 启动一个外部程序或执行一条命令。
    ''' 只写程序名时会直接交给系统打开；带参数时会自动拆成程序名与参数，避免整条命令被当成文件名。
    ''' </summary>
    Public Sub RunCommand(Command As String)
        If String.IsNullOrWhiteSpace(Command) Then Return
        Dim Text As String = Command.Trim()
        If Text.StartsWith("""") OrElse Not Text.Contains(" "c) Then
            '带引号或没有空格时无法简单拆分，直接交给系统处理
            Process.Start(Text)
            Return
        End If
        Dim SplitIndex As Integer = Text.IndexOf(" "c)
        Dim FileName As String = Text.Substring(0, SplitIndex)
        Dim Arguments As String = Text.Substring(SplitIndex + 1).Trim()
        Process.Start(New ProcessStartInfo(FileName, Arguments) With {.UseShellExecute = True})
    End Sub

    ''' <summary>
    ''' 在运行时注册一个由 XAML 文件描述的页面，返回页面完整 ID。
    ''' XamlFile 是相对插件包内资源文件夹的路径。
    ''' </summary>
    Public Function RegisterPage(Id As String, Title As String, XamlFile As String) As String
        Return Context.RegisterXamlPage(Id, Title, XamlFile)
    End Function

    ''' <summary>
    ''' 注册一个钩子回调。
    ''' </summary>
    Public Sub RegisterHook(Hook As PluginHook, Handler As Action(Of PluginEventArgs))
        Context.RegisterHook(Hook, Handler)
    End Sub

    ''' <summary>
    ''' 在界面线程上执行一段操作，用于安全地访问窗口与控件。
    ''' </summary>
    Public Sub RunOnUi(Handler As Action)
        Context.RunOnUi(Handler)
    End Sub

    ''' <summary>
    ''' 在新线程上执行一段操作，用于执行耗时任务。
    ''' </summary>
    Public Sub RunOnNewThread(Handler As Action)
        Context.RunOnNewThread(Handler, "插件 " & Context.PluginName)
    End Sub

    ''' <summary>
    ''' 当前选中版本的名称。没有选中版本时返回空字符串。
    ''' </summary>
    Public ReadOnly Property SelectedVersion As String
        Get
            Return If(McInstanceSelected Is Nothing, "", McInstanceSelected.Name)
        End Get
    End Property

    ''' <summary>
    ''' 已加载的全部版本名称。
    ''' </summary>
    Public Function Versions() As String()
        Dim Result As New List(Of String)
        For Each Pair In McInstanceList
            For Each Instance In Pair.Value
                If Instance IsNot Nothing Then Result.Add(Instance.Name)
            Next
        Next
        Return Result.ToArray()
    End Function

    ''' <summary>
    ''' 启动器当前的版本号。
    ''' </summary>
    Public ReadOnly Property LauncherVersion As String
        Get
            Return VersionDisplay
        End Get
    End Property

    ''' <summary>
    ''' 发送一次 GET 请求并返回响应文本。失败时抛出异常。
    ''' </summary>
    Public Function NetGet(Url As String, Optional Timeout As Integer = 25000) As String
        Return NetRequestByClient(Url, Timeout:=Timeout)
    End Function

    ''' <summary>
    ''' 发送一次网络请求并返回响应文本。Method 可取 GET、POST、PUT、DELETE。
    ''' </summary>
    Public Function NetRequest(Url As String, Optional Method As String = "GET", Optional Content As Object = Nothing,
            Optional ContentType As String = Nothing, Optional Timeout As Integer = 25000) As String
        Dim HttpMethodValue As HttpMethod = HttpMethod.Get
        Select Case LCase(If(Method, ""))
            Case "post"
                HttpMethodValue = HttpMethod.Post
            Case "put"
                HttpMethodValue = HttpMethod.Put
            Case "delete"
                HttpMethodValue = HttpMethod.Delete
        End Select
        Return NetRequestByClient(Url, HttpMethodValue, Content, ContentType, Timeout:=Timeout)
    End Function

    ''' <summary>
    ''' 读取剪贴板中的文本。
    ''' </summary>
    Public Function ClipboardGet() As String
        Return ModBase.ClipboardGetText()
    End Function

    ''' <summary>
    ''' 把文本写入剪贴板，不会弹出提示。
    ''' </summary>
    Public Sub ClipboardSet(Text As String)
        ModBase.ClipboardSet(Text, False)
    End Sub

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
    ''' 已加载的全部版本的只读信息快照。
    ''' </summary>
    Public Function VersionsDetail() As PluginVersionInfo()
        Return Context.GetVersions().ToArray()
    End Function

    ''' <summary>
    ''' 按版本名获取单个版本的信息，找不到时返回 Nothing。
    ''' </summary>
    Public Function VersionInfo(VersionName As String) As PluginVersionInfo
        Return Context.GetVersionInfo(VersionName)
    End Function

    ''' <summary>
    ''' 读取启动器全局设置项。加密设置项与版本独立设置项无法读取。
    ''' </summary>
    Public Function GetLauncherSetting(Key As String, Optional DefaultValue As String = "") As String
        Return Context.GetLauncherSetting(Key, DefaultValue)
    End Function

    ''' <summary>
    ''' 写入启动器全局设置项，值会按设置项原本的类型自动转换。成功返回 True。
    ''' </summary>
    Public Function SetLauncherSetting(Key As String, Value As String) As Boolean
        Return Context.SetLauncherSetting(Key, Value)
    End Function

    ''' <summary>
    ''' 判断某个启动器全局设置项是否存在。
    ''' </summary>
    Public Function HasLauncherSetting(Key As String) As Boolean
        Return Context.HasLauncherSetting(Key)
    End Function

    ''' <summary>
    ''' 把相对路径解析为插件数据文件夹内的绝对路径。
    ''' </summary>
    Public Function PluginPath(RelativePath As String) As String
        Return Context.GetPluginPath(RelativePath)
    End Function

    ''' <summary>
    ''' 读取插件数据文件夹内的文本文件，不存在时返回 Nothing。
    ''' </summary>
    Public Function ReadFile(RelativePath As String) As String
        Return Context.ReadTextFile(RelativePath)
    End Function

    ''' <summary>
    ''' 把文本写入插件数据文件夹内的文件，成功返回 True。
    ''' </summary>
    Public Function WriteFile(RelativePath As String, Content As String) As Boolean
        Return Context.WriteTextFile(RelativePath, Content)
    End Function

    ''' <summary>
    ''' 删除插件数据文件夹内的文件，文件不存在时返回 False。
    ''' </summary>
    Public Function DeleteFile(RelativePath As String) As Boolean
        Return Context.DeleteFile(RelativePath)
    End Function

    ''' <summary>
    ''' 判断插件数据文件夹内是否存在指定文件。
    ''' </summary>
    Public Function FileExists(RelativePath As String) As Boolean
        Return Context.FileExists(RelativePath)
    End Function

    ''' <summary>
    ''' 列出插件数据文件夹内某个子文件夹下的文件名。
    ''' </summary>
    Public Function ListFiles(Optional RelativePath As String = "") As String()
        Return Context.ListFiles(RelativePath)
    End Function

    ''' <summary>
    ''' 当前主页面的编号，对应 FormMain.PageType。
    ''' </summary>
    Public ReadOnly Property CurrentPageId As Integer
        Get
            Return Context.CurrentPageId
        End Get
    End Property

    ''' <summary>
    ''' 当前子页面的编号。主页面没有子页面时为 0。
    ''' </summary>
    Public ReadOnly Property CurrentSubPageId As Integer
        Get
            Return Context.CurrentSubPageId
        End Get
    End Property

End Class

''' <summary>
''' 插件脚本的编译与调用。
''' 脚本使用 VB 语法编写，在加载时被编译为内存程序集，不需要提前编译为 dll。
''' </summary>
Public Class PluginScriptRuntime

    ''' <summary>
    ''' 脚本被包装后的类型名称。
    ''' </summary>
    Private Const ScriptTypeName As String = "PluginScript"
    Private Const ContextFieldName As String = "__Context"

    Private ReadOnly ModuleType As Type
    ''' <summary>
    ''' 编译失败时的错误信息。
    ''' </summary>
    Public ReadOnly Property ErrorMessage As String

    Private Sub New(ModuleType As Type, ErrorMessage As String)
        Me.ModuleType = ModuleType
        Me.ErrorMessage = ErrorMessage
    End Sub

    ''' <summary>
    ''' 脚本是否编译成功并可用。
    ''' </summary>
    Public ReadOnly Property IsAvailable As Boolean
        Get
            Return ModuleType IsNot Nothing
        End Get
    End Property

    ''' <summary>
    ''' 编译插件脚本。
    ''' </summary>
    Public Shared Function Compile(Source As String) As PluginScriptRuntime
        Try
            Dim Options As New CompilerParameters With {
                .GenerateInMemory = True,
                .GenerateExecutable = False,
                .TreatWarningsAsErrors = False
            }
            Options.ReferencedAssemblies.Add(GetType(PluginContext).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(System.Windows.Window).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(System.Windows.UIElement).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(System.Windows.DependencyObject).Assembly.Location)
            'System.Xaml 是 WPF 控件类型的依赖，缺少它时脚本一接触 WPF 类型就会编译失败
            Options.ReferencedAssemblies.Add(GetType(System.Xaml.XamlServices).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(System.Xml.XmlDocument).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(System.Diagnostics.Process).Assembly.Location)
            '方便脚本使用 LINQ 与 VB 内置常量（如 vbCrLf）
            Options.ReferencedAssemblies.Add(GetType(System.Linq.Enumerable).Assembly.Location)
            Options.ReferencedAssemblies.Add(GetType(Microsoft.VisualBasic.Constants).Assembly.Location)
            Dim Provider As New VBCodeProvider()
            Dim Result As CompilerResults = Provider.CompileAssemblyFromSource(Options, BuildSource(Source))
            If Result.Errors.HasErrors Then
                Dim Messages As String = String.Join(vbCrLf, Result.Errors.Cast(Of CompilerError)().Where(Function(e) Not e.IsWarning).
                    Select(Function(e) $"第 {e.Line} 行：{e.ErrorText}"))
                Return New PluginScriptRuntime(Nothing, Messages)
            End If
            Dim ScriptType As Type = Result.CompiledAssembly.GetType(ScriptTypeName)
            If ScriptType Is Nothing Then Return New PluginScriptRuntime(Nothing, "无法找到脚本入口类型")
            Return New PluginScriptRuntime(ScriptType, Nothing)
        Catch ex As Exception
            Return New PluginScriptRuntime(Nothing, ex.Message)
        End Try
    End Function

    ''' <summary>
    ''' 生成包含 API 入口的包装源码。
    ''' </summary>
    Private Shared Function BuildSource(Source As String) As String
        Return String.Join(vbCrLf, {
            "Option Strict Off",
            "Option Explicit On",
            "Imports System",
            "Imports System.Windows",
            "Imports System.Windows.Controls",
            "Imports PCL",
            "",
            $"Public Module {ScriptTypeName}",
            $"    Friend {ContextFieldName} As PCL.PluginContext",
            "",
            "    Public ReadOnly Property Plugin As PCL.PluginScriptApi",
            "        Get",
            $"            Return New PCL.PluginScriptApi({ContextFieldName})",
            "        End Get",
            "    End Property",
            "",
            If(Source, ""),
            "",
            "End Module"
        })
    End Function

    ''' <summary>
    ''' 绑定插件上下文。
    ''' </summary>
    Public Sub SetContext(Context As PluginContext)
        If Not IsAvailable Then Return
        Dim Field As FieldInfo = ModuleType.GetField(ContextFieldName, BindingFlags.NonPublic Or BindingFlags.Static)
        If Field Is Nothing Then Return
        Field.SetValue(Nothing, Context)
    End Sub

    ''' <summary>
    ''' 调用脚本的 OnLoad。
    ''' </summary>
    Public Sub InvokeOnLoad()
        InvokeMethod("OnLoad", New Object() {})
    End Sub

    ''' <summary>
    ''' 调用脚本的 OnUnload。
    ''' </summary>
    Public Sub InvokeOnUnload()
        InvokeMethod("OnUnload", New Object() {})
    End Sub

    ''' <summary>
    ''' 把钩子事件转发到脚本中对应的方法。
    ''' </summary>
    Public Sub InvokeHook(Hook As PluginHook, Args As PluginEventArgs)
        Select Case Hook
            Case PluginHook.AppReady
                InvokeMethod("OnAppReady", New Object() {})
            Case PluginHook.PageChanged
                InvokeMethod("OnPageChanged", New Object() {CInt(Args.Data), Args.SubType})
            Case PluginHook.GameLaunch
                InvokeMethod("OnGameLaunch", New Object() {CStr(Args.Data)})
            Case PluginHook.GameStarted
                InvokeMethod("OnGameStarted", New Object() {CStr(Args.Data)})
            Case PluginHook.GameStopped
                InvokeMethod("OnGameStopped", New Object() {CStr(Args.Data)})
            Case PluginHook.GameCrashed
                InvokeMethod("OnGameCrashed", New Object() {CStr(Args.Data)})
            Case PluginHook.VersionChanged
                InvokeMethod("OnVersionChanged", New Object() {If(Args.Data Is Nothing, "", CStr(Args.Data))})
            Case PluginHook.Shutdown
                InvokeMethod("OnShutdown", New Object() {})
        End Select
    End Sub

    ''' <summary>
    ''' 调用脚本中的静态方法。方法不存在时直接返回 False。
    ''' </summary>
    Private Function InvokeMethod(Name As String, Values As Object()) As Boolean
        If Not IsAvailable Then Return False
        Dim Method As MethodInfo = ModuleType.GetMethod(Name, BindingFlags.Public Or BindingFlags.Static)
        If Method Is Nothing Then Return False
        Dim Params As ParameterInfo() = Method.GetParameters()
        Dim Arguments As New List(Of Object)
        For i = 0 To Params.Length - 1
            Dim Value As Object = If(i < Values.Length, Values(i), Nothing)
            If Value IsNot Nothing AndAlso Not Params(i).ParameterType.IsInstanceOfType(Value) Then
                Value = Convert.ChangeType(Value, Params(i).ParameterType)
            End If
            Arguments.Add(Value)
        Next
        Method.Invoke(Nothing, Arguments.ToArray())
        Return True
    End Function

End Class