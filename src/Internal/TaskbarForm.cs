using static TaskbarEmbed.Internal.NativeMethods;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏窗体——嵌入在 Windows 任务栏中的显示窗口
/// </summary>
internal class TaskbarForm : Form
{
    private readonly TaskbarEmbedOptions _options;

    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly System.Windows.Forms.Timer _healthTimer = new(); // Explorer 重启检测（独立于刷新率）
    private readonly TaskbarWinHelper _winHelper;
    private readonly TaskbarBizHelper _bizHelper;

    internal List<TaskbarItem> Items;
    private List<RenderedItem>? _renderedItems;
    private readonly TaskbarTooltipHelper _tooltipHelper;
    private DateTime _lastFindHandleTime = DateTime.MinValue;

    // ─── 样式缓存（embed 层已解析为最终值，所有字段非 null）───
    private string _labelColor = "auto";
    private string _valueColor = "auto";
    private int _itemSpacing = 6;
    private int _innerSpacing = 6;

    // 渲染器（per-instance，缓存本 embed 的字体与样式，避免多 embed 串扰）
    private readonly TaskbarRenderer _renderer = new();

    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;

    public IntPtr TaskbarHandle => _bizHelper.HandleTaskbar;

    /// <summary>双击事件</summary>
    public event EventHandler? DoubleClicked;

    /// <summary>右键点击事件——右键释放时触发，调用方自行决定弹窗行为</summary>
    public event EventHandler<EventArgs>? RightClicked;

    /// <summary>悬停状态变化事件——true=悬停触发(100ms延迟后), false=鼠标离开，坐标每 100ms 刷新</summary>
    public event EventHandler<HoverChangedEventArgs>? HoverChanged;

    /// <summary>是否靠左对齐（Win11 有效，Win10 强制 false）</summary>
    public bool AlignLeft
    {
        get => _options.AlignLeft;
        set
        {
            if (!_winHelper.IsWin11) { _options.AlignLeft = false; return; }
            _options.AlignLeft = value;
            try { _bizHelper.UpdatePlacement(Width, value); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[TaskbarForm] AlignLeft 异常: {ex.Message}"); }
        }
    }

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough => _options.ClickThrough;

    public TaskbarForm(
        List<TaskbarItem>? initialItems,
        TaskbarEmbedOptions options,
        TaskbarStyle resolvedStyle,
        string targetDevice)
    {
        _options = options;
        Items = initialItems ?? [];

        // 初始化样式缓存（embed 层已解析为最终值，所有字段非 null）
        _labelColor = resolvedStyle.LabelColor;
        _valueColor = resolvedStyle.ValueColor;
        _itemSpacing = resolvedStyle.ItemSpacing ?? 6;
        _innerSpacing = resolvedStyle.InnerSpacing ?? 6;

        _winHelper = new TaskbarWinHelper(this);
        _bizHelper = new TaskbarBizHelper(this, _winHelper, targetDevice);
        _bizHelper.ClickThrough = _options.ClickThrough;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        ControlBox = false;
        TopMost = false;
        DoubleBuffered = true;

        _bizHelper.CheckTheme(true);  // 内部调用 ApplyLayeredStyle（设置透明色键 + 点击穿透）
        _bizHelper.FindHandles();
        _bizHelper.AttachToTaskbar();

        if (_options.RefreshRate != RefreshRate.Manual)
        {
            _timer.Interval = (int)_options.RefreshRate;
            _timer.Tick += (_, __) => Render();
            _timer.Start();
        }

        // 健康检查定时器：独立于刷新率，始终运行，检测 Explorer 重启并触发恢复
        _healthTimer.Interval = 1000;
        _healthTimer.Tick += (_, __) =>
        {
            if (!_bizHelper.IsTaskbarValid())
                Render();
        };
        _healthTimer.Start();

        _tooltipHelper = new TaskbarTooltipHelper(this, (type, pos) =>
            HoverChanged?.Invoke(this, new HoverChangedEventArgs(type, pos)));

        // 初始化字体 + 颜色
        ReloadRenderer();

        Render();
    }

    /// <summary>刷新 renderer 的字体和颜色配置（大字模式变化 + 样式变化时调用）</summary>
    private void ReloadRenderer()
    {
        float fontSize = _options.LargeMode ? 10f : 9f;
        bool bold = _options.LargeMode;
        _renderer.ReloadFont(fontSize, bold);
        _renderer.SetEmbedColors(_labelColor, _valueColor);
    }

    /// <summary>更新样式值并反映到渲染（颜色变化时调用）</summary>
    internal void UpdateStyle(string labelColor, string valueColor, int itemSpacing, int innerSpacing)
    {
        _labelColor = labelColor;
        _valueColor = valueColor;
        _itemSpacing = itemSpacing;
        _innerSpacing = innerSpacing;

        _renderer.SetEmbedColors(_labelColor, _valueColor);

        if (!IsDisposed)
            Invalidate();
    }

    /// <summary>点击穿透模式切换</summary>
    public void SetClickThrough(bool enabled)
    {
        _options.ClickThrough = enabled;
        _bizHelper.ClickThrough = enabled;
        _bizHelper.CheckTheme(true);
    }

    /// <summary>应用大字模式切换（刷新字体 + 重布局）</summary>
    public void ApplyLargeMode()
    {
        ReloadRenderer();
        Render();
    }

    /// <summary>动态切换刷新频率（支持 Manual ↔ 自动模式间切换）</summary>
    public void ApplyRefreshRate(RefreshRate rate)
    {
        _options.RefreshRate = rate;

        if (rate == RefreshRate.Manual)
        {
            _timer.Stop();
        }
        else
        {
            _timer.Stop();
            _timer.Interval = (int)rate;
            _timer.Start();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // 清空数据，最后一次渲染让 Win10 策略归还被挤压的空间
            Items = [];
            Render();

            _timer.Stop();
            _timer.Dispose();
            _healthTimer.Stop();
            _healthTimer.Dispose();
            _tooltipHelper?.Dispose();
            _renderer.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        // WM_RBUTTONDOWN：拦截，防止系统菜单弹出
        if (m.Msg == WM_RBUTTONDOWN)
            return;

        // WM_RBUTTONUP：触发自定义右键事件
        if (m.Msg == WM_RBUTTONUP)
        {
            RightClicked?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left)
            DoubleClicked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>执行一次完整刷新循环（获取数据 → 布局 → 重绘），计时器与 ReRender 共用</summary>
    internal void Render()
    {
        try
        {
            // ── 检测 Explorer 是否重启 ──
            bool isHandleInvalid = !_bizHelper.IsTaskbarValid();
            if (isHandleInvalid && (DateTime.Now - _lastFindHandleTime).TotalSeconds > 2)
            {
                _bizHelper.FindHandles();

                if (!IsDisposed && !IsHandleCreated)
                {
                    CreateHandle();
                    // 恢复窗口可见性（DestroyHandle 会将 Visible 设为 false）
                    Visible = true;
                }

                _bizHelper.AttachToTaskbar();
                _bizHelper.CheckTheme(true);

                _lastFindHandleTime = DateTime.Now;
            }

            // ── 每次渲染都检查主题（CheckTheme 内部 5s 缓存 + 无变化跳过，开销可忽略）──
            _bizHelper.CheckTheme();

            // ── 获取内容（直接读 Items，无需回调） ──
            _bizHelper.UpdateTaskbarRect();

            // ── 空内容 / 垂直任务栏 → 隐藏窗口（0x0）并归还被挤压的空间 ──
            if (Items.Count == 0 || _bizHelper.IsVertical())
            {
                Width = 0;
                Height = 0;
                _renderedItems = null;
                _bizHelper.UpdatePlacement(0, _options.AlignLeft && _bizHelper.CanAlignLeft);
                Invalidate();
                return;
            }

            var hasContent = Items.Where(i =>
                (i.ShowLabel && !string.IsNullOrEmpty(i.Label) && i.Label != " ")
                || !string.IsNullOrEmpty(i.Value)).ToList();

            // ── 布局计算（水平任务栏 + 有内容） ──
            {
                // 构造字体配置（字体硬编码，间距来自样式）
                var fontConfig = new TaskbarFontConfig
                {
                    Size = _options.LargeMode ? 10f : 9f,
                    Bold = _options.LargeMode,
                    VerticalPadding = _options.LargeMode ? 3 : 4,
                    ItemSpacing = _itemSpacing,
                    InnerSpacing = _innerSpacing,
                };

                var layout = new HorizontalLayout(fontConfig);
                var (rendered, panelWidth) = layout.Build(hasContent, _bizHelper.Height, _options.DisplayMode,
                    compactMode: _options.CompactMode);

                Width = panelWidth;
                Height = _bizHelper.Height;

                _renderedItems = rendered;
                _bizHelper.UpdatePlacement(Width, _options.AlignLeft && _bizHelper.CanAlignLeft);
            }

            Invalidate();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TaskbarForm] Render 异常: {ex.Message}");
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

        _renderer.Render(g, _renderedItems, _bizHelper.LastIsLightTheme);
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
