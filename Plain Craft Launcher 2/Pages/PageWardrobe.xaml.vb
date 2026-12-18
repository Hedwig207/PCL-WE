Imports Newtonsoft.Json.Linq
Imports System.Text.RegularExpressions
Imports System.Windows.Input

Public Class PageWardrobe

    '====== LittleSkin 公开接口 ======='
    Private Const ApiBase As String = "https://littleskin.cn"
    Private Const PlaceholderImage As String = "pack://application:,,,/images/Icons/NoIcon.png"

    ''' <summary>
    ''' 皮肤库中的一条记录。
    ''' </summary>
    Private Class WardrobeSkin
        Public Tid As Long
        Public Name As String
        Public Type As String
        Public Nickname As String
        Public Uploader As Long
        Public Likes As Integer
        Public Hd As Boolean
        Public Hash As String
        Public UploadTime As String
        Public Origin As String = ""
        ''' <summary>是否已经收藏在自己的衣柜里；ClosetKnown 为假时表示尚未确认。</summary>
        Public InCloset As Boolean
        Public ClosetKnown As Boolean
        ''' <summary>本机累计浏览次数，LittleSkin 接口不提供浏览数据。</summary>
        Public LocalViews As Integer
    End Class

    ''' <summary>
    ''' 账号下的一个角色。pid 是 LittleSkin 内部主键，设置纹理的接口只认它。
    ''' </summary>
    Private Class WardrobePlayer
        Public Pid As Long
        Public Name As String
    End Class

    '====== 状态 ======='
    Private IsInit As Boolean = False
    Private IsLoading As Boolean = False
    Private PageIndex As Integer = 1
    Private HasNextPage As Boolean = False
    Private Keyword As String = ""
    Private FilterType As String = ""
    Private SortType As String = "time"
    Private DetailSkin As WardrobeSkin = Nothing
    Private ListScrollOffset As Double = 0
    Private SearchTimer As Threading.DispatcherTimer
    Private IsMineLoaded As Boolean = False
    Private Shared HasTriedAutoLogin As Boolean = False
    Private Shared LastAutoLoginUser As String = ""

    '====== 初始化 ======='

    Private Sub PageWardrobe_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        RefreshCurrentSkin()
        If IsInit Then Return
        IsInit = True
        PanBack.ScrollToHome()
        RestoreLoginState()
        TryAutoLoginFromLauncher()
        ReloadList()
    End Sub

#Region "列表加载"

    ''' <summary>
    ''' 按当前的关键词、分类、排序与页码拉取皮肤列表。
    ''' </summary>
    Private Sub ReloadList()
        If IsLoading Then Return
        IsLoading = True
        PanEmpty.Visibility = Visibility.Collapsed
        BtnPrev.IsEnabled = False
        BtnNext.IsEnabled = False
        LabPage.Text = "加载中…"
        Dim ReqPage As Integer = PageIndex
        Dim ReqKeyword As String = Keyword
        Dim ReqFilter As String = FilterType
        Dim ReqSort As String = SortType
        RunInNewThread(
            Sub()
                Dim Skins As List(Of WardrobeSkin) = Nothing
                Dim HasNext As Boolean = False
                Dim ErrMsg As String = ""
                Try
                    Dim Url As String = ApiBase & "/skinlib/list?page=" & ReqPage & "&sort=" & ReqSort
                    If ReqFilter <> "" Then Url &= "&filter=" & ReqFilter
                    If ReqKeyword <> "" Then Url &= "&keyword=" & Net.WebUtility.UrlEncode(ReqKeyword)
                    Dim Raw As String = NetRequestByClient(Url, RequireJson:=True, Accept:="application/json", SimulateBrowserHeaders:=True)
                    Dim Json As JObject = JObject.Parse(Raw)
                    Skins = New List(Of WardrobeSkin)
                    Dim Data = TryCast(Json("data"), JArray)
                    If Data IsNot Nothing Then
                        For Each Node As JObject In Data.OfType(Of JObject)()
                            Dim Skin As New WardrobeSkin With {
                                .Tid = CLng(JsonStr(Node, "tid", "0")),
                                .Name = JsonStr(Node, "name"),
                                .Type = JsonStr(Node, "type"),
                                .Nickname = JsonStr(Node, "nickname"),
                                .Uploader = CLng(JsonStr(Node, "uploader", "0")),
                                .Likes = CInt(JsonStr(Node, "likes", "0")),
                                .Hd = String.Equals(JsonStr(Node, "hd"), "true", StringComparison.OrdinalIgnoreCase)
                            }
                            Skins.Add(Skin)
                        Next
                    End If
                    Dim NextNode = Json("next_page_url")
                    HasNext = NextNode IsNot Nothing AndAlso NextNode.Type <> JTokenType.Null
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "获取 LittleSkin 皮肤列表失败")
                End Try
                RunInUi(
                    Sub()
                        IsLoading = False
                        If Skins Is Nothing Then
                            HasNextPage = False
                            PanSkins.Children.Clear()
                            ShowEmpty("未能连接到 LittleSkin，请检查网络后重试", ErrMsg)
                            LabPage.Text = "第 " & PageIndex & " 页"
                            BtnPrev.IsEnabled = PageIndex > 1
                            Return
                        End If
                        HasNextPage = HasNext
                        ShowSkins(Skins)
                    End Sub)
            End Sub, "WardrobeFetch", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 把皮肤卡片铺到列表中。
    ''' </summary>
    Private Sub ShowSkins(Skins As List(Of WardrobeSkin))
        PanSkins.Children.Clear()
        If Skins.Count = 0 Then
            ShowEmpty("没有找到匹配的皮肤", "换个关键词试试，或者切换上方的分类与排序")
        Else
            PanEmpty.Visibility = Visibility.Collapsed
            For Each Skin As WardrobeSkin In Skins
                PanSkins.Children.Add(BuildSkinCard(Skin))
            Next
        End If
        LabPage.Text = "第 " & PageIndex & " 页"
        BtnPrev.IsEnabled = PageIndex > 1
        BtnNext.IsEnabled = HasNextPage AndAlso Skins.Count > 0
        PanBack.ScrollToHome()
    End Sub

    ''' <summary>
    ''' 显示空状态。
    ''' </summary>
    Private Sub ShowEmpty(Title As String, Info As String)
        PanEmpty.Visibility = Visibility.Visible
        LabEmptyTitle.Text = Title
        LabEmptyInfo.Text = Info
    End Sub

    ''' <summary>
    ''' 生成单张皮肤卡片。
    ''' </summary>
    Private Function BuildSkinCard(Skin As WardrobeSkin) As MyCard
        Dim Card As New MyCard With {
            .Width = 190,
            .Margin = New Thickness(0, 0, 8, 8),
            .Cursor = Cursors.Hand,
            .Tag = Skin,
            .UseAnimation = False,
            .Background = System.Windows.Media.Brushes.Transparent
        }
        Dim Stack As New StackPanel With {.Margin = New Thickness(13, 13, 13, 13)}
        Dim BorderImg As New Border With {
            .Width = 164,
            .Height = 164,
            .CornerRadius = New CornerRadius(6),
            .ClipToBounds = True,
            .HorizontalAlignment = HorizontalAlignment.Center
        }
        BorderImg.SetResourceReference(Border.BackgroundProperty, "ColorBrushGray6")
        Dim Img As New MyImage With {
            .Width = 164,
            .Height = 164,
            .Stretch = Stretch.Uniform,
            .Source = SkinPreviewUrl(Skin, 164),
            .LoadingSource = PlaceholderImage,
            .FallbackSource = PlaceholderImage
        }
        BorderImg.Child = Img
        Stack.Children.Add(BorderImg)
        Dim LabName As New TextBlock With {
            .Text = Skin.Name,
            .FontSize = 12,
            .FontWeight = FontWeights.Bold,
            .TextTrimming = TextTrimming.CharacterEllipsis,
            .Margin = New Thickness(0, 8, 0, 0)
        }
        Stack.Children.Add(LabName)
        Dim LabInfo As New TextBlock With {
            .Text = TypeText(Skin.Type) & " · 赞 " & Skin.Likes & If(Skin.Origin <> "", " · " & Skin.Origin, ""),
            .FontSize = 11,
            .Opacity = 0.6,
            .TextTrimming = TextTrimming.CharacterEllipsis,
            .Margin = New Thickness(0, 4, 0, 0)
        }
        Stack.Children.Add(LabInfo)
        Card.Children.Add(Stack)
        AddHandler Card.PreviewMouseLeftButtonUp, AddressOf SkinCard_Click
        Return Card
    End Function

#End Region

#Region "详情"

    Private Sub SkinCard_Click(sender As Object, e As MouseButtonEventArgs)
        Dim Card = TryCast(sender, MyCard)
        If Card Is Nothing Then Return
        Dim Skin = TryCast(Card.Tag, WardrobeSkin)
        If Skin Is Nothing Then Return
        ShowDetail(Skin)
    End Sub

    ''' <summary>
    ''' 切换到详情视图。
    ''' </summary>
    Private Sub ShowDetail(Skin As WardrobeSkin)
        DetailSkin = Skin
        CardDetail.Title = Skin.Name
        LabDetailName.Text = Skin.Name
        LabDetailMeta.Text = "类型：" & TypeText(Skin.Type) & If(Skin.Hd, " · 高清皮肤", "") & If(Skin.Origin <> "", " · " & Skin.Origin, "")
        LabDetailUploader.Text = If(Skin.Origin <> "", "来源：" & Skin.Origin & "（" & If(Skin.Nickname = "", "未知", Skin.Nickname) & "）",
                                     "上传者：" & If(Skin.Nickname = "", "未知", Skin.Nickname) & "（ID " & Skin.Uploader & "）")
        LabDetailTime.Text = "上传时间：获取中…"
        Skin.LocalViews = AddLocalView(Skin.Tid)
        UpdateDetailStats(Skin)
        BtnOffline.IsEnabled = True
        BtnApply.IsEnabled = True
        RefreshApplyUi()
        ListScrollOffset = PanBack.VerticalOffset
        PanList.Visibility = Visibility.Collapsed
        PanDetail.Visibility = Visibility.Visible
        CardDetail.TriggerForceResize()
        PanBack.ScrollToHome()
        RefreshDetailViewer(Skin)
        LoadDetailInfo(Skin)
        RefreshClosetState(Skin)
    End Sub

    ''' <summary>
    ''' 刷新详情页的点赞与浏览数据。LittleSkin 只提供点赞数，浏览量按本机打开次数累计。
    ''' </summary>
    Private Sub UpdateDetailStats(Skin As WardrobeSkin)
        If Skin Is Nothing Then Return
        If Skin.Tid <= 0 Then
            LabDetailStats.Text = ""
            Return
        End If
        LabDetailStats.Text = "点赞 " & Skin.Likes & " · 浏览 " & Skin.LocalViews & " 次（本机统计）"
    End Sub

    ''' <summary>
    ''' 按当前登录状态刷新详情页的按钮与说明文案。
    ''' “设为离线皮肤”始终可用；登录后才额外显示“应用到 LittleSkin 角色”。
    ''' </summary>
    Private Sub RefreshApplyUi()
        Dim Skin = DetailSkin
        If Skin Is Nothing Then Return
        Dim IsCape As Boolean = Skin.Type.ToLowerInvariant() = "cape"
        BtnOffline.Text = If(IsCape, "设为当前披风", "设为离线皮肤")
        BtnApply.Visibility = If(IsLoggedIn, Visibility.Visible, Visibility.Collapsed)
        BtnApply.Text = "应用到 LittleSkin 角色"
        LabDetailTip.Text = If(IsLoggedIn,
            "「" & BtnOffline.Text & "」只改本机配置，离线登录立刻生效；「应用到 LittleSkin 角色」会先保存到本地，再让你选择要应用的角色，并自动为当前版本开启 LittleSkin 登录。",
            If(IsCape,
               "设为当前披风后，衣橱里的 3D 预览会自动带上它；注意披风仅在正版或 LittleSkin 登录时生效，离线登录不会显示。",
               "设为离线皮肤后，离线登录时会自动使用该皮肤；若该皮肤为 Alex（纤细）模型，也会一并同步。"))
        UpdateUnfavoriteUi()
    End Sub

    ''' <summary>
    ''' 按登录状态与是否已收藏刷新“取消收藏 / 从衣柜移除”按钮。
    ''' 已经确认不在衣柜里时直接隐藏按钮，避免点了才报错。
    ''' </summary>
    Private Sub UpdateUnfavoriteUi()
        If BtnUnfavorite Is Nothing Then Return
        Dim Skin = DetailSkin
        Dim ShouldShow As Boolean = Skin IsNot Nothing AndAlso IsLoggedIn AndAlso Skin.Tid > 0 AndAlso Skin.ClosetKnown AndAlso Skin.InCloset
        BtnUnfavorite.Visibility = If(ShouldShow, Visibility.Visible, Visibility.Collapsed)
        BtnUnfavorite.IsEnabled = ShouldShow
        '已经确认在衣柜里时用“从衣柜移除”，尚未确认时用通用的“取消收藏”
        If Skin IsNot Nothing Then BtnUnfavorite.Text = "从衣柜移除"
    End Sub

    ''' <summary>
    ''' 本地保存的“当前披风”文件；不存在时表示没有搭配披风。
    ''' </summary>
    Private Shared ReadOnly Property CurrentCapeFile As String
        Get
            Dim File As String = Paths.AppDataThenName & "CustomCape.png"
            Return If(FileUtils.Exists(File), File, "")
        End Get
    End Property

    ''' <summary>
    ''' 刷新详情中的 3D 人物预览。纹理哈希未知时会留空，等详情拉取完成后再显示。
    ''' </summary>
    Private Sub RefreshDetailViewer(Skin As WardrobeSkin)
        If ViewerDetail Is Nothing Then Return
        If Skin Is Nothing OrElse String.IsNullOrWhiteSpace(Skin.Hash) Then
            ViewerDetail.Clear()
            Return
        End If
        Dim TypeName As String = Skin.Type.ToLowerInvariant()
        Dim TextureUrl As String = ApiBase & "/textures/" & Skin.Hash
        If TypeName = "cape" Then
            '披风需要一个人物来展示，优先使用已经应用的离线皮肤
            Dim BodyFile As String = Paths.AppDataThenName & "CustomSkin.png"
            Dim IsSlim As Boolean = Settings.Get(Of Boolean)("LaunchSkinSlim")
            If Not FileUtils.Exists(BodyFile) Then
                BodyFile = PathImage & If(IsSlim, "Skins/Alex.png", "Skins/Steve.png")
            End If
            ViewerDetail.ShowSkin(BodyFile, TextureUrl, IsSlim)
        Else
            '预览普通皮肤时自动搭配已经设为当前的披风
            ViewerDetail.ShowSkin(TextureUrl, CurrentCapeFile, IsSlim:=(TypeName = "alex"))
        End If
    End Sub

    ''' <summary>
    ''' 拉取详情，补全纹理哈希与上传时间。
    ''' </summary>
    Private Sub LoadDetailInfo(Skin As WardrobeSkin)
        RunInNewThread(
            Sub()
                Try
                    Dim Raw As String = NetRequestByClient(ApiBase & "/skinlib/info/" & Skin.Tid, RequireJson:=True, Accept:="application/json", SimulateBrowserHeaders:=True)
                    Dim Json As JObject = JObject.Parse(Raw)
                    Dim Hash As String = JsonStr(Json, "hash")
                    Dim UploadAt As String = JsonStr(Json, "upload_at")
                    Dim Likes As Integer = CInt(JsonStr(Json, "likes", Skin.Likes.ToString()))
                    RunInUi(
                        Sub()
                            Skin.Hash = Hash
                            Skin.UploadTime = UploadAt
                            Skin.Likes = Likes
                            If DetailSkin Is Skin Then
                                LabDetailTime.Text = "上传时间：" & If(UploadAt = "", "未知", UploadAt)
                                UpdateDetailStats(Skin)
                                RefreshDetailViewer(Skin)
                            End If
                        End Sub)
                Catch ex As Exception
                    Logger.Warn(ex, "获取 LittleSkin 皮肤详情失败")
                    RunInUi(
                        Sub()
                            If DetailSkin Is Skin Then LabDetailTime.Text = "上传时间：获取失败"
                        End Sub)
                End Try
            End Sub, "WardrobeDetail", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 返回列表视图。
    ''' </summary>
    Private Sub BtnBack_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnBack.Click
        PanDetail.Visibility = Visibility.Collapsed
        PanList.Visibility = Visibility.Visible
        If ViewerDetail IsNot Nothing Then ViewerDetail.Clear()
        CardDetail.TriggerForceResize()
        RunInUi(Sub() PanBack.ScrollToVerticalOffset(ListScrollOffset), True)
    End Sub

    ''' <summary>
    ''' 详情页按 Esc 直接回到衣橱列表，而不是退出整个衣橱页面。
    ''' </summary>
    Private Sub PageWardrobe_PreviewKeyDown(sender As Object, e As KeyEventArgs) Handles Me.PreviewKeyDown
        If e.Key = Key.Escape AndAlso PanDetail.Visibility = Visibility.Visible Then
            e.Handled = True
            BtnBack_Click(Nothing, Nothing)
        End If
    End Sub

    ''' <summary>
    ''' 在浏览器中打开 LittleSkin 原页面。
    ''' </summary>
    Private Sub BtnOpenWeb_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenWeb.Click
        Dim Skin = DetailSkin
        If Skin Is Nothing Then Return
        Dim Url As String = If(Skin.Tid > 0, ApiBase & "/skinlib/show/" & Skin.Tid,
                               If(Skin.Origin = "衣柜", ApiBase & "/user/closet", ApiBase & "/skinlib"))
        CustomEventService.SetEventType(BtnOpenWeb, CustomEvent.EventType.打开网页)
        CustomEventService.SetEventData(BtnOpenWeb, Url)
        BtnOpenWeb.RaiseCustomEvent()
    End Sub

    ''' <summary>
    ''' 只把当前详情中的纹理设为本机离线皮肤 / 当前披风，不碰账号。
    ''' </summary>
    Private Sub BtnOffline_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOffline.Click
        ApplyDetail(ApplyToAccount:=False)
    End Sub

    ''' <summary>
    ''' 先保存到本机，再把纹理应用到用户选择的 LittleSkin 角色。
    ''' </summary>
    Private Sub BtnApply_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnApply.Click
        ApplyDetail(ApplyToAccount:=True)
    End Sub

    ''' <summary>
    ''' 下载详情纹理并落地到本地；ApplyToAccount 为真时继续弹出角色选择并应用到账号。
    ''' </summary>
    Private Sub ApplyDetail(ApplyToAccount As Boolean)
        Dim Skin = DetailSkin
        If Skin Is Nothing Then Return
        Dim IsCape As Boolean = Skin.Type.ToLowerInvariant() = "cape"
        BtnOffline.IsEnabled = False
        BtnApply.IsEnabled = False
        RunInNewThread(
            Sub()
                Dim ErrMsg As String = ""
                Dim AccountErr As String = ""
                Dim PlayerName As String = ""
                Try
                    Dim Hash As String = Skin.Hash
                    If String.IsNullOrWhiteSpace(Hash) Then
                        Dim Raw As String = NetRequestByClient(ApiBase & "/skinlib/info/" & Skin.Tid, RequireJson:=True, Accept:="application/json", SimulateBrowserHeaders:=True)
                        Hash = JsonStr(JObject.Parse(Raw), "hash")
                    End If
                    If String.IsNullOrWhiteSpace(Hash) Then Throw New Exception("未能获取该纹理的信息")
                    Dim TempFile As String = PathTemp & "LittleSkin_" & Skin.Tid & ".png"
                    NetDownloadByClient(ApiBase & "/textures/" & Hash, TempFile)
                    If IsCape Then
                        '披风只作为预览搭配保存，离线登录时无法生效
                        FileUtils.Copy(TempFile, Paths.AppDataThenName & "CustomCape.png")
                    Else
                        '写入自定义皮肤
                        FileUtils.Copy(TempFile, Paths.AppDataThenName & "CustomSkin.png")
                        '单层皮肤扩展为双层
                        Dim Bitmap As New MyBitmap(Paths.AppDataThenName & "CustomSkin.png")
                        If Bitmap.Pic.Height < Bitmap.Pic.Width Then
                            Dim Img As System.Drawing.Image = Bitmap
                            Dim Side As Integer = Bitmap.Pic.Width
                            Dim NewBitmap As New System.Drawing.Bitmap(Side, Side)
                            Using g As System.Drawing.Graphics = System.Drawing.Graphics.FromImage(NewBitmap)
                                g.DrawImageUnscaled(Img, New System.Drawing.Point(0, 0))
                            End Using
                            FileUtils.Delete(Paths.AppDataThenName & "CustomSkin.png")
                            NewBitmap.Save(Paths.AppDataThenName & "CustomSkin.png")
                        End If
                        Settings.Set("LaunchSkinSlim", Skin.Type = "alex")
                        Settings.Set("LaunchSkinType", 4)
                    End If
                    '本地已生效，再按需把这个纹理设到账号角色上
                    If ApplyToAccount AndAlso IsLoggedIn AndAlso Skin.Tid > 0 Then
                        Dim Retried As Boolean = False
                        Dim SelectedName As String = ""
                        Do
                            Try
                                Dim Players As List(Of WardrobePlayer) = FetchAccountPlayers()
                                Dim SelectedIndex As Integer = -1
                                '重试时若上次选的角色还在，就不再重复弹窗
                                If SelectedName <> "" Then
                                    For i As Integer = 0 To Players.Count - 1
                                        If Players(i).Name = SelectedName Then
                                            SelectedIndex = i
                                            Exit For
                                        End If
                                    Next
                                End If
                                If SelectedIndex < 0 Then
                                    Dim Picked As Integer = 0
                                    RunInUiWait(
                                        Sub()
                                            Dim Items As New List(Of IMyRadio)
                                            For Each Item As WardrobePlayer In Players
                                                Items.Add(New MyRadioBox With {.Text = Item.Name})
                                            Next
                                            Dim Result As Integer? = MyMsgBoxSelect(
                                                Items, If(IsCape, "选择要设置披风的角色", "选择要应用皮肤的角色"), "确定", "取消")
                                            Picked = If(Result, -1)
                                        End Sub)
                                    SelectedIndex = Picked
                                End If
                                If SelectedIndex >= 0 Then
                                    PlayerName = Players(SelectedIndex).Name
                                    SelectedName = PlayerName
                                    AccountErr = ApplyTextureToAccount(Skin, Players(SelectedIndex))
                                Else
                                    PlayerName = "" '用户取消了角色选择，只保留本地设置
                                End If
                            Catch ex As Exception
                                AccountErr = ex.Message
                                Logger.Warn(ex, "应用纹理到 LittleSkin 角色失败")
                            End Try
                            If AccountErr = "" OrElse Retried Then Exit Do
                            If Not IsSessionExpired(AccountErr) Then Exit Do
                            If Not TryReloginSilently() Then Exit Do
                            Retried = True
                            AccountErr = ""
                        Loop
                    End If
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, If(IsCape, "设置当前披风失败", "设置 LittleSkin 皮肤失败"))
                End Try
                RunInUi(
                    Sub()
                        BtnOffline.IsEnabled = True
                        BtnApply.IsEnabled = True
                        If ErrMsg <> "" Then
                            Hint("设置失败：" & ErrMsg, HintType.Red)
                            Return
                        End If
                        Dim AccountExpired As Boolean = AccountErr <> "" AndAlso IsSessionExpired(AccountErr)
                        If AccountExpired AndAlso IsLoggedIn Then
                            ClearLogin()
                            TryAutoLoginFromLauncher(Force:=True)
                        End If
                        Dim AccountTip As String = ""
                        If ApplyToAccount AndAlso (IsLoggedIn OrElse AccountExpired) Then
                            If PlayerName <> "" AndAlso AccountErr = "" Then
                                AccountTip = "，并已应用到角色「" & PlayerName & "」"
                                '应用前会先把纹理加入衣柜，这里同步状态并让按钮文案变成“从衣柜移除”
                                Skin.InCloset = True
                                Skin.ClosetKnown = True
                                InvalidateClosetCache()
                                UpdateUnfavoriteUi()
                                '角色上的皮肤只有在第三方登录时才可见，顺手给当前版本打开 LittleSkin 登录
                                If Not IsCape Then
                                    Dim LoginSwitched As Boolean? = EnableLittleSkinLogin()
                                    If LoginSwitched Is Nothing Then
                                        AccountTip &= "；未选中游戏版本，请先在启动页选中一个版本并开启 LittleSkin 登录"
                                    ElseIf LoginSwitched Then
                                        AccountTip &= "；已为该版本开启 LittleSkin 登录，启动游戏即可看到新皮肤"
                                    Else
                                        AccountTip &= "；该版本已在用 LittleSkin 登录，启动游戏即可看到新皮肤"
                                    End If
                                End If
                            ElseIf AccountExpired Then
                                AccountTip = "；登录已过期，正在重新登录，请稍后再试"
                            ElseIf AccountErr <> "" Then
                                AccountTip = "；应用到账号失败：" & AccountErr
                            ElseIf Skin.Tid > 0 Then
                                AccountTip = "；已取消应用到账号角色"
                            End If
                        End If
                        Dim HintLevel As HintType = If(AccountErr = "", HintType.Green, HintType.Blue)
                        If IsCape Then
                            Hint("已将「" & Skin.Name & "」设为当前披风" & AccountTip & "！", HintLevel)
                            RefreshDetailViewer(Skin)
                            RefreshCurrentSkin()
                        Else
                            Hint("已将「" & Skin.Name & "」设为离线皮肤" & AccountTip & "！", HintLevel)
                            Try
                                PageSetupLaunch.UpdateSkinType()
                                PageLaunchLeft.SkinLegacy.Start(IsForceRestart:=True)
                            Catch ex As Exception
                                Logger.Warn(ex, "刷新皮肤显示失败")
                            End Try
                            RefreshDetailViewer(Skin)
                            RefreshCurrentSkin()
                        End If
                    End Sub)
            End Sub, "WardrobeApply", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 刷新“当前使用的皮肤”卡片，展示本地已经下载并应用的皮肤。
    ''' </summary>
    Public Sub RefreshCurrentSkin()
        If ViewerCurrent Is Nothing Then Return
        Dim Type As Integer = Settings.Get(Of Integer)("LaunchSkinType")
        Dim SkinFile As String = Paths.AppDataThenName & "CustomSkin.png"
        Dim CapeFile As String = CurrentCapeFile
        Dim IsSlim As Boolean = Settings.Get(Of Boolean)("LaunchSkinSlim")
        Dim CapeTip As String = If(CapeFile = "", "", " · 已搭配披风")
        If BtnCapeClear IsNot Nothing Then
            BtnCapeClear.Visibility = If(CapeFile = "", Visibility.Collapsed, Visibility.Visible)
        End If
        Dim BodyFile As String
        If Type = 4 AndAlso FileUtils.Exists(SkinFile) Then
            BodyFile = SkinFile
            LabCurrentName.Text = "已应用的离线皮肤"
            LabCurrentInfo.Text = "离线登录时会自动使用该皮肤" &
                If(IsSlim, " · Alex（纤细）模型", " · Steve 模型") & CapeTip
            BtnCurrentClear.Visibility = Visibility.Visible
        Else
            BtnCurrentClear.Visibility = Visibility.Collapsed
            Select Case Type
                Case 2
                    BodyFile = PathImage & "Skins/Alex.png"
                    IsSlim = True
                    LabCurrentName.Text = "默认皮肤（Alex）"
                    LabCurrentInfo.Text = "还没有设置自定义皮肤，可以在下方衣橱中选择一个。" & CapeTip
                Case 3
                    BodyFile = PathImage & "Skins/Steve.png"
                    LabCurrentName.Text = "正版账号皮肤"
                    LabCurrentInfo.Text = "当前使用正版账号的皮肤，自定义皮肤可在下方衣橱中选择。" & CapeTip
                Case Else
                    BodyFile = PathImage & "Skins/Steve.png"
                    LabCurrentName.Text = "默认皮肤（Steve）"
                    LabCurrentInfo.Text = "还没有设置自定义皮肤，可以在下方衣橱中选择一个。" & CapeTip
            End Select
        End If
        ViewerCurrent.ShowSkin(BodyFile, CapeFile, IsSlim)
    End Sub

    ''' <summary>
    ''' 从本地选择一张图片作为离线皮肤，单层皮肤会自动扩展为双层。
    ''' </summary>
    Private Sub BtnPickLocal_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnPickLocal.Click
        Dim SkinInfo As McSkinInfo = McSkinSelect()
        If Not SkinInfo.IsVaild Then Return
        Try
            FileUtils.Copy(SkinInfo.LocalFile, Paths.AppDataThenName & "CustomSkin.png")
            Dim Bitmap As New MyBitmap(Paths.AppDataThenName & "CustomSkin.png")
            If Bitmap.Pic.Width = 64 AndAlso Bitmap.Pic.Height = 32 Then
                Dim Img As System.Drawing.Image = Bitmap
                Dim NewBitmap As New System.Drawing.Bitmap(64, 64)
                Using g As System.Drawing.Graphics = System.Drawing.Graphics.FromImage(NewBitmap)
                    g.DrawImageUnscaled(Img, New System.Drawing.Point(0, 0))
                End Using
                FileUtils.Delete(Paths.AppDataThenName & "CustomSkin.png")
                NewBitmap.Save(Paths.AppDataThenName & "CustomSkin.png")
            End If
            Settings.Set("LaunchSkinSlim", SkinInfo.IsSlim)
            Settings.Set("LaunchSkinType", 4)
        Catch ex As Exception
            Logger.Error(ex, "设置本地皮肤失败", LogBehavior.Toast)
            Return
        End Try
        Try
            PageSetupLaunch.UpdateSkinType()
            PageLaunchLeft.SkinLegacy.Start(IsForceRestart:=True)
        Catch ex As Exception
            Logger.Warn(ex, "刷新皮肤显示失败")
        End Try
        RefreshCurrentSkin()
        Hint("已将本地图片设为离线皮肤！", HintType.Green)
    End Sub

    Private Sub BtnCurrentClear_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnCurrentClear.Click
        Settings.Set("LaunchSkinType", 1)
        Try
            PageSetupLaunch.UpdateSkinType()
            PageLaunchLeft.SkinLegacy.Start(IsForceRestart:=True)
        Catch ex As Exception
            Logger.Warn(ex, "刷新皮肤显示失败")
        End Try
        RefreshCurrentSkin()
        Hint("已恢复默认皮肤", HintType.Blue)
    End Sub

    Private Sub BtnCapeClear_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnCapeClear.Click
        FileUtils.Delete(Paths.AppDataThenName & "CustomCape.png")
        RefreshCurrentSkin()
        If DetailSkin IsNot Nothing Then RefreshDetailViewer(DetailSkin)
        Hint("已移除当前搭配的披风", HintType.Blue)
    End Sub

#End Region

#Region "衣柜操作"

    '衣柜内纹理编号的短期缓存，避免每次打开详情都请求一次
    Private ClosetIdCache As List(Of Long) = Nothing
    Private ClosetIdCacheTime As Date = Date.MinValue

    ''' <summary>
    ''' 本机浏览计数的存放文件。
    ''' </summary>
    Private Shared ReadOnly Property ViewsFile As String
        Get
            Return Paths.AppDataThenName & "WardrobeViews.ini"
        End Get
    End Property

    ''' <summary>
    ''' 读取某个纹理在本机的累计浏览次数。
    ''' </summary>
    Private Shared Function GetLocalViews(Tid As Long) As Integer
        If Tid <= 0 Then Return 0
        Dim Value As Integer = 0
        Integer.TryParse(ReadIni(ViewsFile, "T" & Tid, "0"), Value)
        Return Value
    End Function

    ''' <summary>
    ''' 浏览次数加一并返回新值。LittleSkin 没有提供浏览统计，这里只记录本机的打开次数。
    ''' </summary>
    Private Shared Function AddLocalView(Tid As Long) As Integer
        If Tid <= 0 Then Return 0
        Dim Value As Integer = GetLocalViews(Tid) + 1
        WriteIni(ViewsFile, "T" & Tid, Value.ToString())
        Return Value
    End Function

    ''' <summary>
    ''' 作废衣柜编号缓存，收藏状态变化后调用。
    ''' </summary>
    Private Sub InvalidateClosetCache()
        ClosetIdCache = Nothing
        ClosetIdCacheTime = Date.MinValue
    End Sub

    ''' <summary>
    ''' 在后台确认这条纹理是否已经在自己的衣柜里，用于决定是否显示“取消收藏”。
    ''' </summary>
    Private Sub RefreshClosetState(Skin As WardrobeSkin)
        If Skin Is Nothing Then Return
        If Not IsLoggedIn OrElse Skin.Tid <= 0 Then
            Skin.ClosetKnown = False
            UpdateUnfavoriteUi()
            Return
        End If
        '来自衣柜的条目必然已经收藏，不必再问服务器
        If Skin.Origin = "衣柜" Then
            Skin.InCloset = True
            Skin.ClosetKnown = True
            UpdateUnfavoriteUi()
            Return
        End If
        If ClosetIdCache IsNot Nothing AndAlso Date.Now - ClosetIdCacheTime < New TimeSpan(0, 1, 0) Then
            Skin.InCloset = ClosetIdCache.Contains(Skin.Tid)
            Skin.ClosetKnown = True
            UpdateUnfavoriteUi()
            Return
        End If
        RunInNewThread(
            Sub()
                Dim Ids As List(Of Long) = Nothing
                Try
                    Ids = FetchClosetIds()
                Catch ex As Exception
                    Logger.Warn(ex, "获取衣柜编号列表失败")
                End Try
                RunInUi(
                    Sub()
                        If Ids Is Nothing Then Return
                        ClosetIdCache = Ids
                        ClosetIdCacheTime = Date.Now
                        Skin.InCloset = Ids.Contains(Skin.Tid)
                        Skin.ClosetKnown = True
                        If DetailSkin Is Skin Then UpdateUnfavoriteUi()
                    End Sub)
            End Sub, "WardrobeClosetState", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 从衣柜中移除这条纹理。
    ''' </summary>
    Private Sub BtnUnfavorite_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnUnfavorite.Click
        Dim Skin = DetailSkin
        If Skin Is Nothing OrElse Skin.Tid <= 0 Then Return
        Dim ActionText As String = If(Skin.ClosetKnown AndAlso Skin.InCloset, "从衣柜移除", "取消收藏")
        If MyMsgBox("确定要" & ActionText & "「" & Skin.Name & "」吗？" & vbCrLf &
                    "移除后，账号角色上已经使用该纹理的皮肤不会自动改变。",
                    ActionText, "确定", "取消") = 2 Then Return
        BtnUnfavorite.IsEnabled = False
        RunInNewThread(
            Sub()
                Dim ErrMsg As String = ""
                Try
                    ErrMsg = RemoveFromCloset(Skin.Tid)
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "从衣柜移除纹理失败")
                End Try
                RunInUi(
                    Sub()
                        BtnUnfavorite.IsEnabled = True
                        If ErrMsg <> "" Then
                            If IsSessionExpired(ErrMsg) AndAlso IsLoggedIn Then
                                ClearLogin()
                                TryAutoLoginFromLauncher(Force:=True)
                            End If
                            Hint("移除失败：" & ErrMsg, HintType.Red)
                            Return
                        End If
                        Skin.InCloset = False
                        Skin.ClosetKnown = True
                        InvalidateClosetCache()
                        UpdateUnfavoriteUi()
                        Hint("已" & ActionText & "「" & Skin.Name & "」", HintType.Green)
                        If IsLoggedIn Then
                            ClosetPage = 1
                            LoadCloset()
                        End If
                    End Sub)
            End Sub, "WardrobeUnfavorite", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 把本地的一张 PNG 上传到 LittleSkin。先选类型，再选文件，最后确认名称与可见性。
    ''' </summary>
    Private Sub BtnUploadSkin_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnUploadSkin.Click
        If Not IsLoggedIn Then
            Hint("请先登录 LittleSkin 账号后再上传皮肤", HintType.Red)
            Return
        End If
        '1. 选择纹理类型
        Dim Types As New List(Of IMyRadio) From {
            New MyRadioBox With {.Text = "皮肤 · Steve 模型（粗手臂）"},
            New MyRadioBox With {.Text = "皮肤 · Alex 模型（细手臂）"},
            New MyRadioBox With {.Text = "披风"}
        }
        Dim TypeIndex As Integer? = MyMsgBoxSelect(Types, "上传皮肤到 LittleSkin", "下一步", "取消")
        If TypeIndex Is Nothing Then Return
        Dim TextureType As String = If(TypeIndex = 2, "cape", If(TypeIndex = 1, "alex", "steve"))
        '2. 选择文件并校验尺寸
        Dim FileName As String = Dialogs.SelectFile("选择皮肤文件", False, filter:={({"png"}, "PNG 图片")}).FirstOrDefault()
        If String.IsNullOrEmpty(FileName) Then Return
        Try
            Using Image As System.Drawing.Image = System.Drawing.Image.FromFile(FileName)
                If Image.Width <> 64 OrElse Not (Image.Height = 32 OrElse Image.Height = 64) Then
                    Hint("皮肤图片大小应为 64x32 像素或 64x64 像素！", HintType.Red)
                    Return
                End If
            End Using
        Catch ex As Exception
            Logger.Warn(ex, "读取待上传的皮肤文件失败")
            Hint("无法读取该图片，请换一张 64x64 的 PNG 文件", HintType.Red)
            Return
        End Try
        '3. 填写名称
        Dim DefaultName As String = IO.Path.GetFileNameWithoutExtension(FileName)
        Dim SkinName As String = MyMsgBoxInput("皮肤名称", "这个名称会显示在 LittleSkin 的皮肤库中，之后也能在网站上修改。",
                                               DefaultName, HintText:="留空将使用文件名")
        If SkinName Is Nothing Then Return
        SkinName = SkinName.Trim()
        If SkinName = "" Then SkinName = DefaultName
        If SkinName = "" Then
            Hint("皮肤名称不能为空", HintType.Red)
            Return
        End If
        '4. 确认是否公开
        Dim IsPublic As Boolean = MyMsgBox("是否公开分享到 LittleSkin 皮肤库？" & vbCrLf &
                                           "公开后所有人都能看到并使用这个皮肤；仅自己可见时只有你自己能在衣柜里使用。",
                                           "上传设置", "公开分享", "仅自己可见") = 1
        BtnUploadSkin.IsEnabled = False
        RunInNewThread(
            Sub()
                Dim ErrMsg As String = ""
                Try
                    ErrMsg = UploadTexture(FileName, SkinName, TextureType, IsPublic)
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "上传皮肤到 LittleSkin 失败")
                End Try
                RunInUi(
                    Sub()
                        BtnUploadSkin.IsEnabled = True
                        If ErrMsg <> "" Then
                            If IsSessionExpired(ErrMsg) AndAlso IsLoggedIn Then
                                ClearLogin()
                                TryAutoLoginFromLauncher(Force:=True)
                            End If
                            Hint("上传失败：" & ErrMsg, HintType.Red)
                            Return
                        End If
                        Hint("已上传「" & SkinName & "」到 LittleSkin！", HintType.Green)
                        InvalidateClosetCache()
                        UploadPage = 1
                        LoadUploads()
                    End Sub)
            End Sub, "WardrobeUploadSkin", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 把当前选中的游戏版本切换到 LittleSkin 登录，这样游戏里才会显示刚设置到角色的皮肤。
    ''' 返回 Nothing 表示没有选中版本；True 表示这次刚切换成功；False 表示原本就在使用 LittleSkin 登录。
    ''' </summary>
    Private Function EnableLittleSkinLogin() As Boolean?
        Dim Target As McInstance = McInstanceSelected
        If Target Is Nothing Then Return Nothing
        Dim AuthServer As String = Settings.Get(Of String)("VersionServerAuthServer", Instance:=Target)
        If AuthServer Is Nothing Then AuthServer = ""
        Dim AlreadyOn As Boolean = Settings.Get(Of Integer)("VersionServerLogin", Instance:=Target) = 4 AndAlso
                                  AuthServer.ToLowerInvariant().Contains("littleskin.cn")
        If Not AlreadyOn Then
            Settings.Set("VersionServerLogin", 4, Instance:=Target)
            Settings.Set("VersionServerAuthServer", "https://littleskin.cn/api/yggdrasil", Instance:=Target)
            Settings.Set("VersionServerAuthRegister", "https://littleskin.cn/auth/register", Instance:=Target)
            Settings.Set("VersionServerAuthName", "LittleSkin 登录", Instance:=Target)
        End If
        '让启动页左侧的登录栏与版本设置页立刻反映新的登录方式
        Try
            If FrmLaunchLeft IsNot Nothing Then FrmLaunchLeft.RefreshPage(True, False)
            If FrmInstanceSetup IsNot Nothing AndAlso FrmMain IsNot Nothing AndAlso
               FrmMain.PageCurrent = FormMain.PageType.InstanceSetup Then
                FrmInstanceSetup.Reload()
            End If
        Catch ex As Exception
            Logger.Warn(ex, "刷新登录方式显示失败")
        End Try
        Return Not AlreadyOn
    End Function

#End Region

#Region "分区切换"

    ''' <summary>
    ''' 切换到指定的衣橱分区。
    ''' </summary>
    Public Sub ShowSection(ID As FormMain.PageSubType)
        If PanList Is Nothing Then Return
        PanDetail.Visibility = Visibility.Collapsed
        PanList.Visibility = Visibility.Visible
        CardDetail.TriggerForceResize()
        PanSectionMine.Visibility = If(ID = FormMain.PageSubType.WardrobeMine, Visibility.Visible, Visibility.Collapsed)
        PanSectionLibrary.Visibility = If(ID = FormMain.PageSubType.WardrobeLibrary, Visibility.Visible, Visibility.Collapsed)
        PanSectionAccount.Visibility = If(ID = FormMain.PageSubType.WardrobeAccount, Visibility.Visible, Visibility.Collapsed)
        PanBack.ScrollToHome()
        If ID = FormMain.PageSubType.WardrobeMine AndAlso IsLoggedIn AndAlso Not IsMineLoaded Then LoadMine()
        If Not IsLoggedIn AndAlso (ID = FormMain.PageSubType.WardrobeMine OrElse ID = FormMain.PageSubType.WardrobeAccount) Then
            '切回衣橱时再尝试一次，覆盖“先打开衣橱、后在启动页登录”的情况
            TryAutoLoginFromLauncher()
        End If
    End Sub

    Private Sub BtnGoAccount_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnGoAccount.Click
        If FrmWardrobeLeft Is Nothing Then FrmWardrobeLeft = New PageWardrobeLeft
        FrmWardrobeLeft.PageChange(FormMain.PageSubType.WardrobeAccount)
    End Sub

#End Region

#Region "交互"

    Private Sub SearchBox_TextChanged(sender As Object, e As EventArgs) Handles SearchBox.TextChanged
        If Not IsInit Then Return
        If SearchTimer Is Nothing Then
            SearchTimer = New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 0, 500)}
            AddHandler SearchTimer.Tick,
                Sub(s, args)
                    SearchTimer.Stop()
                    Keyword = SearchBox.Text.Trim()
                    PageIndex = 1
                    ReloadList()
                End Sub
        End If
        SearchTimer.Stop()
        SearchTimer.Start()
    End Sub

    Private Sub Filter_Check(sender As MyRadioButton, raiseByMouse As Boolean) _
        Handles BtnFilterAll.Check, BtnFilterSteve.Check, BtnFilterAlex.Check, BtnFilterCape.Check
        If Not raiseByMouse OrElse Not IsInit Then Return
        FilterType = If(sender.Tag, "").ToString
        PageIndex = 1
        ReloadList()
    End Sub

    Private Sub Sort_Check(sender As MyRadioButton, raiseByMouse As Boolean) _
        Handles BtnSortTime.Check, BtnSortLikes.Check
        If Not raiseByMouse OrElse Not IsInit Then Return
        SortType = If(sender.Tag, "time").ToString
        PageIndex = 1
        ReloadList()
    End Sub

    Private Sub BtnRefresh_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnRefresh.Click
        If IsLoading Then Return
        ReloadList()
    End Sub

    Private Sub BtnPrev_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnPrev.Click
        If IsLoading OrElse PageIndex <= 1 Then Return
        PageIndex -= 1
        ReloadList()
    End Sub

    Private Sub BtnNext_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnNext.Click
        If IsLoading OrElse Not HasNextPage Then Return
        PageIndex += 1
        ReloadList()
    End Sub

#End Region

#Region "账号"

    Private Const BrowserUA As String = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36"
    Private Shared CookieJar As New Net.CookieContainer()
    Private IsLoggedIn As Boolean = False
    Private IsLoggingIn As Boolean = False
    Private IsClosetLoading As Boolean = False
    Private IsUploadLoading As Boolean = False
    Private ClosetPage As Integer = 1
    Private UploadPage As Integer = 1
    Private ClosetHasNext As Boolean = False
    Private UploadHasNext As Boolean = False
    Private MinePending As Integer = 0
    Private AccountUid As Long = 0
    Private AccountName As String = ""

    ''' <summary>
    ''' 恢复上次的登录状态：先套用本地缓存，再向服务器校验。
    ''' </summary>
    Private Sub RestoreLoginState()
        Dim CachedUid As Long = Settings.Get(Of Long)("WardrobeUid")
        If CachedUid <= 0 Then Return
        DeserializeCookies(Settings.Get(Of String)("WardrobeCookies"))
        ApplyAccountUi(CachedUid, Settings.Get(Of String)("WardrobeNickname"))
        RunInNewThread(
            Sub()
                Dim IsValid As Boolean = False
                Dim NewUid As Long = 0
                Dim NewName As String = ""
                Dim ErrMsg As String = ""
                Try
                    Dim Info As JObject = FetchBlessingUser()
                    If Info IsNot Nothing Then
                        NewUid = CLng(JsonStr(Info, "uid", "0"))
                        NewName = JsonStr(Info, "nickname")
                        IsValid = NewUid > 0
                    End If
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "校验 LittleSkin 登录状态失败")
                End Try
                RunInUi(
                    Sub()
                        If ErrMsg <> "" Then
                            Hint("无法校验 LittleSkin 登录状态：" & ErrMsg, HintType.Red)
                            Return
                        End If
                        If Not IsValid Then
                            ClearLogin()
                            Hint("LittleSkin 登录已过期，请重新登录", HintType.Red)
                            TryAutoLoginFromLauncher(Force:=True)
                            Return
                        End If
                        If NewUid > 0 AndAlso (NewUid <> AccountUid OrElse NewName <> AccountName) Then ApplyAccountUi(NewUid, NewName)
                        SaveLogin()
                        LoadMine()
                    End Sub)
            End Sub, "WardrobeRestore", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 登录 LittleSkin，成功后把会话 Cookie 保存到本地。
    ''' </summary>
    Private Sub BtnLogin_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnLogin.Click
        If IsLoggingIn Then Return
        Dim User As String = TextAccount.Text.Trim
        Dim Pass As String = TextPass.Password
        If User = "" Then
            Hint("请输入 LittleSkin 的邮箱或角色名", HintType.Red)
            Return
        End If
        If Pass = "" Then
            Hint("请输入 LittleSkin 的密码", HintType.Red)
            Return
        End If
        DoLogin(User, Pass, False)
    End Sub

    ''' <summary>
    ''' 使用指定账号登录 LittleSkin，成功后把会话 Cookie 保存到本地。
    ''' </summary>
    Private Sub DoLogin(User As String, Pass As String, IsAuto As Boolean)
        If IsLoggingIn Then Return
        IsLoggingIn = True
        BtnLogin.IsEnabled = False
        LabLoginTip.Text = If(IsAuto, "正在使用启动器中的 LittleSkin 账号登录…", "正在登录 LittleSkin…")
        RunInNewThread(
            Sub()
                Dim ErrMsg As String = ""
                Dim Uid As Long = 0
                Dim Nick As String = ""
                Try
                    Dim Info As JObject = LoginSession(User, Pass)
                    Uid = CLng(JsonStr(Info, "uid", "0"))
                    Nick = JsonStr(Info, "nickname")
                    If Uid <= 0 Then Throw New Exception("登录失败，请检查账号信息")
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "登录 LittleSkin 失败")
                End Try
                RunInUi(
                    Sub()
                        IsLoggingIn = False
                        BtnLogin.IsEnabled = True
                        If ErrMsg <> "" Then
                            If IsAuto Then TextPass.Password = ""
                            LabLoginTip.Text = If(IsAuto,
                                                  "启动器中的 LittleSkin 账号登录失败，请手动输入密码",
                                                  "登录失败：" & ErrMsg)
                            Hint(If(IsAuto, "自动登录 LittleSkin 失败：", "登录 LittleSkin 失败：") & ErrMsg, HintType.Red)
                            Return
                        End If
                        TextPass.Password = ""
                        ApplyAccountUi(Uid, Nick)
                        SaveLogin()
                        Hint("已登录 LittleSkin：" & Nick, HintType.Green)
                        If FrmWardrobeLeft IsNot Nothing Then FrmWardrobeLeft.PageChange(FormMain.PageSubType.WardrobeMine)
                        LoadMine()
                    End Sub)
            End Sub, "WardrobeLogin", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 若启动器中已开启 LittleSkin 登录，直接复用其记住的账号密码完成衣橱登录。
    ''' Force 用于在本地会话失效后强制重试一次。
    ''' </summary>
    Private Sub TryAutoLoginFromLauncher(Optional Force As Boolean = False)
        If IsLoggingIn OrElse IsLoggedIn Then Return
        '启动器的登录服务器必须是 LittleSkin
        Dim Server As String = ""
        If McInstanceSelected IsNot Nothing Then Server = Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected)
        If Server = "" Then Server = Settings.Get(Of String)("CacheAuthServerServer")
        If Not Server.ToLowerInvariant().Contains("littleskin.cn") Then Return
        '读取启动器中记住的账号与密码
        Dim User As String = Settings.Get(Of String)("LoginAuthEmail").BeforeFirst("¨").Trim
        If User = "" Then Return
        '同一个账号只自动尝试一次；换号或强制重试时才再次尝试
        If HasTriedAutoLogin AndAlso Not Force AndAlso User = LastAutoLoginUser Then Return
        HasTriedAutoLogin = True
        LastAutoLoginUser = User
        Dim Pass As String = ""
        If Settings.Get(Of Boolean)("LoginRemember") Then Pass = Settings.Get(Of String)("LoginAuthPass").BeforeFirst("¨").Trim
        TextAccount.Text = User
        If Pass = "" Then
            LabLoginTip.Text = "已识别启动器中的 LittleSkin 账号，请输入密码完成登录"
            Return
        End If
        TextPass.Password = Pass
        DoLogin(User, Pass, True)
    End Sub

    ''' <summary>
    ''' 会话失效时，用启动器记住的 LittleSkin 账号静默重新登录；成功时刷新登录态并返回 True。
    ''' </summary>
    Private Function TryReloginSilently() As Boolean
        If IsLoggingIn Then Return False
        Dim Server As String = ""
        If McInstanceSelected IsNot Nothing Then Server = Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected)
        If Server = "" Then Server = Settings.Get(Of String)("CacheAuthServerServer")
        If Not Server.ToLowerInvariant().Contains("littleskin.cn") Then Return False
        If Not Settings.Get(Of Boolean)("LoginRemember") Then Return False
        Dim User As String = Settings.Get(Of String)("LoginAuthEmail").BeforeFirst(ChrW(168)).Trim
        Dim Pass As String = Settings.Get(Of String)("LoginAuthPass").BeforeFirst(ChrW(168)).Trim
        If User = "" OrElse Pass = "" Then Return False
        Try
            Dim Info As JObject = LoginSession(User, Pass)
            Dim Uid As Long = CLng(JsonStr(Info, "uid", "0"))
            Dim Nick As String = JsonStr(Info, "nickname")
            If Uid <= 0 Then Return False
            RunInUiWait(
                Sub()
                    ApplyAccountUi(Uid, Nick)
                    SaveLogin()
                    LoadMine()
                End Sub)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, "自动重新登录 LittleSkin 失败")
            Return False
        End Try
    End Function
    Private Sub BtnLogout_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnLogout.Click
        ClearLogin()
        Hint("已退出 LittleSkin 账号", HintType.Blue)
    End Sub

    Private Sub BtnMineRefresh_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnMineRefresh.Click
        LoadMine()
    End Sub

    ''' <summary>
    ''' 重置分页并拉取自己的衣柜与上传的皮肤。
    ''' </summary>
    Private Sub LoadMine()
        If Not IsLoggedIn Then Return
        If IsClosetLoading OrElse IsUploadLoading Then Return
        ClosetPage = 1
        UploadPage = 1
        MinePending = 2
        IsMineLoaded = False
        BtnMineRefresh.IsEnabled = False
        LoadCloset()
        LoadUploads()
    End Sub

    ''' <summary>
    ''' 按页码拉取自己的衣柜。
    ''' </summary>
    Private Sub LoadCloset()
        If Not IsLoggedIn OrElse IsClosetLoading Then Return
        IsClosetLoading = True
        BtnClosetPrev.IsEnabled = False
        BtnClosetNext.IsEnabled = False
        PanCloset.Children.Clear()
        LabClosetEmpty.Text = "衣柜加载中…"
        LabClosetEmpty.Visibility = Visibility.Visible
        Dim ReqPage As Integer = ClosetPage
        Dim Uid As Long = AccountUid
        Dim Nick As String = AccountName
        RunInNewThread(
            Sub()
                Dim Skins As List(Of WardrobeSkin) = Nothing
                Dim HasNext As Boolean = False
                Dim ErrMsg As String = ""
                Try
                    Dim Json As JObject = JObject.Parse(HttpGet(ApiBase & "/user/closet/list?page=" & ReqPage, AcceptJson:=True))
                    Skins = New List(Of WardrobeSkin)
                    Dim Data = TryCast(Json("data"), JArray)
                    If Data IsNot Nothing Then
                        For Each Node As JObject In Data.OfType(Of JObject)()
                            Dim Source As JObject = If(TryCast(Node("item"), JObject), Node)
                            Dim TidText As String = JsonStr(Source, "tid")
                            If TidText = "" Then TidText = JsonStr(Source, "id")
                            Dim TidValue As Long = 0
                            Long.TryParse(TidText, TidValue)
                            Dim NameText As String = JsonStr(Source, "name")
                            If NameText = "" Then NameText = JsonStr(Source, "title")
                            Dim Hash As String = JsonStr(Source, "hash")
                            If Hash = "" Then Hash = JsonStr(Source, "skin")
                            Skins.Add(New WardrobeSkin With {
                                .Tid = TidValue,
                                .Name = NameText,
                                .Type = JsonStr(Source, "type"),
                                .Hash = Hash,
                                .Uploader = Uid,
                                .Nickname = Nick,
                                .Origin = "衣柜"
                            })
                        Next
                    End If
                    HasNext = ParseHasNext(Json, ReqPage)
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "获取 LittleSkin 衣柜失败")
                End Try
                RunInUi(
                    Sub()
                        IsClosetLoading = False
                        MinePending = Math.Max(0, MinePending - 1)
                        If MinePending = 0 Then
                            BtnMineRefresh.IsEnabled = True
                            IsMineLoaded = True
                        End If
                        If Skins Is Nothing Then
                            LabClosetEmpty.Text = "衣柜加载失败：" & ErrMsg
                            LabClosetEmpty.Visibility = Visibility.Visible
                        ElseIf Skins.Count = 0 Then
                            LabClosetEmpty.Text = "衣柜里还没有皮肤，去下面的社区皮肤库挑几个喜欢的吧"
                            LabClosetEmpty.Visibility = Visibility.Visible
                        Else
                            LabClosetEmpty.Visibility = Visibility.Collapsed
                            For Each Skin As WardrobeSkin In Skins
                                PanCloset.Children.Add(BuildSkinCard(Skin))
                            Next
                        End If
                        ClosetHasNext = HasNext
                        LabClosetPage.Text = "第 " & ReqPage & " 页"
                        BtnClosetPrev.IsEnabled = ReqPage > 1
                        BtnClosetNext.IsEnabled = HasNext AndAlso Skins IsNot Nothing AndAlso Skins.Count > 0
                    End Sub)
            End Sub, "WardrobeCloset", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 按页码拉取自己上传的皮肤。
    ''' </summary>
    Private Sub LoadUploads()
        If Not IsLoggedIn OrElse IsUploadLoading Then Return
        IsUploadLoading = True
        BtnUploadPrev.IsEnabled = False
        BtnUploadNext.IsEnabled = False
        PanUpload.Children.Clear()
        LabUploadEmpty.Text = "上传的皮肤加载中…"
        LabUploadEmpty.Visibility = Visibility.Visible
        Dim ReqPage As Integer = UploadPage
        Dim Uid As Long = AccountUid
        RunInNewThread(
            Sub()
                Dim Skins As List(Of WardrobeSkin) = Nothing
                Dim HasNext As Boolean = False
                Dim ErrMsg As String = ""
                Try
                    Dim Json As JObject = JObject.Parse(HttpGet(ApiBase & "/skinlib/list?page=" & ReqPage & "&sort=time&uploader=" & Uid, AcceptJson:=True))
                    Skins = New List(Of WardrobeSkin)
                    Dim Data = TryCast(Json("data"), JArray)
                    If Data IsNot Nothing Then
                        For Each Node As JObject In Data.OfType(Of JObject)()
                            Skins.Add(New WardrobeSkin With {
                                .Tid = CLng(JsonStr(Node, "tid", "0")),
                                .Name = JsonStr(Node, "name"),
                                .Type = JsonStr(Node, "type"),
                                .Nickname = JsonStr(Node, "nickname"),
                                .Uploader = CLng(JsonStr(Node, "uploader", "0")),
                                .Likes = CInt(JsonStr(Node, "likes", "0")),
                                .Hd = String.Equals(JsonStr(Node, "hd"), "true", StringComparison.OrdinalIgnoreCase),
                                .Origin = "我的上传"
                            })
                        Next
                    End If
                    HasNext = ParseHasNext(Json, ReqPage)
                Catch ex As Exception
                    ErrMsg = ex.Message
                    Logger.Warn(ex, "获取 LittleSkin 上传列表失败")
                End Try
                RunInUi(
                    Sub()
                        IsUploadLoading = False
                        MinePending = Math.Max(0, MinePending - 1)
                        If MinePending = 0 Then
                            BtnMineRefresh.IsEnabled = True
                            IsMineLoaded = True
                        End If
                        If Skins Is Nothing Then
                            LabUploadEmpty.Text = "上传列表加载失败：" & ErrMsg
                            LabUploadEmpty.Visibility = Visibility.Visible
                        ElseIf Skins.Count = 0 Then
                            LabUploadEmpty.Text = "你还没有上传过公开皮肤"
                            LabUploadEmpty.Visibility = Visibility.Visible
                        Else
                            LabUploadEmpty.Visibility = Visibility.Collapsed
                            For Each Skin As WardrobeSkin In Skins
                                PanUpload.Children.Add(BuildSkinCard(Skin))
                            Next
                        End If
                        UploadHasNext = HasNext
                        LabUploadPage.Text = "第 " & ReqPage & " 页"
                        BtnUploadPrev.IsEnabled = ReqPage > 1
                        BtnUploadNext.IsEnabled = HasNext AndAlso Skins IsNot Nothing AndAlso Skins.Count > 0
                    End Sub)
            End Sub, "WardrobeUpload", ThreadPriority.BelowNormal)
    End Sub

    Private Sub BtnClosetPrev_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnClosetPrev.Click
        If IsClosetLoading OrElse ClosetPage <= 1 Then Return
        ClosetPage -= 1
        LoadCloset()
    End Sub

    Private Sub BtnClosetNext_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnClosetNext.Click
        If IsClosetLoading OrElse Not ClosetHasNext Then Return
        ClosetPage += 1
        LoadCloset()
    End Sub

    Private Sub BtnUploadPrev_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnUploadPrev.Click
        If IsUploadLoading OrElse UploadPage <= 1 Then Return
        UploadPage -= 1
        LoadUploads()
    End Sub

    Private Sub BtnUploadNext_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnUploadNext.Click
        If IsUploadLoading OrElse Not UploadHasNext Then Return
        UploadPage += 1
        LoadUploads()
    End Sub

    Private Sub ApplyAccountUi(Uid As Long, Nick As String)
        IsLoggedIn = True
        AccountUid = Uid
        AccountName = If(Nick = "", "LittleSkin 用户", Nick)
        PanLogin.Visibility = Visibility.Collapsed
        PanAccount.Visibility = Visibility.Visible
        CardMine.Visibility = Visibility.Visible
        CardMineTip.Visibility = Visibility.Collapsed
        LabAccountName.Text = AccountName
        LabAccountInfo.Text = "LittleSkin UID " & Uid & " · 衣柜与上传的皮肤会显示在下方"
        RefreshApplyUi()
    End Sub

    Private Sub ClearLogin()
        IsLoggedIn = False
        AccountUid = 0
        AccountName = ""
        CookieJar = New Net.CookieContainer()
        Settings.Set("WardrobeUid", 0L)
        Settings.Set("WardrobeNickname", "")
        Settings.Set("WardrobeCookies", "")
        PanAccount.Visibility = Visibility.Collapsed
        PanLogin.Visibility = Visibility.Visible
        CardMine.Visibility = Visibility.Collapsed
        CardMineTip.Visibility = Visibility.Visible
        PanCloset.Children.Clear()
        PanUpload.Children.Clear()
        ClosetPage = 1
        UploadPage = 1
        ClosetHasNext = False
        UploadHasNext = False
        MinePending = 0
        LabClosetPage.Text = "第 1 页"
        LabUploadPage.Text = "第 1 页"
        BtnClosetPrev.IsEnabled = False
        BtnClosetNext.IsEnabled = False
        BtnUploadPrev.IsEnabled = False
        BtnUploadNext.IsEnabled = False
        LabLoginTip.Text = "登录后可查看并一键使用自己衣柜里的皮肤。账号信息仅保存在本机，不会上传到任何其它服务器。"
        RefreshApplyUi()
    End Sub

    Private Sub SaveLogin()
        Settings.Set("WardrobeUid", AccountUid)
        Settings.Set("WardrobeNickname", AccountName)
        Dim Raw As String = SerializeCookies()
        If Raw <> "" AndAlso Raw <> "[]" Then Settings.Set("WardrobeCookies", Raw)
    End Sub

#End Region

#Region "工具"

    ''' <summary>
    ''' 用账号密码完成一次 LittleSkin 登录，成功时返回用户信息，失败时抛出带说明的异常。
    ''' </summary>
    Private Shared Function LoginSession(User As String, Pass As String) As JObject
        CookieJar = New Net.CookieContainer()
        Dim LoginPage As String = HttpGet(ApiBase & "/auth/login")
        Dim Token As String = ExtractCsrf(LoginPage)
        If Token = "" Then Throw New Exception("未能获取 LittleSkin 的登录校验信息")
        'Blessing Skin 用 keep 表示“记住登录”，remember 仅为兼容其它分支
        Dim PostResult As String = HttpPostForm(ApiBase & "/auth/login", ApiBase & "/auth/login",
                             New Dictionary(Of String, String) From {
                                 {"_token", Token},
                                 {"identification", User},
                                 {"password", Pass},
                                 {"keep", "1"}},
                             GetCookieValue("XSRF-TOKEN"))
        Dim PostJson As JObject = TryParseJson(PostResult)
        If PostJson IsNot Nothing Then
            Dim Code As Long = 0
            Long.TryParse(JsonStr(PostJson, "code", "0"), Code)
            If Code <> 0 Then Throw New Exception(JsonStr(PostJson, "message", "登录失败，请检查账号信息"))
        End If
        Dim Info As JObject = FetchBlessingUser()
        If Info Is Nothing Then Throw New Exception("邮箱或角色名与密码不匹配")
        Return Info
    End Function

    ''' <summary>
    ''' 判断错误信息是否表示会话已经失效。
    ''' </summary>
    Private Shared Function IsSessionExpired(Message As String) As Boolean
        If String.IsNullOrEmpty(Message) Then Return False
        Return Message.Contains("登录状态已过期") OrElse Message.Contains("重新登录")
    End Function
    ''' <summary>
    ''' 判断加入衣柜失败是否只是“纹理已经在衣柜里”，这种情况可以继续设置角色。
    ''' </summary>
    Private Shared Function IsClosetDuplicate(Message As String) As Boolean
        If String.IsNullOrEmpty(Message) Then Return False
        Dim Text As String = Message.ToLowerInvariant()
        Return Message.Contains("收藏") OrElse Message.Contains("衣柜") OrElse
               Text.Contains("already") OrElse Text.Contains("duplicate")
    End Function

    ''' <summary>
    ''' 安全读取 JSON 字符串字段。
    ''' </summary>
    Private Shared Function JsonStr(Node As JObject, Key As String, Optional DefaultValue As String = "") As String
        Dim Token = Node(Key)
        If Token Is Nothing OrElse Token.Type = JTokenType.Null Then Return DefaultValue
        Return Token.ToString()
    End Function

    ''' <summary>
    ''' 判断分页接口是否还有下一页。
    ''' </summary>
    Private Shared Function ParseHasNext(Json As JObject, CurrentPage As Integer) As Boolean
        Dim NextNode = Json("next_page_url")
        If NextNode IsNot Nothing AndAlso NextNode.Type <> JTokenType.Null AndAlso NextNode.ToString() <> "" Then Return True
        Dim LastNode = Json("last_page")
        If LastNode IsNot Nothing AndAlso LastNode.Type <> JTokenType.Null Then
            Dim LastPage As Long = 0
            Long.TryParse(LastNode.ToString(), LastPage)
            If LastPage > 0 Then Return LastPage > CurrentPage
        End If
        Return False
    End Function

    ''' <summary>
    ''' 皮肤的预览图地址：优先使用渲染图，缺失 tid 时退回原始纹理。
    ''' </summary>
    Private Shared Function SkinPreviewUrl(Skin As WardrobeSkin, Height As Integer) As String
        If Skin Is Nothing Then Return PlaceholderImage
        If Skin.Tid > 0 Then Return ApiBase & "/preview/" & Skin.Tid & "?height=" & Height & "&png"
        If Not String.IsNullOrWhiteSpace(Skin.Hash) Then Return ApiBase & "/textures/" & Skin.Hash
        Return PlaceholderImage
    End Function

    ''' <summary>
    ''' 把接口中的模型类型转成中文。
    ''' </summary>
    Private Shared Function TypeText(Type As String) As String
        Select Case Type.ToLowerInvariant()
            Case "steve" : Return "Steve"
            Case "alex" : Return "Alex"
            Case "cape" : Return "披风"
            Case Else : Return "皮肤"
        End Select
    End Function

    ''' <summary>
    ''' 带共享 Cookie 的 GET 请求。ThrowOnError 为真时把 401/403 等状态转成可读的中文提示。
    ''' </summary>
    Private Shared Function HttpGet(Url As String, Optional AcceptJson As Boolean = False, Optional ThrowOnError As Boolean = False) As String
        Dim Handler As New HttpClientHandler With {
            .CookieContainer = CookieJar,
            .UseCookies = True,
            .AllowAutoRedirect = True
        }
        Using Client As New HttpClient(Handler)
            Client.Timeout = TimeSpan.FromSeconds(20)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUA)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9")
            If AcceptJson Then Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Dim Resp As HttpResponseMessage = Client.GetAsync(Url).Result
            If ThrowOnError AndAlso Not Resp.IsSuccessStatusCode Then
                Dim Status As Integer = CInt(Resp.StatusCode)
                If Status = 401 OrElse Status = 419 Then
                    Throw New Exception("登录状态已过期，请重新登录 LittleSkin 账号")
                ElseIf Status = 403 Then
                    Throw New Exception("账号权限不足，请先在 LittleSkin 验证邮箱后再试")
                Else
                    Throw New Exception("HTTP " & Status & " " & Resp.ReasonPhrase)
                End If
            End If
            Return Resp.Content.ReadAsStringAsync().Result
        End Using
    End Function

    ''' <summary>
    ''' 带共享 Cookie 的表单 POST 请求。
    ''' </summary>
    Private Shared Function HttpPostForm(Url As String, Referer As String, Data As Dictionary(Of String, String),
                                         Optional XsrfToken As String = "", Optional ThrowOnError As Boolean = False) As String
        Dim Handler As New HttpClientHandler With {
            .CookieContainer = CookieJar,
            .UseCookies = True,
            .AllowAutoRedirect = True
        }
        Using Client As New HttpClient(Handler)
            Client.Timeout = TimeSpan.FromSeconds(25)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUA)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9")
            If ThrowOnError Then Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Dim Req As New HttpRequestMessage(HttpMethod.Post, Url) With {
                .Content = New FormUrlEncodedContent(Data)
            }
            Req.Headers.Referrer = New Uri(Referer)
            If XsrfToken <> "" Then Req.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", Net.WebUtility.UrlDecode(XsrfToken))
            Dim Resp As HttpResponseMessage = Client.SendAsync(Req).Result
            If ThrowOnError AndAlso Not Resp.IsSuccessStatusCode Then
                Dim Status As Integer = CInt(Resp.StatusCode)
                If Status = 401 OrElse Status = 419 Then
                    Throw New Exception("登录状态已过期，请重新登录 LittleSkin 账号")
                ElseIf Status = 403 Then
                    Throw New Exception("账号权限不足，请先在 LittleSkin 验证邮箱后再试")
                Else
                    Throw New Exception("HTTP " & Status & " " & Resp.ReasonPhrase)
                End If
            End If
            Return Resp.Content.ReadAsStringAsync().Result
        End Using
    End Function

    ''' <summary>
    ''' 带共享 Cookie 的 JSON PUT 请求。LittleSkin 的角色设置接口要求同时携带 X-XSRF-TOKEN。
    ''' </summary>
    Private Shared Function HttpPutJson(Url As String, Referer As String, JsonBody As String) As String
        Dim Handler As New HttpClientHandler With {
            .CookieContainer = CookieJar,
            .UseCookies = True,
            .AllowAutoRedirect = True
        }
        Using Client As New HttpClient(Handler)
            Client.Timeout = TimeSpan.FromSeconds(25)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUA)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9")
            Dim Req As New HttpRequestMessage(HttpMethod.Put, Url) With {
                .Content = New StringContent(JsonBody, System.Text.Encoding.UTF8, "application/json")
            }
            Req.Headers.Referrer = New Uri(Referer)
            Dim Xsrf As String = GetCookieValue("XSRF-TOKEN")
            If Xsrf <> "" Then Req.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", Net.WebUtility.UrlDecode(Xsrf))
            Dim Resp As HttpResponseMessage = Client.SendAsync(Req).Result
            If Resp.StatusCode = Net.HttpStatusCode.Unauthorized OrElse CInt(Resp.StatusCode) = 419 Then
                Throw New Exception("登录状态已过期，请重新登录 LittleSkin 账号")
            End If
            If CInt(Resp.StatusCode) = 403 Then
                Throw New Exception("账号权限不足，请先在 LittleSkin 验证邮箱后再试")
            End If
            If Not Resp.IsSuccessStatusCode Then Throw New Exception("HTTP " & CInt(Resp.StatusCode) & " " & Resp.ReasonPhrase)
            Return Resp.Content.ReadAsStringAsync().Result
        End Using
    End Function

    ''' <summary>
    ''' 读取账号下的所有角色；没有角色时抛出便于提示的异常。
    ''' 接口在不同版本下可能返回裸数组或包在 data 里的对象，这里都兼容。
    ''' </summary>
    Private Shared Function FetchAccountPlayers() As List(Of WardrobePlayer)
        Dim Root As JToken = JToken.Parse(HttpGet(ApiBase & "/user/player/list", AcceptJson:=True, ThrowOnError:=True))
        Dim Arr As JArray = TryCast(Root, JArray)
        If Arr Is Nothing Then
            Dim Json As JObject = TryCast(Root, JObject)
            If Json IsNot Nothing Then
                Dim Code As Long = 0
                Long.TryParse(JsonStr(Json, "code", "0"), Code)
                If Code <> 0 Then Throw New Exception(JsonStr(Json, "message", "获取角色列表失败"))
                Dim Data As JToken = Json("data")
                Arr = TryCast(Data, JArray)
                If Arr Is Nothing Then
                    Dim Obj As JObject = TryCast(Data, JObject)
                    If Obj IsNot Nothing Then Arr = TryCast(Obj("players"), JArray)
                End If
            End If
        End If
        Dim Result As New List(Of WardrobePlayer)
        If Arr IsNot Nothing Then
            For Each Node As JToken In Arr
                Dim Player As JObject = TryCast(Node, JObject)
                If Player Is Nothing Then Continue For
                Dim Name As String = JsonStr(Player, "name")
                If Name = "" Then Continue For
                Dim Pid As Long = 0
                Long.TryParse(JsonStr(Player, "pid", JsonStr(Player, "id")), Pid)
                Result.Add(New WardrobePlayer With {.Pid = Pid, .Name = Name})
            Next
        End If
        If Result.Count = 0 Then Throw New Exception("账号下还没有角色，请先到 LittleSkin 网站创建一个角色")
        Return Result
    End Function

    ''' <summary>
    ''' 把指定纹理设为账号角色的当前皮肤/披风；成功时返回空字符串，否则返回错误信息。
    ''' 与 LittleSkin 网站一致：角色只能使用衣柜里的纹理，因此先加入衣柜，再设置到角色。
    ''' </summary>
    Private Shared Function ApplyTextureToAccount(Skin As WardrobeSkin, Player As WardrobePlayer) As String
        If Player Is Nothing Then Return "未指定角色"
        If Player.Pid <= 0 Then Return "未能获取角色「" & Player.Name & "」的编号，请重新登录后再试"
        Dim IsCape As Boolean = Skin.Type.ToLowerInvariant() = "cape"
        Dim ClosetName As String = If(String.IsNullOrWhiteSpace(Skin.Name), "LittleSkin 纹理", Skin.Name)
        '1. 加入衣柜（POST 表单，不是 PUT；PUT 只用于重命名）
        Try
            Dim AddRaw As String = HttpPostForm(ApiBase & "/user/closet", ApiBase & "/user/closet",
                New Dictionary(Of String, String) From {
                    {"tid", Skin.Tid.ToString()},
                    {"name", ClosetName}
                }, GetCookieValue("XSRF-TOKEN"), ThrowOnError:=True)
            Dim AddJson As JObject = TryParseJson(AddRaw)
            If AddJson IsNot Nothing Then
                Dim AddCode As Long = 0
                Long.TryParse(JsonStr(AddJson, "code", "0"), AddCode)
                If AddCode <> 0 Then
                    Dim Msg As String = JsonStr(AddJson, "message")
                    '“已经收藏过这个材质啦”说明纹理已在衣柜中，属于可继续的状态，不当作失败
                    If Msg <> "" AndAlso Not IsClosetDuplicate(Msg) Then Return Msg
                End If
            End If
        Catch ex As Exception
            Return ex.Message
        End Try
        '2. 设为角色当前皮肤或披风。路由参数是角色的 pid，不是角色名
        Dim Url As String = ApiBase & "/user/player/" & Player.Pid & "/textures"
        Dim Field As String = If(IsCape, "cape", "skin")
        Try
            Dim Raw As String = HttpPutJson(Url, ApiBase & "/user/player", "{""" & Field & """:" & Skin.Tid & "}")
            Dim Json As JObject = TryParseJson(Raw)
            If Json Is Nothing Then Return "" '非 JSON 响应说明请求已被接受
            Dim Code As Long = 0
            Long.TryParse(JsonStr(Json, "code", "0"), Code)
            If Code <> 0 Then Return JsonStr(Json, "message", "应用失败")
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

    ''' <summary>
    ''' 尝试解析 JSON，失败时返回 Nothing。
    ''' </summary>
    Private Shared Function TryParseJson(Raw As String) As JObject
        If String.IsNullOrWhiteSpace(Raw) Then Return Nothing
        Try
            Return JObject.Parse(Raw)
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' 带共享 Cookie 的 DELETE 请求。LittleSkin 的移除衣柜接口同时要求 X-XSRF-TOKEN。
    ''' </summary>
    Private Shared Function HttpDelete(Url As String, Referer As String) As String
        Dim Handler As New HttpClientHandler With {
            .CookieContainer = CookieJar,
            .UseCookies = True,
            .AllowAutoRedirect = True
        }
        Using Client As New HttpClient(Handler)
            Client.Timeout = TimeSpan.FromSeconds(25)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUA)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9")
            Dim Req As New HttpRequestMessage(HttpMethod.Delete, Url)
            Req.Headers.Referrer = New Uri(Referer)
            Dim Xsrf As String = GetCookieValue("XSRF-TOKEN")
            If Xsrf <> "" Then Req.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", Net.WebUtility.UrlDecode(Xsrf))
            Dim Resp As HttpResponseMessage = Client.SendAsync(Req).Result
            If Resp.StatusCode = Net.HttpStatusCode.Unauthorized OrElse CInt(Resp.StatusCode) = 419 Then
                Throw New Exception("登录状态已过期，请重新登录 LittleSkin 账号")
            End If
            If CInt(Resp.StatusCode) = 403 Then
                Throw New Exception("账号权限不足，请先在 LittleSkin 验证邮箱后再试")
            End If
            If Not Resp.IsSuccessStatusCode Then Throw New Exception("HTTP " & CInt(Resp.StatusCode) & " " & Resp.ReasonPhrase)
            Return Resp.Content.ReadAsStringAsync().Result
        End Using
    End Function

    ''' <summary>
    ''' 带共享 Cookie 的多部分表单 POST 请求，用于上传纹理文件。
    ''' </summary>
    Private Shared Function HttpPostMultipart(Url As String, Referer As String,
                                              TextFields As Dictionary(Of String, String),
                                              FileField As String, FilePath As String) As String
        Dim Handler As New HttpClientHandler With {
            .CookieContainer = CookieJar,
            .UseCookies = True,
            .AllowAutoRedirect = True
        }
        Using Client As New HttpClient(Handler)
            Client.Timeout = TimeSpan.FromSeconds(60)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUA)
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json")
            Client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9")
            Dim Form As New MultipartFormDataContent()
            For Each Pair In TextFields
                Form.Add(New StringContent(Pair.Value, System.Text.Encoding.UTF8), Pair.Key)
            Next
            Dim Bytes As Byte() = IO.File.ReadAllBytes(FilePath)
            Dim FileContent As New ByteArrayContent(Bytes)
            FileContent.Headers.ContentType = New Net.Http.Headers.MediaTypeHeaderValue("image/png")
            Form.Add(FileContent, FileField, IO.Path.GetFileName(FilePath))
            Dim Req As New HttpRequestMessage(HttpMethod.Post, Url) With {.Content = Form}
            Req.Headers.Referrer = New Uri(Referer)
            Dim Xsrf As String = GetCookieValue("XSRF-TOKEN")
            If Xsrf <> "" Then Req.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", Net.WebUtility.UrlDecode(Xsrf))
            Dim Resp As HttpResponseMessage = Client.SendAsync(Req).Result
            If Resp.StatusCode = Net.HttpStatusCode.Unauthorized OrElse CInt(Resp.StatusCode) = 419 Then
                Throw New Exception("登录状态已过期，请重新登录 LittleSkin 账号")
            End If
            If CInt(Resp.StatusCode) = 403 Then
                Throw New Exception("账号权限不足，请先在 LittleSkin 验证邮箱后再试")
            End If
            Return Resp.Content.ReadAsStringAsync().Result
        End Using
    End Function

    ''' <summary>
    ''' 读取衣柜中所有纹理的编号。接口按页返回，这里把前几页都取回来。
    ''' 条目结构与衣柜列表一致，tid 可能直接放在顶层，也可能包在 item 里。
    ''' </summary>
    Private Shared Function FetchClosetIds() As List(Of Long)
        Dim Result As New List(Of Long)
        For Page As Integer = 1 To 5
            Dim Raw As String = HttpGet(ApiBase & "/user/closet/list?page=" & Page, AcceptJson:=True, ThrowOnError:=True)
            Dim Json As JObject = TryParseJson(Raw)
            If Json Is Nothing Then Exit For
            Dim Code As Long = 0
            Long.TryParse(JsonStr(Json, "code", "0"), Code)
            If Code <> 0 Then Throw New Exception(JsonStr(Json, "message", "获取衣柜列表失败"))
            Dim Data As JArray = TryCast(Json("data"), JArray)
            If Data Is Nothing OrElse Data.Count = 0 Then Exit For
            For Each Node As JToken In Data
                Dim Item As JObject = TryCast(Node, JObject)
                If Item Is Nothing Then Continue For
                Dim Source As JObject = If(TryCast(Item("item"), JObject), Item)
                Dim Tid As Long = 0
                Long.TryParse(JsonStr(Source, "tid", JsonStr(Source, "id", "0")), Tid)
                If Tid <= 0 Then
                    Dim Texture As JObject = TryCast(Source("texture"), JObject)
                    If Texture IsNot Nothing Then Long.TryParse(JsonStr(Texture, "tid", "0"), Tid)
                End If
                If Tid > 0 Then Result.Add(Tid)
            Next
            If Not ParseHasNext(Json, Page) Then Exit For
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 从衣柜中移除指定纹理；成功返回空字符串，否则返回错误信息。
    ''' </summary>
    Private Shared Function RemoveFromCloset(Tid As Long) As String
        If Tid <= 0 Then Return "纹理编号无效"
        Try
            Dim Raw As String = HttpDelete(ApiBase & "/user/closet/" & Tid, ApiBase & "/user/closet")
            Dim Json As JObject = TryParseJson(Raw)
            If Json Is Nothing Then Return ""
            Dim Code As Long = 0
            Long.TryParse(JsonStr(Json, "code", "0"), Code)
            If Code <> 0 Then Return JsonStr(Json, "message", "移除失败")
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

    ''' <summary>
    ''' 上传纹理文件；成功返回空字符串，否则返回错误信息。
    ''' </summary>
    Private Shared Function UploadTexture(FilePath As String, SkinName As String, TextureType As String, IsPublic As Boolean) As String
        If Not IO.File.Exists(FilePath) Then Return "找不到要上传的文件"
        Dim Fields As New Dictionary(Of String, String) From {
            {"name", SkinName},
            {"type", TextureType},
            {"public", If(IsPublic, "1", "0")},
            {"ignoreSimCheck", "1"},
            {"setUploader", "1"},
            {"source", "0"},
            {"link", ""}
        }
        Try
            Dim Raw As String = HttpPostMultipart(ApiBase & "/texture", ApiBase & "/texture", Fields, "file", FilePath)
            Dim Json As JObject = TryParseJson(Raw)
            If Json Is Nothing Then Return ""
            Dim Code As Long = 0
            Long.TryParse(JsonStr(Json, "code", "0"), Code)
            If Code <> 0 Then Return JsonStr(Json, "message", "上传失败")
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

    ''' <summary>
    ''' 把字符串编码成 JSON 字面量，避免皮肤名里的引号破坏请求体。
    ''' </summary>
    Private Shared Function JsonEncode(Text As String) As String
        Return Newtonsoft.Json.JsonConvert.ToString(If(Text, ""))
    End Function

    ''' <summary>
    ''' 读取当前会话中指定名称的 Cookie 值。
    ''' </summary>
    Private Shared Function GetCookieValue(Name As String) As String
        For Each C As Net.Cookie In CookieJar.GetCookies(New Uri(ApiBase))
            If C.Name = Name Then Return C.Value
        Next
        Return ""
    End Function

    ''' <summary>
    ''' 从登录页的 HTML 中取出 CSRF Token。
    ''' </summary>
    Private Shared Function ExtractCsrf(Html As String) As String
        Dim M As Match = Regex.Match(Html, "name=""csrf-token"" content=""([^""]+)""")
        If M.Success Then Return M.Groups(1).Value
        M = Regex.Match(Html, "name=""_token"" value=""([^""]+)""")
        If M.Success Then Return M.Groups(1).Value
        Return ""
    End Function

    ''' <summary>
    ''' 从页面内嵌的 window.blessing 中取出当前登录用户；未登录或页面不含该信息时返回 Nothing。
    ''' </summary>
    Private Shared Function ParseBlessingUser(Html As String) As JObject
        If String.IsNullOrWhiteSpace(Html) Then Return Nothing
        Dim M As Match = Regex.Match(Html, "window\.blessing\s*=\s*(\{[\s\S]*?\})\s*;\s*</script>")
        If Not M.Success Then M = Regex.Match(Html, "window\.blessing\s*=\s*(\{[\s\S]*?\})</script>")
        If Not M.Success Then Return Nothing
        Dim Json As JObject
        Try
            Json = JObject.Parse(M.Groups(1).Value)
        Catch ex As Exception
            Logger.Warn(ex, "解析 LittleSkin 的 blessing 数据失败")
            Return Nothing
        End Try
        Dim User = Json("user")
        If User Is Nothing OrElse User.Type = JTokenType.Null Then Return Nothing
        Return TryCast(User, JObject)
    End Function

    ''' <summary>
    ''' 读取当前会话对应的 LittleSkin 用户信息；未登录时返回 Nothing。
    ''' 网络异常会直接抛出，以便调用方区分“登录已过期”与“网络不可用”。
    ''' </summary>
    Private Shared Function FetchBlessingUser() As JObject
        '未登录时 /user 会跳转到登录页，此时页面里的 user 为 null
        Dim Info As JObject = ParseBlessingUser(HttpGet(ApiBase & "/user"))
        If Info IsNot Nothing Then Return Info
        '兜底：从首页再确认一次，避免个别页面不携带 blessing 导致误判
        Return ParseBlessingUser(HttpGet(ApiBase & "/"))
    End Function

    ''' <summary>
    ''' 把当前会话 Cookie 序列化成 JSON，便于本地保存。
    ''' </summary>
    Private Shared Function SerializeCookies() As String
        Dim Arr As New JArray
        For Each C As Net.Cookie In CookieJar.GetCookies(New Uri(ApiBase))
            Dim Node As New JObject
            Node("n") = C.Name
            Node("v") = C.Value
            Node("p") = C.Path
            Node("e") = C.Expires.ToBinary()
            Arr.Add(Node)
        Next
        Return Arr.ToString(Newtonsoft.Json.Formatting.None)
    End Function

    ''' <summary>
    ''' 从本地保存的 JSON 恢复会话 Cookie。
    ''' </summary>
    Private Shared Sub DeserializeCookies(Raw As String)
        If String.IsNullOrWhiteSpace(Raw) Then Return
        Try
            Dim Arr As JArray = JArray.Parse(Raw)
            For Each Node As JObject In Arr.OfType(Of JObject)()
                Dim CookiePath As String = JsonStr(Node, "p")
                If CookiePath = "" Then CookiePath = "/"
                Dim C As New Net.Cookie(JsonStr(Node, "n"), JsonStr(Node, "v"), CookiePath)
                C.Domain = "littleskin.cn"
                Dim Expires As Long = CLng(JsonStr(Node, "e", "0"))
                C.Expires = If(Expires > 0, DateTime.FromBinary(Expires), DateTime.Now.AddDays(7))
                CookieJar.Add(C)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "恢复 LittleSkin 登录 Cookie 失败")
        End Try
    End Sub

#End Region

End Class