using System.Diagnostics;
using TaskbarEmbed;

namespace DemoApp;

internal static class Program
{
    private static TaskbarManager? _mgr;
    private static TaskbarEmbedder? _embed;
    private static SynchronizationContext? _uiCtx;
    private static bool _running = true;
    private static string _feedback = "";
    private static DateTime _feedbackTime;
    private static int _refreshCount;
    private static string _lastOutput = "";
    private static bool _autoRefresh;
    private static bool _menuShowing;

    // 演示开关
    private static bool _hoverEnabled;
    private static bool _rightClickEnabled = true;

    // 悬停窗口
    private static Form? _hoverForm;
    private static Font? _hoverFont;  // 悬停窗字体，随 _hoverForm 一起释放

    // 颜色轮询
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
        if (_embed != null) _embed.Dispose();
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
                case ConsoleKey.T:   DoUi(CmdToggleHover); break;
                case ConsoleKey.C:   DoUi(CmdToggleRightClick); break;
                case ConsoleKey.D:   DoUi(CmdToggleDisplayMode); break;
                case ConsoleKey.B:   DoUi(() => CmdToggle("大字模式",   e => e.LargeMode = !e.LargeMode)); break;
                case ConsoleKey.V:   DoUi(CmdCompactMode); break;
                case ConsoleKey.X:   DoUi(CmdCycleColor); break;
                case ConsoleKey.A:   DoUi(() => CmdToggleAutoRefresh()); break;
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
            _mgr = TaskbarManager.GetOrCreate();
            _embed = _mgr.Create(null, GetDataItems);

            _embed.HoverChanged += OnHoverChanged;
            _embed.RightClicked += (_, _) => ShowMenu();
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
        _embed.ReRender();
        Feedback($"已强制刷新 #{_refreshCount}");
    }

    private static void CmdToggle(string name, Action<TaskbarEmbedder> toggle)
    {
        if (_embed == null) { Feedback($"尚未嵌入，无法切换{name}"); return; }

        if (name == "靠左对齐" && !TaskbarManager.IsWin11)
        {
            Feedback("❌ 靠左对齐仅支持 Windows 11");
            return;
        }

        toggle(_embed);
        var val = name switch
        {
            "鼠标穿透" => _embed.ClickThrough ? "开" : "关",
            "靠左对齐" => _embed.AlignLeft ? "开" : "关",
            "大字模式" => _embed.LargeMode ? "开" : "关",
            _ => "",
        };
        Feedback($"{name} → {val}");
    }

    private static void CmdToggleHover()
    {
        _hoverEnabled = !_hoverEnabled;
        if (!_hoverEnabled) CloseHoverWindow();
        Feedback($"悬停演示 -> {(_hoverEnabled ? "开" : "关")}");
    }

    private static void CmdToggleRightClick()
    {
        _rightClickEnabled = !_rightClickEnabled;
        Feedback($"右键响应 -> {(_rightClickEnabled ? "开" : "关")}");
    }

    private static void CmdToggleDisplayMode()
    {
        if (_embed == null) { Feedback("尚未嵌入"); return; }

        _embed.DisplayMode = _embed.DisplayMode == TaskbarDisplayMode.DualLine
            ? TaskbarDisplayMode.SingleLine : TaskbarDisplayMode.DualLine;

        Feedback($"显示模式 → {_embed.DisplayMode}");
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
        if (_embed != null && _autoRefresh) _embed.ReRender();
    }

    private static void CmdToggleAutoRefresh()
    {
        _autoRefresh = !_autoRefresh;
        if (_embed != null) _embed.AutoRefresh = _autoRefresh;
        Feedback($"自动刷新 → {(_autoRefresh ? "开" : "关")}");
    }

    private static void ShowMenu()
    {
        if (_embed == null || !_rightClickEnabled)
        {
            if (_embed != null) Feedback("右键响应已关闭（[C] 开关）");
            return;
        }

        if (_menuShowing) return;
        _menuShowing = true;

        // font 先于 menu 声明，确保 menu Dispose 后才释放 font（控件渲染依赖 font）
        using var font = new Font("Microsoft YaHei UI", 9f);

        // 使用 Form.ShowDialog 替代 ContextMenuStrip，确保独立的模态消息循环
        // 计算位置：默认在鼠标下方，超出屏幕底部则往上弹
        var cursorPos = Cursor.Position;
        int menuY = cursorPos.Y;
        var wa = Screen.FromPoint(cursorPos).WorkingArea;
        if (menuY + 80 > wa.Bottom)
            menuY = cursorPos.Y - 80;

        using var menu = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(cursorPos.X, menuY),
            Size = new Size(160, 80),
            TopMost = true,
            ShowInTaskbar = false,
            BackColor = Color.FromArgb(43, 45, 49),
        };
        bool ready = false;
        menu.Shown += (_, _) => ready = true;
        menu.Deactivate += (_, _) => { if (ready) menu.Close(); };

        var btnTaskMgr = new Label
        {
            Text = "  任务管理器", ForeColor = Color.White, BackColor = Color.Transparent,
            Font = font, Bounds = new Rectangle(0, 0, 160, 30), TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
        };
        btnTaskMgr.Click += (_, _) => { menu.Close(); Process.Start("taskmgr"); };
        btnTaskMgr.MouseEnter += (_, _) => btnTaskMgr.BackColor = Color.FromArgb(60, 60, 60);
        btnTaskMgr.MouseLeave += (_, _) => btnTaskMgr.BackColor = Color.Transparent;

        var sep = new Label
        {
            Bounds = new Rectangle(10, 32, 140, 1), BackColor = Color.FromArgb(80, 80, 80),
        };

        var btnExit = new Label
        {
            Text = "  退出", ForeColor = Color.White, BackColor = Color.Transparent,
            Font = font, Bounds = new Rectangle(0, 38, 160, 30), TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
        };
        btnExit.Click += (_, _) => { menu.Close(); if (_embed != null) _embed.Dispose(); };
        btnExit.MouseEnter += (_, _) => btnExit.BackColor = Color.FromArgb(60, 60, 60);
        btnExit.MouseLeave += (_, _) => btnExit.BackColor = Color.Transparent;

        menu.Controls.Add(btnTaskMgr);
        menu.Controls.Add(sep);
        menu.Controls.Add(btnExit);
        menu.ShowDialog();
        _menuShowing = false;
    }

    // ═══════════════════════ 悬停 ═══════════════════════

    private static void OnHoverChanged(object? sender, HoverChangedEventArgs e)
    {
        if (!_hoverEnabled) return;
        switch (e.Type)
        {
            case HoverType.MoveIn:
                ShowHoverWindow(e.CursorPosition);
                break;
            case HoverType.MoveTo:
                if (_hoverForm != null && !_hoverForm.IsDisposed)
                    MoveHoverWindow(e.CursorPosition);
                break;
            case HoverType.MoveOut:
                CloseHoverWindow();
                break;
        }
    }

    private static void ShowHoverWindow(Point cursorPos)
    {
        CloseHoverWindow();

        var items = GetDataItems();
        int x = Math.Max(0, cursorPos.X - 100);
        int hoverY = cursorPos.Y - items.Count * 22 - 30;
        var wa = Screen.FromPoint(cursorPos).WorkingArea;
        if (hoverY < wa.Top)
            hoverY = cursorPos.Y + 10;

        _hoverForm = new NoActivateForm
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(x, hoverY),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            TopMost = true,
            ShowInTaskbar = false,
            BackColor = Color.FromArgb(43, 45, 49),
            Padding = new Padding(8, 6, 8, 6),
        };

        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            BackColor = Color.Transparent,
        };

        _hoverFont = new Font("Microsoft YaHei UI", 9f);
        var font = _hoverFont;
        foreach (var item in items)
        {
            string text = item.ShowLabel && !string.IsNullOrEmpty(item.Label)
                ? $"{item.Label}  {item.Value ?? ""}"
                : item.Value ?? "";
            var label = new Label
            {
                Text = text,
                ForeColor = Color.White,
                Font = font,
                AutoSize = true,
                Padding = new Padding(0, 1, 0, 1),
            };
            panel.Controls.Add(label);
        }

        _hoverForm.Controls.Add(panel);
        _hoverForm.Show();
        _hoverForm.BringToFront();
    }

    private static void MoveHoverWindow(Point cursorPos)
    {
        int x = Math.Max(0, cursorPos.X - 100);
        int y = cursorPos.Y - _hoverForm!.Height - 10;
        var wa = Screen.FromPoint(cursorPos).WorkingArea;
        if (y < wa.Top)
            y = cursorPos.Y + 10;
        _hoverForm.Location = new Point(x, y);
    }

    private static void CloseHoverWindow()
    {
        if (_hoverForm != null)
        {
            _hoverForm.Close();
            _hoverForm.Dispose();
            _hoverForm = null;
        }
        _hoverFont?.Dispose();
        _hoverFont = null;
    }

    // ═══════════════════════ 数据源 ═══════════════════════

    private static List<TaskbarItem> GetDataItems()
    {
        return new()
        {
            new() { Label = "⚡ CPU",  Value = "7 %" },
            new() { Label = "🌡️ 温度", Value = "92 °C",    ValueColor = _colorCycle[_colorIndex] },
            new() { Label = "💾 内存", Value = "7.8 / 16 GB" },
            new() { Label = "📡 网速", Value = "1.2 Gbps", ShowLabel = false },
            new() { Label = "⬆️ 25 ⬇️ 12 MB/s" },
            new() { Label = "⏱️ 运行", Value = "12h 34m" },
            new() { Label = "🔄 刷新", Value = $"#{_refreshCount}" },
            new() { Label = "📦 更新缓冲", Value = "2026-07-14 v3.2.1" },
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
        bool large = embed?.LargeMode ?? false;
        bool compact = embed?.CompactMode ?? false;
        bool auto = _autoRefresh;
        sb.AppendLine("TaskbarEmbed 演示");
        sb.AppendLine(new string('─', 52));
        sb.AppendLine($"  状态: {(ok ? "✅ 已嵌入" : "⏸ 未启动")}    显示: {mode}");
        sb.AppendLine($"  大字: {(ok ? (large ? "开" : "关") : "-")}    紧凑: {(ok ? (compact ? "开" : "关") : "-")}    穿透: {(ok ? (clickThru ? "开" : "关") : "-")}");
        sb.AppendLine($"  悬停: {(ok ? (_hoverEnabled ? "🟢" : "⚫") : "-")}    右键: {(ok ? (_rightClickEnabled ? "开" : "关") : "-")}    自动: {(ok ? (auto ? "开" : "关") : "-")}");
        sb.AppendLine();
        sb.AppendLine("  操作:");
        sb.AppendLine("    [E] 嵌入     [R] 移除");
        sb.AppendLine($"    [F] 强制刷新  (#{_refreshCount})");
        sb.AppendLine($"    [P] 鼠标穿透  ({(clickThru ? "开" : "关")})");
        sb.AppendLine($"    [L] 靠左对齐  ({(alignLeft ? "开" : "关")})  仅 Win11");
        sb.AppendLine($"    [T] 悬停演示  ({(_hoverEnabled ? "开" : "关")})");
        sb.AppendLine($"    [C] 右键响应  ({(_rightClickEnabled ? "开" : "关")})");
        sb.AppendLine($"    [B] 大字模式  ({(large ? "开" : "关")})");
        sb.AppendLine($"    [V] 紧凑模式  ({(compact ? "开" : "关")})");
        sb.AppendLine($"    [D] 显示切换  ({mode})");
        sb.AppendLine("    [X] 颜色轮询");
        sb.AppendLine($"    [A] 自动刷新  ({_autoRefresh,5})");
        sb.AppendLine("    [Q] 退出");
        sb.AppendLine();
        sb.AppendLine($"  温度颜色: {_colorCycle[_colorIndex]}   双击→任务管理器  右键→菜单");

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

    /// <summary>不会激活/抢焦点的窗体（用于悬浮窗等被动显示场景）</summary>
    private class NoActivateForm : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }
    }
}