using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace VeloPlayer
{
    public sealed class HudOverlayWindow : Window
    {
        private readonly Border _speedBadge;
        private readonly TextBlock _speedText;
        private readonly Border _toastBadge;
        private readonly TextBlock _toastText;
        private readonly DispatcherTimer _toastTimer;

        public HudOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = WebplayerTheme.BodyFont;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;

            Grid root = new Grid();
            root.IsHitTestVisible = false;

            _speedText = new TextBlock
            {
                Text = "2x",
                Foreground = WebplayerTheme.Accent,
                FontFamily = WebplayerTheme.MonoFont,
                FontSize = 16,
                FontWeight = FontWeights.Medium
            };

            _speedBadge = new Border
            {
                Background = WebplayerTheme.FreezeA(217, 11, 12, 14), // rgba(11,12,14,0.85)
                BorderBrush = WebplayerTheme.Accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(11.2, 4.8, 11.2, 4.8), // 0.3rem 0.7rem
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 16, 16, 0),
                Visibility = Visibility.Collapsed,
                Child = _speedText
            };

            _toastText = new TextBlock
            {
                Text = string.Empty,
                Foreground = WebplayerTheme.Text,
                FontFamily = WebplayerTheme.BodyFont,
                FontSize = 12.8, // 0.8rem
                FontWeight = FontWeights.Normal
            };

            _toastBadge = new Border
            {
                Background = WebplayerTheme.FreezeA(230, 11, 12, 14), // rgba(11,12,14,0.9)
                BorderBrush = WebplayerTheme.Accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), // --radius-md
                Padding = new Thickness(16, 7.2, 16, 7.2), // 0.45rem 1rem
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(16, 16, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = _toastText
            };

            root.Children.Add(_speedBadge);
            root.Children.Add(_toastBadge);
            Content = root;

            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromMilliseconds(1400);
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _toastBadge.Visibility = Visibility.Collapsed;
            };

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                NativeMethods.SetWindowLong(
                    hwnd,
                    NativeMethods.GWL_EXSTYLE,
                    ex | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW);
            };
        }

        public void Set2xBadge(bool active, string keyHint)
        {
            if (active)
            {
                _speedText.Text = string.IsNullOrEmpty(keyHint) ? "2.0x  >>" : string.Format("2.0x  >>  ({0})", keyHint);
                _speedBadge.Visibility = Visibility.Visible;
            }
            else
            {
                _speedBadge.Visibility = Visibility.Collapsed;
            }
        }

        public void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toastText.Text = message;
            _toastBadge.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public void SyncToVisual(FrameworkElement target, Window ownerWindow)
        {
            if (target == null || ownerWindow == null || !target.IsVisible || ownerWindow.WindowState == WindowState.Minimized)
            {
                if (IsVisible) Hide();
                return;
            }

            try
            {
                if (Owner != ownerWindow) Owner = ownerWindow;
                Point topLeft = target.PointToScreen(new Point(0, 0));
                PresentationSource src = PresentationSource.FromVisual(ownerWindow);
                double dpiX = 1.0;
                double dpiY = 1.0;
                if (src != null && src.CompositionTarget != null)
                {
                    dpiX = src.CompositionTarget.TransformToDevice.M11;
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
                }

                Left = topLeft.X / dpiX;
                Top = topLeft.Y / dpiY;
                Width = Math.Max(1, target.ActualWidth);
                Height = Math.Max(1, target.ActualHeight);
                if (!IsVisible) Show();
            }
            catch
            {
            }
        }
    }

    public sealed class PipControlsOverlayWindow : Window
    {
        private static readonly uint CurrentProcessId = (uint)Process.GetCurrentProcess().Id;

        private readonly Grid _controlsRoot;
        private readonly TextBlock _titleText;
        private readonly Border _speedPill;
        private readonly Button _popOutBtn;
        private readonly Button _expandBtn;
        private readonly Button _closeBtn;
        private readonly Button _playPauseBtn;
        private readonly LucideIconControl _playPauseIcon;
        private readonly Button _muteBtn;
        private readonly LucideIconControl _muteIcon;
        private readonly Slider _seekSlider;
        private readonly DispatcherTimer _hideDelayTimer;

        private bool _updatingSlider;
        private bool _isHoverVisible;
        private bool _isDragging;
        private Point _lastDragScreenPt;

        public Window TopmostDragWindow { get; set; }

        public bool ShowPopOutButton
        {
            get { return _popOutBtn.Visibility == Visibility.Visible; }
            set { _popOutBtn.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
        }

        public event Action PlayPauseRequested;
        public event Action MuteRequested;
        public event Action PopOutRequested;
        public event Action ExpandRequested;
        public event Action CloseRequested;
        public event Action<double> SeekRequested;
        public event Action<double, double> DragDeltaRequested;

        public PipControlsOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = WebplayerTheme.BodyFont;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;

            _controlsRoot = new Grid
            {
                Opacity = 0.0
            };

            // Minimal Top Gradient Bar (draggable + title + 2x pill + icon actions)
            Border topBar = new Border
            {
                Height = 36,
                VerticalAlignment = VerticalAlignment.Top,
                Padding = new Thickness(10, 6, 6, 4),
                Cursor = Cursors.SizeAll,
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(210, 11, 12, 14), 0.0),
                        new GradientStop(Color.FromArgb(0, 11, 12, 14), 1.0)
                    },
                    new Point(0.5, 0.0),
                    new Point(0.5, 1.0))
            };
            topBar.MouseLeftButtonDown += OnTopBarMouseDown;
            topBar.MouseMove += OnTopBarMouseMove;
            topBar.MouseLeftButtonUp += OnTopBarMouseUp;

            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            DropShadowEffect textShadow = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 4,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.85
            };
            textShadow.Freeze();

            _titleText = new TextBlock
            {
                Text = string.Empty,
                Foreground = WebplayerTheme.FreezeA(235, 255, 255, 255),
                FontFamily = WebplayerTheme.BodyFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false,
                Effect = textShadow
            };
            Grid.SetColumn(_titleText, 0);

            _speedPill = new Border
            {
                Background = WebplayerTheme.Accent,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(6, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = "2x",
                    Foreground = WebplayerTheme.AccentText,
                    FontFamily = WebplayerTheme.MonoFont,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                }
            };
            Grid.SetColumn(_speedPill, 1);

            _popOutBtn = CreateOverlayIconButton(new LucideIconControl(LucideIcon.PictureInPicture2, 14), "Pop out window");
            _popOutBtn.Visibility = Visibility.Collapsed;
            _popOutBtn.Click += delegate { if (PopOutRequested != null) PopOutRequested(); };
            Grid.SetColumn(_popOutBtn, 2);

            _expandBtn = CreateOverlayIconButton(new LucideIconControl(LucideIcon.Maximize, 14), "Expand to player (Shift+P)");
            _expandBtn.Click += delegate { if (ExpandRequested != null) ExpandRequested(); };
            Grid.SetColumn(_expandBtn, 3);

            _closeBtn = CreateOverlayIconButton(new LucideIconControl(LucideIcon.X, 14), "Close PiP");
            _closeBtn.Click += delegate { if (CloseRequested != null) CloseRequested(); };
            Grid.SetColumn(_closeBtn, 4);

            topGrid.Children.Add(_titleText);
            topGrid.Children.Add(_speedPill);
            topGrid.Children.Add(_popOutBtn);
            topGrid.Children.Add(_expandBtn);
            topGrid.Children.Add(_closeBtn);
            topBar.Child = topGrid;

            // Minimal Bottom Gradient Bar (Play/Pause icon, Mute icon, Sleek SeekSlider)
            Border bottomBar = new Border
            {
                Height = 36,
                VerticalAlignment = VerticalAlignment.Bottom,
                Padding = new Thickness(6, 4, 8, 6),
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0, 11, 12, 14), 0.0),
                        new GradientStop(Color.FromArgb(225, 11, 12, 14), 1.0)
                    },
                    new Point(0.5, 0.0),
                    new Point(0.5, 1.0))
            };

            Grid botGrid = new Grid();
            botGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            botGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            botGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _playPauseIcon = new LucideIconControl(LucideIcon.Pause, 14, true);
            _playPauseBtn = CreateOverlayIconButton(_playPauseIcon, "Play / Pause");
            _playPauseBtn.Click += delegate { if (PlayPauseRequested != null) PlayPauseRequested(); };
            Grid.SetColumn(_playPauseBtn, 0);

            _muteIcon = new LucideIconControl(LucideIcon.Volume2, 14);
            _muteBtn = CreateOverlayIconButton(_muteIcon, "Mute / Unmute");
            _muteBtn.Margin = new Thickness(2, 0, 0, 0);
            _muteBtn.Click += delegate { if (MuteRequested != null) MuteRequested(); };
            Grid.SetColumn(_muteBtn, 1);

            _seekSlider = new Slider
            {
                Minimum = 0,
                Maximum = 1000,
                Value = 0,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 2, 0),
                IsMoveToPointEnabled = true,
                Cursor = Cursors.Hand
            };
            _seekSlider.PreviewMouseLeftButtonUp += delegate
            {
                if (!_updatingSlider && SeekRequested != null)
                {
                    SeekRequested(_seekSlider.Value / 1000.0);
                }
            };
            Grid.SetColumn(_seekSlider, 2);

            botGrid.Children.Add(_playPauseBtn);
            botGrid.Children.Add(_muteBtn);
            botGrid.Children.Add(_seekSlider);
            bottomBar.Child = botGrid;

            _controlsRoot.Children.Add(topBar);
            _controlsRoot.Children.Add(bottomBar);
            Content = _controlsRoot;

            _hideDelayTimer = new DispatcherTimer();
            _hideDelayTimer.Interval = TimeSpan.FromMilliseconds(160);
            _hideDelayTimer.Tick += delegate
            {
                _hideDelayTimer.Stop();
                if (!_isHoverVisible && IsVisible) Hide();
            };

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                NativeMethods.SetWindowLong(
                    hwnd,
                    NativeMethods.GWL_EXSTYLE,
                    ex | NativeMethods.WS_EX_TOOLWINDOW);
            };
        }

        public void SetTitle(string title)
        {
            _titleText.Text = title ?? string.Empty;
        }

        public void Set2xActive(bool active)
        {
            _speedPill.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetMuted(bool muted)
        {
            _muteIcon.Kind = muted ? LucideIcon.VolumeX : LucideIcon.Volume2;
        }

        public void UpdateProgress(float pos, bool isPlaying)
        {
            _updatingSlider = true;
            try
            {
                _seekSlider.Value = Math.Max(0, Math.Min(1000, pos * 1000.0));
                _playPauseIcon.Kind = isPlaying ? LucideIcon.Pause : LucideIcon.Play;
            }
            finally
            {
                _updatingSlider = false;
            }
        }

        public void SyncAndUpdateHover(FrameworkElement target, Window ownerWindow, bool allowShow)
        {
            if (!allowShow || target == null || ownerWindow == null || !target.IsVisible || !ownerWindow.IsVisible || ownerWindow.WindowState == WindowState.Minimized)
            {
                _isDragging = false;
                SetHovered(false, true);
                return;
            }

            try
            {
                if (Owner != ownerWindow) Owner = ownerWindow;
                Point topLeft = target.PointToScreen(new Point(0, 0));
                PresentationSource src = PresentationSource.FromVisual(ownerWindow);
                double dpiX = 1.0;
                double dpiY = 1.0;
                if (src != null && src.CompositionTarget != null)
                {
                    dpiX = src.CompositionTarget.TransformToDevice.M11;
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
                }

                double w = Math.Max(1, target.ActualWidth);
                double h = Math.Max(1, target.ActualHeight);
                Left = topLeft.X / dpiX;
                Top = topLeft.Y / dpiY;
                Width = w;
                Height = h;

                bool hovered = _isDragging;
                if (!hovered)
                {
                    NativeMethods.POINT pt;
                    if (NativeMethods.GetCursorPos(out pt))
                    {
                        double physW = w * dpiX;
                        double physH = h * dpiY;
                        if (pt.X >= topLeft.X && pt.X <= topLeft.X + physW &&
                            pt.Y >= topLeft.Y && pt.Y <= topLeft.Y + physH)
                        {
                            IntPtr hitHwnd = NativeMethods.WindowFromPoint(pt);
                            if (hitHwnd != IntPtr.Zero)
                            {
                                uint pid;
                                NativeMethods.GetWindowThreadProcessId(hitHwnd, out pid);
                                hovered = (pid == CurrentProcessId);
                            }
                        }
                    }
                }

                SetHovered(hovered, false);
            }
            catch
            {
            }
        }

        private void SetHovered(bool hovered, bool immediateHide)
        {
            if (immediateHide)
            {
                _isHoverVisible = false;
                _hideDelayTimer.Stop();
                _controlsRoot.BeginAnimation(UIElement.OpacityProperty, null);
                _controlsRoot.Opacity = 0.0;
                if (IsVisible) Hide();
                return;
            }

            if (hovered == _isHoverVisible) return;
            _isHoverVisible = hovered;

            if (hovered)
            {
                _hideDelayTimer.Stop();
                if (!IsVisible) Show();
                DoubleAnimation fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(140));
                _controlsRoot.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }
            else
            {
                DoubleAnimation fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(160));
                _controlsRoot.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                _hideDelayTimer.Stop();
                _hideDelayTimer.Start();
            }
        }

        private void OnTopBarMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            if (TopmostDragWindow != null)
            {
                TopmostDragWindow.DragMove();
                return;
            }

            _isDragging = true;
            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                _lastDragScreenPt = new Point(pt.X, pt.Y);
            }
            ((UIElement)sender).CaptureMouse();
        }

        private void OnTopBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;

            PresentationSource src = PresentationSource.FromVisual(this);
            double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
            double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;

            double dx = (pt.X - _lastDragScreenPt.X) / dpiX;
            double dy = (pt.Y - _lastDragScreenPt.Y) / dpiY;
            _lastDragScreenPt = new Point(pt.X, pt.Y);
            if (DragDeltaRequested != null && (Math.Abs(dx) > 0.01 || Math.Abs(dy) > 0.01))
            {
                DragDeltaRequested(dx, dy);
            }
        }

        private void OnTopBarMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            ((UIElement)sender).ReleaseMouseCapture();
        }

        private static Button CreateOverlayIconButton(UIElement iconContent, string tip)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "PillBd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, WebplayerTheme.FreezeA(45, 255, 255, 255), "PillBd"));
            tpl.Triggers.Add(hover);

            return new Button
            {
                Content = iconContent,
                ToolTip = tip,
                Template = tpl,
                Width = 26,
                Height = 26,
                Background = Brushes.Transparent,
                Foreground = Brushes.White,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Margin = new Thickness(2, 0, 0, 0),
                Cursor = Cursors.Hand
            };
        }
    }

    public sealed class PopOutPipWindow : Window
    {
        public WindowsFormsHost VideoHost { get; private set; }
        public PipControlsOverlayWindow ControlsOverlay { get; private set; }

        public event Action RestoreRequested;
        public event Action ClosePipRequested;
        public event Action PlayPauseRequested;
        public event Action MuteRequested;
        public event Action<double> SeekRequested;

        private readonly DispatcherTimer _hoverTimer;

        public PopOutPipWindow()
        {
            Title = "Flux Player PiP";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            AllowsTransparency = false;
            Topmost = true;
            ShowInTaskbar = true;
            Background = Brushes.Black;
            FontFamily = WebplayerTheme.BodyFont;
            if (WebplayerTheme.AppWindowIcon != null) Icon = WebplayerTheme.AppWindowIcon;
            Width = 420;
            Height = 236;
            MinWidth = 260;
            MinHeight = 146;

            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(5),
                UseAeroCaptionButtons = false
            });

            SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        int dark = 1;
                        if (NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                        {
                            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, sizeof(int));
                        }
                    }
                }
                catch
                {
                }
            };

            Border frame = new Border
            {
                Background = Brushes.Black,
                BorderBrush = WebplayerTheme.FreezeA(38, 255, 255, 255),
                BorderThickness = new Thickness(1)
            };

            VideoHost = new WindowsFormsHost
            {
                Background = Brushes.Black
            };
            frame.Child = VideoHost;
            Content = frame;

            ControlsOverlay = new PipControlsOverlayWindow
            {
                Topmost = true,
                TopmostDragWindow = this,
                ShowPopOutButton = false
            };
            ControlsOverlay.PlayPauseRequested += delegate { if (PlayPauseRequested != null) PlayPauseRequested(); };
            ControlsOverlay.MuteRequested += delegate { if (MuteRequested != null) MuteRequested(); };
            ControlsOverlay.ExpandRequested += delegate { if (RestoreRequested != null) RestoreRequested(); };
            ControlsOverlay.CloseRequested += delegate { if (ClosePipRequested != null) ClosePipRequested(); };
            ControlsOverlay.SeekRequested += delegate(double ratio) { if (SeekRequested != null) SeekRequested(ratio); };

            _hoverTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            _hoverTimer.Interval = TimeSpan.FromMilliseconds(90);
            _hoverTimer.Tick += delegate { SyncOverlay(); };

            LocationChanged += delegate { SyncOverlay(); };
            SizeChanged += delegate { SyncOverlay(); };
            StateChanged += delegate { SyncOverlay(); };
            IsVisibleChanged += delegate
            {
                if (IsVisible)
                {
                    _hoverTimer.Start();
                    SyncOverlay();
                }
                else
                {
                    _hoverTimer.Stop();
                    ControlsOverlay.SyncAndUpdateHover(VideoHost, this, false);
                }
            };
            Closing += delegate
            {
                _hoverTimer.Stop();
                ControlsOverlay.SyncAndUpdateHover(VideoHost, this, false);
            };
            Closed += delegate
            {
                ControlsOverlay.Close();
            };
        }

        private void SyncOverlay()
        {
            ControlsOverlay.SyncAndUpdateHover(VideoHost, this, IsVisible);
        }

        public void SetTitle(string title)
        {
            ControlsOverlay.SetTitle(title);
        }

        public void Set2xActive(bool active)
        {
            ControlsOverlay.Set2xActive(active);
        }

        public void SetMuted(bool muted)
        {
            ControlsOverlay.SetMuted(muted);
        }

        public void UpdateProgress(float pos, bool isPlaying)
        {
            ControlsOverlay.UpdateProgress(pos, isPlaying);
        }
    }

    public sealed class FullscreenControlsOverlayWindow : Window
    {
        private readonly Border _gradientContainer;
        private readonly DispatcherTimer _hideDelayTimer;
        private bool _isControlsVisible;
        private double _lastScreenLeft;
        private double _lastScreenTop;
        private double _lastScreenRight;
        private double _lastScreenBottom;

        public bool IsControlsVisible
        {
            get { return _isControlsVisible; }
        }

        public FullscreenControlsOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = WebplayerTheme.BodyFont;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;

            _gradientContainer = new Border
            {
                Opacity = 0.0,
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0, 11, 12, 14), 0.0),
                        new GradientStop(Color.FromArgb(190, 11, 12, 14), 0.32),
                        new GradientStop(Color.FromArgb(242, 11, 12, 14), 1.0)
                    },
                    new Point(0.5, 0.0),
                    new Point(0.5, 1.0))
            };
            Content = _gradientContainer;

            _hideDelayTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            _hideDelayTimer.Interval = TimeSpan.FromMilliseconds(210);
            _hideDelayTimer.Tick += delegate
            {
                _hideDelayTimer.Stop();
                if (!_isControlsVisible && IsVisible) Hide();
            };

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                NativeMethods.SetWindowLong(
                    hwnd,
                    NativeMethods.GWL_EXSTYLE,
                    ex | NativeMethods.WS_EX_TOOLWINDOW);
            };
        }

        public void SetContent(UIElement child)
        {
            _gradientContainer.Child = child;
        }

        public void ClearContent()
        {
            _gradientContainer.Child = null;
        }

        public bool IsCursorInside()
        {
            if (!IsVisible) return false;
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return false;
            return pt.X >= _lastScreenLeft && pt.X <= _lastScreenRight &&
                   pt.Y >= _lastScreenTop && pt.Y <= _lastScreenBottom;
        }

        public void SyncToHost(FrameworkElement target, Window ownerWindow)
        {
            if (target == null || ownerWindow == null || !target.IsVisible || !ownerWindow.IsVisible || ownerWindow.WindowState == WindowState.Minimized)
            {
                SetControlsVisible(false, true);
                return;
            }

            try
            {
                if (Owner != ownerWindow) Owner = ownerWindow;
                Point topLeft = target.PointToScreen(new Point(0, 0));
                PresentationSource src = PresentationSource.FromVisual(ownerWindow);
                double dpiX = 1.0;
                double dpiY = 1.0;
                if (src != null && src.CompositionTarget != null)
                {
                    dpiX = src.CompositionTarget.TransformToDevice.M11;
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
                }

                double hostW = Math.Max(1.0, target.ActualWidth);
                double hostH = Math.Max(1.0, target.ActualHeight);

                _gradientContainer.Measure(new Size(hostW, 400.0));
                double barH = Math.Min(hostH, Math.Max(80.0, Math.Ceiling(_gradientContainer.DesiredSize.Height)));

                double leftDip = topLeft.X / dpiX;
                double topDip = (topLeft.Y / dpiY) + hostH - barH;

                Left = leftDip;
                Top = topDip;
                Width = hostW;
                Height = barH;

                _lastScreenLeft = leftDip * dpiX;
                _lastScreenTop = topDip * dpiY;
                _lastScreenRight = (leftDip + hostW) * dpiX;
                _lastScreenBottom = (topDip + barH) * dpiY;
            }
            catch
            {
            }
        }

        public void SetControlsVisible(bool visible, bool immediate)
        {
            if (immediate)
            {
                _isControlsVisible = visible;
                _hideDelayTimer.Stop();
                _gradientContainer.BeginAnimation(UIElement.OpacityProperty, null);
                _gradientContainer.Opacity = visible ? 1.0 : 0.0;
                if (visible)
                {
                    if (!IsVisible) Show();
                }
                else
                {
                    if (IsVisible) Hide();
                }
                return;
            }

            if (visible == _isControlsVisible)
            {
                if (visible && !IsVisible) Show();
                return;
            }
            _isControlsVisible = visible;

            if (visible)
            {
                _hideDelayTimer.Stop();
                if (!IsVisible) Show();
                DoubleAnimation fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120));
                _gradientContainer.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }
            else
            {
                DoubleAnimation fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(190));
                _gradientContainer.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                _hideDelayTimer.Stop();
                _hideDelayTimer.Start();
            }
        }
    }
}
