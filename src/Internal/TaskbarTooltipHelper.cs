namespace TaskbarEmbed.Internal;

/// <summary>
/// 管理任务栏悬浮提示逻辑
/// </summary>
internal class TaskbarTooltipHelper : IDisposable
{
    private const int HOVER_DELAY_MS = 400;
    private const int POLLING_INTERVAL_MS = 500;

    private readonly Form _targetForm;
    private readonly Func<List<TooltipGroup>?>? _tooltipSource;
    private readonly TaskbarEmbedOptions _options;

    private LiteTooltipForm? _tooltipForm;
    private bool _isHovering;
    private System.Windows.Forms.Timer? _hoverTimer;
    private System.Windows.Forms.Timer? _pollingTimer;
    private bool _canShow;

    public TaskbarTooltipHelper(Form targetForm, Func<List<TooltipGroup>?>? tooltipSource, TaskbarEmbedOptions options)
    {
        _targetForm = targetForm;
        _tooltipSource = tooltipSource;
        _options = options;

        if (_options.TooltipEnabled)
            SetupMode();
    }

    public void ReloadMode()
    {
        Cleanup();
        if (_options.TooltipEnabled)
            SetupMode();
    }

    private void SetupMode()
    {
        if (!_options.TooltipEnabled) return;

        _tooltipForm = new LiteTooltipForm();
        _hoverTimer = new System.Windows.Forms.Timer();
        _hoverTimer.Interval = HOVER_DELAY_MS;
        _hoverTimer.Tick += OnHoverTimerTick;

        if (_options.ClickThrough)
        {
            // 穿透模式：坐标轮询
            _pollingTimer = new System.Windows.Forms.Timer();
            _pollingTimer.Interval = POLLING_INTERVAL_MS;
            _pollingTimer.Tick += OnPollingTimerTick;
            _pollingTimer.Start();
        }
        else
        {
            _targetForm.MouseEnter += OnMouseEnter;
            _targetForm.MouseLeave += OnMouseLeave;
            _targetForm.MouseMove += OnMouseMove;
        }
    }

    private void OnPollingTimerTick(object? sender, EventArgs e)
    {
        if (_targetForm.IsDisposed) return;
        bool containsMouse = _targetForm.Bounds.Contains(Cursor.Position);

        if (containsMouse && !_isHovering)
            OnMouseEnter(sender, e);
        else if (!containsMouse && _isHovering)
            OnMouseLeave(sender, e);
    }

    private void OnMouseEnter(object? sender, EventArgs e)
    {
        _isHovering = true;
        _canShow = false;
        _hoverTimer?.Stop();
        _hoverTimer?.Start();
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (_tooltipForm != null && !_tooltipForm.Visible)
        {
            _hoverTimer?.Stop();
            _hoverTimer?.Start();
        }
    }

    private void OnMouseLeave(object? sender, EventArgs e)
    {
        _isHovering = false;
        _canShow = false;
        _hoverTimer?.Stop();
        _tooltipForm?.Hide();
    }

    private void OnHoverTimerTick(object? sender, EventArgs e)
    {
        _hoverTimer?.Stop();
        if (_isHovering)
        {
            _canShow = true;
            UpdateContent();
        }
    }

    public void UpdateContent()
    {
        if (_tooltipForm == null || _tooltipForm.IsDisposed || !_options.TooltipEnabled) return;

        if (!_isHovering)
        {
            if (_tooltipForm.Visible) _tooltipForm.Hide();
            return;
        }

        if (!_canShow && !_tooltipForm.Visible) return;

        var groups = _tooltipSource?.Invoke();
        if (groups == null || groups.Count == 0)
        {
            if (_tooltipForm.Visible) _tooltipForm.Hide();
            return;
        }

        float scale = 1.0f;
        bool isBold = _options.Font?.Bold ?? false;

        _tooltipForm.SetData(groups, scale, isBold);

        if (!_tooltipForm.Visible)
        {
            var rect = _targetForm.RectangleToScreen(_targetForm.ClientRectangle);
            _tooltipForm.UpdatePosition(rect, Cursor.Position);
            _tooltipForm.Show(_targetForm);
        }
    }

    private void Cleanup()
    {
        if (!_targetForm.IsDisposed)
        {
            _targetForm.MouseEnter -= OnMouseEnter;
            _targetForm.MouseLeave -= OnMouseLeave;
            _targetForm.MouseMove -= OnMouseMove;
        }

        _hoverTimer?.Stop();
        _hoverTimer?.Dispose();
        _hoverTimer = null;

        _pollingTimer?.Stop();
        _pollingTimer?.Dispose();
        _pollingTimer = null;

        _tooltipForm?.Dispose();
        _tooltipForm = null;
    }

    public void Dispose() => Cleanup();
}