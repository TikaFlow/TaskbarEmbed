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
    new() { Label = "温度", Value = "92 °C", Color = "红" },
    new() { Label = "内存", Value = "7.8 / 16 GB" },
});

// 订阅鼠标事件
embed.Clicked += (_, _) => Console.WriteLine("单击");
embed.DoubleClicked += (_, _) => Process.Start("taskmgr");
embed.RightClicked += (_, _) => ShowMyMenu();
embed.HoverChanged += (_, hovering) => { if (hovering) ShowTip(); else HideTip(); };

Application.Run();
```

## 功能特性

- **嵌入任务栏**：将窗口挂载到 `Shell_TrayWnd`（Win11）/ `ReBarWindow32`（Win10），支持多显示器副任务栏
- **跨进程互斥（Win10）**：挤占式嵌入只允许一个进程，通过命名 Mutex 互斥；Win11 多进程可共存
- **自动恢复**：检测 Explorer 重启，自动重新挂载
- **三种鼠标事件**：单击、双击、右键——均为原始回调，调用方自行决定 UI 行为
- **悬停检测**：坐标轮询检测鼠标进入/离开，400ms 延迟触发回调
- **点击穿透**：一键切换鼠标穿透模式
- **位置切换**：Win11 支持居左/居右；Win10 强制居右
- **手动偏移**：手动微调嵌入位置（px）
- **三种布局**：单行 / 双行紧凑（内容平衡）/ 双行整齐（奇偶分列+列宽对齐）
- **大字模式**：一键切换字号 10 + 加粗，同时调整垂直内边距
- **紧凑模式**：双行模式下切换平衡分割 / 奇偶分列
- **自定义颜色**：支持自定义背景色及标签文字色
- **9 色 + 自定义色**：内置9种色名（红橙黄绿青蓝紫黑白）+ 支持 #hex 自定义颜色
- **管道符分隔**：同行项之间自动渲染 `|` 分隔线
- **垂直任务栏**：任务栏在屏幕左侧/右侧时自动适配布局（Win10；Win11 暂不支持）
- **自动主题适配**：浅色/深色主题自动切换文字配色

## API 参考

### `TaskbarManager`——管理器

单例类，管理所有 target（显示器）的嵌入窗口。

```csharp
var mgr = TaskbarManager.GetOrCreate();
```

| 方法 | 说明 |
|------|------|
| `GetOrCreate()` | 获取或创建管理器单例（静态） |
| `Create(target, dataSource, options?)` | 创建或获取指定 target 的嵌入窗口 |
| `Get(target)` | 获取指定 target 的嵌入窗口（不存在返回 null） |
| `Show(embed)` | 显示嵌入窗口 |
| `Hide(embed)` | 隐藏嵌入窗口 |
| `ForceRefresh(embed)` | 强制刷新嵌入窗口 |
| `Dispose(embed)` | 释放指定嵌入窗口 |
| `DisposeAll()` | 释放所有嵌入窗口 |

| 属性 | 说明 |
|------|------|
| `IsWin11` | 是否为 Windows 11（静态） |

**创建规则：**
- 每个 `target`（显示器设备名）进程内单例，重复 `Create` 同一 target 返回同一实例
- Win10 跨进程全局互斥，第二个进程抛出异常；Win11 允许多进程共存
- `target = null` 自动解析为主显示器设备名

### `TaskbarEmbedder`——嵌入窗口

每个 target 对应一个嵌入窗口，属性/事件直接操作，生命周期通过 `TaskbarManager` 管理。

#### 属性

| 属性 | 类型 | 说明 |
|------|------|------|
| `Target` | `string` | 显示器设备名 |
| `IsEmbedded` | `bool` | 是否已嵌入 |
| `AlignLeft` | `bool` | Win11 居左/居右；Win10 无效 |
| `ClickThrough` | `bool` | 鼠标穿透开关 |
| `DisplayMode` | `TaskbarDisplayMode` | 当前显示模式 |
| `LargeMode` | `bool` | 大字模式（字号10+加粗） |
| `CompactMode` | `bool` | 紧凑模式（false=整齐，true=紧凑） |
| `WindowHandle` | `IntPtr` | 嵌入窗体句柄 |

#### 事件

| 事件 | 签名 | 说明 |
|------|------|------|
| `Clicked` | `EventHandler` | 左键单击（双击时自动抑制误触） |
| `DoubleClicked` | `EventHandler` | 左键双击 |
| `RightClicked` | `EventHandler` | 右键按下 |
| `HoverChanged` | `EventHandler<bool>` | `true`=悬停触发(延迟400ms)，`false`=鼠标离开 |

所有事件均为原始回调，调用方在回调中自行决定 UI 行为。

### 数据模型

```csharp
// 任务栏显示项
TaskbarItem {
    string? Label,          // 标签文字
    string? Value,          // 数值文字
    string? Color,          // 颜色 — 色名(红/橙/黄/绿/青/蓝/紫/黑/白)或#hex；null/"auto"=跟随主题
    bool ShowLabel = true,  // 是否显示标签
    int? GapRegular,        // 常规模式标签与数值间距（需与 GapLarge 同时设置）
    int? GapLarge,          // 大字模式标签与数值间距（需>=GapRegular）
}

// 颜色配置（可选，通过 TaskbarEmbedOptions.Colors 注入）
TaskbarColorConfig {
    string? BackgroundHex,   // 背景色 #hex（null = 自动跟随系统主题）
    string? LabelColor = "auto",  // 标签色 — "auto"、色名 或 #hex
}

// 刷新速率
enum RefreshRate { Fast=500, Medium=1000, Slow=2000 }

// 显示模式
enum TaskbarDisplayMode { SingleLine, DualLine }

// 嵌入选项
TaskbarEmbedOptions {
    RefreshRate = Medium,       // 刷新速率
    DisplayMode = DualLine,     // 显示模式
    ClickThrough = false,       // 鼠标穿透
    AlignLeft = true,           // 靠左（Win10 自动 false）
    LargeMode = false,          // 大字模式（字号10+加粗）
    CompactMode = false,        // 紧凑模式
    ManualOffset = 0,           // 手动偏移（px）
    TargetMonitor = null,       // 目标显示器（null = 主显示器）
    Colors = null,              // 颜色配置（TaskbarColorConfig）
}
```

### 颜色系统

支持 9 种内置色名 + 任意 #hex 颜色：

| 色名 | 色值 | 色名 | 色值 |
|------|------|------|------|
| 黑 | `#131313` | 白 | `#F9F9F9` |
| 红 | `#FF1B6A` | 橙 | `#FF6F1B` |
| 黄 | `#FFD81B` | 绿 | `#2AFF1B` |
| 青 | `#1BE9FF` | 蓝 | `#1BA2FF` |
| 紫 | `#A01BFF` | | |

设置 `Color = "auto"` 或 `null` 时，数值颜色跟随标签文字色（即主题自适应）。

### 标签文字色

通过 `TaskbarColorConfig.LabelColor` 配置（默认 `"auto"`）：
- `"auto"` 或 `null` → 跟随系统主题（浅色近黑、深色近白）
- 色名或 `#hex` → 固定颜色，不受主题切换影响

### 背景色

通过 `TaskbarColorConfig.BackgroundHex` 配置：
- `null` → 自适应跟随系统主题
- `#hex` 值 → 固定纯色背景

### Win10 vs Win11

| 特征 | Win10 | Win11 |
|------|-------|-------|
| 嵌入机制 | 挤占 `MSTaskSwWClass` 腾出空间 | `SetParent` 挂载到 `Shell_TrayWnd` |
| 靠左对齐 | ❌ 强制居右 | ✅ 可切换 |
| 垂直任务栏 | ✅ 支持 | ❌ 暂不支持 |
| 多进程共存 | ❌ 互斥 | ✅ 允许多进程 |

## 设计理念

两个核心类：`TaskbarManager`（管理器单例）和 `TaskbarEmbedder`（per-target 嵌入窗口）。管理器管理生命周期，嵌入窗口提供属性/事件。数据源通过 Lambda 注入，所有交互行为通过事件回调自定义。

## License

MIT（继承自 LiteMonitor）