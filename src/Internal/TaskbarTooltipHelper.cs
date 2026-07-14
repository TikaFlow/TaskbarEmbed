namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏悬停检测——坐标轮询检测鼠标进入/离开，延迟回调通知外部
/// 内嵌分层窗口的 MouseEnter/MouseLeave 不可靠，始终使用轮询
/// </summary>
internal class TaskbarTooltipHelper : IDisposable
{
    private const int HOVER_DELAY_MS = 100;
    private const int POLLING_INTERVAL_MS = 100;

    private readonly Form _targetForm;
    private readonly Action<bool, Point>? _hoverCallback;
    private readonly System.Windows.Forms.Timer _pollingTimer = new();
    private readonly System.Windows.Forms.Timer _hoverTimer = new();

    private bool _isHovering;
    private bool _lastContainsMouse;

    public TaskbarTooltipHelper(Form targetForm, Action<bool, Point>? hoverCallback)
    {
        _targetForm = targetForm;
        _hoverCallback = hoverCallback;

        _hoverTimer.Interval = HOVER_DELAY_MS;
        _hoverTimer.Tick += OnHoverTimerTick;

        _pollingTimer.Interval = POLLING_INTERVAL_MS;
        _pollingTimer.Tick += OnPoll;
        _pollingTimer.Start();
    }

    private void OnPoll(object? sender, EventArgs e)
    {
        if (_targetForm.IsDisposed) return;

        var rect = _targetForm.RectangleToScreen(_targetForm.ClientRectangle);
        var pos = Cursor.Position;
        bool containsMouse = rect.Contains(pos);

        if (containsMouse && !_lastContainsMouse)
        {
            // 进入
            _isHovering = true;
            _lastContainsMouse = true;
            _hoverTimer.Stop();
            _hoverTimer.Start();
        }
        else if (!containsMouse && _lastContainsMouse)
        {
            // 离开
            _isHovering = false;
            _lastContainsMouse = false;
            _hoverTimer.Stop();
            _hoverCallback?.Invoke(false, pos);
        }
        else if (_isHovering)
        {
            // 悬停中持续刷新位置
            _hoverCallback?.Invoke(true, pos);
        }
    }

    private void OnHoverTimerTick(object? sender, EventArgs e)
    {
        _hoverTimer.Stop();
        if (_isHovering)
            _hoverCallback?.Invoke(true, Cursor.Position);
    }

    public void Dispose()
    {
        _hoverTimer.Stop();
        _hoverTimer.Dispose();
        _pollingTimer.Stop();
        _pollingTimer.Dispose();
    }
}