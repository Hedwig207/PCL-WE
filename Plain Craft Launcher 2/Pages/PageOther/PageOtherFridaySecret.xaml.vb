Public Class PageOtherFridaySecret

    Private IsInit As Boolean = False

    Private Sub PageOtherFridaySecret_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If IsInit Then Return
        IsInit = True
        PanBack.ScrollToHome()
        RefreshStatus()
        BuildItems()
    End Sub

    Private Sub PageOtherFridaySecret_IsVisibleChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsVisibleChanged
        If Me.IsVisible AndAlso IsInit Then RefreshStatus()
    End Sub

    ''' <summary>
    ''' 刷新当前彩蛋状态的提示。
    ''' </summary>
    Private Sub RefreshStatus()
        If ModFridaySecret.IsActive() Then
            LabStatus.Text = "当前状态：方框字体正在生效中。如果你想恢复字体，删除 PCL 文件夹里的 null.zip 压缩包，然后重启启动器即可。"
        Else
            LabStatus.Text = "当前状态：一切正常。"
        End If
    End Sub

    ''' <summary>
    ''' 根据历史记录动态生成卡片。
    ''' </summary>
    Private Sub BuildItems()
        PanItems.Children.Clear()
        For Each Info As ModFridaySecret.FridaySecretInfo In ModFridaySecret.AllSecrets
            PanItems.Children.Add(BuildCard(Info))
        Next
    End Sub

    Private Function BuildCard(Info As ModFridaySecret.FridaySecretInfo) As UIElement
        Dim Card As New MyCard With {
            .Title = $"{Info.Id} · {Info.Title}",
            .Margin = New Thickness(0, 0, 0, 15)
        }
        Dim Stack As New StackPanel With {.Margin = New Thickness(21, 40, 21, 16)}

        '头部：编号 + 状态
        Dim Header As New Grid
        Header.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        Header.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim LabId As New TextBlock With {
            .Text = Info.Date.ToString("yyyy 年 M 月 d 日"),
            .FontSize = 12,
            .FontWeight = FontWeights.Bold,
            .VerticalAlignment = VerticalAlignment.Center
        }
        Dim LabTag As New TextBlock With {
            .Text = If(Info.Date = Date.Today, "本周五", "历史记录"),
            .FontSize = 11,
            .Opacity = 0.6,
            .VerticalAlignment = VerticalAlignment.Center,
            .Margin = New Thickness(15, 0, 0, 0)
        }
        Grid.SetColumn(LabTag, 1)
        Header.Children.Add(LabId)
        Header.Children.Add(LabTag)
        Stack.Children.Add(Header)

        '描述
        Dim LabDescription As New TextBlock With {
            .Text = Info.Description,
            .TextWrapping = TextWrapping.Wrap,
            .FontSize = 12,
            .Opacity = 0.7,
            .Margin = New Thickness(0, 12, 0, 0)
        }
        Stack.Children.Add(LabDescription)

        '解决方式
        If Not String.IsNullOrEmpty(Info.Fix) Then
            Dim LabFix As New TextBlock With {
                .Text = "解决方式",
                .FontSize = 12,
                .FontWeight = FontWeights.Bold,
                .Margin = New Thickness(0, 16, 0, 0)
            }
            Stack.Children.Add(LabFix)
            Dim LabFixDetail As New TextBlock With {
                .Text = Info.Fix,
                .TextWrapping = TextWrapping.Wrap,
                .FontSize = 12,
                .Opacity = 0.7,
                .Margin = New Thickness(0, 5, 0, 0)
            }
            Stack.Children.Add(LabFixDetail)
        End If

        Card.Children.Add(Stack)
        Return Card
    End Function

End Class