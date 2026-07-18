using static TaskbarEmbed.Internal.NativeMethods;

namespace TaskbarEmbed.Internal;

/// <summary>
/// Win11 任务栏策略——使用 SetParent 将窗口挂载到 Shell_TrayWnd
/// 特点：依赖系统自身的布局，不需要手动挤占空间
/// </summary>
internal class TaskbarStrategyWin11 : ITaskbarStrategy
{
    private readonly Form _form;

    public bool IsReady => true;
    public bool HasInternalLayout => false;

    public TaskbarStrategyWin11(Form form) => _form = form;

    public void Attach(IntPtr taskbarHandle)
    {
        SetParent(_form.Handle, taskbarHandle);
        ApplyChildWindowStyle(_form.Handle);
    }

    public void SetPosition(IntPtr taskbarHandle, int left, int top, int w, int h, bool alignLeft)
    {
        IntPtr currentParent = GetParent(_form.Handle);
        bool isAttached = currentParent == taskbarHandle;

        int finalX = left;
        int finalY = top;

        if (isAttached)
        {
            if (GetWindowRect(taskbarHandle, out RECT parentRect))
            {
                finalX = left - parentRect.left;
                finalY = top - parentRect.top;
            }
            else
            {
                POINT pt = new() { X = left, Y = top };
                ScreenToClient(taskbarHandle, ref pt);
                finalX = pt.X;
                finalY = pt.Y;
            }

            SetWindowPos(_form.Handle, IntPtr.Zero, finalX, finalY, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        }
        else
        {
            IntPtr HWND_TOPMOST = (IntPtr)(-1);
            SetWindowPos(_form.Handle, HWND_TOPMOST, finalX, finalY, w, h, SWP_NOACTIVATE);
        }
    }

    public void Restore() { /* Win11 没有修改系统窗口，无需恢复 */ }

    public IntPtr GetExpectedParent(IntPtr taskbarHandle) => taskbarHandle;

    private static void ApplyChildWindowStyle(IntPtr hWnd)
    {
        int style = (int)(long)GetWindowLongPtr(hWnd, GWL_STYLE);
        style &= (int)~0x80000000;
        style |= WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS;
        SetWindowLongPtr(hWnd, GWL_STYLE, (IntPtr)style);
    }
}