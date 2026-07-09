using System.Diagnostics;
using TaskbarEmbed;

namespace DemoApp;

internal static class Program
{
    private static readonly Random _rnd = new();
    private static TaskbarEmbedder? _embed;
    private static SynchronizationContext? _uiCtx;
    private static bool _running = true;
    private static string _dataLine = "等待数据...";
    private static string _feedback = "";
    private static DateTime _feedbackTime;
    private static int _refreshCount;
    private static string _lastOutput = "";

    [STAThread]
    static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try { Console.CursorVisible = false; } catch { }
        try { Console.Title = "TaskbarEmbed 测试工具"; } catch { }

        ApplicationConfiguration.Initialize();
        _uiCtx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        new Thread(InputLoop) { IsBackground = true }.Start();

        // 默认嵌入
        DoUi(CmdEmbed);

        // 首次渲染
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
                case ConsoleKey.E:   DoUi(CmdEmbed); break;           // E = 嵌入
                case ConsoleKey.R:   DoUi(CmdRemove); break;          // R = 移除
                case ConsoleKey.F:   DoUi(CmdRefresh); break;         // F = 强制刷新
                case ConsoleKey.P:   DoUi(() => CmdToggle("鼠标穿透",   e => e.ClickThrough = !e.ClickThrough)); break;
                case ConsoleKey.L:   DoUi(() => CmdToggle("靠左对齐",   e => e.AlignLeft = !e.AlignLeft)); break;
                case ConsoleKey.T:   DoUi(() => CmdToggle("悬浮浮窗",   e => e.TooltipEnabled = !e.TooltipEnabled)); break;
                case ConsoleKey.D:   DoUi(CmdToggleDisplayMode); break; // D = 双行切换
                case ConsoleKey.B:   DoUi(() => CmdToggle("大字模式",   e => e.LargeMode = !e.LargeMode)); break;
                case ConsoleKey.C:   DoUi(CmdShowMenu); break;        // C = 右键菜单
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
                    RefreshIntervalMs = 1000,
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
                e.Items.Add(new TaskbarMenuItem { Text = "统计信息",
                    Click = (_, _) => Feedback("已打开统计") });
            };
            _embed.DoubleClicked += (_, _) => { Feedback("双击触发 → 打开任务管理器"); Process.Start("taskmgr"); };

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
        // 数据源中通过后缀体现刷新
        Feedback($"已强制刷新 #{_refreshCount} ✅");
    }

    private static void CmdToggle(string name, Action<TaskbarEmbedder> toggle)
    {
        if (_embed == null) { Feedback($"尚未嵌入，无法切换{name}"); return; }

        if (name == "靠左对齐" && !TaskbarEmbedder.IsWin11)
        {
            Feedback("❌ 靠左对齐仅支持 Windows 11，当前系统为 Win10 已自动禁用");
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

        // 通过重新 Create 来切换模式（当前库不支持运行时切换 DisplayMode）
        var provider = GetDataItems;
        var tip = GetTooltipGroups;
        var oldOptions = new TaskbarEmbedOptions
        {
            RefreshIntervalMs = 1000,
            AlignLeft = _embed.AlignLeft,
            ClickThrough = _embed.ClickThrough,
            TooltipEnabled = _embed.TooltipEnabled,
            DisplayMode = _embed.DisplayMode == TaskbarDisplayMode.DualLine
                ? TaskbarDisplayMode.SingleLine : TaskbarDisplayMode.DualLine,
        };

        // Dispose 旧的，创建新的
        _embed.Dispose();
        _embed = TaskbarEmbedder.Create(provider, oldOptions, tip);
        _embed.BuildContextMenu += (s, e) =>
        {
            e.Items.Insert(0, new TaskbarMenuItem { Text = "任务管理器",
                Click = (_, _) => Process.Start("taskmgr") });
            e.Items.Insert(1, new TaskbarMenuItem { IsSeparator = true });
        };
        _embed.DoubleClicked += (_, _) => { Feedback("双击触发 → 打开任务管理器"); Process.Start("taskmgr"); };

        Feedback($"显示模式 → {oldOptions.DisplayMode}");
    }

    private static void CmdShowMenu()
    {
        Feedback("在嵌入窗口上点击鼠标右键可看到自定义菜单 ✅");
    }

    // ═══════════════════════ 数据源 ═══════════════════════

    private static List<TaskbarItem> GetDataItems()
    {
        int cpu = _rnd.Next(5, 95);
        int mem = _rnd.Next(30, 95);
        int net = _rnd.Next(1, 500);

        string tag = _refreshCount > 0 ? $"#{_refreshCount}" : "";
        _dataLine = $"CPU: {cpu}%    MEM: {mem}%    NET: {net} MB/s    {DateTime.Now:HH:mm:ss}  {tag}";

        return new()
        {
            new() { Label = "CPU", Value = $"{cpu}%",
                ColorState = cpu > 80 ? TaskbarItemColor.Critical : cpu > 60 ? TaskbarItemColor.Warning : TaskbarItemColor.Normal },
            new() { Label = "MEM", Value = $"{mem}%",
                ColorState = mem > 85 ? TaskbarItemColor.Warning : TaskbarItemColor.Normal },
            new() { Label = "NET", Value = $"{net} MB/s {tag}".TrimEnd() },
            new() { Label = "↑ 25∕12 MB/s", Value = "", HideLabel = true },
        };
    }

    private static List<TooltipGroup> GetTooltipGroups()
    {
        return new()
        {
            new()
            {
                Name = "系统",
                Items = new()
                {
                    new() { Label = "CPU 频率", Value = $"{_rnd.Next(2,5)}.{_rnd.Next(0,9)} GHz" },
                    new() { Label = "进程数", Value = $"{_rnd.Next(150, 350)}" },
                },
            },
        };
    }

    // ═══════════════════════ 渲染 ═══════════════════════

    private static string BuildOutput()
    {
        var sb = new System.Text.StringBuilder();
        bool ok = _embed is { IsEmbedded: true };
        var mode = ok ? _embed!.DisplayMode : TaskbarDisplayMode.DualLine;

        sb.AppendLine("TaskbarEmbed 测试工具");
        sb.AppendLine(new string('─', 46));
        sb.AppendLine($"  状态: {(ok ? "✅ 已嵌入" : "⏸ 未启动")}    显示: {mode}");
        sb.AppendLine();
        sb.AppendLine($"  {_dataLine}");
        sb.AppendLine();
        sb.AppendLine("  按键操作:");
        sb.AppendLine("\t[E] 嵌入任务栏");
        sb.AppendLine("\t[R] 移除");
        sb.AppendLine($"\t[P] 鼠标穿透  {(ok ? (_embed!.ClickThrough ? "[开]" : "[关]") : "")}");
        sb.AppendLine($"\t[L] 靠左对齐  {(ok ? (_embed!.AlignLeft ? "[开]" : "[关]") : "")}  仅 Win11");
        sb.AppendLine($"\t[T] 悬浮浮窗  {(ok ? (_embed!.TooltipEnabled ? "[开]" : "[关]") : "")}");
        sb.AppendLine($"\t[B] 大字模式  {(ok ? (_embed!.LargeMode ? "开" : "关") : "")}  字号10+加粗");
		sb.AppendLine($"\t[D] 显示切换  [{mode}]  单行/双行");
        sb.AppendLine($"\t[F] 强制刷新  (#{_refreshCount})");
        sb.AppendLine($"\t[C] 右键菜单  在窗口上右键查看");
        sb.AppendLine($"\t[Q] 退出");

        if (!string.IsNullOrEmpty(_feedback) && DateTime.Now - _feedbackTime < TimeSpan.FromSeconds(3))
        {
            sb.AppendLine();
            sb.AppendLine($"  > {_feedback}");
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