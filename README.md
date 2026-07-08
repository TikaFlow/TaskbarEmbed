# TaskbarEmbed — Windows 任务栏嵌入库

从 [LiteMonitor](https://github.com/Diorser/LiteMonitor) 中提取的任务栏嵌入核心，封装为独立的 .NET 类库。

将自定义内容嵌入 Windows 10/11 任务栏中，提供窗口挂载、定位、点击穿透、悬浮浮窗等功能。

## 功能特性

- **嵌入任务栏**：将窗口挂载到 `Shell_TrayWnd` (Win11) / `ReBarWindow32` (Win10)
- **跨进程互斥**：通过命名 Mutex 确保系统全局只有一个嵌入者
- **自动恢复**：检测 Explorer 重启，自动重新挂载；进程退出时自动清理
- **位置切换**：
  - **Win11**：支持居左/居右；自动检测任务栏居中对齐状态
  - **Win10**：自动禁用居左选项，强制居右
- **鼠标穿透**：一键切换，穿透模式使用坐标轮询检测 Hover
- **悬浮浮窗**：Hover 延迟显示（400ms），支持分组数据展示
- **右键菜单**：事件驱动，自由添加自定义菜单项
- **多显示器**：支持目标显示器选择
- **垂直任务栏**：支持垂直任务栏布局

## 系统要求

- Windows 10 / 11（x64）
- .NET 8 SDK（仅构建时需要；发布时依赖 .NET 8 Desktop Runtime）

## 构建

```bash
# 构建核心库（产出 src/bin/Release/net8.0-windows/TaskbarEmbed.dll）
dotnet build -c Release

# 发布 DemoApp 单文件（产出 dist/DemoApp.exe，无额外 json 依赖）
dotnet publish -c Release DemoApp/DemoApp.csproj
```

## 最小示例

```csharp
using TaskbarEmbed;
using System.Diagnostics;

var embed = TaskbarEmbedder.Create(
    dataSource: () => new List<TaskbarItem>
    {
        new() { Label = "CPU", Value = "45%", ColorState = TaskbarItemColor.Normal },
        new() { Label = "MEM", Value = "62%" },
    });

embed.ClickThrough = true;
embed.BuildContextMenu += (s, e) =>
{
    e.Items.Add(new TaskbarMenuItem { Text = "退出", Click = (_, _) => embed.Dispose() });
};

Application.Run();
```

## 设计理念

整个库只有一个入口类 `TaskbarEmbedder`，没有任何管理器接口、Provider 接口、窗口句柄等抽象。

```
                系统全局（跨进程）
    ┌──────────────────────────────────┐
    │  命名 Mutex: TaskbarEmbed_Lock   │  ← 谁先拿到谁嵌入
    └──────────────────────────────────┘
                     │ 进程 A 持有
            ┌────────┴────────┐
            │  TaskbarEmbedder│  ← 唯一公共类
            │  Create() 静态  │
            │  Dispose()      │
            └────────┬────────┘
                     │ 一个嵌入窗口
              ┌──────┴──────┐
              │  TaskbarForm │  ← internal
              └─────────────┘
```

- 同进程第二次调用 `Create()` 返回同一实例
- 跨进程第二个调用者抛出 `InvalidOperationException`

## API 参考

### `TaskbarEmbedder`——唯一公共类

#### 创建

| 方法 | 说明 |
|------|------|
| `Create(dataSource, options?, tooltipSource?)` | 创建嵌入器（全局唯一） |
| `IsWin11` | 是否为 Windows 11（静态属性） |

异常：`InvalidOperationException` — 已被其他进程占用。

#### 属性

| 属性 | 说明 |
|------|------|
| `IsEmbedded` | 是否已嵌入 |
| `AlignLeft` | Win11 切换居左/居右；Win10 无效 |
| `ClickThrough` | 鼠标穿透 |
| `TooltipEnabled` | 悬浮浮窗 |
| `DisplayMode` | 显示模式（SingleLine / DualLine） |

#### 事件

| 事件 | 说明 |
|------|------|
| `BuildContextMenu` | 右键菜单，添加 `TaskbarMenuItem` |
| `DoubleClicked` | 鼠标双击 |

#### 方法

| 方法 | 说明 |
|------|------|
| `Show()` / `Hide()` | 显示/隐藏窗口 |
| `ForceRefresh()` | 强制刷新 |
| `Dispose()` | 恢复任务栏 + 释放互斥锁 |

### 数据模型

```csharp
// 任务栏显示项
TaskbarItem { Label?, Value?, ColorState, HideLabel }

// 浮窗分组
TooltipGroup { Name?, Items }
TooltipItem { Label?, Value?, ColorHex? }

// 配置
TaskbarEmbedOptions {
    RefreshIntervalMs = 1000,    // 刷新间隔
    ClickThrough = false,       // 鼠标穿透
    TooltipEnabled = true,      // 悬浮浮窗
    AlignLeft = true,           // 靠左（Win10 自动 false）
    ManualOffset = 0,           // 偏移量
    TargetMonitor = null,       // 目标显示器
    Font, Colors,               // 字体与颜色
    DisplayMode = DualLine,     // 显示模式
}

// 菜单项
TaskbarMenuItem { Text, Click, IsSeparator }
```

### 交互流程图

```
Create(dataSource, options)
  │
  ├─ [同进程已有实例] → 返回已有实例
  │
  ├─ [Mutex 被其他进程持有] → throw InvalidOperationException
  │
  └─ [正常] → 创建嵌入窗口 ─┬─ Show()
                            ├─ Tick() 循环 ── dataSource() ── 刷新显示
                            ├─ OnMouseUp ── BuildContextMenu 事件
                            ├─ OnDoubleClick ── DoubleClicked 事件
                            └─ Dispose() ── RestoreTaskbar() + Mutex.Release()
```

## 项目结构

```
TaskbarEmbed/
├── TaskbarEmbed.sln
├── TaskbarEmbed.csproj            # 📦 类库项目文件
├── src/                           # 核心库源码
│   ├── TaskbarEmbedder.cs         # 🎯 唯一公共类
│   ├── PublicAPI.cs               # 数据模型
│   └── Internal/
│       ├── TaskbarForm.cs         # 嵌入窗体
│       ├── TaskbarWinHelper.cs    # 策略工厂
│       ├── TaskbarBizHelper.cs    # 布局定位
│       ├── ITaskbarStrategy.cs    # 策略接口
│       ├── TaskbarStrategyWin10.cs# Win10 挤占
│       ├── TaskbarStrategyWin11.cs# Win11 挂载
│       ├── TaskbarRenderer.cs     # 文字渲染
│       ├── HorizontalLayout.cs    # 布局计算
│       ├── TaskbarTooltipHelper.cs# 浮窗控制
│       └── LiteTooltipForm.cs     # 浮窗窗体
├── DemoApp/                       # 🖥 演示程序
│   ├── DemoApp.csproj
│   └── Program.cs
├── README.md
└── CLAUDE.md
```

## Win10 vs Win11

| 特征 | Win10 | Win11 |
|------|-------|-------|
| 机制 | 挤占 MSTaskSwWClass | SetParent 挂载 |
| 靠左 | ❌ 强制居右 | ✅ 可切换 |
| 跨进程互斥 | ✅ 命名 Mutex | ✅ 命名 Mutex |

## License

MIT（继承自 LiteMonitor）