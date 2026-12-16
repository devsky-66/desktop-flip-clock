using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Globalization;

namespace FlipClockApp
{
    // ==================== 主题 ====================
    sealed class Theme
    {
        public Color CardTop, CardBottom, CardMain, Divider, Figure;

        // 深色主题的卡片底色；浅色主题用数字色反推
        public static Theme Get(string name)
        {
            switch (name)
            {
                case "Light":
                    return new Theme
                    {
                        CardTop = Rgb(0xF6, 0xF6, 0xF8), CardBottom = Rgb(0xDE, 0xDE, 0xE4),
                        CardMain = Rgb(0x24, 0x24, 0x29), Divider = Color.FromArgb(70, 0, 0, 0),
                        Figure = Rgb(0x2A, 0x2A, 0x30)
                    };
                case "Warm":
                    return new Theme
                    {
                        CardTop = Rgb(0x2C, 0x25, 0x20), CardBottom = Rgb(0x23, 0x1D, 0x19),
                        CardMain = Rgb(0xF6, 0xEC, 0xD9), Divider = Color.FromArgb(180, 0, 0, 0),
                        Figure = Rgb(0xD9, 0xC7, 0xAC)
                    };
                default: // Midnight
                    return new Theme
                    {
                        CardTop = Rgb(0x2E, 0x2E, 0x33), CardBottom = Rgb(0x28, 0x28, 0x2D),
                        CardMain = Rgb(0xF5, 0xF5, 0xF7), Divider = Color.FromArgb(190, 0, 0, 0),
                        Figure = Rgb(0xE6, 0xE6, 0xEB)
                    };
            }
        }

        public static Theme Get(Settings settings)
        {
            var theme = Get(settings.Theme);
            if (settings.DigitColor.HasValue)
                theme.CardMain = FromRgbValue(settings.DigitColor.Value);
            if (settings.CardColor.HasValue)
            {
                theme.CardTop = FromRgbValue(settings.CardColor.Value);
                theme.CardBottom = Shade(theme.CardTop, -0.04);
            }
            return theme;
        }

        static Color FromRgbValue(int value)
        {
            return Rgb((value >> 16) & 255, (value >> 8) & 255, value & 255);
        }

        // WPF 4.x 走 1.01 版 DirectX，部分高分屏下 alpha=255 的离屏画面会渲染异常，统一降到 252
        public static Color Rgb(int r, int g, int b) { return Color.FromArgb(252, (byte)r, (byte)g, (byte)b); }

        public static Color Shade(Color c, double k)
        {
            return Color.FromArgb(c.A, Bump(c.R, k), Bump(c.G, k), Bump(c.B, k));
        }

        static byte Bump(byte v, double k)
        {
            return (byte)Math.Max(0, Math.Min(255, v + k * 255));
        }

        public static SolidColorBrush Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Soft(Color c, double opacity)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255 + 0.5), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }

    // 上下半片共用一份字形，分别在中缝处裁切。
    sealed class FlipCard
    {
        readonly double width, height, halfHeight;
        readonly Canvas root;
        readonly Border outgoing, incoming;
        readonly Path upperText, lowerText, outgoingText, incomingText;
        readonly ScaleTransform foldUp, foldDown;

        int current = -1, pending = -1;
        bool flipping;

        public UIElement Root { get { return root; } }

        public FlipCard(double w, double h, double radius, Theme theme)
        {
            width = w;
            height = h;
            halfHeight = h / 2;
            root = new Canvas { Width = w, Height = h, ClipToBounds = true, UseLayoutRounding = false };

            var top = Theme.Brush(theme.CardTop);
            var bottom = new LinearGradientBrush(theme.CardBottom, Theme.Shade(theme.CardBottom, -0.08), 90);
            AddHalf(radius, true, top, out upperText);
            AddHalf(radius, false, bottom, out lowerText);
            outgoing = AddHalf(radius, true, top, out outgoingText);
            incoming = AddHalf(radius, false, bottom, out incomingText);
            outgoing.Visibility = incoming.Visibility = Visibility.Collapsed;

            // 上片从底边收拢，下片从顶边展开，缩放轴均落在中缝上。
            foldUp = new ScaleTransform(1, 1, 0, halfHeight);
            foldDown = new ScaleTransform(1, 0);
            outgoing.RenderTransform = foldUp;
            incoming.RenderTransform = foldDown;

            var seam = new Border { Width = w, Height = 1, Background = Theme.Brush(theme.Divider), IsHitTestVisible = false };
            Canvas.SetTop(seam, halfHeight - 0.5);
            root.Children.Add(seam);
        }

        Border AddHalf(double radius, bool top, Brush background, out Path digits)
        {
            digits = new Path { IsHitTestVisible = false };
            var ink = new Canvas { ClipToBounds = true };
            Canvas.SetTop(digits, top ? 0 : -halfHeight);
            ink.Children.Add(digits);

            radius = Math.Min(radius, Math.Min(width / 2, halfHeight));
            var half = new Border
            {
                Width = width,
                Height = halfHeight,
                Background = background,
                CornerRadius = top ? new CornerRadius(radius, radius, 0, 0) : new CornerRadius(0, 0, radius, radius),
                Child = ink,
                IsHitTestVisible = false
            };
            Canvas.SetTop(half, top ? 0 : halfHeight);
            root.Children.Add(half);
            return half;
        }

        Geometry MakeDigits(int value)
        {
            var text = new FormattedText(value.ToString("00", CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(App.DigitFont, FontStyles.Normal, App.DigitWeight, FontStretches.Normal),
                App.S.DigitSize, Brushes.Black, null, TextFormattingMode.Ideal, 1);
            var geometry = text.BuildGeometry(new Point(0, 0));
            var bounds = geometry.Bounds;
            double scale = Math.Min(1, Math.Min(width * 0.84 / bounds.Width, height * 0.8 / bounds.Height));
            geometry.Transform = new MatrixTransform(scale, 0, 0, scale,
                (width - bounds.Width * scale) / 2 - bounds.Left * scale,
                (height - bounds.Height * scale) / 2 - bounds.Top * scale);
            geometry.Freeze();
            return geometry;
        }

        public void SetForeground(Color color)
        {
            upperText.Fill = lowerText.Fill = outgoingText.Fill = incomingText.Fill = Theme.Brush(color);
        }

        public void SetValue(int value)
        {
            Stop();
            current = value;
            upperText.Data = lowerText.Data = MakeDigits(value);
        }

        public void FlipTo(int next)
        {
            if (current < 0 || App.S.AnimMs <= 0)
            {
                if (next != current || flipping) SetValue(next);
                return;
            }

            if (flipping)
            {
                pending = next;
                return;
            }
            if (next == current) return;

            flipping = true;
            current = next;
            outgoingText.Data = upperText.Data;
            upperText.Data = incomingText.Data = MakeDigits(next);
            outgoing.Visibility = incoming.Visibility = Visibility.Visible;

            var duration = TimeSpan.FromMilliseconds(App.S.AnimMs);
            var midpoint = KeyTime.FromTimeSpan(TimeSpan.FromTicks(duration.Ticks / 2));
            var end = KeyTime.FromTimeSpan(duration);
            var fold = new DoubleAnimationUsingKeyFrames { Duration = new Duration(duration) };
            fold.KeyFrames.Add(new SplineDoubleKeyFrame(0, midpoint, new KeySpline(0.42, 0, 1, 1)));

            var unfold = new DoubleAnimationUsingKeyFrames { Duration = new Duration(duration) };
            unfold.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, midpoint));
            unfold.KeyFrames.Add(new SplineDoubleKeyFrame(1, end, new KeySpline(0, 0, 0.58, 1)));
            unfold.Completed += (s, e) => Finish();

            foldUp.BeginAnimation(ScaleTransform.ScaleYProperty, fold);
            foldDown.BeginAnimation(ScaleTransform.ScaleYProperty, unfold);
        }

        void Finish()
        {
            if (!flipping) return;

            int next = pending;
            Stop();
            if (next >= 0) FlipTo(next);
        }

        public void Stop()
        {
            pending = -1;
            if (!flipping) return;

            flipping = false;
            lowerText.Data = upperText.Data;
            outgoing.Visibility = incoming.Visibility = Visibility.Collapsed;
            foldUp.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            foldDown.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }
    }
    // ==================== 界面小工具 ====================
    static class Ui
    {
        public static Border Round(Brush bg, CornerRadius r, UIElement child, double padH, double padV)
        {
            return new Border
            {
                Background = bg,
                CornerRadius = r,
                Padding = new Thickness(padH, padV, padH, padV),
                Child = child,
                SnapsToDevicePixels = true
            };
        }

        public static TextBlock Label(string s, Color c, double size, FontWeight weight)
        {
            var tb = new TextBlock
            {
                Text = s,
                Foreground = Theme.Brush(c),
                FontFamily = App.UiFont,
                FontSize = size,
                FontWeight = weight,
                VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
            return tb;
        }

        public static Border Chip(string text, Color bg, Color fg, Action onClick)
        {
            var b = Round(new SolidColorBrush(bg), new CornerRadius(6), Label(text, fg, 11.5, FontWeights.SemiBold), 9, 4);
            b.Cursor = Cursors.Hand;
            b.MouseEnter += (s, e) => b.Opacity = 0.85;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return b;
        }

        public static void SetText(Border chip, string text) { ((TextBlock)chip.Child).Text = text; }
    }
}
