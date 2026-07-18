# TaskbarEmbed — Windows 任务栏嵌入库

从 [LiteMonitor](https://github.com/Diorser/LiteMonitor) 中提取的任务栏嵌入核心，封装为独立的 .NET 类库。

将自定义文本内容嵌入 Windows 10/11 任务栏中，提供窗口挂载、定时刷新、鼠标事件穿透等功能。

## 系统要求

- Windows 10 / 11（x64）
- .NET 8 SDK（仅构建时需要；发布时依赖 .NET 8 Desktop Runtime）

## 构建

```bash
# 构建核心库
dotnet build -c Release

# 发布 DemoApp 单文件（产出 dist/DemoApp.exe）
dotnet publish -c Release DemoApp/DemoApp.csproj
```

## 快速开始

```csharp
using TaskbarEmbed;

var mgr = TaskbarManager.GetOrCreate();

// 主显示器嵌入
var embed = mgr.Create(null, () => new List<TaskbarItem>
{
    new() { Label = "CPU", Value = "45 %" },
    new() { Label = "温度", Value = "92 °C", ValueColor = "红" },
    new() { Label = "内存", Value = "7.8 / 16 GB" },
});

// 订阅鼠标事件
embed.DoubleClicked += (_, _) => Process.Start("taskmgr");
embed.RightClicked += (_, _) => ShowMyMenu();
embed.HoverChanged += (_, e) => { if (e.Type == HoverType.MoveIn) ShowTip(e.CursorPosition); else if (e.Type == HoverType.MoveOut) HideTip(); };

Application.Run();
```

## 功能特性

- **多显示器支持**：通过 `Screen.DeviceName` 精准匹配显示器，副显示器自动查找 `Shell_SecondaryTrayWnd`，每个 target 独立管理
- **嵌入任务栏**：将窗口挂载到 `Shell_TrayWnd`（Win11）/ `ReBarWindow32`（Win10），支持多显示器副任务栏
- **跨进程互斥（Win10）**：挤占式嵌入只允许一个进程，通过命名 Mutex 互斥；Win11 多进程可共存
- **自动恢复**：检测 Explorer 重启，自动重新挂载
- **两种鼠标事件**：双击、右键——均为原始回调，调用方自行决定 UI 行为
- **悬停检测**：坐标轮询检测鼠标进入/离开，100ms 延迟触发回调，悬停中每 100ms 刷新坐标
- **点击穿透**：一键切换鼠标穿透模式
- **位置切换**：Win11 支持居左/居右；Win10 强制居右
- **三种布局**：单行 / 双行紧凑（内容平衡）/ 双行整齐（奇偶分列+列宽对齐）
- **大字模式**：一键切换字号 10 + 加粗，同时调整垂直内边距
- **紧凑模式**：双行模式下切换平衡分割 / 奇偶分列
- **自动刷新**：样式属性修改后立即 `ReRender`，无需等待计时器
- **9 色 + 自定义色**：内置 9 种色名（红橙黄绿青蓝紫黑白）+ 支持 #hex 自定义颜色
- **三层样式继承**：Manager 默认样式 → Embed 创建覆盖 → Item 级 per-item 覆盖，null = 继承上一层
- **管道符分隔**：同行项之间自动渲染 `|` 分隔线
- **垂直任务栏**：检测到任务栏非水平时自动隐藏嵌入窗口，恢复水平后自动重现
- **自动主题适配**：浅色/深色主题自动切换文字颜色
- **文字色/数值色独立配置**：每项标签色和数值色可分别设置
- **字体固定跟随系统**：使用 `Microsoft YaHei UI`，大小/粗细仅由大字模式控制
- **背景色自动跟随主题**：无配置接口，始终随系统浅色/深色主题切换

## API 参考

### `TaskbarManager`——管理器

单例类，管理所有 target（显示器）的嵌入窗口。

```csharp
var mgr = TaskbarManager.GetOrCreate();
```

| 方法 | 说明 |
|------|------|
| `GetOrCreate()` | 获取或创建管理器单例（静态） |
| `Create(target, dataSource, options?, style?)` | 创建或获取指定 target 的嵌入窗口 |
| `Get(target)` | 获取指定 target 的嵌入窗口（不存在返回 null） |
| `SetDefaultStyle(TaskbarStyle)` | 设置全局默认样式模板，仅影响之后创建的 embed |
| `DisposeAll()` | 释放所有嵌入窗口 |
| `Dispose()` | 释放管理器及所有资源（嵌入窗口 + Mutex + 清空静态引用） |

| 属性 | 说明 |
|------|------|
| `IsWin11` | 是否为 Windows 11（静态） |

**创建规则：**
- 每个 `target`（显示器设备名）进程内单例，重复 `Create` 同一 target 返回同一实例
- Win10 跨进程全局互斥，第二个进程抛出异常；Win11 允许多进程共存
- `target = null` 自动解析为主显示器设备名

### `TaskbarEmbedder`——嵌入窗口

每个 target 对应一个嵌入窗口，属性/事件直接操作。

| 类型 | 项目 |
|------|------|
| 属性（只读） | `Target` / `IsEmbedded` / `WindowHandle` |
| 属性（配置读写） | `AlignLeft` / `ClickThrough` / `DisplayMode` / `LargeMode` / `CompactMode` / `AutoRefresh` / `RefreshRate` |
| 属性（样式读写） | `LabelColor` / `ValueColor` / `ItemSpacing` / `InnerSpacing` |
| 方法 | `Show()` / `Hide()` / `ReRender()` / `Dispose()` |
| 事件 | `RightClicked` / `DoubleClicked` / `HoverChanged` |

#### 事件签名

| 事件 | 签名 | 触发时机 |
|------|------|---------|
| `DoubleClicked` | `EventHandler` | 左键双击 |
| `RightClicked` | `EventHandler` | 右键按下（WM_RBUTTONUP 触发） |
| `HoverChanged` | `EventHandler<HoverChangedEventArgs>` | MoveIn(进入即发)/MoveTo(悬停中每100ms)/MoveOut(离开) |

所有事件均为原始回调，调用方在回调中自行决定 UI 行为。参考 DempApp 使用示例。

### 数据模型

```csharp
// 视觉样式（三层继承：Manager → Create(style?) → Item 属性）
TaskbarStyle {
    string  LabelColor,     // 标签色 — null 转为 "auto"（管理器层不留 null）
    string  ValueColor,     // 数值色 — null 转为 "auto"（管理器层不留 null）
    int?    ItemSpacing,    // 项间距 — null = 6
    int?    InnerSpacing,   // 标签-值间距 — null = 6
}

// 任务栏显示项
TaskbarItem {
    string? Label,          // 标签文字
    string? Value,          // 数值文字
    string? LabelColor,     // 标签色 — null = 继承 embed.LabelColor
    string? ValueColor,     // 数值色 — null = 继承 embed.ValueColor
    bool ShowLabel = true,  // 是否显示标签
    int? InnerSpacing,      // 标签-值间距 — null = 继承 embed.InnerSpacing
}

enum RefreshRate { UltraFast=200, Fast=500, Balanced=1000, Slow=2000, UltraSlow=5000, Manual=0 }
enum TaskbarDisplayMode { SingleLine, DualLine }

// 行为配置（无样式继承）
TaskbarEmbedOptions {
    DisplayMode = DualLine,     // 显示模式
    RefreshRate = Balanced,     // 刷新速率
    ClickThrough = false,       // 鼠标穿透
    AlignLeft = true,           // 靠左（Win10 自动 false）
    LargeMode = false,          // 大字模式（字号 10 + 加粗）
    CompactMode = false,        // 紧凑模式
}
```

### 色值解析链

```
item.LabelColor → embed.LabelColor → "auto" → 主题黑/白
item.ValueColor → embed.ValueColor → "auto" → 主题黑/白
```

- `null` = 继承上层 item → embed（mgr 和 embed 层不保留 null，创建时已固化为 "auto"）
- `"auto"` = 停止继承，直接跟随主题（浅色深灰、深色近白）
- 无效色名自动降级到主题色

### 颜色系统

支持 9 种内置色名 + 任意 #hex 颜色：

| 色名 | 色值 | 色名 | 色值 |
|------|------|------|------|
| 黑 | `#1C1C1C` | 白 | `#FCFCFC` |
| 红 | `#FC2C6C` | 橙 | `#FC6C2C` |
| 黄 | `#FCFC2C` | 绿 | `#2CCC2C` |
| 青 | `#1CFCFC` | 蓝 | `#2CACFC` |
| 紫 | `#CC2CFC` | | |

### Win10 vs Win11

| 特征 | Win10 | Win11 |
|------|-------|-------|
| 嵌入机制 | 挤占 `MSTaskSwWClass` 腾出空间 | `SetParent` 挂载到 `Shell_TrayWnd` |
| 靠左对齐 | ❌ 强制居右 | ✅ 可切换 |
| 垂直任务栏 | ❌ 自动隐藏 | ❌ 自动隐藏 |
| 多进程共存 | ❌ 互斥 | ✅ 允许多进程 |

## 设计理念

两个核心类：`TaskbarManager`（管理器单例）和 `TaskbarEmbedder`（per-target 嵌入窗口）。管理器管理生命周期，嵌入窗口提供属性/事件。数据源通过 Lambda 注入，所有交互行为通过事件回调自定义。

样式采用三层继承：`Manager.SetDefaultStyle → Create(style?) 覆盖 → Item 属性覆盖`，null 值表示继承上一层。行为配置（`TaskbarEmbedOptions`）各层独立，无继承。

