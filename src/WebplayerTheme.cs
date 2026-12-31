using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace VeloPlayer
{
    public enum LucideIcon
    {
        Home,
        ListVideo,
        Star,
        StarOff,
        Settings,
        ArrowLeft,
        Play,
        Pause,
        SkipBack,
        SkipForward,
        Volume2,
        VolumeX,
        Repeat,
        Repeat1,
        Shuffle,
        Maximize,
        Minimize,
        MoreVertical,
        Folder,
        Plus,
        Trash2,
        Info,
        Search,
        X,
        Hash,
        PictureInPicture2,
        Captions,
        Music,
        Tag,
        RefreshCw,
        ChevronUp,
        ChevronDown,
        AudioLines
    }

    public sealed class LucideIconControl : ContentControl
    {
        public static readonly DependencyProperty KindProperty =
            DependencyProperty.Register("Kind", typeof(LucideIcon), typeof(LucideIconControl),
                new PropertyMetadata(LucideIcon.Play, OnIconVisualChanged));

        public static readonly DependencyProperty IconSizeProperty =
            DependencyProperty.Register("IconSize", typeof(double), typeof(LucideIconControl),
                new PropertyMetadata(18.0, OnIconSizeChanged));

        public static readonly DependencyProperty IsFilledProperty =
            DependencyProperty.Register("IsFilled", typeof(bool), typeof(LucideIconControl),
                new PropertyMetadata(false, OnIconVisualChanged));

        public static readonly DependencyProperty StrokeThicknessProperty =
            DependencyProperty.Register("StrokeThickness", typeof(double), typeof(LucideIconControl),
                new PropertyMetadata(2.0, OnIconVisualChanged));

        public LucideIcon Kind
        {
            get { return (LucideIcon)GetValue(KindProperty); }
            set { SetValue(KindProperty, value); }
        }

        public double IconSize
        {
            get { return (double)GetValue(IconSizeProperty); }
            set { SetValue(IconSizeProperty, value); }
        }

        public bool IsFilled
        {
            get { return (bool)GetValue(IsFilledProperty); }
            set { SetValue(IsFilledProperty, value); }
        }

        public double StrokeThickness
        {
            get { return (double)GetValue(StrokeThicknessProperty); }
            set { SetValue(StrokeThicknessProperty, value); }
        }

        public LucideIconControl()
        {
            Focusable = false;
            IsTabStop = false;
            IsHitTestVisible = false;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
            Width = IconSize;
            Height = IconSize;
            RebuildVisual();
        }

        public LucideIconControl(LucideIcon kind, double size, bool isFilled = false, double strokeThickness = 2.0)
            : this()
        {
            Kind = kind;
            IconSize = size;
            IsFilled = isFilled;
            StrokeThickness = strokeThickness;
        }

        private static void OnIconSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            LucideIconControl ctrl = d as LucideIconControl;
            if (ctrl != null)
            {
                double s = (double)e.NewValue;
                ctrl.Width = s;
                ctrl.Height = s;
            }
        }

        private static void OnIconVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            LucideIconControl ctrl = d as LucideIconControl;
            if (ctrl != null) ctrl.RebuildVisual();
        }

        private void RebuildVisual()
        {
            Canvas canvas = new Canvas { Width = 24, Height = 24 };
            Binding fgBinding = new Binding("Foreground") { Source = this };
            double strokeW = StrokeThickness;
            bool filled = IsFilled;

            switch (Kind)
            {
                case LucideIcon.Home:
                    AddPath(canvas, "M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8", fgBinding, strokeW, false);
                    AddPath(canvas, "M3 10a2 2 0 0 1 .709-1.528l7-5.999a2 2 0 0 1 2.582 0l7 5.999A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z", fgBinding, strokeW, false);
                    break;

                case LucideIcon.ListVideo:
                    AddPath(canvas, "M12 12H3 M16 6H3 M12 18H3 M16 12 L21 15 L16 18 Z", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Star:
                    AddPath(canvas, "M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.123 2.123 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.123 2.123 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.122 2.122 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.122 2.122 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.122 2.122 0 0 0 1.597-1.16z", fgBinding, strokeW, filled);
                    break;

                case LucideIcon.StarOff:
                    AddPath(canvas, "M8.34 8.34 2 9.27l5 4.87L5.82 21 12 17.77 18.18 21l-.59-3.43 M18.42 12.76 22 9.27l-6.91-1L12 2l-1.44 2.91 M2 2 L22 22", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Settings:
                    AddPath(canvas, "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z", fgBinding, strokeW, false);
                    AddCircle(canvas, 12, 12, 3, fgBinding, strokeW, false);
                    break;

                case LucideIcon.ArrowLeft:
                    AddPath(canvas, "M12 19 L5 12 L12 5 M19 12H5", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Play:
                    AddPath(canvas, "M6 3 L20 12 L6 21 Z", fgBinding, strokeW, filled);
                    break;

                case LucideIcon.Pause:
                    AddRect(canvas, 6, 4, 4, 16, 1, fgBinding, strokeW, filled);
                    AddRect(canvas, 14, 4, 4, 16, 1, fgBinding, strokeW, filled);
                    break;

                case LucideIcon.SkipBack:
                    AddPath(canvas, "M19 20 L9 12 L19 4 Z M5 19 L5 5", fgBinding, strokeW, false);
                    break;

                case LucideIcon.SkipForward:
                    AddPath(canvas, "M5 4 L15 12 L5 20 Z M19 5 L19 19", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Volume2:
                    AddPath(canvas, "M11 4.702a.705.705 0 0 0-1.203-.498L6.413 7.587A1.4 1.4 0 0 1 5.416 8H3a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h2.416a1.4 1.4 0 0 1 .997.413l3.383 3.384A.705.705 0 0 0 11 19.298z M16 9a5 5 0 0 1 0 6 M19.364 18.364a9 9 0 0 0 0-12.728", fgBinding, strokeW, false);
                    break;

                case LucideIcon.VolumeX:
                    AddPath(canvas, "M11 4.702a.705.705 0 0 0-1.203-.498L6.413 7.587A1.4 1.4 0 0 1 5.416 8H3a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h2.416a1.4 1.4 0 0 1 .997.413l3.383 3.384A.705.705 0 0 0 11 19.298z M22 9 L16 15 M16 9 L22 15", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Repeat:
                    AddPath(canvas, "M17 2 L21 6 L17 10 M3 11v-1a4 4 0 0 1 4-4h14 M7 22 L3 18 L7 14 M21 13v1a4 4 0 0 1-4 4H3", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Repeat1:
                    AddPath(canvas, "M17 2 L21 6 L17 10 M3 11v-1a4 4 0 0 1 4-4h14 M7 22 L3 18 L7 14 M21 13v1a4 4 0 0 1-4 4H3 M11 10h1v4", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Shuffle:
                    AddPath(canvas, "M18 14 L22 18 L18 22 M18 2 L22 6 L18 10 M2 18h1.973a4 4 0 0 0 3.3-1.7l5.454-8.6a4 4 0 0 1 3.3-1.7H22 M2 6h1.972a4 4 0 0 1 3.6 2.2 M22 18h-6.041a4 4 0 0 1-3.3-1.8l-.359-.45", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Maximize:
                    AddPath(canvas, "M8 3H5a2 2 0 0 0-2 2v3 M21 8V5a2 2 0 0 0-2-2h-3 M3 16v3a2 2 0 0 0 2 2h3 M16 21h3a2 2 0 0 0 2-2v-3", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Minimize:
                    AddPath(canvas, "M8 3v3a2 2 0 0 1-2 2H3 M21 8h-3a2 2 0 0 1-2-2V3 M3 16h3a2 2 0 0 1 2 2v3 M16 21v-3a2 2 0 0 1 2-2h3", fgBinding, strokeW, false);
                    break;

                case LucideIcon.MoreVertical:
                    AddCircle(canvas, 12, 5, 1, fgBinding, strokeW, true);
                    AddCircle(canvas, 12, 12, 1, fgBinding, strokeW, true);
                    AddCircle(canvas, 12, 19, 1, fgBinding, strokeW, true);
                    break;

                case LucideIcon.Folder:
                    AddPath(canvas, "M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Plus:
                    AddPath(canvas, "M5 12h14 M12 5v14", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Trash2:
                    AddPath(canvas, "M3 6h18 M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6 M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2 M10 11 L10 17 M14 11 L14 17", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Info:
                    AddCircle(canvas, 12, 12, 10, fgBinding, strokeW, false);
                    AddPath(canvas, "M12 16v-4 M12 8h.01", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Search:
                    AddCircle(canvas, 11, 11, 8, fgBinding, strokeW, false);
                    AddPath(canvas, "M21 21 L16.7 16.7", fgBinding, strokeW, false);
                    break;

                case LucideIcon.X:
                    AddPath(canvas, "M18 6 L6 18 M6 6 L18 18", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Hash:
                    AddPath(canvas, "M4 9 L20 9 M4 15 L20 15 M10 3 L8 21 M16 3 L14 21", fgBinding, strokeW, false);
                    break;

                case LucideIcon.PictureInPicture2:
                    AddPath(canvas, "M21 9V6a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v10c0 1.1.9 2 2 2h4", fgBinding, strokeW, false);
                    AddRect(canvas, 12, 13, 10, 7, 2, fgBinding, strokeW, false);
                    break;

                case LucideIcon.Captions:
                    AddRect(canvas, 3, 5, 18, 14, 2, fgBinding, strokeW, false);
                    AddPath(canvas, "M7 15h4 M15 15h2 M7 11h2 M13 11h4", fgBinding, strokeW, false);
                    break;

                case LucideIcon.Music:
                    AddPath(canvas, "M9 18V5l12-2v13", fgBinding, strokeW, false);
                    AddCircle(canvas, 6, 18, 3, fgBinding, strokeW, false);
                    AddCircle(canvas, 18, 16, 3, fgBinding, strokeW, false);
                    break;

                case LucideIcon.Tag:
                    AddPath(canvas, "M12.586 2.586A2 2 0 0 0 11.172 2H4a2 2 0 0 0-2 2v7.172a2 2 0 0 0 .586 1.414l8.704 8.704a2.426 2.426 0 0 0 3.42 0l6.58-6.58a2.426 2.426 0 0 0 0-3.42z", fgBinding, strokeW, false);
                    AddCircle(canvas, 7.5, 7.5, 0.75, fgBinding, strokeW, true);
                    break;

                case LucideIcon.RefreshCw:
                    AddPath(canvas, "M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8 M21 3v5h-5 M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16 M8 16H3v5", fgBinding, strokeW, false);
                    break;

                case LucideIcon.ChevronUp:
                    AddPath(canvas, "M18 15 L12 9 L6 15", fgBinding, strokeW, false);
                    break;

                case LucideIcon.ChevronDown:
                    AddPath(canvas, "M6 9 L12 15 L18 9", fgBinding, strokeW, false);
                    break;

                case LucideIcon.AudioLines:
                    AddPath(canvas, "M2 10v3 M6 6v11 M10 3v18 M14 8v7 M18 5v13 M22 10v3", fgBinding, strokeW, false);
                    break;
            }

            Viewbox vb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                Child = canvas
            };
            Content = vb;
        }

        private static readonly Dictionary<string, Geometry> _geometryCache =
            new Dictionary<string, Geometry>(StringComparer.Ordinal);

        private static Geometry GetCachedGeometry(string data)
        {
            Geometry g;
            if (!_geometryCache.TryGetValue(data, out g))
            {
                g = Geometry.Parse(data);
                g.Freeze();
                _geometryCache[data] = g;
            }
            return g;
        }

        private static void AddPath(Canvas canvas, string data, Binding fgBinding, double strokeW, bool filled)
        {
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
            {
                Data = GetCachedGeometry(data),
                StrokeThickness = strokeW,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            p.SetBinding(Shape.StrokeProperty, fgBinding);
            if (filled)
            {
                p.SetBinding(Shape.FillProperty, fgBinding);
            }
            canvas.Children.Add(p);
        }

        private static void AddCircle(Canvas canvas, double cx, double cy, double r, Binding fgBinding, double strokeW, bool filled)
        {
            Ellipse el = new Ellipse
            {
                Width = r * 2.0,
                Height = r * 2.0,
                StrokeThickness = strokeW
            };
            Canvas.SetLeft(el, cx - r);
            Canvas.SetTop(el, cy - r);
            el.SetBinding(Shape.StrokeProperty, fgBinding);
            if (filled)
            {
                el.SetBinding(Shape.FillProperty, fgBinding);
            }
            canvas.Children.Add(el);
        }

        private static void AddRect(Canvas canvas, double x, double y, double w, double h, double rx, Binding fgBinding, double strokeW, bool filled)
        {
            Rectangle rect = new Rectangle
            {
                Width = w,
                Height = h,
                RadiusX = rx,
                RadiusY = rx,
                StrokeThickness = strokeW
            };
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            rect.SetBinding(Shape.StrokeProperty, fgBinding);
            if (filled)
            {
                rect.SetBinding(Shape.FillProperty, fgBinding);
            }
            canvas.Children.Add(rect);
        }
    }

    public static class WebplayerTheme
    {
        private static bool _initialized;

        // Exact CSS Tokens from webplayer/src/styles/tokens.css
        public static readonly SolidColorBrush Bg = Freeze(11, 12, 14);                 // #0B0C0E
        public static readonly SolidColorBrush Surface = Freeze(22, 24, 28);            // #16181C
        public static readonly SolidColorBrush SurfaceHover = Freeze(29, 32, 37);       // #1D2025
        public static readonly SolidColorBrush SurfaceActive = Freeze(35, 39, 46);      // #23272E
        public static readonly SolidColorBrush Border = Freeze(42, 45, 52);             // #2A2D34
        public static readonly SolidColorBrush Text = Freeze(237, 237, 237);            // #EDEDED
        public static readonly SolidColorBrush Muted = Freeze(138, 141, 147);           // #8A8D93
        public static readonly SolidColorBrush Accent = Freeze(232, 163, 61);           // #E8A33D
        public static readonly SolidColorBrush AccentText = Freeze(11, 12, 14);         // #0B0C0E
        public static readonly SolidColorBrush AccentDim = FreezeA(38, 232, 163, 61);   // rgba(232,163,61,0.15)
        public static readonly SolidColorBrush Tally = Freeze(201, 67, 47);             // #C9432F
        public static readonly SolidColorBrush TallyDim = FreezeA(38, 201, 67, 47);     // rgba(201,67,47,0.15)
        public static readonly SolidColorBrush DangerRed = Freeze(255, 68, 68);         // #FF4444
        public static readonly SolidColorBrush RemoveRed = Freeze(255, 77, 79);         // #FF4D4F
        public static readonly SolidColorBrush SeriesTabRed = Freeze(229, 9, 20);       // #E50914
        public static readonly SolidColorBrush ThumbBg = Freeze(13, 14, 16);            // #0D0E10
        public static readonly SolidColorBrush NavGlass = FreezeA(153, 30, 30, 30);     // rgba(30,30,30,0.6)
        public static readonly SolidColorBrush NavHoverBg = FreezeA(26, 255, 255, 255); // rgba(255,255,255,0.1)
        public static readonly SolidColorBrush DropdownBg = FreezeA(235, 20, 20, 20);   // rgba(20,20,20,0.92)
        public static readonly SolidColorBrush DropdownBorder = FreezeA(26, 255, 255, 255); // rgba(255,255,255,0.1)
        public static readonly SolidColorBrush TmdbModalBg = Freeze(28, 29, 33);        // #1C1D21

        public static FontFamily DisplayFont { get; private set; }
        public static FontFamily BodyFont { get; private set; }
        public static FontFamily MonoFont { get; private set; }

        public static BitmapSource AppLogoImage { get; private set; }
        public static ImageSource AppWindowIcon { get; private set; }

        private static readonly string[] FontFiles =
        {
            "ArchivoNarrow-Regular.ttf",
            "ArchivoNarrow-Medium.ttf",
            "ArchivoNarrow-SemiBold.ttf",
            "ArchivoNarrow-Bold.ttf",
            "Inter-Light.ttf",
            "Inter-Regular.ttf",
            "Inter-Medium.ttf",
            "Inter-SemiBold.ttf",
            "Inter-Bold.ttf",
            "Inter-ExtraBold.ttf",
            "JetBrainsMono-Regular.ttf",
            "JetBrainsMono-Medium.ttf"
        };

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            string fontsDir = EnsureEmbeddedFonts();
            if (!string.IsNullOrEmpty(fontsDir))
            {
                Uri baseUri = new Uri(fontsDir.TrimEnd('\\') + "\\", UriKind.Absolute);
                DisplayFont = new FontFamily(baseUri, "./#Archivo Narrow, Segoe UI");
                BodyFont = new FontFamily(baseUri, "./#Inter, Segoe UI");
                MonoFont = new FontFamily(baseUri, "./#JetBrains Mono, Cascadia Mono, Consolas");
            }
            else
            {
                DisplayFont = new FontFamily("Segoe UI Semibold, Segoe UI");
                BodyFont = new FontFamily("Segoe UI");
                MonoFont = new FontFamily("Cascadia Mono, Consolas, Courier New");
            }

            AppLogoImage = LoadEmbeddedPng("VeloPlayer.icon.png");
            AppWindowIcon = LoadEmbeddedIcon("VeloPlayer.icon.ico");
        }

        private static string EnsureEmbeddedFonts()
        {
            try
            {
                string dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "VeloPlayer",
                    "fonts");
                string marker = System.IO.Path.Combine(dir, ".fonts_ready_v1");
                if (File.Exists(marker) && File.Exists(System.IO.Path.Combine(dir, FontFiles[0])))
                {
                    return dir;
                }

                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                Assembly asm = Assembly.GetExecutingAssembly();
                foreach (string fileName in FontFiles)
                {
                    string resName = "VeloPlayer.fonts." + fileName;
                    using (Stream s = asm.GetManifestResourceStream(resName))
                    {
                        if (s == null) continue;
                        string dest = System.IO.Path.Combine(dir, fileName);
                        bool needsWrite = !File.Exists(dest) || new FileInfo(dest).Length != s.Length;
                        if (needsWrite)
                        {
                            using (FileStream fs = File.Create(dest))
                            {
                                s.CopyTo(fs);
                            }
                        }
                    }
                }
                try { File.WriteAllText(marker, "ok"); } catch { }
                return dir;
            }
            catch
            {
                string localFallback = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "fonts");
                return Directory.Exists(localFallback) ? localFallback : null;
            }
        }

        private static BitmapSource LoadEmbeddedPng(string resName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) return null;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.DecodePixelWidth = 128;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = s;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        private static ImageSource LoadEmbeddedIcon(string resName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) return null;
                    IconBitmapDecoder dec = new IconBitmapDecoder(
                        s,
                        BitmapCreateOptions.PreservePixelFormat,
                        BitmapCacheOption.OnLoad);
                    if (dec.Frames.Count > 0)
                    {
                        BitmapFrame frame = dec.Frames[0];
                        frame.Freeze();
                        return frame;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static SolidColorBrush Freeze(byte r, byte g, byte b)
        {
            SolidColorBrush bsh = new SolidColorBrush(Color.FromRgb(r, g, b));
            bsh.Freeze();
            return bsh;
        }

        public static SolidColorBrush FreezeA(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush bsh = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            bsh.Freeze();
            return bsh;
        }
    }

    public sealed class CardRootBorder : Border
    {
    }

    public sealed class PlayNextPillButton : Button
    {
        public PlayNextPillButton()
        {
            RenderTransform = new TranslateTransform(0, 4);
        }
    }

    public sealed class RoundedClipBorder : Border
    {
        public static readonly DependencyProperty ClipRadiusProperty =
            DependencyProperty.Register("ClipRadius", typeof(double), typeof(RoundedClipBorder),
                new PropertyMetadata(8.0, OnClipRadiusChanged));

        private readonly RectangleGeometry _clipGeometry = new RectangleGeometry();

        public double ClipRadius
        {
            get { return (double)GetValue(ClipRadiusProperty); }
            set { SetValue(ClipRadiusProperty, value); }
        }

        public RoundedClipBorder()
        {
            Clip = _clipGeometry;
            SizeChanged += delegate { UpdateClipGeometry(); };
            UpdateClipGeometry();
        }

        private static void OnClipRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            RoundedClipBorder b = d as RoundedClipBorder;
            if (b != null) b.UpdateClipGeometry();
        }

        private void UpdateClipGeometry()
        {
            double r = Math.Max(0.0, ClipRadius);
            CornerRadius = new CornerRadius(r);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w > 0 && h > 0)
            {
                _clipGeometry.Rect = new Rect(0, 0, w, h);
                _clipGeometry.RadiusX = r;
                _clipGeometry.RadiusY = r;
            }
        }
    }
}
