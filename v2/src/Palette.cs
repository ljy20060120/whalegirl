using System.Windows.Media;

namespace WhaleGirl
{
    /// <summary>Single source of truth for the colour and font choices shared by every window.</summary>
    internal static class Palette
    {
        internal static readonly Brush PanelBg = Solid(0xF4, 0x11, 0x18, 0x27);
        internal static readonly Brush PanelBorder = Solid(0xFF, 0x2B, 0x38, 0x50);
        internal static readonly Brush TextPrimary = Solid(0xFF, 0xE9, 0xEF, 0xF8);
        internal static readonly Brush TextMuted = Solid(0xFF, 0x8B, 0x9A, 0xB2);
        internal static readonly Brush AccentBlueSoft = Solid(0xBF, 0x3C, 0x6E, 0x9E);
        internal static readonly Brush AccentBlue = Solid(0xFF, 0x62, 0xAE, 0xEA);
        internal static readonly Brush AccentAmber = Solid(0xFF, 0xF5, 0xB1, 0x4C);
        internal static readonly Brush StateOk = Solid(0xFF, 0x45, 0xC1, 0x7E);
        internal static readonly Brush StateBad = Solid(0xFF, 0xE8, 0x64, 0x5C);
        internal static readonly Brush Separator = Solid(0x1F, 0xFF, 0xFF, 0xFF);
        internal static readonly Brush ShadowBrush = Solid(0x2A, 0x00, 0x00, 0x00);
        internal static readonly Brush UserBubble = Solid(0xFF, 0x1F, 0x5C, 0x93);
        internal static readonly Brush FieldBg = Solid(0xFF, 0x1A, 0x22, 0x32);

        internal static readonly FontFamily UiFont =
            new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI, Arial");

        internal static readonly FontFamily MonoFont =
            new FontFamily("Consolas, Cascadia Mono, Segoe UI");

        internal static SolidColorBrush Solid(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
