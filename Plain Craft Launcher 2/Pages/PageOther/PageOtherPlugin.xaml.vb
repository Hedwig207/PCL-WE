Public Class PageOtherPlugin

    Private Shadows IsLoaded As Boolean = False
    Private Sub PagePlugin_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsLoaded Then Return
        IsLoaded = True
        LabFolder.Text = "插件文件夹：" & ModPlugin.Folder
        RefreshList()
        PanBack.ScrollToHome()
    End Sub

#Region "列表"

    ''' <summary>
    ''' 重新生成插件列表。
    ''' </summary>
    Private Sub RefreshList()
        PanItems.Children.Clear()
        If ModPlugin.Plugins.Count = 0 Then
            LabEmpty.Visibility = Visibility.Visible
            Return
        End If
        LabEmpty.Visibility = Visibility.Collapsed
        For Each Info In ModPlugin.Plugins
            PanItems.Children.Add(BuildCard(Info))
        Next
    End Sub

    Private Function BuildCard(Info As PluginInfo) As MyCard
        Dim Card As New MyCard With {
            .Title = $"{Info.Name} {Info.Version}".Trim(),
            .Margin = New Thickness(0, 0, 0, 15)
        }
        Dim Stack As New StackPanel With {.Margin = New Thickness(21, 40, 21, 16)}

        '状态与作者
        Dim Header As New StackPanel With {.Orientation = Orientation.Horizontal}
        Dim LabStatus As New TextBlock With {
            .Text = Info.StatusText,
            .FontSize = 11,
            .FontWeight = FontWeights.Bold,
            .VerticalAlignment = VerticalAlignment.Center
        }
        Select Case Info.Status
            Case PluginStatus.Loaded
                LabStatus.Foreground = New SolidColorBrush(Color.FromRgb(&H2F, &HA0, &H50))
            Case PluginStatus.Failed
                LabStatus.Foreground = New SolidColorBrush(Color.FromRgb(&HD3, &H3D, &H3D))
            Case Else
                LabStatus.Opacity = 0.6
        End Select
        Header.Children.Add(LabStatus)
        Dim LabAuthor As New TextBlock With {
            .Text = If(String.IsNullOrWhiteSpace(Info.Author), "", " · 作者 " & Info.Author),
            .FontSize = 11,
            .Opacity = 0.6,
            .VerticalAlignment = VerticalAlignment.Center
        }
        Header.Children.Add(LabAuthor)
        If Not String.IsNullOrWhiteSpace(Info.TypeText) Then
            Dim LabType As New TextBlock With {
                .Text = " · " & Info.TypeText,
                .FontSize = 11,
                .Opacity = 0.6,
                .VerticalAlignment = VerticalAlignment.Center
            }
            Header.Children.Add(LabType)
        End If
        Dim LabFile As New TextBlock With {
            .Text = " · " & Info.FileName,
            .FontSize = 11,
            .Opacity = 0.5,
            .VerticalAlignment = VerticalAlignment.Center,
            .TextTrimming = TextTrimming.CharacterEllipsis
        }
        Header.Children.Add(LabFile)
        Stack.Children.Add(Header)

        '说明
        If Not String.IsNullOrWhiteSpace(Info.Description) Then
            Dim LabDesc As New TextBlock With {
                .Text = Info.Description,
                .FontSize = 12,
                .Opacity = 0.75,
                .TextWrapping = TextWrapping.Wrap,
                .Margin = New Thickness(0, 10, 0, 0)
            }
            Stack.Children.Add(LabDesc)
        End If

        '错误信息
        If Info.Status = PluginStatus.Failed AndAlso Not String.IsNullOrWhiteSpace(Info.ErrorMessage) Then
            Dim LabError As New TextBlock With {
                .Text = "错误信息：" & Info.ErrorMessage,
                .FontSize = 11,
                .Opacity = 0.7,
                .TextWrapping = TextWrapping.Wrap,
                .Margin = New Thickness(0, 10, 0, 0)
            }
            Stack.Children.Add(LabError)
        End If

        '插件注册的页面
        Dim PageIds As List(Of String) = Info.Pages.ToList()
        If PageIds.Count > 0 AndAlso Info.Status = PluginStatus.Loaded Then
            Dim LabPageTitle As New TextBlock With {
                .Text = "提供的页面",
                .FontSize = 12,
                .FontWeight = FontWeights.Bold,
                .Margin = New Thickness(0, 14, 0, 0)
            }
            Stack.Children.Add(LabPageTitle)
            Dim PanPages As New WrapPanel With {.Margin = New Thickness(0, 8, 0, 0)}
            For Each PageId In PageIds
                Dim PageTitle As String = ModPlugin.GetPageTitle(PageId)
                If String.IsNullOrWhiteSpace(PageTitle) Then PageTitle = PageId
                Dim Btn As New MyButton With {
                    .Text = PageTitle,
                    .Height = 40,
                    .Padding = New Thickness(16, 0, 16, 0),
                    .Margin = New Thickness(0, 0, 8, 8),
                    .ColorType = MyButton.ColorState.Highlight
                }
                AddHandler Btn.Click, Sub(sender As Object, e As MouseButtonEventArgs) ModPlugin.Navigate(PageId)
                PanPages.Children.Add(Btn)
            Next
            Stack.Children.Add(PanPages)
        End If

        '启用与禁用
        Dim BtnToggle As New MyButton With {
            .Text = If(Info.Status = PluginStatus.Disabled, "启用该插件", "禁用该插件"),
            .Height = 40,
            .Padding = New Thickness(16, 0, 16, 0),
            .Margin = New Thickness(0, 14, 0, 0),
            .HorizontalAlignment = HorizontalAlignment.Left,
            .ColorType = If(Info.Status = PluginStatus.Disabled, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
        }
        AddHandler BtnToggle.Click, Sub(sender As Object, e As MouseButtonEventArgs)
                                        ModPlugin.SetEnabled(Info, Info.Status = PluginStatus.Disabled)
                                        RefreshList()
                                    End Sub
        Stack.Children.Add(BtnToggle)

        Card.Children.Add(Stack)
        Return Card
    End Function

#End Region

#Region "操作"

    Private Sub BtnFolder_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnFolder.Click
        Try
            DirectoryUtils.Create(ModPlugin.Folder)
            OpenExplorer(ModPlugin.Folder)
        Catch ex As Exception
            Logger.Error(ex, "打开插件文件夹失败")
            Hint("打开插件文件夹失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnRescan_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnRescan.Click
        Try
            Hint("正在重新扫描插件……", Log:=False)
            ModPlugin.Rescan()
            RefreshList()
            Dim LoadedCount As Integer = ModPlugin.Plugins.Where(Function(p) p.Status = PluginStatus.Loaded).Count()
            Hint($"插件扫描完成，共加载 {LoadedCount} 个插件", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "重新扫描插件失败")
            Hint("重新扫描插件失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnSample_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSample.Click
        Try
            Hint("正在生成示例插件……", Log:=False)
            Dim File As String = ModPlugin.CreateSamplePackage()
            ModPlugin.Rescan()
            RefreshList()
            Hint("示例插件已生成并加载：" & File, HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "生成示例插件失败")
            Hint("生成示例插件失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

#End Region

End Class