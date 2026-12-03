Public Class PageOtherMemoryWall

    Private IsInit As Boolean = False
    Private IsLoading As Boolean = False
    Private IsSubmitting As Boolean = False
    '当前界面上展示的名字列表，用于提交前的重复判断
    Private CurrentNames As New List(Of String)

    Private Sub PageOtherMemoryWall_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsInit Then Return
        IsInit = True
        PanBack.ScrollToHome()
        ReloadNames()
    End Sub

#Region "加载"

    Private Sub BtnRefresh_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnRefresh.Click
        If IsLoading Then Return
        Hint("正在刷新记忆长廊……", HintType.Blue, Log:=False)
        ReloadNames()
    End Sub

    ''' <summary>
    ''' 在后台线程拉取名字列表，完成后回到 UI 线程刷新界面。
    ''' </summary>
    Private Sub ReloadNames()
        If IsLoading Then Return
        IsLoading = True
        Load.Visibility = Windows.Visibility.Visible
        RunInNewThread(
            Sub()
                MemoryWallWaitForConfig() '等待服务配置加载完成，避免误判为本地模式
                Dim Message As String = ""
                Dim Names As List(Of String) = MemoryWallFetch(Message)
                RunInUi(
                    Sub()
                        IsLoading = False
                        Load.Visibility = Windows.Visibility.Collapsed
                        ShowNames(Names, Message)
                    End Sub)
            End Sub, "MemoryWallFetch", ThreadPriority.BelowNormal)
    End Sub

#End Region

#Region "提交与移除"

    Private Sub BtnSubmit_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSubmit.Click
        SubmitName()
    End Sub

    Private Sub TextName_KeyUp(sender As Object, e As KeyEventArgs)
        If e.Key <> Key.Enter Then Return
        SubmitName()
        e.Handled = True
    End Sub

    ''' <summary>
    ''' 提交名字：在线模式下写入服务端，未配置服务时只写入本地。
    ''' </summary>
    Private Sub SubmitName()
        If IsSubmitting Then Return
        Dim Name As String = TextName.Text.Trim()
        If Name = "" Then
            Hint("请先输入你的名字！")
            Return
        End If
        If Name.Length > MemoryWallMaxNameLength Then
            Hint($"名字太长了，最多 {MemoryWallMaxNameLength} 个字")
            Return
        End If
        If CurrentNames.Any(Function(N) String.Equals(N, Name, StringComparison.OrdinalIgnoreCase)) Then
            Hint("这个名字已经在长廊里了")
            TextName.Text = ""
            Return
        End If
        IsSubmitting = True
        BtnSubmit.IsEnabled = False
        RunInNewThread(
            Sub()
                Dim Message As String = ""
                Dim Names As List(Of String) = MemoryWallSubmit(Name, Message)
                RunInUi(
                    Sub()
                        IsSubmitting = False
                        BtnSubmit.IsEnabled = True
                        If Names Is Nothing Then
                            Hint(If(Message = "", "提交失败，请稍后重试", Message), HintType.Red)
                            Return
                        End If
                        TextName.Text = ""
                        ShowNames(Names, Message)
                        TextName.Focus()
                        Hint($"已留下名字：{Name}")
                    End Sub)
            End Sub, "MemoryWallSubmit", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 清空长廊。仅在没有在线服务时可用，避免误删其他人的名字。
    ''' </summary>
    Private Sub BtnClear_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnClear.Click
        If MemoryWallOnline Then Return
        If MyMsgBox("确定要清空长廊里所有的名字吗？" & vbCrLf & "该操作不可撤销。", "清空记忆长廊", "清空", "取消", IsWarn:=True) = 2 Then Return
        WriteMemoryWallCache(New List(Of String))
        ShowNames(New List(Of String), "")
        Hint("已清空记忆长廊")
    End Sub

    ''' <summary>
    ''' 移除单个名字。仅在没有在线服务时可用。
    ''' </summary>
    Private Sub RemoveName(Name As String)
        If MemoryWallOnline Then Return
        If MyMsgBox($"确定要从长廊中移除「{Name}」吗？", "移除名字", "移除", "取消", IsWarn:=True) = 2 Then Return
        Dim Names As List(Of String) = ReadMemoryWallCache()
        Names.RemoveAll(Function(N) String.Equals(N, Name, StringComparison.OrdinalIgnoreCase))
        WriteMemoryWallCache(Names)
        ShowNames(Names, "")
        Hint($"已从长廊移除：{Name}")
    End Sub

#End Region

#Region "界面刷新"

    Private Sub ShowNames(Names As List(Of String), Message As String)
        CurrentNames = If(Names, New List(Of String))
        PanNames.Children.Clear()
        LabCount.Text = If(CurrentNames.Count = 0, "还没有人留下名字", $"共 {CurrentNames.Count} 位留下了名字")
        PanEmpty.Visibility = If(CurrentNames.Count = 0, Windows.Visibility.Visible, Windows.Visibility.Collapsed)
        '在线模式下不允许清空，避免误删其他玩家的名字
        BtnClear.Visibility = If(CurrentNames.Count = 0 OrElse MemoryWallOnline, Windows.Visibility.Collapsed, Windows.Visibility.Visible)
        LabStatus.Text = If(Message <> "", Message,
            If(MemoryWallOnline, "已连接长廊服务器，所有人提交的名字都会出现在这里。", "未配置在线服务，名字只会保存在本机。"))
        Dim Index As Integer = 0
        For Each Name As String In CurrentNames
            Index += 1
            PanNames.Children.Add(CreateChip(Name, Index))
        Next
    End Sub

    ''' <summary>
    ''' 生成一个名字名牌。
    ''' </summary>
    Private Function CreateChip(Name As String, Index As Integer) As FrameworkElement
        Dim Chip As New Border With {
            .CornerRadius = New CornerRadius(4),
            .Padding = New Thickness(10, 5, 8, 5),
            .Margin = New Thickness(0, 0, 8, 8),
            .ToolTip = $"第 {Index} 位"
        }
        Chip.SetResourceReference(Border.BackgroundProperty, "ColorBrushHalfWhite")
        Dim PanContent As New StackPanel With {.Orientation = Orientation.Horizontal}
        PanContent.Children.Add(New TextBlock With {
            .Text = Name,
            .FontSize = 13,
            .VerticalAlignment = VerticalAlignment.Center
        })
        If Not MemoryWallOnline Then
            Dim BtnRemove As New TextBlock With {
                .Text = "×",
                .FontSize = 13,
                .Margin = New Thickness(8, 0, 0, 0),
                .Opacity = 0.5,
                .Cursor = Cursors.Hand,
                .VerticalAlignment = VerticalAlignment.Center,
                .ToolTip = "移除这个名字"
            }
            AddHandler BtnRemove.MouseLeftButtonUp, Sub()
                                                         RemoveName(Name)
                                                     End Sub
            PanContent.Children.Add(BtnRemove)
        End If
        Chip.Child = PanContent
        Return Chip
    End Function

#End Region

End Class