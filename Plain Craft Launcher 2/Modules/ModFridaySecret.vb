''' <summary>
''' 周五秘密更新。
''' 每个周五（在开关开启的状态下）启动启动器时，都会静默执行当期的小彩蛋，
''' 并在「更多 → 周五秘密更新」中留下记录。删除 PCL 文件夹中的对应文件即可恢复。
''' </summary>
Public Module ModFridaySecret

    '默认字体（从 XAML 资源中捕获，用于恢复）
    Private OriginalFontFamily As FontFamily = Nothing

    ''' <summary>
    ''' 一条周五秘密更新的记录。
    ''' </summary>
    Public Class FridaySecretInfo
        ''' <summary>彩蛋编号（如 Fri-01）。</summary>
        Public Id As String
        ''' <summary>执行日期（对应的那个周五）。</summary>
        Public [Date] As Date
        ''' <summary>彩蛋标题。</summary>
        Public Title As String
        ''' <summary>彩蛋描述。</summary>
        Public Description As String
        ''' <summary>恢复原样的方法。</summary>
        Public Fix As String

        Public Sub New(Id As String, [Date] As Date, Title As String, Description As String, Fix As String)
            Me.Id = Id
            Me.Date = [Date]
            Me.Title = Title
            Me.Description = Description
            Me.Fix = Fix
        End Sub
    End Class

    ''' <summary>
    ''' 有史以来的全部周五秘密更新，按时间从新到旧排列。
    ''' 以后每个周五的彩蛋只需在列表最前面追加一项即可。
    ''' </summary>
    Public ReadOnly Property AllSecrets As FridaySecretInfo()
        Get
            Return New FridaySecretInfo() {
                New FridaySecretInfo("Fri-01", #2026-12-04#, "滚木更新（不是）",
                    "本周五（其实是胡诌的）滚木更新。为了让启动器运行得更流畅，研究发现默认字体占用了大量加载时间，于是我们删掉了默认的全部字体，改用一套更加环保的方框字体来替代——每一个字都会以标准的方块显示，省去了大家阅读文字的麻烦。相信我，这绝对不是写代码的时候把字符集搞丢了。",
                    "删除启动器目录下 PCL 文件夹中的 null.zip 压缩包，然后重启启动器，全部字体就会恢复如初。")
            }
        End Get
    End Property

    ''' <summary>
    ''' 周五秘密更新当前是否生效（开关已开启，且 PCL 文件夹中的 null.zip 存在）。
    ''' </summary>
    Public Function IsActive() As Boolean
        Return Settings.Get(Of Boolean)("SystemFridaySecret") AndAlso File.Exists(GetNullZipPath())
    End Function

    ''' <summary>
    ''' 触发彩蛋的文件路径（PCL\null.zip）。
    ''' </summary>
    Public Function GetNullZipPath() As String
        Return Paths.Base & "PCL\" & "null.zip"
    End Function

    ''' <summary>
    ''' 启动时调用：静默检查本周五的彩蛋并执行，同时同步全局字体状态。
    ''' </summary>
    Public Sub RunStartupCheck()
        Try
            '无论开关是否开启，先同步字体状态（避免残留的 null.zip 让界面继续显示方框字体）
            ApplyFontState()
            '开关关闭时不再执行新的更新
            If Not Settings.Get(Of Boolean)("SystemFridaySecret") Then Return
            '仅在周五执行
            If Date.Today.DayOfWeek <> DayOfWeek.Friday Then Return
            Dim TodayKey As String = Date.Today.ToString("yyyy-MM-dd")
            If Settings.Get(Of String)("FridaySecretLast") = TodayKey Then Return '本周已经执行过
            '找到就在今天（本周五）应执行的条目
            Dim Info As FridaySecretInfo = AllSecrets.FirstOrDefault(Function(Item As FridaySecretInfo) Item.Date = Date.Today)
            If Info Is Nothing Then Return
            '静默执行，不打扰用户
            CreateNullZip()
            Settings.Set("FridaySecretLast", TodayKey)
            ApplyFontState()
            Logger.Info($"周五秘密更新已执行：{Info.Id}「{Info.Title}」")
        Catch ex As Exception
            Logger.Warn(ex, "执行周五秘密更新失败")
        End Try
    End Sub

    ''' <summary>
    ''' 设置开关被改变时调用，立即恢复或应用字体。
    ''' </summary>
    Public Sub OnSettingChanged()
        RunInUi(AddressOf ApplyFontState)
    End Sub

    ''' <summary>
    ''' 根据当前状态切换全局字体的 FontFamilyUI 资源。
    ''' 解码方式：删除 PCL 文件夹中的 null.zip 即可。
    ''' </summary>
    Public Sub ApplyFontState()
        If Application.Current Is Nothing Then Return
        Try
            Dim Target As FontFamily = GetOriginalFont()
            If IsActive() Then
                Try
                    'Ahem 方框字体：所有字形均为实心方块
                    Target = New FontFamily(New Uri("pack://application:,,,/"), "./Resources/#Ahem")
                Catch ex As Exception
                    Logger.Warn(ex, "方框字体 Ahem 加载失败，保持原字体")
                End Try
            End If
            Application.Current.Resources("FontFamilyUI") = Target
        Catch ex As Exception
            Logger.Warn(ex, "应用周五秘密更新字体失败")
        End Try
    End Sub

    ''' <summary>
    ''' 获取默认字体（Application.xaml 中定义的 FontFamilyUI 资源）。
    ''' </summary>
    Private Function GetOriginalFont() As FontFamily
        If OriginalFontFamily Is Nothing AndAlso Application.Current IsNot Nothing Then
            Dim Value As Object = Nothing
            If Application.Current.Resources.Contains("FontFamilyUI") Then
                Value = Application.Current.Resources("FontFamilyUI")
                If TypeOf Value Is FontFamily Then
                    OriginalFontFamily = CType(Value, FontFamily)
                ElseIf TypeOf Value Is String Then
                    OriginalFontFamily = New FontFamily(CStr(Value))
                End If
            End If
            If OriginalFontFamily Is Nothing Then
                '兜底：与 Application.xaml 中的默认字体保持一致
                OriginalFontFamily = New FontFamily(New Uri("pack://application:,,,/"), "./Resources/#PCL English, Microsoft YaHei UI")
            End If
        End If
        Return OriginalFontFamily
    End Function

    ''' <summary>
    ''' 创建用于触发 Fri-01 滚木更新的 null.zip 文件。
    ''' </summary>
    Private Sub CreateNullZip()
        Dim Path As String = GetNullZipPath()
        If File.Exists(Path) Then Return
        Using Stream As FileStream = File.Create(Path)
            Using Archive As New ZipArchive(Stream, ZipArchiveMode.Create)
                Dim Entry As ZipArchiveEntry = Archive.CreateEntry("README.txt")
                Using Writer As New StreamWriter(Entry.Open(), New Text.UTF8Encoding(False))
                    Writer.WriteLine("周五秘密更新 · Fri-01「滚木更新（不是）」")
                    Writer.WriteLine()
                    Writer.WriteLine("恭喜你，成功删掉了默认的全部字体。")
                    Writer.WriteLine("从现在起，这里的一切都会以标准的方框显示，环保又省电。")
                    Writer.WriteLine()
                    Writer.WriteLine("如果你想恢复字体：")
                    Writer.WriteLine("1. 关闭启动器；")
                    Writer.WriteLine("2. 删除 PCL 文件夹里的这个 null.zip 压缩包；")
                    Writer.WriteLine("3. 重新打开启动器。")
                    Writer.WriteLine()
                    Writer.WriteLine("—— 周五秘密更新小组")
                End Using
            End Using
        End Using
    End Sub

End Module