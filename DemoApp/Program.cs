using System.Diagnostics;
using TaskbarEmbed;

namespace DemoApp;

internal static class Program
{
    private static TaskbarEmbedder? _embed;
    private static SynchronizationContext? _uiCtx;
    private static bool _running = true;
    private static string _feedback = "";
    private static DateTime _feedbackTime;
    private static int _refreshCount;
    private static string _lastOutput = "";

    // 颜色轮询（7 色循环）
    private static readonly string[] _colorCycle = { "红", "橙", "黄", "绿", "青", "蓝", "紫" };
    private static int _colorIndex;

    [STAThread]
    static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try { Console.CursorVisible = false; } catch { }
        try { Console.Title = "TaskbarEmbed 演示"; } catch { }

        ApplicationConfiguration.Initialize();
        _uiCtx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        new Thread(InputLoop) { IsBackground = true }.Start();

        DoUi(CmdEmbed);
        DoUi(Render);

        Application.Run();
        _running = false;
        _embed?.Dispose();
    }

    // ═══════════════════════ 按键循环 ═══════════════════════

    private static void InputLoop()
    {
        while (_running)
        {
            try { while (!Console.KeyAvailable) Thread.Sleep(80); }
            catch { Thread.Sleep(500); continue; }

            switch (Console.ReadKey(true).Key)
            {
                case ConsoleKey.E:   DoUi(CmdEmbed); break;
                case ConsoleKey.R:   DoUi(CmdRemove); break;
                case ConsoleKey.F:   DoUi(CmdRefresh); break;
                case ConsoleKey.P:   DoUi(() => CmdToggle("鼠标穿透",   e => e.ClickThrough = !e.ClickThrough)); break;
                case ConsoleKey.L:   DoUi(() => CmdToggle("靠左对齐",   e => e.AlignLeft = !e.AlignLeft)); break;
                case ConsoleKey.T:   DoUi(() => CmdToggle("悬浮浮窗",   e => e.TooltipEnabled = !e.TooltipEnabled)); break;
                case ConsoleKey.D:   DoUi(CmdToggleDisplayMode); break;
                case ConsoleKey.B:   DoUi(() => CmdToggle("大字模式",   e => e.LargeMode = !e.LargeMode)); break;
                case ConsoleKey.V:   DoUi(CmdCompactMode); break;
                case ConsoleKey.X:   DoUi(CmdCycleColor); break;
                case ConsoleKey.C:   DoUi(CmdShowMenu); break;
                case ConsoleKey.Q:   _running = false; DoUi(() => Application.Exit()); break;
                default:             DoUi(() => Feedback("未知按键")); break;
            }
            DoUi(Render);
        }
    }

    // ═══════════════════════ 命令 ═══════════════════════

    private static void CmdEmbed()
    {
        if (_embed is { IsEmbedded: true })
        {
            Feedback("已经嵌入，无需重复操作");
            return;
        }

        try
        {
            _embed = TaskbarEmbedder.Create(
                dataSource: GetDataItems,
                options: new TaskbarEmbedOptions
                {
                    RefreshRate = RefreshRate.Medium,
                    AlignLeft = true,
                    ClickThrough = false,
                    TooltipEnabled = true,
                    DisplayMode = TaskbarDisplayMode.DualLine,
                },
                tooltipSource: GetTooltipGroups);

            _embed.BuildContextMenu += (s, e) =>
            {
                e.Items.Insert(0, new TaskbarMenuItem { Text = "任务管理器",
                    Click = (_, _) => Process.Start("taskmgr") });
                e.Items.Insert(1, new TaskbarMenuItem { IsSeparator = true });
            };
            _embed.Clicked += (_, _) => Feedback("单击事件触发 ✅");
            _embed.DoubleClicked += (_, _) =>
            {
                Feedback("双击触发 → 打开任务管理器");
                Process.Start("taskmgr");
            };

            Feedback($"✅ 嵌入成功 (PID: {Environment.ProcessId})");
        }
        catch (InvalidOperationException ex)
        {
            Feedback($"❌ {ex.Message}");
        }
    }

    private static void CmdRemove()
    {
        if (_embed == null) { Feedback("尚未嵌入"); return; }
        _embed.Dispose();
        _embed = null;
        Feedback("已移除");
    }

    private static void CmdRefresh()
    {
        if (_embed == null) { Feedback("尚未嵌入"); return; }
        _refreshCount++;
        _embed.ForceRefresh();
        Feedback($"已强制刷新 #{_refreshCount}");
    }

    private static void CmdToggle(string name, Action<TaskbarEmbedder> toggle)
    {
        if (_embed == null) { Feedback($"尚未嵌入，无法切换{name}"); return; }

        if (name == "靠左对齐" && !TaskbarEmbedder.IsWin11)
        {
            Feedback("❌ 靠左对齐仅支持 Windows 11");
            return;
        }

        toggle(_embed);
        var val = name switch
        {
            "鼠标穿透" => _embed.ClickThrough ? "开" : "关",
            "靠左对齐" => _embed.AlignLeft ? "开" : "关",
            "悬浮浮窗" => _embed.TooltipEnabled ? "开" : "关",
            "大字模式" => _embed.LargeMode ? "开" : "关",
            _ => "",
        };
        Feedback($"{name} → {val}");
    }

    private static void CmdToggleDisplayMode()
    {
        if (_embed == null) { Feedback("尚未嵌入"); return; }

        var provider = GetDataItems;
        var tip = GetTooltipGroups;
        var oldOptions = new TaskbarEmbedOptions
        {
            RefreshRate = RefreshRate.Medium,
            AlignLeft = _embed.AlignLeft,
            ClickThrough = _embed.ClickThrough,
            TooltipEnabled = _embed.TooltipEnabled,
            DisplayMode = _embed.DisplayMode == TaskbarDisplayMode.DualLine
                ? TaskbarDisplayMode.SingleLine : TaskbarDisplayMode.DualLine,
            CompactMode = _embed.CompactMode,
            LargeMode = _embed.LargeMode,
        };

        _embed.Dispose();
        _embed = TaskbarEmbedder.Create(provider, oldOptions, tip);
        _embed.BuildContextMenu += (s, e) =>
        {
            e.Items.Insert(0, new TaskbarMenuItem { Text = "任务管理器",
                Click = (_, _) => Process.Start("taskmgr") });
            e.Items.Insert(1, new TaskbarMenuItem { IsSeparator = true });
        };
        _embed.Clicked += (_, _) => Feedback("单击事件触发 ✅");
        _embed.DoubleClicked += (_, _) =>
        {
            Feedback("双击触发 → 打开任务管理器");
            Process.Start("taskmgr");
        };

        Feedback($"显示模式 → {oldOptions.DisplayMode}");
    }

    private static void CmdCompactMode()
    {
        if (_embed == null) { Feedback("尚未嵌入"); return; }
        _embed.CompactMode = !_embed.CompactMode;
        Feedback($"紧凑模式 → {(_embed.CompactMode ? "开" : "关")}");
    }

    private static void CmdCycleColor()
    {
        _colorIndex = (_colorIndex + 1) % _colorCycle.Length;
        Feedback($"温度颜色 → {_colorCycle[_colorIndex]}");
    }

    private static void CmdShowMenu()
    {
        Feedback("在嵌入窗口上点击鼠标右键可看到自定义菜单 ✅");
    }

    // ═══════════════════════ 数据源 ═══════════════════════

    private static List<TaskbarItem> GetDataItems()
    {
        return new()
        {
            new() { Label = "CPU",  Value = "7 %" },
            new() { Label = "温度", Value = "92 °C",    Color = _colorCycle[_colorIndex] },
            new() { Label = "内存", Value = "7.8 / 16 GB" },
            new() { Label = "网速", Value = "1.2 Gbps" },
            new() { Label = "↑ 25 MB/s ↓ 12 MB/s", ShowLabel = false },
            new() { Label = "运行", Value = "12h 34m" },
            new() { Label = "刷新", Value = $"#{_refreshCount}" },
        };
    }

    private static List<TooltipGroup> GetTooltipGroups()
    {
        return new()
        {
            new()
            {
                Items = new()
                {
                    new() { Label = "CPU",  Value = "Ryzen 7" },
                    new() { Label = "内存", Value = "16 GB DDR4" },
                },
            },
        };
    }

    // ═══════════════════════ 渲染 ═══════════════════════

    private static string BuildOutput()
    {
        var sb = new System.Text.StringBuilder();
        bool ok = _embed is { IsEmbedded: true };
        var embed = _embed; // 局部副本，消除可空警告
        var mode = embed != null ? embed.DisplayMode : TaskbarDisplayMode.DualLine;
        bool clickThru = embed?.ClickThrough ?? false;
        bool alignLeft = embed?.AlignLeft ?? false;
        bool tooltip = embed?.TooltipEnabled ?? false;
        bool large = embed?.LargeMode ?? false;
        bool compact = embed?.CompactMode ?? false;

        sb.AppendLine("TaskbarEmbed 演示");
        sb.AppendLine(new string('─', 52));
        sb.AppendLine($"  状态: {(ok ? "✅ 已嵌入" : "⏸ 未启动")}    显示: {mode}");
        sb.AppendLine($"  大字: {(ok ? (large ? "开" : "关") : "-")}    紧凑: {(ok ? (compact ? "开" : "关") : "-")}    穿透: {(ok ? (clickThru ? "开" : "关") : "-")}");
        sb.AppendLine();
        sb.AppendLine("  操作:");
        sb.AppendLine("    [E] 嵌入");
        sb.AppendLine("    [R] 移除");
        sb.AppendLine($"    [F] 强制刷新  (#{_refreshCount})");
        sb.AppendLine($"    [P] 鼠标穿透  ({(clickThru ? "开" : "关")})");
        sb.AppendLine($"    [L] 靠左对齐  ({(alignLeft ? "开" : "关")})  仅 Win11");
        sb.AppendLine($"    [T] 悬浮浮窗  ({(tooltip ? "开" : "关")})");
        sb.AppendLine($"    [B] 大字模式  ({(large ? "开" : "关")})");
        sb.AppendLine($"    [V] 紧凑模式  ({(compact ? "开" : "关")})");
        sb.AppendLine($"    [D] 显示切换  ({mode})");
        sb.AppendLine("    [X] 颜色轮询");
        sb.AppendLine("    [C] 右键菜单");
        sb.AppendLine("    [Q] 退出");
        sb.AppendLine();
        sb.AppendLine($"  温度颜色: {_colorCycle[_colorIndex]}   左击→反馈  双击→任务管理器");

        if (!string.IsNullOrEmpty(_feedback) && DateTime.Now - _feedbackTime < TimeSpan.FromSeconds(3))
        {
            sb.AppendLine();
            sb.Append($"  > {_feedback}");
        }

        return sb.ToString();
    }

    private static void Render()
    {
        var output = BuildOutput();
        if (output == _lastOutput) return;
        _lastOutput = output;
        try { Console.Clear(); } catch { }
        Console.Write(output);
    }

    private static void Feedback(string msg)
    {
        _feedback = msg;
        _feedbackTime = DateTime.Now;
    }

    private static void DoUi(Action a)
    {
        if (_uiCtx == null) { a(); return; }
        _uiCtx.Post(_ => a(), null);
    }
}