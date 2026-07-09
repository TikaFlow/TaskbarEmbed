using System.Drawing;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 颜色解析工具——将色名或 #hex 转为 Color 对象
/// </summary>
internal static class ColorHelper
{
    // 9 色调色板（自定义色系）
    private static readonly Dictionary<string, Color> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        { "黑", Color.FromArgb(0x13, 0x13, 0x13) },
        { "白", Color.FromArgb(0xF9, 0xF9, 0xF9) },
        { "红", Color.FromArgb(0xFF, 0x1B, 0x6A) },
        { "橙", Color.FromArgb(0xFF, 0x6F, 0x1B) },
        { "黄", Color.FromArgb(0xFF, 0xD8, 0x1B) },
        { "绿", Color.FromArgb(0x2A, 0xFF, 0x1B) },
        { "青", Color.FromArgb(0x1B, 0xE9, 0xFF) },
        { "蓝", Color.FromArgb(0x1B, 0xA2, 0xFF) },
        { "紫", Color.FromArgb(0xA0, 0x1B, 0xFF) },
    };

    /// <summary>
    /// 解析颜色字符串
    /// </summary>
    /// <param name="color">"auto"、色名 或 #hex；null/空/无效 → null</param>
    /// <param name="isLightTheme">仅用于 auto 回退时决定默认色，返回 null</param>
    /// <returns>解析到的 Color，或 null（应使用主题默认色）</returns>
    public static Color? Resolve(string? color, bool isLightTheme)
    {
        if (string.IsNullOrEmpty(color) || color == "auto")
            return null;

        // 色名查找
        if (Named.TryGetValue(color, out var named))
            return named;

        // #hex 解析
        try { return ColorTranslator.FromHtml(color); }
        catch { return null; }
    }
}