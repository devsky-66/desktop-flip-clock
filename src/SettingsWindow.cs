using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FlipClockApp
{
    // 设置窗口：分组的滑杆 / 分段选择 / 开关
    sealed class SettingsWindow : Window
    {
        static readonly Color Bg = Color.FromRgb(0x21, 0x21, 0x25);
        static readonly Color Fg = Color.FromRgb(0xEC, 0xEC, 0xEF);
        static readonly Color Dim = Color.FromRgb(0x8C, 0x8C, 0x93);
        static readonly Color Faint = Color.FromRgb(0x3A, 0x3A, 0x40);

        readonly Settings S;
        readonly ClockWindow clock;

        public SettingsWindow(Settings s, ClockWindow c)
        {
            S = s;
            clock = c;

            Title = App.Title + " · 设置";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 400;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UseLayoutRounding = true;

            var body = new StackPanel { Margin = new Thickness(22, 16, 22, 20) };
            body.Children.Add(HeaderRow());

            body.Children.Add(SectionHeader("显示"));
            body.Children.Add(SegRow("时制", new[] { "24H", "12H" }, S.Mode == "12H" ? 1 : 0, i =>
            {
                clock.SetMode(i == 0 ? "24H" : "12H");
                Save();
            }));
            body.Children.Add(SegRow("秒", new[] { "不显示", "显示" }, S.ShowSeconds ? 1 : 0, i =>
            {
                clock.SetSeconds(i == 1);
                Save();
            }));
            body.Children.Add(SegRow("主题", new[] { "午夜", "暖夜", "白昼" }, ThemeIndex(S.Theme), i =>
            {
                clock.SetTheme(new[] { "Midnight", "Warm", "Light" }[i]);
                Save();
            }));
            body.Children.Add(SegRow("工具条", new[] { "点按弹出", "常驻" }, S.ToolbarPinned ? 1 : 0, i =>
            {
                clock.SetPinned(i == 1);
                Save();
            }));

            body.Children.Add(SectionHeader("外观"));
            body.Children.Add(SliderRow("透明度", S.WindowOpacity * 100, 20, 100, 1, v =>
            {
                S.WindowOpacity = v / 100.0;
                Opacity = S.WindowOpacity;
                clock.Opacity = S.WindowOpacity;
                Save();
            }));
            Slider scaleSlider;
            bool syncingScale = false;
            body.Children.Add(SliderRow("缩放 (%)", S.Scale * 100, ClockWindow.MinScale * 100,
                ClockWindow.MaxScale * 100, 1, v =>
                {
                    if (!syncingScale) clock.SetScale(v / 100.0);
                }, out scaleSlider));
            Action<double> updateScale = scale =>
            {
                syncingScale = true;
                scaleSlider.Value = scale * 100;
                syncingScale = false;
            };
            clock.ScaleChanged += updateScale;
            Closed += (a, b) => clock.ScaleChanged -= updateScale;
            body.Children.Add(SliderRow("翻页耐时(毫秒)", S.AnimMs, 0, 1500, 50, v =>
            {
                S.AnimMs = (int)v;
                Save();
            }));
            body.Children.Add(SliderRow("卡片尺寸", S.CardW, 90, 280, 1, v =>
            {
                S.CardW = Math.Round(v);
                S.CardH = Math.Round(S.CardW * 1.27);
                S.CardGap = Math.Round(8 + 0.04 * S.CardW);
                S.DigitSize = Math.Round(S.CardW * 0.8);
                clock.ReloadCards();
                Save();
            }));
            body.Children.Add(SliderRow("圆角", S.CardRadius, 0, 30, 1, v =>
            {
                S.CardRadius = Math.Round(v);
                clock.ReloadCards();
                Save();
            }));

            body.Children.Add(ColorRow("数字颜色", () => S.DigitColor, value => S.DigitColor = value,
                theme => theme.CardMain));
            body.Children.Add(ColorRow("卡片颜色", () => S.CardColor, value => S.CardColor = value,
                theme => theme.CardTop));

            body.Children.Add(SectionHeader("窗口"));
            body.Children.Add(ToggleRow("置顶显示", S.Topmost, on => { S.Topmost = on; clock.Topmost = on; Save(); }));
            body.Children.Add(ToggleRow("开机自启", AutoRun.IsEnabled, on => { AutoRun.Set(on); S.AutoStart = on; Save(); }));
            body.Children.Add(ToggleRow("锁定位置", S.Locked, on => { S.Locked = on; Save(); }));

            var hint = new TextBlock
            {
                Text = "按住钟面拖动移位 · 滚轮缩放 · 右键菜单",
                FontFamily = App.UiFont,
                FontSize = 11,
                Foreground = Theme.Brush(Dim),
                Margin = new Thickness(0, 16, 0, 0)
            };
            body.Children.Add(hint);

            var card = new Border
            {
                Background = Theme.Brush(Color.FromArgb(255, Bg.R, Bg.G, Bg.B)),
                CornerRadius = new CornerRadius(14),
                Child = body,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black, BlurRadius = 22, ShadowDepth = 4, Opacity = 0.45
                }
            };
            Content = new Border { Padding = new Thickness(16), Background = Brushes.Transparent, Child = card };
        }

        UIElement ColorRow(string label, Func<int?> getValue, Action<int?> setValue, Func<Theme, Color> getColor)
        {
            var swatch = new Border
            {
                Width = 13, Height = 13, CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1), BorderBrush = Theme.Soft(Colors.White, 0.25),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
            };
            var text = Ui.Label("", Fg, 11.5, FontWeights.Normal);
            var preview = new StackPanel { Orientation = Orientation.Horizontal };
            preview.Children.Add(swatch);
            preview.Children.Add(text);
            var reset = ToolbarKit.Button("恢复默认", Fg, Theme.Soft(Colors.White, 0.08), () =>
            {
                setValue(null);
                clock.ReloadCards();
                Save();
            });

            Action refresh = () =>
            {
                int? custom = getValue();
                swatch.Background = Theme.Brush(getColor(Theme.Get(S)));
                text.Text = custom.HasValue ? "#" + custom.Value.ToString("X6") : "主题默认";
                reset.IsEnabled = custom.HasValue;
                reset.Opacity = custom.HasValue ? 1 : 0.45;
            };

            var choose = ToolbarKit.Button("", Fg, Theme.Soft(Colors.White, 0.08), () =>
            {
                var color = getColor(Theme.Get(S));
                using (var picker = new System.Windows.Forms.ColorDialog { FullOpen = true })
                {
                    picker.Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B);
                    var owner = new System.Windows.Forms.NativeWindow();
                    owner.AssignHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                    try
                    {
                        if (picker.ShowDialog(owner) != System.Windows.Forms.DialogResult.OK) return;
                    }
                    finally { owner.ReleaseHandle(); }

                    setValue(picker.Color.ToArgb() & 0xFFFFFF);
                }
                clock.ReloadCards();
                Save();
            });
            choose.Child = preview;
            choose.ToolTip = "选择" + label;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(choose);
            row.Children.Add(ToolbarKit.Spacer(6));
            row.Children.Add(reset);
            clock.CardsChanged += refresh;
            Closed += (a, b) => clock.CardsChanged -= refresh;
            refresh();
            return RowFrame(label, row);
        }

        void Save()
        {
            if (clock != null) clock.SyncFromSettings();
            Store.Save(S);
        }

        UIElement HeaderRow()
        {
            var title = new TextBlock
            {
                Text = "翻页时钟",
                FontFamily = App.UiFont,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Fg),
                VerticalAlignment = VerticalAlignment.Center
            };
            var sub = new TextBlock
            {
                Text = "设置",
                FontFamily = App.UiFont,
                FontSize = 12,
                Foreground = Theme.Brush(Dim),
                Margin = new Thickness(8, 2, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(title);
            left.Children.Add(sub);

            var cross = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"),
                Width = 11,
                Height = 11,
                Stretch = Stretch.Uniform,
                Stroke = Theme.Brush(Fg),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            var close = new Button
            {
                Width = 28,
                Height = 28,
                Background = Theme.Soft(Colors.White, 0.08),
                Content = cross,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "关闭设置"
            };
            System.Windows.Automation.AutomationProperties.SetName(close, "关闭设置");

            var surface = new FrameworkElementFactory(typeof(Border));
            surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            surface.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var icon = new FrameworkElementFactory(typeof(ContentPresenter));
            icon.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            surface.AppendChild(icon);
            close.Template = new ControlTemplate(typeof(Button)) { VisualTree = surface };
            close.MouseEnter += (a, b) => close.Background = Theme.Soft(Colors.White, 0.18);
            close.MouseLeave += (a, b) => close.Background = Theme.Soft(Colors.White, 0.08);
            close.Click += (a, b) => Close();

            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            var dragArea = new Border { Background = Brushes.Transparent, Child = left };
            dragArea.MouseLeftButtonDown += (a, b) => DragMove();
            g.Children.Add(dragArea);
            g.Children.Add(close);
            return g;
        }

        TextBlock SectionHeader(string s)
        {
            return new TextBlock
            {
                Text = s,
                FontFamily = App.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Dim),
                Margin = new Thickness(0, 14, 0, 8)
            };
        }

        Grid RowFrame(string label, UIElement control)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBlock
            {
                Text = label,
                FontFamily = App.UiFont,
                FontSize = 12.5,
                Foreground = Theme.Brush(Fg),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, 0);
            Grid.SetColumn(control, 1);
            g.Children.Add(tb);
            g.Children.Add(control);
            return g;
        }

        static int ThemeIndex(string t) { return t == "Warm" ? 1 : t == "Light" ? 2 : 0; }

        UIElement SegRow(string label, string[] items, int selected, Action<int> onPick)
        {
            var accent = Accent();
            var seg = new Border
            {
                Background = Theme.Soft(Colors.White, 0.07),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            seg.Child = row;
            var chips = new List<Border>();
            var texts = new List<TextBlock>();
            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                var tb = new TextBlock
                {
                    Text = items[i],
                    FontFamily = App.UiFont,
                    FontSize = 11.5,
                    Foreground = Theme.Brush(Fg),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
                var b = new Border
                {
                    Child = tb,
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(11, 3, 11, 3),
                    Margin = new Thickness(1, 0, 1, 0),
                    Cursor = Cursors.Hand
                };
                b.MouseLeftButtonUp += (a, e) =>
                {
                    for (int k = 0; k < chips.Count; k++) Paint(chips[k], texts[k], k == idx, accent);
                    onPick(idx);
                };
                chips.Add(b);
                texts.Add(tb);
                row.Children.Add(b);
            }
            for (int k = 0; k < chips.Count; k++) Paint(chips[k], texts[k], k == selected, accent);
            return RowFrame(label, seg);
        }

        Color Accent() { return (Color)ColorConverter.ConvertFromString(S.Accent); }

        void Paint(Border b, TextBlock t, bool on, Color accent)
        {
            b.Background = on ? Theme.Brush(accent) : Brushes.Transparent;
            t.Foreground = on ? Brushes.White : Theme.Brush(Fg);
        }

        UIElement SliderRow(string label, double value, double min, double max, double step, Action<double> onChange)
        {
            Slider slider;
            return SliderRow(label, value, min, max, step, onChange, out slider);
        }

        UIElement SliderRow(string label, double value, double min, double max, double step, Action<double> onChange,
            out Slider control)
        {
            var lbl = new TextBlock
            {
                Text = label,
                FontFamily = App.UiFont,
                FontSize = 12.5,
                Foreground = Theme.Brush(Fg),
                VerticalAlignment = VerticalAlignment.Center
            };
            var val = new TextBlock
            {
                Text = Format(value, step),
                FontFamily = App.UiFont,
                FontSize = 11.5,
                Foreground = Theme.Brush(Dim),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(10, 0, 0, 0),
                MinWidth = 54
            };
            var slider = new Slider
            {
                Width = 150,
                Minimum = min,
                Maximum = max,
                Value = value,
                IsMoveToPointEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Accent()),
                Tag = step.ToString(CultureInfo.InvariantCulture)
            };
            control = slider;
            slider.ValueChanged += (a, e) =>
            {
                double st = double.Parse((string)slider.Tag, CultureInfo.InvariantCulture);
                double v = Math.Round(slider.Value / st) * st;
                if (v < min) v = min;
                if (v > max) v = max;
                val.Text = Format(v, st);
                if (v == Math.Round(e.OldValue / st) * st) return;
                onChange(v);
            };

            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(val);
            right.Children.Add(slider);
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(right, 1);
            g.Children.Add(lbl);
            g.Children.Add(right);
            return g;
        }

        static string Format(double v, double step)
        {
            if (step >= 1) return Math.Round(v).ToString("0");
            return v.ToString("0.00");
        }

        UIElement ToggleRow(string label, bool on, Action<bool> onChange)
        {
            bool state = on;
            var knob = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            var track = new Border
            {
                Width = 30,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2),
                Child = knob,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            Action render = () =>
            {
                track.Background = state ? Theme.Brush(Accent()) : Theme.Soft(Colors.White, 0.16);
                knob.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            };
            render();
            track.MouseLeftButtonUp += (a, e) => { state = !state; render(); onChange(state); };
            return RowFrame(label, track);
        }
    }
}
