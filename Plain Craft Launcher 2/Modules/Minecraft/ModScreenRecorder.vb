Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Linq
Imports System.Threading

''' <summary>
''' 屏幕录制模块（参考 OBS）。
''' 支持手动开始/停止，或在 Minecraft 启动时自动开始录屏、退出时自动停止。
''' 通过 GDI 捕获屏幕帧，编码为 MJPEG 后写入 AVI 文件。
''' 可根据设置调整分辨率（清晰度）、帧率与压缩质量。
''' </summary>
Public Module ModScreenRecorder

    '================================== 公开状态 ==================================

    ''' <summary>当前是否正在录制。</summary>
    Public IsRecording As Boolean = False

    ''' <summary>当前录制文件的完整路径（未在录制时为 Nothing）。</summary>
    Public CurrentFilePath As String = Nothing

    ''' <summary>当前录制已进行的毫秒数。</summary>
    Public CurrentMilliseconds As Long = 0

    '================================== 内部字段 ==================================

    Private Recorder As ScreenRecorder = Nothing
    Private ThreadLock As New Object()

    ''' <summary>
    ''' 默认保存目录：启动器目录下 PCL\Videos。
    ''' </summary>
    Public ReadOnly Property DefaultSaveFolder As String
        Get
            Return Paths.Base & "PCL\Videos\"
        End Get
    End Property

    ''' <summary>
    ''' 获取当前设置的保存目录（若设置项为路径则使用设置项，否则用默认目录）。
    ''' </summary>
    Public ReadOnly Property CurrentSaveFolder As String
        Get
            Dim Path As String = CStr(Settings.Get(Of String)("ToolScreenRecPath"))
            If String.IsNullOrWhiteSpace(Path) Then Return DefaultSaveFolder
            Return Path.TrimEnd("\"c) & "\"
        End Get
    End Property

    ''' <summary>
    ''' 获取屏幕物理分辨率。
    ''' </summary>
    Private Function GetScreenSize() As Size
        Try
            Dim Bounds As Rectangle = Global.System.Windows.Forms.Screen.PrimaryScreen.Bounds
            Return New Size(Bounds.Width, Bounds.Height)
        Catch ex As Exception
            Return New Size(Global.System.Windows.Forms.SystemInformation.VirtualScreen.Width,
                            Global.System.Windows.Forms.SystemInformation.VirtualScreen.Height)
        End Try
    End Function

    ''' <summary>
    ''' 根据清晰度设置获取录制的输出尺寸（宽, 高）。
    ''' 0=1080P 1=720P 2=540P 3=屏幕原生分辨率
    ''' </summary>
    Public Function GetTargetSize() As Size
        Select Case Settings.Get(Of Integer)("ToolScreenRecQuality")
            Case 0
                Return New Size(1920, 1080)
            Case 1
                Return New Size(1280, 720)
            Case 2
                Return New Size(960, 540)
            Case Else
                Return GetScreenSize()
        End Select
    End Function

    ''' <summary>
    ''' 获取当前设置的帧率。
    ''' </summary>
    Public Function GetFps() As Integer
        Return Settings.Get(Of Integer)("ToolScreenRecFps")
    End Function

    ''' <summary>
    ''' 开始录屏。
    ''' </summary>
    Public Function StartRecording() As Boolean
        SyncLock ThreadLock
            If Recorder IsNot Nothing Then Return True   '已在录制
            Dim TargetFolder As String = CurrentSaveFolder
            Try
                DirectoryUtils.Create(TargetFolder)
            Catch ex As Exception
                Hint("无法创建录制保存目录：" & ex.Message, HintType.Red)
                Return False
            End Try
            Dim FileName As String = "MC录制_" & Date.Now.ToString("yyyyMMdd_HHmmss") & ".avi"
            Dim FullPath As String = TargetFolder & FileName
            Try
                Recorder = New ScreenRecorder()
                If Not Recorder.Open(FullPath, GetTargetSize(), GetFps()) Then
                    Recorder = Nothing
                    Hint("录制初始化失败，可能因为系统没有可用的视频压缩器。", HintType.Red)
                    Return False
                End If
                CurrentFilePath = FullPath
                CurrentMilliseconds = 0
                IsRecording = True
                Recorder.Start()
                Hint("开始录屏：" & FileName, HintType.Green)
                Return True
            Catch ex As Exception
                Logger.Error(ex, "开始录屏失败")
                Try
                    If Recorder IsNot Nothing Then Recorder.Dispose()
                Catch
                End Try
                Recorder = Nothing
                CurrentFilePath = Nothing
                IsRecording = False
                Hint("开始录屏失败：" & ex.Message, HintType.Red)
                Return False
            End Try
        End SyncLock
    End Function

    ''' <summary>
    ''' 停止录屏并保存文件。
    ''' </summary>
    Public Function StopRecording() As Boolean
        SyncLock ThreadLock
            If Recorder Is Nothing Then Return True   '未在录制
            Dim FilePath As String = CurrentFilePath
            Try
                Recorder.Finish()
                Recorder.Dispose()
                Hint("录屏已保存：" & FilePath, HintType.Green)
                Return True
            Catch ex As Exception
                Logger.Error(ex, "停止录屏失败")
                Hint("停止录屏失败：" & ex.Message, HintType.Red)
                Return False
            Finally
                Recorder = Nothing
                CurrentFilePath = Nothing
                IsRecording = False
                CurrentMilliseconds = 0
            End Try
        End SyncLock
    End Function

    ''' <summary>
    ''' 切换开始/停止状态。
    ''' </summary>
    Public Function ToggleRecording() As Boolean
        If IsRecording Then
            StopRecording()
        Else
            StartRecording()
        End If
        Return IsRecording
    End Function

    '================================== Minecraft 钩子 ==================================

    ''' <summary>
    ''' 游戏启动时的钩子：根据设置在打开 MC 时自动开始录制。
    ''' </summary>
    Public Sub OnMinecraftStart()
        If Not Settings.Get(Of Boolean)("ToolScreenRecAuto") Then Return
        If IsRecording Then Return
        RunInThread(Sub() StartRecording())
    End Sub

    ''' <summary>
    ''' 游戏退出时的钩子：若正在录制则停止录制。
    ''' </summary>
    Public Sub OnMinecraftStop()
        If Not IsRecording Then Return
        RunInThread(Sub() StopRecording())
    End Sub

    ''' <summary>
    ''' 打开录制保存目录。
    ''' </summary>
    Public Sub OpenSaveFolder()
        Dim Folder As String = CurrentSaveFolder
        Try
            DirectoryUtils.Create(Folder)
            OpenExplorer(Folder)
        Catch ex As Exception
            Hint("打开目录失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    '================================== 录制引擎 ==================================

    ''' <summary>
    ''' 屏幕录制引擎：GDI 抓帧 + MJPEG AVI 写入。
    ''' </summary>
    Public Class ScreenRecorder
        Implements IDisposable

        Private FileStream As IO.FileStream
        Private Writer As BinaryWriter
        Private CaptureThread As Thread
        Private Running As Boolean = False
        Private CaptureWidth As Integer
        Private CaptureHeight As Integer
        Private TargetWidth As Integer
        Private TargetHeight As Integer
        Private Fps As Integer
        Private FrameIntervalTicks As Long
        Private Clock As Stopwatch
        Private LastFrameTicks As Long = 0
        Private Errors As Integer = 0
        Private FrameCount As Long = 0
        Private IndexEntries As New List(Of Byte())
        Private JpegEncoder As ImageCodecInfo
        Private JpegParams As EncoderParameters

        'AVI 头部需要回填的位置
        Private MoviSizePos As Long
        Private HdrlSizePos As Long
        Private RiffSizePos As Long
        Private AvihFramePos As Long
        Private StrhLengthPos As Long

        '================================== 公开接口 ==================================

        ''' <summary>
        ''' 打开录制文件并初始化 AVI 写入。
        ''' </summary>
        Public Function Open(FilePath As String, TargetSize As Size, RecordingFps As Integer) As Boolean
            Try
                Fps = Math.Max(1, Math.Min(60, RecordingFps))
                TargetWidth = Math.Max(320, TargetSize.Width)
                TargetHeight = Math.Max(240, TargetSize.Height)
                Dim Screen As Size = GetScreenSize()
                CaptureWidth = Screen.Width
                CaptureHeight = Screen.Height

                '若目标尺寸超过屏幕尺寸，则回退到屏幕原生分辨率
                If TargetWidth > CaptureWidth Then TargetWidth = CaptureWidth
                If TargetHeight > CaptureHeight Then TargetHeight = CaptureHeight

                FrameIntervalTicks = TimeSpan.TicksPerSecond / Fps

                FileStream = New IO.FileStream(FilePath, IO.FileMode.Create, IO.FileAccess.ReadWrite, IO.FileShare.Read)
                Writer = New BinaryWriter(FileStream, System.Text.Encoding.ASCII)
                JpegEncoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(Function(c) c.FormatID = ImageFormat.Jpeg.Guid)
                If JpegEncoder Is Nothing Then Return False
                JpegParams = New EncoderParameters(1)
                JpegParams.Param(0) = New EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L)

                WriteRiffHeader(TargetWidth, TargetHeight, Fps)
                Clock = Stopwatch.StartNew()
                LastFrameTicks = 0
                Running = False
                Return True
            Catch ex As Exception
                Logger.Error(ex, "初始化屏幕录制失败")
                Return False
            End Try
        End Function

        ''' <summary>
        ''' 启动录制线程。
        ''' </summary>
        Public Sub Start()
            If Running Then Return
            Running = True
            CaptureThread = New Thread(AddressOf CaptureLoop)
            CaptureThread.IsBackground = True
            CaptureThread.Name = "Screen Recorder"
            CaptureThread.Start()
        End Sub

        ''' <summary>
        ''' 停止录制，写出索引并关闭文件。
        ''' </summary>
        Public Sub Finish()
            Running = False
            Try
                If CaptureThread IsNot Nothing Then CaptureThread.Join(1500)
            Catch ex As Exception
                Logger.Warn(ex, "等待录制线程结束超时")
            End Try
            WriteIndexAndClose()
        End Sub

        ''' <summary>
        ''' 抓帧主循环。
        ''' </summary>
        Private Sub CaptureLoop()
            While Running
                Try
                    Dim NowTicks As Long = Clock.ElapsedTicks
                    If NowTicks - LastFrameTicks >= FrameIntervalTicks Then
                        LastFrameTicks = NowTicks
                        CaptureAndWriteFrame(NowTicks)
                    End If
                Catch ex As Exception
                    Errors += 1
                    If Errors > 50 Then
                        Logger.Warn(ex, "屏幕录制抓帧连续出错，自动停止")
                        Running = False
                    End If
                End Try
                Thread.Sleep(4)
            End While
        End Sub

        ''' <summary>
        ''' 捕获一帧屏幕并写入文件。
        ''' </summary>
        Private Sub CaptureAndWriteFrame(TimestampTicks As Long)
            Using Source As New Bitmap(CaptureWidth, CaptureHeight)
                Using G As Graphics = Graphics.FromImage(Source)
                    G.CopyFromScreen(0, 0, 0, 0, New Size(CaptureWidth, CaptureHeight))
                End Using

                Dim JpegBytes As Byte() = Nothing
                If TargetWidth = CaptureWidth AndAlso TargetHeight = CaptureHeight Then
                    JpegBytes = EncodeToJpeg(Source)
                Else
                    Using Scaled As New Bitmap(TargetWidth, TargetHeight)
                        Using G2 As Graphics = Graphics.FromImage(Scaled)
                            G2.InterpolationMode = InterpolationMode.High
                            G2.DrawImage(Source, 0, 0, TargetWidth, TargetHeight)
                        End Using
                        JpegBytes = EncodeToJpeg(Scaled)
                    End Using
                End If

                SyncLock Me
                    If Not Running Then Return
                    WriteFrameChunk(JpegBytes)
                    FrameCount += 1
                    CurrentMilliseconds = TimestampTicks * 1000 / TimeSpan.TicksPerMillisecond
                End SyncLock
            End Using
        End Sub

        ''' <summary>
        ''' 将位图编码为 JPEG 字节。
        ''' </summary>
        Private Function EncodeToJpeg(Bmp As Bitmap) As Byte()
            Using Ms As New MemoryStream()
                Bmp.Save(Ms, JpegEncoder, JpegParams)
                Return Ms.ToArray()
            End Using
        End Function

        ''' <summary>
        ''' 写入一个视频帧块（'00dc' chunk）。
        ''' </summary>
        Private Sub WriteFrameChunk(JpegBytes As Byte())
            'chunk 起始偏移（指向 '00dc' 四个字符）
            Dim ChunkOffset As Integer = CInt(FileStream.Position)

            Writer.Write(ToFourCCBytes("00dc"))
            Writer.Write(CInt(JpegBytes.Length))
            Writer.Write(JpegBytes)

            '若 chunk 数据为奇数长度，补一个填充字节
            If (JpegBytes.Length And 1) = 1 Then Writer.Write(CByte(0))

            '记录索引：ckid + flags(关键帧) + offset + length
            Dim Entry(15) As Byte
            WriteFourCC(Entry, 0, "00dc")
            WriteInt32(Entry, 4, &H10)                          'AVIIF_KEYFRAME
            WriteInt32(Entry, 8, ChunkOffset)
            WriteInt32(Entry, 12, JpegBytes.Length)
            IndexEntries.Add(Entry)
        End Sub

        '================================== AVI 写入 ==================================

        ''' <summary>
        ''' 写入 RIFF AVI 头。
        ''' </summary>
        Private Sub WriteRiffHeader(Width As Integer, Height As Integer, RecordingFps As Integer)
            '===== RIFF AVI =====
            Writer.Write(ToFourCCBytes("RIFF"))
            RiffSizePos = FileStream.Position            '回填：文件总长 - 8
            Writer.Write(CInt(0))
            Writer.Write(ToFourCCBytes("AVI "))

            '===== LIST hdrl =====
            Writer.Write(ToFourCCBytes("LIST"))
            HdrlSizePos = FileStream.Position            '回填：hdrl 内容长度
            Writer.Write(CInt(0))
            Writer.Write(ToFourCCBytes("hdrl"))

            '===== avih 主 AVI 头 =====
            Writer.Write(ToFourCCBytes("avih"))
            Writer.Write(CInt(56))
            Writer.Write(CInt(1000000 / RecordingFps))   'dwMicroSecPerFrame
            Writer.Write(CInt(0))                        'dwMaxBytesPerSec
            Writer.Write(CInt(0))                        'dwPaddingGranularity
            Writer.Write(CInt(&H10))                     'dwFlags: AVIF_HASINDEX
            AvihFramePos = FileStream.Position           '回填：总帧数
            Writer.Write(CInt(0))                        'dwTotalFrames
            Writer.Write(CInt(0))                        'dwInitialFrames
            Writer.Write(CInt(1))                        'dwStreams
            Writer.Write(CInt(Width * Height * 3))       'dwSuggestedBufferSize
            Writer.Write(CInt(Width))                    'dwWidth
            Writer.Write(CInt(Height))                   'dwHeight
            Writer.Write(CInt(0))                        'dwReserved[0]
            Writer.Write(CInt(0))                        'dwReserved[1]
            Writer.Write(CInt(0))                        'dwReserved[2]
            Writer.Write(CInt(0))                        'dwReserved[3]

            '===== LIST strl =====
            Writer.Write(ToFourCCBytes("LIST"))
            Dim StrlSizePos As Long = FileStream.Position
            Writer.Write(CInt(0))
            Writer.Write(ToFourCCBytes("strl"))

            '===== strh 视频流头 =====
            Writer.Write(ToFourCCBytes("strh"))
            Writer.Write(CInt(64))
            Writer.Write(ToFourCCBytes("vids"))          'fccType
            Writer.Write(ToFourCCBytes("MJPG"))          'fccHandler
            Writer.Write(CInt(0))                        'dwFlags
            Writer.Write(CUShort(0))                     'wPriority
            Writer.Write(CUShort(0))                     'wLanguage
            Writer.Write(CInt(0))                        'dwInitialFrames
            Writer.Write(CInt(1))                        'dwScale
            Writer.Write(CInt(RecordingFps))             'dwRate
            Writer.Write(CInt(0))                        'dwStart
            StrhLengthPos = FileStream.Position          '回填：总帧数
            Writer.Write(CInt(0))                        'dwLength
            Writer.Write(CInt(Width * Height * 3))       'dwSuggestedBufferSize
            Writer.Write(CInt(-1))                       'dwQuality
            Writer.Write(CInt(0))                        'dwSampleSize
            'rcFrame（16 字节：left, top, right, bottom）
            Writer.Write(CUShort(0))
            Writer.Write(CUShort(0))
            Writer.Write(CUShort(Width))
            Writer.Write(CUShort(Height))

            '===== strf 视频格式头（BITMAPINFOHEADER，MJPEG） =====
            Writer.Write(ToFourCCBytes("strf"))
            Writer.Write(CInt(40))
            Writer.Write(CInt(Width))                    'biWidth
            Writer.Write(CInt(-Height))                  'biHeight（负值表示自顶向下，与 GDI 抓帧方向一致）
            Writer.Write(CUShort(1))                     'biPlanes
            Writer.Write(CUShort(24))                    'biBitCount
            Writer.Write(ToFourCCBytes("MJPG"))          'biCompression=MJPG
            Writer.Write(CInt(Width * Height * 3))       'biSizeImage
            Writer.Write(CInt(0))                        'biXPelsPerMeter
            Writer.Write(CInt(0))                        'biYPelsPerMeter
            Writer.Write(CInt(0))                        'biClrUsed
            Writer.Write(CInt(0))                        'biClrImportant

            '===== 回填 strl 长度并开始 movi =====
            Dim StrlEnd As Long = FileStream.Position
            Writer.Seek(CInt(StrlSizePos), SeekOrigin.Begin)
            Writer.Write(CInt(StrlEnd - StrlSizePos - 4))
            Writer.Seek(CInt(FileStream.Length), SeekOrigin.Begin)

            Writer.Write(ToFourCCBytes("LIST"))
            MoviSizePos = FileStream.Position            '回填：movi 内容长度
            Writer.Write(CInt(0))
            Writer.Write(ToFourCCBytes("movi"))
        End Sub

        ''' <summary>
        ''' 写出索引并回填头部长度信息。
        ''' </summary>
        Private Sub WriteIndexAndClose()
            Try
                If Writer Is Nothing Then Return
                Dim MovieEnd As Long = FileStream.Position

                '===== 写出 idx1 索引块 =====
                Writer.Write(ToFourCCBytes("idx1"))
                Writer.Write(CInt(IndexEntries.Count * 16))
                For Each Entry In IndexEntries
                    Writer.Write(Entry)
                Next
                Dim FileEnd As Long = FileStream.Position

                '===== 回填头部 =====
                Dim HdrlContentEnd As Long = MoviSizePos - 8   'hdrl 内容直到 movi 的 "LIST" 四个字符前
                Writer.Seek(CInt(MoviSizePos), SeekOrigin.Begin)
                Writer.Write(CInt(MovieEnd - MoviSizePos - 4))
                Writer.Seek(CInt(HdrlSizePos), SeekOrigin.Begin)
                Writer.Write(CInt(HdrlContentEnd - HdrlSizePos - 4))
                Writer.Seek(CInt(RiffSizePos), SeekOrigin.Begin)
                Writer.Write(CInt(FileEnd - RiffSizePos - 4))
                Writer.Seek(CInt(AvihFramePos), SeekOrigin.Begin)
                Writer.Write(CInt(FrameCount))
                Writer.Seek(CInt(StrhLengthPos), SeekOrigin.Begin)
                Writer.Write(CInt(FrameCount))
                FileStream.Position = FileEnd
                Writer.Flush()
            Catch ex As Exception
                Logger.Warn(ex, "写入录制索引时出错")
            Finally
                Close()
            End Try
        End Sub

        ''' <summary>
        ''' 关闭底层流。
        ''' </summary>
        Public Sub Close()
            Try
                If Writer IsNot Nothing Then Writer.Dispose()
            Catch
            End Try
            Try
                If FileStream IsNot Nothing Then FileStream.Dispose()
            Catch
            End Try
            Writer = Nothing
            FileStream = Nothing
        End Sub

        ''' <summary>
        ''' 释放资源。
        ''' </summary>
        Public Sub Dispose() Implements IDisposable.Dispose
            Try
                If Running Then Running = False
                If FileStream IsNot Nothing Then
                    '强制关闭前尝试写出索引，避免损坏文件
                    If FrameCount > 0 Then
                        Try
                            WriteIndexAndClose()
                        Catch
                        End Try
                    Else
                        Close()
                    End If
                End If
            Catch ex As Exception
                Logger.Warn(ex, "释放录屏资源时出错")
            End Try
        End Sub

        '================================== 工具函数 ==================================

        Private Shared Function ToFourCCBytes(Value As String) As Byte()
            Dim R(3) As Byte
            For i = 0 To 3
                R(i) = AscW(Value.Chars(i))
            Next
            Return R
        End Function

        Private Shared Sub WriteFourCC(Buffer As Byte(), OffsetInBytes As Integer, Value As String)
            For i = 0 To 3
                Buffer(OffsetInBytes + i) = AscW(Value.Chars(i))
            Next
        End Sub

        Private Shared Sub WriteInt32(Buffer As Byte(), OffsetInBytes As Integer, Value As Integer)
            Buffer(OffsetInBytes + 0) = CByte(Value And &HFF)
            Buffer(OffsetInBytes + 1) = CByte((Value >> 8) And &HFF)
            Buffer(OffsetInBytes + 2) = CByte((Value >> 16) And &HFF)
            Buffer(OffsetInBytes + 3) = CByte((Value >> 24) And &HFF)
        End Sub
    End Class

End Module