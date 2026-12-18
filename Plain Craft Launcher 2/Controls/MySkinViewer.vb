Imports System.Windows.Media.Media3D

''' <summary>
''' 可旋转的 Minecraft 人物 3D 预览。
''' 支持 Steve / Alex 模型、经典（64x32）与双层（64x64）皮肤纹理，并可叠加披风纹理。
''' </summary>
Public Class MySkinViewer
    Inherits Grid

#Region "公开属性"

    ''' <summary>
    ''' 是否自动旋转，默认开启。
    ''' </summary>
    Public Property IsAutoRotate As Boolean = True

    ''' <summary>
    ''' 自动旋转速度，单位为度每秒。
    ''' </summary>
    Public Property RotateSpeed As Double = 48

    ''' <summary>
    ''' 是否播放走路动画（四肢摆动），默认开启。
    ''' </summary>
    Public Property IsWalking As Boolean = True

    ''' <summary>
    ''' 走路动画速度，数值越大步频越快。
    ''' </summary>
    Public Property WalkSpeed As Double = 3.2

    ''' <summary>
    ''' 相机视野的留白倍数。1 表示人物刚好占满控件高度，放大预览时可以调大留出边距。
    ''' </summary>
    Public Property CameraFitPadding As Double = 1

#End Region

#Region "初始化"

    Private ReadOnly Viewport As New Viewport3D
    Private ReadOnly ModelVisual As New ModelVisual3D
    Private ReadOnly Rotation As New AxisAngleRotation3D(New Vector3D(0, 1, 0), 25)
    Private ReadOnly Transform As New RotateTransform3D(Rotation)
    '走路时四肢各自绕肩、髋枢轴摆动，身体同时轻微上下起伏
    Private ReadOnly BobTransform As New TranslateTransform3D(0, 0, 0)
    Private ReadOnly GroupTransform As New Transform3DGroup
    Private ArmRightAngle As AxisAngleRotation3D = Nothing
    Private ArmLeftAngle As AxisAngleRotation3D = Nothing
    Private LegRightAngle As AxisAngleRotation3D = Nothing
    Private LegLeftAngle As AxisAngleRotation3D = Nothing
    '披风绕肩线向后掀起，形成半飘起的状态
    Private CapeAngle As AxisAngleRotation3D = Nothing
    Private WalkPhase As Double = 0
    Private ReadOnly Timer As New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 0, 33)}
    Private ReadOnly Clock As New Stopwatch

    Private Angle As Double = 25
    Private LastTick As Long = 0
    Private IsDragging As Boolean = False
    Private DragStartX As Double = 0
    Private DragStartAngle As Double = 0
    Private PauseRotateUntil As Long = 0
    Private LoadToken As Integer = 0

    Public Sub New()
        Background = Brushes.Transparent
        ClipToBounds = True
        Cursor = Cursors.Hand
        '模型纵向范围是 -16 到 16，中心在 y=0；用正交相机避免透视收缩，
        '否则旋转到侧面时贴边面会退化成一条细线（抗锯齿把背景色混进来）
        Viewport.Camera = New OrthographicCamera(New Point3D(0, 0, 130), New Vector3D(0, 0, -130),
                                                 New Vector3D(0, 1, 0), 38.857)
        '预览需要接近游戏内的均匀亮度，因此环境光占主要比重，方向光只用来交代立体感
        Dim Lights As New Model3DGroup
        Lights.Children.Add(New AmbientLight(Color.FromRgb(172, 172, 172)))
        Lights.Children.Add(New DirectionalLight(Color.FromRgb(84, 84, 84), New Vector3D(-0.45, -0.55, -0.7)))
        Viewport.Children.Add(New ModelVisual3D With {.Content = Lights})
        Viewport.Children.Add(ModelVisual)
        Children.Add(Viewport)
        '自转与走路起伏叠加在整体变换上
        GroupTransform.Children.Add(Transform)
        GroupTransform.Children.Add(BobTransform)
        AddHandler Timer.Tick, AddressOf Viewer_Tick
    End Sub

    Private Sub Viewer_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        StartRotate()
    End Sub

    Private Sub Viewer_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        Timer.Stop()
        Clock.Stop()
    End Sub

    '页面切换只改变 Visibility 而不会重新触发 Loaded，因此还要在可见性变化时启停计时器
    Private Sub Viewer_IsVisibleChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsVisibleChanged
        If IsVisible Then
            StartRotate()
            '控件从隐藏变为可见时尺寸可能刚被重新布局，需要按最新尺寸重算相机视野
            UpdateCameraFit()
        Else
            Timer.Stop()
        End If
    End Sub

    Private Sub StartRotate()
        If Not Clock.IsRunning Then Clock.Restart()
        LastTick = 0
        Timer.Start()
    End Sub

    '正交相机的 Width 表示横向视野，纵向视野由控件宽高比推导；
    '按纵向始终容纳 34 个单位来换算，保证人物在任意尺寸的控件里都能填满且不被裁切
    Private Sub Viewer_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles Me.SizeChanged
        UpdateCameraFit()
    End Sub

    Private Sub UpdateCameraFit()
        If ActualWidth <= 0 OrElse ActualHeight <= 0 Then Return
        Dim CamWidth As Double = Math.Max(19.0, 34.0 * ActualWidth / ActualHeight) * CameraFitPadding
        DirectCast(Viewport.Camera, OrthographicCamera).Width = CamWidth
    End Sub

    ''' <summary>
    ''' 按当前控件尺寸重算相机视野。控件由隐藏变为显示、布局刚刚稳定时可以手动调用一次。
    ''' </summary>
    Public Sub FitCamera()
        UpdateCameraFit()
    End Sub

#End Region

#Region "公开方法"

    ''' <summary>
    ''' 显示人物模型。
    ''' SkinSource 与 CapeSource 可以是本地文件路径，也可以是 http 网络地址；CapeSource 留空表示不显示披风。
    ''' </summary>
    Public Sub ShowSkin(SkinSource As String, Optional CapeSource As String = "", Optional IsSlim As Boolean = False)
        LoadToken += 1
        Dim Token As Integer = LoadToken
        If String.IsNullOrWhiteSpace(SkinSource) Then
            ModelVisual.Content = Nothing
            Return
        End If
        RunInNewThread(
            Sub()
                Dim Skin As BitmapSource = Nothing
                Dim Cape As BitmapSource = Nothing
                Try
                    Skin = LoadTexture(SkinSource)
                    If Not String.IsNullOrWhiteSpace(CapeSource) Then Cape = LoadTexture(CapeSource)
                Catch ex As Exception
                    Logger.Warn(ex, $"加载 3D 皮肤纹理失败（{SkinSource}）")
                End Try
                RunInUi(
                    Sub()
                        If Token <> LoadToken Then Return '已有更新的请求，放弃本次结果
                        If Skin Is Nothing Then
                            ModelVisual.Content = Nothing
                        Else
                            BuildScene(Skin, Cape, IsSlim)
                        End If
                    End Sub)
            End Sub, "SkinViewer Loader " & GetUuid() & "#", ThreadPriority.BelowNormal)
    End Sub

    ''' <summary>
    ''' 清空当前显示的人物。
    ''' </summary>
    Public Sub Clear()
        LoadToken += 1
        ModelVisual.Content = Nothing
    End Sub

#End Region

#Region "旋转与交互"

    Private Sub Viewer_Tick(sender As Object, e As EventArgs)
        Dim Now As Long = Clock.ElapsedMilliseconds
        Dim Delta As Double = (Now - LastTick) / 1000.0
        LastTick = Now
        If Not IsVisible OrElse IsDragging Then Return
        If Delta <= 0 OrElse Delta > 1 Then Delta = 0.033
        '自转在拖动结束后会短暂停顿，走路动作则持续播放，避免看起来卡住
        If IsAutoRotate AndAlso Now >= PauseRotateUntil Then
            Angle = (Angle + Delta * RotateSpeed) Mod 360
            Rotation.Angle = Angle
        End If
        If IsWalking Then
            WalkPhase += Delta * WalkSpeed
            UpdateWalkPose()
        End If
    End Sub

    ''' <summary>
    ''' 按当前相位计算四肢摆动角度：手臂与腿反相，接近原版的走路姿势。
    ''' 摆幅刻意收小（手臂 24°、腿 18°），既保留走路感，又不会让手臂扫进披风与身体。
    ''' </summary>
    Private Sub UpdateWalkPose()
        If ArmRightAngle Is Nothing Then Return
        Dim S As Double = Math.Sin(WalkPhase)
        Dim ArmSwing As Double = 24 * S
        Dim LegSwing As Double = -18 * S
        ArmRightAngle.Angle = ArmSwing
        ArmLeftAngle.Angle = -ArmSwing
        LegRightAngle.Angle = LegSwing
        LegLeftAngle.Angle = -LegSwing
        '每迈一步身体起伏一次，幅度很小，只用来交代走路的节奏感
        BobTransform.OffsetY = Math.Abs(Math.Sin(WalkPhase * 2)) * 0.22
        '披风保持半飘起，随步伐做小幅摆动，看起来像被行进的风托起
        If CapeAngle IsNot Nothing Then CapeAngle.Angle = 26 + 3 * Math.Sin(WalkPhase * 2)
    End Sub

    Private Sub Viewer_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonDown
        If ModelVisual.Content Is Nothing Then Return
        IsDragging = True
        DragStartX = e.GetPosition(Me).X
        DragStartAngle = Angle
        CaptureMouse()
        e.Handled = True
    End Sub

    Private Sub Viewer_MouseMove(sender As Object, e As MouseEventArgs) Handles Me.MouseMove
        If Not IsDragging Then Return
        Angle = (DragStartAngle + (e.GetPosition(Me).X - DragStartX) * 0.55) Mod 360
        Rotation.Angle = Angle
    End Sub

    Private Sub Viewer_MouseUp(sender As Object, e As MouseEventArgs) Handles Me.MouseLeftButtonUp, Me.LostMouseCapture
        If Not IsDragging Then Return
        IsDragging = False
        ReleaseMouseCapture()
        PauseRotateUntil = Clock.ElapsedMilliseconds + 2200
    End Sub

#End Region

#Region "纹理"

    ''' <summary>
    ''' 加载纹理。网络地址会自动缓存到本地，避免重复下载。
    ''' </summary>
    Private Shared Function LoadTexture(Source As String) As BitmapSource
        Dim LocalPath As String = Source
        Dim IsRemote As Boolean = Source.StartsWithF("http")
        If IsRemote Then
            Dim Folder As String = PathTemp & "Wardrobe3D\"
            If Not Directory.Exists(Folder) Then Directory.CreateDirectory(Folder)
            LocalPath = Folder & Source.GetStableHashCode() & ".png"
            If Not FileUtils.Exists(LocalPath) Then NetDownloadByClient(Source, LocalPath, SimulateBrowserHeaders:=True)
        End If
        Try
            Dim Bitmap As New BitmapImage
            Bitmap.BeginInit()
            Bitmap.CacheOption = BitmapCacheOption.OnLoad
            Bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache
            Bitmap.UriSource = New Uri(LocalPath, UriKind.Absolute)
            Bitmap.EndInit()
            Bitmap.Freeze()
            Return Bitmap
        Catch
            If IsRemote Then FileUtils.Delete(LocalPath) '缓存可能损坏或不是图片，删掉以便下次重新下载
            Throw
        End Try
    End Function

    ''' <summary>
    ''' 生成材质。先把纹理按最近邻放大，避免像素风格的皮肤被模糊。
    ''' </summary>
    Private Shared Function CreateMaterial(Source As BitmapSource) As DiffuseMaterial
        '放大倍数只要保证纹理像素密度高于屏幕显示尺寸即可；倍数越大占用的显存与拷贝开销越大，
        '因此 64 像素的皮肤放大 4 倍，高清纹理只做少量放大
        Dim Factor As Integer = 4
        If Source.PixelWidth >= 256 Then
            Factor = 1
        ElseIf Source.PixelWidth >= 128 Then
            Factor = 2
        End If
        'Viewbox 用相对单位表示取整张图片；Viewport 必须用绝对单位（0,0,1,1），
        '这样纹理坐标 0~1 才与整张图片一一对应。若 Viewport 用相对单位，WPF 会把整张图片
        '拉伸到网格纹理坐标的包围盒上，导致每个面采样的区域偏移，脸部与后脑显示成空白。
        Dim Brush As New ImageBrush(UpscaleNearest(Source, Factor)) With {
            .ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
            .Viewbox = New Rect(0, 0, 1, 1),
            .ViewportUnits = BrushMappingMode.Absolute,
            .Viewport = New Rect(0, 0, 1, 1),
            .Stretch = Stretch.Fill,
            .TileMode = TileMode.None
        }
        RenderOptions.SetBitmapScalingMode(Brush, BitmapScalingMode.NearestNeighbor)
        Return New DiffuseMaterial(Brush)
    End Function

    ''' <summary>
    ''' 使用最近邻插值放大位图，保留像素边缘与透明通道。
    ''' RenderTargetBitmap 会忽略 NearestNeighbor 设置，因此这里直接逐像素复制。
    ''' 同时按原版游戏的规则把透明通道二值化，否则半透明边缘像素会被渲染成一条淡色细线。
    ''' </summary>
    Private Shared Function UpscaleNearest(Source As BitmapSource, Factor As Integer) As BitmapSource
        If Factor < 1 Then Factor = 1
        Dim Src As BitmapSource = Source
        If Src.Format <> PixelFormats.Bgra32 AndAlso Src.Format <> PixelFormats.Pbgra32 Then
            Src = New FormatConvertedBitmap(Source, PixelFormats.Bgra32, Nothing, 0)
        End If
        Dim SrcW As Integer = Src.PixelWidth, SrcH As Integer = Src.PixelHeight
        Dim SrcStride As Integer = SrcW * 4
        Dim SrcPixels(SrcStride * SrcH - 1) As Byte
        Src.CopyPixels(SrcPixels, SrcStride, 0)
        Dim DstW As Integer = SrcW * Factor, DstH As Integer = SrcH * Factor
        Dim DstStride As Integer = DstW * 4
        Dim DstPixels(DstStride * DstH - 1) As Byte
        For Y As Integer = 0 To SrcH - 1
            Dim SrcRow As Integer = Y * SrcStride
            For X As Integer = 0 To SrcW - 1
                Dim SrcIndex As Integer = SrcRow + X * 4
                Dim B As Byte = SrcPixels(SrcIndex)
                Dim G As Byte = SrcPixels(SrcIndex + 1)
                Dim R As Byte = SrcPixels(SrcIndex + 2)
                Dim A As Byte = SrcPixels(SrcIndex + 3)
                If A < 128 Then
                    B = 0
                    G = 0
                    R = 0
                    A = 0
                Else
                    A = 255
                End If
                For Dy As Integer = 0 To Factor - 1
                    Dim DstRow As Integer = (Y * Factor + Dy) * DstStride + X * Factor * 4
                    For Dx As Integer = 0 To Factor - 1
                        Dim DstIndex As Integer = DstRow + Dx * 4
                        DstPixels(DstIndex) = B
                        DstPixels(DstIndex + 1) = G
                        DstPixels(DstIndex + 2) = R
                        DstPixels(DstIndex + 3) = A
                    Next
                Next
            Next
        Next
        Dim Target As New WriteableBitmap(DstW, DstH, 96, 96, PixelFormats.Bgra32, Nothing)
        Target.WritePixels(New Int32Rect(0, 0, DstW, DstH), DstPixels, DstStride, 0)
        Target.Freeze()
        Return Target
    End Function

#End Region

#Region "模型构建"

    ''' <summary>
    ''' 一个长方体的六个面各自使用的纹理区域。
    ''' </summary>
    Private Class FaceRects
        Public Top As Rect
        Public Bottom As Rect
        Public Front As Rect
        Public Back As Rect
        Public Left As Rect
        Public Right As Rect
    End Class

    ''' <summary>
    ''' 按纹理坐标读取皮肤像素的不透明度，用来剔除外层皮肤与披风中的透明像素。
    ''' 与原版一致：Alpha 大于等于 128 视为不透明，其余直接丢弃。
    ''' </summary>
    Private Class TexelSampler
        Private ReadOnly Width As Integer
        Private ReadOnly Height As Integer
        Private ReadOnly Pixels() As Byte

        Public Sub New(Source As BitmapSource)
            Dim Src As BitmapSource = Source
            If Src.Format <> PixelFormats.Bgra32 AndAlso Src.Format <> PixelFormats.Pbgra32 Then
                Src = New FormatConvertedBitmap(Source, PixelFormats.Bgra32, Nothing, 0)
            End If
            Width = Src.PixelWidth
            Height = Src.PixelHeight
            Pixels = New Byte(Width * Height * 4 - 1) {}
            Src.CopyPixels(Pixels, Width * 4, 0)
        End Sub

        Public Function IsOpaqueAt(U As Double, V As Double) As Boolean
            Dim X As Integer = CInt(Math.Floor(U * Width))
            Dim Y As Integer = CInt(Math.Floor(V * Height))
            If X < 0 OrElse Y < 0 OrElse X >= Width OrElse Y >= Height Then Return False
            Return Pixels((Y * Width + X) * 4 + 3) >= 128
        End Function
    End Class

    ''' <summary>
    ''' 组装完整场景。
    ''' </summary>
    Private Sub BuildScene(Skin As BitmapSource, Cape As BitmapSource, IsSlim As Boolean)
        Dim IsLegacy As Boolean = Skin.PixelHeight / Skin.PixelWidth < 1 '64x32 或 128x64 的经典皮肤
        Dim SkinMaterial As DiffuseMaterial = CreateMaterial(Skin)
        Dim SkinSampler As New TexelSampler(Skin)
        Dim TexW As Double = 64
        Dim TexH As Double = If(IsLegacy, 32, 64)
        '四肢各自绕肩、髋枢轴摆动。手臂内侧紧贴身体，枢轴横向位置随手臂宽度变化
        Dim ArmWidth As Double = If(IsSlim, 3, 4)
        Dim ArmX As Double = 4 + ArmWidth / 2
        ArmRightAngle = New AxisAngleRotation3D(New Vector3D(1, 0, 0), 0)
        ArmLeftAngle = New AxisAngleRotation3D(New Vector3D(1, 0, 0), 0)
        LegRightAngle = New AxisAngleRotation3D(New Vector3D(1, 0, 0), 0)
        LegLeftAngle = New AxisAngleRotation3D(New Vector3D(1, 0, 0), 0)
        Dim Group As New Model3DGroup
        Dim HeadBody As New MeshGeometry3D
        Dim ArmR As New MeshGeometry3D
        Dim ArmL As New MeshGeometry3D
        Dim LegR As New MeshGeometry3D
        Dim LegL As New MeshGeometry3D
        '内层皮肤完全不透明，直接铺满每个面
        BuildPlayer(HeadBody, ArmR, ArmL, LegR, LegL, TexW, TexH, IsSlim, IsLegacy, False, Nothing)
        '外层（帽子、外套、袖口、裤腿）逐像素生成，只保留不透明像素。
        '原版就是把外层当作“贴片”来画的：透明像素不产生任何几何体，
        '因此不再需要单独的分层视口，也就不存在“外层盖在披风或身体前面”的穿模
        If Not IsLegacy Then
            BuildPlayer(HeadBody, ArmR, ArmL, LegR, LegL, TexW, TexH, IsSlim, False, True, SkinSampler)
        End If
        Group.Children.Add(New GeometryModel3D(HeadBody, SkinMaterial))
        Group.Children.Add(BuildLimb(ArmR, SkinMaterial, ArmRightAngle, ArmX, 8))
        Group.Children.Add(BuildLimb(ArmL, SkinMaterial, ArmLeftAngle, -ArmX, 8))
        Group.Children.Add(BuildLimb(LegR, SkinMaterial, LegRightAngle, 2, -4))
        Group.Children.Add(BuildLimb(LegL, SkinMaterial, LegLeftAngle, -2, -4))
        '披风与身体在同一个视口里，靠深度缓冲正确遮挡；透明像素同样直接剔除
        If Cape IsNot Nothing Then
            Dim CapeMesh As New MeshGeometry3D
            BuildCape(CapeMesh, Cape.PixelWidth, Cape.PixelHeight, New TexelSampler(Cape))
            '披风单独成组，绕肩线（y=8）向后掀起；枢轴在顶部，只有下摆飘起
            CapeAngle = New AxisAngleRotation3D(New Vector3D(1, 0, 0), 0)
            Dim CapeGroup As New Model3DGroup
            CapeGroup.Children.Add(New GeometryModel3D(CapeMesh, CreateMaterial(Cape)))
            CapeGroup.Transform = New RotateTransform3D(CapeAngle, New Point3D(0, 8, 0))
            Group.Children.Add(CapeGroup)
        Else
            CapeAngle = Nothing
        End If
        Group.Transform = GroupTransform
        ModelVisual.Content = Group
        UpdateWalkPose()
    End Sub

    ''' <summary>
    ''' 把一块肢体网格包成独立可旋转的组，枢轴位于肩或髋的位置。
    ''' </summary>
    Private Shared Function BuildLimb(Mesh As MeshGeometry3D, Material As DiffuseMaterial,
                                      Angle As AxisAngleRotation3D, PivotX As Double, PivotY As Double) As Model3DGroup
        Dim Group As New Model3DGroup
        Group.Children.Add(New GeometryModel3D(Mesh, Material))
        Group.Transform = New RotateTransform3D(Angle, New Point3D(PivotX, PivotY, 0))
        Return Group
    End Function

    ''' <summary>
    ''' 构建人物的身体、四肢与（可选）外层覆盖。各部位分别写入独立的网格，便于单独摆动。
    ''' 传入 Sampler 时按像素生成外层贴片，透明像素会被剔除。
    ''' </summary>
    Private Shared Sub BuildPlayer(HeadBody As MeshGeometry3D, ArmR As MeshGeometry3D, ArmL As MeshGeometry3D,
                                   LegR As MeshGeometry3D, LegL As MeshGeometry3D,
                                   TexW As Double, TexH As Double,
                                   IsSlim As Boolean, IsLegacy As Boolean, IsOverlay As Boolean,
                                   Sampler As TexelSampler)
        Dim ArmWidth As Double = If(IsSlim, 3, 4)
        '外层膨胀量与游戏内保持一致：头部每侧 +0.5，身体与四肢每侧 +0.25
        Dim GrowHead As Double = If(IsOverlay, 0.5, 0)
        Dim GrowBody As Double = If(IsOverlay, 0.25, 0)
        Dim GrowLimb As Double = If(IsOverlay, 0.25, 0)
        '头部
        If HeadBody IsNot Nothing Then
            AddBox(HeadBody, 0, 12, 0, 8 + GrowHead * 2, 8 + GrowHead * 2, 8 + GrowHead * 2,
                   HeadRects(If(IsOverlay, 32, 0), 0), TexW, TexH, False, Sampler)
            '身体
            AddBox(HeadBody, 0, 2, 0, 8 + GrowBody * 2, 12 + GrowBody * 2, 4 + GrowBody * 2,
                   BodyRects(16, If(IsOverlay, 32, 16)), TexW, TexH, False, Sampler)
        End If
        '右臂
        Dim ArmX As Double = 4 + ArmWidth / 2
        AddBox(ArmR, ArmX, 2, 0, ArmWidth + GrowLimb * 2, 12 + GrowLimb * 2, 4 + GrowLimb * 2,
               LimbRects(40, If(IsOverlay, 32, 16), ArmWidth), TexW, TexH, False, Sampler)
        '左臂（经典皮肤复用右臂纹理并镜像）
        Dim LeftArmRects As FaceRects = If(IsLegacy, LimbRects(40, 16, ArmWidth), LimbRects(If(IsOverlay, 48, 32), 48, ArmWidth))
        AddBox(ArmL, -ArmX, 2, 0, ArmWidth + GrowLimb * 2, 12 + GrowLimb * 2, 4 + GrowLimb * 2,
               LeftArmRects, TexW, TexH, IsLegacy, Sampler)
        '右腿
        AddBox(LegR, 2, -10, 0, 4 + GrowLimb * 2, 12 + GrowLimb * 2, 4 + GrowLimb * 2,
               LimbRects(0, If(IsOverlay, 32, 16), 4), TexW, TexH, False, Sampler)
        '左腿（经典皮肤复用右腿纹理并镜像）
        Dim LeftLegRects As FaceRects = If(IsLegacy, LimbRects(0, 16, 4), LimbRects(If(IsOverlay, 0, 16), 48, 4))
        AddBox(LegL, -2, -10, 0, 4 + GrowLimb * 2, 12 + GrowLimb * 2, 4 + GrowLimb * 2,
               LeftLegRects, TexW, TexH, IsLegacy, Sampler)
    End Sub

    ''' <summary>
    ''' 构建披风：挂在肩后，尺寸 10x16x1。透明像素会被剔除，因此镂空披风也能正确显示。
    ''' </summary>
    Private Shared Sub BuildCape(Mesh As MeshGeometry3D, PixelWidth As Double, PixelHeight As Double,
                                 Optional Sampler As TexelSampler = Nothing)
        Dim IsOld As Boolean = PixelWidth < 64 '22x17 的旧版披风纹理
        Dim TexW As Double = If(IsOld, 22, 64)
        Dim TexH As Double = If(IsOld, 17, 32)
        Dim Rects As FaceRects
        If IsOld Then '旧版纹理只有正反两面
            Rects = New FaceRects With {
                .Front = New Rect(12, 1, 10, 16),
                .Back = New Rect(0, 1, 10, 16)
            }
        Else
            Rects = New FaceRects With {
                .Top = New Rect(1, 0, 10, 1),
                .Bottom = New Rect(11, 0, 10, 1),
                .Right = New Rect(11, 1, 1, 16),
                .Front = New Rect(12, 1, 10, 16),
                .Left = New Rect(0, 1, 1, 16),
                .Back = New Rect(1, 1, 10, 16)
            }
        End If
        AddBox(Mesh, 0, 0, -3.5, 10, 16, 1, Rects, TexW, TexH, False, Sampler)
    End Sub

    Private Shared Function HeadRects(Ox As Double, Oy As Double) As FaceRects
        Return New FaceRects With {
            .Top = New Rect(Ox + 8, Oy, 8, 8),
            .Bottom = New Rect(Ox + 16, Oy, 8, 8),
            .Right = New Rect(Ox, Oy + 8, 8, 8),
            .Front = New Rect(Ox + 8, Oy + 8, 8, 8),
            .Left = New Rect(Ox + 16, Oy + 8, 8, 8),
            .Back = New Rect(Ox + 24, Oy + 8, 8, 8)
        }
    End Function

    Private Shared Function BodyRects(Ox As Double, Oy As Double) As FaceRects
        Return New FaceRects With {
            .Top = New Rect(Ox + 4, Oy, 8, 4),
            .Bottom = New Rect(Ox + 12, Oy, 8, 4),
            .Right = New Rect(Ox, Oy + 4, 4, 12),
            .Front = New Rect(Ox + 4, Oy + 4, 8, 12),
            .Left = New Rect(Ox + 12, Oy + 4, 4, 12),
            .Back = New Rect(Ox + 16, Oy + 4, 8, 12)
        }
    End Function

    ''' <summary>
    ''' 手臂与腿的纹理区域，Width 为肢体宽度（Steve 为 4，Alex 为 3，腿固定为 4）。
    ''' </summary>
    Private Shared Function LimbRects(Ox As Double, Oy As Double, Width As Double) As FaceRects
        Return New FaceRects With {
            .Top = New Rect(Ox + 4, Oy, Width, 4),
            .Bottom = New Rect(Ox + 4 + Width, Oy, Width, 4),
            .Right = New Rect(Ox, Oy + 4, 4, 12),
            .Front = New Rect(Ox + 4, Oy + 4, Width, 12),
            .Left = New Rect(Ox + 4 + Width, Oy + 4, 4, 12),
            .Back = New Rect(Ox + 4 + Width * 2, Oy + 4, Width, 12)
        }
    End Function

    ''' <summary>
    ''' 加入一个长方体，六个面分别使用对应的纹理区域。
    ''' 传入 Sampler 时按像素拆分，只保留不透明像素（用于双层皮肤的外层）。
    ''' </summary>
    Private Shared Sub AddBox(Mesh As MeshGeometry3D, Cx As Double, Cy As Double, Cz As Double,
                              Bw As Double, Bh As Double, Bd As Double,
                              Rects As FaceRects, TexW As Double, TexH As Double,
                              Flip As Boolean, Sampler As TexelSampler)
        Dim Hx As Double = Bw / 2, Hy As Double = Bh / 2, Hz As Double = Bd / 2
        '前（+Z）
        AddFaceRect(Mesh, New Point3D(Cx - Hx, Cy + Hy, Cz + Hz), New Point3D(Cx + Hx, Cy + Hy, Cz + Hz),
                    New Point3D(Cx + Hx, Cy - Hy, Cz + Hz), New Point3D(Cx - Hx, Cy - Hy, Cz + Hz),
                    Rects.Front, TexW, TexH, Flip, New Vector3D(0, 0, 1), Sampler)
        '后（-Z）
        AddFaceRect(Mesh, New Point3D(Cx + Hx, Cy + Hy, Cz - Hz), New Point3D(Cx - Hx, Cy + Hy, Cz - Hz),
                    New Point3D(Cx - Hx, Cy - Hy, Cz - Hz), New Point3D(Cx + Hx, Cy - Hy, Cz - Hz),
                    Rects.Back, TexW, TexH, Flip, New Vector3D(0, 0, -1), Sampler)
        '右（+X）
        AddFaceRect(Mesh, New Point3D(Cx + Hx, Cy + Hy, Cz + Hz), New Point3D(Cx + Hx, Cy + Hy, Cz - Hz),
                    New Point3D(Cx + Hx, Cy - Hy, Cz - Hz), New Point3D(Cx + Hx, Cy - Hy, Cz + Hz),
                    Rects.Right, TexW, TexH, Flip, New Vector3D(1, 0, 0), Sampler)
        '左（-X）
        AddFaceRect(Mesh, New Point3D(Cx - Hx, Cy + Hy, Cz - Hz), New Point3D(Cx - Hx, Cy + Hy, Cz + Hz),
                    New Point3D(Cx - Hx, Cy - Hy, Cz + Hz), New Point3D(Cx - Hx, Cy - Hy, Cz - Hz),
                    Rects.Left, TexW, TexH, Flip, New Vector3D(-1, 0, 0), Sampler)
        '上（+Y）
        AddFaceRect(Mesh, New Point3D(Cx - Hx, Cy + Hy, Cz - Hz), New Point3D(Cx + Hx, Cy + Hy, Cz - Hz),
                    New Point3D(Cx + Hx, Cy + Hy, Cz + Hz), New Point3D(Cx - Hx, Cy + Hy, Cz + Hz),
                    Rects.Top, TexW, TexH, Flip, New Vector3D(0, 1, 0), Sampler)
        '下（-Y）
        AddFaceRect(Mesh, New Point3D(Cx - Hx, Cy - Hy, Cz + Hz), New Point3D(Cx + Hx, Cy - Hy, Cz + Hz),
                    New Point3D(Cx + Hx, Cy - Hy, Cz - Hz), New Point3D(Cx - Hx, Cy - Hy, Cz - Hz),
                    Rects.Bottom, TexW, TexH, Flip, New Vector3D(0, -1, 0), Sampler)
    End Sub

    ''' <summary>
    ''' 加入一个面：不传 Sampler 时整块铺满纹理区域，传入时按像素拆成小方块并剔除透明像素。
    ''' </summary>
    Private Shared Sub AddFaceRect(Mesh As MeshGeometry3D, P0 As Point3D, P1 As Point3D, P2 As Point3D, P3 As Point3D,
                                   R As Rect, TexW As Double, TexH As Double, Flip As Boolean, Outward As Vector3D,
                                   Sampler As TexelSampler)
        If R.IsEmpty OrElse R.Width <= 0 OrElse R.Height <= 0 Then Return
        '纹理坐标落在区域边界上时，采样会取到相邻区域的第一列像素（如脸部底边取到身体顶面的深色），
        '表现为每个面边缘出现一条错色细线；向内缩一点点即可让采样落在本区域的像素内。
        Dim InsetU As Double = 0.02 / TexW
        Dim InsetV As Double = 0.02 / TexH
        If Sampler Is Nothing Then
            Dim U0 As Double = R.X / TexW + InsetU, V0 As Double = R.Y / TexH + InsetV
            Dim U1 As Double = (R.X + R.Width) / TexW - InsetU, V1 As Double = (R.Y + R.Height) / TexH - InsetV
            If Flip Then
                Dim Temp As Double = U0
                U0 = U1
                U1 = Temp
            End If
            AddQuad(Mesh, P0, P1, P2, P3, U0, V0, U1, V1, Outward)
            Return
        End If
        '逐像素生成：透明像素不产生任何几何体，既不会挡住后面的模型，也不需要分层渲染
        Dim W As Integer = CInt(R.Width), H As Integer = CInt(R.Height)
        Dim E1 As Vector3D = P1 - P0, E2 As Vector3D = P3 - P0
        For J As Integer = 0 To H - 1
            For I As Integer = 0 To W - 1
                If Not Sampler.IsOpaqueAt((R.X + I + 0.5) / TexW, (R.Y + J + 0.5) / TexH) Then Continue For
                '镜像（经典皮肤的左侧肢体）时，同一块几何面对应的是反序的纹理列
                Dim UA As Double = If(Flip, 1 - (I + 1) / W, I / W)
                Dim UB As Double = If(Flip, 1 - I / W, (I + 1) / W)
                Dim VA As Double = J / H, VB As Double = (J + 1) / H
                Dim Q0 As Point3D = P0 + E1 * UA + E2 * VA
                Dim Q1 As Point3D = P0 + E1 * UB + E2 * VA
                Dim Q2 As Point3D = P0 + E1 * UB + E2 * VB
                Dim Q3 As Point3D = P0 + E1 * UA + E2 * VB
                Dim TU0 As Double = (R.X + I) / TexW + InsetU, TU1 As Double = (R.X + I + 1) / TexW - InsetU
                Dim TV0 As Double = (R.Y + J) / TexH + InsetV, TV1 As Double = (R.Y + J + 1) / TexH - InsetV
                AddQuad(Mesh, Q0, Q1, Q2, Q3, TU0, TV0, TU1, TV1, Outward)
            Next
        Next
    End Sub

    ''' <summary>
    ''' 加入一个四边形面，纹理坐标 (U0,V0) 对应 P0，顶点顺序按外法线方向自动修正。
    ''' </summary>
    Private Shared Sub AddQuad(Mesh As MeshGeometry3D, P0 As Point3D, P1 As Point3D, P2 As Point3D, P3 As Point3D,
                               U0 As Double, V0 As Double, U1 As Double, V1 As Double, Outward As Vector3D)
        Dim Normal As Vector3D = Vector3D.CrossProduct(P1 - P0, P3 - P0)
        Dim Flipped As Boolean = False
        If Normal.X * Outward.X + Normal.Y * Outward.Y + Normal.Z * Outward.Z < 0 Then '保证面朝向相机时可见
            Dim TempPoint As Point3D = P1
            P1 = P3
            P3 = TempPoint
            Flipped = True
        End If
        '相邻的面共用棱边时，抗锯齿会在接缝处混入背景色，看起来像一条辅助线。
        '把每个面沿自身平面向外扩一点点，让相邻面在棱边处轻微重叠，接缝就不再透出背景。
        Dim Pad As Double = 0.04
        Dim Center As New Point3D((P0.X + P1.X + P2.X + P3.X) / 4,
                                  (P0.Y + P1.Y + P2.Y + P3.Y) / 4,
                                  (P0.Z + P1.Z + P2.Z + P3.Z) / 4)
        P0 = OutsetPoint(P0, Center, Pad)
        P1 = OutsetPoint(P1, Center, Pad)
        P2 = OutsetPoint(P2, Center, Pad)
        P3 = OutsetPoint(P3, Center, Pad)
        Dim Start As Integer = Mesh.Positions.Count
        Mesh.Positions.Add(P0)
        Mesh.Positions.Add(P1)
        Mesh.Positions.Add(P2)
        Mesh.Positions.Add(P3)
        '纹理坐标必须与顶点顺序一一对应，交换顶点后要同步调整坐标顺序，否则整张贴图会被旋转 90 度
        If Flipped Then
            Mesh.TextureCoordinates.Add(New Point(U0, V0))
            Mesh.TextureCoordinates.Add(New Point(U0, V1))
            Mesh.TextureCoordinates.Add(New Point(U1, V1))
            Mesh.TextureCoordinates.Add(New Point(U1, V0))
        Else
            Mesh.TextureCoordinates.Add(New Point(U0, V0))
            Mesh.TextureCoordinates.Add(New Point(U1, V0))
            Mesh.TextureCoordinates.Add(New Point(U1, V1))
            Mesh.TextureCoordinates.Add(New Point(U0, V1))
        End If
        Mesh.TriangleIndices.Add(Start)
        Mesh.TriangleIndices.Add(Start + 1)
        Mesh.TriangleIndices.Add(Start + 2)
        Mesh.TriangleIndices.Add(Start)
        Mesh.TriangleIndices.Add(Start + 2)
        Mesh.TriangleIndices.Add(Start + 3)
    End Sub

    ''' <summary>
    ''' 把面上的顶点沿面平面向外扩指定距离，用于让相邻面的棱边重叠。
    ''' </summary>
    Private Shared Function OutsetPoint(P As Point3D, Center As Point3D, Pad As Double) As Point3D
        Dim V As Vector3D = P - Center
        Dim Len As Double = V.Length
        If Len <= 0 Then Return P
        Return Center + V * ((Len + Pad) / Len)
    End Function

#End Region

End Class