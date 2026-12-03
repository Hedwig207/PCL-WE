''' <summary>
''' 多语言系统。
''' 语言包以 JSON 形式托管在 GitHub 仓库中，按语言代码分文件夹存放，
''' 由 setup.ini 中的 LangEnabled 一项决定是否启用。
''' </summary>
Public Module ModLanguage

    '语言仓库
    Private Const LangRepo As String = "Hedwig207/PCLWE-lang"
    '语言仓库目录 API
    Private Const LangApiRoot As String = "https://api.github.com/repos/" & LangRepo & "/contents/"
    '语言仓库原始文件地址
    Private Const LangRawRoot As String = "https://raw.githubusercontent.com/" & LangRepo & "/main/"

    ''' <summary>
    ''' 语言包的本地缓存目录。
    ''' </summary>
    Public ReadOnly Property LangFolder As String
        Get
            Return Paths.AppDataThenName & "Langs\"
        End Get
    End Property

    ''' <summary>
    ''' 是否启用了多语言系统。
    ''' </summary>
    Public ReadOnly Property LangEnabled As Boolean
        Get
            Return Settings.Get(Of Boolean)("LangEnabled")
        End Get
    End Property

    ''' <summary>
    ''' 当前选中的语言代码。空字符串表示跟随系统，即使用内置的简体中文。
    ''' </summary>
    Public ReadOnly Property LangSelected As String
        Get
            Return Settings.Get(Of String)("LangSelected")
        End Get
    End Property

    ''' <summary>
    ''' 一种受支持的语言。
    ''' </summary>
    Public Class LanguageEntry
        Public ReadOnly Code As String
        Public ReadOnly Name As String
        Public ReadOnly NativeName As String
        Public Sub New(Code As String, Name As String, NativeName As String)
            Me.Code = Code
            Me.Name = Name
            Me.NativeName = NativeName
        End Sub
    End Class

    ''' <summary>
    ''' 首批支持的语言列表。
    ''' </summary>
    Public ReadOnly SupportedLanguages As New List(Of LanguageEntry) From {
        New LanguageEntry("zh-CN", "简体中文", "简体中文"),
        New LanguageEntry("zh-TW", "繁体中文（台湾）", "繁體中文（台灣）"),
        New LanguageEntry("zh-HK", "繁体中文（香港）", "繁體中文（香港）"),
        New LanguageEntry("en-US", "英语（美国）", "English (United States)"),
        New LanguageEntry("en-GB", "英语（英国）", "English (United Kingdom)"),
        New LanguageEntry("en-AU", "英语（澳大利亚）", "English (Australia)"),
        New LanguageEntry("en-CA", "英语（加拿大）", "English (Canada)"),
        New LanguageEntry("es-ES", "西班牙语（西班牙）", "Español (España)"),
        New LanguageEntry("es-MX", "西班牙语（墨西哥）", "Español (México)"),
        New LanguageEntry("es-AR", "西班牙语（阿根廷）", "Español (Argentina)"),
        New LanguageEntry("fr-FR", "法语（法国）", "Français (France)"),
        New LanguageEntry("fr-CA", "法语（加拿大）", "Français (Canada)"),
        New LanguageEntry("de-DE", "德语（德国）", "Deutsch (Deutschland)"),
        New LanguageEntry("de-AT", "德语（奥地利）", "Deutsch (Österreich)"),
        New LanguageEntry("de-CH", "德语（瑞士）", "Deutsch (Schweiz)"),
        New LanguageEntry("it-IT", "意大利语", "Italiano"),
        New LanguageEntry("pt-PT", "葡萄牙语（葡萄牙）", "Português (Portugal)"),
        New LanguageEntry("pt-BR", "葡萄牙语（巴西）", "Português (Brasil)"),
        New LanguageEntry("ru-RU", "俄语", "Русский"),
        New LanguageEntry("uk-UA", "乌克兰语", "Українська"),
        New LanguageEntry("ja-JP", "日语", "日本語"),
        New LanguageEntry("ko-KR", "韩语", "한국어"),
        New LanguageEntry("ar-SA", "阿拉伯语（沙特）", "العربية (السعودية)"),
        New LanguageEntry("ar-EG", "阿拉伯语（埃及）", "العربية (مصر)"),
        New LanguageEntry("hi-IN", "印地语", "हिन्दी"),
        New LanguageEntry("id-ID", "印度尼西亚语", "Bahasa Indonesia"),
        New LanguageEntry("ms-MY", "马来语", "Bahasa Melayu"),
        New LanguageEntry("th-TH", "泰语", "ไทย"),
        New LanguageEntry("vi-VN", "越南语", "Tiếng Việt"),
        New LanguageEntry("tr-TR", "土耳其语", "Türkçe"),
        New LanguageEntry("nl-NL", "荷兰语", "Nederlands"),
        New LanguageEntry("nl-BE", "荷兰语（比利时）", "Nederlands (België)"),
        New LanguageEntry("pl-PL", "波兰语", "Polski"),
        New LanguageEntry("sv-SE", "瑞典语", "Svenska"),
        New LanguageEntry("nb-NO", "挪威语", "Norsk bokmål"),
        New LanguageEntry("da-DK", "丹麦语", "Dansk"),
        New LanguageEntry("fi-FI", "芬兰语", "Suomi"),
        New LanguageEntry("cs-CZ", "捷克语", "Čeština"),
        New LanguageEntry("el-GR", "希腊语", "Ελληνικά"),
        New LanguageEntry("he-IL", "希伯来语", "עברית")
    }

    ''' <summary>
    ''' 根据语言代码获取语言信息，未找到时返回 Nothing。
    ''' </summary>
    Public Function LangGetEntry(Code As String) As LanguageEntry
        Return SupportedLanguages.FirstOrDefault(Function(E) String.Equals(E.Code, Code, StringComparison.OrdinalIgnoreCase))
    End Function

#Region "本地文件"

    ''' <summary>
    ''' 语言包在本地的缓存文件路径。
    ''' </summary>
    Public Function LangFile(Code As String) As String
        Return LangFolder & Code & ".json"
    End Function

    ''' <summary>
    ''' 该语言的语言包是否已经下载到本地。
    ''' </summary>
    Public Function LangIsDownloaded(Code As String) As Boolean
        Return Code <> "" AndAlso FileUtils.Exists(LangFile(Code))
    End Function

    ''' <summary>
    ''' 记录语言包远端版本的清单文件，内容为语言代码到文件 SHA 的映射。
    ''' </summary>
    Public ReadOnly Property LangShaFile As String
        Get
            Return LangFolder & "_shas.json"
        End Get
    End Property

    ''' <summary>
    ''' 读取本地记录的语言包版本。
    ''' </summary>
    Public Function LangReadLocalShas() As Dictionary(Of String, String)
        Dim Result As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Try
            If Not FileUtils.Exists(LangShaFile) Then Return Result
            Dim Json As JObject = JObject.Parse(FileUtils.ReadAsString(LangShaFile))
            For Each Pair As JProperty In Json.Properties()
                Result(Pair.Name) = Pair.Value.ToString()
            Next
        Catch ex As Exception
            Logger.Warn(ex, "读取语言包版本记录失败")
        End Try
        Return Result
    End Function

    ''' <summary>
    ''' 记录某个语言包当前对应的远端版本。
    ''' </summary>
    Public Sub LangSetLocalSha(Code As String, Sha As String)
        If Code = "" OrElse Sha = "" Then Return
        Try
            Dim Shas As Dictionary(Of String, String) = LangReadLocalShas()
            Shas(Code) = Sha
            DirectoryUtils.Create(LangFolder)
            Dim Json As New JObject
            For Each Pair As KeyValuePair(Of String, String) In Shas
                Json(Pair.Key) = Pair.Value
            Next
            FileUtils.Write(LangShaFile, Json.ToString())
        Catch ex As Exception
            Logger.Warn(ex, $"记录语言包 {Code} 的版本失败")
        End Try
    End Sub

    ''' <summary>
    ''' 获取语言在本机上的显示名称。优先使用语言包中的 LangNames 翻译，其次使用系统的区域信息。
    ''' </summary>
    Public Function LangDisplayName(Code As String) As String
        If Code = "" Then Return LangText("Language.FollowSystemName", "简体中文（跟随系统）")
        Dim Translated As String = ""
        If LangTryText("LangNames." & Code, Translated) Then Return Translated
        Dim Entry As LanguageEntry = LangGetEntry(Code)
        If Entry IsNot Nothing AndAlso Entry.NativeName <> "" Then Return Entry.NativeName
        Try
            Dim Culture As New System.Globalization.CultureInfo(Code)
            If Culture.NativeName <> "" Then Return Culture.NativeName
        Catch ex As Exception
            Logger.Warn(ex, $"获取语言 {Code} 的区域信息失败")
        End Try
        Return Code
    End Function

#End Region

#Region "下载"

    ''' <summary>
    ''' 从语言仓库下载指定语言的语言包。
    ''' </summary>
    Public Sub LangDownload(Code As String, Optional LoaderToSyncProgress As LoaderBase = Nothing)
        If String.IsNullOrWhiteSpace(Code) Then Throw New ArgumentException("语言代码不能为空", NameOf(Code))
        DirectoryUtils.Create(LangFolder)
        Dim Sha As String = ""
        Dim Url As String = LangFindFileUrl(Code, Sha)
        NetDownloadByLoader(Url, LangFile(Code), LoaderToSyncProgress)
        If Not LangIsDownloaded(Code) Then Throw New Exception($"语言包 {Code} 下载后未找到文件")
        If Sha <> "" Then LangSetLocalSha(Code, Sha)
    End Sub

    ''' <summary>
    ''' 一次性获取语言仓库中所有语言包的远端版本（语言代码到文件 SHA 的映射）。
    ''' 使用 Git Tree 接口，避免逐个语言请求而触发速率限制。
    ''' </summary>
    Public Function LangGetRemoteShas() As Dictionary(Of String, String)
        Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
        Dim Url As String = "https://api.github.com/repos/" & LangRepo & "/git/trees/main?recursive=1"
        Dim Raw As String = NetRequestByClientRetry(Url, Headers:=Headers, RequireJson:=True, Accept:="application/vnd.github+json")
        Dim Result As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Dim Tree As JArray = TryCast(JObject.Parse(Raw)("tree"), JArray)
        If Tree Is Nothing Then Return Result
        For Each Item As JObject In Tree
            Dim FilePath As String = If(Item("path")?.ToString, "")
            Dim Parts As String() = FilePath.Split("/"c)
            If Parts.Length <> 2 OrElse Not Parts(1).EndsWith(".json", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim FolderName As String = Parts(1).Substring(0, Parts(1).Length - 5)
            If Not String.Equals(Parts(0), FolderName, StringComparison.OrdinalIgnoreCase) Then Continue For
            Result(Parts(0)) = If(Item("sha")?.ToString, "")
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 对比远端版本，找出本地已下载但内容已经过期的语言代码。
    ''' </summary>
    Public Function LangGetStaleCodes(RemoteShas As Dictionary(Of String, String)) As List(Of String)
        Dim Result As New List(Of String)
        If RemoteShas Is Nothing Then Return Result
        Dim LocalShas As Dictionary(Of String, String) = LangReadLocalShas()
        Dim Codes As New List(Of String)
        For Each Entry As LanguageEntry In SupportedLanguages
            If RemoteShas.ContainsKey(Entry.Code) Then Codes.Add(Entry.Code)
        Next
        For Each Code As String In RemoteShas.Keys
            If Not Codes.Any(Function(C) String.Equals(C, Code, StringComparison.OrdinalIgnoreCase)) Then Codes.Add(Code)
        Next
        For Each Code As String In Codes
            If Not LangIsDownloaded(Code) Then Continue For
            Dim LocalSha As String = ""
            If Not LocalShas.TryGetValue(Code, LocalSha) OrElse LocalSha = "" Then
                Result.Add(Code)
                Continue For
            End If
            If Not String.Equals(LocalSha, RemoteShas(Code), StringComparison.OrdinalIgnoreCase) Then Result.Add(Code)
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 获取语言仓库根目录下的所有语言代码（即各个语言文件夹的名称）。
    ''' </summary>
    Public Function LangFetchRemoteCodes() As List(Of String)
        Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
        Dim Raw As String = NetRequestByClientRetry(LangApiRoot, Headers:=Headers, RequireJson:=True, Accept:="application/vnd.github+json")
        Dim Result As New List(Of String)
        For Each Item As JObject In JArray.Parse(Raw)
            If If(Item("type")?.ToString, "") <> "dir" Then Continue For
            Dim Name As String = If(Item("name")?.ToString, "")
            If Name <> "" Then Result.Add(Name)
        Next
        Return Result
    End Function

    ''' <summary>
    ''' 在语言仓库中查找指定语言的语言包文件地址。
    ''' </summary>
    Private Function LangFindFileUrl(Code As String, ByRef Sha As String) As String
        Sha = ""
        Try
            Dim Headers As String(,) = New String(,) {{"User-Agent", PclWeUserAgent}}
            Dim Raw As String = NetRequestByClientRetry(LangApiRoot & StringUtils.UrlEscape(Code),
                    Headers:=Headers, RequireJson:=True, Accept:="application/vnd.github+json")
            For Each Item As JObject In JArray.Parse(Raw)
                Dim Name As String = If(Item("name")?.ToString, "")
                If Not Name.EndsWithF(".json", True) Then Continue For
                Dim Url As String = If(Item("download_url")?.ToString, "")
                If Url <> "" Then
                    Sha = If(Item("sha")?.ToString, "")
                    Return Url
                End If
            Next
        Catch ex As Exception
            Logger.Warn(ex, $"获取语言 {Code} 的仓库文件列表失败，改为直接下载")
        End Try
        '回退：按约定的目录结构直接下载
        Return $"{LangRawRoot}{StringUtils.UrlEscape(Code)}/{StringUtils.UrlEscape(Code)}.json"
    End Function

#End Region

#Region "加载与翻译"

    '当前已加载的翻译条目
    Private ReadOnly LangEntries As New Dictionary(Of String, String)

    ''' <summary>
    ''' 当前已加载的翻译条目数量。
    ''' </summary>
    Public ReadOnly Property LangEntryCount As Integer
        Get
            Return LangEntries.Count
        End Get
    End Property

    ''' <summary>
    ''' 将指定语言的语言包读入内存。语言包缺失或解析失败时清空翻译，回退为内置中文。
    ''' </summary>
    Public Sub LangLoad(Code As String)
        SyncLock LangLock
            LangEntries.Clear()
            If Not LangIsDownloaded(Code) Then Return
            Try
                Dim Json As JObject = JObject.Parse(FileUtils.ReadAsString(LangFile(Code)))
                LangFlatten(Json, "", LangEntries)
            Catch ex As Exception
                LangEntries.Clear()
                Logger.Warn(ex, $"加载语言包 {Code} 失败，已回退为默认语言")
            End Try
        End SyncLock
    End Sub

    ''' <summary>
    ''' 将嵌套的 JSON 展平为以点分隔的键值对。
    ''' </summary>
    Private Sub LangFlatten(Token As JToken, Prefix As String, Result As Dictionary(Of String, String))
        If Token Is Nothing Then Return
        Select Case Token.Type
            Case JTokenType.Object
                For Each Pair As JProperty In CType(Token, JObject).Properties()
                    LangFlatten(Pair.Value, If(Prefix = "", Pair.Name, Prefix & "." & Pair.Name), Result)
                Next
            Case JTokenType.String, JTokenType.Integer, JTokenType.Float, JTokenType.Boolean
                If Prefix <> "" Then Result(Prefix) = Token.ToString()
        End Select
    End Sub

    ''' <summary>
    ''' 尝试获取翻译文本，未找到时返回 False。
    ''' </summary>
    Public Function LangTryText(Key As String, ByRef Value As String) As Boolean
        Value = ""
        If Not LangEnabled Then Return False
        SyncLock LangLock
            Return LangEntries.TryGetValue(Key, Value) AndAlso Value <> ""
        End SyncLock
    End Function

    ''' <summary>
    ''' 获取翻译文本。未找到翻译时返回默认文本，默认文本为空则返回键名。
    ''' </summary>
    Public Function LangText(Key As String, Optional DefaultText As String = "") As String
        Dim Fallback As String = If(DefaultText = "", Key, DefaultText)
        Dim Value As String = ""
        If LangTryText(Key, Value) Then Return Value
        Return Fallback
    End Function

#End Region

#Region "界面文本翻译"

    '翻译字典的同步锁
    Private ReadOnly LangLock As New Object

    ''' <summary>
    ''' 判断一段文本中是否含有汉字。
    ''' </summary>
    Private Function LangHasChinese(Text As String) As Boolean
        For Each C As Char In Text
            If C >= "一"c AndAlso C <= "鿿"c Then Return True
        Next
        Return False
    End Function

    ''' <summary>
    ''' 翻译一段界面文本。以简体中文原文作为翻译键，从当前语言包的 Texts 节点查找；找不到时原样返回。
    ''' </summary>
    Public Function LangTr(Text As String) As String
        If String.IsNullOrEmpty(Text) Then Return Text
        If Not LangEnabled Then Return Text
        If Not LangHasChinese(Text) Then Return Text
        Dim Value As String = ""
        If LangTryText("Texts." & Text, Value) Then Return Value
        Return Text
    End Function

#End Region

#Region "界面遍历"

    ''' <summary>
    ''' 递归翻译某个控件及其全部子控件中的界面文本。
    ''' </summary>
    Public Sub LangTrTree(Root As DependencyObject)
        If Root Is Nothing OrElse Not LangEnabled Then Return
        If LangSelected = "" Then Return
        Try
            LangTrElement(Root)
        Catch ex As Exception
            Logger.Warn(ex, "翻译界面文本失败")
        End Try
    End Sub

    Private Sub LangTrElement(Element As DependencyObject)
        '文本块
        Dim Block As TextBlock = TryCast(Element, TextBlock)
        If Block IsNot Nothing AndAlso Block.Inlines.Count = 0 Then
            If BindingOperations.GetBindingExpression(Block, TextBlock.TextProperty) Is Nothing Then
                LangTrApply(Block, "Text", Block.Text, Sub(Value) Block.Text = Value)
            End If
        End If
        '列表条目
        Dim Item As MyListItem = TryCast(Element, MyListItem)
        If Item IsNot Nothing Then
            LangTrApply(Item, "Title", Item.Title, Sub(Value) Item.Title = Value)
            If Item.Info <> "" Then LangTrApply(Item, "Info", Item.Info, Sub(Value) Item.Info = Value)
        End If
        '按钮
        Dim Btn As MyButton = TryCast(Element, MyButton)
        If Btn IsNot Nothing Then LangTrApply(Btn, "Text", Btn.Text, Sub(Value) Btn.Text = Value)
        '以字符串作为内容的控件
        Dim Content As ContentControl = TryCast(Element, ContentControl)
        If Content IsNot Nothing AndAlso Not TypeOf Content Is Window Then
            Dim Str As String = TryCast(Content.Content, String)
            If Str IsNot Nothing Then
                If BindingOperations.GetBindingExpression(Content, ContentControl.ContentProperty) Is Nothing Then
                    LangTrApply(Content, "Content", Str, Sub(Value) Content.Content = Value)
                End If
            End If
        End If
        '工具提示
        Dim Tip As String = TryCast(Element.GetValue(FrameworkElement.ToolTipProperty), String)
        If Tip IsNot Nothing AndAlso Tip <> "" Then
            LangTrApply(Element, "ToolTip", Tip, Sub(Value) Element.SetValue(FrameworkElement.ToolTipProperty, Value))
        End If
        '子元素
        Dim Count As Integer = VisualTreeHelper.GetChildrenCount(Element)
        For i As Integer = 0 To Count - 1
            LangTrElement(VisualTreeHelper.GetChild(Element, i))
        Next
    End Sub

    ''' <summary>
    ''' 翻译控件上某个文本，并在控件上记录原文，以便切换语言后重新翻译。
    ''' </summary>
    Private Sub LangTrApply(Owner As DependencyObject, Key As String, Current As String, Setter As Action(Of String))
        If Current Is Nothing OrElse Current = "" Then Return
        Dim Cache As Dictionary(Of String, String) = LangUi.GetCache(Owner)
        Dim SourceKey As String = Key & " Source"
        Dim ResultKey As String = Key & " Result"
        Dim Source As String = Nothing, LastResult As String = Nothing
        Cache.TryGetValue(SourceKey, Source)
        Cache.TryGetValue(ResultKey, LastResult)
        If Source Is Nothing OrElse Current <> LastResult Then
            '文本被外部修改过，以当前内容作为新的原文
            Source = Current
            Cache(SourceKey) = Source
        End If
        Dim Translated As String = LangTr(Source)
        Cache(ResultKey) = Translated
        If Translated <> Current Then Setter(Translated)
    End Sub

#End Region

#Region "切换"

    ''' <summary>
    ''' 切换语言并立即应用到界面。
    ''' </summary>
    Public Sub LangSwitch(Code As String)
        Settings.Set("LangSelected", Code)
        LangLoad(Code)
        LangApplyUi()
    End Sub

    ''' <summary>
    ''' 将已加载的翻译应用到界面上已存在的文本。
    ''' </summary>
    Public Sub LangApplyUi()
        Try
            If FrmMain IsNot Nothing Then
                FrmMain.BtnTitleSelect1.Text = LangText("Title.Download", "下载")
                FrmMain.BtnTitleSelect2.Text = LangText("Title.Link", "联机")
                FrmMain.BtnTitleSelect3.Text = LangText("Title.Setup", "设置")
                FrmMain.BtnTitleSelect4.Text = LangText("Title.Other", "更多")
            End If
            If FrmOtherLeft IsNot Nothing Then
                FrmOtherLeft.ItemLanguage.Title = LangText("Other.Language", "语言")
                FrmOtherLeft.ItemHelp.Title = LangText("Other.Help", "帮助")
                FrmOtherLeft.ItemAbout.Title = LangText("Other.About", "关于与鸣谢")
                FrmOtherLeft.ItemTest.Title = LangText("Other.Test", "百宝箱")
                FrmOtherLeft.ItemBugReport.Title = LangText("Other.BugReport", "Bug 反馈")
                FrmOtherLeft.ItemVote.Title = LangText("Other.Vote", "新功能投票")
                FrmOtherLeft.ItemJukebox.Title = LangText("Other.Jukebox", "唱片编辑")
                FrmOtherLeft.ItemMemorial.Title = LangText("Other.Memorial", "纪念碑")
                FrmOtherLeft.ItemMemoryWall.Title = LangText("Other.MemoryWall", "记忆长廊")
            End If
            If FrmOtherLanguage IsNot Nothing Then FrmOtherLanguage.LangRefreshUi()
            '语言包中没有固定键的界面文本走自动翻译
            If FrmMain IsNot Nothing Then LangTrTree(FrmMain)
        Catch ex As Exception
            Logger.Warn(ex, "应用语言翻译失败")
        End Try
    End Sub

#End Region

End Module

''' <summary>
''' 界面文本翻译的辅助类，用于在控件上记录翻译前的原文与译文，
''' 以便切换语言后能从原文重新翻译，而不会把上一次的译文当作原文。
''' </summary>
Public Class LangUi

    Private Shared ReadOnly CacheProperty As DependencyProperty =
        DependencyProperty.RegisterAttached("Cache", GetType(Dictionary(Of String, String)), GetType(LangUi), New PropertyMetadata(Nothing))

    ''' <summary>
    ''' 获取控件上用于记录原文与译文的字典，不存在时自动创建。
    ''' </summary>
    Public Shared Function GetCache(Element As DependencyObject) As Dictionary(Of String, String)
        Dim Cache As Dictionary(Of String, String) = TryCast(Element.GetValue(CacheProperty), Dictionary(Of String, String))
        If Cache Is Nothing Then
            Cache = New Dictionary(Of String, String)(StringComparer.Ordinal)
            Element.SetValue(CacheProperty, Cache)
        End If
        Return Cache
    End Function

End Class