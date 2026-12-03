''' <summary>
''' MC 输入法修复。
''' 游戏窗口位于前台时，把输入法强制切换为英文，避免按 Shift 潜行时触发中英文切换，导致游戏输入卡住。
''' 玩家打开聊天框（T / /）、点击文本框（铁砧命名、搜索框、JEI、创建世界命名等）或直接打字时会进入输入状态，
''' 此时可以照常切换到中文输入；按住移动键或 Shift/Ctrl 超过阈值时视为正在游戏操作，自动恢复英文锁定。
''' </summary>
Public Module ModImeFix

#Region "声明"

    '输入法转换状态
    Private Const ImeCmodeNative As Integer = &H1 '中文输入模式
    '轮询间隔（毫秒）
    Private Const PollInterval As Integer = 50
    '进入输入状态后，多久没有任何输入就自动退出并切回英文（毫秒）。
    '停止打字后不再依赖玩家移动/回车/Esc 才解锁：超时后自动强制英文，避免中文输入法残留导致按键被吞
    Private Const TypeModeTimeout As Long = 3000
    '点击文本框后开启输入状态的时限（毫秒）
    Private Const ClickInputTimeout As Long = 2000
    '停止输入超过该时长后再按下移动键，立即视为游戏移动（无需长按等待），立即退出输入状态（毫秒）
    Private Const IdleMoveTimeout As Long = 1500
    '按下移动键后还需持续按住该时长，才判定为「重新移动」而非「打字中的短促按键」（毫秒）
    Private Const MoveConfirmHold As Long = 250
    '移动/回车/Esc 退出输入状态后，该时长内移动键不能再次作为「点击文本框后的打字」触发输入，
    '避免轻点移动键——退出后又立刻被点击窗口期拉回输入状态，仍然卡在中文输入法（毫秒）
    Private Const MoveLockoutDuration As Long = 2000
    '获取 IME 组合字串（输入法正在组合拼音时按 WASD 是打字）
    Private Const GcsCompStr As Integer = &H8

    '虚拟键码
    Private Const VkBack As Integer = &H8
    Private Const VkReturn As Integer = &HD
    Private Const VkEscape As Integer = &H1B
    Private Const VkSpace As Integer = &H20
    Private Const VkT As Integer = &H54
    Private Const VkOem2 As Integer = &HBF '/'
    Private Const VkLButton As Integer = &H1
    Private Const VkRButton As Integer = &H2
    Private Const VkA As Integer = &H41
    Private Const VkW As Integer = &H57
    Private Const VkS As Integer = &H53
    Private Const VkD As Integer = &H44

    Private Declare Function ImmGetContext Lib "imm32.dll" (hWnd As IntPtr) As IntPtr
    Private Declare Function ImmReleaseContext Lib "imm32.dll" (hWnd As IntPtr, hIMC As IntPtr) As Boolean
    Private Declare Function ImmGetConversionStatus Lib "imm32.dll" (hIMC As IntPtr, ByRef Conversion As Integer, ByRef Sentence As Integer) As Boolean
    Private Declare Function ImmSetConversionStatus Lib "imm32.dll" (hIMC As IntPtr, Conversion As Integer, Sentence As Integer) As Boolean
    Private Declare Function GetForegroundWindow Lib "user32" () As IntPtr
    Private Declare Function IsWindow Lib "user32" (hWnd As IntPtr) As Boolean
    Private Declare Function GetAsyncKeyState Lib "user32" (vKey As Integer) As Short
    Private Declare Function ImmGetCompositionStringW Lib "imm32.dll" (hIMC As IntPtr, dwIndex As Integer, lpBuf As IntPtr, dwBufLen As Integer) As Integer

    '会延长输入状态的按键（字母、数字、空格、退格）
    Private ReadOnly TypingKeys As Integer() =
        Enumerable.Range(&H41, 26).Concat(Enumerable.Range(&H30, 10)).Concat({VkSpace, VkBack}).ToArray()
    '视为「游戏移动」的按键（仅 WASD）。
    '注意：不包含 Shift/Ctrl——它们是切换中英文输入法的常用键（Ctrl+Space、Shift 切换），
    '若当作移动长按判定，用户在输入状态按 Shift/Ctrl 切中文时会被误判为移动而强制切回英文
    Private ReadOnly MoveKeys As Integer() = {VkW, VkA, VkS, VkD}

#End Region

#Region "任务"

    ''' <summary>
    ''' 对一个游戏窗口的输入法修复任务。
    ''' </summary>
    Private Class FixTask
        Public Handle As IntPtr
        Public GameProcess As Process
        Public Stopped As Boolean
        Public IsTyping As Boolean
        Public LastTypeTick As Long
        Public ClickTick As Long '最后一次鼠标点击的时间（进入输入框场景）
        Public MoveDownTick As Long '移动键按下的起始时间（用于判断持续按住）
        Public MoveLockoutUntil As Long '移动退出后的锁定期截止时间（期间移动键不能重新拉回输入状态）
        Public LastKeys As New Dictionary(Of Integer, Boolean)
        Public HasReported As Boolean
    End Class
    Private ReadOnly Tasks As New List(Of FixTask)
    Private ReadOnly TaskLock As New Object()

    ''' <summary>
    ''' 开始对指定游戏窗口应用输入法修复。若该窗口已在修复中则忽略。
    ''' </summary>
    Public Sub ImeFixStart(Handle As IntPtr, GameProcess As Process)
        If Handle = IntPtr.Zero Then Return
        If Not Settings.Get(Of Boolean)("ToolImeFix") Then Return
        SyncLock TaskLock
            For Each Existing As FixTask In Tasks
                If Existing.Handle = Handle Then Return
            Next
            Dim Task As New FixTask With {.Handle = Handle, .GameProcess = GameProcess}
            Tasks.Add(Task)
            RunInNewThread(Sub() ImeFixLoop(Task), "MC Ime Fix " & Handle.ToInt64())
        End SyncLock
        Logger.Info($"已开始 MC 输入法修复：{Handle.ToInt64()}")
    End Sub

    ''' <summary>
    ''' 对当前所有已找到窗口的游戏应用输入法修复。
    ''' </summary>
    Public Sub ImeFixStartAllRunning()
        Dim Watches As Watcher()
        Try
            Watches = McWatcherList.ToArray() '取快照，避免与其它线程同时操作列表
        Catch ex As Exception
            Logger.Warn(ex, "获取游戏窗口列表失败，无法应用 MC 输入法修复")
            Return
        End Try
        For Each Watch As Watcher In Watches
            If Watch.WindowHandle = IntPtr.Zero Then Continue For
            ImeFixStart(Watch.WindowHandle, Watch.GameProcess)
        Next
    End Sub

    ''' <summary>
    ''' 停止全部输入法修复任务。
    ''' </summary>
    Public Sub ImeFixStop()
        SyncLock TaskLock
            For Each Task As FixTask In Tasks
                Task.Stopped = True
            Next
            Tasks.Clear()
        End SyncLock
    End Sub

    ''' <summary>
    ''' 设置项变化时同步修复任务的启停。
    ''' </summary>
    Public Sub OnSettingChanged()
        If Settings.Get(Of Boolean)("ToolImeFix") Then
            ImeFixStartAllRunning()
        Else
            ImeFixStop()
        End If
    End Sub

    ''' <summary>
    ''' 单个窗口的修复主循环。窗口关闭、游戏结束或功能被关闭时自动退出。
    ''' </summary>
    Private Sub ImeFixLoop(Task As FixTask)
        Try
            Do
                If Task.Stopped Then Exit Do
                If Not Settings.Get(Of Boolean)("ToolImeFix") Then Exit Do
                If Task.GameProcess IsNot Nothing AndAlso Task.GameProcess.HasExited Then Exit Do
                If Not IsWindow(Task.Handle) Then Exit Do
                '只在游戏窗口位于前台时生效，避免影响在启动器等其它窗口中输入
                If GetForegroundWindow() = Task.Handle Then
                    UpdateTypingState(Task)
                    If Not Task.IsTyping Then ForceEnglish(Task)
                Else
                    '窗口不在前台时重置状态，避免切回游戏时把旧按键误判为刚刚按下
                    Task.IsTyping = False
                    Task.LastKeys.Clear()
                    Task.MoveDownTick = 0
                    Task.MoveLockoutUntil = 0
                End If
                Thread.Sleep(PollInterval)
            Loop
        Catch ex As Exception
            Logger.Error(ex, "MC 输入法修复主循环出错")
        Finally
            SyncLock TaskLock
                Tasks.RemoveAll(Function(t) t Is Task)
            End SyncLock
        End Try
    End Sub

    ''' <summary>
    ''' 根据按键与鼠标情况更新「玩家正在输入文字」的状态。
    ''' 触发输入状态：打开聊天框（T 或 /）、点击文本框后打字（铁砧命名、搜索框、JEI、创建世界命名等）、直接按下字母数字键（JEI 等自动聚焦搜索）。
    ''' 退出输入状态：按下回车或 Esc、长时间无输入、重新开始移动（停止输入超时后按下移动键立即退出，或持续按住移动键超过确认时长）。
    ''' 注意：输入法正在组合拼音时按 WASD 属于打字内容（如拼音 w、a、s、d），不会退出输入状态。
    ''' </summary>
    Private Sub UpdateTypingState(Task As FixTask)
        Dim Now As Long = GetTimeMs()
        '记录鼠标点击（进入输入框场景：铁砧命名、搜索、JEI、创建世界命名等）。
        '注意：不解除移动锁定——退出输入状态后点击攻击/挖矿再按 WASD，锁定期内移动键不会把状态拉回输入
        If KeyPressed(Task, VkLButton) OrElse KeyPressed(Task, VkRButton) Then
            Task.ClickTick = Now
        End If
        '重新开始移动（WASD）视为退出输入状态。分两种情况：
        '1) 停止输入超过 IdleMoveTimeout 后再按下移动键：立即退出（轻点移动键也能退出，解决打完字后移动卡住的问题）
        '2) 持续按住移动键超过 MoveConfirmHold：判定为游戏移动而非打字，退出输入状态
        '注意：输入法正在组合拼音时 WASD 是拼音的一部分（如下一步要打 "w"），不能当作移动退出
        If IsMoveKeyDown() Then
            If Task.MoveDownTick = 0 Then Task.MoveDownTick = Now
            If Task.IsTyping AndAlso Not IsImeComposing(Task) Then
                Dim IdleFor As Long = Now - Task.LastTypeTick
                If IdleFor > IdleMoveTimeout Then
                    '停止输入较久后再次按下移动键：视为重新开始移动，立即退出
                    Task.IsTyping = False
                    Task.MoveDownTick = 0
                    '进入移动锁定，避免同一次轮询里又被「点击文本框窗口期」拉回输入状态
                    Task.MoveLockoutUntil = Now + MoveLockoutDuration
                ElseIf Now - Task.MoveDownTick > MoveConfirmHold Then
                    '持续按住移动键超过确认时长：视为游戏内移动，退出
                    Task.IsTyping = False
                    Task.MoveDownTick = 0
                    Task.MoveLockoutUntil = Now + MoveLockoutDuration
                End If
            End If
        Else
            Task.MoveDownTick = 0
        End If
        '聊天框：按 T 或 / 打开输入状态
        If KeyPressed(Task, VkT) OrElse KeyPressed(Task, VkOem2) Then
            Task.IsTyping = True
            Task.LastTypeTick = Now
            Task.MoveLockoutUntil = 0
        End If
        '回车或 Esc：关闭输入状态
        If KeyPressed(Task, VkReturn) OrElse KeyPressed(Task, VkEscape) Then
            Task.IsTyping = False
            Task.MoveLockoutUntil = 0
        End If
        '未在输入状态且按下了打字键：进入输入状态
        '（点击文本框后的短时间内、或 JEI 等无需点击直接打字，均可触发）
        If Not Task.IsTyping AndAlso IsTextKeyPressed(Task) Then
            Task.IsTyping = True
            Task.LastTypeTick = Now
            Task.MoveLockoutUntil = 0
        End If
        If Not Task.IsTyping Then Return
        '输入过程中不断续期，避免打字打到一半又被重新锁定。
        '关键：移动键（WASD）不能作为打字续期——否则轻点 W 移动会不断刷新最近打字时间，
        '导致「停止输入超时后按下移动键立即退出」永远无法触发，中文输入法残留导致移动卡住。
        '唯一例外：输入法正在组合拼音时（如拼音里含 w/a/s/d），按这些键属于打字，正常续期。
        Dim Composing As Boolean = IsImeComposing(Task)
        For Each Key As Integer In TypingKeys
            If MoveKeys.Contains(Key) AndAlso Not Composing Then Continue For
            If KeyPressed(Task, Key) Then
                Task.LastTypeTick = GetTimeMs()
                Exit For
            End If
        Next
        '停止打字超过 TypeModeTimeout 后自动退出输入状态并切回英文（用户建议：停止打字即恢复英文，避免卡住）。
        '正在组合拼音时不退出，避免打断尚未确认的中文输入。
        If GetTimeMs() - Task.LastTypeTick > TypeModeTimeout AndAlso Not IsImeComposing(Task) Then
            Task.IsTyping = False
            Task.MoveLockoutUntil = 0
        End If
    End Sub

    ''' <summary>
    ''' 是否有移动键（WASD）正处于按下状态。
    ''' </summary>
    Private Function IsMoveKeyDown() As Boolean
        For Each Key As Integer In MoveKeys
            If (GetAsyncKeyState(Key) And &H8000) <> 0 Then Return True
        Next
        Return False
    End Function

    ''' <summary>
    ''' 游戏窗口的输入法是否正在组合拼音（存在未确认的组合字串）。
    ''' 正在组合拼音时按 WASD 属于拼音内容（如 w、a、s、d），不是移动，避免误退出输入状态。
    ''' </summary>
    Private Function IsImeComposing(Task As FixTask) As Boolean
        Dim Himc As IntPtr = ImmGetContext(Task.Handle)
        If Himc = IntPtr.Zero Then Return False
        Try
            '以 0 长度查询组合字串，返回值 > 0 表示存在未提交的组合内容
            Return ImmGetCompositionStringW(Himc, GcsCompStr, IntPtr.Zero, 0) > 0
        Catch ex As Exception
            Return False
        Finally
            ImmReleaseContext(Task.Handle, Himc)
        End Try
    End Function

    ''' <summary>
    ''' 是否刚按下了打字键（字母、数字、空格、退格），或点击文本框后的短时间内按键。
    ''' 点击过文本框（铁砧命名、搜索框、创建世界命名等）后，任意打字键（含 WASD 拼音首字母）都视为在输入；
    ''' 未点击文本框时，仅非移动键的字母数字触发输入（覆盖 JEI 直接打字场景），避免移动误触发。
    ''' 移动退出后的锁定期内，移动键不得作为「点击后的打字」重新拉回输入状态。
    ''' </summary>
    Private Function IsTextKeyPressed(Task As FixTask) As Boolean
        Dim Now As Long = GetTimeMs()
        Dim InMoveLockout As Boolean = Now < Task.MoveLockoutUntil
        '点击文本框后的短时间内，按下任意打字键均视为在输入（锁定期内 WASD 不算，避免移动被反复拉回输入状态）
        If Task.ClickTick <> 0 AndAlso Now - Task.ClickTick <= ClickInputTimeout Then
            For Each Key As Integer In TypingKeys
                If InMoveLockout AndAlso MoveKeys.Contains(Key) Then Continue For
                If KeyPressed(Task, Key) Then Return True
            Next
            Return False
        End If
        '未点击文本框时，仅非移动键的字母数字按键触发输入（JEI 等直接打字场景）
        For Each Key As Integer In Enumerable.Range(&H41, 26).Concat(Enumerable.Range(&H30, 10))
            If MoveKeys.Contains(Key) Then Continue For
            If KeyPressed(Task, Key) Then Return True
        Next
        Return False
    End Function

    ''' <summary>
    ''' 检查某个按键是否刚被按下（仅在按下的那一次轮询中返回 True）。
    ''' </summary>
    Private Function KeyPressed(Task As FixTask, Key As Integer) As Boolean
        Dim State As Integer = GetAsyncKeyState(Key)
        '鼠标按钮：结合“自上次查询以来已被按下”标志，避免快速点击被轮询遗漏
        Dim IsDown As Boolean = (State And &H8000) <> 0 OrElse ((Key = VkLButton OrElse Key = VkRButton) AndAlso (State And &H1) <> 0)
        Dim WasDown As Boolean = False
        Task.LastKeys.TryGetValue(Key, WasDown)
        Task.LastKeys(Key) = IsDown
        Return IsDown AndAlso Not WasDown
    End Function

    ''' <summary>
    ''' 把游戏窗口的输入法切换为英文。
    ''' </summary>
    Private Sub ForceEnglish(Task As FixTask)
        Dim Himc As IntPtr = ImmGetContext(Task.Handle)
        If Himc = IntPtr.Zero Then
            If Not Task.HasReported Then
                Task.HasReported = True
                Logger.Warn("MC 输入法修复无法获取游戏窗口的输入法上下文，本次游戏无法锁定输入法")
            End If
            Return
        End If
        Try
            Dim Conversion As Integer = 0, Sentence As Integer = 0
            If Not ImmGetConversionStatus(Himc, Conversion, Sentence) Then Return
            If (Conversion And ImeCmodeNative) = 0 Then Return '已经是英文，无需切换
            ImmSetConversionStatus(Himc, Conversion And Not ImeCmodeNative, Sentence)
        Finally
            ImmReleaseContext(Task.Handle, Himc)
        End Try
    End Sub

#End Region

End Module