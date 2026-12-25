'由于包含加解密等安全信息，本文件中的部分代码已被删除

Imports System.Text.RegularExpressions
Imports System.Windows.Shapes
Imports System.Windows.Media.Animation

Friend Module ModSecret

    '标注 PCL 的不同分支，仅用于替换标记
    Public Const VersionBranchMain As String = "OpenSource"
    '在开源版的注册表与常规版的注册表隔离，以防数据冲突
    Public Const RegFolder As String = "PCLDebug"
    '用于微软登录的 ClientId
    Public OAuthClientId As String = If(Environment.GetEnvironmentVariable("PCL_MS_CLIENT_ID"), BuiltinSecret("OAuthClientId"))
    'CurseForge API Key
    Public CurseForgeAPIKey As String = If(Environment.GetEnvironmentVariable("PCL_CURSEFORGE_API_KEY"), BuiltinSecret("CurseForgeAPIKey"))
    '用于匿名数据收集的腾讯云日志服务上报 URL，形如 https://{region}.cls.tencentcs.com/track?topic_id={topic_id}
    Public Const ClsBaseUrl As String = ""

#Region "内置密钥"

    ''' <summary>
    ''' 打包时嵌入的密钥文件名，对应项目根目录下的 Secrets.enc。
    ''' 该文件已被 .gitignore 屏蔽，不会随仓库上传。
    ''' </summary>
    Private Const SecretsResourceName As String = "PCL.Secrets.enc"

    ''' <summary>
    ''' 从打包时嵌入的 Secrets.enc 中读取指定键的值。
    ''' 文件不存在、键缺失或读取失败时返回空字符串，不影响启动器运行。
    ''' </summary>
    Friend Function BuiltinSecret(Key As String) As String
        Try
            Using Stream As IO.Stream = GetType(ModSecret).Assembly.GetManifestResourceStream(SecretsResourceName)
                If Stream Is Nothing Then Return ""
                Using Reader As New IO.StreamReader(Stream, Text.Encoding.UTF8)
                    Do While Not Reader.EndOfStream
                        Dim Line As String = Reader.ReadLine().Trim()
                        If Line = "" OrElse Line.StartsWith("#") Then Continue Do
                        Dim SplitIndex As Integer = Line.IndexOf("=")
                        If SplitIndex <= 0 Then Continue Do
                        If String.Equals(Line.Substring(0, SplitIndex).Trim(), Key, StringComparison.OrdinalIgnoreCase) Then
                            Return Line.Substring(SplitIndex + 1).Trim()
                        End If
                    Loop
                End Using
            End Using
        Catch ex As Exception
            Return ""
        End Try
        Return ""
    End Function

    ''' <summary>
    ''' 按「环境变量 → 本机设置 → 打包内置」的优先级解析密钥。
    ''' </summary>
    Friend Function ResolveSecret(EnvName As String, SettingName As String, BuiltinKey As String) As String
        Dim EnvValue As String = Environment.GetEnvironmentVariable(EnvName)
        If Not String.IsNullOrWhiteSpace(EnvValue) Then Return EnvValue
        Dim SavedValue As String = Settings.Get(Of String)(SettingName)
        If Not String.IsNullOrWhiteSpace(SavedValue) Then Return SavedValue
        Return BuiltinSecret(BuiltinKey)
    End Function

#End Region

#Region "网络鉴权"

    Public Const RestrictMcDownload As Boolean = False
    Friend Function SecretCdnSign(UrlWithMark As String) As String
        If Not UrlWithMark.EndsWithF("{CDN}") Then Return UrlWithMark
        Return UrlWithMark.Replace("{CDN}", "").Replace(" ", "%20")
    End Function
    ''' <summary>
    ''' 设置 Headers 的 UA、Referer。
    ''' </summary>
    Friend Sub SecretHeadersSign(Url As String, ByRef Req As HttpRequestMessage, Optional SimulateBrowserHeaders As Boolean = False)
        If Not Req.Headers.UserAgent.Any Then
            If Url.Contains("baidupcs.com") OrElse Url.Contains("baidu.com") Then
                Req.Headers.Add("User-Agent", "LogStatistic")  '#4951
            ElseIf SimulateBrowserHeaders Then
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)} Mozilla/5.0 AppleWebKit/537.36 Chrome/63.0.3239.132 Safari/537.36")
            Else
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)}")
            End If
        End If
        If Not SimulateBrowserHeaders Then Req.Headers.Add("Referer", $"http://{VersionCode}.open.pcl2.server/")
        If Url.Contains("api.curseforge.com") OrElse Url.Contains("forgecdn.net") Then Req.Headers.Add("x-api-key", CurseForgeAPIKey)
    End Sub

#End Region

#Region "主题"

    Public Color1 As New MyColor(52, 61, 74)
    Public Color2 As New MyColor(11, 91, 203)
    Public Color3 As New MyColor(19, 112, 243)
    Public Color4 As New MyColor(72, 144, 245)
    Public Color5 As New MyColor(150, 192, 249)
    Public Color6 As New MyColor(213, 230, 253)
    Public Color7 As New MyColor(222, 236, 253)
    Public Color8 As New MyColor(234, 242, 254)
    Public ColorBg0 As New MyColor(150, 192, 249)
    Public ColorBg1 As New MyColor(190, Color7)
    Public ColorGray1 As New MyColor(64, 64, 64)
    Public ColorGray2 As New MyColor(115, 115, 115)
    Public ColorGray3 As New MyColor(140, 140, 140)
    Public ColorGray4 As New MyColor(166, 166, 166)
    Public ColorGray5 As New MyColor(204, 204, 204)
    Public ColorGray6 As New MyColor(235, 235, 235)
    Public ColorGray7 As New MyColor(240, 240, 240)
    Public ColorGray8 As New MyColor(245, 245, 245)
    Public ColorSemiTransparent As New MyColor(1, Color8)

    Public ThemeNow As Integer = -1
    Public ColorHue As Integer = 212, ColorSat As Integer = 75, ColorLightAdjust As Integer = 10, ColorHueTopbarDelta As OneOf(Of Integer, Integer()) = 0
    Public ThemeDontClick As Integer = 0

    ''' <summary>
    ''' 当前是否应使用夜间深色主题：需要同时开启深色主题设置并处于夜间模式。
    ''' </summary>
    Public ReadOnly Property IsDarkTheme As Boolean
        Get
            If Not Settings.Get(Of Boolean)("UiThemeDark") Then Return False
            Return ModGlass.DayNightNow = 2
        End Get
    End Property

    Public Sub ThemeRefresh(Optional NewTheme As Integer = -1)
        Try
            ' 同一次切换里 RadioLauncherTheme 的 Changed 与 UiLauncherTheme 的 OnChanged 会各触发一次刷新，
            ' 重复应用整套主题（含磨砂玻璃染色）会让界面卡顿近一秒，这里直接跳过第二次
            Dim IsReapply As Boolean = NewTheme >= 0 AndAlso NewTheme = ThemeNow
            If NewTheme >= 0 Then ThemeNow = NewTheme
            If IsReapply Then Return

            ' WCL: 从Settings读取最新的HSL参数（关键修复！）
            ' 预设主题会覆盖这些值，只有自定义（14）与启动时的初始刷新（-1）才需要读取设置
            If ThemeNow = 14 OrElse ThemeNow < 0 Then
                ColorHue = Settings.Get(Of Integer)("UiLauncherHue")
                ColorSat = Settings.Get(Of Integer)("UiLauncherSat")
                ColorLightAdjust = Settings.Get(Of Integer)("UiLauncherLight")
            End If
            ' WCL: 读取顶栏渐变色差（UiLauncherDelta 以 90 为中性点，转换为 ±90 的色偏差值）
            ColorHueTopbarDelta = Settings.Get(Of Integer)("UiLauncherDelta") - 90

            ' WCL: 完整的主题预设（覆盖Settings中的默认值）
            Select Case ThemeNow
                Case 0  ' 龙猫蓝 → 海洋蓝
                    ColorHue = 212 : ColorSat = 75 : ColorLightAdjust = 10
                Case 1  ' 甜柠青 → 青绿色
                    ColorHue = 170 : ColorSat = 60 : ColorLightAdjust = 5
                Case 2  ' 小草绿 → 绿色
                    ColorHue = 120 : ColorSat = 50 : ColorLightAdjust = 5
                Case 3  ' 菠萝黄 → 黄色
                    ColorHue = 45 : ColorSat = 85 : ColorLightAdjust = 5
                Case 4  ' 橡木棕 → 棕色
                    ColorHue = 25 : ColorSat = 70 : ColorLightAdjust = 5
                Case 5  ' 玄素黑 → 黑灰
                    ColorHue = 210 : ColorSat = 5 : ColorLightAdjust = 0
                Case 6  ' 铁杆粉 → 粉色
                    ColorHue = 340 : ColorSat = 65 : ColorLightAdjust = 5
                Case 7  ' 神秘紫 → 紫色
                    ColorHue = 270 : ColorSat = 55 : ColorLightAdjust = 5
                Case 8  ' 秋仪金 → 金色
                    ColorHue = 40 : ColorSat = 80 : ColorLightAdjust = 5
                Case 9  ' 活跃橙 → 橙色
                    ColorHue = 22 : ColorSat = 85 : ColorLightAdjust = 5
                Case 10 ' 跳票红 → 红色
                    ColorHue = 2 : ColorSat = 70 : ColorLightAdjust = 5
                Case 11 ' 极客蓝 → 科技蓝
                    ColorHue = 220 : ColorSat = 72 : ColorLightAdjust = 5
                Case 12 ' 滑稽彩 → 彩虹色
                    ColorHue = 300 : ColorSat = 62 : ColorLightAdjust = 5
                Case 13 ' 欧皇彩 → 金橙色
                    ColorHue = 35 : ColorSat = 82 : ColorLightAdjust = 5
                Case 14 ' 自定义 → 使用滑块当前值，不覆盖
                Case 15 ' 圣诞彩 → 松针绿为主色，顶栏红金相间的圣诞缎带
                    ColorHue = 145 : ColorSat = 52 : ColorLightAdjust = 0
                Case 16 ' 雪夜 → 靛蓝夜空，顶栏被极光染成紫色
                    ColorHue = 226 : ColorSat = 46 : ColorLightAdjust = 0
            End Select
            ' 圣诞彩的顶栏渐变在任何刷新下都要保持，避免被设置里的默认色差覆盖
            ' 相对松针绿(145)：356 圣诞红、40 圣诞金，形成红 → 金 → 红的缎带
            If ThemeNow = 15 Then ColorHueTopbarDelta = New Integer() {211, -105, 211}
            ' 雪夜的顶栏是靛蓝(226)向紫罗兰偏移，像一层被极光染过的天幕
            If ThemeNow = 16 Then ColorHueTopbarDelta = New Integer() {0, 36, 0}

            Color1 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.2, 25 + ColorLightAdjust * 0.3)
            Color2 = New MyColor().FromHSL2(ColorHue, ColorSat, 45 + ColorLightAdjust)
            Color3 = New MyColor().FromHSL2(ColorHue, ColorSat, 55 + ColorLightAdjust)
            Color4 = New MyColor().FromHSL2(ColorHue, ColorSat, 65 + ColorLightAdjust)
            Color5 = New MyColor().FromHSL2(ColorHue, ColorSat, 80 + ColorLightAdjust * 0.4)
            Color6 = New MyColor().FromHSL2(ColorHue, ColorSat, 91 + ColorLightAdjust * 0.1)
            Color7 = New MyColor().FromHSL2(ColorHue, ColorSat, 95)
            Color8 = New MyColor().FromHSL2(ColorHue, ColorSat, 97)
            ColorBg0 = Color4 * 0.4 + Color5 * 0.4 + ColorGray4 * 0.2
            ColorBg1 = New MyColor(190, Color7)
            ColorGray1 = New MyColor(64, 64, 64)
            ColorGray2 = New MyColor(115, 115, 115)
            ColorGray3 = New MyColor(140, 140, 140)
            ColorGray4 = New MyColor(166, 166, 166)
            ColorGray5 = New MyColor(204, 204, 204)
            ColorGray6 = New MyColor(235, 235, 235)
            ColorGray7 = New MyColor(240, 240, 240)
            ColorGray8 = New MyColor(245, 245, 245)

            ' WCL: 夜间深色主题，反转亮度层级让文字变浅、表面变深
            If IsDarkTheme Then
                Color1 = New MyColor().FromHSL2(ColorHue, Math.Min(ColorSat, 30), 88)
                Color2 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.85, 72)
                Color3 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, 76)
                Color4 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.7, 62)
                Color5 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.45, 38)
                Color6 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.4, 31)
                Color7 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.35, 25)
                ' Color8 在浅色主题里是“最浅的背景”，同时又是顶栏按钮、顶栏标题等 White 主题的前景，
                ' 深色下保持浅色，避免图标与文字在深色背景上消失
                Color8 = New MyColor().FromHSL2(ColorHue, Math.Min(ColorSat, 20), 88)
                ColorBg0 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.4, 27)
                ColorBg1 = New MyColor(190, Color7)
                ColorGray1 = New MyColor().FromHSL2(210, 10, 92)
                ColorGray2 = New MyColor().FromHSL2(210, 9, 76)
                ColorGray3 = New MyColor().FromHSL2(210, 8, 64)
                ColorGray4 = New MyColor().FromHSL2(210, 8, 52)
                ColorGray5 = New MyColor().FromHSL2(210, 7, 42)
                ColorGray6 = New MyColor().FromHSL2(210, 8, 30)
                ColorGray7 = New MyColor().FromHSL2(210, 9, 24)
                ColorGray8 = New MyColor().FromHSL2(210, 10, 19)
            End If

            ColorSemiTransparent = New MyColor(1, Color8)
            Application.Current.Resources("ColorBrush1") = New SolidColorBrush(Color1)
            Application.Current.Resources("ColorBrush2") = New SolidColorBrush(Color2)
            Application.Current.Resources("ColorBrush3") = New SolidColorBrush(Color3)
            Application.Current.Resources("ColorBrush4") = New SolidColorBrush(Color4)
            Application.Current.Resources("ColorBrush5") = New SolidColorBrush(Color5)
            Application.Current.Resources("ColorBrush6") = New SolidColorBrush(Color6)
            Application.Current.Resources("ColorBrush7") = New SolidColorBrush(Color7)
            Application.Current.Resources("ColorBrush8") = New SolidColorBrush(Color8)
            Application.Current.Resources("ColorBrushBg0") = New SolidColorBrush(ColorBg0)
            Application.Current.Resources("ColorBrushBg1") = New SolidColorBrush(ColorBg1)
            Application.Current.Resources("ColorBrushGray1") = New SolidColorBrush(ColorGray1)
            Application.Current.Resources("ColorBrushGray2") = New SolidColorBrush(ColorGray2)
            Application.Current.Resources("ColorBrushGray3") = New SolidColorBrush(ColorGray3)
            Application.Current.Resources("ColorBrushGray4") = New SolidColorBrush(ColorGray4)
            Application.Current.Resources("ColorBrushGray5") = New SolidColorBrush(ColorGray5)
            Application.Current.Resources("ColorBrushGray6") = New SolidColorBrush(ColorGray6)
            Application.Current.Resources("ColorBrushGray7") = New SolidColorBrush(ColorGray7)
            Application.Current.Resources("ColorBrushGray8") = New SolidColorBrush(ColorGray8)
            '深色主题下控件默认填充改为极淡的白，避免在深色卡片上出现灰块
            Application.Current.Resources("ColorBrushHalfWhite") = New SolidColorBrush(If(IsDarkTheme, Color.FromArgb(26, 255, 255, 255), Color.FromArgb(85, 255, 255, 255)))
            Application.Current.Resources("ColorObject1") = CType(Color1, Color)
            Application.Current.Resources("ColorObject2") = CType(Color2, Color)
            Application.Current.Resources("ColorObject3") = CType(Color3, Color)
            Application.Current.Resources("ColorObject4") = CType(Color4, Color)
            Application.Current.Resources("ColorObject5") = CType(Color5, Color)
            Application.Current.Resources("ColorObject6") = CType(Color6, Color)
            Application.Current.Resources("ColorObject7") = CType(Color7, Color)
            Application.Current.Resources("ColorObject8") = CType(Color8, Color)
            Application.Current.Resources("ColorObjectBg0") = CType(ColorBg0, Color)
            Application.Current.Resources("ColorObjectBg1") = CType(ColorBg1, Color)
            Application.Current.Resources("ColorObjectGray1") = CType(ColorGray1, Color)
            Application.Current.Resources("ColorObjectGray2") = CType(ColorGray2, Color)
            Application.Current.Resources("ColorObjectGray3") = CType(ColorGray3, Color)
            Application.Current.Resources("ColorObjectGray4") = CType(ColorGray4, Color)
            Application.Current.Resources("ColorObjectGray5") = CType(ColorGray5, Color)
            Application.Current.Resources("ColorObjectGray6") = CType(ColorGray6, Color)
            Application.Current.Resources("ColorObjectGray7") = CType(ColorGray7, Color)
            Application.Current.Resources("ColorObjectGray8") = CType(ColorGray8, Color)
            ThemeRefreshMain()
        Catch ex As Exception
            Logger.Error(ex, "刷新主题颜色失败", LogBehavior.Toast)
        End Try
    End Sub
    Public Sub ThemeRefreshMain()
        RunInUi(
        Sub()
            If Not FrmMain.IsLoaded Then Return
            Dim Dark As Boolean = IsDarkTheme
            '顶部条背景
            Dim Brush = New LinearGradientBrush With {.EndPoint = New Point(1, 0), .StartPoint = New Point(0, 0)}
            Dim Deltas = ColorHueTopbarDelta.Switch(Function(d) New Integer() {-d, 0, d}, Function(d) d)
            If Dark Then
                '深色主题：大幅降低饱和度并压暗，让顶栏融入深色界面而不是继续显示鲜艳的主题色
                Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(ColorHue + Deltas(0), ColorSat * 0.22, 20)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(ColorHue + Deltas(1), ColorSat * 0.18, 27)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(ColorHue + Deltas(2), ColorSat * 0.22, 20)})
            Else
                If ThemeNow = 15 Then
                    '圣诞彩：红 → 金 → 红，像系在圣诞树上的缎带
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(356, 70, 46)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(42, 80, 58)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(356, 70, 46)})
                ElseIf ThemeNow = 16 Then
                    '雪夜：靛蓝 → 极光紫 → 靛蓝，像冬夜里被极光染过的天幕
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(226, 55, 30)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(268, 58, 42)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(226, 55, 30)})
                Else
                    Dim TitleLight As Integer = 48
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(ColorHue + Deltas(0), ColorSat, TitleLight + ColorLightAdjust)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(ColorHue + Deltas(1), ColorSat, TitleLight + 6 + ColorLightAdjust)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(ColorHue + Deltas(2), ColorSat, TitleLight + ColorLightAdjust)})
                End If
            End If
            FrmMain.PanTitle.Background = Brush
            FrmMain.PanTitle.Background.Freeze()
            '主页面背景
            If Settings.Get(Of Boolean)("UiBackgroundColorful") Then
                Dim PageLight As Integer = If(Dark, 14, 91)
                Brush = New LinearGradientBrush With {.EndPoint = New Point(0.1, 1), .StartPoint = New Point(0.9, 0)}
                If ThemeNow = 15 Then
                    '圣诞彩：背景换成低饱和的松针绿，与红金顶栏形成对比，像雪地里的圣诞树
                    Dim PageHue As Integer = 145
                    Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(PageHue - 12, ColorSat * 0.28, PageLight)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(PageHue, ColorSat * 0.24, PageLight)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(PageHue + 12, ColorSat * 0.28, PageLight)})
                ElseIf ThemeNow = 16 Then
                    '雪夜：夜空靛蓝向下慢慢过渡到积雪的浅蓝，像冬夜的原野
                    Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(232, ColorSat * 0.5, PageLight - 2)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(226, ColorSat * 0.3, PageLight)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(208, ColorSat * 0.4, PageLight + 2)})
                Else
                    Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(ColorHue - 15, ColorSat * 0.8, PageLight)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, PageLight)})
                    Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(ColorHue + 15, ColorSat * 0.8, PageLight)})
                End If
                FrmMain.PanForm.Background = Brush
            Else
                FrmMain.PanForm.Background = If(Dark, New MyColor(22, 25, 31), New MyColor(245, 245, 245))
            End If
            FrmMain.PanForm.Background.Freeze()
            '磨砂玻璃染色
            ModGlass.ApplyThemeTint()
            '圣诞彩：让雪花在界面上飘起来，换回别的主题时自动收起
            ChristmasSnowRefresh()
        End Sub)
    End Sub
    Friend Sub ThemeCheckAll(EffectSetup As Boolean)
    End Sub
    Friend Function ThemeCheckOne(Id As Integer) As Boolean
        Return True
    End Function
    Friend Function ThemeUnlock(Id As Integer, Optional ShowDoubleHint As Boolean = True, Optional UnlockHint As String = Nothing) As Boolean
        Return True
    End Function

#End Region

#Region "圣诞彩蛋"

    ''' <summary>
    ''' 圣诞彩蛋的开放窗口：只有 2026 年 12 月 24 日与 25 日（本地时间）才可能解锁。
    ''' 窗口之外，圣诞彩既无法获取，也不会被回收。
    ''' </summary>
    Friend Function IsChristmasDay() As Boolean
        Return IsChristmasDay(Date.Now)
    End Function
    Friend Function IsChristmasDay(Moment As Date) As Boolean
#If RELEASE Then
        Return Moment.Year = 2026 AndAlso Moment.Month = 12 AndAlso (Moment.Day = 24 OrElse Moment.Day = 25)
#Else
        '非正式版不限制日期，方便在圣诞节之前预览、测试圣诞彩蛋
        Return True
#End If
    End Function

    ''' <summary>
    ''' 是否已经解锁圣诞隐藏主题「圣诞彩」。一旦解锁就永久保留。
    ''' </summary>
    Friend ReadOnly Property ChristmasThemeUnlocked As Boolean
        Get
            Try
                Return Settings.Get(Of Boolean)("SystemChristmasTheme")
            Catch ex As Exception
                Return False
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 游戏启动成功时调用：若正处于圣诞窗口（12 月 24 日或 25 日）且尚未解锁，则永久解锁「圣诞彩」。
    ''' 圣诞节过后调用不会做任何事，因此彩蛋无法在窗口之外被获取。
    ''' </summary>
    Friend Sub ChristmasCheckOnGameStart()
        Try
            If ChristmasThemeUnlocked Then Return
            If Not IsChristmasDay() Then Return
            Settings.Set("SystemChristmasTheme", True)
            Logger.Info("[圣诞] 圣诞窗口内启动游戏，已解锁隐藏主题「圣诞彩」")
            '用非阻塞提示代替弹窗，避免在游戏启动过程中阻塞界面
            RunInUi(
            Sub()
                PageSetupUI.ChristmasThemeRefreshUI()
                Hint("圣诞快乐！隐藏主题「圣诞彩」已解锁，快去「设置 → 个性化」换上它吧~", HintType.Green)
            End Sub)
        Catch ex As Exception
            Logger.Warn(ex, "检查圣诞彩蛋失败")
        End Try
    End Sub

    ''' <summary>
    ''' 启动器启动时调用：圣诞窗口内给出一次暗示，让玩家有机会发现这个彩蛋。
    ''' </summary>
    Friend Sub ChristmasHintOnStartup()
        Try
            If Not IsChristmasDay() Then Return
            If ChristmasGiftAvailable Then
                '礼物圆钮还摆在右下角时优先提醒它，顺带提一句游戏的惊喜
                Hint("圣诞快乐！右下角多了一个礼物小圆钮，点开看看；听说今天启动一次游戏也会有好东西~", HintType.Green)
                Return
            End If
            If ChristmasThemeUnlocked Then
                Hint("圣诞快乐！今天玩得开心~", HintType.Green)
                Return
            End If
            If Settings.Get(Of Boolean)("SystemChristmasHinted") Then Return
            Settings.Set("SystemChristmasHinted", True)
            Hint("圣诞快乐！听说今天启动一次游戏，会有惊喜……", HintType.Green)
        Catch ex As Exception
            Logger.Warn(ex, "显示圣诞提示失败")
        End Try
    End Sub

#Region "圣诞飘雪"

    Private ChristmasSnowHost As Canvas
    Private ReadOnly ChristmasSnowFlakes As New List(Of Ellipse)
    '雪花用 TranslateTransform 移动：只重绘不重排，比改 Canvas.Left/Top 省得多
    Private ReadOnly ChristmasSnowTransform As New List(Of TranslateTransform)
    Private ReadOnly ChristmasSnowX As New List(Of Double)
    Private ReadOnly ChristmasSnowY As New List(Of Double)
    Private ReadOnly ChristmasSnowSpeed As New List(Of Double)
    Private ReadOnly ChristmasSnowSway As New List(Of Double)
    Private ChristmasSnowTimer As System.Windows.Threading.DispatcherTimer
    Private ReadOnly ChristmasSnowRand As New Random

    ''' <summary>
    ''' 仅在「圣诞彩」生效时让主界面飘雪，换回别的主题会自动收起，避免常驻开销。
    ''' </summary>
    Friend Sub ChristmasSnowRefresh()
        RunInUi(
        Sub()
            If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
            If ThemeNow = 15 OrElse ThemeNow = 16 Then ChristmasSnowStart() Else ChristmasSnowStop()
        End Sub)
    End Sub

    Private Sub ChristmasSnowStart()
        If ChristmasSnowTimer IsNot Nothing Then Return
        '雪花铺在内容层之上、不参与命中测试，因此不会挡住任何按钮
        Dim Host As New Canvas With {.IsHitTestVisible = False, .ClipToBounds = True}
        Grid.SetRow(Host, 1)
        FrmMain.PanForm.Children.Add(Host)
        ChristmasSnowHost = Host
        ChristmasSnowFlakes.Clear()
        ChristmasSnowTransform.Clear()
        ChristmasSnowX.Clear()
        ChristmasSnowY.Clear()
        ChristmasSnowSpeed.Clear()
        ChristmasSnowSway.Clear()
        For i = 1 To 26
            Dim Size As Double = 2 + ChristmasSnowRand.NextDouble() * 3.5
            Dim Flake As New Ellipse With {
                .Width = Size,
                .Height = Size,
                .Fill = New SolidColorBrush(Colors.White),
                .Stroke = New SolidColorBrush(Color.FromArgb(58, 96, 132, 170)),
                .StrokeThickness = 0.8,
                .Opacity = 0.32 + ChristmasSnowRand.NextDouble() * 0.5
            }
            Dim Offset As New TranslateTransform
            Flake.RenderTransform = Offset
            Host.Children.Add(Flake)
            ChristmasSnowFlakes.Add(Flake)
            ChristmasSnowTransform.Add(Offset)
            ChristmasSnowX.Add(0)
            ChristmasSnowY.Add(0)
            ChristmasSnowSpeed.Add(0.35 + ChristmasSnowRand.NextDouble() * 1.1)
            ChristmasSnowSway.Add(ChristmasSnowRand.NextDouble() * Math.PI * 2)
        Next
        AddHandler Host.SizeChanged, Sub(s, e) ChristmasSnowLayout()
        ChristmasSnowLayout()
        ChristmasSnowTimer = New System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) With {.Interval = New TimeSpan(0, 0, 0, 0, 40)}
        AddHandler ChristmasSnowTimer.Tick, AddressOf ChristmasSnowTick
        ChristmasSnowTimer.Start()
    End Sub

    Private Sub ChristmasSnowLayout()
        If ChristmasSnowHost Is Nothing Then Return
        Dim W As Double = ChristmasSnowHost.ActualWidth
        Dim H As Double = ChristmasSnowHost.ActualHeight
        If W <= 0 OrElse H <= 0 Then Return
        For i = 0 To ChristmasSnowFlakes.Count - 1
            If ChristmasSnowY(i) <= 0 Then
                '初始或尺寸刚变化时重新散开，之后只做循环飘落
                ChristmasSnowX(i) = ChristmasSnowRand.NextDouble() * W
                ChristmasSnowY(i) = ChristmasSnowRand.NextDouble() * H
            ElseIf ChristmasSnowX(i) > W Then
                ChristmasSnowX(i) = ChristmasSnowRand.NextDouble() * W
            End If
            ChristmasSnowTransform(i).X = ChristmasSnowX(i)
            ChristmasSnowTransform(i).Y = ChristmasSnowY(i)
        Next
    End Sub

    Private Sub ChristmasSnowTick(sender As Object, e As EventArgs)
        If ChristmasSnowHost Is Nothing Then Return
        Dim W As Double = ChristmasSnowHost.ActualWidth
        Dim H As Double = ChristmasSnowHost.ActualHeight
        If W <= 0 OrElse H <= 0 Then Return
        For i = 0 To ChristmasSnowFlakes.Count - 1
            ChristmasSnowSway(i) += 0.05
            Dim X As Double = ChristmasSnowX(i) + Math.Sin(ChristmasSnowSway(i)) * 0.5
            Dim Y As Double = ChristmasSnowY(i) + ChristmasSnowSpeed(i)
            If Y > H + 6 Then
                Y = -6
                X = ChristmasSnowRand.NextDouble() * W
            End If
            If X < -6 Then X = W + 6
            If X > W + 6 Then X = -6
            ChristmasSnowX(i) = X
            ChristmasSnowY(i) = Y
            ChristmasSnowTransform(i).X = X
            ChristmasSnowTransform(i).Y = Y
        Next
    End Sub

    Private Sub ChristmasSnowStop()
        If ChristmasSnowTimer IsNot Nothing Then
            ChristmasSnowTimer.Stop()
            RemoveHandler ChristmasSnowTimer.Tick, AddressOf ChristmasSnowTick
            ChristmasSnowTimer = Nothing
        End If
        If ChristmasSnowHost IsNot Nothing Then
            If FrmMain IsNot Nothing Then FrmMain.PanForm.Children.Remove(ChristmasSnowHost)
            ChristmasSnowHost = Nothing
        End If
        ChristmasSnowFlakes.Clear()
        ChristmasSnowX.Clear()
        ChristmasSnowY.Clear()
        ChristmasSnowSpeed.Clear()
        ChristmasSnowSway.Clear()
        ChristmasSnowTransform.Clear()
    End Sub

#End Region

#Region "圣诞礼物"

    ''' <summary>
    ''' 是否已经拆开过圣诞礼物盒。一旦拆开，隐藏主题「雪夜」就永久保留。
    ''' </summary>
    Friend ReadOnly Property ChristmasGiftThemeUnlocked As Boolean
        Get
            Try
                Return Settings.Get(Of Boolean)("SystemChristmasGift")
            Catch ex As Exception
                Return False
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 礼物盒是否还在等你去拆：只有圣诞窗口内、且尚未拆开时才会出现。
    ''' </summary>
    Friend ReadOnly Property ChristmasGiftAvailable As Boolean
        Get
            Return IsChristmasDay() AndAlso Not ChristmasGiftThemeUnlocked
        End Get
    End Property

    ''' <summary>
    ''' 按当前状态在右下角摆出或收起礼物圆钮。
    ''' </summary>
    Friend Sub ChristmasGiftRefresh()
        RunInUi(
        Sub()
            If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
            If FrmMain.BtnExtraChristmasGift Is Nothing Then Return
            '复用唱片机那种右下角小圆钮：显示与收起都带缩放动画，和其它附加按钮完全一致
            FrmMain.BtnExtraChristmasGift.Show = ChristmasGiftAvailable
        End Sub)
    End Sub

    ''' <summary>
    ''' 拆开礼物：永久解锁隐藏主题「雪夜」，并询问是否马上换上。
    ''' </summary>
    Friend Sub ChristmasGiftOpen()
        Try
            If Not ChristmasGiftAvailable Then Return
            '先落盘再弹窗，免得中途关掉启动器把礼物弄丢
            Settings.Set("SystemChristmasGift", True)
            Logger.Info("[圣诞] 拆开了礼物按钮，已永久解锁隐藏主题「雪夜」")
            '拆开后立刻收起圆钮，同时让「彩蛋」一行出现「雪夜」
            ChristmasGiftRefresh()
            PageSetupUI.ChristmasThemeRefreshUI()
            Dim Result As Integer = MyMsgBox("你点开了一枚挂着小蝴蝶结的礼物圆钮。" & vbCrLf & vbCrLf &
                                            "里面是一枚「雪夜」徽章：靛蓝的夜空、被极光染紫的顶栏，还附赠一场落不完的雪。" & vbCrLf &
                                            "它已经永久留在「设置 → 个性化 → 彩蛋」里，随时都能换上。" & vbCrLf & vbCrLf &
                                            "圣诞快乐！", "圣诞礼物", "换上新主题", "收下")
            If Result <> 1 Then Return
            '设置项自带 OnChanged，写入后会连同顶栏、背景与飘雪一起刷新
            Settings.Set("UiLauncherTheme", 16)
            Hint("已换上「雪夜」主题，慢慢看雪吧~", HintType.Green)
        Catch ex As Exception
            Logger.Warn(ex, "拆开圣诞礼物失败")
        End Try
    End Sub

#End Region

#End Region

#Region "更新"

    'PCL WE 的更新来源仓库（对应 Publish-PCLWE.ps1 推送的仓库）
    Friend Const PclWeRepo As String = "Hedwig207/PCL-WE"
    Friend Const PclWeUserAgent As String = "PCL-WE-Updater/1.0"
    Private IsCheckingUpdate As Boolean = False

    ''' <summary>
    ''' 手动检查更新（联网获取 GitHub 最新发行版）。
    ''' </summary>
    Friend Sub UpdateCheckByButton()
        If IsCheckingUpdate Then
            Hint("正在检查更新，请稍候……", HintType.Blue)
            Return
        End If
        IsCheckingUpdate = True
        Hint("正在联网检查更新……", HintType.Blue)
        RunInNewThread(
        Sub()
            Try
                Logger.Info($"开始联网检查 PCL WE 更新（当前版本：{VersionBaseName}）")
                Dim Latest As JObject = QueryLatestRelease()
                Dim RemoteTag As String = If(Latest("tag_name")?.ToString, "")
                Dim Body As String = If(Latest("body")?.ToString, "")
                Dim AssetUrl As String = Nothing
                Dim AssetName As String = Nothing

                '选择第一个可下载的 exe 发行资产
                If Latest("assets") IsNot Nothing Then
                    For Each Asset In CType(Latest("assets"), JArray)
                        Dim Name As String = If(Asset("name")?.ToString, "")
                        If Name.EndsWithF(".exe") Then
                            AssetUrl = Asset("browser_download_url")?.ToString
                            AssetName = Name
                            Exit For
                        End If
                    Next
                End If

                Dim HasNewer As Boolean = IsRemoteNewer(RemoteTag)
                If Not HasNewer Then
                    RunInUi(Sub() Hint(If(RemoteTag = "", "已是最新版本（未获取到远程版本信息，请检查网络）。", $"已是最新版本：{RemoteTag}"), If(RemoteTag = "", HintType.Red, HintType.Blue)))
                    Return
                End If
                If String.IsNullOrEmpty(AssetUrl) Then
                    RunInUi(Sub() Hint($"发现新版本 {RemoteTag}，但远程未提供可下载的程序文件，请前往 GitHub 手动下载。", HintType.Red))
                    RunInUi(Sub() OpenWebsite($"https://github.com/{PclWeRepo}/releases"))
                    Return
                End If

                Dim PromptBody As String = Body.Trim()
                If PromptBody.Length > 500 Then PromptBody = PromptBody.Substring(0, 500) & "……"
                RunInUi(
                Sub()
                    If MyMsgBox($"发现新版本：{RemoteTag}" & vbCrLf & vbCrLf &
                                If(PromptBody = "", "", "更新内容：" & vbCrLf & PromptBody & vbCrLf & vbCrLf) &
                                $"即将下载并安装：{AssetName}" & vbCrLf &
                                "下载完成后启动器会自动重启以完成更新。当前正在进行的游戏操作可能会被中断。",
                                "发现新版本", "下载并更新", "暂不更新", IsBlue:=True) = 1 Then
                        DownloadAndApplyUpdate(AssetUrl, AssetName)
                    Else
                        Hint("已忽略本次更新。", HintType.Blue)
                    End If
                End Sub)
            Catch ex As Exception
                Logger.Warn(ex, "检查更新失败")
                RunInUi(Sub() Hint("检查更新失败：" & If(ex.Message, "网络错误"), HintType.Red))
            Finally
                IsCheckingUpdate = False
            End Try
        End Sub, "PCLUpdateCheck", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 启动时自动检查更新，依据 SystemSystemUpdate 设置自动执行：
    ''' 0=自动下载，1=显示提示，2=仅重大漏洞提示，3=关闭。
    ''' </summary>
    Friend Sub UpdateCheckAutomatic()
        Try
            '关闭更新模式直接跳过
            If Settings.Get(Of Integer)("SystemSystemUpdate") = 3 Then Return
            If IsCheckingUpdate Then Return
            IsCheckingUpdate = True
            Logger.Info("开始自动检查 PCL WE 更新……")
            RunInNewThread(
            Sub()
                Try
                    Dim Latest As JObject = QueryLatestRelease()
                    Dim RemoteTag As String = If(Latest("tag_name")?.ToString, "")
                    If Not IsRemoteNewer(RemoteTag) Then Return

                    Dim AssetUrl As String = Nothing
                    Dim AssetName As String = Nothing
                    If Latest("assets") IsNot Nothing Then
                        For Each Asset In CType(Latest("assets"), JArray)
                            Dim Name As String = If(Asset("name")?.ToString, "")
                            If Name.EndsWithF(".exe") Then
                                AssetUrl = Asset("browser_download_url")?.ToString
                                AssetName = Name
                                Exit For
                            End If
                        Next
                    End If
                    If String.IsNullOrEmpty(AssetUrl) Then
                        RunInUi(Sub() Hint($"发现新版本 {RemoteTag}，但远程未提供可下载的程序文件，请前往 GitHub 手动下载。", HintType.Red))
                        RunInUi(Sub() OpenWebsite($"https://github.com/{PclWeRepo}/releases"))
                        Return
                    End If

                    Dim Mode As Integer = Settings.Get(Of Integer)("SystemSystemUpdate")
                    '仅重大漏洞提示模式：普通更新不打扰用户
                    If Mode = 2 AndAlso Not IsMajorUpdate(RemoteTag) Then Return

                    If Mode = 0 Then
                        '自动下载模式：直接开始下载，下载完成后弹窗询问安装
                        DownloadAndApplyUpdate(AssetUrl, AssetName)
                    Else
                        '显示提示模式
                        Dim PromptBody As String = If(Latest("body")?.ToString, "").Trim()
                        If PromptBody.Length > 500 Then PromptBody = PromptBody.Substring(0, 500) & "……"
                        RunInUi(
                        Sub()
                            If MyMsgBox($"发现新版本：{RemoteTag}" & vbCrLf & vbCrLf &
                                        If(PromptBody = "", "", "更新内容：" & vbCrLf & PromptBody & vbCrLf & vbCrLf) &
                                        $"即将下载并安装：{AssetName}" & vbCrLf &
                                        "下载完成后启动器会自动重启以完成更新。当前正在进行的游戏操作可能会被中断。",
                                        "发现新版本", "下载并更新", "暂不更新", IsBlue:=True) = 1 Then
                                DownloadAndApplyUpdate(AssetUrl, AssetName)
                            End If
                        End Sub)
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, "自动检查更新失败")
                Finally
                    IsCheckingUpdate = False
                End Try
            End Sub, "PCLAutoUpdateCheck", ThreadPriority.BelowNormal)
        Catch ex As Exception
            Logger.Warn(ex, "启动自动检查更新失败")
        End Try
    End Sub

    ''' <summary>
    ''' 判断远程版本是否为重大更新（大版本号发生变化）。
    ''' 用于"仅在有重大漏洞更新时显示提示"模式。
    ''' </summary>
    Private Function IsMajorUpdate(RemoteTag As String) As Boolean
        Dim Extract = Function(Txt As String) Regex.Matches(Txt, "\d+").Cast(Of Match).Select(Function(m) Integer.Parse(m.Value)).ToList()
        Dim Remote As List(Of Integer) = Extract(RemoteTag)
        Dim Local As List(Of Integer) = Extract(VersionBaseName & " " & VersionCode)
        If Remote.Count = 0 OrElse Local.Count = 0 Then Return False
        '首个数字段（大版本号）增大视为重大更新
        Return Remote(0) > Local(0)
    End Function

    ''' <summary>
    ''' 从 GitHub 获取最新发行版信息（Release API）。
    ''' </summary>
    Private Function QueryLatestRelease() As JObject
        Dim Url As String = $"https://api.github.com/repos/{PclWeRepo}/releases/latest"
        Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
        Dim Response As String = NetRequestByClientRetry(Url, Headers:=Headers, RequireJson:=True, Accept:="application/vnd.github+json")
        Dim Json As JObject = JObject.Parse(Response)
        Return Json
    End Function

    ''' <summary>
    ''' 判断远程发行版本号是否比当前版本更新（纯数字分段比较）。
    ''' </summary>
    Private Function IsRemoteNewer(RemoteTag As String) As Boolean
        If String.IsNullOrEmpty(RemoteTag) Then Return False
        Dim Extract = Function(Txt As String) Regex.Matches(Txt, "\d+").Cast(Of Match).Select(Function(m) Integer.Parse(m.Value)).ToList()
        Dim Remote As List(Of Integer) = Extract(RemoteTag)
        Dim Local As List(Of Integer) = Extract(VersionBaseName & " " & VersionCode)
        For i = 0 To Math.Min(Remote.Count, Local.Count) - 1
            If Remote(i) > Local(i) Then Return True
            If Remote(i) < Local(i) Then Return False
        Next
        Return Remote.Count > Local.Count
    End Function

    ''' <summary>
    ''' 下载更新文件并在确认后自动替换重启。
    ''' </summary>
    Private Sub DownloadAndApplyUpdate(AssetUrl As String, AssetName As String)
        '更新文件放到缓存目录，持久化保存，避免中途关闭丢失
        Dim TempFolder As String = PathTemp & "Update\"
        Dim TargetFolder As String = TempFolder
        DirectoryUtils.Create(TargetFolder)
        Dim NewExe As String = TargetFolder & AssetName

        Hint("正在下载更新文件……", HintType.Blue)
        RunInNewThread(
        Sub()
            Try
                Logger.Info($"开始下载更新文件：{AssetName}")
                NetDownloadByLoader(AssetUrl, NewExe, SimulateBrowserHeaders:=False)
                If Not VerifyPeHeader(NewExe) Then Throw New Exception("下载的文件不是有效的程序文件，已拒绝安装")

                RunInUi(
                Sub()
                    If MyMsgBox("更新文件已下载完成。" & vbCrLf &
                                "是否立即安装？启动器会先退出，安装完成后会自动重新打开。" & vbCrLf &
                                "请确保当前没有正在进行的游戏存档操作。",
                                "安装更新", "立即安装", "稍后安装", IsBlue:=True) = 1 Then
                        ApplyUpdateArrangeRestart(NewExe)
                    Else
                        Hint("已保留更新文件，暂不安装。", HintType.Blue)
                    End If
                End Sub)
            Catch ex As Exception
                Logger.Error(ex, "下载更新失败")
                RunInUi(Sub() Hint("下载更新失败：" & If(ex.Message, "网络错误"), HintType.Red))
            End Try
        End Sub, "PCLUpdateDownload", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 校验文件是否为 PE 可执行文件（MZ 头）。
    ''' </summary>
    Private Function VerifyPeHeader(FilePath As String) As Boolean
        Try
            Using Stream As New IO.FileStream(FilePath, IO.FileMode.Open, IO.FileAccess.Read)
                If Stream.Length < 2 Then Return False
                Dim Bytes(1) As Byte
                Stream.Read(Bytes, 0, 2)
                Return Bytes(0) = CByte(AscW("M")) AndAlso Bytes(1) = CByte(AscW("Z"))
            End Using
        Catch
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 安排更新：借助 cmd 等待本进程退出后替换 exe 并重新启动。
    ''' </summary>
    Friend Sub ApplyUpdateArrangeRestart(NewExe As String)
        IsUpdateWaitingRestart = True
        Try
            Dim CurrentExe As String = PathExe
            Dim CurrentPid As Integer = Process.GetCurrentProcess().Id
            '旧版需要更新器协作；我们直接使用 cmd 脚本完成替换与重启
            Dim Cmd As String = PathTemp & "WCL Update.cmd"
            Dim Q As String = """" ' 一个英文双引号
            Dim Script As String =
                "@echo off" & vbCrLf &
                "ping 127.0.0.1 -n 3 >nul" & vbCrLf &
                "taskkill /f /pid " & CurrentPid & " >nul 2>&1" & vbCrLf &
                "timeout /t 1 /nobreak >nul" & vbCrLf &
                "move /y " & Q & NewExe & Q & " " & Q & CurrentExe & Q & " >nul 2>&1" & vbCrLf &
                "start " & Q & Q & " " & Q & CurrentExe & Q & vbCrLf &
                "del /f /q " & Q & "%~f0" & Q & " >nul 2>&1"
            IO.File.WriteAllText(Cmd, Script, New Text.UTF8Encoding(True))
            Dim StartInfo As New ProcessStartInfo("cmd.exe", $"/c ""{Cmd}""")
            StartInfo.UseShellExecute = False
            StartInfo.CreateNoWindow = True
            StartInfo.WindowStyle = ProcessWindowStyle.Hidden
            Process.Start(StartInfo)
            '让主窗口尽快退出，由 cmd 完成后续替换与重启
            Application.Current.Dispatcher.BeginInvoke(Sub() Application.Current.Shutdown())
        Catch ex As Exception
            Logger.Error(ex, "安排更新重启失败")
            IsUpdateWaitingRestart = False
            Hint("安排更新失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Friend IsUpdateWaitingRestart As Boolean = False
    Public Sub UpdateRestart(TriggerRestartAndByEnd As Boolean)
    End Sub
    Public Sub UpdateReplace(ProcessId As Integer, OldFileName As String, NewFileName As String, TriggerRestart As Boolean)
    End Sub

    ''' <summary>
    ''' 确保 PathTemp/Latest.exe 是最新正式版的 PCL，它会被用于整合包打包。
    ''' 如果不是，则下载一个。
    ''' </summary>
    Friend Sub DownloadLatestPCL(Optional LoaderToSyncProgress As LoaderBase = Nothing)
        '注意：如果要自行实现这个功能，请换用另一个文件路径，以免与官方版本冲突
    End Sub

#End Region

#Region "联网配置"

    'PCL-WE-service 服务仓库：负责 PCL WE 的各项在线服务
    Public Const PclWeServiceRepo As String = "Hedwig207/PCL-WE-service"
    Public Const PclWeServiceConfigBranch As String = "main"
    Private Const ServiceConfigFileName As String = "launcher-config.json"
    'PCL-WE-service 服务仓库的写权限 Token（contents:write）
    '出于安全考虑不再内置固定 Token，仅从环境变量读取；未设置时禁用 GitHub 读写功能
    Public GitHubToken As String = If(Environment.GetEnvironmentVariable("PCL_WE_SERVICE_TOKEN"), "")
    Private ReadOnly UserRecordLock As New Object()
    '用户记录器的计数地址（从服务仓库的配置文件中读取，未配置时禁用）
    Private UserRecordHitUrl As String = ""
    Private UserRecordGetUrl As String = ""
    Private UserRecordCountKey As String = "count"
    '用户记录器的 GitHub 文件存储配置（配置后读写都走 GitHub Contents API 的 count.json）
    Private UserRecordGitHubUrl As String = ""          '形如 https://api.github.com/repos/owner/repo/contents/user-record/count.json
    Private UserRecordGitHubBranch As String = "main"
    Private UserRecordGitHubToken As String = ""
    '记忆长廊的服务地址（从服务仓库的配置文件中读取，未配置时退化为本地存储）
    Private MemoryWallGetUrl As String = ""
    Private MemoryWallPostUrl As String = ""
    '记忆长廊的 GitHub 仓库存储配置（配置了该组信息后，读写都走 GitHub Contents API）
    Private MemoryWallGitHubUrl As String = ""       '形如 https://api.github.com/repos/owner/repo/contents/names.json
    Private MemoryWallGitHubBranch As String = "main"
    Private MemoryWallGitHubToken As String = ""
    Private ReadOnly MemoryWallLock As New Object()

    ''' <summary>
    ''' 联网获取的配置信息。
    ''' 若获取失败或仍在获取中，可能为 Nothing。
    ''' </summary>
    Public ServerConfig As JObject

    Public ServerLoader As New LoaderTask(Of Integer, Integer)("PCL 配置更新", AddressOf LoadServerConfig, Priority:=ThreadPriority.BelowNormal) With
        {.ReloadTimeout = 1000 * 60 * 60} '超时 1 小时

    ''' <summary>
    ''' 联网拉取 PCL-WE-service 提供的启动器配置（含用户记录器等服务信息）。
    ''' </summary>
    Private Sub LoadServerConfig(Loader As LoaderTask(Of Integer, Integer))
        Try
            Logger.Info("开始联网获取 PCL WE 服务配置……")
            Dim Response As String = FetchServerConfigRaw()
            ServerConfig = JObject.Parse(Response)
            ParseUserRecordConfig(ServerConfig)
            ParseMemoryWallConfig(ServerConfig)
            Logger.Info("PCL WE 服务配置获取成功，用户记录器计数地址：" & If(UserRecordGetUrl = "", "（未设置，用户记录器已禁用）", If(UserRecordGitHubUrl <> "", $"GitHub 文件：{UserRecordGitHubUrl}", UserRecordGetUrl)))
            Logger.Info("记忆长廊服务地址：" & If(MemoryWallOnline, If(MemoryWallGitHubUrl <> "", $"GitHub 仓库：{MemoryWallGitHubUrl}", MemoryWallGetUrl), "（未设置，记忆长廊使用本地存储）"))
            If UserRecordGetUrl <> "" Then ReportUserRecord("start")
        Catch ex As Exception
            Logger.Warn(ex, "获取 PCL WE 服务配置失败，相关服务将被禁用")
        End Try
    End Sub

    ''' <summary>
    ''' 获取服务配置文本。优先使用 raw 地址，若被网络屏蔽则改用 GitHub API 的内容接口。
    ''' </summary>
    Private Function FetchServerConfigRaw() As String
        Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
        Dim RawUrl As String = $"https://raw.githubusercontent.com/{PclWeServiceRepo}/{PclWeServiceConfigBranch}/{ServiceConfigFileName}"
        Try
            Return NetRequestByClientRetry(RawUrl, Headers:=Headers, RequireJson:=True)
        Catch ex As Exception
            Logger.Warn(ex, "从 raw 地址获取服务配置失败，尝试改用 GitHub API")
        End Try
        Dim ApiUrl As String = $"https://api.github.com/repos/{PclWeServiceRepo}/contents/{ServiceConfigFileName}?ref={PclWeServiceConfigBranch}"
        Dim Json As JObject = JObject.Parse(NetRequestByClientRetry(ApiUrl, Headers:=Headers, RequireJson:=True, Accept:="application/vnd.github+json"))
        Dim Content As String = Json("content")?.ToString
        If String.IsNullOrEmpty(Content) Then Throw New Exception("GitHub API 返回的服务配置内容为空")
        Return Encoding.UTF8.GetString(Convert.FromBase64String(Content.Replace(vbLf, "").Replace(vbCr, "")))
    End Function

    ''' <summary>
    ''' 解析服务配置中的用户记录器信息。
    ''' 支持三种写法：
    ''' 1. 对象形式 + GitHub 文件：{ "github": "owner/repo", "path": "user-record/count.json", "branch": "main", "token": "..." }（github 缺省时默认使用服务中枢仓库，布尔标记 true 亦可）
    ''' 2. 对象形式 + 自定义接口：{ "hit-url": "...", "get-url": "...", "count-key": "count" }
    ''' 3. 单个地址字符串形式。
    ''' </summary>
    Private Sub ParseUserRecordConfig(Config As JObject)
        UserRecordHitUrl = ""
        UserRecordGetUrl = ""
        UserRecordCountKey = "count"
        UserRecordGitHubUrl = ""
        UserRecordGitHubBranch = "main"
        UserRecordGitHubToken = ""
        Dim Node As JToken = Nothing
        If Config.TryGetValue("user-record", Node) AndAlso Node IsNot Nothing Then
            If Node.Type = JTokenType.Object Then
                Dim Obj As JObject = CType(Node, JObject)
                Dim HitUrl As String = Obj.Value(Of String)("hit-url")
                Dim GetUrl As String = Obj.Value(Of String)("get-url")
                If Not String.IsNullOrEmpty(HitUrl) OrElse Not String.IsNullOrEmpty(GetUrl) Then
                    '自定义接口形式
                    UserRecordHitUrl = HitUrl
                    UserRecordGetUrl = GetUrl
                    Dim CountKey As String = Obj.Value(Of String)("count-key")
                    If Not String.IsNullOrEmpty(CountKey) Then UserRecordCountKey = CountKey
                Else
                    'GitHub 文件形式：github 键缺省时默认使用 PCL-WE-service 服务中枢仓库
                    '只要显式标记（github / path / token / branch / enabled）之一存在即启用该模式
                    Dim HasExplicitGitHub As Boolean = False
                    Dim GitHubNode As JToken = Nothing
                    If Obj.TryGetValue("github", GitHubNode) AndAlso GitHubNode IsNot Nothing Then HasExplicitGitHub = True
                    Dim Path As String = Obj.Value(Of String)("path")
                    Dim Token As String = Obj.Value(Of String)("token")
                    Dim Branch As String = Obj.Value(Of String)("branch")
                    Dim CountKey As String = Obj.Value(Of String)("count-key")
                    If HasExplicitGitHub OrElse Not String.IsNullOrEmpty(Path) OrElse Not String.IsNullOrEmpty(Token) OrElse Not String.IsNullOrEmpty(Branch) OrElse Obj.Value(Of Boolean)("enabled") Then
                        If String.IsNullOrEmpty(Path) Then Path = "user-record/count.json"
                        Dim Repo As String = PclWeServiceRepo
                        If HasExplicitGitHub AndAlso GitHubNode.Type <> JTokenType.Boolean Then
                            'github 值为仓库名时使用之，否则默认使用服务中枢仓库
                            Dim GitHubInfo As String = GitHubNode.ToString()
                            If Not String.IsNullOrEmpty(GitHubInfo) Then Repo = GitHubInfo.Trim("/"c)
                        End If
                        UserRecordGitHubUrl = GitHubFileUrl(Repo, Path)
                        UserRecordGitHubBranch = If(Branch <> "", Branch, PclWeServiceConfigBranch)
                        UserRecordGitHubToken = If(Token <> "", Token, GitHubToken)
                        If Not String.IsNullOrEmpty(CountKey) Then UserRecordCountKey = CountKey
                    End If
                End If
            ElseIf Node.Type = JTokenType.Boolean Then
                '布尔启用标记：默认使用 PCL-WE-service 服务中枢仓库
                If Node.ToObject(Of Boolean)() Then
                    UserRecordGitHubUrl = GitHubFileUrl(PclWeServiceRepo, "user-record/count.json")
                    UserRecordGitHubBranch = PclWeServiceConfigBranch
                    UserRecordGitHubToken = GitHubToken
                End If
            Else
                '兼容旧写法：单个地址，计数与读取都走同一个地址
                Dim Value As String = Node.ToString()
                If Not String.IsNullOrEmpty(Value) Then
                    UserRecordHitUrl = Value
                    UserRecordGetUrl = Value
                End If
            End If
        Else
            '兼容更旧的写法：顶层键单个地址
            For Each Key In {"user-record-endpoint", "user-recorder", "user_record_endpoint"}
                Dim Value As String = Config(Key)?.ToString
                If Not String.IsNullOrEmpty(Value) Then
                    UserRecordHitUrl = Value
                    UserRecordGetUrl = Value
                    Exit For
                End If
            Next
        End If
        'GitHub 文件模式时计数与读取都走同一个文件地址
        If UserRecordGitHubUrl <> "" Then
            UserRecordHitUrl = UserRecordGitHubUrl
            UserRecordGetUrl = UserRecordGitHubUrl
        End If
        If String.IsNullOrEmpty(UserRecordHitUrl) Then UserRecordHitUrl = UserRecordGetUrl
    End Sub

    ''' <summary>
    ''' 用户记录器：向 PCL-WE 服务计数一次，并取回累计用户数。
    ''' 仅在遥测开启、且服务仓库配置了计数地址时才会真正请求；否则静默忽略。
    ''' 同一台设备只在首次成功计数时自增一次，之后仅读取总数，因此统计的是用户数而非启动次数。
    ''' </summary>
    Friend Sub ReportUserRecord([Event] As String)
        If Not Settings.Get(Of Boolean)("SystemSystemTelemetry") Then Return '与普通遥测同步遵循用户的遥测开关
        If String.IsNullOrEmpty(UserRecordGetUrl) Then Return '服务端尚未配置
        SyncLock UserRecordLock
            Try
                Dim IsFirstReport As Boolean = Not Settings.Get(Of Boolean)("SystemWclReported")
                Dim Url As String = If(IsFirstReport AndAlso Not String.IsNullOrEmpty(UserRecordHitUrl), UserRecordHitUrl, UserRecordGetUrl)
                Dim UserCount As Integer = 0
                If UserRecordGitHubUrl <> "" Then
                    'GitHub 文件存储模式：读取 count.json → 首次自增 → 写回
                    UserCount = UserRecordGitHubReport(IsFirstReport)
                Else
                    Logger.Info($"PCL WE 用户记录器请求（{[Event]}，{If(IsFirstReport, "计入新用户", "仅读取总数")}）：{Url}")
                    Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
                    Dim Response As String = NetRequestByClient(Url, Headers:=Headers, MakeLog:=False, Timeout:=8000)
                    UserCount = ParseUserCount(Response)
                End If
                If UserCount > 0 Then
                    Settings.Set("SystemWclUserCount", UserCount)
                    If IsFirstReport Then Settings.Set("SystemWclReported", True)
                End If
            Catch ex As Exception
                Logger.Warn(ex, "PCL WE 用户记录器请求失败")
            End Try
        End SyncLock
    End Sub

    ''' <summary>
    ''' GitHub 文件存储模式的用户记录。读取 count.json 中的累计数，首次上报时自增并写回。
    ''' 写回冲突（409）会重新读取后重试，最多 3 次。
    ''' </summary>
    Private Function UserRecordGitHubReport(IsFirstReport As Boolean) As Integer
        For Attempt As Integer = 1 To 3
            Dim Sha As String = ""
            Dim FileText As String = GitHubFileRead(UserRecordGitHubUrl, UserRecordGitHubBranch, UserRecordGitHubToken, Sha)
            'FileText 为 Nothing 表示文件尚未创建，视为 0；否则解析其中的 count
            Dim UserCount As Integer = 0
            If FileText IsNot Nothing AndAlso FileText <> "" Then
                Try
                    Dim Json As JObject = JObject.Parse(FileText.Trim)
                    Dim Token As JToken = Nothing
                    If Json.TryGetValue(UserRecordCountKey, Token) AndAlso Token IsNot Nothing Then
                        Integer.TryParse(Token.ToString, UserCount)
                    End If
                Catch
                End Try
            End If
            If IsFirstReport Then UserCount += 1
            Dim NewFileText As String = New JObject(New JProperty(UserRecordCountKey, UserCount)).ToString(Formatting.None)
            If GitHubFileWrite(NewFileText, $"UserRecord: {UserCount}", UserRecordGitHubUrl, UserRecordGitHubBranch, UserRecordGitHubToken, Sha) Then
                Return UserCount
            End If
            If Attempt < 3 Then Thread.Sleep(500)
        Next
        Return 0
    End Function

    ''' <summary>
    ''' 从计数接口的响应中提取累计用户数（优先使用配置指定的键名，并兼容常见键名）。
    ''' </summary>
    Private Function ParseUserCount(Response As String) As Integer
        If String.IsNullOrEmpty(Response) Then Return 0
        Try
            Dim Json As JObject = JObject.Parse(Response.Trim)
            For Each Key In {UserRecordCountKey, "count", "value", "users", "user_count", "userCount", "total"}
                If String.IsNullOrEmpty(Key) Then Continue For
                Dim Token As JToken = Nothing
                If Json.TryGetValue(Key, Token) AndAlso Token IsNot Nothing Then
                    Dim Result As Integer
                    If Integer.TryParse(Token.ToString, Result) AndAlso Result > 0 Then Return Result
                End If
            Next
        Catch
            '响应不是 JSON 时忽略
        End Try
        Return 0
    End Function

    ''' <summary>
    ''' 获取设备识别码。首次启动时生成并持久保存，之后保持不变。
    ''' 它同时作为加密配置项的密钥，因此不能在每次启动时改变。
    ''' </summary>
    Friend Function GetIdentify() As String
        Dim Value As String = Settings.Get(Of String)("Identify")
        If String.IsNullOrEmpty(Value) Then
            Value = Guid.NewGuid().ToString("N")
            Settings.Set("Identify", Value)
        End If
        Return Value
    End Function

#End Region

#Region "记忆长廊"

    ''' <summary>
    ''' 记忆长廊允许提交的名字的最大长度。
    ''' </summary>
    Public Const MemoryWallMaxNameLength As Integer = 20
    Private Const MemoryWallCacheFile As String = "PCL\MemoryWall.txt"

    ''' <summary>
    ''' 是否已配置记忆长廊的在线服务。未配置时长廊只在本地保存。
    ''' </summary>
    Public ReadOnly Property MemoryWallOnline As Boolean
        Get
            Return MemoryWallGetUrl <> ""
        End Get
    End Property

    ''' <summary>
    ''' 解析服务配置中的记忆长廊信息。
    ''' 支持四种写法：
    ''' 1. 对象形式 + GitHub 仓库：{ "github": "owner/repo", "path": "memory-wall/names.json", "branch": "main", "token": "..." }（github 缺省时默认使用服务中枢仓库）
    ''' 2. 对象形式 + 启用标记：{ "enabled": true } 或 { "github": true }（默认使用 PCL-WE-service 服务中枢仓库）
    ''' 3. 对象形式 + 自定义接口：{ "get-url": "...", "post-url": "..." }（缺省时两者互相顶替）
    ''' 4. 单个地址字符串形式。
    ''' 另外允许在本地设置中用 SystemMemoryWallGitHubUrl / SystemMemoryWallGitHubBranch / SystemMemoryWallGitHubToken 覆盖，便于自测。
    ''' </summary>
    Private Sub ParseMemoryWallConfig(Config As JObject)
        MemoryWallGetUrl = ""
        MemoryWallPostUrl = ""
        MemoryWallGitHubUrl = ""
        MemoryWallGitHubBranch = "main"
        MemoryWallGitHubToken = ""
        Dim Node As JToken = Nothing
        If Config.TryGetValue("memory-wall", Node) AndAlso Node IsNot Nothing Then
            If Node.Type = JTokenType.Object Then
                Dim Obj As JObject = CType(Node, JObject)
                Dim GetUrl As String = Obj.Value(Of String)("get-url")
                Dim PostUrl As String = Obj.Value(Of String)("post-url")
                If Not String.IsNullOrEmpty(GetUrl) OrElse Not String.IsNullOrEmpty(PostUrl) Then
                    '自定义接口形式
                    MemoryWallGetUrl = GetUrl
                    MemoryWallPostUrl = PostUrl
                Else
                    'GitHub 仓库形式：github 键缺省时默认使用 PCL-WE-service 服务中枢仓库
                    '只要显式标记（github / path / token / branch / enabled）之一存在即启用该模式
                    Dim HasExplicitGitHub As Boolean = False
                    Dim GitHubNode As JToken = Nothing
                    If Obj.TryGetValue("github", GitHubNode) AndAlso GitHubNode IsNot Nothing Then HasExplicitGitHub = True
                    Dim Path As String = Obj.Value(Of String)("path")
                    Dim Token As String = Obj.Value(Of String)("token")
                    Dim Branch As String = Obj.Value(Of String)("branch")
                    Dim Enabled As Boolean = Obj.Value(Of Boolean)("enabled")
                    If HasExplicitGitHub OrElse Not String.IsNullOrEmpty(Path) OrElse Not String.IsNullOrEmpty(Token) OrElse Not String.IsNullOrEmpty(Branch) OrElse Enabled Then
                        If String.IsNullOrEmpty(Path) Then Path = "memory-wall/names.json"
                        Dim Repo As String = PclWeServiceRepo
                        If HasExplicitGitHub AndAlso GitHubNode.Type <> JTokenType.Boolean Then
                            'github 值为仓库名时使用之，否则默认使用服务中枢仓库
                            Dim GitHubInfo As String = GitHubNode.ToString()
                            If Not String.IsNullOrEmpty(GitHubInfo) Then Repo = GitHubInfo.Trim("/"c)
                        End If
                        MemoryWallGitHubUrl = $"https://api.github.com/repos/{Repo}/contents/{Path.Trim("/"c)}"
                        MemoryWallGitHubBranch = If(Branch <> "", Branch, "main")
                        MemoryWallGitHubToken = If(Token <> "", Token, GitHubToken)
                        MemoryWallGetUrl = MemoryWallGitHubUrl
                        MemoryWallPostUrl = MemoryWallGitHubUrl
                    End If
                End If
            ElseIf Node.Type = JTokenType.Boolean Then
                '布尔启用标记：默认使用 PCL-WE-service 服务中枢仓库
                If Node.ToObject(Of Boolean)() Then
                    MemoryWallGitHubUrl = GitHubFileUrl(PclWeServiceRepo, "memory-wall/names.json")
                    MemoryWallGitHubToken = GitHubToken
                    MemoryWallGetUrl = MemoryWallGitHubUrl
                    MemoryWallPostUrl = MemoryWallGitHubUrl
                End If
            Else
                MemoryWallGetUrl = Node.ToString()
                MemoryWallPostUrl = Node.ToString()
            End If
        End If
        '本地设置覆盖（GitHub 模式专用，便于自测）
        Dim GitHubOverride As String = Settings.Get(Of String)("SystemMemoryWallGitHubUrl")
        If Not String.IsNullOrEmpty(GitHubOverride) Then
            MemoryWallGitHubUrl = GitHubOverride
            MemoryWallGetUrl = GitHubOverride
            MemoryWallPostUrl = GitHubOverride
        End If
        Dim BranchOverride As String = Settings.Get(Of String)("SystemMemoryWallGitHubBranch")
        If Not String.IsNullOrEmpty(BranchOverride) Then MemoryWallGitHubBranch = BranchOverride
        Dim TokenOverride As String = Settings.Get(Of String)("SystemMemoryWallGitHubToken")
        If Not String.IsNullOrEmpty(TokenOverride) Then MemoryWallGitHubToken = TokenOverride
        Dim GetOverride As String = Settings.Get(Of String)("SystemMemoryWallGetUrl")
        Dim PostOverride As String = Settings.Get(Of String)("SystemMemoryWallPostUrl")
        If Not String.IsNullOrEmpty(GetOverride) Then MemoryWallGetUrl = GetOverride
        If Not String.IsNullOrEmpty(PostOverride) Then MemoryWallPostUrl = PostOverride
        If String.IsNullOrEmpty(MemoryWallGetUrl) Then MemoryWallGetUrl = MemoryWallPostUrl
        If String.IsNullOrEmpty(MemoryWallPostUrl) Then MemoryWallPostUrl = MemoryWallGetUrl
    End Sub

    ''' <summary>
    ''' 在后台线程中等待服务配置加载完成，最多等待 Timeout 毫秒。
    ''' 用于用户启动后立刻打开记忆长廊时，避免误判为本地模式。
    ''' </summary>
    Public Sub MemoryWallWaitForConfig(Optional Timeout As Integer = 8000)
        Dim StartTime As Long = GetTimeMs()
        Do While Not MemoryWallOnline AndAlso (ServerLoader.State = LoadState.Loading OrElse ServerLoader.State = LoadState.Waiting) AndAlso GetTimeMs() - StartTime < Timeout
            Thread.Sleep(100)
        Loop
    End Sub

    ''' <summary>
    ''' 获取长廊中的全部名字。
    ''' 在线模式下优先使用服务端数据，并在成功后刷新本地缓存；请求失败时退回本地缓存。
    ''' </summary>
    ''' <param name="ErrorMessage">不为空时表示本次获取出现了问题，可直接用于界面提示。</param>
    Public Function MemoryWallFetch(ByRef ErrorMessage As String) As List(Of String)
        ErrorMessage = ""
        If Not MemoryWallOnline Then Return ReadMemoryWallCache()
        SyncLock MemoryWallLock
            Try
                Dim Names As List(Of String) = Nothing
                If MemoryWallGitHubUrl <> "" Then
                    Names = MemoryWallGitHubFetch()
                Else
                    Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
                    Dim Response As String = NetRequestByClient(MemoryWallGetUrl, Headers:=Headers, RequireJson:=True, Timeout:=12000, MakeLog:=False)
                    Names = ParseMemoryWallNames(Response)
                End If
                WriteMemoryWallCache(Names)
                Return Names
            Catch ex As Exception
                Logger.Warn(ex, "获取记忆长廊失败，改用本地缓存")
                ErrorMessage = "无法连接到长廊服务器，当前显示的是本地缓存"
                Return ReadMemoryWallCache()
            End Try
        End SyncLock
    End Function

    ''' <summary>
    ''' 提交一个名字。返回提交后的最新名字列表；提交失败时返回 Nothing。
    ''' </summary>
    ''' <param name="ErrorMessage">提交失败时的提示文案。</param>
    Public Function MemoryWallSubmit(Name As String, ByRef ErrorMessage As String) As List(Of String)
        ErrorMessage = ""
        If Not MemoryWallOnline Then
            Dim LocalNames As List(Of String) = ReadMemoryWallCache()
            LocalNames.Add(Name)
            WriteMemoryWallCache(LocalNames)
            Return LocalNames
        End If
        SyncLock MemoryWallLock
            Try
                Dim Names As List(Of String) = Nothing
                If MemoryWallGitHubUrl <> "" Then
                    Names = MemoryWallGitHubSubmit(Name)
                Else
                    Dim Body As New JObject
                    Body("name") = Name
                    Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
                    Dim Response As String = NetRequestByClient(MemoryWallPostUrl, HttpMethod.Post, Body.ToString(Formatting.None),
                        "application/json", Headers:=Headers, RequireJson:=True, Timeout:=15000, MakeLog:=False)
                    Names = ParseMemoryWallNames(Response)
                    If Names.Count = 0 Then Names = MemoryWallFetch(ErrorMessage) '服务端只返回提交结果时，再拉取一次完整列表
                End If
                If Names Is Nothing Then
                    ErrorMessage = "提交失败，请检查网络连接后重试"
                    Return Nothing
                End If
                WriteMemoryWallCache(Names)
                Return Names
            Catch ex As Exception
                Logger.Warn(ex, $"提交名字到记忆长廊失败：{Name}")
                ErrorMessage = "提交失败，请检查网络连接后重试"
                Return Nothing
            End Try
        End SyncLock
    End Function

    ''' <summary>
    ''' 通过 GitHub Contents API 获取名字列表文件内容。
    ''' 若仓库中还不存在该文件（404），视为空清单，以便首次提交时无缝创建。
    ''' </summary>
    Private Function MemoryWallGitHubFetch() As List(Of String)
        Dim Sha As String = ""
        Return MemoryWallGitHubRead(Sha)
    End Function

    ''' <summary>
    ''' 读取 GitHub 上的名字文件，同时输出对应的 sha（用于更新时防冲突）。
    ''' 文件不存在时返回空清单且 sha 为空。
    ''' </summary>
    Private Function MemoryWallGitHubRead(ByRef Sha As String) As List(Of String)
        Sha = ""
        Dim FileText As String = GitHubFileRead(MemoryWallGitHubUrl, MemoryWallGitHubBranch, MemoryWallGitHubToken, Sha)
        If FileText Is Nothing Then Return New List(Of String)() '文件尚未创建
        Return ParseMemoryWallNames(FileText)
    End Function

    ''' <summary>
    ''' 通过 GitHub Contents API 提交名字。
    ''' 流程：读取当前文件与 sha → 追加名字 → PUT 回写；若因并发冲突（409）失败则重试。
    ''' </summary>
    Private Function MemoryWallGitHubSubmit(Name As String) As List(Of String)
        For Attempt As Integer = 1 To 3
            Dim Sha As String = ""
            Dim Names As List(Of String) = MemoryWallGitHubRead(Sha)
            If Names.Any(Function(N) String.Equals(N, Name, StringComparison.OrdinalIgnoreCase)) Then Return Names '已存在则不重复提交
            Names.Add(Name)
            Dim NewFileText As String = New JObject(New JProperty("names", New JArray(Names))).ToString(Formatting.None)
            If GitHubFileWrite(NewFileText, $"MemoryWall: {Name}", MemoryWallGitHubUrl, MemoryWallGitHubBranch, MemoryWallGitHubToken, Sha) Then
                Return Names
            End If
            If Attempt < 3 Then Thread.Sleep(500)
        Next
        Return Nothing
    End Function

    ''' <summary>
    ''' 通用 GitHub Contents API 读取：读取仓库中某个文本文件的内容（自动 base64 解码）。
    ''' 文件尚未创建（404）时返回 Nothing；正常返回文件文本。
    ''' </summary>
    Private Function GitHubFileRead(Url As String, Branch As String, Token As String, ByRef Sha As String) As String
        Sha = ""
        Dim Headers As String(,) = BuildGitHubHeaders(Token)
        '追加随机的缓存破除参数：网络层的 CacheCow 会缓存 GET 响应，GitHub 会忽略未知参数，保证提交后能读到最新内容
        Dim ReqUrl As String = Url & If(Branch <> "", $"?ref={Uri.EscapeDataString(Branch)}", "")
        ReqUrl &= If(ReqUrl.Contains("?"), "&", "?") & "_=" & Guid.NewGuid().ToString("N")
        Try
            Dim Response As String = NetRequestByClient(ReqUrl, Headers:=Headers, Accept:="application/vnd.github+json", RequireJson:=True, Timeout:=12000, MakeLog:=False)
            Dim FileJson As JObject = JObject.Parse(Response)
            Sha = FileJson("sha")?.ToString
            Dim ContentB64 As String = FileJson("content")?.ToString
            If String.IsNullOrEmpty(ContentB64) Then Return ""
            Return Encoding.UTF8.GetString(Convert.FromBase64String(ContentB64.Replace(vbCr, "").Replace(vbLf, "")))
        Catch ex As HttpRequestCodeException
            If ex.StatusCode = HttpStatusCode.NotFound Then Return Nothing '文件尚未创建
            Throw
        End Try
    End Function

    ''' <summary>
    ''' 通用 GitHub Contents API 写入：以 PUT 方式写回文件内容。
    ''' 需要带 sha 防止覆盖他人改动；写入冲突（409）时调用方通常需要重新读取后再试。
    ''' 带 Authorization 时附加 token。成功返回 True。
    ''' </summary>
    Private Function GitHubFileWrite(FileText As String, CommitMessage As String, Url As String, Branch As String, Token As String, Sha As String) As Boolean
        Dim Headers As String(,) = BuildGitHubHeaders(Token)
        Dim Body As New JObject
        Body("message") = CommitMessage
        Body("content") = Convert.ToBase64String(Encoding.UTF8.GetBytes(FileText))
        If Not String.IsNullOrEmpty(Sha) Then Body("sha") = Sha
        If Not String.IsNullOrEmpty(Branch) Then Body("branch") = Branch
        Try
            NetRequestByClient(Url, HttpMethod.Put,
                Body.ToString(Formatting.None), "application/json", Accept:="application/vnd.github+json", Headers:=Headers, RequireJson:=True, Timeout:=15000, MakeLog:=False)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"GitHub 文件写入失败：{CommitMessage}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 构建 GitHub Contents API 所需的请求头，带 token 时附加 Authorization。
    ''' </summary>
    Private Function BuildGitHubHeaders(Token As String) As String(,)
        If String.IsNullOrEmpty(Token) Then
            Return New String(,) {{"User-Agent", PclWeUserAgent}}
        End If
        Return New String(,) {{"User-Agent", PclWeUserAgent}, {"Authorization", $"Bearer {Token}"}}
    End Function

    ''' <summary>
    ''' 拼接 GitHub Contents API 的文件地址。
    ''' </summary>
    Private Function GitHubFileUrl(Repo As String, Path As String) As String
        Return $"https://api.github.com/repos/{Repo.Trim("/"c)}/contents/{Path.Trim("/"c)}"
    End Function

    ''' <summary>
    ''' 从服务端响应中解析名字列表，兼容 {"names":[...]} 与直接返回数组两种格式。
    ''' </summary>
    Private Function ParseMemoryWallNames(Response As String) As List(Of String)
        Dim Result As New List(Of String)
        If String.IsNullOrEmpty(Response) Then Return Result
        Dim Items As JArray = Nothing
        Dim Raw As String = Response.Trim()
        Try
            If Raw.StartsWithF("[") Then
                Items = JArray.Parse(Raw)
            Else
                Dim Json As JObject = JObject.Parse(Raw)
                Dim Token As JToken = Nothing
                If Json.TryGetValue("names", Token) AndAlso Token IsNot Nothing Then Items = TryCast(Token, JArray)
            End If
        Catch
            Return Result
        End Try
        If Items Is Nothing Then Return Result
        For Each Item As JToken In Items
            Dim Name As String = Item.ToString().Trim()
            If Name = "" Then Continue For
            If Result.Any(Function(N) String.Equals(N, Name, StringComparison.OrdinalIgnoreCase)) Then Continue For
            Result.Add(Name)
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 读取本地缓存的名字列表。
    ''' </summary>
    Public Function ReadMemoryWallCache() As List(Of String)
        Dim Result As New List(Of String)
        For Each Line As String In FileUtils.TryReadAsLines(Paths.Base & MemoryWallCacheFile, True)
            Dim Name As String = Line.Trim()
            If Name = "" Then Continue For
            If Result.Any(Function(N) String.Equals(N, Name, StringComparison.OrdinalIgnoreCase)) Then Continue For
            Result.Add(Name)
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 写入本地缓存的名字列表。
    ''' </summary>
    Public Sub WriteMemoryWallCache(Names As List(Of String))
        Try
            FileUtils.Write(Paths.Base & MemoryWallCacheFile, String.Join(vbCrLf, Names))
        Catch ex As Exception
            Logger.Warn(ex, "写入记忆长廊本地缓存失败")
        End Try
    End Sub

#End Region

#Region "赞助等级"

    Public ReadOnly Property CurrentRank As DonationRank
        Get
            Return DonationRank.None
        End Get
    End Property

    Public Sub InputPotatoCode(IsUpdating As Boolean)
    End Sub
    Friend Sub GeneratePotatoCode()
    End Sub

#End Region

End Module