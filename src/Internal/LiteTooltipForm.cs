namespace TaskbarEmbed.Internal;

/// <summary>
/// 轻量级悬浮提示窗体——显示 TooltipGroup 的分组内容
/// </summary>
internal class LiteTooltipForm : Form
{
    private const int PADDING_X = 10;
    private const int PADDING_Y = 8;
    private const int ROW_HEIGHT = 22;
    private const int GROUP_GAP = 4;

    private List<TooltipGroup>? _groups;
    private int _totalWidth;
    private int _totalHeight;
    private float _scale = 1.0f;
    private bool _isBold;
    private readonly Color _bgColor = Color.FromArgb(43, 45, 49);
    private readonly Color _borderColor = Color.FromArgb(60, 60, 60);
    private readonly Color _separatorColor = Color.FromArgb(80, 80, 80);
    private readonly Color _labelColor = Color.FromArgb(220, 220, 220);

    public LiteTooltipForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.Black;

        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>
    /// 设置数据并计算布局
    /// </summary>
    public void SetData(List<TooltipGroup> groups, float scale, bool isBold)
    {
        _groups = groups;
        _scale = scale;
        _isBold = isBold;
        CalculateLayout();
        if (Visible) Invalidate();
    }

    private int S(int val) => (int)(val * _scale);

    private void CalculateLayout()
    {
        if (_groups == null || _groups.Count == 0)
        {
            Size = new Size(0, 0);
            return;
        }

        // 简单测量最宽项
        int maxWidth = 160;
        var font = TaskbarRenderer.GetFont("Microsoft YaHei UI",
            Math.Max(8f, 10f - 0.5f), _isBold);
        using (font)
        {
            foreach (var group in _groups)
            {
                foreach (var item in group.Items)
                {
                    string txt = (item.Label ?? "") + (item.Value ?? "");
                    int w = TextRenderer.MeasureText(txt, font,
                        Size.Empty, TextFormatFlags.NoPadding).Width;
                    if (w > maxWidth) maxWidth = w;
                }
            }
        }

        maxWidth += S(PADDING_X * 2);
        _totalWidth = maxWidth;

        int paddingY = S(PADDING_Y);
        int groupGap = S(GROUP_GAP);
        int rowHeight = S(ROW_HEIGHT);

        int totalLines = _groups.Sum(g => g.Items.Count);
        int totalGaps = Math.Max(0, _groups.Count - 1);
        int contentHeight = totalLines * rowHeight + totalGaps * (groupGap * 2 + 1);
        _totalHeight = paddingY * 2 + contentHeight;

        if (Width != _totalWidth || Height != _totalHeight)
            Size = new Size(_totalWidth, _totalHeight);

        Region = null;
    }

    public void UpdatePosition(Rectangle targetRect, Point cursorPosition)
    {
        var screen = Screen.FromRectangle(targetRect);
        Rectangle workArea = screen.WorkingArea;

        int w = Width;
        int h = Height;
        bool isVerticalTaskbar = targetRect.Height > targetRect.Width;

        int x, y;

        if (isVerticalTaskbar)
        {
            y = cursorPosition.Y - h / 2;
            bool isRightSide = (targetRect.Left + targetRect.Width / 2) > (workArea.Left + workArea.Width / 2);

            if (isRightSide)
            {
                x = targetRect.Left - w - S(4);
                if (x < workArea.Left) x = workArea.Left + 4;
            }
            else
            {
                x = targetRect.Right + S(4);
                if (x + w > workArea.Right) x = workArea.Right - w - 4;
            }

            if (y < workArea.Top) y = workArea.Top + 4;
            if (y + h > workArea.Bottom) y = workArea.Bottom - h - 4;
        }
        else
        {
            x = cursorPosition.X - w / 2;
            y = targetRect.Top - h - S(4);

            if (x < workArea.Left) x = workArea.Left + 4;
            if (x + w > workArea.Right) x = workArea.Right - w - 4;

            bool isBottomSide = targetRect.Top > workArea.Top + workArea.Height / 2;

            if (isBottomSide)
            {
                if (y < workArea.Top) y = workArea.Top + 2;
                if (y + h > workArea.Bottom) y = workArea.Bottom - h - 2;
            }
            else
            {
                y = targetRect.Bottom + S(4);
                if (y + h > workArea.Bottom) y = workArea.Bottom - h - 2;
            }
        }

        if (Location.X != x || Location.Y != y)
            Location = new Point(x, y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using (var b = new SolidBrush(_bgColor))
            g.FillRectangle(b, ClientRectangle);

        using (var p = new Pen(_borderColor))
            g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

        if (_groups == null) return;

        int paddingX = S(PADDING_X);
        int paddingY = S(PADDING_Y);
        int rowHeight = S(ROW_HEIGHT);
        int groupGap = S(GROUP_GAP);
        int currentY = paddingY;

        using var penSep = new Pen(_separatorColor);
        var smallFont = TaskbarRenderer.GetFont("Microsoft YaHei UI",
            Math.Max(8f, 10f - 0.5f), _isBold);

        for (int i = 0; i < _groups.Count; i++)
        {
            var group = _groups[i];

            if (i > 0)
            {
                currentY += groupGap;
                g.DrawLine(penSep, paddingX, currentY, Width - paddingX, currentY);
                currentY += 1 + groupGap;
            }

            foreach (var item in group.Items)
            {
                string label = item.Label ?? "";
                string valText = item.Value ?? "";
                Color valColor = _labelColor;
                if (!string.IsNullOrEmpty(item.ColorHex))
                {
                    try { valColor = ColorTranslator.FromHtml(item.ColorHex); }
                    catch { }
                }

                var rectLabel = new Rectangle(paddingX, currentY, Width - paddingX * 2, rowHeight);

                TextRenderer.DrawText(g, label, smallFont, rectLabel, _labelColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

                TextRenderer.DrawText(g, valText, smallFont, rectLabel, valColor,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

                currentY += rowHeight;
            }
        }

        smallFont.Dispose();
    }
}