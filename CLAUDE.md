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
│   ├── TaskbarEmbedder.cs     # 🎯 唯一公共入口类
│   ├── PublicAPI.cs           # 数据模型
│   ├── GlobalUsings.cs
│   └── Internal/              # 内部实现
│       ├── TaskbarForm.cs
│       ├── TaskbarWinHelper.cs
│       ├── TaskbarBizHelper.cs
│       ├── ITaskbarStrategy.cs
│       ├── TaskbarStrategyWin10.cs
│       ├── TaskbarStrategyWin11.cs
│       ├── TaskbarRenderer.cs
│       ├── HorizontalLayout.cs
│       ├── TaskbarTooltipHelper.cs
│       ├── LiteTooltipForm.cs
│       └── NativeMethods.cs
├── DemoApp/                   # 演示程序
│   ├── DemoApp.csproj
│   └── Program.cs
├── README.md
└── CLAUDE.md
```

## 构建命令

```bash
# 构建核心库（产出 TaskbarEmbed.dll）
dotnet build -c Release TaskbarEmbed.csproj

# 构建整个解决方案
dotnet build -c Release

# 发布 DemoApp 单文件（产出 dist/DemoApp.exe，无需 json / 额外 dll）
dotnet publish -c Release DemoApp/DemoApp.csproj

# 运行 DemoApp（调试用）
cd DemoApp && dotnet run -c Release
```

- 目标框架 `net8.0-windows`，平台目标 `x64`
- 依赖 .NET 8 Desktop Runtime

## 入口类：`TaskbarEmbedder`

唯一公共类，定义在 `src/TaskbarEmbedder.cs`。通过静态工厂方法 `Create` 创建：

```csharp
var embed = TaskbarEmbedder.Create(
    dataSource: () => new List<TaskbarItem> { /* ... */ },
    options: new TaskbarEmbedOptions { /* ... */ },
    tooltipSource: () => GetTooltipGroups());
```

### 创建规则

- 同进程第二次调用 `Create()` 返回同一实例
- 跨进程第二个调用者抛出 `InvalidOperationException`
- 全局互斥通过命名 Mutex `Global\TaskbarEmbed_InstanceLock` 实现

### 公共 API

| 类型 | 项目 |
|------|------|
| 属性 | `IsEmbedded` / `AlignLeft` / `ClickThrough` / `TooltipEnabled` / `DisplayMode` |
| 事件 | `BuildContextMenu` / `DoubleClicked` |
| 方法 | `Show()` / `Hide()` / `ForceRefresh()` / `Dispose()` |
| 静态 | `IsWin11` |

### 数据模型（src/PublicAPI.cs）

- `TaskbarItem` — Label / Value / ColorState（Normal/Warning/Critical）/ HideLabel
- `TaskbarEmbedOptions` — DisplayMode / RefreshIntervalMs / ClickThrough / TooltipEnabled / AlignLeft / ManualOffset / TargetMonitor / Font / Colors
- `TaskbarFontConfig` / `TaskbarColorConfig` — 字体与颜色自定义
- `TooltipGroup` / `TooltipItem` — 悬浮浮窗分组数据
- `TaskbarMenuItem` / `TaskbarMenuEventArgs` — 右键菜单模型
- `TaskbarDisplayMode` — SingleLine（单行）/ DualLine（双行，默认）

## 内部架构

### 模块依赖关系

```
TaskbarEmbedder (公共入口)
  └── TaskbarForm (嵌入窗体，继承 Form)
        ├── TaskbarWinHelper (策略分发 + 句柄查找 + 系统主题检测)
        │     ├── ITaskbarStrategy (接口)
        │     ├── TaskbarStrategyWin10 (挤占 MSTaskSwWClass)
        │     └── TaskbarStrategyWin11 (SetParent 挂载到 Shell_TrayWnd)
        ├── TaskbarBizHelper (布局定位 + 多显示器 + 垂直任务栏适配)
        ├── HorizontalLayout (单行/双行布局计算)
        ├── TaskbarRenderer (文字渲染 + 主题自适应配色)
        └── TaskbarTooltipHelper (悬浮浮窗)
              └── LiteTooltipForm (浮窗窗体)
```

### 核心文件职责

| 文件 | 职责 |
|------|------|
| `TaskbarForm.cs` | 嵌入窗口；管理定时器 Tick 循环、事件透传、窗口过程拦截 |
| `TaskbarWinHelper.cs` | 根据 OS 版本选择策略；查找 `Shell_TrayWnd` 句柄；DPI / 主题 / 小部件宽度检测 |
| `TaskbarBizHelper.cs` | 主题色切换（浅色/深色自适应 vs 自定义颜色）；窗口位置与大小计算；垂直任务栏适配 |
| `TaskbarStrategyWin10.cs` | Win10：找到 `ReBarWindow32` 下的 `MSTaskSwWClass`，通过 `MoveWindow` 挤占空间 |
| `TaskbarStrategyWin11.cs` | Win11：`SetParent` 挂载到 `Shell_TrayWnd`，通过 `SetWindowPos` 定位 |
| `TaskbarRenderer.cs` | 双色文字渲染（标签左对齐灰字 + 数值右对齐颜色字）；系统主题颜色 vs 自定义颜色 |
| `HorizontalLayout.cs` | SingleLine 模式所有项一行排列；DualLine 模式自动找最佳分割点均衡两行宽度 |
| `TaskbarTooltipHelper.cs` | Hover 400ms 延迟显示；鼠标穿透模式下通过每 500ms 坐标轮询替代事件驱动 |
| `LiteTooltipForm.cs` | 深色背景悬浮浮窗，支持分组显示和自定义色值 |
| `NativeMethods.cs` | Win32 P/Invoke 声明 |

## 关键设计决策

1. **静态工厂方法**替代构造函数，`Create()` 内部处理单例逻辑和 Mutex 获取
2. 数据源通过 **`Func<List<TaskbarItem>>` 回调**注入，不定义接口
3. 右键菜单通过 **`BuildContextMenu` 事件**扩展，默认提供一个"退出"项
4. 跨进程互斥 **不杀死** 已有进程，抛出 `InvalidOperationException`
5. 字体颜色自适应检测 Windows 浅色/深色主题，也支持自定义颜色
6. **Win10 策略**通过挤占 `MSTaskSwWClass` 腾出空间；**Win11 策略**通过 `SetParent` 挂载到 `Shell_TrayWnd`