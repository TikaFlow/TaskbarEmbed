namespace TaskbarEmbed.Internal;

/// <summary>
/// 管理任务栏悬停检测——鼠标进入→延迟触发→离开，通过回调通知外部
/// </summary>
internal class TaskbarTooltipHelper : IDisposable
{
    private const int HOVER_DELAY_MS = 400;
    private const int POLLING_INTERVAL_MS = 500;

    private readonly Form _targetForm;
    private readonly Action<bool>? _hoverCallback;

    private bool _isHovering;
    private System.Windows.Forms.Timer? _hoverTimer;
    private System.Windows.Forms.Timer? _pollingTimer;

    public TaskbarTooltipHelper(Form targetForm, Action<bool>? hoverCallback, bool clickThrough)
    {
        _targetForm = targetForm;
        _hoverCallback = hoverCallback;

        _hoverTimer = new System.Windows.Forms.Timer();
        _hoverTimer.Interval = HOVER_DELAY_MS;
        _hoverTimer.Tick += OnHoverTimerTick;

        SetupMode(clickThrough);
    }

    public void ReloadMode(bool clickThrough) => SetupMode(clickThrough);

    private void SetupMode(bool clickThrough)
    {
        CleanupEvents();

        if (clickThrough)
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
        _hoverTimer?.Stop();
        _hoverTimer?.Start();
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_isHovering)
        {
            _hoverTimer?.Stop();
            _hoverTimer?.Start();
        }
    }

    private void OnMouseLeave(object? sender, EventArgs e)
    {
        _isHovering = false;
        _hoverTimer?.Stop();
        _hoverCallback?.Invoke(false);
    }

    private void OnHoverTimerTick(object? sender, EventArgs e)
    {
        _hoverTimer?.Stop();
        if (_isHovering)
            _hoverCallback?.Invoke(true);
    }

    private void CleanupEvents()
    {
        _pollingTimer?.Stop();
        _pollingTimer?.Dispose();
        _pollingTimer = null;

        if (!_targetForm.IsDisposed)
        {
            _targetForm.MouseEnter -= OnMouseEnter;
            _targetForm.MouseLeave -= OnMouseLeave;
            _targetForm.MouseMove -= OnMouseMove;
        }
    }

    public void Dispose()
    {
        CleanupEvents();
        _hoverTimer?.Stop();
        _hoverTimer?.Dispose();
        _hoverTimer = null;
    }
}