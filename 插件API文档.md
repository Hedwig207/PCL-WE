# WCL 插件 API 文档

> 适用版本：WCL（PCL WE）插件系统 v1.0
> 实现位置：[ModPlugin.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPlugin.vb)、[ModPluginPackage.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPluginPackage.vb)、[ModPluginScript.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPluginScript.vb)
> 更新日期：2026-12-20

---

## 目录

1. [快速开始](#一快速开始)
2. [插件包结构](#二插件包结构)
3. [plugin.json 清单](#三pluginjson-清单)
4. [钩子](#四钩子)
5. [声明式动作](#五声明式动作)
6. [VB 脚本](#六vb-脚本)
7. [页面开发](#七页面开发)
8. [配置与数据存储](#八配置与数据存储)
9. [线程模型](#九线程模型)
10. [错误处理与调试](#十错误处理与调试)
11. [完整示例](#十一完整示例)
12. [常见问题](#十二常见问题)

---

## 一、快速开始

### 1.1 三分钟做一个插件

1. 启动器 → 更多 → 插件管理 → 点击「生成示例插件」，会在插件文件夹中得到 `示例插件.wclp`。
2. 把 `.wclp` 改名成 `.zip` 解压，得到 `plugin.json`、`page.xaml`、`main.vb` 三个文件。
3. 改 `plugin.json` 里的 `name`、`version`，按需增删 `pages` 与 `hooks`。
4. 把三个文件重新压成一个 ZIP，后缀改回 `.wclp`，放回插件文件夹。
5. 插件管理页点击「重新扫描插件」。

### 1.2 插件文件夹

```
%AppData%\PCL\Plugins\
├── 我的插件.wclp          插件包本体（只认 .wclp 扩展名）
├── Config.json            启用状态与插件配置（自动生成）
├── Unpacked\              解压后的只读资源，每次加载都会重建
│   └── 我的插件\           ← Plugin.ResourceFolder
└── Data\                  插件可写数据，插件更新不会清空
    └── 我的插件\           ← Plugin.Folder
```

`Unpacked\` 与 `Data\` 下的子目录名取自**包文件名**（去掉扩展名与非法字符），不是清单里的 `name`。

### 1.3 与旧 DLL 插件的区别

本系统**不加载任何 DLL**，也不需要开发者准备编译环境：

- 声明式动作：写 JSON 就能用。
- XAML 页面：写界面标记就能用。
- VB 脚本：加载时在内存中编译，源码即成品。

三层可以任意组合：只写 JSON、只写 XAML、只写 VB，或者三者叠加。

---

## 二、插件包结构

`.wclp` 就是一个标准 ZIP 包（只是后缀不同，扫描时只认 `.wclp`）。

```
我的插件.wclp
├── plugin.json          必需，清单
├── page.xaml            可选，页面界面
├── main.vb              可选，脚本逻辑
└── assets\              可选，任意资源（图片、字体、数据）
```

规则：

- 清单文件名固定为 `plugin.json`，必须位于包根目录（比较时不区分大小写）。
- 条目路径中含 `..` 的会被跳过（防止目录穿越）。
- 包内所有文件都会原样解压到 `Unpacked\<包名>\`，供 XAML 与脚本按相对路径读取。
- 清单缺失或不是合法 JSON 时，该包会被**直接忽略**，不会出现在插件列表里。

---

## 三、plugin.json 清单

### 3.1 顶层字段

| 字段 | 类型 | 必需 | 说明 |
|---|---|---|---|
| `id` | string | 否 | 插件标识，仅作记录，不参与路径与页面 ID 计算 |
| `name` | string | 否 | 显示名称；缺省时使用包文件名。**页面 ID 前缀、配置分区都基于它** |
| `version` | string | 否 | 版本号，显示在插件管理页 |
| `author` | string | 否 | 作者 |
| `description` | string | 否 | 描述 |
| `script` | string | 否 | VB 脚本相对路径，例如 `main.vb` |
| `pages` | array | 否 | 页面声明，见 3.2 |
| `hooks` | object | 否 | 钩子名 → 动作数组，见 3.3 |

### 3.2 pages 页面声明

| 字段 | 类型 | 必需 | 说明 |
|---|---|---|---|
| `id` | string | 否 | 页面 ID，只需在本插件内唯一；缺省为 `page` |
| `title` | string | 否 | 标题，显示在启动器标题栏与插件管理页；缺省为 `id` |
| `file` | string | 是 | XAML 文件的相对路径 |
| `scroll` | string | 否 | 负责「返回顶部」的滚动控件名，对应 `MyPageRight.PanScroll` |

页面的**完整 ID** 形如 `插件名.页面ID`。调用 `Plugin.Navigate` 时允许省略前缀（短 ID），只要在所有已注册页面中唯一即可。

### 3.3 hooks 钩子声明

键名必须是四个内置钩子之一（不区分大小写）：`AppReady`、`PageChanged`、`GameLaunch`、`Shutdown`，值是动作数组。未知钩子只记录一条警告，不会导致加载失败。

### 3.4 完整清单示例

```json
{
  "id": "launchtimer",
  "name": "启动计时器",
  "version": "1.0.0",
  "author": "你的名字",
  "description": "记录最近几次启动游戏的时间，并在页面上展示。",
  "script": "main.vb",
  "pages": [
    { "id": "main", "title": "启动计时器", "file": "page.xaml", "scroll": "PanMain" }
  ],
  "hooks": {
    "AppReady": [
      { "do": "log", "text": "启动计时器已加载", "level": "info" }
    ],
    "GameLaunch": [
      { "do": "hint", "text": "正在启动 ${version}…", "type": "green" }
    ]
  }
}
```

---

## 四、钩子

| 钩子 | 触发时机 | 声明式可用占位符 | 脚本对应方法 |
|---|---|---|---|
| `AppReady` | 启动器界面加载完成、全部插件加载完毕后 | `${plugin}` | `OnAppReady()` |
| `PageChanged` | 每次主页面/子页面切换完成后 | `${page}`、`${subType}`、`${plugin}` | `OnPageChanged(Page As Integer, SubType As Integer)` |
| `GameLaunch` | 用户点击启动、正式启动游戏之前 | `${version}`、`${plugin}` | `OnGameLaunch(VersionName As String)` |
| `Shutdown` | 启动器准备退出、插件卸载之前 | `${plugin}` | `OnShutdown()` |

### 4.1 占位符

| 占位符 | 含义 |
|---|---|
| `${plugin}` | 插件名（清单 `name`） |
| `${version}` | 即将启动的版本名，仅 `GameLaunch` |
| `${page}` | 当前主页面编号，仅 `PageChanged` |
| `${subType}` | 当前子页面编号，仅 `PageChanged` |

`${version}` 在非 `GameLaunch` 钩子中不会被替换；`${page}`、`${subType}` 同理。

### 4.2 PageChanged 的 Page 取值

对应启动器内部的 `FormMain.PageType`：

| 值 | 页面 | 值 | 页面 |
|---|---|---|---|
| 0 | 启动 | 6 | 任务管理（副页面） |
| 1 | 下载 | 7 | 版本设置（副页面） |
| 2 | 联机 | 8 | 社区资源详情（副页面） |
| 3 | 设置 | 9 | 帮助详情（副页面） |
| 4 | 更多 | 10 | 衣橱 |
| 5 | 版本选择（副页面） | 11 | 插件页面（副页面） |

`SubType` 是子页面在侧栏中的下标，不同主页面含义不同，例如「设置」下 `0=启动设置、1=联机、2=界面、3=系统`，「更多」下 `0=语言、1=帮助、2=关于`。非副页面时 `SubType` 为 `-1`。

### 4.3 执行顺序与脚本接管

- 同一个钩子上，**先执行清单里声明的动作，再执行脚本方法**。
- 脚本一旦可用，会自动接管全部四个钩子；脚本里没写对应方法就静默跳过，所以不需要在 `hooks` 里额外声明。
- 每个插件的钩子回调彼此独立：某个插件抛异常只记录日志，不影响其他插件与启动器本身。

---

## 五、声明式动作

`hooks` 中每个数组元素是一个动作对象，用 `do` 指定类型（不区分大小写）。

| `do` | 可用字段 | 说明 |
|---|---|---|
| `hint` | `text`、`type`（`blue`/`green`/`red`） | 在窗口底部弹出提示 |
| `log` | `text`、`level`（`trace`/`info`/`warn`/`error`） | 写入启动器日志 |
| `navigate` | `page` | 切换到指定页面（可用短 ID） |
| `openUrl` | `url` | 用系统默认浏览器打开网址 |
| `msgBox` | `text`、`title` | 弹出只有一个「确定」按钮的对话框，**会阻塞等待用户点击** |
| `setSetting` | `key`、`value` | 写入本插件配置项（立即落盘） |
| `runCommand` | `command` | 启动外部程序；整条字符串交给系统，**不做参数拆分** |

示例：

```json
"hooks": {
  "GameLaunch": [
    { "do": "hint", "text": "正在启动 ${version}", "type": "green" },
    { "do": "log", "text": "${plugin} 记录了启动 ${version}", "level": "info" },
    { "do": "setSetting", "key": "LastVersion", "value": "${version}" }
  ],
  "PageChanged": [
    { "do": "log", "text": "页面切换：${page} / ${subType}" }
  ]
}
```

注意事项：

- 声明了未知的 `do` 只记录一条警告，不影响其他动作。
- 单个动作抛异常会被捕获并记录，同组其余动作继续执行。
- 声明式 `runCommand` 与脚本里的 `Plugin.RunCommand` 行为略有差异：前者直接把整串文本交给系统，后者会尝试拆分程序名与参数。带参数时建议用脚本。

---

## 六、VB 脚本

### 6.1 编译环境

脚本用 VB 语法编写，加载时在内存中编译（`VBCodeProvider.CompileAssemblyFromSource`），**不生成 DLL、不需要提前编译**。

编译时脚本会被包装成：

```vb
Public Module PluginScript
    Friend __Context As PCL.PluginContext

    Public ReadOnly Property Plugin As PCL.PluginScriptApi
        Get
            Return New PCL.PluginScriptApi(__Context)
        End Get
    End Property

    '你的脚本内容
End Module
```

因此：

- 脚本里的所有 `Public Sub` / `Public Function` 都是这个 Module 的静态成员，可以直接互相调用。
- 你**不能**自己定义 `Module`、`Class` 或 `Namespace`（会与包装冲突）。需要结构化数据时用 `Structure` 或并列的 `Sub`/`Function`。
- 编译选项为 `Option Strict Off`、`Option Explicit On`：类型转换宽松，但**变量必须先声明**（`Dim`）。

自动导入的命名空间：

```vb
Imports System
Imports System.Windows
Imports System.Windows.Controls
Imports PCL
```

自动引用的程序集：

| 程序集 | 用途 |
|---|---|
| 启动器本体（PCL） | 访问 `Plugin`、`ModPlugin`、`ModMinecraft`、`FrmMain` 等 |
| WindowsBase / PresentationCore / PresentationFramework | WPF 基础类型 |
| System.Xaml | 使用 `FrameworkElement`、`MyCard` 等控件类型所必需 |
| System.Xml | XML 处理 |
| System.Diagnostics.Process | 进程与命令行 |
| System.Linq | LINQ |
| Microsoft.VisualBasic | `vbCrLf` 等常量 |

**语法限制**：编译器是 .NET Framework 4.8 自带的 `vbc`，较新的语法（字符串插值 `$"..."`、`NameOf`）可能不可用。请用 `&` 拼接字符串，例如 `"占用 " & Percent & "%"`。

编译失败时，错误信息（含行号）会写入插件加载失败原因，并在日志中完整输出；插件状态变为「加载失败」，但**不影响启动器启动**。

### 6.2 生命周期方法

全部可选，必须是 `Public Sub`，参数名随意但类型要对得上：

| 方法 | 调用时机 |
|---|---|
| `OnLoad()` | 脚本编译成功、清单页面与钩子注册完成后调用一次 |
| `OnUnload()` | 插件被禁用或启动器退出时调用 |
| `OnAppReady()` | `AppReady` 钩子 |
| `OnPageChanged(Page As Integer, SubType As Integer)` | `PageChanged` 钩子 |
| `OnGameLaunch(VersionName As String)` | `GameLaunch` 钩子 |
| `OnShutdown()` | `Shutdown` 钩子 |

`OnLoad` 抛异常会导致整个插件被标记为「加载失败」。`OnUnload` 抛异常只记录日志。

### 6.3 全局 `Plugin` 对象

`Plugin` 是 `PluginScriptApi` 的实例，是脚本与启动器交互的**主要入口**。

**属性**

| 成员 | 类型 | 说明 |
|---|---|---|
| `Plugin.Name` | String | 插件名 |
| `Plugin.Version` | String | 插件版本 |
| `Plugin.Folder` | String | 可写数据文件夹，访问时自动创建 |
| `Plugin.ResourceFolder` | String | 只读资源文件夹（解压后的包内容） |

**方法**

| 签名 | 说明 |
|---|---|
| `Plugin.Hint(Text, Optional Type As String = "blue")` | 底部提示，`Type` 可取 `blue`/`green`/`red` |
| `Plugin.Log(Text, Optional Level As String = "info")` | 写日志，`Level` 可取 `trace`/`info`/`warn`/`error` |
| `Plugin.LogError(Text)` | 记录一条错误日志 |
| `Plugin.MsgBox(Text, Optional Title As String = Nothing) As Integer` | 单按钮对话框，等待用户点击后返回 |
| `Plugin.Confirm(Text, Optional Title As String = Nothing) As Boolean` | 双按钮对话框，点「确定」返回 `True` |
| `Plugin.Navigate(PageId)` | 切换页面，可用完整 ID 或短 ID |
| `Plugin.GetSetting(Key, Optional DefaultValue As String = "") As String` | 读配置 |
| `Plugin.SetSetting(Key, Value)` | 写配置（立即落盘） |
| `Plugin.OpenUrl(Url)` | 用默认浏览器打开网址 |
| `Plugin.RunCommand(Command)` | 启动外部程序，会自动拆分程序名与参数 |
| `Plugin.RegisterPage(Id, Title, XamlFile) As String` | 运行时注册 XAML 页面，返回完整 ID |
| `Plugin.RegisterHook(Hook As PluginHook, Handler As Action(Of PluginEventArgs))` | 追加钩子回调（可与生命周期方法共存） |

`Plugin.RegisterHook` 示例：

```vb
Public Sub OnLoad()
    '同一个钩子可以注册多个回调，按注册顺序执行
    Plugin.RegisterHook(PluginHook.GameLaunch, Sub(Args)
                                                   Plugin.Log("额外回调：" & CStr(Args.Data))
                                               End Sub)
End Sub
```

### 6.4 直接使用启动器公开成员

因为已 `Imports PCL`，脚本可以直接访问启动器公开的类型与函数。常用：

| 成员 | 用途 |
|---|---|
| `ModPlugin.GetPageInstance(Id)` | 取插件页面实例（`MyPageRight`） |
| `ModPlugin.Navigate(Id)` | 切页（等价于 `Plugin.Navigate`） |
| `ModPlugin.PageRegistry` | 已注册页面表，键为完整 ID |
| `ModMinecraft.McInstanceSelected` | 当前选中的版本实例，可读 `.Name`、`.PathVersion` |
| `FrmMain` | 启动器主窗口 |
| `RunInUi(Sub() ...)` | 在 UI 线程执行 |
| `RunInNewThread(Sub() ...)` | 在后台线程执行 |
| `HintType`、`PluginHook`、`PluginEventArgs`、`PluginLogLevel` | 相关枚举与事件参数类型 |

这些成员属于启动器内部实现，随版本演进而变化，使用时建议加 `Try/Catch` 兜底。

---

## 七、页面开发

### 7.1 两种注册方式

| 方式 | 写法 | 特点 |
|---|---|---|
| 清单声明（推荐） | `plugin.json` 的 `pages` | 简单、无需代码，启动时一次性注册 |
| 运行时注册 | `Plugin.RegisterPage(Id, Title, XamlFile)` | 可按配置动态决定是否出现 |

两种方式最终都进入同一张页面注册表，完整 ID 规则一致。

### 7.2 XAML 规则

- **根元素必须是 `UIElement`**（`Grid`、`Border`、`StackPanel`、`MyScrollViewer`、`UserControl` 等）。加载后会被塞进 `MyPageRight.Child`，启动器只负责容器与标题栏。
- 引用启动器控件时写 `xmlns:local="clr-namespace:PCL"` 即可，加载时会自动补全程序集名，插件无需知道启动器的程序集名称。
- 加载时的 `BaseUri` 指向 XAML 文件本身，因此 `Source="assets/bg.png"` 这类**相对路径**可以正常解析到插件包内的资源。
- 页面实例**只在首次进入时创建一次**，之后复用，不会每次切页重建。
- `pages` 中声明的 `scroll` 会写入 `MyPageRight.PanScroll`，用于「返回顶部」按钮的定位。

### 7.3 内置控件

启动器自带的控件可以直接在插件页面里使用，外观与原生页面一致：

| 控件 | 用途 |
|---|---|
| `MyCard` | 圆角卡片，带标题与折叠动画 |
| `MyButton` | 主按钮，`ColorType` 可取 `Normal`/`Highlight` |
| `MyIconButton`、`MyIconTextButton` | 图标按钮 |
| `MyListItem` | 列表项 |
| `MyRadioButton`、`MyRadioBox`、`MyCheckBox` | 选择控件 |
| `MyTextBox`、`MySearchBox` | 输入框 |
| `MyComboBox`、`MyComboBoxItem` | 下拉框 |
| `MySlider`、`MySliderDot` | 滑块 |
| `MyScrollViewer` | 滚动容器（推荐作为页面根元素） |
| `MyLoading`、`MyHint` | 加载与提示 |

`MyCard` 的标题由 `Title` 属性提供，内容放在子元素里，并给内容容器留出顶部间距（约 `40`），避免被标题遮挡：

```xml
<local:MyCard Title="系统内存" Margin="0,0,0,15">
    <StackPanel Margin="21,40,21,16">
        <TextBlock x:Name="LabMem" FontSize="13" TextWrapping="Wrap" />
    </StackPanel>
</local:MyCard>
```

### 7.4 在脚本里操作页面控件

页面控件通过 `FindName` 获取，需要先拿到 `MyPageRight.Child` 再向下查找：

```vb
Private Function FindControl(Name As String) As Object
    Try
        Dim Page As MyPageRight = ModPlugin.GetPageInstance("main")
        If Page Is Nothing Then Return Nothing
        Dim Root As FrameworkElement = TryCast(Page.Child, FrameworkElement)
        If Root Is Nothing Then Return Nothing
        Return Root.FindName(Name)
    Catch ex As Exception
        Plugin.Log("查找页面控件失败：" & ex.Message, "error")
        Return Nothing
    End Try
End Function
```

**重要：不要在 `OnLoad` 里立刻读写控件。** 此时控件可能尚未完成构造（`MyCard` 等控件依赖资源字典），会抛出资源引用错误。正确做法是把绑定推迟到页面的 `Loaded` 事件：

```vb
Private PageHooked As Boolean = False
Private PageReady As Boolean = False

Private Sub HookPage()
    If PageHooked Then Return
    Dim Page As MyPageRight = ModPlugin.GetPageInstance("main")
    If Page Is Nothing Then Return
    Dim Root As FrameworkElement = TryCast(Page.Child, FrameworkElement)
    If Root Is Nothing Then Return
    AddHandler Root.Loaded, AddressOf OnPageLoaded
    PageHooked = True
End Sub

Private Sub OnPageLoaded(sender As Object, e As RoutedEventArgs)
    PageReady = True
    RefreshPage()
End Sub
```

并且在 `RefreshPage` 开头加 `If Not PageReady Then Return`，避免页面未打开时做无谓的刷新。

---

## 八、配置与数据存储

### 8.1 配置项

`Plugin.GetSetting` / `Plugin.SetSetting` 读写的是 `Plugins\Config.json` 中的：

```json
{
  "Disabled": [ "某个插件.wclp" ],
  "Settings": {
    "我的插件.wclp": {
      "WarnThreshold": "85",
      "LastVersion": "1.20.1"
    }
  }
}
```

要点：

- 分区键是**包文件名（含 `.wclp`）**，不是清单里的 `name`。
- 值统一按字符串存取，布尔与数字请自行 `CInt` / `CBool` 转换。
- 每次 `SetSetting` 立即原子写盘，可以直接当轻量持久化用。
- 启用/禁用状态保存在 `Disabled` 数组里，按包文件名匹配。

### 8.2 两类文件夹

| 文件夹 | 对应 API | 生命周期 |
|---|---|---|
| `Plugins\Unpacked\<包名>\` | `Plugin.ResourceFolder` | 每次加载都会**清空重建**，只读，不要往里写 |
| `Plugins\Data\<包名>\` | `Plugin.Folder` | 持久保留，插件更新不丢，访问时自动创建 |

需要保存日志、缓存、用户数据时一律写到 `Plugin.Folder`：

```vb
Dim LogFile As String = IO.Path.Combine(Plugin.Folder, "history.txt")
IO.File.AppendAllText(LogFile, "启动 " & VersionName & vbCrLf)
```

---

## 九、线程模型

| 场景 | 所在线程 |
|---|---|
| 插件扫描、解压、脚本编译 | 启动加载线程 |
| `OnLoad` | 启动加载线程（**不是 UI 线程**） |
| 四个钩子回调 | 触发方所在线程（`PageChanged` 在 UI 线程，`GameLaunch` 在启动流程线程） |
| `Plugin.Hint` / `Log` / `Navigate` / `GetSetting` / `SetSetting` | 任意线程安全，内部已处理 |
| `Plugin.MsgBox` / `Confirm` | 任意线程，内部会切到 UI 线程并等待结果 |

直接修改控件必须切到 UI 线程：

```vb
RunInUi(Sub()
            Dim Lab As TextBlock = TryCast(FindControl("LabMem"), TextBlock)
            If Lab IsNot Nothing Then Lab.Text = "更新完成"
        End Sub)
```

耗时操作（读大文件、网络请求）放到后台线程：

```vb
RunInNewThread(Sub()
                   '耗时操作
                   RunInUi(Sub() RefreshPage())
               End Sub)
```

---

## 十、错误处理与调试

- 所有插件异常都会被捕获，日志前缀为 `[插件 插件名]`。
- 插件加载失败：底部弹出红色提示 + 插件管理页显示失败原因，启动器照常可用。
- 日志文件位于启动器目录下的 `Log1.txt`（最新一个，编号越大越旧）。
- 脚本编译失败时，日志中会给出**逐条带行号**的错误，例如 `第 12 行：未声明名称 "i"`。
- 插件管理页支持「重新扫描插件」，会重新解压并重新编译脚本；禁用/启用可即时停止或恢复脚本。
- 调试技巧：先用 `Plugin.Log` 打点确认执行路径，再逐步接入页面与钩子；页面相关操作一律等 `Loaded` 之后再动控件。

---

## 十一、完整示例

下面是一个可直接运行的最小插件「启动计时器」：声明式动作 + XAML 页面 + VB 脚本三层齐全。

### 11.1 `plugin.json`

```json
{
  "id": "launchtimer",
  "name": "启动计时器",
  "version": "1.0.0",
  "author": "你的名字",
  "description": "记录最近几次启动游戏的时间，并在页面上展示。",
  "script": "main.vb",
  "pages": [
    { "id": "main", "title": "启动计时器", "file": "page.xaml" }
  ],
  "hooks": {
    "AppReady": [
      { "do": "log", "text": "启动计时器已加载", "level": "info" }
    ],
    "GameLaunch": [
      { "do": "hint", "text": "正在启动 ${version}…", "type": "green" }
    ]
  }
}
```

### 11.2 `page.xaml`

```xml
<local:MyScrollViewer xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                      xmlns:local="clr-namespace:PCL"
                      VerticalScrollBarVisibility="Auto"
                      HorizontalScrollBarVisibility="Disabled">
    <StackPanel Margin="25,15,25,10">
        <local:MyCard Title="启动记录" Margin="0,0,0,15">
            <StackPanel Margin="21,40,21,16">
                <TextBlock x:Name="LabCount" FontSize="13" TextWrapping="Wrap" Text="还没有启动记录" />
                <TextBlock x:Name="LabLast" Margin="0,8,0,0" FontSize="12" Opacity="0.65" TextWrapping="Wrap" Text="" />
            </StackPanel>
        </local:MyCard>
        <local:MyButton x:Name="BtnClear" Text="清空记录" Height="36" Padding="16,0"
                        ColorType="Normal" HorizontalAlignment="Left" />
    </StackPanel>
</local:MyScrollViewer>
```

### 11.3 `main.vb`

```vb
Private Const HistoryFile As String = "history.txt"
Private PageHooked As Boolean = False
Private PageReady As Boolean = False

Public Sub OnLoad()
    Plugin.Log("脚本已加载，数据文件夹：" & Plugin.Folder)
    HookPage()
End Sub

Public Sub OnUnload()
    Plugin.Log("脚本已卸载")
End Sub

Public Sub OnGameLaunch(VersionName As String)
    Dim Line As String = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") & "  " & VersionName
    IO.File.AppendAllText(IO.Path.Combine(Plugin.Folder, HistoryFile), Line & vbCrLf)
    Plugin.Log("已记录启动：" & VersionName)
    RefreshPage()
End Sub

Private Sub HookPage()
    If PageHooked Then Return
    Dim Page As MyPageRight = ModPlugin.GetPageInstance("main")
    If Page Is Nothing Then Return
    Dim Root As FrameworkElement = TryCast(Page.Child, FrameworkElement)
    If Root Is Nothing Then Return
    AddHandler Root.Loaded, AddressOf OnPageLoaded
    PageHooked = True
End Sub

Private Sub OnPageLoaded(sender As Object, e As RoutedEventArgs)
    PageReady = True
    Dim BtnClear As Button = TryCast(FindControl("BtnClear"), Button)
    If BtnClear IsNot Nothing Then AddHandler BtnClear.Click, AddressOf OnClearClick
    RefreshPage()
End Sub

Private Sub OnClearClick(sender As Object, e As RoutedEventArgs)
    If Not Plugin.Confirm("确定要清空全部启动记录吗？", "启动计时器") Then Return
    Dim File As String = IO.Path.Combine(Plugin.Folder, HistoryFile)
    If IO.File.Exists(File) Then IO.File.Delete(File)
    Plugin.Hint("记录已清空", "green")
    RefreshPage()
End Sub

Private Sub RefreshPage()
    If Not PageReady Then Return
    Dim Lines As String() = GetHistory()
    Dim LabCount As TextBlock = TryCast(FindControl("LabCount"), TextBlock)
    If LabCount IsNot Nothing Then LabCount.Text = "累计记录 " & Lines.Length & " 次启动"
    Dim LabLast As TextBlock = TryCast(FindControl("LabLast"), TextBlock)
    If LabLast IsNot Nothing Then
        LabLast.Text = If(Lines.Length = 0, "还没有启动记录", "最近一次：" & Lines(Lines.Length - 1))
    End If
End Sub

Private Function GetHistory() As String()
    Dim File As String = IO.Path.Combine(Plugin.Folder, HistoryFile)
    If Not IO.File.Exists(File) Then Return New String() {}
    Return IO.File.ReadAllLines(File)
End Function

Private Function FindControl(Name As String) As Object
    Try
        Dim Page As MyPageRight = ModPlugin.GetPageInstance("main")
        If Page Is Nothing Then Return Nothing
        Dim Root As FrameworkElement = TryCast(Page.Child, FrameworkElement)
        If Root Is Nothing Then Return Nothing
        Return Root.FindName(Name)
    Catch ex As Exception
        Plugin.Log("查找控件失败：" & ex.Message, "error")
        Return Nothing
    End Try
End Function
```

真实规模的参考实现是内置示例「内存哨兵」：它演示了内存读取、版本信息展示、阈值配置与历史记录，可以在插件管理页点击「生成示例插件」获得同构模板。

---

## 十二、常见问题

**插件没出现在列表里**
- 扩展名必须是 `.wclp`（`.zip` 改名即可），扫描只按扩展名筛选。
- 包里必须有根目录级的 `plugin.json`，且是合法 JSON。
- 检查是否被禁用：`Config.json` 的 `Disabled` 数组里是否有该包文件名。
- 查看 `Log1.txt` 中的 `[ModPlugin]` 记录。

**页面一片空白**
- 根元素不是 `UIElement`（例如写成了 `Page`、`Window` 或纯 `ResourceDictionary`）。
- XAML 解析失败，日志里会有 `创建插件页面失败` 及异常详情。
- 页面的 `file` 路径写错，或文件没打进包里。

**脚本编译失败**
- 日志会给出带行号的错误，按行号改。
- 常见原因：变量未 `Dim`（`Option Explicit On`）、使用了字符串插值 `$""`、把代码写进了自己定义的 `Module`/`Class`。

**提示「未找到页面」**
- 短 ID 只有在全库唯一时才能省略插件名前缀；有重名时请写完整 ID `插件名.页面ID`。

**改了代码不生效**
- 需要「重新扫描插件」：会重新解压包、重新编译脚本。若修改的是 `.wclp` 内部文件，请重新打包。

**插件能访问网络和文件吗**
- 能。插件运行在启动器进程内，没有沙箱限制。请只操作用户自己的数据，不要在 `Unpacked\` 里写文件（会被下次加载清空）。