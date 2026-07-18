using static TaskbarEmbed.Internal.NativeMethods;

namespace TaskbarEmbed.Internal;

/// <summary>
/// Win10 任务栏策略——通过调整 MSTaskSwWClass 的位置来腾出空间（挤占式）
/// 特点：挂载到 ReBarWindow32，需要精确控制兄弟窗口位置
/// </summary>
internal class TaskbarStrategyWin10 : ITaskbarStrategy
{
    private const int GAP_TOLERANCE = 1;

    private readonly Form _form;
    private IntPtr _hReBar = IntPtr.Zero;
    private IntPtr _hMin = IntPtr.Zero;

    private int _lastSqueezedWidth = -1;
    private int _lastUsedWidth;
    private int _lastSqueezedHeight = -1;
    private int _lastUsedHeight;
    private bool _lastAlignLeft = true;
    private bool _lastVertical;

    public bool IsReady => _hReBar != IntPtr.Zero && _hMin != IntPtr.Zero;
    public bool HasInternalLayout => true;

    public TaskbarStrategyWin10(Form form) => _form = form;

    public void Attach(IntPtr taskbarHandle)
    {
        InitializeHandles(taskbarHandle);
        IntPtr targetParent = IsReady ? _hReBar : taskbarHandle;

        SetParent(_form.Handle, targetParent);
        ApplyChildWindowStyle(_form.Handle);
    }

    public IntPtr GetExpectedParent(IntPtr taskbarHandle)
    {
        return IsReady ? _hReBar : taskbarHandle;
    }

    public void SetPosition(IntPtr taskbarHandle, int left, int top, int w, int h, bool alignLeft)
    {
        if (!IsReady) InitializeHandles(taskbarHandle);

        if (TryAdjustLayout(w, h, alignLeft, out int win10X, out int win10Y))
        {
            SetWindowPos(_form.Handle, IntPtr.Zero, win10X, win10Y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        }
        else
        {
            SetWindowPos(_form.Handle, IntPtr.Zero, left, top, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }

    public void Restore()
    {
        if (!IsReady) return;
        RestoreLayout();
    }

    private void InitializeHandles(IntPtr hTaskbar)
    {
        _hReBar = FindWindowEx(hTaskbar, IntPtr.Zero, "ReBarWindow32", null);
        if (_hReBar == IntPtr.Zero)
            _hReBar = FindWindowEx(hTaskbar, IntPtr.Zero, "WorkerW", null);

        if (_hReBar != IntPtr.Zero)
        {
            _hMin = FindWindowEx(_hReBar, IntPtr.Zero, "MSTaskSwWClass", null);
            if (_hMin == IntPtr.Zero)
                _hMin = FindWindowEx(_hReBar, IntPtr.Zero, "MSTaskListWClass", null);
        }
    }

    private bool TryAdjustLayout(int w, int h, bool alignLeft, out int x, out int y)
    {
        x = 0; y = 0;
        if (!IsReady) return false;

        if (!GetWindowRect(_hMin, out RECT rMin) || !GetWindowRect(_hReBar, out RECT rBar))
            return false;

        Rectangle rcMin = Rectangle.FromLTRB(rMin.left, rMin.top, rMin.right, rMin.bottom);
        Rectangle rcBar = Rectangle.FromLTRB(rBar.left, rBar.top, rBar.right, rBar.bottom);

        bool isVertical = rcBar.Height > rcBar.Width;

        if (isVertical != _lastVertical)
        {
            _lastSqueezedWidth = -1;
            _lastSqueezedHeight = -1;
            _lastVertical = isVertical;
        }

        if (isVertical)
            return AdjustVerticalLayout(rcMin, rcBar, w, h, alignLeft, out x, out y);
        else
            return AdjustHorizontalLayout(rcMin, rcBar, w, h, alignLeft, out x, out y);
    }

    private bool AdjustVerticalLayout(Rectangle rcMin, Rectangle rcBar, int w, int h, bool alignLeft, out int x, out int y)
    {
        int currentRelTop = rcMin.Top - rcBar.Top;
        int originalRelTop = currentRelTop;
        int originalHeight = rcMin.Height;
        bool isSqueezed = _lastSqueezedHeight > 0 && Math.Abs(rcMin.Height - _lastSqueezedHeight) <= GAP_TOLERANCE;

        if (isSqueezed)
        {
            originalHeight = rcMin.Height + _lastUsedHeight;
            if (_lastAlignLeft)
                originalRelTop = currentRelTop - _lastUsedHeight;
        }

        int effectiveHeight = h;
        int totalUsedHeight = h;
        bool needAdjust = !isSqueezed || totalUsedHeight != _lastUsedHeight || alignLeft != _lastAlignLeft;

        int targetHeight = originalHeight;
        int targetRelTop = originalRelTop;

        if (alignLeft)
        {
            targetRelTop += effectiveHeight;
            targetHeight = originalHeight - effectiveHeight;
            y = originalRelTop;
        }
        else
        {
            y = rcBar.Height - h;
            targetHeight = y - originalRelTop;
        }

        if (needAdjust)
        {
            if (targetHeight > 0)
            {
                if (!MoveWindow(_hMin, 0, targetRelTop, rcMin.Width, targetHeight, true))
                    System.Diagnostics.Debug.WriteLine("[Win32] MoveWindow (垂直挤占) 失败");
                _lastSqueezedHeight = targetHeight;
                _lastUsedHeight = originalHeight - targetHeight;
                _lastAlignLeft = alignLeft;
            }
        }
        else
        {
            _lastSqueezedHeight = rcMin.Height;
        }

        x = (rcBar.Width - w) / 2;
        return true;
    }

    private bool AdjustHorizontalLayout(Rectangle rcMin, Rectangle rcBar, int w, int h, bool alignLeft, out int x, out int y)
    {
        int currentRelLeft = rcMin.Left - rcBar.Left;
        int originalRelLeft = currentRelLeft;
        int originalWidth = rcMin.Width;
        bool isSqueezed = _lastSqueezedWidth > 0 && Math.Abs(rcMin.Width - _lastSqueezedWidth) <= GAP_TOLERANCE;

        if (isSqueezed)
        {
            originalWidth = rcMin.Width + _lastUsedWidth;
            if (_lastAlignLeft)
                originalRelLeft = currentRelLeft - _lastUsedWidth;
        }

        int effectiveWidth = w;
        int totalUsedWidth = w;
        bool needAdjust = !isSqueezed || totalUsedWidth != _lastUsedWidth || alignLeft != _lastAlignLeft;

        int targetWidth = originalWidth;
        int targetRelLeft = originalRelLeft;

        if (alignLeft)
        {
            targetRelLeft += effectiveWidth;
            targetWidth = originalWidth - effectiveWidth;
            x = originalRelLeft;
        }
        else
        {
            x = rcBar.Width - w;
            targetWidth = x - originalRelLeft;
        }

        if (needAdjust)
        {
            if (targetWidth > 0)
            {
                if (!MoveWindow(_hMin, targetRelLeft, 0, targetWidth, rcMin.Height, true))
                    System.Diagnostics.Debug.WriteLine("[Win32] MoveWindow (水平挤占) 失败");
                _lastSqueezedWidth = targetWidth;
                _lastUsedWidth = originalWidth - targetWidth;
                _lastAlignLeft = alignLeft;
            }
        }
        else
        {
            _lastSqueezedWidth = rcMin.Width;
        }

        y = (rcBar.Height - h) / 2;
        return true;
    }

    private void RestoreLayout()
    {
        if (_lastSqueezedWidth == -1 && _lastSqueezedHeight == -1) return;
        if (!GetWindowRect(_hMin, out RECT rMin) || !GetWindowRect(_hReBar, out RECT rBar)) return;

        Rectangle rcMin = Rectangle.FromLTRB(rMin.left, rMin.top, rMin.right, rMin.bottom);
        Rectangle rcBar = Rectangle.FromLTRB(rBar.left, rBar.top, rBar.right, rBar.bottom);
        bool isVertical = rcBar.Height > rcBar.Width;

        if (isVertical)
        {
            int currentRelTop = rcMin.Top - rcBar.Top;
            int originalRelTop = _lastAlignLeft ? currentRelTop - _lastUsedHeight : currentRelTop;
            int originalHeight = rcMin.Height + _lastUsedHeight;
            if (originalHeight > 0 && originalRelTop >= 0)
                if (!MoveWindow(_hMin, 0, originalRelTop, rcMin.Width, originalHeight, true))
                    System.Diagnostics.Debug.WriteLine("[Win32] MoveWindow (恢复垂直布局) 失败");
        }
        else
        {
            int currentRelLeft = rcMin.Left - rcBar.Left;
            int originalRelLeft = _lastAlignLeft ? currentRelLeft - _lastUsedWidth : currentRelLeft;
            int originalWidth = rcMin.Width + _lastUsedWidth;
            if (originalWidth > 0 && originalRelLeft >= 0)
                if (!MoveWindow(_hMin, originalRelLeft, 0, originalWidth, rcMin.Height, true))
                    System.Diagnostics.Debug.WriteLine("[Win32] MoveWindow (恢复水平布局) 失败");
        }

        _lastSqueezedWidth = -1;
        _lastSqueezedHeight = -1;
    }

    private static void ApplyChildWindowStyle(IntPtr hWnd)
    {
        int style = (int)(long)GetWindowLongPtr(hWnd, GWL_STYLE);
        style &= (int)~0x80000000;
        style |= WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS;
        SetWindowLongPtr(hWnd, GWL_STYLE, (IntPtr)style);
    }
}