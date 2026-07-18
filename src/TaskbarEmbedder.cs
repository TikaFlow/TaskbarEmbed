namespace TaskbarEmbed;

/// <summary>
/// 任务栏嵌入窗口——每个 target（显示器）对应一个实例
/// 生命周期通过 TaskbarManager 统一管理，属性直接修改即可反映到渲染
/// </summary>
public class TaskbarEmbedder
{
    internal readonly Internal.TaskbarForm _form;
    internal readonly TaskbarEmbedOptions _options;
    internal bool _disposed;

    // 目标 key（管理器字典中的键）
    internal readonly string _resolvedKey;

    // 管理器引用（用于 Dispose 时解引用）
    private readonly TaskbarManager _manager;

    // ─── 样式字段 ───

    private string _labelColor = "auto";
    private string _valueColor = "auto";
    private int _itemSpacing = 6;
    private int _innerSpacing = 6;

    // 事件转发
    internal EventHandler? _rightClicked;
    internal EventHandler? _doubleClicked;
    internal EventHandler<HoverChangedEventArgs>? _hoverChanged;

    internal TaskbarEmbedder(
        List<TaskbarItem>? initialItems,
        TaskbarEmbedOptions options,
        TaskbarStyle resolvedStyle,
        string resolvedKey,
        TaskbarManager manager)
    {
        _options = options;
        _resolvedKey = resolvedKey;
        _manager = manager;

        // 从解析后的 Style 初始化样式字段
        ApplyStyle(resolvedStyle);

        Target = string.IsNullOrEmpty(resolvedKey) ? "(primary)" : resolvedKey;

        _form = new Internal.TaskbarForm(initialItems, options, resolvedStyle, resolvedKey);

        _form.RightClicked += (s, e) => _rightClicked?.Invoke(s, e);
        _form.DoubleClicked += (s, e) => _doubleClicked?.Invoke(s, e);
        _form.HoverChanged += (s, e) => _hoverChanged?.Invoke(s, e);

        _form.Show();
    }

    /// <summary>用 TaskbarStyle 批量更新样式字段（全量覆盖，不合并）</summary>
    private void ApplyStyle(TaskbarStyle style)
    {
        _labelColor = style.LabelColor;
        _valueColor = style.ValueColor;
        _itemSpacing = style.ItemSpacing ?? 6;
        _innerSpacing = style.InnerSpacing ?? 6;
        _form?.UpdateStyle(_labelColor, _valueColor, _itemSpacing, _innerSpacing);
    }

    // ────────────── 只读属性 ──────────────

    /// <summary>显示器设备名</summary>
    public string Target { get; }

    /// <summary>是否已嵌入到任务栏</summary>
    public bool IsEmbedded => !_disposed && !_form.IsDisposed;

    /// <summary>嵌入窗体的窗口句柄（用于弹窗等场景）</summary>
    public IntPtr WindowHandle => _form.IsDisposed ? IntPtr.Zero : _form.Handle;

    // ────────────── 配置属性（读写） ──────────────

    /// <summary>是否自动刷新——样式属性修改后立即调用 ReRender（默认 false）</summary>
    public bool AutoRefresh { get; set; }

    /// <summary>是否靠左对齐（Win11 有效；Win10 强制 false）</summary>
    public bool AlignLeft
    {
        get => _options.AlignLeft;
        set
        {
            if (!TaskbarManager.IsWin11) return;
            _options.AlignLeft = value;
            _form.AlignLeft = value;
        }
    }

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough
    {
        get => _options.ClickThrough;
        set
        {
            _options.ClickThrough = value;
            if (IsEmbedded) _form.SetClickThrough(value);
        }
    }

    /// <summary>显示模式（单行/双行）</summary>
    public TaskbarDisplayMode DisplayMode
    {
        get => _options.DisplayMode;
        set
        {
            if (_options.DisplayMode == value) return;
            _options.DisplayMode = value;
            if (IsEmbedded) _form.Render();
        }
    }

    /// <summary>是否启用大字模式（字号 10 + 加粗）</summary>
    public bool LargeMode
    {
        get => _options.LargeMode;
        set
        {
            if (_options.LargeMode == value) return;
            _options.LargeMode = value;
            if (IsEmbedded) _form.ApplyLargeMode();
        }
    }

    /// <summary>是否启用紧凑模式</summary>
    public bool CompactMode
    {
        get => _options.CompactMode;
        set
        {
            if (_options.CompactMode == value) return;
            _options.CompactMode = value;
            if (IsEmbedded) _form.Render();
        }
    }

    /// <summary>刷新频率（支持 Manual ↔ 自动模式间动态切换）</summary>
    public RefreshRate RefreshRate
    {
        get => _options.RefreshRate;
        set
        {
            if (_options.RefreshRate == value) return;
            if (IsEmbedded) _form.ApplyRefreshRate(value);
            else _options.RefreshRate = value;
        }
    }

    // ────────────── 样式属性（读写，反映到下次渲染） ──────────────

    /// <summary>标签文字色 — "auto"=跟随主题、色名 或 #hex；null 转为 "auto"（embed 层不保留 null）</summary>
    public string LabelColor
    {
        get => _labelColor;
        set
        {
            string newValue = value ?? "auto";
            if (_labelColor == newValue) return;
            _labelColor = newValue;
            _form.UpdateStyle(_labelColor, _valueColor, _itemSpacing, _innerSpacing);
            if (AutoRefresh) ReRender();
        }
    }

    /// <summary>数值文字色 — "auto"=跟随主题、色名 或 #hex；null 转为 "auto"（embed 层不保留 null，与 LabelColor 同级）</summary>
    public string ValueColor
    {
        get => _valueColor;
        set
        {
            string newValue = value ?? "auto";
            if (_valueColor == newValue) return;
            _valueColor = newValue;
            _form.UpdateStyle(_labelColor, _valueColor, _itemSpacing, _innerSpacing);
            if (AutoRefresh) ReRender();
        }
    }

    /// <summary>项间距（px，含管道符 `|` 空间）</summary>
    public int ItemSpacing
    {
        get => _itemSpacing;
        set
        {
            if (_itemSpacing == value) return;
            _itemSpacing = Math.Max(1, value);
            _form.UpdateStyle(_labelColor, _valueColor, _itemSpacing, _innerSpacing);
            if (IsEmbedded) _form.Render();
        }
    }

    /// <summary>标签与值间距（px，大字模式自动 +2）</summary>
    public int InnerSpacing
    {
        get => _innerSpacing;
        set
        {
            if (_innerSpacing == value) return;
            _innerSpacing = Math.Max(1, value);
            _form.UpdateStyle(_labelColor, _valueColor, _itemSpacing, _innerSpacing);
            if (IsEmbedded) _form.Render();
        }
    }

    // ────────────── 数据源 ──────────────

    /// <summary>当前显示的数据项列表。替换整个列表或修改列表元素都会在下次定时器渲染时生效</summary>
    public List<TaskbarItem> Items
    {
        get => _form.Items;
        set
        {
            _form.Items = value ?? [];
            if (AutoRefresh) ReRender();
        }
    }

    // ────────────── 事件 ──────────────

    /// <summary>右键点击事件</summary>
    public event EventHandler? RightClicked
    {
        add => _rightClicked += value;
        remove => _rightClicked -= value;
    }

    /// <summary>双击事件</summary>
    public event EventHandler? DoubleClicked
    {
        add => _doubleClicked += value;
        remove => _doubleClicked -= value;
    }

    /// <summary>悬停状态变化事件（含鼠标屏幕坐标，悬停中每 100ms 刷新位置）</summary>
    public event EventHandler<HoverChangedEventArgs>? HoverChanged
    {
        add => _hoverChanged += value;
        remove => _hoverChanged -= value;
    }

    // ────────────── 生命周期 ──────────────

    /// <summary>显示嵌入窗口</summary>
    public void Show()
    {
        if (!_disposed && !_form.IsDisposed)
            _form.Show();
    }

    /// <summary>隐藏嵌入窗口</summary>
    public void Hide()
    {
        if (!_disposed && !_form.IsDisposed)
            _form.Hide();
    }

    /// <summary>强制刷新（重新获取数据 + 重新布局 + 重绘）</summary>
    public void ReRender() => _form.Render();

    /// <summary>释放此嵌入窗口（自动从管理器解引用）</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _manager.Unregister(_resolvedKey, this);
        _form.Dispose();
    }
}
