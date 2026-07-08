namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏布局引擎——将 TaskbarItem 列表计算为带有 Bounds 的 RenderedItem 列表
/// 支持单行（所有项排一行）和双行（奇偶项分上下行）两种模式
/// </summary>
internal class HorizontalLayout
{
    private readonly TaskbarFontConfig _fontConfig;
    private readonly int _padding;
    private readonly float _dpiScale;

    public HorizontalLayout(TaskbarFontConfig fontConfig)
    {
        _fontConfig = fontConfig;
        _padding = fontConfig.InnerSpacing;
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        _dpiScale = g.DpiX / 96f;
    }

    public int S(int val) => Math.Max(1, (int)(val * _dpiScale));

    /// <summary>
    /// 构建布局，为每个 item 计算在任务栏中的位置和宽度
    /// </summary>
    public (List<RenderedItem> RenderedItems, int PanelWidth) Build(
        List<TaskbarItem> items, int taskbarHeight = 32,
        TaskbarDisplayMode mode = TaskbarDisplayMode.DualLine, int maxWidth = 0)
    {
        return mode == TaskbarDisplayMode.SingleLine
            ? BuildSingleLine(items, taskbarHeight, maxWidth)
            : BuildDualLine(items, taskbarHeight, maxWidth);
    }

    // ═══════════════════ 单行模式 ═══════════════════

    private (List<RenderedItem> RenderedItems, int PanelWidth) BuildSingleLine(
        List<TaskbarItem> items, int taskbarHeight, int maxWidth)
    {
        var rendered = new List<RenderedItem>(items.Count);
        if (items.Count == 0) return (rendered, 0);

        var font = TaskbarRenderer.GetFont(_fontConfig.Family, _fontConfig.Size, _fontConfig.Bold);
        int padV = _fontConfig.VerticalPadding;
        int rowH = taskbarHeight - S(padV * 2);
        if (rowH < 14) rowH = taskbarHeight;

        int totalWidth = 0;
        var widths = new int[items.Count];

        using (font)
        {
            for (int i = 0; i < items.Count; i++)
            {
                int w = MeasureItemWidth(items[i], font);
                widths[i] = w;
                totalWidth += w + (i < items.Count - 1 ? S(_fontConfig.ItemSpacing) : 0);
            }
        }

        // 等比缩小
        if (maxWidth > 0 && totalWidth > maxWidth)
        {
            float scale = (float)maxWidth / totalWidth;
            totalWidth = 0;
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = Math.Max(20, (int)(widths[i] * scale));
                totalWidth += widths[i] + (i < items.Count - 1 ? S(_fontConfig.ItemSpacing) : 0);
            }
        }

        int x = 0;
        for (int i = 0; i < items.Count; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label,
                Value = items[i].Value,
                ColorState = (int)items[i].ColorState,
                Bounds = new Rectangle(x, S(padV), widths[i], rowH),
            });
            x += widths[i] + S(_fontConfig.ItemSpacing);
        }

        return (rendered, totalWidth);
    }

    // ═══════════════════ 双行模式 ═══════════════════

    private (List<RenderedItem> RenderedItems, int PanelWidth) BuildDualLine(
        List<TaskbarItem> items, int taskbarHeight, int maxWidth)
    {
        var rendered = new List<RenderedItem>(items.Count);
        if (items.Count == 0) return (rendered, 0);

        var font = TaskbarRenderer.GetFont(_fontConfig.Family, _fontConfig.Size, _fontConfig.Bold);
        // 双行：对齐 LiteMonitor 原有逻辑
        // 原版：VOff = VerticalPadding(默认2), fixOffset = 1
        //   Top:    Y = VOff + 1,  H = halfH - VOff
        //   Bottom: Y = halfH - VOff + 1, H = halfH
        int vOff = S(_fontConfig.VerticalPadding);
        int halfH = taskbarHeight / 2;
        int rowH = halfH;

        // 计算每个 item 的宽度
        int n = items.Count;
        var w = new int[n];
        using (font)
            for (int i = 0; i < n; i++) w[i] = MeasureItemWidth(items[i], font);

        // 找到最佳分割点：让两行总宽度差异最小
        int bestSplit = 0, bestDiff = int.MaxValue;
        for (int split = 1; split < n; split++) // 第 split 个元素之后切分
        {
            int left = 0, right = 0;
            for (int i = 0; i < split; i++) left += w[i];
            for (int i = split; i < n; i++) right += w[i];
            int diff = Math.Abs(left - right);
            if (diff < bestDiff) { bestDiff = diff; bestSplit = split; }
        }

        // 两行各自的宽度
        int spacing = S(_fontConfig.ItemSpacing);
        int topWidth = 0, botWidth = 0;
        for (int i = 0; i < bestSplit; i++)
            topWidth += w[i] + (i < bestSplit - 1 ? spacing : 0);
        for (int i = bestSplit; i < n; i++)
            botWidth += w[i] + (i < n - 1 ? spacing : 0);

        int panelWidth = Math.Max(topWidth, botWidth);

        // 等比缩小
        if (maxWidth > 0 && panelWidth > maxWidth)
        {
            float scale = (float)maxWidth / panelWidth;
            for (int i = 0; i < n; i++) w[i] = Math.Max(20, (int)(w[i] * scale));
            panelWidth = maxWidth;
        }

        // 布局：上行
        int x = 0;
        for (int i = 0; i < bestSplit; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label, Value = items[i].Value,
                ColorState = (int)items[i].ColorState,
                Bounds = new Rectangle(x, vOff, w[i], rowH - vOff),
            });
            x += w[i] + spacing;
        }

        // 布局：下行
        x = 0;
        for (int i = bestSplit; i < n; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label, Value = items[i].Value,
                ColorState = (int)items[i].ColorState,
                Bounds = new Rectangle(x, rowH + S(2), w[i], rowH - S(2)),
            });
            x += w[i] + spacing;
        }

        return (rendered, panelWidth);
    }

    private int MeasureItemWidth(TaskbarItem item, Font font)
    {
        string label = (!string.IsNullOrEmpty(item.Label) && item.Label != " ") ? item.Label : "";
        string value = item.Value ?? "";
        int w = 0;
        int pad = S(_padding);

        if (!string.IsNullOrEmpty(label))
            w += TextRenderer.MeasureText(label, font, Size.Empty, TextFormatFlags.NoPadding).Width + pad;

        if (!string.IsNullOrEmpty(value))
            w += TextRenderer.MeasureText(value, font, Size.Empty, TextFormatFlags.NoPadding).Width;

        return w + S(4);
    }
}