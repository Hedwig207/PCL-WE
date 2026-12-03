Public Class PageOtherMemorial

    '====== 可配置数据（网络头像与主页链接，待补充真实地址后替换即可）======'
    '"罗德"等个别悼念者若暂无可靠主页/头像，请留空，界面会自动隐藏对应按钮并显示本地占位头像。
    Private Const UrlAvatarLingwu As String = "pack://application:,,,/Images/Icons/Lingwu05.png" '零雾05 头像（本地打包资源）
    Private Const UrlHomeLingwu As String = "https://space.bilibili.com/350715147"   '零雾05 主页（Bilibili）
    Private Const UrlAvatarTechno As String = "pack://application:,,,/Images/Icons/Technoblade.png" 'Technoblade 头像（本地打包资源）
    Private Const UrlHomeTechno As String = "https://www.youtube.com/@Technoblade"
    Private Const UrlAvatarBrian As String = "pack://application:,,,/Images/Icons/Brian.png" '布莱恩 头像（本地打包资源）
    Private Const UrlHomeBrian As String = ""             '布莱恩 主页（暂无可靠地址，留空隐藏按钮）
    Private Const UrlAvatarRod As String = ""             '罗德 头像（留空）
    Private Const UrlHomeRod As String = ""               '罗德 主页（若你提供可靠链接，填入后按钮将自动显示）

    '====== 内部逻辑（无需改动）======'
    Private Shadows IsLoaded As Boolean = False
    Private Sub PageOtherMemorial_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsLoaded Then Return
        IsLoaded = True
        PanBack.ScrollToHome()
        InitAvatars()
        InitHomeButtons()
    End Sub

    Private Const PlaceholderAvatar As String = "pack://application:,,,/images/Icons/NoIcon.png"

    Private Sub InitAvatars()
        SetAvatar(ImgLingwu, UrlAvatarLingwu)
        SetAvatar(ImgLingwuBig, UrlAvatarLingwu)
        SetAvatar(ImgTechno, UrlAvatarTechno)
        SetAvatar(ImgTechnoBig, UrlAvatarTechno)
        SetAvatar(ImgBrian, UrlAvatarBrian)
        SetAvatar(ImgBrianBig, UrlAvatarBrian)
        SetAvatar(ImgRod, UrlAvatarRod)
        SetAvatar(ImgRodBig, UrlAvatarRod)
    End Sub

    Private Sub SetAvatar(Img As MyImage, Url As String)
        Img.Source = If(String.IsNullOrWhiteSpace(Url), PlaceholderAvatar, Url)
    End Sub

    Private Sub InitHomeButtons()
        SetHomeButton(BtnHomeLingwu, UrlHomeLingwu)
        SetHomeButton(BtnHomeTechno, UrlHomeTechno)
        SetHomeButton(BtnHomeBrian, UrlHomeBrian)
        SetHomeButton(BtnHomeRod, UrlHomeRod)
    End Sub

    Private Sub SetHomeButton(Btn As MyButton, Url As String)
        Btn.Visibility = If(Url.StartsWithF("http", True), Windows.Visibility.Visible, Windows.Visibility.Collapsed)
        Btn.Tag = Url
    End Sub

    Private Sub Card_Click(sender As Object, e As Windows.Input.MouseButtonEventArgs)
        PanList.Visibility = Windows.Visibility.Collapsed
        Select Case CType(sender, MyCard).Tag.ToString.ToLower
            Case "lingwu" : PanDetailLingwu.Visibility = Windows.Visibility.Visible
            Case "techno" : PanDetailTechno.Visibility = Windows.Visibility.Visible
            Case "brian" : PanDetailBrian.Visibility = Windows.Visibility.Visible
            Case "rod" : PanDetailRod.Visibility = Windows.Visibility.Visible
        End Select
        PanBack.ScrollToHome()
    End Sub

    Private Sub BtnHome_Click(sender As Object, e As Windows.Input.MouseButtonEventArgs) Handles BtnHomeLingwu.Click, BtnHomeTechno.Click, BtnHomeBrian.Click, BtnHomeRod.Click
        Dim Btn = CType(sender, MyButton)
        CustomEventService.SetEventType(Btn, CustomEvent.EventType.打开网页)
        CustomEventService.SetEventData(Btn, Btn.Tag?.ToString)
        Btn.RaiseCustomEvent()
    End Sub

    Private Sub Back_Click(sender As Object, e As Windows.Input.MouseButtonEventArgs) Handles BtnBackLingwu.Click, BtnBackTechno.Click, BtnBackBrian.Click, BtnBackRod.Click
        PanDetailLingwu.Visibility = Windows.Visibility.Collapsed
        PanDetailTechno.Visibility = Windows.Visibility.Collapsed
        PanDetailBrian.Visibility = Windows.Visibility.Collapsed
        PanDetailRod.Visibility = Windows.Visibility.Collapsed
        PanList.Visibility = Windows.Visibility.Visible
        PanBack.ScrollToHome()
    End Sub

End Class