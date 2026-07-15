namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏悬停检测——坐标轮询检测鼠标进入/离开，即时回调通知外部
/// 内嵌分层窗口的 MouseEnter/MouseLeave 不可靠，始终使用轮询
/// 事件序列：检测到进入即发 MoveIn，之后每 100ms 发 MoveTo，离开发 MoveOut
/// </summary>
internal class TaskbarTooltipHelper : IDisposable
{
    private const int POLLING_INTERVAL_MS = 100;

    private readonly Form _targetForm;
    private readonly Action<HoverType, Point>? _hoverCallback;
    private readonly System.Windows.Forms.Timer _pollingTimer = new();

    private bool _isHovering;
    private bool _lastContainsMouse;

    public TaskbarTooltipHelper(Form targetForm, Action<HoverType, Point>? hoverCallback)
    {
        _targetForm = targetForm;
        _hoverCallback = hoverCallback;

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
            // 进入：立即发 MoveIn
            _isHovering = true;
            _lastContainsMouse = true;
            _hoverCallback?.Invoke(HoverType.MoveIn, pos);
        }
        else if (!containsMouse && _lastContainsMouse)
        {
            // 离开：发 MoveOut
            _isHovering = false;
            _lastContainsMouse = false;
            _hoverCallback?.Invoke(HoverType.MoveOut, pos);
        }
        else if (_isHovering)
        {
            // 悬停中：每 100ms 发 MoveTo 刷新坐标
            _hoverCallback?.Invoke(HoverType.MoveTo, pos);
        }
    }

    public void Dispose()
    {
        _pollingTimer.Stop();
        _pollingTimer.Dispose();
    }
}
