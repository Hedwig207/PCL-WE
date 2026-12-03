Public Class PageOtherLanguage

    Private IsInit As Boolean = False
    Private IsBusy As Boolean = False
    '仓库根目录中实际存在的语言代码，尚未获取时为 Nothing
    Private RemoteCodes As List(Of String) = Nothing

    Private Sub PageOtherLanguage_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsInit Then Return
        IsInit = True
        PanBack.ScrollToHome()
        LangRefreshUi()
        BuildList()
    End Sub

#Region "界面刷新"

    ''' <summary>
    ''' 刷新页面上的静态文本与当前语言提示。由语言系统在切换语言后调用。
    ''' </summary>
    Public Sub LangRefreshUi()
        Try
            CardCurrent.Title = LangText("Language.Title", "语言")
            CardList.Title = LangText("Language.List", "可选语言")
            LabIntro.Text = LangText("Language.Intro", "选择启动器使用的语言。")
            LabIntroDetail.Text = LangText("Language.IntroDetail",
                "语言包来自 GitHub 仓库，首次使用某种语言时需要先联网下载。" & vbCrLf &
                "是否启用多语言系统由 setup.ini 中的 LangEnabled 一项决定。")
            BtnDefault.Text = LangText("Language.FollowSystem", "跟随系统")
            BtnCheckUpdate.Text = LangText("Language.CheckUpdate", "检查更新")
            BtnRefreshList.Text = LangText("Language.Refresh", "刷新语言包")
            UpdateCurrentText()
        Catch ex As Exception
            Logger.Warn(ex, "刷新语言页面文本失败")
        End Try
    End Sub

    ''' <summary>
    ''' 刷新当前语言提示。
    ''' </summary>
    Private Sub UpdateCurrentText()
        Dim Prefix As String = LangText("Language.Current", "当前语言") & "："
        Dim Entry As LanguageEntry = LangGetEntry(LangSelected)
        If Entry Is Nothing Then
            LabCurrent.Text = Prefix & If(LangSelected = "", LangText("Language.FollowSystemName", "简体中文（跟随系统）"), LangSelected)
        Else
            LabCurrent.Text = Prefix & LangDisplayName(Entry.Code)
        End If
    End Sub

    ''' <summary>
    ''' 重建语言列表。
    ''' </summary>
    Private Sub BuildList()
        PanLanguages.Children.Clear()
        Dim SelectedCode As String = LangSelected
        Dim DownloadedCount As Integer = 0
        For Each Entry As LanguageEntry In SupportedLanguages
            Dim IsDownloaded As Boolean = LangIsDownloaded(Entry.Code)
            If IsDownloaded Then DownloadedCount += 1
            Dim InfoParts As New List(Of String) From {Entry.Code}
            If String.Equals(Entry.Code, SelectedCode, StringComparison.OrdinalIgnoreCase) Then
                InfoParts.Add(LangText("Language.InUse", "正在使用"))
            ElseIf IsDownloaded Then
                InfoParts.Add(LangText("Language.Downloaded", "已下载"))
            ElseIf RemoteCodes IsNot Nothing AndAlso Not LangRemoteHas(Entry.Code) Then
                InfoParts.Add(LangText("Language.Missing", "仓库中暂无该语言"))
            Else
                InfoParts.Add(LangText("Language.NotDownloaded", "未下载，点击下载"))
            End If
            Dim Item As New MyListItem With {
                .SnapsToDevicePixels = True,
                .Title = Entry.NativeName,
                .Info = InfoParts.Join(" · "),
                .Height = 42,
                .Type = MyListItem.CheckType.RadioBox,
                .Tag = Entry
            }
            If String.Equals(Entry.Code, SelectedCode, StringComparison.OrdinalIgnoreCase) Then Item.SetChecked(True, False, False)
            AddHandler Item.Click, AddressOf Item_Click
            PanLanguages.Children.Add(Item)
        Next
        Dim Total As Integer = SupportedLanguages.Count
        If RemoteCodes Is Nothing Then
            LabStatus.Text = String.Format(LangText("Language.StatusLocal",
                "共 {0} 种语言，已下载 {1} 种。点击任意语言即可切换，未下载的会先自动下载。"), Total, DownloadedCount)
        Else
            LabStatus.Text = String.Format(LangText("Language.StatusRemote",
                "仓库中共有 {0} 种语言，本地已下载 {1} 种。点击任意语言即可切换，未下载的会先自动下载。"), LangRemoteCount(), DownloadedCount)
        End If
    End Sub

    Private Function LangRemoteHas(Code As String) As Boolean
        If RemoteCodes Is Nothing Then Return True
        Return RemoteCodes.Any(Function(C) String.Equals(C, Code, StringComparison.OrdinalIgnoreCase))
    End Function

    Private Function LangRemoteCount() As Integer
        If RemoteCodes Is Nothing Then Return SupportedLanguages.Count
        Dim Result As Integer = 0
        For Each Entry As LanguageEntry In SupportedLanguages
            If LangRemoteHas(Entry.Code) Then Result += 1
        Next
        Return Result
    End Function

#End Region

#Region "操作"

    ''' <summary>
    ''' 从仓库获取语言列表，用于标记哪些语言当前可以下载。
    ''' </summary>
    Private Sub BtnRefreshList_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnRefreshList.Click
        If IsBusy Then Return
        IsBusy = True
        BtnRefreshList.IsEnabled = False
        LabStatus.Text = LangText("Language.Fetching", "正在从 GitHub 获取语言列表……")
        RunInNewThread(
            Sub()
                Dim Codes As List(Of String) = Nothing
                Dim Err As String = ""
                Try
                    Codes = LangFetchRemoteCodes()
                Catch ex As Exception
                    Err = ex.Message
                End Try
                RunInUi(
                    Sub()
                        IsBusy = False
                        BtnRefreshList.IsEnabled = True
                        If Codes Is Nothing Then
                            LabStatus.Text = String.Format(LangText("Language.FetchFailed", "获取语言列表失败：{0}"), Err)
                            Hint(LangText("Language.FetchFailedHint", "获取语言列表失败，请检查网络后重试"), HintType.Red, Log:=False)
                            Return
                        End If
                        RemoteCodes = Codes
                        BuildList()
                        Hint(String.Format(LangText("Language.Fetched", "已从仓库获取到 {0} 种语言"), Codes.Count), Log:=False)
                    End Sub)
            End Sub, "LanguageFetchList", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 一键检查更新：对比远端版本，自动重新下载内容已经变化的语言包。
    ''' </summary>
    Private Sub BtnCheckUpdate_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnCheckUpdate.Click
        If IsBusy Then Return
        IsBusy = True
        BtnRefreshList.IsEnabled = False
        BtnCheckUpdate.IsEnabled = False
        LabStatus.Text = LangText("Language.CheckingUpdate", "正在检查语言包更新……")
        RunInNewThread(
            Sub()
                Dim Remote As Dictionary(Of String, String) = Nothing
                Dim Stale As List(Of String) = Nothing
                Dim Err As String = ""
                Try
                    Remote = LangGetRemoteShas()
                    Stale = LangGetStaleCodes(Remote)
                Catch ex As Exception
                    Err = ex.Message
                End Try
                RunInUi(
                    Sub()
                        If Remote Is Nothing Then
                            FinishCheckUpdate()
                            LabStatus.Text = String.Format(LangText("Language.UpdateCheckFailed", "检查语言包更新失败：{0}"), Err)
                            Hint(LangText("Language.UpdateCheckFailedHint", "检查更新失败，请检查网络后重试"), HintType.Red, Log:=False)
                            Return
                        End If
                        RemoteCodes = Remote.Keys.ToList()
                        If Stale.Count = 0 Then
                            FinishCheckUpdate()
                            BuildList()
                            LabStatus.Text = LangText("Language.UpToDate", "所有已下载的语言包均为最新版本")
                            Hint(LabStatus.Text, Log:=False)
                            Return
                        End If
                        '存在过期语言包，逐个重新下载
                        RunInNewThread(
                            Sub()
                                Dim Failed As New List(Of String)
                                For Each Code As String In Stale
                                    RunInUi(Sub() LabStatus.Text = String.Format(LangText("Language.UpdatingPack", "正在更新 {0} 语言包……"), LangDisplayName(Code)))
                                    Try
                                        LangDownload(Code)
                                    Catch ex As Exception
                                        Failed.Add(Code)
                                        Logger.Warn(ex, $"更新语言包 {Code} 失败")
                                    End Try
                                Next
                                RunInUi(Sub() FinishUpdatePacks(Stale, Failed))
                            End Sub, "LanguageUpdatePacks", ThreadPriority.BelowNormal)
                    End Sub)
            End Sub, "LanguageCheckUpdate", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 结束检查更新的忙碌状态。
    ''' </summary>
    Private Sub FinishCheckUpdate()
        IsBusy = False
        BtnRefreshList.IsEnabled = True
        BtnCheckUpdate.IsEnabled = True
    End Sub

    ''' <summary>
    ''' 语言包更新结束后刷新界面并给出提示。
    ''' </summary>
    Private Sub FinishUpdatePacks(Updated As List(Of String), Failed As List(Of String))
        IsBusy = False
        BtnRefreshList.IsEnabled = True
        BtnCheckUpdate.IsEnabled = True
        If LangSelected <> "" AndAlso Updated.Any(Function(C) String.Equals(C, LangSelected, StringComparison.OrdinalIgnoreCase)) Then LangLoad(LangSelected)
        BuildList()
        LangRefreshUi()
        Dim Succeeded As Integer = Updated.Count - Failed.Count
        If Failed.Count = 0 Then
            LabStatus.Text = String.Format(LangText("Language.UpdateDone", "已更新 {0} 个语言包"), Succeeded)
            Hint(LabStatus.Text, Log:=False)
        Else
            LabStatus.Text = String.Format(LangText("Language.UpdateFailed", "已更新 {0} 个语言包，{1} 个更新失败：{2}"), Succeeded, Failed.Count, Failed.Join(", "))
            Hint(String.Format(LangText("Language.UpdateFailedHint", "有 {0} 个语言包更新失败"), Failed.Count), HintType.Red)
        End If
    End Sub

    ''' <summary>
    ''' 恢复为跟随系统（简体中文）。
    ''' </summary>
    Private Sub BtnDefault_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnDefault.Click
        If IsBusy Then Return
        If LangSelected = "" Then
            Hint(LangText("Language.AlreadyDefault", "当前已经是跟随系统"), Log:=False)
            Return
        End If
        LangSwitch("")
        LangRefreshUi()
        BuildList()
        Hint(LangText("Language.SwitchedDefault", "已切换为跟随系统（简体中文）"))
    End Sub

    Private Sub Item_Click(sender As Object, e As MouseButtonEventArgs)
        Dim Entry As LanguageEntry = TryCast(CType(sender, MyListItem).Tag, LanguageEntry)
        If Entry Is Nothing Then Return
        SelectLanguage(Entry)
    End Sub

    ''' <summary>
    ''' 选择某种语言：已下载则直接切换，未下载则先下载再切换。
    ''' </summary>
    Private Sub SelectLanguage(Entry As LanguageEntry)
        If IsBusy Then Return
        If LangIsDownloaded(Entry.Code) Then
            ApplyLanguage(Entry)
            Return
        End If
        IsBusy = True
        LabStatus.Text = String.Format(LangText("Language.Downloading", "正在下载 {0} 语言包……"), Entry.NativeName)
        RunInNewThread(
            Sub()
                Dim Err As String = ""
                Try
                    LangDownload(Entry.Code)
                Catch ex As Exception
                    Err = ex.Message
                End Try
                RunInUi(
                    Sub()
                        IsBusy = False
                        If Err <> "" Then
                            LabStatus.Text = String.Format(LangText("Language.DownloadFailed", "下载 {0} 语言包失败：{1}"), Entry.NativeName, Err)
                            Hint(String.Format(LangText("Language.DownloadFailedHint", "下载 {0} 语言包失败"), Entry.NativeName), HintType.Red)
                            BuildList()
                            Return
                        End If
                        ApplyLanguage(Entry)
                    End Sub)
            End Sub, "LanguageDownload", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 应用语言并刷新界面。
    ''' </summary>
    Private Sub ApplyLanguage(Entry As LanguageEntry)
        LangSwitch(Entry.Code)
        LangRefreshUi()
        BuildList()
        Hint(String.Format(LangText("Language.Switched", "已切换语言：{0}"), Entry.NativeName))
    End Sub

#End Region

End Class