namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏集成策略接口——定义不同系统版本下任务栏挂载和布局的统一行为
/// </summary>
internal interface ITaskbarStrategy
{
    /// <summary>是否准备就绪</summary>
    bool IsReady { get; }

    /// <summary>挂载到任务栏</summary>
    void Attach(IntPtr taskbarHandle);

    /// <summary>设置位置和大小</summary>
    void SetPosition(IntPtr taskbarHandle, int left, int top, int w, int h, int manualOffset, bool alignLeft);

    /// <summary>恢复任务栏原始布局（如果做过修改）</summary>
    void Restore();

    /// <summary>获取期望的父窗口句柄（用于检测是否脱离）</summary>
    IntPtr GetExpectedParent(IntPtr taskbarHandle);

    /// <summary>是否拥有内部布局逻辑（如 Win10 挤占模式）</summary>
    bool HasInternalLayout { get; }
}