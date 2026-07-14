# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概述

从 [LiteMonitor](https://github.com/Diorser/LiteMonitor) 中抽取"内嵌到任务栏"部分功能形成的独立 .NET 8 类库，提供 DLL 让其他程序调用以在 Windows 10/11 任务栏中输出信息。

## 项目结构

```
TaskbarEmbed/
├── TaskbarEmbed.sln
├── TaskbarEmbed.csproj       # 核心库项目文件（net8.0-windows, x64, Library）
├── src/                       # 核心库源码
│   ├── TaskbarManager.cs      # 管理器（单例，跨 target 管理，IDisposable）
│   ├── TaskbarEmbedder.cs     # 嵌入窗口（每个 target 一个实例）
│   ├── PublicAPI.cs           # 数据模型（TaskbarItem, TaskbarStyle, TaskbarEmbedOptions, 枚举）
│   ├── GlobalUsings.cs
│   └── Internal/              # 内部实现
│       ├── TaskbarForm.cs     # 嵌入窗体（事件透传, 定时刷新, 悬停/点击/右键检测, Explorer 重启恢复）
│       ├── TaskbarWinHelper.cs # 策略分发 + 句柄查找（多显示器副任务栏）+ 系统主题/Win11居中/小组件检测
│       ├── TaskbarBizHelper.cs # 主题色跟随系统 + 窗口定位（水平/垂直任务栏，Win11 居中，小组件偏移）
│       ├── TaskbarFontConfig.cs # 字体配置（internal，字体名称/大小/粗细由 LargeMode 控制）
│       ├── TaskbarColorConfig.cs # 颜色配置（internal，仅传递 LabelColor）
│       ├── ITaskbarStrategy.cs # 策略接口（含 HasInternalLayout 属性）
│       ├── TaskbarStrategyWin10.cs # Win10：挤占 MSTaskSwWClass
│       ├── TaskbarStrategyWin11.cs # Win11：SetParent 挂载到 Shell_TrayWnd
│       ├── TaskbarRenderer.cs # 文字渲染（双色 + 系统主题自适应 + 管道符 `|` 项间分隔）
│       ├── HorizontalLayout.cs # 单行/双行布局计算（平衡分割/奇偶分列，DPI 缩放感知，内容区左右内边距）
│       ├── ColorHelper.cs     # 色名→Color 解析（9 色 + #hex）
│       ├── TaskbarTooltipHelper.cs # 悬停检测引擎（坐标轮询 + 延迟回调）
│       └── NativeMethods.cs   # Win32 P/Invoke 声明
├── DemoApp/                   # 演示程序
│   ├── DemoApp.csproj
│   └── Program.cs             # 按键控制：嵌入/移除/穿透/对齐/悬停/大字/紧凑/显示切换/颜色轮询
├── README.md
└── CLAUDE.md
```

## 构建命令

```bash
dotnet build -c Release           # 构建整个解决方案
dotnet publish -c Release DemoApp/DemoApp.csproj  # 发布 DemoApp 单文件
```

- 目标框架 `net8.0-windows`，平台目标 `x64`
- 依赖 .NET 8 Desktop Runtime

## 公共 API

### `TaskbarManager` — 入口管理器

单例类，管理所有 target（显示器）的嵌入窗口。定义在 `src/TaskbarManager.cs`。

```csharp
var mgr = TaskbarManager.GetOrCreate();

// 创建嵌入（同一 target 返回同一实例）
var primary = mgr.Create(null, () => items);      // 主显示器
var mon2    = mgr.Create(@"\\.\DISPLAY2", () => items2);

primary.Clicked += (_, _) => Console.WriteLine("单击");

primary.Dispose();          // 释放单个
mgr.DisposeAll();           // 释放全部
```

### 创建规则

- `GetOrCreate()` 返回管理器单例
- 每个 `target`（显示器设备名）进程内单例，重复 `Create` 同一 target 返回已有实例
- 跨进程：Win10 通过全局命名 Mutex 互斥，第二个进程抛出异常；Win11 允许多进程共存
- `target = null` 自动解析为主显示器设备名

### `TaskbarManager` API

| 类型 | 项目 |
|------|------|
| 静态 | `GetOrCreate()` / `IsWin11` / `SetDefaultStyle(TaskbarStyle)` |
| 管理 | `Create(target, dataSource, options?, style?)` / `Get(target)` |
| 生命周期 | `DisposeAll()` |

- `GetOrCreate()` 返回管理器单例；首次创建时 Win10 进程尝试全局 Mutex 锁定
- `SetDefaultStyle()` 设置全局默认样式模板，仅影响之后创建的新 embed
- `IDisposable.Dispose()` 释放全部嵌入窗口 + 释放 Mutex + 清空静态引用

### `TaskbarEmbedder` — 嵌入窗口

每个 target 对应一个实例，定义在 `src/TaskbarEmbedder.cs`。属性/事件直接操作，生命周期通过 `TaskbarManager` 管理。

| 类型 | 项目 |
|------|------|
| 属性（只读） | `Target` / `IsEmbedded` / `WindowHandle` |
| 属性（配置读写） | `AlignLeft` / `ClickThrough` / `DisplayMode` / `LargeMode` / `CompactMode` |
| 属性（样式读写） | `LabelColor` / `ValueColor` / `ItemSpacing` / `InnerSpacing` |
| 方法 | `Show()` / `Hide()` / `ForceRefresh()` / `Dispose()` |
| 事件 | `RightClicked` / `Clicked` / `DoubleClicked` / `HoverChanged` |

### 事件签名

| 事件 | 签名 | 触发时机 |
|------|------|---------|
| `Clicked` | `EventHandler` | 左键单击（双击时自动抑制误触） |
| `DoubleClicked` | `EventHandler` | 左键双击 |
| `RightClicked` | `EventHandler` | 右键按下 |
| `HoverChanged` | `EventHandler<bool>` | `true`=悬停触发(400ms延迟后)，`false`=鼠标离开 |

### 数据模型（src/PublicAPI.cs）

`PublicAPI.cs` 包含所有公共数据模型：

- **`TaskbarItem`** — 数据项：Label / Value / **LabelColor** / **ValueColor**（替换旧 Color）/ ShowLabel / **InnerSpacing**（替换 GapRegular/GapLarge）
- **`TaskbarStyle`** — 视觉样式三层继承：LabelColor（标签文字色）/ ValueColor（数值文字色）/ ItemSpacing（项间距）/ InnerSpacing（标签-值间距）
- **`TaskbarEmbedOptions`** — 行为配置（无样式继承）：DisplayMode / RefreshRate / ClickThrough / AlignLeft / LargeMode / CompactMode
- `RefreshRate` 枚举 — Fast(500ms) / Medium(1000ms) / Slow(2000ms)
- `TaskbarDisplayMode` 枚举 — SingleLine / DualLine

## 内部架构

### 模块依赖关系

```
TaskbarManager (管理器单例, IDisposable)
  └── TaskbarEmbedder (per-target 嵌入窗口)
        └── TaskbarForm (嵌入窗体，继承 Form)
        ├── TaskbarWinHelper (策略分发 + 句柄查找 + 系统主题/Win11居中/小组件检测)
        │     ├── ITaskbarStrategy (接口: IsReady / Attach / SetPosition / Restore / GetExpectedParent / HasInternalLayout)
        │     ├── TaskbarStrategyWin10 (挤占 MSTaskSwWClass)
        │     └── TaskbarStrategyWin11 (SetParent 挂载到 Shell_TrayWnd)
        ├── TaskbarBizHelper (布局定位 + 主题色切换)
        ├── HorizontalLayout (单行/双行布局计算 + DPI 缩放感知)
        ├── TaskbarRenderer (文字渲染 + 系统主题自适应 + 管道符 `|` 项间分隔)
        ├── ColorHelper (色名→Color 解析 + #hex 解析)
        └── TaskbarTooltipHelper (悬停检测引擎：坐标轮询 + 延迟回调)
```

### 核心文件职责

| 文件 | 职责 |
|------|------|
| `TaskbarForm.cs` | 嵌入窗口；管理定时器 Tick 循环（刷新→布局→重绘）、事件透传（Clicked/DoubleClicked/RightClicked/HoverChanged）、WndProc 拦截、Explorer 重启自动恢复、垂直任务栏检测与自动隐藏 |
| `TaskbarWinHelper.cs` | 根据 OS 版本选择策略；查找 `Shell_TrayWnd`/`Shell_SecondaryTrayWnd` 句柄（多显示器）；DPI / 主题 / Win11 居中任务栏 / 小组件宽度检测 |
| `TaskbarBizHelper.cs` | 布局定位与窗口位置计算（水平/垂直任务栏、Win11 居中偏移、小组件宽度偏移）；主题色自适应（浅色/深色自动跟随） |
| `TaskbarStrategyWin10.cs` | Win10：找到 `ReBarWindow32` 下的 `MSTaskSwWClass`，通过 `MoveWindow` 挤占空间 |
| `TaskbarStrategyWin11.cs` | Win11：`SetParent` 挂载到 `Shell_TrayWnd`，通过 `SetWindowPos` 定位 |
| `TaskbarRenderer.cs` | 标签+数值文字渲染；三层颜色继承（item → embed → 主题黑/白）；管道符 `|` 在同行的相邻项之间自动分隔（固定主题色，不跟随 LabelColor） |
| `HorizontalLayout.cs` | 三种布局模式：SingleLine（一行排列）、DualLineBalanced（紧凑：两行宽度平衡分割）、DualLineVA（整齐：奇偶分列+列宽对齐）；单一项强制单行；内容区左右内边距；DPI 缩放感知 |
| `ColorHelper.cs` | 9 色名→Color 字典（黑/白/红/橙/黄/绿/青/蓝/紫）+ #hex 解析；无效色名返回 null 表示跟随主题 |
| `TaskbarTooltipHelper.cs` | 悬停检测引擎。始终用坐标轮询（200ms）检测鼠标进入/离开，400ms 延迟后触发回调 |

### 关键设计决策

1. **`TaskbarManager` 管理器单例** + **`TaskbarEmbedder` per-target 实例**：`GetOrCreate()` 获取管理器，`Create(target)` 管理每个显示器
2. 数据源通过 **`Func<List<TaskbarItem>>` 回调**注入，无接口约定
3. **所有鼠标事件均为原始回调**，调用方在回调中自行决定 UI 行为
4. 跨进程互斥（仅 Win10）：管理器第一次创建时通过全局 Mutex 锁定，后续进程抛出异常；Win11 允许多进程共存
5. **Per-target 单例**：同一进程内 `Create(target)` 重复调用同一 target 返回已有实例
6. **Win10 策略**通过挤占 `MSTaskSwWClass` 腾出空间；**Win11 策略**通过 `SetParent` 挂载到 `Shell_TrayWnd`
7. 悬停检测始终使用坐标轮询（200ms），适应内嵌分层窗口的鼠标事件特性
8. 单击/双击防误触：双击时设 `_doubleClickFlag`，紧随的 `WM_LBUTTONUP` 匹配到标记后丢弃
9. **垂直任务栏自动隐藏**：检测到任务栏非水平时（`IsVertical()` 为 `true`），将嵌入窗口尺寸设为 0 并跳过渲染；任务栏恢复水平后下一轮 Tick 自动恢复正常显示
10. **多显示器支持**：`TaskbarWinHelper.FindHandles()` 通过 `Screen.DeviceName` 匹配，副显示器查找 `Shell_SecondaryTrayWnd`
11. **Win11 居中任务栏感知**：`IsCenterAligned()` 读取注册表 `TaskbarAl`，可正确补偿左/右偏移
12. **Win11 小组件宽度感知**：`GetWidgetsWidth()` 检测 `MicrosoftWindows.Client.WebExperience*` 包是否存在及 `TaskbarDa` 注册表值，自动预留空间
13. **管道符 `|` 项间分隔**：`TaskbarRenderer.Render()` 在同行相邻项之间自动渲染 `|` 分隔线，间距平分
14. **Config/Style 分离**：`TaskbarEmbedOptions` 仅含行为配置（无样式继承）；`TaskbarStyle` 统一管理视觉样式，三层继承（Manager.SetDefaultStyle → Create(style?) → Item 属性）
15. **字体/背景色固定跟随系统**：使用 `Microsoft YaHei UI` 默认字体（字号/加粗由 LargeMode 控制），背景色始终自动跟随系统主题
16. **内容区内边距代替窗口偏移**：窗口贴齐系统组件（0px 修正），通过 `HorizontalLayout.HorzPadding = 8` 在内容区左右各留 8px padding，保证靠左/靠右对齐时视觉均有呼吸空间

### Explorer 重启恢复

`TaskbarForm.Tick()` 每次循环检测任务栏句柄有效性。若无效且距上次检测 >2 秒，执行：
`FindHandles()` → `CreateHandle()`（若句柄已销毁） → `AttachToTaskbar()` → `CheckTheme(true)`（重设透明色键）