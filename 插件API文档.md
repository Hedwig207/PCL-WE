# WCL 插件 API 文档

> 适用版本：WCL（PCL WE）插件系统 v1.3（beta1.4-pre_3-intest）
> 实现位置：[ModPlugin.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPlugin.vb)、[ModPluginPackage.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPluginPackage.vb)、[ModPluginScript.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPluginScript.vb)、[ModLua.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModLua.vb)、[ModPluginLua.vb](file:///f:/Owlbyte/owlbyte/Warm%20Ocean%20Craft%20Luncher/WCL/Plain%20Craft%20Launcher%202/Modules/ModPluginLua.vb)
> 更新日期：2026-12-23

---

## 目录

1. [快速开始](#一快速开始)
2. [插件包结构](#二插件包结构)
3. [plugin.json 清单](#三pluginjson-清单)
4. [钩子](#四钩子)
5. [声明式动作](#五声明式动作)
6. [VB 脚本](#六vb-脚本)
7. [Lua 脚本](#七lua-脚本)
8. [页面开发](#八页面开发)
9. [配置与数据存储](#九配置与数据存储)
10. [线程模型](#十线程模型)
11. [错误处理与调试](#十一错误处理与调试)
12. [完整示例](#十二完整示例)
13. [常见问题](#十三常见问题)

---

## 一、快速开始

### 1.1 三分钟做一个插件

1. 启动器 → 更多 → 插件管理 → 点击「生成示例插件」，会在插件文件夹中得到 `示例插件.wclp`。
2. 把 `.wclp` 改名成 `.zip` 解压，得到 `plugin.json`、`page.xaml`、`main.vb`、`main.lua` 四个文件。
3. 改 `plugin.json` 里的 `name`、`version`，按需增删 `pages`、`hooks` 与脚本（不需要的脚本文件连同清单字段一起删掉）。
4. 把文件重新压成一个 ZIP，后缀改回 `.wclp`，放回插件文件夹。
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
- Lua 脚本：加载时直接解释执行，不编译、不依赖第三方库。

四层可以任意组合：只写 JSON、只写 XAML、只写 VB、只写 Lua，或者叠加使用。

---

## 二、插件包结构

`.wclp` 就是一个标准 ZIP 包（只是后缀不同，扫描时只认 `.wclp`）。

```
我的插件.wclp
├── plugin.json          必需，清单
├── page.xaml            可选，页面界面
├── main.vb              可选，VB 脚本逻辑
├── main.lua             可选，Lua 脚本逻辑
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
| `script` | string | 否 | VB 脚本相对路径，例如 `main.vb`；以 `.lua` 结尾时会被自动当作 Lua 脚本 |
| `lua` | string | 否 | Lua 脚本相对路径，例如 `main.lua`；与 `script` 同时存在时两者都会加载 |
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

键名必须是内置钩子之一（不区分大小写）：`AppReady`、`PageChanged`、`GameLaunch`、`GameStarted`、`GameStopped`、`Shutdown`，值是动作数组。未知钩子只记录一条警告，不会导致加载失败。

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
| `GameStarted` | 游戏窗口出现、进入运行状态后 | `${version}`、`${plugin}` | `OnGameStarted(VersionName As String)` |
| `GameStopped` | 游戏进程退出（正常关闭或崩溃）后 | `${version}`、`${plugin}` | `OnGameStopped(VersionName As String)` |
| `GameCrashed` | 游戏被判定为崩溃、崩溃分析开始之前 | `${version}`、`${plugin}` | `OnGameCrashed(VersionName As String)` |
| `VersionChanged` | 用户在启动器中选择的版本发生变化 | `${version}`、`${plugin}` | `OnVersionChanged(VersionName As String)` |
| `Shutdown` | 启动器准备退出、插件卸载之前 | `${plugin}` | `OnShutdown()` |

### 4.1 占位符

| 占位符 | 含义 |
|---|---|
| `${plugin}` | 插件名（清单 `name`） |
| `${version}` | 版本名，`GameLaunch`、`GameStarted`、`GameStopped`、`GameCrashed`、`VersionChanged` 可用 |
| `${page}` | 当前主页面编号，仅 `PageChanged` |
| `${subType}` | 当前子页面编号，仅 `PageChanged` |

`${version}` 在其余钩子中不会被替换；`${page}`、`${subType}` 同理。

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
- 脚本一旦可用，会自动接管全部八个钩子；脚本里没写对应方法就静默跳过，所以不需要在 `hooks` 里额外声明。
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
| `OnGameStarted(VersionName As String)` | `GameStarted` 钩子，游戏窗口已出现 |
| `OnGameStopped(VersionName As String)` | `GameStopped` 钩子，游戏进程已退出 |
| `OnGameCrashed(VersionName As String)` | `GameCrashed` 钩子，崩溃分析开始之前 |
| `OnVersionChanged(VersionName As String)` | `VersionChanged` 钩子，未选中版本时为空字符串 |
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
| `Plugin.RunOnUi(Handler As Action)` | 在 UI 线程执行（`Sub()` 委托） |
| `Plugin.RunOnNewThread(Handler As Action)` | 在后台线程执行耗时任务 |
| `Plugin.NetGet(Url, Optional Timeout As Integer = 25000) As String` | 发送 GET 请求，返回响应文本，失败抛异常 |
| `Plugin.NetRequest(Url, Optional Method As String = "GET", Optional Content As Object = Nothing, Optional ContentType As String = Nothing, Optional Timeout As Integer = 25000) As String` | 通用请求，`Method` 可取 `GET`/`POST`/`PUT`/`DELETE` |
| `Plugin.ClipboardGet() As String` | 读取剪贴板文本 |
| `Plugin.ClipboardSet(Text)` | 写入剪贴板（不弹提示） |

**属性（新增）**

| 成员 | 类型 | 说明 |
|---|---|---|
| `Plugin.SelectedVersion` | String | 当前选中版本名，未选中时为空字符串 |
| `Plugin.Versions()` | String() | 已加载的全部版本名 |
| `Plugin.LauncherVersion` | String | 启动器当前版本号 |
| `Plugin.IsGameRunning` | Boolean | 是否有游戏正在运行 |
| `Plugin.GameState` | String | `loading`/`running`/`crashed`/`ended`/`canceled`，无游戏时为 `none` |
| `Plugin.CurrentPageId` | Integer | 当前主页面编号，对应 `FormMain.PageType`，主窗口未创建时为 -1 |
| `Plugin.CurrentSubPageId` | Integer | 当前子页面编号，无子页面时为 0，主窗口未创建时为 -1 |

**版本信息（v1.3 新增）**

| 签名 | 说明 |
|---|---|
| `Plugin.VersionsDetail() As PluginVersionInfo()` | 全部版本的只读信息快照 |
| `Plugin.VersionInfo(VersionName) As PluginVersionInfo` | 按版本名取单个版本，找不到返回 `Nothing` |

`PluginVersionInfo` 的字段：`Name`、`State`、`VanillaName`、`Info`、`Logo`、`PathVersion`、`PathIndie`、`InheritName`、`ReleaseTime`、`Modable`、`IsStar`。全部为只读快照，修改它不会影响启动器。

**启动器设置（v1.3 新增）**

| 签名 | 说明 |
|---|---|
| `Plugin.GetLauncherSetting(Key, Optional DefaultValue As String = "") As String` | 读取启动器全局设置项，加密项与版本独立项不可读 |
| `Plugin.SetLauncherSetting(Key, Value As String) As Boolean` | 写入全局设置项，按设置项原本类型自动转换 |
| `Plugin.HasLauncherSetting(Key) As Boolean` | 判断设置项是否存在 |

**文件系统（v1.3 新增）**

全部路径都被限制在本插件的数据文件夹内，传入 `..` 之类的越界路径会抛出异常。

| 签名 | 说明 |
|---|---|
| `Plugin.PluginPath(RelativePath) As String` | 解析为插件数据文件夹内的绝对路径 |
| `Plugin.ReadFile(RelativePath) As String` | 读取文本文件，不存在时返回 `Nothing`，超过 4 MB 拒绝读取 |
| `Plugin.WriteFile(RelativePath, Content) As Boolean` | 写入文本文件，自动创建上级文件夹 |
| `Plugin.DeleteFile(RelativePath) As Boolean` | 删除文件，不存在时返回 `False` |
| `Plugin.FileExists(RelativePath) As Boolean` | 判断文件是否存在 |
| `Plugin.ListFiles(Optional RelativePath As String = "") As String()` | 列出子文件夹下的文件名 |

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

## 七、Lua 脚本

### 7.1 与 VB 脚本的关系

Lua 脚本与 VB 脚本**地位对等**，共用同一套插件包、钩子、页面与 `Plugin` 能力：

| 对比项 | VB 脚本 | Lua 脚本 |
|---|---|---|
| 清单字段 | `script`（`.vb` 文件） | `lua` 字段，或 `script` 指向 `.lua` 文件 |
| 加载方式 | 内存中编译为程序集 | 直接解析执行，不编译、不生成 DLL |
| 依赖 | .NET Framework 自带 `vbc` | 启动器内置的纯 VB Lua 解释器，无第三方依赖 |
| 可访问 `Plugin` | 是 | 是，能力完全一致 |
| 直接访问启动器类型 | 是（`Imports PCL`） | 否，只能通过 `Plugin` 表 |
| 可否操作页面控件 | 是 | 否（页面 XAML 仍由启动器加载，逻辑请用 VB 或只做数据） |

同一个插件包可以**同时包含** `main.vb` 与 `main.lua`，两者各自独立加载、互不干扰，插件管理页会显示「混合脚本插件」。

### 7.2 清单与加载

```json
{
  "name": "Lua 示例",
  "version": "1.0.0",
  "lua": "main.lua",
  "pages": [ { "id": "main", "title": "Lua 示例", "file": "page.xaml" } ]
}
```

- 只写 `"script": "main.lua"` 也能被识别，启动器会按扩展名自动切换为 Lua 运行时。
- 脚本文件不存在时整个插件加载失败，失败原因会写入日志与插件管理页。
- 语法错误在加载阶段抛出，错误信息带行号，例如 `第 5 行：...`。

### 7.3 生命周期方法与钩子

与 VB 完全同名，全部可选，未定义则静默跳过：

| 方法 | 调用时机 |
|---|---|
| `OnLoad()` | 脚本解析成功、页面与钩子注册完成后调用一次 |
| `OnUnload()` | 插件被禁用或启动器退出时调用 |
| `OnAppReady()` | `AppReady` 钩子 |
| `OnPageChanged(Page, SubType)` | `PageChanged` 钩子，两个参数都是数字 |
| `OnGameLaunch(VersionName)` | `GameLaunch` 钩子 |
| `OnGameStarted(VersionName)` | `GameStarted` 钩子 |
| `OnGameStopped(VersionName)` | `GameStopped` 钩子 |
| `OnGameCrashed(VersionName)` | `GameCrashed` 钩子 |
| `OnVersionChanged(VersionName)` | `VersionChanged` 钩子，未选中版本时传入空字符串 |
| `OnShutdown()` | `Shutdown` 钩子 |

`OnLoad` 抛错会让插件变为「加载失败」；其余方法抛错只记录日志。

除了固定方法名，也可以用 `Plugin.registerHook` 追加回调：

```lua
function OnLoad()
    Plugin.registerHook("GameStarted", function(VersionName)
        Plugin.hint("游戏已启动：" .. tostring(VersionName), "green")
    end)
end
```

钩子名不区分大小写，可取 `AppReady`、`PageChanged`、`GameLaunch`、`GameStarted`、`GameStopped`、`GameCrashed`、`VersionChanged`、`Shutdown`；回调参数顺序与上表一致（`PageChanged` 为 `Page, SubType`）。

### 7.4 全局 `Plugin` 表

Lua 侧的 `Plugin` 是一个 table，字段名用小写驼峰，与 VB 的 `PluginScriptApi` 一一对应：

| Lua 写法 | 等价 VB 写法 | 说明 |
|---|---|---|
| `Plugin.name` | `Plugin.Name` | 插件名 |
| `Plugin.version` | `Plugin.Version` | 插件版本 |
| `Plugin.folder` | `Plugin.Folder` | 可写数据文件夹 |
| `Plugin.resourceFolder` | `Plugin.ResourceFolder` | 只读资源文件夹 |
| `Plugin.hint(Text, Type)` | `Plugin.Hint(...)` | `Type` 可取 `blue`/`green`/`red` |
| `Plugin.log(Text, Level)` | `Plugin.Log(...)` | `Level` 可取 `trace`/`info`/`warn`/`error` |
| `Plugin.logError(Text)` | `Plugin.LogError(...)` | 记录错误日志 |
| `Plugin.msgBox(Text, Title)` | `Plugin.MsgBox(...)` | 返回数字，阻塞等待点击 |
| `Plugin.confirm(Text, Title)` | `Plugin.Confirm(...)` | 返回布尔 |
| `Plugin.navigate(PageId)` | `Plugin.Navigate(...)` | 切换页面 |
| `Plugin.getSetting(Key, Default)` | `Plugin.GetSetting(...)` | 读配置，返回字符串 |
| `Plugin.setSetting(Key, Value)` | `Plugin.SetSetting(...)` | 写配置 |
| `Plugin.openUrl(Url)` | `Plugin.OpenUrl(...)` | 打开网址 |
| `Plugin.runCommand(Command)` | `Plugin.RunCommand(...)` | 启动外部程序 |
| `Plugin.registerPage(Id, Title, XamlFile)` | `Plugin.RegisterPage(...)` | 返回完整页面 ID |
| `Plugin.registerHook(Hook, Handler)` | `Plugin.RegisterHook(...)` | `Handler` 必须是 Lua 函数 |
| `Plugin.runOnUi(Func)` | `Plugin.RunOnUi(...)` | 在 UI 线程执行 |
| `Plugin.runOnNewThread(Func)` | `Plugin.RunOnNewThread(...)` | 在后台线程执行 |
| `Plugin.selectedVersion()` | `Plugin.SelectedVersion` | 当前选中版本名，可能为 `nil` |
| `Plugin.versions()` | `Plugin.Versions()` | 返回数组式 table（下标从 1 开始） |
| `Plugin.launcherVersion()` | `Plugin.LauncherVersion` | 启动器版本号 |
| `Plugin.netGet(Url, Timeout)` | `Plugin.NetGet(...)` | 返回响应文本 |
| `Plugin.netRequest(Url, Method, Content, ContentType, Timeout)` | `Plugin.NetRequest(...)` | 通用请求 |
| `Plugin.clipboardGet()` | `Plugin.ClipboardGet()` | 读剪贴板 |
| `Plugin.clipboardSet(Text)` | `Plugin.ClipboardSet(...)` | 写剪贴板 |
| `Plugin.isGameRunning()` | `Plugin.IsGameRunning` | 布尔 |
| `Plugin.gameState()` | `Plugin.GameState` | 状态字符串 |
| `Plugin.currentPageId()` | `Plugin.CurrentPageId` | 当前主页面编号 |
| `Plugin.currentSubPageId()` | `Plugin.CurrentSubPageId` | 当前子页面编号 |
| `Plugin.versionsDetail()` | `Plugin.VersionsDetail()` | 返回数组式 table，每项是版本信息 table |
| `Plugin.versionInfo(Name)` | `Plugin.VersionInfo(...)` | 单个版本信息 table，找不到为 `nil` |
| `Plugin.getLauncherSetting(Key, Default)` | `Plugin.GetLauncherSetting(...)` | 读启动器全局设置 |
| `Plugin.setLauncherSetting(Key, Value)` | `Plugin.SetLauncherSetting(...)` | 写启动器全局设置，返回布尔 |
| `Plugin.hasLauncherSetting(Key)` | `Plugin.HasLauncherSetting(...)` | 返回布尔 |
| `Plugin.pluginPath(RelativePath)` | `Plugin.PluginPath(...)` | 插件数据文件夹内的绝对路径 |
| `Plugin.readFile(RelativePath)` | `Plugin.ReadFile(...)` | 读文本文件，不存在为 `nil` |
| `Plugin.writeFile(RelativePath, Content)` | `Plugin.WriteFile(...)` | 写文本文件，返回布尔 |
| `Plugin.deleteFile(RelativePath)` | `Plugin.DeleteFile(...)` | 删除文件，返回布尔 |
| `Plugin.fileExists(RelativePath)` | `Plugin.FileExists(...)` | 返回布尔 |
| `Plugin.listFiles(RelativePath)` | `Plugin.ListFiles(...)` | 返回数组式 table（下标从 1 开始） |

版本信息 table 的字段：`name`、`state`、`vanillaName`、`info`、`logo`、`pathVersion`、`pathIndie`、`inheritName`、`releaseTime`、`modable`、`isStar`。

注意：属性在 Lua 侧是**普通字段**（`Plugin.name`），无参方法需要加括号调用（`Plugin.versions()`）。

### 7.5 语法与标准库支持范围

解释器完整实现 Lua 5.1 的核心语法：

- 变量、赋值（含多重赋值）、局部变量、`local function`
- `if`/`elseif`/`else`、`while`、`repeat`、数值 `for`、泛型 `for`、`break`
- 函数定义（含匿名函数与闭包）、变长参数 `...`、`select`
- 表构造器（数组项、键值项、混合、尾部多值展开）
- 运算符：`+ - * / % ^`、`..`、`== ~= < <= > >=`、`and or not`、`#`
- 字面量：十进制整数、小数、科学计数法、`0x` 十六进制、单/双引号字符串（含 `\n`、`\t`、`\\` 等转义）、长括号字符串 `[[...]]`
- 元表：`setmetatable`、`getmetatable`、`__index`（表或函数）、`__newindex`、`rawequal`

内置库：

| 库 | 函数 |
|---|---|
| 基础 | `print`、`type`、`tostring`、`tonumber`、`pairs`、`ipairs`、`next`、`select`、`unpack`、`error`、`assert`、`pcall`、`rawget`、`rawset`、`setmetatable`、`getmetatable`、`rawequal` |
| `table` | `insert`、`remove`、`concat`、`sort`、`unpack` |
| `string` | `len`、`sub`、`upper`、`lower`、`rep`、`format`、`find`、`match`、`gmatch`、`gsub`、`byte`、`char` |
| `math` | `floor`、`ceil`、`abs`、`sqrt`、`pow`、`fmod`、`max`、`min`、`random`、`randomseed`、`pi`、`huge` |
| `os` | `time`、`clock`、`date` |

**不支持**：`require`（会直接报错提示把代码写在同一文件）、`dofile`/`loadfile`、协程、`goto` 标签、`io` 库、`debug` 库、`__call`/`__add` 等元方法（仅支持 `__index`/`__newindex`）。

**资源限制**（v1.3 起强制执行，超限会抛错并结束本次回调，不影响启动器）：

| 限制项 | 上限 |
|---|---|
| 函数调用深度 | 200 层 |
| 表达式嵌套层级 | 200 层 |
| 语法嵌套层级（解析期） | 200 层 |
| 单次回调执行步数 | 2000 万条语句 |
| 单个字符串长度 | 4 MB |
| 单个 table 的条目数 | 50 万 |

函数调用深度与表达式嵌套层级用于拦截无限递归，以及 `1+1+1+……` 这类会生成极深语法树的长表达式；语法嵌套层级在解析阶段拦截 `((((……))))`、`{{{{……}}}}` 这类过深的字面量嵌套。三者都会在触顶时抛出可捕获的错误，而不会让启动器因栈溢出直接闪退。

每次钩子回调、`Plugin.runOnUi`、`Plugin.runOnNewThread` 开始时都会重置步数计数，因此长时间运行的启动器不会因为累计步数而误判超限。

Lua 的 `string.find`/`match`/`gsub` 使用 Lua 模式串，解释器会把它翻译成 .NET 正则，`%d`、`%a`、`%s`、`%w`、`[...]`、`%-`（非贪婪）等常用写法均可正常工作；复杂模式（如 `%f` 边界匹配）可能不完全等价，遇到差异请改用 `string.find(Text, Pattern, 1, true)` 做纯文本查找。

### 7.6 示例

```lua
local Count = 0
local History = {}

function OnLoad()
    Plugin.log("Lua 脚本已加载：" .. Plugin.name)
    Plugin.log("启动器版本：" .. Plugin.launcherVersion())
end

function OnGameLaunch(VersionName)
    Count = Count + 1
    History[#History + 1] = VersionName
    Plugin.setSetting("Count", tostring(Count))
end

function OnGameStarted(VersionName)
    Plugin.hint("游戏已启动：" .. tostring(VersionName), "green")
end

function OnGameStopped(VersionName)
    Plugin.log("游戏已退出：" .. tostring(VersionName))
    local Names = Plugin.versions()
    local Lines = {}
    for i, Name in ipairs(Names) do
        Lines[#Lines + 1] = i .. "." .. Name
    end
    Plugin.log("可用版本：" .. table.concat(Lines, ", "))
end

function OnUnload()
    Plugin.log("本次会话共启动 " .. Count .. " 次")
end
```

### 7.7 注意事项

- Lua 脚本与 VB 脚本**共用同一个插件级锁**，回调不会并发执行；但仍不要在 Lua 里写死循环，会阻塞启动器线程。
- `Plugin.msgBox` / `Plugin.confirm` 会阻塞等待用户点击，尽量只在明确的用户交互时机调用。
- 网络请求默认超时 25 秒，失败会抛异常，建议用 `pcall` 包裹：

```lua
local Ok, Text = pcall(Plugin.netGet, "https://example.com/api")
if not Ok then Plugin.log("请求失败：" .. tostring(Text), "warn") end
```

- Lua 侧无法操作 WPF 控件；需要界面交互时，要么在 XAML 里完成展示，要么把逻辑放到 VB 脚本中，Lua 只负责数据与钩子。

---

## 八、页面开发

### 8.1 两种注册方式

| 方式 | 写法 | 特点 |
|---|---|---|
| 清单声明（推荐） | `plugin.json` 的 `pages` | 简单、无需代码，启动时一次性注册 |
| 运行时注册 | `Plugin.RegisterPage(Id, Title, XamlFile)` | 可按配置动态决定是否出现 |

两种方式最终都进入同一张页面注册表，完整 ID 规则一致。

### 8.2 XAML 规则

- **根元素必须是 `UIElement`**（`Grid`、`Border`、`StackPanel`、`MyScrollViewer`、`UserControl` 等）。加载后会被塞进 `MyPageRight.Child`，启动器只负责容器与标题栏。
- 引用启动器控件时写 `xmlns:local="clr-namespace:PCL"` 即可，加载时会自动补全程序集名，插件无需知道启动器的程序集名称。
- 加载时的 `BaseUri` 指向 XAML 文件本身，因此 `Source="assets/bg.png"` 这类**相对路径**可以正常解析到插件包内的资源。
- 页面实例**只在首次进入时创建一次**，之后复用，不会每次切页重建。
- `pages` 中声明的 `scroll` 会写入 `MyPageRight.PanScroll`，用于「返回顶部」按钮的定位。

### 8.3 内置控件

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

### 8.4 在脚本里操作页面控件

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

## 九、配置与数据存储

### 9.1 配置项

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

### 9.2 两类文件夹

| 文件夹 | 对应 API | 生命周期 |
|---|---|---|
| `Plugins\Unpacked\<包名>\` | `Plugin.ResourceFolder` | 每次加载都会**清空重建**，只读，不要往里写 |
| `Plugins\Data\<包名>\` | `Plugin.Folder` | 持久保留，插件更新不丢，访问时自动创建 |

需要保存日志、缓存、用户数据时一律写到 `Plugin.Folder`：

```vb
Dim LogFile As String = IO.Path.Combine(Plugin.Folder, "history.txt")
IO.File.AppendAllText(LogFile, "启动 " & VersionName & vbCrLf)
```

v1.3 起也可以用更安全的封装，路径会自动限制在 `Plugin.Folder` 内，越界会抛异常：

```vb
Plugin.WriteFile("history.txt", "启动 " & VersionName & vbCrLf)   '写入（自动建上级文件夹）
Plugin.ReadFile("history.txt")                                    '读取，不存在返回 Nothing
Plugin.FileExists("history.txt")                                  '判断存在
Plugin.ListFiles()                                                '列出根目录下的文件名
Plugin.PluginPath("cache/icon.png")                               '取绝对路径
```

Lua 侧同名方法为 `Plugin.writeFile`、`Plugin.readFile`、`Plugin.fileExists`、`Plugin.listFiles`、`Plugin.pluginPath`。

### 9.3 启动器全局设置

v1.3 起插件可以读取甚至修改**启动器自己的设置项**，键名与 `PCL.ini` 中的条目一致：

```vb
Plugin.GetLauncherSetting("UiLauncherTransparent", "0")   '读，第二个参数是默认值
Plugin.SetLauncherSetting("UiLauncherTransparent", "1")   '写，按原类型自动转换
Plugin.HasLauncherSetting("UiLauncherTransparent")        '判断是否存在
```

注意：

- 加密设置项（如通行证密码）不可读也不可写，`HasLauncherSetting` 对它返回 `False`，`SetLauncherSetting` 返回 `False`。
- 插件只能修改「普通」全局设置项；写入注册表设置项或版本独立设置项会被拒绝并返回 `False`。
- 版本独立设置项（`Sources.Instance`）对插件不可读，`GetLauncherSetting` 直接返回默认值。
- 设置项不存在时 `SetLauncherSetting` 返回 `False`，不会凭空创建新键。
- 部分设置项修改后需要重启启动器才生效；插件不应在用户不知情时改动设置。

---

## 十、线程模型

| 场景 | 所在线程 |
|---|---|
| 插件扫描、解压、脚本编译 | 启动加载线程 |
| `OnLoad` | 启动加载线程（**不是 UI 线程**） |
| 八个钩子回调 | 触发方所在线程（`PageChanged` 在 UI 线程，`GameLaunch`/`GameStarted`/`GameStopped`/`GameCrashed` 在游戏监视线程，`VersionChanged` 在 UI 线程） |
| `Plugin.Hint` / `Log` / `Navigate` / `GetSetting` / `SetSetting` | 任意线程安全，内部已处理 |
| `Plugin.MsgBox` / `Confirm` | 任意线程，内部会切到 UI 线程并等待结果 |
| `Plugin.CurrentPageId` | 任意线程，只读页面字段，不创建控件 |
| `Plugin.CurrentSubPageId` | 任意线程；在 UI 线程返回真实值，在后台线程返回最近一次页面切换的缓存值（尚未切换过页面时为 `-1`） |
| Lua 脚本的全部回调 | 由插件级锁串行化，同一插件的 VB 与 Lua 脚本不会并发执行 |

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

## 十一、错误处理与调试

- 所有插件异常都会被捕获，日志前缀为 `[插件 插件名]`。
- 单个插件的异常不会影响其他插件：钩子按插件逐个分发，某个插件抛错只记日志并继续下一个。
- Lua 脚本受资源上限保护（见 7.5），死循环、无限递归、字符串或 table 无限膨胀都会在触顶时抛错并结束本次回调，启动器保持可用。
- 插件加载失败：底部弹出红色提示 + 插件管理页显示失败原因，启动器照常可用。
- 日志文件位于启动器目录下的 `Log1.txt`（最新一个，编号越大越旧）。
- 脚本编译失败时，日志中会给出**逐条带行号**的错误，例如 `第 12 行：未声明名称 "i"`。
- Lua 脚本解析失败时同样带行号，例如 `第 5 行：...`；`Plugin.logError` 与 `pcall` 是 Lua 侧最常用的排查手段。
- 插件管理页支持「重新扫描插件」，会重新解压并重新编译脚本；禁用/启用可即时停止或恢复脚本。
- 调试技巧：先用 `Plugin.Log` 打点确认执行路径，再逐步接入页面与钩子；页面相关操作一律等 `Loaded` 之后再动控件。

---

## 十二、完整示例

下面是一个可直接运行的最小插件「启动计时器」：声明式动作 + XAML 页面 + VB 脚本三层齐全。

### 12.1 `plugin.json`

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

### 12.2 `page.xaml`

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

### 12.3 `main.vb`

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

## 十三、常见问题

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

**Lua 脚本报「尝试调用非函数值」/「尝试拼接非字符串值」**
- 前者通常是函数名拼错，或把属性当成方法调用。属性在 Lua 侧是普通字段（如 `Plugin.name`），方法才需要加括号（如 `Plugin.versions()`），对照见 7.4 的表格。
- 后者是 `..` 拼接了数字以外的值，先 `tostring(...)` 再拼接。

**Lua 脚本里的 `require` 报错**
- Lua 扩展只支持单文件脚本，没有模块系统。把所有代码写在同一个 `.lua` 里，用全局或 `local` 表组织代码。

**Lua 的 `string.find`/`gsub` 结果与标准 Lua 不一致**
- 解释器把 Lua 模式串翻译成 .NET 正则，`%d`、`%a`、`%w`、`%s`、`[...]`、`%-` 等常用写法可用；`%f`、`%b` 等高级写法不完全支持。
- 纯文本查找请用 `string.find(Text, Pattern, 1, true)` 的第 4 个参数 `true`。

**提示「未找到页面」**
- 短 ID 只有在全库唯一时才能省略插件名前缀；有重名时请写完整 ID `插件名.页面ID`。

**改了代码不生效**
- 需要「重新扫描插件」：会重新解压包、重新编译脚本。若修改的是 `.wclp` 内部文件，请重新打包。

**插件能访问网络和文件吗**
- 能。插件运行在启动器进程内，没有沙箱限制。请只操作用户自己的数据，不要在 `Unpacked\` 里写文件（会被下次加载清空）。