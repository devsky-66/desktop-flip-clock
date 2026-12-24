using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FlipClockApp
{
    // 翻页钟主窗口：无边框、透明、可拖动、置顶可选
    sealed class ClockWindow : Window
    {
        internal const double MinScale = 0.4, MaxScale = 3.5;
        readonly Settings S;
        readonly ScaleTransform clockScale = new ScaleTransform();

        internal event Action<double> ScaleChanged;
        internal event Action CardsChanged;
        readonly DispatcherTimer ticker;
        readonly DispatcherTimer hideDelay;

        // 钟面
        FlipCard cardH, cardM, cardS;
        Grid colonRow;
        Border clockArea, toolbar;
        TextBlock dateText, timeText;

        // 工具条按钮
        Border chipMode, chipSeconds, chipTheme, chipSettings, chipExit, keyDate, keyTime;

        bool toolbarVisible;
        DateTime last;
        int lastKey = -1;

        public ClockWindow(Settings s)
        {
            S = s;
            Title = App.Title;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = s.Topmost;
            // 桌面常驻小部件：不占任务栏，只留右下角托盘图标
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UseLayoutRounding = true;
            // 顶层窗口拖动时整窗重绘：WPF 默认按 60Hz 软件限流，拖动会有跟不上手的滞后感
            SetValue(Timeline.DesiredFrameRateProperty, (int?)null);

            var face = BuildContent();
            face.LayoutTransform = clockScale;
            Content = face;
            ApplyScale(S.Scale);

            ticker = new DispatcherTimer(DispatcherPriority.Normal);
            ticker.Interval = TimeSpan.FromMilliseconds(150);
            ticker.Tick += OnTick;

            hideDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
            hideDelay.Tick += (a, b) =>
            {
                hideDelay.Stop();
                if (!clockArea.IsMouseOver && !toolbar.IsMouseOver && !S.ToolbarPinned) HideToolbar();
            };

            Loaded += OnLoaded;
            Closing += (a, b) => Remember();

            AddHandler(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(HandleRight), true);
        }

        // ==================== 界面 ====================
        Border BuildContent()
        {
            paddleRoot = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
            clockArea = new Border
            {
                Padding = new Thickness(12, 10, 12, 10),
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                Cursor = Cursors.Hand,
                Child = paddleRoot
            };
            clockArea.MouseEnter += (a, b) => hideDelay.Stop();
            clockArea.MouseLeave += (a, b) => ScheduleHide();
            clockArea.MouseLeftButtonDown += HandleDown;
            clockArea.MouseLeftButtonUp += HandleUp;
            clockArea.MouseMove += HandleMove;
            clockArea.MouseWheel += HandleWheel;
            clockArea.LostMouseCapture += (a, b) => clockPressed = false;

            toolbar = BuildToolbar();

            paddleRoot.Children.Add(BuildCards());

            var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(clockArea);
            panel.Children.Add(toolbar);

            return new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(6),
                Child = panel
            };
        }

        Grid paddleRoot;

        UIElement BuildCards()
        {
            var t = Theme.Get(S);
            cardH = new FlipCard(S.CardW, S.CardH, S.CardRadius, t);
            cardM = new FlipCard(S.CardW, S.CardH, S.CardRadius, t);
            cardS = new FlipCard(S.CardW, S.CardH, S.CardRadius, t);
            cardH.SetForeground(t.CardMain);
            cardM.SetForeground(t.CardMain);
            cardS.SetForeground(t.CardMain);
            cardH.SetValue(0); cardM.SetValue(0); cardS.SetValue(0);

            colonRow = new Grid { VerticalAlignment = VerticalAlignment.Center };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            double gap = S.CardGap;
            row.Children.Add(cardH.Root);
            row.Children.Add(Space(gap));
            row.Children.Add(Colon(gap, t.Figure));
            row.Children.Add(Space(gap));
            row.Children.Add(cardM.Root);
            if (S.ShowSeconds)
            {
                row.Children.Add(Space(gap));
                row.Children.Add(Colon(gap, t.Figure));
                row.Children.Add(Space(gap));
                row.Children.Add(cardS.Root);
            }
            return row;
        }

        static FrameworkElement Space(double w) { return new Border { Width = w }; }

        static UIElement Colon(double w, Color c)
        {
            var g = new Grid { Width = Math.Max(6, w * 0.6), Height = 40, VerticalAlignment = VerticalAlignment.Center };
            var top = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Theme.Brush(c), VerticalAlignment = VerticalAlignment.Top };
            var bot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Theme.Brush(c), VerticalAlignment = VerticalAlignment.Bottom };
            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(top);
            panel.Children.Add(new Border { Height = 10 });
            panel.Children.Add(bot);
            g.Children.Add(panel);
            return g;
        }

        Border BuildToolbar()
        {
            Color accent = Accent();
            Color fg = ToolbarKit.ChipFg;
            var chipBg = new SolidColorBrush(ToolbarKit.ChipBg);

            chipExit = ToolbarKit.Close(() => App.Quit());
            chipMode = ToolbarKit.Button(S.Mode, Colors.White, new SolidColorBrush(accent), ToggleMode);
            keyDate = ToolbarKit.Key("", fg, chipBg, FontWeights.Normal);
            dateText = (TextBlock)keyDate.Child;
            keyTime = ToolbarKit.Key("", fg, chipBg, FontWeights.Normal);
            timeText = (TextBlock)keyTime.Child;
            chipSeconds = ToolbarKit.Button(S.ShowSeconds ? "带秒" : "无秒", fg, chipBg, ToggleSeconds);
            chipTheme = ToolbarKit.Button(ThemeName(S.Theme), fg, chipBg, CycleTheme);
            chipSettings = ToolbarKit.Button("设置", fg, chipBg, () => App.OpenSettings());

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(chipExit);
            row.Children.Add(ToolbarKit.Spacer(10));
            row.Children.Add(chipMode);
            row.Children.Add(ToolbarKit.Spacer(6));
            row.Children.Add(keyDate);
            row.Children.Add(ToolbarKit.Spacer(5));
            row.Children.Add(keyTime);
            row.Children.Add(ToolbarKit.Spacer(6));
            row.Children.Add(chipSeconds);
            row.Children.Add(ToolbarKit.Spacer(5));
            row.Children.Add(chipTheme);
            row.Children.Add(ToolbarKit.Spacer(5));
            row.Children.Add(chipSettings);

            var strip = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1E)),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(8, 5, 8, 5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 2),
                Opacity = 0,
                Visibility = Visibility.Collapsed,
                Child = row
            };
            strip.MouseEnter += (a, b) => hideDelay.Stop();
            strip.MouseLeave += (a, b) => ScheduleHide();
            return strip;
        }

        public static string ThemeName(string key)
        {
            return key == "Warm" ? "暖夜" : key == "Light" ? "白昼" : "午夜";
        }

        Color Accent() { return (Color)ColorConverter.ConvertFromString(S.Accent); }

        // ==================== 生命周期 ====================
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            var wa = SystemParameters.WorkArea;
            if (S.HasPosition)
            {
                Left = S.X;
                Top = S.Y;
            }
            else
            {
                Left = wa.Left + (wa.Width - ActualWidth) / 2;
                Top = wa.Top + (wa.Height - ActualHeight) / 2 - 40;
            }
            if (S.ToolbarPinned) ShowToolbar(true);
            Opacity = S.WindowOpacity;
            ApplyClock(true);
            ticker.Start();
        }

        void Remember()
        {
            S.HasPosition = true;
            S.X = Left;
            S.Y = Top;
            Store.Save(S);
        }

        // ==================== 时间 ====================
        void OnTick(object sender, EventArgs e)
        {
            var now = DateTime.Now;
            ApplyClock(false, now);
        }

        int Midnight(DateTime t)
        {
            return ((t.DayOfYear * 24 + t.Hour) * 60 + t.Minute) * 60 + t.Second;
        }

        void ApplyClock(bool force, DateTime? at = null)
        {
            var now = at ?? DateTime.Now;
            int sec = Midnight(now);
            int step = S.ShowSeconds ? 1 : 60;
            int key = sec / step;
            if (!force && key == lastKey) return;
            lastKey = key;
            last = now;

            int h = now.Hour;
            if (S.Mode == "12H") { h %= 12; if (h == 0) h = 12; }
            if (force)
            {
                cardH.SetValue(h);
                cardM.SetValue(now.Minute);
                cardS.SetValue(now.Second);
            }
            else
            {
                cardH.FlipTo(h);
                cardM.FlipTo(now.Minute);
                if (S.ShowSeconds) cardS.FlipTo(now.Second);
            }

            dateText.Text = now.ToString("yyyy-M-d");
            timeText.Text = now.ToString("HH:mm:ss");
        }

        // ==================== 工具条 ====================
        void ShowToolbar(bool instant = false)
        {
            hideDelay.Stop();
            toolbarVisible = true;
            toolbar.Visibility = Visibility.Visible;
            toolbar.IsHitTestVisible = true;
            if (instant)
            {
                toolbar.BeginAnimation(OpacityProperty, null);
                toolbar.Opacity = 1;
                return;
            }
            var a = new DoubleAnimation(toolbar.Opacity, 1, TimeSpan.FromMilliseconds(150));
            toolbar.BeginAnimation(OpacityProperty, a);
        }

        void HideToolbar()
        {
            hideDelay.Stop();
            if (!toolbarVisible) return;
            toolbarVisible = false;
            toolbar.IsHitTestVisible = false;
            var a = new DoubleAnimation(toolbar.Opacity, 0, TimeSpan.FromMilliseconds(180));
            a.Completed += (s, e) => { if (!toolbarVisible) toolbar.Visibility = Visibility.Collapsed; };
            toolbar.BeginAnimation(OpacityProperty, a);
        }

        void ScheduleHide()
        {
            if (S.ToolbarPinned || !toolbarVisible) return;
            hideDelay.Stop();
            hideDelay.Start();
        }

        void ToggleMode()
        {
            S.Mode = S.Mode == "24H" ? "12H" : "24H";
            ToolbarKit.SetText(chipMode, S.Mode);
            ApplyClock(true);
            Store.Save(S);
        }

        void ToggleSeconds()
        {
            S.ShowSeconds = !S.ShowSeconds;
            ToolbarKit.SetText(chipSeconds, S.ShowSeconds ? "带秒" : "无秒");
            ReloadCards();
            Store.Save(S);
        }

        void CycleTheme()
        {
            S.Theme = S.Theme == "Midnight" ? "Warm" : S.Theme == "Warm" ? "Light" : "Midnight";
            ToolbarKit.SetText(chipTheme, ThemeName(S.Theme));
            ReloadCards();
            Store.Save(S);
        }

        // 重新构建钟面（主题、尺寸、秒位变化时）
        public void ReloadCards(bool keepToolbar = true)
        {
            FlipCard[] old = { cardH, cardM, cardS };
            bool wasVisible = toolbarVisible;
            // 重建后窗口会因尺寸变化被系统重新摆位，用 Win32 直接写回原坐标
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            RECT r; GetWindowRect(hwnd, out r);
            paddleRoot.Children.Clear();
            paddleRoot.Children.Add(BuildCards());
            Color accent = Accent();
            chipMode.Background = new SolidColorBrush(accent);
            UpdateLayout();
            if (hwnd != IntPtr.Zero)
            {
                RECT r2; GetWindowRect(hwnd, out r2);
                SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r2.Right - r2.Left, r2.Bottom - r2.Top, 0x0001 | 0x0004 | 0x0010);
            }
            // 旧卡片若正在翻页，停止其动画，避免回调把新卡片留在翻页状态
            foreach (var c in old) if (c != null) c.Stop();
            ApplyClock(true);
            if (wasVisible) ShowToolbar(true);
            if (CardsChanged != null) CardsChanged();
        }

        // ==================== 拖动 / 滚轮 / 右键 ====================
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        bool clockPressed;
        Point pressPosition;

        void HandleDown(object sender, MouseButtonEventArgs e)
        {
            pressPosition = e.GetPosition(this);
            clockPressed = clockArea.CaptureMouse();
            e.Handled = clockPressed;
        }

        void HandleMove(object sender, MouseEventArgs e)
        {
            if (!clockPressed || S.Locked || e.LeftButton != MouseButtonState.Pressed) return;

            Vector delta = e.GetPosition(this) - pressPosition;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            clockPressed = false;
            clockArea.ReleaseMouseCapture();
            e.Handled = true;
            DragMove();
            Remember();
        }

        void HandleUp(object sender, MouseButtonEventArgs e)
        {
            if (!clockPressed) return;

            clockPressed = false;
            var position = e.GetPosition(clockArea);
            clockArea.ReleaseMouseCapture();
            e.Handled = true;
            if (S.ToolbarPinned || !new Rect(clockArea.RenderSize).Contains(position)) return;

            if (toolbarVisible) HideToolbar();
            else ShowToolbar();
        }

        internal void SetScale(double scale)
        {
            if (ApplyScale(scale)) Store.Save(S);
        }

        bool ApplyScale(double scale)
        {
            if (double.IsNaN(scale)) scale = 1;
            scale = Math.Max(MinScale, Math.Min(MaxScale, Math.Round(scale, 2)));
            bool changed = S.Scale != scale;
            S.Scale = scale;
            clockScale.ScaleX = clockScale.ScaleY = scale;
            if (changed && ScaleChanged != null) ScaleChanged(scale);
            return changed;
        }

        void HandleWheel(object sender, MouseWheelEventArgs e)
        {
            double factor = Math.Pow(1.06, e.Delta / (double)Mouse.MouseWheelDeltaForOneLine);
            SetScale(S.Scale * factor);
            e.Handled = true;
        }

        void HandleRight(object sender, MouseButtonEventArgs e)
        {
            if (!clockArea.IsMouseOver) return;
            ShowMenu();
            e.Handled = true;
        }

        // ==================== 右键菜单 ====================
        // 每项显示一个“勾选圆点”。菜单深色，圆点用强调色。
        // 由于 Framework 自带 csc 只支持 C# 5，不能用局部函数，这里用字段 + 方法。
        Popup menuPopup;

        static FrameworkElement MenuItem(string label, bool checkable, bool on, Action act)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var dot = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Theme.Brush(MenuAccent()),
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = checkable && on ? Visibility.Visible : Visibility.Collapsed
            };
            var tb = new TextBlock
            {
                Text = label,
                FontFamily = App.UiFont,
                FontSize = 12.5,
                Foreground = Theme.Brush(Color.FromRgb(0xEC, 0xEC, 0xEE))
            };
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
            Grid.SetColumn(tb, 1);
            g.Children.Add(dot);
            g.Children.Add(tb);
            var b = new Border
            {
                Child = g,
                Padding = new Thickness(6, 7, 10, 7),
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += (s, e) => b.Background = Theme.Soft(Colors.White, 0.08);
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
            return b;
        }

        static Color MenuAccent()
        {
            return (Color)ColorConverter.ConvertFromString(App.S != null ? App.S.Accent : "#1E9BFF");
        }

        static FrameworkElement MenuSeparator()
        {
            return new Border { Height = 1, Background = Theme.Soft(Colors.White, 0.10), Margin = new Thickness(6, 5, 6, 5) };
        }

        static FrameworkElement MenuHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = App.UiFont,
                FontSize = 10.5,
                Foreground = Theme.Brush(Color.FromRgb(0x86, 0x86, 0x8C)),
                Margin = new Thickness(8, 4, 0, 2)
            };
        }

        void CloseMenu()
        {
            if (menuPopup != null) menuPopup.IsOpen = false;
        }

        void ToggleTopmost()
        {
            Topmost = !Topmost;
            S.Topmost = Topmost;
            Store.Save(S);
        }

        void ToggleAutoRun()
        {
            bool on = !AutoRun.IsEnabled;
            AutoRun.Set(on);
            S.AutoStart = on;
            Store.Save(S);
        }

        void ToggleLocked()
        {
            S.Locked = !S.Locked;
            Store.Save(S);
        }

        void SetThemeAndRefresh(string key)
        {
            S.Theme = key;
            ToolbarKit.SetText(chipTheme, ThemeName(key));
            ReloadCards();
            Store.Save(S);
        }

        void SetModeAndRefresh(string mode)
        {
            S.Mode = mode;
            ToolbarKit.SetText(chipMode, mode);
            ApplyClock(true);
            Store.Save(S);
        }

        void ToggleSecondsAndRefresh()
        {
            S.ShowSeconds = !S.ShowSeconds;
            ToolbarKit.SetText(chipSeconds, S.ShowSeconds ? "带秒" : "无秒");
            ReloadCards();
            Store.Save(S);
        }

        void SetPinnedAndRefresh(bool pinned)
        {
            SetPinned(pinned);
            Store.Save(S);
        }

        void ResetSizeAndPosition()
        {
            ApplyScale(1);
            S.HasPosition = false;
            var wa = SystemParameters.WorkArea;
            UpdateLayout();
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = wa.Top + (wa.Height - ActualHeight) / 2 - 40;
            Store.Save(S);
        }

        void OpenSettingsFromMenu()
        {
            CloseMenu();
            App.OpenSettings();
        }

        void ShowMenu()
        {
            if (menuPopup != null && menuPopup.IsOpen) { menuPopup.IsOpen = false; return; }

            var panel = new StackPanel { Width = 216, Margin = new Thickness(6) };
            panel.Children.Add(MenuItem("置顶显示", true, Topmost,
                () => { CloseMenu(); ToggleTopmost(); }));
            panel.Children.Add(MenuItem("开机自启", true, AutoRun.IsEnabled,
                () => { CloseMenu(); ToggleAutoRun(); }));
            panel.Children.Add(MenuItem("锁定位置", true, S.Locked,
                () => { CloseMenu(); ToggleLocked(); }));
            panel.Children.Add(MenuSeparator());
            panel.Children.Add(MenuHeader("主题"));
            panel.Children.Add(MenuItem("午夜", true, S.Theme == "Midnight",
                () => { CloseMenu(); SetThemeAndRefresh("Midnight"); }));
            panel.Children.Add(MenuItem("暖夜", true, S.Theme == "Warm",
                () => { CloseMenu(); SetThemeAndRefresh("Warm"); }));
            panel.Children.Add(MenuItem("白昼", true, S.Theme == "Light",
                () => { CloseMenu(); SetThemeAndRefresh("Light"); }));
            panel.Children.Add(MenuSeparator());
            panel.Children.Add(MenuHeader("显示"));
            panel.Children.Add(MenuItem("24 小时制", true, S.Mode == "24H",
                () => { CloseMenu(); SetModeAndRefresh("24H"); }));
            panel.Children.Add(MenuItem("12 小时制", true, S.Mode == "12H",
                () => { CloseMenu(); SetModeAndRefresh("12H"); }));
            panel.Children.Add(MenuItem("显示秒", true, S.ShowSeconds,
                () => { CloseMenu(); ToggleSecondsAndRefresh(); }));
            panel.Children.Add(MenuSeparator());
            panel.Children.Add(MenuHeader("工具条"));
            panel.Children.Add(MenuItem("点按弹出", true, !S.ToolbarPinned,
                () => { CloseMenu(); SetPinnedAndRefresh(false); }));
            panel.Children.Add(MenuItem("常驻显示", true, S.ToolbarPinned,
                () => { CloseMenu(); SetPinnedAndRefresh(true); }));
            panel.Children.Add(MenuSeparator());
            panel.Children.Add(MenuItem("重置大小与位置", false, false,
                () => { CloseMenu(); ResetSizeAndPosition(); }));
            panel.Children.Add(MenuItem("设置…", false, false, OpenSettingsFromMenu));

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x2A)),
                CornerRadius = new CornerRadius(10),
                Child = panel,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 16,
                    ShadowDepth = 3,
                    Opacity = 0.45
                }
            };
            var content = new Border { Padding = new Thickness(8), Background = Brushes.Transparent, Child = card };

            if (menuPopup == null)
            {
                menuPopup = new Popup { AllowsTransparency = true, StaysOpen = false, PopupAnimation = PopupAnimation.Fade };
                menuPopup.Closed += (s, e) => { };
            }
            menuPopup.Child = content;
            menuPopup.PlacementTarget = this;
            menuPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menuPopup.IsOpen = true;
        }

        public void SetSeconds(bool on)
        {
            if (S.ShowSeconds == on) return;
            S.ShowSeconds = on;
            ToolbarKit.SetText(chipSeconds, on ? "带秒" : "无秒");
            ReloadCards();
        }

        public void SetMode(string mode)
        {
            S.Mode = mode;
            ToolbarKit.SetText(chipMode, mode);
            ApplyClock(true);
        }

        public void SetTheme(string key)
        {
            S.Theme = key;
            ToolbarKit.SetText(chipTheme, ThemeName(key));
            ReloadCards();
        }

        public void SetPinned(bool on)
        {
            S.ToolbarPinned = on;
            if (on) ShowToolbar(); else HideToolbar();
        }

        // 设置窗口改动后调用：同步强调色、透明度等
        public void SyncFromSettings()
        {
            Opacity = S.WindowOpacity;
            Topmost = S.Topmost;
            var accent = new SolidColorBrush(Accent());
            chipMode.Background = accent;
        }
    }
}
