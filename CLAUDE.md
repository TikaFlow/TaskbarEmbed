# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概述

从 [LiteMonitor](https://github.com/Diorser/LiteMonitor) 中抽取"内嵌到任务栏"部分功能形成的独立 .NET 8 类库，提供 DLL 让其他程序调用以在 Windows 10/11 任务栏中输出信息。

## 项目结构

```
TaskbarEmbed/
├── TaskbarEmbed.sln
├── TaskbarEmbed.csproj       # 核心库项目文件
├── src/                       # 核心库源码
│   ├── TaskbarManager.cs      # 管理器（单例，跨 target 管理）
├── TaskbarEmbedder.cs     # 嵌入窗口（每个 target 一个实例）
│   ├── PublicAPI.cs           # 数据模型（TaskbarItem, 选项, 配置）
│   ├── GlobalUsings.cs
│   └── Internal/              # 内部实现
│       ├── TaskbarForm.cs     # 嵌入窗体（事件透传, 定时刷新, 悬停/点击/右键检测）
│       ├── TaskbarWinHelper.cs # 策略分发 + 句柄查找 + 系统主题检测
│       ├── TaskbarBizHelper.cs # 主题色切换 + 窗口定位
│       ├── ITaskbarStrategy.cs # 策略接口
│       ├── TaskbarStrategyWin10.cs # Win10：挤占 MSTaskSwWClass
│       ├── TaskbarStrategyWin11.cs # Win11：SetParent 挂载到 Shell_TrayWnd
│       ├── TaskbarRenderer.cs # 文字渲染（双色 + 系统主题自适应）
│       ├── HorizontalLayout.cs # 单行/双行布局计算（平衡分割/奇偶分列）
│       ├── ColorHelper.cs     # 色名→Color 解析（9 色 + #hex）
│       ├── TaskbarTooltipHelper.cs # 悬停检测引擎（坐标轮询 + 延迟回调）
│       └── NativeMethods.cs   # Win32 P/Invoke 声明
├── DemoApp/                   # 演示程序
│   ├── DemoApp.csproj
│   └── Program.cs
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

mgr.Dispose(primary);   // 释放单个
mgr.DisposeAll();       // 释放全部
```

### 创建规则

- `GetOrCreate()` 返回管理器单例
- 每个 `target`（显示器设备名）进程内单例，重复 `Create` 同一 target 返回已有实例
- 跨进程：Win10 通过全局命名 Mutex 互斥，第二个进程抛出异常；Win11 允许多进程共存
- `target = null` 自动解析为主显示器设备名

### `TaskbarManager` API

| 类型 | 项目 |
|------|------|
| 静态 | `GetOrCreate()` / `IsWin11` |
| 管理 | `Create(target, dataSource, options?)` / `Get(target)` |
| 生命周期 | `Show(embed)` / `Hide(embed)` / `ForceRefresh(embed)` / `Dispose(embed)` / `DisposeAll()` |

### `TaskbarEmbedder` — 嵌入窗口

每个 target 对应一个实例，定义在 `src/TaskbarEmbedder.cs`。属性/事件直接操作，生命周期通过 `TaskbarManager` 管理。

| 类型 | 项目 |
|------|------|
| 属性 | `Target` / `IsEmbedded` / `AlignLeft` / `ClickThrough` / `DisplayMode` / `LargeMode` / `CompactMode` / `WindowHandle` |
| 事件 | `RightClicked` / `Clicked` / `DoubleClicked` / `HoverChanged` |

### 事件签名

| 事件 | 签名 | 触发时机 |
|------|------|---------|
| `Clicked` | `EventHandler` | 左键单击（双击时自动抑制误触） |
| `DoubleClicked` | `EventHandler` | 左键双击 |
| `RightClicked` | `EventHandler` | 右键按下 |
| `HoverChanged` | `EventHandler<bool>` | `true`=悬停触发(400ms延迟后)，`false`=鼠标离开 |

### 数据模型（src/PublicAPI.cs）

- `TaskbarItem` — Label / Value / Color（色名或#hex）/ ShowLabel / GapRegular / GapLarge
- `TaskbarEmbedOptions` — DisplayMode / RefreshRate / ClickThrough / AlignLeft / LargeMode / CompactMode
- `RefreshRate` 枚举 — Fast(500ms) / Medium(1000ms) / Slow(2000ms)
- `TaskbarDisplayMode` 枚举 — SingleLine / DualLine

## 内部架构

### 模块依赖关系

```
TaskbarManager (管理器单例)
  └── TaskbarEmbedder (per-target 嵌入窗口)
        └── TaskbarForm (嵌入窗体，继承 Form)
        ├── TaskbarWinHelper (策略分发 + 句柄查找 + 系统主题检测)
        │     ├── ITaskbarStrategy (接口)
        │     ├── TaskbarStrategyWin10 (挤占 MSTaskSwWClass)
        │     └── TaskbarStrategyWin11 (SetParent 挂载到 Shell_TrayWnd)
        ├── TaskbarBizHelper (布局定位)
        ├── HorizontalLayout (单行/双行布局计算)
        ├── TaskbarRenderer (文字渲染 + 系统主题自适应)
        ├── ColorHelper (色名→Color 解析)
        └── TaskbarTooltipHelper (悬停检测引擎：坐标轮询 + 延迟回调)
```

### 核心文件职责

| 文件 | 职责 |
|------|------|
| `TaskbarForm.cs` | 嵌入窗口；管理定时器 Tick 循环（刷新→布局→重绘）、事件透传（Clicked/DoubleClicked/RightClicked/HoverChanged）、WndProc 拦截、Explorer 重启自动恢复 |
| `TaskbarWinHelper.cs` | 根据 OS 版本选择策略；查找 `Shell_TrayWnd` 句柄；DPI / 主题 / 小部件宽度检测 |
| `TaskbarBizHelper.cs` | 主题色切换（浅色/深色自适应）；窗口位置与大小计算 |
| `TaskbarStrategyWin10.cs` | Win10：找到 `ReBarWindow32` 下的 `MSTaskSwWClass`，通过 `MoveWindow` 挤占空间 |
| `TaskbarStrategyWin11.cs` | Win11：`SetParent` 挂载到 `Shell_TrayWnd`，通过 `SetWindowPos` 定位 |
| `TaskbarRenderer.cs` | 双色文字渲染（标签左对齐灰字 + 数值右对齐颜色字）；`|` 管道符分隔；系统主题颜色 vs 自定义颜色 |
| `HorizontalLayout.cs` | 三种布局模式：SingleLine（一行排列）、DualLineBalanced（紧凑：两行宽度平衡）、DualLineVA（整齐：奇偶分列+列宽对齐）；单一项强制单行；管道符预留给 `|` 分隔 |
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

### Explorer 重启恢复

`TaskbarForm.Tick()` 每次循环检测任务栏句柄有效性。若无效且距上次检测 >2 秒，执行：
`FindHandles()` → `CreateHandle()`（若句柄已销毁） → `AttachToTaskbar()` → `CheckTheme(true)`（重设透明色键）