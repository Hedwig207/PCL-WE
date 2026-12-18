Public Class PageWardrobeLeft

    ''' <summary>
    ''' 当前选中的衣橱分区。
    ''' </summary>
    Public PageID As FormMain.PageSubType = FormMain.PageSubType.WardrobeMine

    Private Sub PageWardrobeLeft_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        Select Case PageID
            Case FormMain.PageSubType.WardrobeLibrary
                ItemLibrary.SetChecked(True, False, False)
            Case FormMain.PageSubType.WardrobeAccount
                ItemAccount.SetChecked(True, False, False)
            Case Else
                PageID = FormMain.PageSubType.WardrobeMine
                ItemMine.SetChecked(True, False, False)
        End Select
    End Sub

    ''' <summary>
    ''' 勾选事件改变分区。
    ''' </summary>
    Private Sub PageCheck(sender As MyListItem, e As RouteEventArgs) Handles ItemMine.Check, ItemLibrary.Check, ItemAccount.Check
        If sender.Tag IsNot Nothing Then PageChange(Val(sender.Tag))
    End Sub

    ''' <summary>
    ''' 获取当前导航指定的右页面。
    ''' </summary>
    Public Function PageGet(Optional ID As FormMain.PageSubType = -1) As MyPageRight
        If ID = -1 Then ID = PageID
        PageID = ID
        If FrmWardrobe Is Nothing Then FrmWardrobe = New PageWardrobe
        FrmWardrobe.ShowSection(ID)
        Return FrmWardrobe
    End Function

    ''' <summary>
    ''' 切换现有页面。
    ''' </summary>
    Public Sub PageChange(ID As FormMain.PageSubType)
        If PageID = ID Then Return
        PageID = ID
        If FrmWardrobe Is Nothing Then FrmWardrobe = New PageWardrobe
        '右侧已显示衣橱时直接切换分区，避免整页重新挂载
        If FrmMain.PageRight Is FrmWardrobe AndAlso FrmMain.PageCurrent.Page = FormMain.PageType.Wardrobe Then
            FrmWardrobe.ShowSection(ID)
        Else
            FrmMain.PageChange(FormMain.PageType.Wardrobe, ID)
        End If
    End Sub

End Class