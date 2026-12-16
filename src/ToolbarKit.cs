using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FlipClockApp
{
    // ==================== 工具条中的小按钮 ====================
    static class ToolbarKit
    {
        public const double ChipHeight = 24;
        public static readonly Color ChipBg = Color.FromArgb(255, 0x33, 0x33, 0x38);
        public static readonly Color ChipFg = Color.FromArgb(255, 0xD8, 0xD8, 0xDC);

        // 灰底胶囊（日期 / 时间 / 按钮）
        public static Border Key(string text, Color fg, Brush bg, FontWeight weight)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontFamily = App.UiFont,
                FontSize = 11,
                FontWeight = weight,
                Foreground = Theme.Brush(fg),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
            return new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 0, 10, 0),
                Height = ChipHeight,
                Child = tb
            };
        }

        // 可点击胶囊：悬停变亮
        public static Border Button(string text, Color fg, Brush bg, Action onClick, FontWeight? weight = null)
        {
            var b = Key(text, fg, bg, weight ?? FontWeights.SemiBold);
            b.Cursor = Cursors.Hand;
            b.MouseEnter += (s, e) => b.Opacity = 0.8;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return b;
        }

        // 圆形关闭 ✕
        public static Border Close(Action onClick)
        {
            var g = new Grid { Width = 7, Height = 7 };
            g.Children.Add(new Path
            {
                Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"),
                Stroke = Theme.Brush(ChipFg),
                StrokeThickness = 1.3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            var b = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = Theme.Soft(Colors.White, 0.13),
                Child = g,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.MouseEnter += (s, e) => b.Background = Theme.Soft(Colors.White, 0.24);
            b.MouseLeave += (s, e) => b.Background = Theme.Soft(Colors.White, 0.13);
            b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return b;
        }

        public static FrameworkElement Spacer(double w) { return new Border { Width = w }; }

        public static void SetText(Border chip, string text)
        {
            var tb = chip.Child as TextBlock;
            if (tb != null) tb.Text = text;
        }
    }
}
