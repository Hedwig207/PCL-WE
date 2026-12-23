Imports System.Diagnostics
Imports System.IO

''' <summary>
''' 把启动器公开能力包装成 Lua 侧可以调用的 Plugin 对象。
''' </summary>
Public Class PluginLuaApi

    Private ReadOnly Context As PluginContext
    Private ReadOnly SyncRoot As Object

    Public Sub New(Context As PluginContext, SyncRoot As Object)
        Me.Context = Context
        Me.SyncRoot = SyncRoot
    End Sub

    ''' <summary>
    ''' 生成脚本里名为 Plugin 的全局表。
    ''' </summary>
    Public Function Build() As LuaTable
        Dim Api As New LuaTable()
        Api.SetValue("name", Context.PluginName)
        Api.SetValue("version", Context.PluginVersion)
        Api.SetValue("folder", Context.PluginFolder)
        Api.SetValue("resourceFolder", Context.ResourceFolder)
        Add(Api, "hint", AddressOf LuaHint)
        Add(Api, "log", AddressOf LuaLog)
        Add(Api, "logError", AddressOf LuaLogError)
        Add(Api, "msgBox", AddressOf LuaMsgBox)
        Add(Api, "confirm", AddressOf LuaConfirm)
        Add(Api, "navigate", AddressOf LuaNavigate)
        Add(Api, "getSetting", AddressOf LuaGetSetting)
        Add(Api, "setSetting", AddressOf LuaSetSetting)
        Add(Api, "openUrl", AddressOf LuaOpenUrl)
        Add(Api, "runCommand", AddressOf LuaRunCommand)
        Add(Api, "registerPage", AddressOf LuaRegisterPage)
        Add(Api, "registerHook", AddressOf LuaRegisterHook)
        Add(Api, "runOnUi", AddressOf LuaRunOnUi)
        Add(Api, "runOnNewThread", AddressOf LuaRunOnNewThread)
        Add(Api, "selectedVersion", AddressOf LuaSelectedVersion)
        Add(Api, "versions", AddressOf LuaVersions)
        Add(Api, "versionsDetail", AddressOf LuaVersionsDetail)
        Add(Api, "versionInfo", AddressOf LuaVersionInfo)
        Add(Api, "launcherVersion", AddressOf LuaLauncherVersion)
        Add(Api, "getLauncherSetting", AddressOf LuaGetLauncherSetting)
        Add(Api, "setLauncherSetting", AddressOf LuaSetLauncherSetting)
        Add(Api, "hasLauncherSetting", AddressOf LuaHasLauncherSetting)
        Add(Api, "netGet", AddressOf LuaNetGet)
        Add(Api, "netRequest", AddressOf LuaNetRequest)
        Add(Api, "clipboardGet", AddressOf LuaClipboardGet)
        Add(Api, "clipboardSet", AddressOf LuaClipboardSet)
        Add(Api, "isGameRunning", AddressOf LuaIsGameRunning)
        Add(Api, "gameState", AddressOf LuaGameState)
        Add(Api, "currentPageId", AddressOf LuaCurrentPage)
        Add(Api, "currentSubPageId", AddressOf LuaCurrentSubPage)
        Add(Api, "pluginPath", AddressOf LuaPluginPath)
        Add(Api, "readFile", AddressOf LuaReadFile)
        Add(Api, "writeFile", AddressOf LuaWriteFile)
        Add(Api, "deleteFile", AddressOf LuaDeleteFile)
        Add(Api, "fileExists", AddressOf LuaFileExists)
        Add(Api, "listFiles", AddressOf LuaListFiles)
        Return Api
    End Function

    Private Shared Sub Add(Api As LuaTable, Name As String, Handler As Func(Of LuaInterpreter, Object(), Object))
        Api.SetValue(Name, New LuaNativeFunction(Name, Handler))
    End Sub

    Private Shared Function Arg(Args As Object(), Index As Integer) As Object
        If Index < Args.Length Then Return Args(Index)
        Return Nothing
    End Function

    Private Shared Function Text(Args As Object(), Index As Integer) As String
        Dim Value As Object = Arg(Args, Index)
        If Value Is Nothing Then Return ""
        Return LuaUtils.ToDisplayString(Value)
    End Function

    Private Function LuaHint(Interp As LuaInterpreter, Args As Object()) As Object
        Dim HintKind As String = LCase(Text(Args, 1))
        Select Case HintKind
            Case "green"
                Context.Hint(Text(Args, 0), HintType.Green)
            Case "red"
                Context.Hint(Text(Args, 0), HintType.Red)
            Case Else
                Context.Hint(Text(Args, 0), HintType.Blue)
        End Select
        Return Nothing
    End Function

    Private Function LuaLog(Interp As LuaInterpreter, Args As Object()) As Object
        Select Case LCase(Text(Args, 1))
            Case "trace"
                Context.Log(Text(Args, 0), PluginLogLevel.Trace)
            Case "warn"
                Context.Log(Text(Args, 0), PluginLogLevel.Warn)
            Case "error"
                Context.Log(Text(Args, 0), PluginLogLevel.Error)
            Case Else
                Context.Log(Text(Args, 0), PluginLogLevel.Info)
        End Select
        Return Nothing
    End Function

    Private Function LuaLogError(Interp As LuaInterpreter, Args As Object()) As Object
        Context.LogError(New Exception(Text(Args, 0)), "Lua 脚本报告错误")
        Return Nothing
    End Function

    Private Function LuaMsgBox(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(Context.MsgBox(Text(Args, 0), If(Arg(Args, 1) Is Nothing, Nothing, Text(Args, 1))))
    End Function

    Private Function LuaConfirm(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.MsgBoxConfirm(Text(Args, 0), If(Arg(Args, 1) Is Nothing, Nothing, Text(Args, 1))) = 1
    End Function

    Private Function LuaNavigate(Interp As LuaInterpreter, Args As Object()) As Object
        Context.Navigate(Text(Args, 0))
        Return Nothing
    End Function

    Private Function LuaGetSetting(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.GetSetting(Text(Args, 0), Text(Args, 1))
    End Function

    Private Function LuaSetSetting(Interp As LuaInterpreter, Args As Object()) As Object
        Context.SetSetting(Text(Args, 0), Text(Args, 1))
        Return Nothing
    End Function

    Private Function LuaOpenUrl(Interp As LuaInterpreter, Args As Object()) As Object
        OpenWebsite(Text(Args, 0))
        Return Nothing
    End Function

    Private Function LuaRunCommand(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Command As String = Text(Args, 0).Trim()
        If Command.Length = 0 Then Return Nothing
        If Command.StartsWith("""") OrElse Not Command.Contains(" ") Then
            Process.Start(Command)
            Return Nothing
        End If
        Dim SplitIndex As Integer = Command.IndexOf(" ")
        Process.Start(New ProcessStartInfo(Command.Substring(0, SplitIndex), Command.Substring(SplitIndex + 1).Trim()) With {.UseShellExecute = True})
        Return Nothing
    End Function

    Private Function LuaRegisterPage(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.RegisterXamlPage(Text(Args, 0), Text(Args, 1), Text(Args, 2))
    End Function

    Private Function LuaRegisterHook(Interp As LuaInterpreter, Args As Object()) As Object
        Dim HookName As String = Text(Args, 0)
        Dim Handler As LuaClosure = TryCast(Arg(Args, 1), LuaClosure)
        If Handler Is Nothing Then Throw New LuaRuntimeException("Plugin.registerHook 的第二个参数必须是函数")
        Dim Hook As PluginHook
        If Not [Enum].TryParse(HookName, True, Hook) Then
            Throw New LuaRuntimeException("未知的钩子名称：" & HookName)
        End If
        Context.RegisterHook(Hook, Sub(E)
                                         Dim Values As New List(Of Object)
                                         If E.Data IsNot Nothing Then Values.Add(E.Data.ToString()) Else Values.Add(Nothing)
                                         Values.Add(CDbl(E.SubType))
                                         RunScriptSafely(Interp, Handler, Values.ToArray(), $"Lua 钩子处理失败（{Hook}）")
                                     End Sub)
        Return Nothing
    End Function

    ''' <summary>
    ''' 在插件锁内调用脚本函数，并统一处理资源上限与异常。
    ''' 脚本抛出的任何异常都只会被记录，不会中断钩子分发或其他插件。
    ''' </summary>
    Private Sub RunScriptSafely(Interp As LuaInterpreter, Handler As LuaClosure, Args As Object(), Description As String)
        SyncLock SyncRoot
            Try
                Interp.ResetExecutionState()
                Interp.Invoke(Handler, Args, 0)
            Catch ex As Exception
                Context.LogError(ex, Description)
            End Try
        End SyncLock
    End Sub

    Private Function LuaRunOnUi(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Handler As LuaClosure = TryCast(Arg(Args, 0), LuaClosure)
        If Handler Is Nothing Then Throw New LuaRuntimeException("Plugin.runOnUi 的参数必须是函数")
        Context.RunOnUi(Sub() RunScriptSafely(Interp, Handler, New Object() {}, "Lua UI 回调执行失败"))
        Return Nothing
    End Function

    Private Function LuaRunOnNewThread(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Handler As LuaClosure = TryCast(Arg(Args, 0), LuaClosure)
        If Handler Is Nothing Then Throw New LuaRuntimeException("Plugin.runOnNewThread 的参数必须是函数")
        Context.RunOnNewThread(Sub() RunScriptSafely(Interp, Handler, New Object() {}, "Lua 后台回调执行失败"), "Plugin " & Context.PluginName)
        Return Nothing
    End Function

    Private Function LuaSelectedVersion(Interp As LuaInterpreter, Args As Object()) As Object
        If McInstanceSelected Is Nothing Then Return Nothing
        Return McInstanceSelected.Name
    End Function

    Private Function LuaVersions(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Result As New LuaTable()
        Dim Index As Integer = 1
        For Each Pair In McInstanceList
            For Each Instance In Pair.Value
                If Instance Is Nothing Then Continue For
                Result.SetValue(CDbl(Index), Instance.Name)
                Index += 1
            Next
        Next
        Return Result
    End Function

    Private Function LuaLauncherVersion(Interp As LuaInterpreter, Args As Object()) As Object
        Return VersionDisplay
    End Function

    Private Function LuaNetGet(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Timeout As Integer = If(Arg(Args, 1) Is Nothing, 25000, CInt(LuaUtils.ToNumber(Arg(Args, 1))))
        Return NetRequestByClient(Text(Args, 0), Timeout:=Timeout)
    End Function

    Private Function LuaNetRequest(Interp As LuaInterpreter, Args As Object()) As Object
        Dim MethodName As String = Text(Args, 1)
        Dim Method As HttpMethod = HttpMethod.Get
        Select Case LCase(MethodName)
            Case "post"
                Method = HttpMethod.Post
            Case "put"
                Method = HttpMethod.Put
            Case "delete"
                Method = HttpMethod.Delete
        End Select
        Dim Content As Object = Arg(Args, 2)
        Dim ContentType As String = If(Arg(Args, 3) Is Nothing, Nothing, Text(Args, 3))
        Dim Timeout As Integer = If(Arg(Args, 4) Is Nothing, 25000, CInt(LuaUtils.ToNumber(Arg(Args, 4))))
        Return NetRequestByClient(Text(Args, 0), Method, Content, ContentType, Timeout:=Timeout)
    End Function

    Private Function LuaClipboardGet(Interp As LuaInterpreter, Args As Object()) As Object
        Return ClipboardGetText()
    End Function

    Private Function LuaClipboardSet(Interp As LuaInterpreter, Args As Object()) As Object
        ClipboardSet(Text(Args, 0), False)
        Return Nothing
    End Function

    Private Function LuaIsGameRunning(Interp As LuaInterpreter, Args As Object()) As Object
        Return HasRunningMinecraft
    End Function

    Private Function LuaGameState(Interp As LuaInterpreter, Args As Object()) As Object
        If McLaunchWatcher Is Nothing Then Return "none"
        Return LCase(McLaunchWatcher.State.ToString())
    End Function

    Private Function LuaVersionsDetail(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Result As New LuaTable()
        Dim Index As Integer = 1
        For Each Item In Context.GetVersions()
            Result.SetValue(CDbl(Index), VersionToTable(Item))
            Index += 1
        Next
        Return Result
    End Function

    Private Function LuaVersionInfo(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Item As PluginVersionInfo = Context.GetVersionInfo(Text(Args, 0))
        If Item Is Nothing Then Return Nothing
        Return VersionToTable(Item)
    End Function

    Private Shared Function VersionToTable(Item As PluginVersionInfo) As LuaTable
        Dim Result As New LuaTable()
        Result.SetValue("name", Item.Name)
        Result.SetValue("state", Item.State)
        Result.SetValue("vanillaName", Item.VanillaName)
        Result.SetValue("info", Item.Info)
        Result.SetValue("logo", Item.Logo)
        Result.SetValue("pathVersion", Item.PathVersion)
        Result.SetValue("pathIndie", Item.PathIndie)
        Result.SetValue("inheritName", Item.InheritName)
        Result.SetValue("releaseTime", Item.ReleaseTime)
        Result.SetValue("modable", Item.Modable)
        Result.SetValue("isStar", Item.IsStar)
        Return Result
    End Function

    Private Function LuaGetLauncherSetting(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.GetLauncherSetting(Text(Args, 0), Text(Args, 1))
    End Function

    Private Function LuaSetLauncherSetting(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.SetLauncherSetting(Text(Args, 0), Text(Args, 1))
    End Function

    Private Function LuaHasLauncherSetting(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.HasLauncherSetting(Text(Args, 0))
    End Function

    Private Function LuaCurrentPage(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(Context.CurrentPageId)
    End Function

    Private Function LuaCurrentSubPage(Interp As LuaInterpreter, Args As Object()) As Object
        Return CDbl(Context.CurrentSubPageId)
    End Function

    Private Function LuaPluginPath(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.GetPluginPath(Text(Args, 0))
    End Function

    Private Function LuaReadFile(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.ReadTextFile(Text(Args, 0))
    End Function

    Private Function LuaWriteFile(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.WriteTextFile(Text(Args, 0), Text(Args, 1))
    End Function

    Private Function LuaDeleteFile(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.DeleteFile(Text(Args, 0))
    End Function

    Private Function LuaFileExists(Interp As LuaInterpreter, Args As Object()) As Object
        Return Context.FileExists(Text(Args, 0))
    End Function

    Private Function LuaListFiles(Interp As LuaInterpreter, Args As Object()) As Object
        Dim Result As New LuaTable()
        Dim Index As Integer = 1
        For Each Name In Context.ListFiles(Text(Args, 0))
            Result.SetValue(CDbl(Index), Name)
            Index += 1
        Next
        Return Result
    End Function

End Class

''' <summary>
''' Lua 插件脚本运行时。脚本使用 Lua 语法编写，加载时直接解析执行，不需要编译。
''' </summary>
Public Class LuaPluginRuntime

    Private ReadOnly Runtime As LuaScriptRuntime
    Friend SyncRoot As New Object()

    ''' <summary>
    ''' 脚本解析或执行失败时的错误信息。
    ''' </summary>
    Public ReadOnly Property ErrorMessage As String
        Get
            Return Runtime.LoadError
        End Get
    End Property

    ''' <summary>
    ''' 脚本是否成功加载。
    ''' </summary>
    Public ReadOnly Property IsAvailable As Boolean
        Get
            Return Runtime.IsLoaded
        End Get
    End Property

    Private Sub New(Runtime As LuaScriptRuntime)
        Me.Runtime = Runtime
    End Sub

    ''' <summary>
    ''' 加载一个 Lua 脚本文件。
    ''' </summary>
    Public Shared Function Compile(FilePath As String, Context As PluginContext) As LuaPluginRuntime
        Dim Lock As New Object()
        Dim Api As New PluginLuaApi(Context, Lock)
        Dim Runtime As New LuaScriptRuntime(FilePath, Api.Build(), Sub(Text) Context.Log(Text, PluginLogLevel.Info))
        Dim Result As New LuaPluginRuntime(Runtime)
        Result.SyncRoot = Lock
        Return Result
    End Function

    ''' <summary>
    ''' 调用脚本中的生命周期方法。方法不存在时直接跳过。
    ''' </summary>
    Private Sub Invoke(Name As String, Args As Object())
        If Not IsAvailable Then Return
        If Not Runtime.HasFunction(Name) Then Return
        SyncLock SyncRoot
            Runtime.Interpreter.ResetExecutionState()
            Runtime.Interpreter.Invoke(Runtime.Scope.GetValue(Name), Args, 0)
        End SyncLock
    End Sub

    Public Sub InvokeOnLoad()
        Invoke("OnLoad", New Object() {})
    End Sub

    Public Sub InvokeOnUnload()
        Invoke("OnUnload", New Object() {})
    End Sub

    ''' <summary>
    ''' 把钩子事件转发到脚本中的同名方法。
    ''' </summary>
    Public Sub InvokeHook(Hook As PluginHook, Args As PluginEventArgs)
        Select Case Hook
            Case PluginHook.AppReady
                Invoke("OnAppReady", New Object() {})
            Case PluginHook.PageChanged
                Invoke("OnPageChanged", New Object() {If(Args.Data Is Nothing, 0.0, LuaUtils.ToNumber(Args.Data)), CDbl(Args.SubType)})
            Case PluginHook.GameLaunch
                Invoke("OnGameLaunch", New Object() {If(Args.Data IsNot Nothing, Args.Data.ToString(), Nothing)})
            Case PluginHook.GameStarted
                Invoke("OnGameStarted", New Object() {If(Args.Data IsNot Nothing, Args.Data.ToString(), Nothing)})
            Case PluginHook.GameStopped
                Invoke("OnGameStopped", New Object() {If(Args.Data IsNot Nothing, Args.Data.ToString(), Nothing)})
            Case PluginHook.GameCrashed
                Invoke("OnGameCrashed", New Object() {If(Args.Data IsNot Nothing, Args.Data.ToString(), Nothing)})
            Case PluginHook.VersionChanged
                Invoke("OnVersionChanged", New Object() {If(Args.Data IsNot Nothing, Args.Data.ToString(), Nothing)})
            Case PluginHook.Shutdown
                Invoke("OnShutdown", New Object() {})
        End Select
    End Sub

End Class