namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏布局引擎——将 TaskbarItem 列表计算为带有 Bounds 的 RenderedItem 列表
/// 支持单行、双行平衡分割、双行垂直排列（奇偶分列+列宽对齐）三种模式
/// </summary>
internal class HorizontalLayout
{
    // 内容区左右内边距（确保文字不紧贴系统组件）
    private const int HorzPadding = 8;

    // DPI 比例缓存（5s 刷新，适应运行时 DPI 变化）
    private static float _cachedDpiScale;
    private static DateTime _lastDpiFetch = DateTime.MinValue;

    private static float GetSystemDpiScale()
    {
        if (_lastDpiFetch != DateTime.MinValue && (DateTime.Now - _lastDpiFetch).TotalSeconds < 5)
            return _cachedDpiScale;

        using var g = Graphics.FromHwnd(IntPtr.Zero);
        _cachedDpiScale = g.DpiX / 96f;
        _lastDpiFetch = DateTime.Now;
        return _cachedDpiScale;
    }

    private readonly TaskbarFontConfig _fontConfig;
    private readonly int _defaultGap;
    private readonly bool _isLarge;
    private readonly float _dpiScale;

    public HorizontalLayout(TaskbarFontConfig fontConfig)
    {
        _fontConfig = fontConfig;
        _defaultGap = fontConfig.InnerSpacing;
        _isLarge = fontConfig.Size >= 10 && fontConfig.Bold;
        _dpiScale = GetSystemDpiScale();
    }

    public int S(int val) => Math.Max(1, (int)(val * _dpiScale));

    /// <summary>
    /// 构建布局，为每个 item 计算在任务栏中的位置和宽度
    /// </summary>
    public (List<RenderedItem> RenderedItems, int PanelWidth) Build(
        List<TaskbarItem> items, int taskbarHeight = 32,
        TaskbarDisplayMode mode = TaskbarDisplayMode.DualLine, int maxWidth = 0,
        bool compactMode = false)
    {
        // 过滤无渲染内容的项（ShowLabel=false 且 Value 为空，或标签和数值都为空）
        items = items.Where(HasRenderableContent).ToList();

        List<RenderedItem> rendered;
        int panelWidth;

        // 仅 1 项时强制单行，避免双行视觉不对称
        if (items.Count == 1)
            (rendered, panelWidth) = BuildSingleLine(items, taskbarHeight, maxWidth);
        else if (mode == TaskbarDisplayMode.SingleLine)
            (rendered, panelWidth) = BuildSingleLine(items, taskbarHeight, maxWidth);
        else if (compactMode)
            (rendered, panelWidth) = BuildDualLineBalanced(items, taskbarHeight, maxWidth);
        else
            (rendered, panelWidth) = BuildDualLineVA(items, taskbarHeight, maxWidth);

        // 应用内容区左右内边距
        if (rendered.Count > 0)
        {
            foreach (var item in rendered)
                item.Bounds = new Rectangle(
                    item.Bounds.X + HorzPadding,
                    item.Bounds.Y,
                    item.Bounds.Width,
                    item.Bounds.Height);
            panelWidth += 2 * HorzPadding;
        }

        return (rendered, panelWidth);
    }

    // ───────────────── 工具方法 ─────────────────

    /// <summary>判断 item 是否有可渲染的内容</summary>
    private static bool HasRenderableContent(TaskbarItem item)
    {
        bool hasLabel = item.ShowLabel && !string.IsNullOrEmpty(item.Label) && item.Label != " ";
        bool hasValue = !string.IsNullOrEmpty(item.Value);
        return hasLabel || hasValue;
    }

    /// <summary>获取 item 的有效间距（优先 per-item 配置，否则全局默认；大字模式 +2）</summary>
    private int GetEffectiveGap(TaskbarItem item)
    {
        int baseGap = item.InnerSpacing ?? _defaultGap;
        return _isLarge ? baseGap + 2 : baseGap;
    }

    // 管道符 `|` 宽度缓存（两种尺寸：常规/大字；跨 embed 共享，5s TTL）
    private static int? _pipeWidthNormal;
    private static int? _pipeWidthLarge;
    private static DateTime _lastPipeFetch = DateTime.MinValue;

    /// <summary>测量管道符 `|` 的宽度（按字体尺寸缓存，5s TTL）</summary>
    private static int MeasurePipeWidth(Font font, bool isLarge)
    {
        if (_lastPipeFetch != DateTime.MinValue && (DateTime.Now - _lastPipeFetch).TotalSeconds < 5)
        {
            if (isLarge && _pipeWidthLarge.HasValue) return _pipeWidthLarge.Value;
            if (!isLarge && _pipeWidthNormal.HasValue) return _pipeWidthNormal.Value;
        }

        int w = TextRenderer.MeasureText("|", font, Size.Empty, TextFormatFlags.NoPadding).Width;
        if (isLarge) _pipeWidthLarge = w;
        else _pipeWidthNormal = w;
        _lastPipeFetch = DateTime.Now;
        return w;
    }

    /// <summary>
    /// 计算项之间的完整间距（含管道符 `|` 居中）
    /// ItemSpacing 平分在 | 两侧，奇数则加 1 后平分
    /// </summary>
    private int GetItemGap(Font font)
    {
        int s = S(_fontConfig.ItemSpacing);
        int half = (s + 1) / 2;          // 奇数向上取整再平分
        int pipe = MeasurePipeWidth(font, _isLarge);
        return half + pipe + half;       // 总间距 = 左侧 + | + 右侧
    }

    private int MeasureItemWidth(TaskbarItem item, Font font, int gap)
    {
        bool showLabel = item.ShowLabel && !string.IsNullOrEmpty(item.Label) && item.Label != " ";
        string label = showLabel ? item.Label! : "";
        string value = item.Value ?? "";
        int w = 0;
        int pad = S(gap);

        if (showLabel && !string.IsNullOrEmpty(label))
            w += TextRenderer.MeasureText(label, font, Size.Empty, TextFormatFlags.NoPadding).Width + pad;

        if (!string.IsNullOrEmpty(value))
            w += TextRenderer.MeasureText(value, font, Size.Empty, TextFormatFlags.NoPadding).Width;

        return w + S(4);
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

        int gap = GetItemGap(font);
        int totalWidth = 0;
        var widths = new int[items.Count];

        using (font)
        {
            for (int i = 0; i < items.Count; i++)
            {
                int itemGap = GetEffectiveGap(items[i]);
                int w = MeasureItemWidth(items[i], font, itemGap);
                widths[i] = w;
                totalWidth += w + (i < items.Count - 1 ? gap : 0);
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
                totalWidth += widths[i] + (i < items.Count - 1 ? gap : 0);
            }
        }

        int x = 0;
        for (int i = 0; i < items.Count; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label,
                Value = items[i].Value,
                LabelColor = items[i].LabelColor, ValueColor = items[i].ValueColor,
                ShowLabel = items[i].ShowLabel,
                Bounds = new Rectangle(x, S(padV), widths[i], rowH),
            });
            x += widths[i] + gap;
        }

        return (rendered, totalWidth);
    }

    // ═══════════════════ 双行·平衡分割 ═══════════════════

    private (List<RenderedItem> RenderedItems, int PanelWidth) BuildDualLineBalanced(
        List<TaskbarItem> items, int taskbarHeight, int maxWidth)
    {
        var rendered = new List<RenderedItem>(items.Count);
        if (items.Count == 0) return (rendered, 0);

        var font = TaskbarRenderer.GetFont(_fontConfig.Family, _fontConfig.Size, _fontConfig.Bold);
        int vOff = S(_fontConfig.VerticalPadding);
        int rowH = taskbarHeight / 2;

        // 计算每个 item 的宽度
        int n = items.Count;
        var w = new int[n];
        using (font)
            for (int i = 0; i < n; i++)
                w[i] = MeasureItemWidth(items[i], font, GetEffectiveGap(items[i]));

        // 找到最佳分割点：让两行总宽度差异最小（含 item 间距 + 管道符）
        int bestSplit = 0, bestDiff = int.MaxValue;
        int gap = GetItemGap(font);
        for (int split = 1; split < n; split++)
        {
            int left = 0, right = 0;
            for (int i = 0; i < split; i++)
                left += w[i] + (i < split - 1 ? gap : 0);
            for (int i = split; i < n; i++)
                right += w[i] + (i < n - 1 ? gap : 0);
            int diff = Math.Abs(left - right);
            if (diff < bestDiff) { bestDiff = diff; bestSplit = split; }
        }

        // 两行各自的宽度（复用 gap）
        int topWidth = 0, botWidth = 0;
        for (int i = 0; i < bestSplit; i++)
            topWidth += w[i] + (i < bestSplit - 1 ? gap : 0);
        for (int i = bestSplit; i < n; i++)
            botWidth += w[i] + (i < n - 1 ? gap : 0);

        int panelWidth = Math.Max(topWidth, botWidth);

        // 等比缩小
        if (maxWidth > 0 && panelWidth > maxWidth)
        {
            float scale = (float)maxWidth / panelWidth;
            for (int i = 0; i < n; i++) w[i] = Math.Max(20, (int)(w[i] * scale));
            panelWidth = maxWidth;
        }

        // 布局：上半部分（Y=vOff，高度=rowH - vOff）
        int x = 0;
        for (int i = 0; i < bestSplit; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label, Value = items[i].Value,
                LabelColor = items[i].LabelColor, ValueColor = items[i].ValueColor,
                ShowLabel = items[i].ShowLabel,
                Bounds = new Rectangle(x, vOff, w[i], rowH - vOff),
            });
            x += w[i] + gap;
        }

        // 布局：下半部分（Y=rowH+S(2)，高度=rowH-S(2)；实测 S(2) 与上行 vOff 配合视觉均匀，baseline 补偿所致）
        x = 0;
        for (int i = bestSplit; i < n; i++)
        {
            rendered.Add(new RenderedItem
            {
                Label = items[i].Label, Value = items[i].Value,
                LabelColor = items[i].LabelColor, ValueColor = items[i].ValueColor,
                ShowLabel = items[i].ShowLabel,
                Bounds = new Rectangle(x, rowH + S(2), w[i], rowH - S(2)),
            });
            x += w[i] + gap;
        }

        return (rendered, panelWidth);
    }

    // ═══════════════════ 双行·垂直排列 ═══════════════════

    private (List<RenderedItem> RenderedItems, int PanelWidth) BuildDualLineVA(
        List<TaskbarItem> items, int taskbarHeight, int maxWidth)
    {
        var rendered = new List<RenderedItem>(items.Count);
        if (items.Count == 0) return (rendered, 0);

        var font = TaskbarRenderer.GetFont(_fontConfig.Family, _fontConfig.Size, _fontConfig.Bold);
        int vOff = S(_fontConfig.VerticalPadding);
        int rowH = taskbarHeight / 2;

        // 计算所有项的天然宽度
        int n = items.Count;
        var widths = new int[n];
        using (font)
            for (int i = 0; i < n; i++)
                widths[i] = MeasureItemWidth(items[i], font, GetEffectiveGap(items[i]));

        // 按列配对：(0,1), (2,3), (4,5)... 取每列最大宽度
        int colCount = (n + 1) / 2; // 列数 = ceil(n/2)
        var colWidths = new int[colCount];
        for (int col = 0; col < colCount; col++)
        {
            int topIdx = col * 2;
            int botIdx = col * 2 + 1;
            int wTop = topIdx < n ? widths[topIdx] : 0;
            int wBot = botIdx < n ? widths[botIdx] : 0;
            colWidths[col] = Math.Max(wTop, wBot);
        }

        // 计算总宽度 + 等比缩小
        int gap = GetItemGap(font);
        int panelWidth = 0;
        for (int col = 0; col < colCount; col++)
            panelWidth += colWidths[col] + (col < colCount - 1 ? gap : 0);

        if (maxWidth > 0 && panelWidth > maxWidth)
        {
            float scale = (float)maxWidth / panelWidth;
            panelWidth = 0;
            for (int col = 0; col < colCount; col++)
            {
                colWidths[col] = Math.Max(20, (int)(colWidths[col] * scale));
                panelWidth += colWidths[col] + (col < colCount - 1 ? gap : 0);
            }
        }

        // 上行：偶数位 (0, 2, 4...)
        int x = 0;
        for (int col = 0; col < colCount; col++)
        {
            int idx = col * 2;
            if (idx < n)
            {
                rendered.Add(new RenderedItem
                {
                    Label = items[idx].Label,
                    Value = items[idx].Value,
                    LabelColor = items[idx].LabelColor, ValueColor = items[idx].ValueColor,
                    ShowLabel = items[idx].ShowLabel,
                    Bounds = new Rectangle(x, vOff, colWidths[col], rowH - vOff),
                });
            }
            x += colWidths[col] + gap;
        }

        // 下行：奇数位（Y=rowH+S(2)，高度=rowH-S(2)；与上行 vOff 配合视觉均匀，baseline 补偿所致）
        x = 0;
        for (int col = 0; col < colCount; col++)
        {
            int idx = col * 2 + 1;
            if (idx < n)
            {
                rendered.Add(new RenderedItem
                {
                    Label = items[idx].Label,
                    Value = items[idx].Value,
                    LabelColor = items[idx].LabelColor, ValueColor = items[idx].ValueColor,
                    ShowLabel = items[idx].ShowLabel,
                    Bounds = new Rectangle(x, rowH + S(2), colWidths[col], rowH - S(2)),
                });
            }
            x += colWidths[col] + gap;
        }

        return (rendered, panelWidth);
    }
}