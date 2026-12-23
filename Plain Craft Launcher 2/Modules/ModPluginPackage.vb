Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Windows
Imports System.Windows.Markup
Imports System.Xml

''' <summary>
''' 插件包清单（plugin.json）中声明的一个页面。
''' </summary>
Public Class PluginPageDeclaration
    ''' <summary>
    ''' 页面 ID，只需在同一个插件内唯一。
    ''' </summary>
    Public Property Id As String
    ''' <summary>
    ''' 页面标题，显示在启动器标题栏与插件管理页面中。
    ''' </summary>
    Public Property Title As String
    ''' <summary>
    ''' 页面 XAML 文件在插件包内的相对路径。
    ''' </summary>
    Public Property File As String
    ''' <summary>
    ''' 页面中负责「返回顶部」的滚动控件名称，可以为空。
    ''' </summary>
    Public Property Scroll As String
End Class

''' <summary>
''' 插件包清单中声明的一个动作。动作用纯 JSON 描述，无需编写代码。
''' </summary>
Public Class PluginActionDeclaration
    ''' <summary>
    ''' 动作类型，例如 hint、log、navigate、openUrl、msgBox、setSetting、runCommand。
    ''' </summary>
    Public Property Kind As String
    Public Property Text As String
    Public Property Title As String
    Public Property Page As String
    Public Property Url As String
    Public Property Key As String
    Public Property Value As String
    Public Property Command As String
    ''' <summary>
    ''' 提示颜色，仅 hint 使用，可取 blue、green、red。
    ''' </summary>
    Public Property Type As String
    ''' <summary>
    ''' 日志等级，仅 log 使用，可取 trace、info、warn、error。
    ''' </summary>
    Public Property Level As String
End Class

''' <summary>
''' 插件包清单，对应插件包中的 plugin.json。
''' </summary>
Public Class PluginManifest
    Public Property Id As String
    Public Property Name As String
    Public Property Version As String
    Public Property Author As String
    Public Property Description As String
    ''' <summary>
    ''' 脚本文件在插件包内的相对路径，可以为空。以 .lua 结尾时会被当作 Lua 脚本。
    ''' </summary>
    Public Property Script As String
    ''' <summary>
    ''' Lua 脚本文件在插件包内的相对路径，可以为空。
    ''' </summary>
    Public Property Lua As String
    Public Property Pages As New List(Of PluginPageDeclaration)
    ''' <summary>
    ''' 钩子名称到动作列表的映射。
    ''' </summary>
    Public Property Hooks As New Dictionary(Of String, List(Of PluginActionDeclaration))(StringComparer.OrdinalIgnoreCase)
End Class

''' <summary>
''' 插件包（.wclp）的读取、解压与动作执行。
''' </summary>
Public Class PluginPackage

    ''' <summary>
    ''' 插件包清单文件的固定名称。
    ''' </summary>
    Public Const ManifestFileName As String = "plugin.json"

    ''' <summary>
    ''' 读取插件包中的清单。不是有效插件包时返回 Nothing。
    ''' </summary>
    Public Shared Function ReadManifest(PackageFile As String) As PluginManifest
        Using Archive As ZipArchive = ZipFile.OpenRead(PackageFile)
            Dim Entry = Archive.Entries.FirstOrDefault(Function(e) String.Equals(e.FullName.Replace("/"c, "\"c), ManifestFileName, StringComparison.OrdinalIgnoreCase))
            If Entry Is Nothing Then Return Nothing
            Using Reader As New StreamReader(Entry.Open(), Text.Encoding.UTF8)
                Return ParseManifest(Reader.ReadToEnd())
            End Using
        End Using
    End Function

    ''' <summary>
    ''' 解析清单文本。
    ''' </summary>
    Public Shared Function ParseManifest(Text As String) As PluginManifest
        Dim Obj As JObject = JObject.Parse(Text)
        Dim Result As New PluginManifest With {
            .Id = ReadString(Obj, "id"),
            .Name = ReadString(Obj, "name"),
            .Version = ReadString(Obj, "version"),
            .Author = ReadString(Obj, "author"),
            .Description = ReadString(Obj, "description"),
            .Script = ReadString(Obj, "script"),
            .Lua = ReadString(Obj, "lua")
        }
        Dim Pages As JArray = TryCast(Obj("pages"), JArray)
        If Pages IsNot Nothing Then
            For Each Token In Pages
                Dim Item As JObject = TryCast(Token, JObject)
                If Item Is Nothing Then Continue For
                Result.Pages.Add(New PluginPageDeclaration With {
                    .Id = ReadString(Item, "id"),
                    .Title = ReadString(Item, "title"),
                    .File = ReadString(Item, "file"),
                    .Scroll = ReadString(Item, "scroll")
                })
            Next
        End If
        Dim Hooks As JObject = TryCast(Obj("hooks"), JObject)
        If Hooks IsNot Nothing Then
            For Each Prop In Hooks.Properties()
                Dim Actions As JArray = TryCast(Prop.Value, JArray)
                If Actions Is Nothing Then Continue For
                Dim List As New List(Of PluginActionDeclaration)
                For Each Token In Actions
                    Dim Item As JObject = TryCast(Token, JObject)
                    If Item Is Nothing Then Continue For
                    List.Add(New PluginActionDeclaration With {
                        .Kind = ReadString(Item, "do"),
                        .Text = ReadString(Item, "text"),
                        .Title = ReadString(Item, "title"),
                        .Page = ReadString(Item, "page"),
                        .Url = ReadString(Item, "url"),
                        .Key = ReadString(Item, "key"),
                        .Value = ReadString(Item, "value"),
                        .Command = ReadString(Item, "command"),
                        .Type = ReadString(Item, "type"),
                        .Level = ReadString(Item, "level")
                    })
                Next
                If List.Count > 0 Then Result.Hooks(Prop.Name) = List
            Next
        End If
        Return Result
    End Function

    Private Shared Function ReadString(Obj As JObject, Key As String) As String
        Dim Token = Obj(Key)
        If Token Is Nothing OrElse Token.Type = JTokenType.Null Then Return Nothing
        Return Token.ToString()
    End Function

    ''' <summary>
    ''' 把插件包解压到指定文件夹。目标文件夹会被清空后重建。
    ''' </summary>
    Public Shared Sub ExtractPackage(PackageFile As String, TargetFolder As String)
        If DirectoryUtils.Exists(TargetFolder) Then DirectoryUtils.Delete(TargetFolder)
        DirectoryUtils.Create(TargetFolder)
        Using Archive As ZipArchive = ZipFile.OpenRead(PackageFile)
            For Each Entry In Archive.Entries
                Dim Name As String = Entry.FullName.Replace("/"c, "\"c)
                If String.IsNullOrWhiteSpace(Name) OrElse Name.EndsWith("\", StringComparison.Ordinal) Then Continue For
                If Name.Contains("..") Then Continue For
                Dim Dest As String = Path.Combine(TargetFolder, Name)
                DirectoryUtils.Create(Path.GetDirectoryName(Dest))
                Entry.ExtractToFile(Dest, True)
            Next
        End Using
    End Sub

    ''' <summary>
    ''' 在指定位置生成一个示例插件包，用于演示插件格式与 API。
    ''' </summary>
    Public Shared Sub CreateSamplePackage(PackageFile As String)
        DirectoryUtils.Create(Path.GetDirectoryName(PackageFile))
        If File.Exists(PackageFile) Then File.Delete(PackageFile)
        Using Archive As ZipArchive = ZipFile.Open(PackageFile, ZipArchiveMode.Create)
            AddTextEntry(Archive, ManifestFileName, SampleManifest)
            AddTextEntry(Archive, "page.xaml", SamplePage.ToString())
            AddTextEntry(Archive, "main.vb", SampleScript)
            AddTextEntry(Archive, "main.lua", SampleLuaScript)
        End Using
    End Sub

    Private Shared Sub AddTextEntry(Archive As ZipArchive, Name As String, Text As String)
        Dim Entry As ZipArchiveEntry = Archive.CreateEntry(Name)
        Using Writer As New StreamWriter(Entry.Open(), New Text.UTF8Encoding(False))
            Writer.Write(Text)
        End Using
    End Sub

    ''' <summary>
    ''' 示例插件的清单，演示声明式动作、页面与脚本的组合。
    ''' </summary>
    Private Shared ReadOnly SampleManifest As String = String.Join(vbCrLf, {
        "{",
        "  ""id"": ""sample"",",
        "  ""name"": ""示例插件"",",
        "  ""version"": ""1.0.0"",",
        "  ""author"": ""WCL"",",
        "  ""description"": ""演示声明式动作、XAML 页面与 VB 脚本的组合用法，可以自由修改。"",",
        "  ""script"": ""main.vb"",",
        "  ""lua"": ""main.lua"",",
        "  ""pages"": [",
        "    { ""id"": ""main"", ""title"": ""示例页面"", ""file"": ""page.xaml"" }",
        "  ],",
        "  ""hooks"": {",
        "    ""AppReady"": [",
        "      { ""do"": ""hint"", ""text"": ""示例插件已加载"", ""type"": ""green"" }",
        "    ],",
        "    ""GameLaunch"": [",
        "      { ""do"": ""hint"", ""text"": ""即将启动 ${version}"" }",
        "    ]",
        "  }",
        "}"
    })

    ''' <summary>
    ''' 示例插件的页面，完全由插件包内的 XAML 文件提供。
    ''' </summary>
    Private Shared ReadOnly SamplePage As XElement =
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
              Margin="25,15,25,10">
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="*"/>
            </Grid.RowDefinitions>
            <Border Background="#1FFFFFFF" CornerRadius="8" Padding="21">
                <StackPanel>
                    <TextBlock FontSize="18" FontWeight="Bold" Text="示例插件"/>
                    <TextBlock Margin="0,10,0,0" FontSize="12" Opacity="0.7" TextWrapping="Wrap"
                               Text="这个页面完全来自插件包内的 page.xaml，启动器无需知道它的存在。"/>
                    <TextBlock Margin="0,6,0,0" FontSize="12" Opacity="0.7" TextWrapping="Wrap"
                               Text="页面可以直接使用 WPF 控件；需要与启动器交互时，编写 main.vb 脚本并通过 Plugin 对象调用 API。"/>
                </StackPanel>
            </Border>
            <TextBlock Grid.Row="1" Margin="0,15,0,0" FontSize="12" Opacity="0.6" TextWrapping="Wrap"
                       Text="提示：修改 plugin.json 的 pages 可以声明更多页面，在 hooks 中声明动作即可响应启动器事件。"/>
        </Grid>

    ''' <summary>
    ''' 示例插件的脚本，演示公开 API 的用法。
    ''' </summary>
    Private Shared ReadOnly SampleScript As String = String.Join(vbCrLf, {
        "' 插件脚本使用 VB 语法编写，加载时在内存中编译，无需提前编译为 dll。",
        "' 通过全局的 Plugin 对象调用启动器公开 API。",
        "",
        "Public Sub OnLoad()",
        "    Plugin.Hint(""示例插件脚本已加载"", ""green"")",
        "End Sub",
        "",
        "Public Sub OnUnload()",
        "    Plugin.Log(""示例插件已卸载"")",
        "End Sub",
        "",
        "Public Sub OnGameLaunch(VersionName As String)",
        "    Plugin.Log(""即将启动版本："" & VersionName)",
        "End Sub",
        "",
        "Public Sub OnPageChanged(Page As Integer, SubType As Integer)",
        "    Plugin.Log(""页面切换："" & Page & "" / "" & SubType)",
        "End Sub"
    })

    ''' <summary>
    ''' 示例插件的 Lua 脚本，演示 Lua 扩展的写法。
    ''' Lua 与 VB 脚本可以同时存在于一个插件包中，共用同一个 Plugin 对象 API。
    ''' </summary>
    Private Shared ReadOnly SampleLuaScript As String = String.Join(vbCrLf, {
        "-- 插件脚本也可以使用 Lua 语法编写，加载时直接执行，无需编译。",
        "-- 全局的 Plugin 表提供与 VB 脚本完全一致的能力。",
        "",
        "local Count = 0",
        "",
        "function OnLoad()",
        "    Plugin.log(""Lua 脚本已加载："" .. Plugin.name)",
        "    Plugin.registerHook(""GameStarted"", function(VersionName)",
        "        Plugin.hint(""游戏已启动："" .. tostring(VersionName), ""green"")",
        "    end)",
        "end",
        "",
        "function OnUnload()",
        "    Plugin.log(""Lua 脚本已卸载"")",
        "end",
        "",
        "function OnGameLaunch(VersionName)",
        "    Count = Count + 1",
        "    Plugin.log(string.format(""第 %d 次启动版本 %s"", Count, tostring(VersionName)))",
        "end",
        "",
        "function OnPageChanged(Page, SubType)",
        "    Plugin.log(""页面切换："" .. tostring(Page) .. "" / "" .. tostring(SubType))",
        "end"
    })

    ''' <summary>
    ''' 把插件包中的 XAML 文件加载为页面。
    ''' 页面中可以用 xmlns:local="clr-namespace:PCL" 直接引用启动器的控件（如 MyCard、MyButton），
    ''' 也可以用相对路径引用插件包内的图片等资源。
    ''' </summary>
    Public Shared Function CreateXamlPage(Entry As PluginPageInfo) As MyPageRight
        Dim Text As String = FileUtils.TryReadAsString(Entry.XamlFile)
        If String.IsNullOrWhiteSpace(Text) Then Throw New Exception($"页面文件为空或不存在：{Entry.XamlFile}")
        '为简写命名空间自动补全程序集名，插件无需知道启动器的程序集名称
        Dim AssemblyName As String = GetType(PluginPackage).Assembly.GetName().Name
        Text = Text.Replace("clr-namespace:PCL""", $"clr-namespace:PCL;assembly={AssemblyName}""")
        Text = Text.Replace("clr-namespace:PCL'", $"clr-namespace:PCL;assembly={AssemblyName}'")
        Dim Element As UIElement
        Dim Context As New ParserContext With {.BaseUri = New Uri(Entry.XamlFile)}
        Using Stream As New MemoryStream(System.Text.Encoding.UTF8.GetBytes(Text))
            Element = TryCast(XamlReader.Load(Stream, Context), UIElement)
        End Using
        If Element Is Nothing Then Throw New Exception("页面 XAML 的根元素必须是 UIElement，例如 Grid 或 UserControl")
        Dim Page As New MyPageRight With {.Child = Element}
        If Not String.IsNullOrWhiteSpace(Entry.Scroll) Then Page.PanScroll = Entry.Scroll
        Return Page
    End Function

    ''' <summary>
    ''' 执行清单中声明的一组动作。
    ''' </summary>
    Public Shared Sub RunActions(Info As PluginInfo, Actions As List(Of PluginActionDeclaration), Args As PluginEventArgs)
        For Each Action In Actions
            Try
                ExecuteAction(Info, Action, Args)
            Catch ex As Exception
                Logger.Warn(ex, $"插件动作执行失败（{Info.Name} / {Action.Kind}）")
            End Try
        Next
    End Sub

    Private Shared Sub ExecuteAction(Info As PluginInfo, Action As PluginActionDeclaration, Args As PluginEventArgs)
        Dim Text As String = FormatText(Action.Text, Info, Args)
        Select Case LCase(If(Action.Kind, ""))
            Case "hint"
                Info.Context.Hint(Text, ParseHintType(Action.Type))
            Case "log"
                Info.Context.Log(Text, ParseLogLevel(Action.Level))
            Case "navigate"
                ModPlugin.Navigate(FormatText(Action.Page, Info, Args))
            Case "openurl"
                OpenWebsite(FormatText(Action.Url, Info, Args))
            Case "msgbox"
                Info.Context.MsgBox(Text, FormatText(Action.Title, Info, Args))
            Case "setSetting"
                Info.Context.SetSetting(Action.Key, FormatText(Action.Value, Info, Args))
            Case "runCommand"
                Process.Start(FormatText(Action.Command, Info, Args))
            Case Else
                Logger.Warn($"插件声明了未知的动作：{Action.Kind}（{Info.Name}）")
        End Select
    End Sub

    ''' <summary>
    ''' 把动作文本中的占位符替换为实际内容。
    ''' 支持 ${plugin}、${version}（GameLaunch、GameStarted、GameStopped、GameCrashed、VersionChanged）、
    ''' ${page} 与 ${subType}（仅 PageChanged）。
    ''' </summary>
    Private Shared Function FormatText(Text As String, Info As PluginInfo, Args As PluginEventArgs) As String
        If Text Is Nothing Then Return Nothing
        Dim Result As String = Text.Replace("${plugin}", If(Info?.Name, ""))
        If Args IsNot Nothing Then
            Select Case Args.Hook
                Case PluginHook.GameLaunch, PluginHook.GameStarted, PluginHook.GameStopped, PluginHook.GameCrashed, PluginHook.VersionChanged
                    Result = Result.Replace("${version}", If(Args.Data Is Nothing, "", CStr(Args.Data)))
                Case PluginHook.PageChanged
                    Result = Result.Replace("${page}", CStr(Args.Data)).Replace("${subType}", CStr(Args.SubType))
            End Select
        End If
        Return Result
    End Function

    Private Shared Function ParseHintType(Type As String) As HintType
        Select Case LCase(If(Type, ""))
            Case "green"
                Return HintType.Green
            Case "red"
                Return HintType.Red
            Case Else
                Return HintType.Blue
        End Select
    End Function

    Private Shared Function ParseLogLevel(Level As String) As PluginLogLevel
        Select Case LCase(If(Level, ""))
            Case "trace"
                Return PluginLogLevel.Trace
            Case "warn"
                Return PluginLogLevel.Warn
            Case "error"
                Return PluginLogLevel.Error
            Case Else
                Return PluginLogLevel.Info
        End Select
    End Function

End Class