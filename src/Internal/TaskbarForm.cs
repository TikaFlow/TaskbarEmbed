using static TaskbarEmbed.Internal.NativeMethods;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏窗体——嵌入在 Windows 任务栏中的显示窗口
/// </summary>
internal class TaskbarForm : Form
{
    private readonly Func<List<TaskbarItem>> _dataSource;
    private readonly Func<List<TooltipGroup>?>? _tooltipSource;
    private readonly TaskbarEmbedOptions _options;

    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly TaskbarWinHelper _winHelper;
    private readonly TaskbarBizHelper _bizHelper;

    private List<TaskbarItem>? _items;
    private List<RenderedItem>? _renderedItems;
    private readonly TaskbarTooltipHelper _tooltipHelper;
    private ContextMenuStrip? _currentMenu;
    private DateTime _lastFindHandleTime = DateTime.MinValue;
    private bool _doubleClickFlag;   // 双击标记，用于抑制 WM_LBUTTONUP 触发 Clicked

    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;

    public IntPtr TaskbarHandle => _bizHelper.HandleTaskbar;

    /// <summary>
    /// 右键菜单事件——外部订阅以添加自定义菜单项
    /// </summary>
    public event EventHandler<TaskbarMenuEventArgs>? BuildContextMenu;

    /// <summary>
    /// 双击事件
    /// </summary>
    public event EventHandler? DoubleClicked;

    /// <summary>
    /// 单击事件
    /// </summary>
    public event EventHandler? Clicked;

    /// <summary>是否靠左对齐（Win11 有效，Win10 强制 false）</summary>
    public bool AlignLeft
    {
        get => _options.AlignLeft;
        set
        {
            if (!_winHelper.IsWin11) { _options.AlignLeft = false; return; }
            _options.AlignLeft = value;
            try { _bizHelper.UpdatePlacement(Width); } catch { }
        }
    }

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough => _options.ClickThrough;

    /// <summary>是否启用悬浮浮窗</summary>
    public bool TooltipEnabled => _options.TooltipEnabled;

    public TaskbarForm(
        Func<List<TaskbarItem>> dataSource,
        Func<List<TooltipGroup>?>? tooltipSource,
        TaskbarEmbedOptions options)
    {
        _dataSource = dataSource;
        _tooltipSource = tooltipSource;
        _options = options;

        _winHelper = new TaskbarWinHelper(this);
        _bizHelper = new TaskbarBizHelper(this, _options, _winHelper);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        ControlBox = false;
        TopMost = false;
        DoubleBuffered = true;

        _bizHelper.CheckTheme(true);
        _bizHelper.FindHandles();
        _bizHelper.AttachToTaskbar();
        _winHelper.ApplyLayeredStyle(_bizHelper.TransparentKey, _options.ClickThrough);

        _timer.Interval = (int)_options.RefreshRate;
        _timer.Tick += (_, __) => Tick();
        _timer.Start();

        _tooltipHelper = new TaskbarTooltipHelper(this, _tooltipSource, _options);

        // 刷新样式
        TaskbarRenderer.ReloadStyle(_options.Font, _options.Colors);

        Tick();
    }

    /// <summary>
    /// 点击穿透模式切换
    /// </summary>
    public void SetClickThrough(bool enabled)
    {
        _options.ClickThrough = enabled;
        _bizHelper.CheckTheme(true);
        _tooltipHelper.ReloadMode();
    }

    /// <summary>
    /// 悬浮浮窗开关
    /// </summary>
    public void SetTooltipEnabled(bool enabled)
    {
        _options.TooltipEnabled = enabled;
        _tooltipHelper.ReloadMode();
    }

    /// <summary>立即执行一次 Tick（获取新数据 → 重新布局 → 重绘）</summary>
    public void ForceTick() => Tick();

    /// <summary>应用大字模式切换（刷新字体 + 重布局）</summary>
    public void ApplyLargeMode()
    {
        TaskbarRenderer.ReloadStyle(_options.Font, _options.Colors);
        ForceTick();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _winHelper?.RestoreTaskbar();
            _timer.Stop();
            _timer.Dispose();
            _currentMenu?.Dispose();
            _tooltipHelper?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_RBUTTONDOWN)
            return;

        if (m.Msg == WM_RBUTTONUP)
        {
            BeginInvoke(new Action(ShowContextMenu));
            return;
        }

        if (m.Msg == WM_LBUTTONDBLCLK)
        {
            _doubleClickFlag = true;
            DoubleClicked?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (m.Msg == WM_LBUTTONUP)
        {
            if (_doubleClickFlag)
            {
                // 双击末端会跟一个 WM_LBUTTONUP，丢弃
                _doubleClickFlag = false;
                return;
            }
            BeginInvoke(new Action(() => Clicked?.Invoke(this, EventArgs.Empty)));
            return;
        }

        base.WndProc(ref m);
    }

    private void ShowContextMenu()
    {
        var args = new TaskbarMenuEventArgs();

        // 总是提供默认退出项
        args.Items.Add(new TaskbarMenuItem { Text = "退出", Click = (_, _) => Dispose() });

        // 触发外部事件
        BuildContextMenu?.Invoke(this, args);

        if (args.Items.Count == 0) return;

        // 先清理旧菜单（如有）
        _currentMenu?.Dispose();

        _currentMenu = new ContextMenuStrip { RenderMode = ToolStripRenderMode.System };
        foreach (var item in args.Items)
        {
            if (item.IsSeparator)
            {
                _currentMenu.Items.Add(new ToolStripSeparator());
            }
            else
            {
                var tsItem = new ToolStripMenuItem(item.Text);
                if (item.Click != null)
                    tsItem.Click += item.Click;
                _currentMenu.Items.Add(tsItem);
            }
        }

        // 菜单关闭后清理引用
        _currentMenu.Closed += (_, _) => _currentMenu = null;

        TaskbarWinHelper.ActivateWindow(Handle);
        _currentMenu.Show(Cursor.Position);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right)
            ShowContextMenu();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && !_doubleClickFlag)
            Clicked?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        _doubleClickFlag = true;
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left)
            DoubleClicked?.Invoke(this, EventArgs.Empty);
    }

    private void Tick()
    {
        try
        {
            // ── 检测 Explorer 是否重启 ──
            bool isHandleInvalid = !_bizHelper.IsTaskbarValid();
            if (isHandleInvalid && (DateTime.Now - _lastFindHandleTime).TotalSeconds > 2)
            {
                _bizHelper.FindHandles();

                // Explorer 重启可能销毁了我们的 WS_CHILD 窗口，重建句柄
                if (!IsDisposed && !IsHandleCreated)
                    CreateHandle();

                _bizHelper.AttachToTaskbar();
                _bizHelper.CheckTheme(true);   // 新句柄需要重新设置透明色键 + Layered 样式

                _lastFindHandleTime = DateTime.Now;
            }

            if (Math.Abs(Environment.TickCount) % 5000 < (int)_options.RefreshRate)
                _bizHelper.CheckTheme();

            // ── 获取内容 ──
            var nextItems = _dataSource();
            if (nextItems == null || nextItems.Count == 0) return;

            _items = nextItems;
            _bizHelper.UpdateTaskbarRect();

            // 过滤无渲染内容的项
            var hasContent = _items.Where(i =>
                (i.ShowLabel && !string.IsNullOrEmpty(i.Label) && i.Label != " ")
                || !string.IsNullOrEmpty(i.Value)).ToList();

            // ── 布局计算 ──
            if (_bizHelper.IsVertical())
            {
                var vertItems = hasContent.Select(i => new RenderedItem
            {
                Label = i.Label,
                Value = i.Value,
                Color = i.Color,
                ShowLabel = i.ShowLabel,
            }).ToList();

            _bizHelper.BuildVerticalLayout(vertItems);
            _renderedItems = vertItems;
        }
        else
        {
            var layout = new HorizontalLayout(_options.Font ?? new TaskbarFontConfig());
            var (rendered, panelWidth) = layout.Build(hasContent, _bizHelper.Height, _options.DisplayMode,
                compactMode: _options.CompactMode);

            Width = panelWidth;
            Height = _bizHelper.Height;

            _renderedItems = rendered;
            _bizHelper.UpdatePlacement(Width);
        }

        _tooltipHelper.UpdateContent();
        Invalidate();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Tick 异常: {ex.Message}");
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(_bizHelper.TransparentKey);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_renderedItems == null || _renderedItems.Count == 0) return;

        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        TaskbarRenderer.Render(g, _renderedItems, _bizHelper.LastIsLightTheme);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW;
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            if (_options?.ClickThrough == true)
                cp.ExStyle |= WS_EX_TRANSPARENT;
            return cp;
        }
    }

    }