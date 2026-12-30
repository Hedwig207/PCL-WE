Public Class PageDownloadPlugin

    ''' <summary>
    ''' 插件索引所在的仓库，社区上传的插件都会登记在这里。
    ''' </summary>
    Private Const PluginRepo As String = "Hedwig207/PCL-WE-plugins"
    Private Const PluginIndexBranch As String = "main"
    Private Const PluginIndexPath As String = "index.json"
    Private Const PluginRepoUrl As String = "https://github.com/" & PluginRepo
    ''' <summary>
    ''' 备用索引来源：主仓库尚未建立时回退到服务中枢仓库。
    ''' </summary>
    Private Const PluginBackupRepo As String = ModSecret.PclWeServiceRepo
    Private Const PluginBackupIndexPath As String = "plugins/index.json"


    Private IsInit As Boolean = False
    Private IsLoading As Boolean = False
    Private ReadOnly Entries As New List(Of PluginIndexEntry)

    ''' <summary>
    ''' 内置示例插件。远端索引不可用时也能提供一个可直接安装的样例，方便了解插件能做什么。
    ''' </summary>
    Private ReadOnly BuiltinEntry As New PluginIndexEntry With {
        .Id = "sample",
        .Name = "示例插件",
        .Version = "1.0.0",
        .Author = "PCL WE",
        .Description = "启动器内置的示例插件，演示 XAML 页面、VB 脚本与声明式钩子的写法。安装后可以在插件管理里查看，也可以解压出来照着写自己的插件。",
        .Homepage = PluginRepoUrl,
        .IsBuiltIn = True
    }

    Private Sub PageDownloadPlugin_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsInit Then Return
        IsInit = True
        LabRepo.Text = "插件仓库：" & PluginRepoUrl
        PanBack.ScrollToHome()
        ReloadIndex()
    End Sub

#Region "索引加载"

    Private Sub BtnRefresh_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnRefresh.Click
        ReloadIndex()
    End Sub

    ''' <summary>
    ''' 在后台线程拉取插件索引，完成后回到 UI 线程渲染列表。
    ''' </summary>
    Friend Sub ReloadIndex()
        If IsLoading Then Return
        IsLoading = True
        Load.Visibility = Visibility.Visible
        LabStatus.Text = "正在获取插件列表……"
        RunInNewThread(
            Sub()
                Dim Message As String = ""
                Dim Result As List(Of PluginIndexEntry) = FetchIndex(Message)
                RunInUi(
                    Sub()
                        IsLoading = False
                        Load.Visibility = Visibility.Collapsed
                        Entries.Clear()
                        If Result IsNot Nothing Then Entries.AddRange(Result)
                        Entries.Add(BuiltinEntry)
                        If String.IsNullOrEmpty(Message) AndAlso Result IsNot Nothing AndAlso Result.Count = 0 Then Message = "仓库里还没有社区插件，可以先体验下面的内置示例，也欢迎把你的插件提交到仓库。"
                        ShowEntries(Message)
                    End Sub)
            End Sub, "PluginIndexFetch", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 获取插件索引文本，先试主仓库，失败后回退到服务中枢仓库。
    ''' </summary>
    Private Function FetchIndex(ByRef Message As String) As List(Of PluginIndexEntry)
        Dim Sources As New List(Of KeyValuePair(Of String, String)) From {
            New KeyValuePair(Of String, String)(PluginRepo, PluginIndexPath),
            New KeyValuePair(Of String, String)(PluginBackupRepo, PluginBackupIndexPath)
        }
        For Each Source In Sources
            Dim Text As String = FetchIndexText(Source.Key, Source.Value)
            If String.IsNullOrWhiteSpace(Text) Then Continue For
            Try
                Return ParseIndex(Text)
            Catch ex As Exception
                Logger.Warn(ex, $"插件索引解析失败（{Source.Key}）")
            End Try
        Next
        Message = $"暂时无法获取插件列表，请稍后重试，或直接前往 {PluginRepoUrl} 手动下载插件包。"
        Return Nothing
    End Function

    Private Function FetchIndexText(Repo As String, Path As String) As String
        Dim Headers As String(,) = New String(,) {{"User-Agent", ModSecret.PclWeUserAgent}}
        Dim RawUrl As String = $"https://raw.githubusercontent.com/{Repo}/{PluginIndexBranch}/{Path}"
        Try
            Return NetRequestByClient(RawUrl, Headers:=Headers, RequireJson:=True, Timeout:=12000, MakeLog:=False)
        Catch ex As Exception
            Logger.Warn(ex, $"从 raw 地址获取插件索引失败（{Repo}），尝试改用 CDN")
        End Try
        Try
            Dim CdnUrl As String = $"https://cdn.jsdelivr.net/gh/{Repo}@{PluginIndexBranch}/{Path}"
            Return NetRequestByClient(CdnUrl, Headers:=Headers, RequireJson:=True, Timeout:=12000, MakeLog:=False)
        Catch ex As Exception
            Logger.Warn(ex, $"从 CDN 获取插件索引失败（{Repo}），尝试改用 GitHub API")
        End Try
        Try
            Dim ApiUrl As String = $"https://api.github.com/repos/{Repo}/contents/{Path}?ref={PluginIndexBranch}"
            Dim Json As JObject = JObject.Parse(NetRequestByClient(ApiUrl, Headers:=Headers, RequireJson:=True,
                    Accept:="application/vnd.github+json", Timeout:=12000, MakeLog:=False))
            Dim Content As String = Json("content")?.ToString
            If String.IsNullOrEmpty(Content) Then Return ""
            Return Encoding.UTF8.GetString(Convert.FromBase64String(Content.Replace(vbLf, "").Replace(vbCr, "")))
        Catch ex As Exception
            Logger.Warn(ex, $"通过 GitHub API 获取插件索引失败（{Repo}）")
        End Try
        Return ""
    End Function

    ''' <summary>
    ''' 解析索引文本，支持数组形式与 { "plugins": [...] } 对象形式。
    ''' </summary>
    Private Function ParseIndex(Text As String) As List(Of PluginIndexEntry)
        Dim Token As JToken = JToken.Parse(Text)
        Dim Nodes As JArray = Nothing
        If Token.Type = JTokenType.Array Then
            Nodes = CType(Token, JArray)
        Else
            Dim Obj As JObject = TryCast(Token, JObject)
            If Obj IsNot Nothing Then Nodes = TryCast(Obj("plugins"), JArray)
        End If
        Dim Result As New List(Of PluginIndexEntry)
        If Nodes Is Nothing Then Return Result
        For Each Item In Nodes
            Dim Obj As JObject = TryCast(Item, JObject)
            If Obj Is Nothing Then Continue For
            Dim Entry As New PluginIndexEntry With {
                .Id = Obj.Value(Of String)("id"),
                .Name = Obj.Value(Of String)("name"),
                .Version = Obj.Value(Of String)("version"),
                .Author = Obj.Value(Of String)("author"),
                .Description = Obj.Value(Of String)("description"),
                .Url = Obj.Value(Of String)("file"),
                .Homepage = Obj.Value(Of String)("homepage")
            }
            Dim SizeToken As JToken = Obj("size")
            If SizeToken IsNot Nothing AndAlso SizeToken.Type = JTokenType.Integer Then Entry.Size = SizeToken.ToObject(Of Long)()
            If String.IsNullOrWhiteSpace(Entry.Name) Then Entry.Name = Entry.FileName
            If String.IsNullOrWhiteSpace(Entry.Url) Then Continue For
            Result.Add(Entry)
        Next
        Return Result
    End Function

#End Region

#Region "列表渲染"

    Private Sub TextSearch_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TextSearch.TextChanged
        If Not IsInit Then Return
        ShowEntries("")
    End Sub

    ''' <summary>
    ''' 按当前搜索词渲染插件列表。
    ''' </summary>
    Private Sub ShowEntries(Message As String)
        PanPlugins.Children.Clear()
        LabStatus.Text = Message
        Dim Key As String = If(TextSearch Is Nothing, "", TextSearch.Text.Trim())
        Dim Shown As List(Of PluginIndexEntry) = Entries
        If Key <> "" Then
            Shown = Entries.Where(Function(E) E.Match(Key)).ToList()
        End If
        LabCount.Text = If(Entries.Count = 0, "", $"共 {Shown.Count} 个插件")
        If Shown.Count = 0 Then
            PanEmpty.Visibility = Visibility.Visible
            Return
        End If
        PanEmpty.Visibility = Visibility.Collapsed
        For Each Entry In Shown
            PanPlugins.Children.Add(BuildCard(Entry))
        Next
    End Sub

    Private Function BuildCard(Entry As PluginIndexEntry) As MyCard
        Dim Card As New MyCard With {
            .Title = $"{Entry.Name} {Entry.Version}".Trim(),
            .Margin = New Thickness(0, 0, 0, 15)
        }
        Dim Stack As New StackPanel With {.Margin = New Thickness(21, 40, 21, 16)}

        '作者、大小与安装状态
        Dim Header As New StackPanel With {.Orientation = Orientation.Horizontal}
        Dim IsInstalled As Boolean = Entry.IsInstalled()
        Dim LabState As New TextBlock With {
            .Text = If(IsInstalled, "已安装", "未安装"),
            .FontSize = 11,
            .FontWeight = FontWeights.Bold,
            .VerticalAlignment = VerticalAlignment.Center
        }
        LabState.Foreground = New SolidColorBrush(If(IsInstalled, Color.FromRgb(&H2F, &HA0, &H50), Color.FromRgb(&H80, &H80, &H80)))
        Header.Children.Add(LabState)
        Dim Info As String = ""
        If Not String.IsNullOrWhiteSpace(Entry.Author) Then Info &= " · 作者 " & Entry.Author
        If Entry.IsBuiltIn Then Info &= " · 内置示例"
        If Entry.Size > 0 Then Info &= " · " & Entry.SizeText
        If Info <> "" Then
            Dim LabInfo As New TextBlock With {
                .Text = Info,
                .FontSize = 11,
                .Opacity = 0.6,
                .VerticalAlignment = VerticalAlignment.Center
            }
            Header.Children.Add(LabInfo)
        End If
        Stack.Children.Add(Header)

        '说明
        If Not String.IsNullOrWhiteSpace(Entry.Description) Then
            Dim LabDesc As New TextBlock With {
                .Text = Entry.Description,
                .FontSize = 12,
                .Opacity = 0.75,
                .TextWrapping = TextWrapping.Wrap,
                .Margin = New Thickness(0, 10, 0, 0)
            }
            Stack.Children.Add(LabDesc)
        End If

        '操作按钮
        Dim PanButtons As New WrapPanel With {.Margin = New Thickness(0, 14, 0, 0)}
        Dim BtnInstall As New MyButton With {
            .Text = If(IsInstalled, "重新安装", "安装到启动器"),
            .Height = 40,
            .Padding = New Thickness(16, 0, 16, 0),
            .Margin = New Thickness(0, 0, 8, 8),
            .ColorType = If(IsInstalled, MyButton.ColorState.Normal, MyButton.ColorState.Highlight)
        }
        AddHandler BtnInstall.Click, Sub(sender As Object, e As MouseButtonEventArgs) InstallPlugin(Entry, BtnInstall)
        PanButtons.Children.Add(BtnInstall)
        If Not String.IsNullOrWhiteSpace(Entry.Homepage) Then
            Dim BtnHome As New MyButton With {
                .Text = "项目主页",
                .Height = 40,
                .Padding = New Thickness(16, 0, 16, 0),
                .Margin = New Thickness(0, 0, 8, 8),
                .ColorType = MyButton.ColorState.Normal
            }
            AddHandler BtnHome.Click, Sub(sender As Object, e As MouseButtonEventArgs) OpenWebsite(Entry.Homepage)
            PanButtons.Children.Add(BtnHome)
        End If
        Stack.Children.Add(PanButtons)

        Card.Children.Add(Stack)
        Return Card
    End Function

#End Region

#Region "安装与操作"

    ''' <summary>
    ''' 下载插件包到插件文件夹，并在 UI 线程重新扫描插件。
    ''' </summary>
    Private Sub InstallPlugin(Entry As PluginIndexEntry, Btn As MyButton)
        If Btn.IsEnabled = False Then Return
        If Entry.IsBuiltIn Then
            InstallBuiltin(Entry, Btn)
            Return
        End If
        If String.IsNullOrWhiteSpace(Entry.Url) Then
            Hint("该插件没有提供下载地址", HintType.Red)
            Return
        End If
        Btn.IsEnabled = False
        Btn.Text = "正在下载……"
        Hint($"开始下载插件：{Entry.Name}", Log:=False)
        RunInNewThread(
            Sub()
                Try
                    DirectoryUtils.Create(ModPlugin.Folder)
                    Dim Target As String = ModPlugin.Folder & Entry.FileName
                    DownloadPackage(Entry.Url, Target)
                    RunInUi(
                        Sub()
                            Try
                                ModPlugin.Rescan()
                                Hint($"插件 {Entry.Name} 安装完成，可在插件管理中查看", HintType.Green)
                            Catch ex As Exception
                                Logger.Error(ex, $"重新扫描插件失败：{Entry.Name}")
                                Hint($"插件 {Entry.Name} 已下载，但加载失败：{ex.Message}", HintType.Red)
                            End Try
                            ShowEntries("")
                        End Sub)
                Catch ex As Exception
                    Logger.Error(ex, $"下载插件失败：{Entry.Name}")
                    Hint($"插件 {Entry.Name} 下载失败：{ex.Message}", HintType.Red)
                Finally
                    RunInUi(
                        Sub()
                            Btn.IsEnabled = True
                            Btn.Text = If(Entry.IsInstalled(), "重新安装", "安装到启动器")
                        End Sub)
                End Try
            End Sub, "PluginInstall", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 安装内置示例插件：直接由启动器在本地生成插件包。
    ''' </summary>
    Private Sub InstallBuiltin(Entry As PluginIndexEntry, Btn As MyButton)
        Btn.IsEnabled = False
        Btn.Text = "正在生成……"
        RunInNewThread(
            Sub()
                Try
                    ModPlugin.CreateSamplePackage()
                    RunInUi(
                        Sub()
                            Try
                                ModPlugin.Rescan()
                                Hint("示例插件安装完成，可在插件管理中查看", HintType.Green)
                            Catch ex As Exception
                                Logger.Error(ex, "重新扫描插件失败")
                                Hint("示例插件已生成，但加载失败：" & ex.Message, HintType.Red)
                            End Try
                            ShowEntries("")
                        End Sub)
                Catch ex As Exception
                    Logger.Error(ex, "生成示例插件失败")
                    Hint("生成示例插件失败：" & ex.Message, HintType.Red)
                Finally
                    RunInUi(
                        Sub()
                            Btn.IsEnabled = True
                            Btn.Text = If(Entry.IsInstalled(), "重新安装", "安装到启动器")
                        End Sub)
                End Try
            End Sub, "PluginInstallSample", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 下载插件包。直连地址不可用时，改用 CDN 镜像重试。
    ''' </summary>
    Private Sub DownloadPackage(Url As String, Target As String)
        Try
            NetDownloadByLoader(Url, Target)
            Return
        Catch ex As Exception
            Logger.Warn(ex, $"直连下载插件包失败，尝试改用 CDN：{Url}")
        End Try
        Dim Mirror As String = GetMirrorUrl(Url)
        If Mirror Is Nothing Then Throw New Exception("下载失败，且没有可用的镜像地址")
        NetDownloadByLoader(Mirror, Target)
    End Sub

    ''' <summary>
    ''' 把 raw.githubusercontent.com 地址转换为 jsDelivr 镜像地址，无法转换时返回 Nothing。
    ''' </summary>
    Private Function GetMirrorUrl(Url As String) As String
        Const RawPrefix As String = "https://raw.githubusercontent.com/"
        If Not Url.StartsWith(RawPrefix, StringComparison.OrdinalIgnoreCase) Then Return Nothing
        Dim Parts As String() = Url.Substring(RawPrefix.Length).Split("/"c)
        If Parts.Length < 4 Then Return Nothing
        Dim Path As String = String.Join("/", Parts.Skip(3))
        Return $"https://cdn.jsdelivr.net/gh/{Parts(0)}/{Parts(1)}@{Parts(2)}/{Path}"
    End Function

    Private Sub BtnManage_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnManage.Click
        FrmMain.PageChange(FormMain.PageType.Other, FormMain.PageSubType.OtherPlugin)
    End Sub

    Private Sub BtnFolder_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnFolder.Click
        Try
            DirectoryUtils.Create(ModPlugin.Folder)
            OpenExplorer(ModPlugin.Folder)
        Catch ex As Exception
            Logger.Error(ex, "打开插件文件夹失败")
            Hint("打开插件文件夹失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnUpload_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnUpload.Click
        OpenWebsite(PluginRepoUrl)
    End Sub

#End Region

    ''' <summary>
    ''' 插件索引中的一条记录。
    ''' </summary>
    Private Class PluginIndexEntry
        Public Property Id As String
        Public Property Name As String
        Public Property Version As String
        Public Property Author As String
        Public Property Description As String
        ''' <summary>
        ''' 插件包（.wclp）的下载地址。
        ''' </summary>
        Public Property Url As String
        Public Property Homepage As String
        Public Property Size As Long
        ''' <summary>
        ''' 是否为启动器内置条目（由本地生成，不需要联网下载）。
        ''' </summary>
        Public Property IsBuiltIn As Boolean

        ''' <summary>
        ''' 插件包保存到本地时使用的文件名。
        ''' </summary>
        Public ReadOnly Property FileName As String
            Get
                If IsBuiltIn Then Return "示例插件.wclp"
                Dim Name As String = If(Url, "").Split("?"c)(0)
                Dim Index As Integer = Name.LastIndexOf("/"c)
                If Index >= 0 Then Name = Name.Substring(Index + 1)
                Name = New String(Name.Where(Function(C) Not IO.Path.GetInvalidFileNameChars().Contains(C)).ToArray())
                If String.IsNullOrWhiteSpace(Name) Then Name = If(Id, "plugin")
                If Not Name.ToLowerInvariant().EndsWith(".wclp") Then Name &= ".wclp"
                Return Name
            End Get
        End Property

        ''' <summary>
        ''' 是否已经安装到本地插件文件夹。
        ''' </summary>
        Public Function IsInstalled() As Boolean
            Dim LocalFile As String = FileName
            Return ModPlugin.Plugins.Any(Function(P) String.Equals(P.FileName, LocalFile, StringComparison.OrdinalIgnoreCase))
        End Function

        ''' <summary>
        ''' 是否匹配搜索关键词。
        ''' </summary>
        Public Function Match(Key As String) As Boolean
            If Key = "" Then Return True
            Return (Name & "").IndexOf(Key, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   (Author & "").IndexOf(Key, StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   (Description & "").IndexOf(Key, StringComparison.OrdinalIgnoreCase) >= 0
        End Function

        ''' <summary>
        ''' 便于界面展示的文件大小。
        ''' </summary>
        Public ReadOnly Property SizeText As String
            Get
                If Size <= 0 Then Return ""
                If Size < 1024 Then Return Size & " B"
                If Size < 1024 * 1024 Then Return (Size / 1024.0).ToString("F1") & " KB"
                Return (Size / 1024.0 / 1024.0).ToString("F1") & " MB"
            End Get
        End Property
    End Class

End Class