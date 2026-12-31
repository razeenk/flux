using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace VeloPlayer
{
    public sealed class MusicPlayerView : Grid
    {
        private static readonly Brush BgDeep = WebplayerTheme.Bg;
        private static readonly Brush BgPanel = WebplayerTheme.Surface;
        private static readonly Brush BgCardHover = WebplayerTheme.SurfaceHover;
        private static readonly Brush BorderSubtle = WebplayerTheme.Border;
        private static readonly Brush AccentPrimary = WebplayerTheme.Accent;
        private static readonly Brush AccentDim = WebplayerTheme.AccentDim;
        private static readonly Brush TextPrimary = WebplayerTheme.Text;
        private static readonly Brush TextMuted = WebplayerTheme.Muted;
        private static readonly FontFamily BodyFont = WebplayerTheme.BodyFont;
        private static readonly FontFamily MonoFont = WebplayerTheme.MonoFont;
        private static readonly FontFamily DisplayFont = WebplayerTheme.DisplayFont;

        private static readonly Brush LyricActiveBrush = WebplayerTheme.Freeze(255, 255, 255);
        private static readonly Brush LyricPastBrush = WebplayerTheme.Freeze(90, 93, 100);
        private static readonly Brush LyricNextBrush = WebplayerTheme.Freeze(62, 65, 72);

        private sealed class LyricLine
        {
            public long TimeMs;
            public string Text;
            public TextBlock Element;
        }

        private static readonly Regex LrcLineRegex = new Regex(
            @"((?:\[\d{1,2}:\d{2}(?:[\.:]\d{1,3})?\])+)(.*)",
            RegexOptions.Compiled);

        private static readonly Regex LrcTagRegex = new Regex(
            @"\[(\d{1,2}):(\d{2})(?:[\.:](\d{1,3}))?\]",
            RegexOptions.Compiled);

        private readonly ObservableCollection<AudioTrackItem> _filteredTracks;
        private readonly ObservableCollection<AudioQueueEntry> _queueEntries;
        private readonly List<LyricLine> _lyricLines = new List<LyricLine>();

        private Grid _contentGrid;
        private StackPanel _hdrActions;
        private Button _tracksToggleBtn;
        private Button _fullscreenBtn;
        private Button _fsExitBtn;

        // 50/50 Stage: Album Cover (left) + Lyrics (right)
        private Grid _stageGrid;
        private ColumnDefinition _coverColumn;
        private ColumnDefinition _gapColumn;
        private ColumnDefinition _lyricsColumn;
        private Grid _coverHost;
        private StackPanel _coverStageStack;
        private RoundedClipBorder _coverFrame;
        private Image _coverArtImage;
        private Border _coverFallback;
        private StackPanel _coverControlsPanel;
        private Slider _seekSlider;
        private SeekBarInteraction _seekBarInteraction;
        private long _lastTotalMs;
        private TextBlock _elapsedText;
        private TextBlock _totalText;
        private Border _losslessBadge;
        private LucideIconControl _losslessIcon;
        private TextBlock _losslessText;
        private bool _isLosslessPulseActive;
        private Button _shuffleBtn;
        private Button _prevBtn;
        private Button _playPauseBtn;
        private LucideIconControl _playPauseIcon;
        private Button _nextBtn;
        private Button _loopBtn;
        private LucideIconControl _loopIcon;
        private Thickness _normalContentMargin = new Thickness(108, 84, 36, 32);
        private Grid _lyricsHost;
        private ScrollViewer _lyricsScroll;
        private StackPanel _lyricsStack;
        private Border _lyricsEmptyState;
        private TextBlock _lyricsEmptyTitle;
        private TextBlock _lyricsEmptySub;

        // Toggleable track list view
        private Grid _tracksView;
        private ScrollViewer _trackListScroll;
        private ItemsControl _trackItems;
        private Border _emptyState;
        private TextBlock _emptyTitle;
        private TextBlock _emptySub;

        private AudioTrackItem _currentTrack;
        private AudioSortMode _sortMode = AudioSortMode.TitleAsc;
        private string _loadedLyricsForPath;
        private bool _lyricsAreSynced;
        private int _activeLyricIndex = -1;
        private bool _isCoverFullscreen;
        private bool _isTracksViewOpen;

#pragma warning disable 67
        public event Action<AudioTrackItem> PlayTrackRequested;
        public event Action<AudioTrackItem, bool> AddToQueueRequested;
        public event Action<AudioTrackItem> ToggleFavoriteRequested;
        public event Action<AudioQueueEntry> PlayQueueEntryRequested;
        public event Action<AudioQueueEntry, int> MoveQueueEntryRequested;
        public event Action<AudioQueueEntry> RemoveQueueEntryRequested;
        public event Action ClearQueueRequested;
        public event Action TogglePlayPauseRequested;
        public event Action NextRequested;
        public event Action PrevRequested;
        public event Action<double> SeekCommitted;
        public event Action<int> VolumeChanged;
        public event Action VolumeChangeCommitted;
        public event Action MuteToggled;
        public event Action ShuffleToggled;
        public event Action LoopCycled;
        public event Action<float> SpeedChanged;
        public event Action AddMusicFolderRequested;
        public event Action FilterOrSortChanged;
        public event Action FullscreenToggleRequested;
#pragma warning restore 67

        public string SearchQuery
        {
            get { return string.Empty; }
        }

        public bool ShowFavoritesOnly
        {
            get { return false; }
        }

        public AudioSortMode SortMode
        {
            get { return _sortMode; }
            set { _sortMode = value; }
        }

        public bool IsCoverFullscreen
        {
            get { return _isCoverFullscreen; }
        }

        public MusicPlayerView(
            ObservableCollection<AudioTrackItem> filteredTracks,
            ObservableCollection<AudioQueueEntry> queueEntries,
            AudioSortMode initialSort,
            int initialVolume,
            bool initialMuted)
        {
            _filteredTracks = filteredTracks;
            _queueEntries = queueEntries;
            _sortMode = initialSort;

            Background = BgDeep;
            Visibility = Visibility.Collapsed;

            BuildLayout();

            _filteredTracks.CollectionChanged += delegate { UpdateEmptyState(); };
            SizeChanged += delegate { UpdateCoverSizing(); };
        }

        private void BuildLayout()
        {
            // Main stage canvas with balanced whitespace (clears left rail & top FLUX logo header)
            _contentGrid = new Grid
            {
                Margin = new Thickness(112, 84, 56, 40)
            };

            // Body host: switches cleanly between 50/50 stage and track list
            Grid bodyHost = new Grid();

            BuildStageGrid();
            bodyHost.Children.Add(_stageGrid);

            BuildTracksView();
            _tracksView.Visibility = Visibility.Collapsed;
            bodyHost.Children.Add(_tracksView);

            _contentGrid.Children.Add(bodyHost);
            Children.Add(_contentGrid);

            // Float subtle icon-only actions in top-right aligned with the FLUX header
            _hdrActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 18, 28, 0)
            };
            _tracksToggleBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.ListVideo, 18),
                Template = CreateFlatIconTemplate(18, WebplayerTheme.NavHoverBg),
                Width = 38,
                Height = 38,
                Background = Brushes.Transparent,
                Foreground = TextMuted,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Toggle Tracks List"
            };
            _tracksToggleBtn.Click += delegate { SetTracksViewOpen(!_isTracksViewOpen); };

            _fullscreenBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.Maximize, 18),
                Template = CreateFlatIconTemplate(18, WebplayerTheme.NavHoverBg),
                Width = 38,
                Height = 38,
                Background = Brushes.Transparent,
                Foreground = TextMuted,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(8, 0, 0, 0),
                ToolTip = "Fullscreen Cover (F)"
            };
            _fullscreenBtn.Click += delegate
            {
                if (FullscreenToggleRequested != null) FullscreenToggleRequested();
            };

            _hdrActions.Children.Add(_tracksToggleBtn);
            _hdrActions.Children.Add(_fullscreenBtn);
            Children.Add(_hdrActions);

            // Subtle exit fullscreen button (visible only in cover-only fullscreen mode)
            _fsExitBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.Minimize, 20),
                Template = CreateFlatIconTemplate(22, WebplayerTheme.NavHoverBg),
                Width = 44,
                Height = 44,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 20, 20, 0),
                Background = WebplayerTheme.NavGlass,
                Foreground = TextPrimary,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Opacity = 0.55,
                Visibility = Visibility.Collapsed,
                ToolTip = "Exit Fullscreen (F / Esc)"
            };
            _fsExitBtn.MouseEnter += delegate { _fsExitBtn.Opacity = 1.0; };
            _fsExitBtn.MouseLeave += delegate { _fsExitBtn.Opacity = 0.55; };
            _fsExitBtn.Click += delegate
            {
                if (FullscreenToggleRequested != null) FullscreenToggleRequested();
            };
            Children.Add(_fsExitBtn);

            RefreshStageFromCurrentTrack();
        }

        private void BuildStageGrid()
        {
            _stageGrid = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            _coverColumn = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            _gapColumn = new ColumnDefinition { Width = new GridLength(56) };
            _lyricsColumn = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            _stageGrid.ColumnDefinitions.Add(_coverColumn);
            _stageGrid.ColumnDefinitions.Add(_gapColumn);
            _stageGrid.ColumnDefinitions.Add(_lyricsColumn);

            // LEFT HALF: Rounded Album Cover + Controls Underneath
            _coverHost = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            _coverHost.SizeChanged += delegate { UpdateCoverSizing(); };

            _coverStageStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            _coverFrame = new RoundedClipBorder
            {
                ClipRadius = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            _coverFrame.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2 && FullscreenToggleRequested != null)
                {
                    FullscreenToggleRequested();
                }
            };

            Grid coverInner = new Grid();
            _coverFallback = new Border
            {
                Background = new LinearGradientBrush(
                    Color.FromRgb(28, 30, 36),
                    Color.FromRgb(12, 13, 16),
                    new Point(0, 0),
                    new Point(1, 1)),
                Child = new LucideIconControl(LucideIcon.Music, 84)
                {
                    Foreground = WebplayerTheme.FreezeA(115, 232, 163, 61),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            _coverArtImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Visibility = Visibility.Collapsed
            };
            RenderOptions.SetBitmapScalingMode(_coverArtImage, BitmapScalingMode.HighQuality);

            coverInner.Children.Add(_coverFallback);
            coverInner.Children.Add(_coverArtImage);
            _coverFrame.Child = coverInner;
            _coverStageStack.Children.Add(_coverFrame);

            // Controls directly beneath the album cover (hidden in cover-only fullscreen)
            _coverControlsPanel = new StackPanel
            {
                Margin = new Thickness(0, 22, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _seekSlider = new Slider
            {
                Minimum = 0,
                Maximum = 1000,
                Value = 0,
                IsMoveToPointEnabled = true,
                Focusable = false,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 4)
            };
            _seekBarInteraction = new SeekBarInteraction(
                _seekSlider,
                delegate { return _currentTrack != null; },
                delegate(double ratio)
                {
                    if (_lastTotalMs > 0 && _elapsedText != null)
                    {
                        _elapsedText.Text = VideoItem.FormatTime((long)Math.Round(ratio * _lastTotalMs));
                    }
                },
                delegate(double ratio)
                {
                    if (SeekCommitted != null) SeekCommitted(ratio);
                });
            _coverControlsPanel.Children.Add(_seekSlider);

            // Timestamps row with centered lossless wave badge
            Grid timeRow = new Grid { Margin = new Thickness(0, 4, 0, 14) };
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _elapsedText = new TextBlock
            {
                Text = "00:00",
                Foreground = TextMuted,
                FontFamily = MonoFont,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_elapsedText, 0);
            timeRow.Children.Add(_elapsedText);

            _losslessBadge = new Border
            {
                Background = AccentDim,
                BorderBrush = WebplayerTheme.FreezeA(90, 232, 163, 61),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            StackPanel losslessStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _losslessIcon = new LucideIconControl(LucideIcon.AudioLines, 13, false, 2.1)
            {
                Foreground = AccentPrimary,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _losslessText = new TextBlock
            {
                Text = "FLAC",
                Foreground = AccentPrimary,
                FontFamily = MonoFont,
                FontSize = 10.0,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            losslessStack.Children.Add(_losslessIcon);
            losslessStack.Children.Add(_losslessText);
            _losslessBadge.Child = losslessStack;
            Grid.SetColumn(_losslessBadge, 1);
            timeRow.Children.Add(_losslessBadge);

            _totalText = new TextBlock
            {
                Text = "00:00",
                Foreground = TextMuted,
                FontFamily = MonoFont,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_totalText, 2);
            timeRow.Children.Add(_totalText);
            _coverControlsPanel.Children.Add(timeRow);

            // Transport row
            StackPanel transport = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _shuffleBtn = CreateTransportIconButton(LucideIcon.Shuffle, 16, 36, TextMuted, "Shuffle");
            _shuffleBtn.Click += delegate { if (ShuffleToggled != null) ShuffleToggled(); };

            _prevBtn = CreateTransportIconButton(LucideIcon.SkipBack, 19, 38, TextPrimary, "Previous (P)");
            _prevBtn.Margin = new Thickness(16, 0, 0, 0);
            _prevBtn.Click += delegate { if (PrevRequested != null) PrevRequested(); };

            _playPauseIcon = new LucideIconControl(LucideIcon.Play, 22, true);
            _playPauseBtn = new Button
            {
                Content = _playPauseIcon,
                Template = CreateFlatIconTemplate(24, WebplayerTheme.Freeze(245, 178, 79)),
                Width = 48,
                Height = 48,
                Background = AccentPrimary,
                Foreground = WebplayerTheme.AccentText,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(18, 0, 18, 0),
                ToolTip = "Play / Pause (Space)"
            };
            _playPauseBtn.Click += delegate { if (TogglePlayPauseRequested != null) TogglePlayPauseRequested(); };

            _nextBtn = CreateTransportIconButton(LucideIcon.SkipForward, 19, 38, TextPrimary, "Next (N)");
            _nextBtn.Click += delegate { if (NextRequested != null) NextRequested(); };

            _loopIcon = new LucideIconControl(LucideIcon.Repeat, 16);
            _loopBtn = new Button
            {
                Content = _loopIcon,
                Template = CreateFlatIconTemplate(18, WebplayerTheme.NavHoverBg),
                Width = 36,
                Height = 36,
                Background = Brushes.Transparent,
                Foreground = TextMuted,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(16, 0, 0, 0),
                ToolTip = "Loop (Shift+L)"
            };
            _loopBtn.Click += delegate { if (LoopCycled != null) LoopCycled(); };

            transport.Children.Add(_shuffleBtn);
            transport.Children.Add(_prevBtn);
            transport.Children.Add(_playPauseBtn);
            transport.Children.Add(_nextBtn);
            transport.Children.Add(_loopBtn);
            _coverControlsPanel.Children.Add(transport);

            _coverStageStack.Children.Add(_coverControlsPanel);
            _coverHost.Children.Add(_coverStageStack);

            Grid.SetColumn(_coverHost, 0);
            _stageGrid.Children.Add(_coverHost);

            // RIGHT HALF: Plain Lyrics directly on page background (no card container, no metadata header)
            _lyricsHost = new Grid
            {
                Background = Brushes.Transparent,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 12, 16, 12)
            };

            _lyricsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 24, 16, 140)
            };
            _lyricsStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            _lyricsScroll.Content = _lyricsStack;
            _lyricsHost.Children.Add(_lyricsScroll);

            _lyricsEmptyState = new Border
            {
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel emptyLyricsStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 380
            };
            _lyricsEmptyTitle = new TextBlock
            {
                Text = "No lyrics yet",
                Foreground = LyricPastBrush,
                FontFamily = DisplayFont,
                FontSize = 26,
                FontWeight = FontWeights.SemiBold
            };
            _lyricsEmptySub = new TextBlock
            {
                Text = "Place a matching .lrc or .txt file next to the song.",
                Foreground = LyricNextBrush,
                FontFamily = BodyFont,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 22,
                Margin = new Thickness(0, 8, 0, 0)
            };
            emptyLyricsStack.Children.Add(_lyricsEmptyTitle);
            emptyLyricsStack.Children.Add(_lyricsEmptySub);
            _lyricsEmptyState.Child = emptyLyricsStack;
            _lyricsHost.Children.Add(_lyricsEmptyState);

            Grid.SetColumn(_lyricsHost, 2);
            _stageGrid.Children.Add(_lyricsHost);
        }

        private void BuildTracksView()
        {
            _tracksView = new Grid();

            _trackListScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 6, 0)
            };
            _trackItems = new ItemsControl
            {
                ItemsSource = _filteredTracks,
                ItemTemplate = CreateTrackRowTemplate()
            };
            _trackListScroll.Content = _trackItems;
            _tracksView.Children.Add(_trackListScroll);

            _emptyState = new Border
            {
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Visibility = Visibility.Collapsed
            };
            StackPanel emptyStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 380,
                Margin = new Thickness(24)
            };
            emptyStack.Children.Add(new LucideIconControl(LucideIcon.Music, 36)
            {
                Foreground = TextMuted,
                Margin = new Thickness(0, 0, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            _emptyTitle = new TextBlock
            {
                Text = "No music tracks found",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 21,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
            _emptySub = new TextBlock
            {
                Text = "Add a folder containing audio files (.mp3, .flac, .wav, .m4a, .aac, .ogg, .opus, .wma).",
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 8, 0, 18)
            };
            Button emptyAddBtn = new Button
            {
                Content = "Add Music Folder",
                Background = AccentPrimary,
                Foreground = WebplayerTheme.AccentText,
                BorderBrush = AccentPrimary,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(20, 10, 20, 10),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            emptyAddBtn.Click += delegate { if (AddMusicFolderRequested != null) AddMusicFolderRequested(); };
            emptyStack.Children.Add(_emptyTitle);
            emptyStack.Children.Add(_emptySub);
            emptyStack.Children.Add(emptyAddBtn);
            _emptyState.Child = emptyStack;
            _tracksView.Children.Add(_emptyState);
        }

        public void ApplyResponsiveMargins(Thickness contentMargin)
        {
            _normalContentMargin = contentMargin;
            if (!_isCoverFullscreen)
            {
                if (_contentGrid != null) _contentGrid.Margin = contentMargin;
                if (_hdrActions != null) _hdrActions.Margin = new Thickness(0, 18, contentMargin.Right, 0);
            }
            UpdateCoverSizing();
        }

        private void UpdateCoverSizing()
        {
            if (_coverHost == null || _coverFrame == null) return;
            double availW = _coverHost.ActualWidth;
            double availH = _coverHost.ActualHeight;
            if (availW <= 0 || availH <= 0) return;

            if (_isCoverFullscreen)
            {
                double fsSide = Math.Max(180.0, Math.Min(availW - 56.0, availH - 56.0));
                _coverFrame.Width = fsSide;
                _coverFrame.Height = fsSide;
                _coverFrame.ClipRadius = Math.Max(22.0, Math.Min(36.0, fsSide * 0.055));
                return;
            }

            double winW = ActualWidth > 0 ? ActualWidth : (availW * 2.0 + 160.0);
            double winH = ActualHeight > 0 ? ActualHeight : availH + 120.0;
            bool isCompactW = winW < 980.0;
            bool isWideW = winW >= 1400.0;
            bool isShortH = winH < 660.0;

            double padW = isCompactW ? 12.0 : 24.0;
            double controlsReserve = isShortH ? 114.0 : 132.0;
            double maxCover = isWideW ? 560.0 : (isCompactW ? 360.0 : 470.0);
            double side = Math.Max(180.0, Math.Min(maxCover, Math.Min(availW - padW, availH - controlsReserve - 12.0)));

            _coverFrame.Width = side;
            _coverFrame.Height = side;
            _coverFrame.ClipRadius = isCompactW ? 18.0 : (isWideW ? 26.0 : 22.0);

            if (_coverControlsPanel != null)
            {
                _coverControlsPanel.Width = side;
                _coverControlsPanel.Margin = new Thickness(0, isShortH ? 14 : 22, 0, 0);
            }
            if (_prevBtn != null && _nextBtn != null && _playPauseBtn != null && _loopBtn != null)
            {
                double outerGap = isCompactW ? 8.0 : (isWideW ? 18.0 : 14.0);
                double playGap = isCompactW ? 10.0 : (isWideW ? 22.0 : 16.0);
                _prevBtn.Margin = new Thickness(outerGap, 0, 0, 0);
                _playPauseBtn.Margin = new Thickness(playGap, 0, playGap, 0);
                _loopBtn.Margin = new Thickness(outerGap, 0, 0, 0);
            }
            if (_gapColumn != null)
            {
                _gapColumn.Width = new GridLength(isWideW ? 68 : (isCompactW ? 28 : 44));
            }
            if (_lyricsHost != null)
            {
                _lyricsHost.MaxWidth = isWideW ? 620.0 : (isCompactW ? 440.0 : 540.0);
            }
        }

        public void SetCoverFullscreen(bool fullscreen)
        {
            _isCoverFullscreen = fullscreen;
            if (fullscreen)
            {
                // Always display cover stage when entering cover-only fullscreen
                _stageGrid.Visibility = Visibility.Visible;
                _tracksView.Visibility = Visibility.Collapsed;

                _contentGrid.Margin = new Thickness(32, 32, 32, 32);
                if (_hdrActions != null) _hdrActions.Visibility = Visibility.Collapsed;
                if (_coverStageStack != null) _coverStageStack.HorizontalAlignment = HorizontalAlignment.Center;
                _gapColumn.Width = new GridLength(0);
                _lyricsColumn.Width = new GridLength(0);
                _lyricsHost.Visibility = Visibility.Collapsed;
                if (_coverControlsPanel != null) _coverControlsPanel.Visibility = Visibility.Collapsed;
                _fsExitBtn.Visibility = Visibility.Visible;
            }
            else
            {
                _contentGrid.Margin = _normalContentMargin;
                if (_hdrActions != null)
                {
                    _hdrActions.Margin = new Thickness(0, 18, _normalContentMargin.Right, 0);
                    _hdrActions.Visibility = Visibility.Visible;
                }
                if (_coverStageStack != null) _coverStageStack.HorizontalAlignment = HorizontalAlignment.Right;
                _gapColumn.Width = new GridLength(ActualWidth >= 1400 ? 68 : (ActualWidth < 980 ? 28 : 44));
                _lyricsColumn.Width = new GridLength(1, GridUnitType.Star);
                _lyricsHost.Visibility = Visibility.Visible;
                if (_coverControlsPanel != null) _coverControlsPanel.Visibility = Visibility.Visible;
                _fsExitBtn.Visibility = Visibility.Collapsed;

                _stageGrid.Visibility = _isTracksViewOpen ? Visibility.Collapsed : Visibility.Visible;
                _tracksView.Visibility = _isTracksViewOpen ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdateLayout();
            UpdateCoverSizing();
        }

        public void SetTracksViewOpen(bool open)
        {
            _isTracksViewOpen = open;
            if (!_isCoverFullscreen)
            {
                _stageGrid.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
                _tracksView.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            }
            _tracksToggleBtn.Foreground = open ? AccentPrimary : TextMuted;
            _tracksToggleBtn.Background = open ? AccentDim : Brushes.Transparent;
        }

        private DataTemplate CreateTrackRowTemplate()
        {
            DataTemplate tpl = new DataTemplate(typeof(AudioTrackItem));

            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "RowBd";
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.PaddingProperty, new Thickness(10, 8, 10, 8));
            bd.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3));
            bd.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            bd.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnTrackRowClick));
            bd.AddHandler(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(OnTrackRowRightClick));

            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory c0 = new FrameworkElementFactory(typeof(ColumnDefinition)); c0.SetValue(ColumnDefinition.WidthProperty, new GridLength(42));
            FrameworkElementFactory c1 = new FrameworkElementFactory(typeof(ColumnDefinition)); c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            FrameworkElementFactory c2 = new FrameworkElementFactory(typeof(ColumnDefinition)); c2.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            FrameworkElementFactory c3 = new FrameworkElementFactory(typeof(ColumnDefinition)); c3.SetValue(ColumnDefinition.WidthProperty, new GridLength(56));
            FrameworkElementFactory c4 = new FrameworkElementFactory(typeof(ColumnDefinition)); c4.SetValue(ColumnDefinition.WidthProperty, new GridLength(32));
            FrameworkElementFactory c5 = new FrameworkElementFactory(typeof(ColumnDefinition)); c5.SetValue(ColumnDefinition.WidthProperty, new GridLength(30));
            grid.AppendChild(c0);
            grid.AppendChild(c1);
            grid.AppendChild(c2);
            grid.AppendChild(c3);
            grid.AppendChild(c4);
            grid.AppendChild(c5);

            FrameworkElementFactory artBox = new FrameworkElementFactory(typeof(RoundedClipBorder));
            artBox.SetValue(RoundedClipBorder.ClipRadiusProperty, 6.0);
            artBox.SetValue(FrameworkElement.WidthProperty, 38.0);
            artBox.SetValue(FrameworkElement.HeightProperty, 38.0);
            artBox.SetValue(Border.BackgroundProperty, BgPanel);
            artBox.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            artBox.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            FrameworkElementFactory artGrid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory fallbackIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            fallbackIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.Music);
            fallbackIcon.SetValue(LucideIconControl.IconSizeProperty, 16.0);
            fallbackIcon.SetValue(Control.ForegroundProperty, TextMuted);
            artGrid.AppendChild(fallbackIcon);

            FrameworkElementFactory artImg = new FrameworkElementFactory(typeof(Image));
            artImg.SetBinding(Image.SourceProperty, new Binding("AlbumArt"));
            artImg.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            artGrid.AppendChild(artImg);

            artBox.AppendChild(artGrid);
            artBox.SetValue(Grid.ColumnProperty, 0);
            grid.AppendChild(artBox);

            FrameworkElementFactory textStack = new FrameworkElementFactory(typeof(StackPanel));
            textStack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            textStack.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 12, 0));

            FrameworkElementFactory titleTxt = new FrameworkElementFactory(typeof(TextBlock));
            titleTxt.Name = "TrackTitle";
            titleTxt.SetBinding(TextBlock.TextProperty, new Binding("DisplayTitle"));
            titleTxt.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            titleTxt.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            titleTxt.SetValue(TextBlock.FontSizeProperty, 14.0);
            titleTxt.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            titleTxt.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            textStack.AppendChild(titleTxt);

            FrameworkElementFactory subTxt = new FrameworkElementFactory(typeof(TextBlock));
            subTxt.SetBinding(TextBlock.TextProperty, new Binding("ArtistAlbumLine"));
            subTxt.SetValue(TextBlock.ForegroundProperty, TextMuted);
            subTxt.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            subTxt.SetValue(TextBlock.FontSizeProperty, 12.0);
            subTxt.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            subTxt.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0));
            textStack.AppendChild(subTxt);

            textStack.SetValue(Grid.ColumnProperty, 1);
            grid.AppendChild(textStack);

            FrameworkElementFactory extBd = new FrameworkElementFactory(typeof(Border));
            extBd.SetValue(Border.BackgroundProperty, BgPanel);
            extBd.SetValue(Border.BorderBrushProperty, BorderSubtle);
            extBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            extBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            extBd.SetValue(Border.PaddingProperty, new Thickness(6, 2, 6, 2));
            extBd.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            extBd.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            FrameworkElementFactory extTxt = new FrameworkElementFactory(typeof(TextBlock));
            extTxt.SetBinding(TextBlock.TextProperty, new Binding("Extension"));
            extTxt.SetValue(TextBlock.ForegroundProperty, TextMuted);
            extTxt.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            extTxt.SetValue(TextBlock.FontSizeProperty, 10.5);
            extBd.AppendChild(extTxt);
            extBd.SetValue(Grid.ColumnProperty, 2);
            grid.AppendChild(extBd);

            FrameworkElementFactory durTxt = new FrameworkElementFactory(typeof(TextBlock));
            durTxt.SetBinding(TextBlock.TextProperty, new Binding("DurationText"));
            durTxt.SetValue(TextBlock.ForegroundProperty, TextMuted);
            durTxt.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            durTxt.SetValue(TextBlock.FontSizeProperty, 12.0);
            durTxt.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            durTxt.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);
            durTxt.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            durTxt.SetValue(Grid.ColumnProperty, 3);
            grid.AppendChild(durTxt);

            FrameworkElementFactory favBtn = new FrameworkElementFactory(typeof(Button));
            favBtn.SetValue(Control.TemplateProperty, CreateFlatIconTemplate(14, WebplayerTheme.NavHoverBg));
            favBtn.SetValue(FrameworkElement.WidthProperty, 28.0);
            favBtn.SetValue(FrameworkElement.HeightProperty, 28.0);
            favBtn.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            favBtn.SetValue(Control.ForegroundProperty, TextMuted);
            favBtn.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            favBtn.SetValue(FrameworkElement.ToolTipProperty, "Toggle Favorite");
            favBtn.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnTrackFavClick));

            FrameworkElementFactory favIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            favIcon.Name = "FavStar";
            favIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.Star);
            favIcon.SetValue(LucideIconControl.IconSizeProperty, 15.0);
            favIcon.SetBinding(LucideIconControl.IsFilledProperty, new Binding("IsFavorite"));
            favBtn.AppendChild(favIcon);
            favBtn.SetValue(Grid.ColumnProperty, 4);
            grid.AppendChild(favBtn);

            FrameworkElementFactory moreBtn = new FrameworkElementFactory(typeof(Button));
            moreBtn.SetValue(Control.TemplateProperty, CreateFlatIconTemplate(14, WebplayerTheme.NavHoverBg));
            moreBtn.SetValue(FrameworkElement.WidthProperty, 28.0);
            moreBtn.SetValue(FrameworkElement.HeightProperty, 28.0);
            moreBtn.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            moreBtn.SetValue(Control.ForegroundProperty, TextMuted);
            moreBtn.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            moreBtn.SetValue(FrameworkElement.ToolTipProperty, "More actions");
            moreBtn.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnTrackMoreClick));
            FrameworkElementFactory moreIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            moreIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.MoreVertical);
            moreIcon.SetValue(LucideIconControl.IconSizeProperty, 15.0);
            moreBtn.AppendChild(moreIcon);
            moreBtn.SetValue(Grid.ColumnProperty, 5);
            grid.AppendChild(moreBtn);

            bd.AppendChild(grid);
            tpl.VisualTree = bd;

            Trigger hoverTrig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(Border.BackgroundProperty, BgPanel, "RowBd"));
            hoverTrig.Setters.Add(new Setter(Border.BorderBrushProperty, BorderSubtle, "RowBd"));
            tpl.Triggers.Add(hoverTrig);

            DataTrigger playingTrig = new DataTrigger { Binding = new Binding("IsPlaying"), Value = true };
            playingTrig.Setters.Add(new Setter(Border.BackgroundProperty, AccentDim, "RowBd"));
            playingTrig.Setters.Add(new Setter(Border.BorderBrushProperty, AccentPrimary, "RowBd"));
            playingTrig.Setters.Add(new Setter(TextBlock.ForegroundProperty, AccentPrimary, "TrackTitle"));
            tpl.Triggers.Add(playingTrig);

            DataTrigger favTrig = new DataTrigger { Binding = new Binding("IsFavorite"), Value = true };
            favTrig.Setters.Add(new Setter(Control.ForegroundProperty, AccentPrimary, "FavStar"));
            tpl.Triggers.Add(favTrig);

            return tpl;
        }

        private void OnTrackRowClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            AudioTrackItem item = fe.DataContext as AudioTrackItem;
            if (item == null) return;
            SetTracksViewOpen(false);
            if (PlayTrackRequested != null) PlayTrackRequested(item);
        }

        private void OnTrackRowRightClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            AudioTrackItem item = fe.DataContext as AudioTrackItem;
            if (item == null) return;
            e.Handled = true;
            ShowTrackContextMenu(fe, item);
        }

        private void OnTrackFavClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            AudioTrackItem item = fe.DataContext as AudioTrackItem;
            if (item != null && ToggleFavoriteRequested != null)
            {
                ToggleFavoriteRequested(item);
            }
        }

        private void OnTrackMoreClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            AudioTrackItem item = fe.DataContext as AudioTrackItem;
            if (item != null) ShowTrackContextMenu(fe, item);
        }

        private void ShowTrackContextMenu(UIElement target, AudioTrackItem item)
        {
            ContextMenu menu = new ContextMenu();

            MenuItem playMi = new MenuItem { Header = "Play" };
            playMi.Click += delegate
            {
                SetTracksViewOpen(false);
                if (PlayTrackRequested != null) PlayTrackRequested(item);
            };
            menu.Items.Add(playMi);

            MenuItem playNextMi = new MenuItem { Header = "Play Next" };
            playNextMi.Click += delegate { if (AddToQueueRequested != null) AddToQueueRequested(item, true); };
            menu.Items.Add(playNextMi);

            MenuItem addQueueMi = new MenuItem { Header = "Add to Queue" };
            addQueueMi.Click += delegate { if (AddToQueueRequested != null) AddToQueueRequested(item, false); };
            menu.Items.Add(addQueueMi);

            menu.Items.Add(new Separator());

            MenuItem favMi = new MenuItem { Header = item.IsFavorite ? "Remove from Favorites" : "Add to Favorites" };
            favMi.Click += delegate { if (ToggleFavoriteRequested != null) ToggleFavoriteRequested(item); };
            menu.Items.Add(favMi);

            MenuItem revealMi = new MenuItem { Header = "Show in Explorer" };
            revealMi.Click += delegate
            {
                try
                {
                    if (!string.IsNullOrEmpty(item.FilePath) && File.Exists(item.FilePath))
                    {
                        Process.Start("explorer.exe", "/select,\"" + item.FilePath + "\"");
                    }
                }
                catch
                {
                }
            };
            menu.Items.Add(revealMi);

            menu.PlacementTarget = target;
            menu.IsOpen = true;
        }

        public void SetBottomMargin(double bottom)
        {
            if (_contentGrid != null && !_isCoverFullscreen)
            {
                Thickness m = _contentGrid.Margin;
                _contentGrid.Margin = new Thickness(m.Left, m.Top, m.Right, bottom);
            }
        }

        public void UpdateTrackCount(int visibleCount, int totalCount)
        {
        }

        public void UpdateEmptyState(bool hasAnyTracks, string messageTitle, string messageSub)
        {
            if (_emptyTitle != null && !string.IsNullOrEmpty(messageTitle)) _emptyTitle.Text = messageTitle;
            if (_emptySub != null && !string.IsNullOrEmpty(messageSub)) _emptySub.Text = messageSub;
            if (_emptyState != null) _emptyState.Visibility = hasAnyTracks ? Visibility.Collapsed : Visibility.Visible;
            if (_trackListScroll != null) _trackListScroll.Visibility = hasAnyTracks ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateEmptyState()
        {
            bool has = _filteredTracks != null && _filteredTracks.Count > 0;
            if (_emptyState != null) _emptyState.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
            if (_trackListScroll != null) _trackListScroll.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetCurrentTrack(AudioTrackItem track)
        {
            if (_currentTrack != null)
            {
                _currentTrack.PropertyChanged -= OnCurrentTrackPropertyChanged;
            }
            _currentTrack = track;
            if (_currentTrack != null)
            {
                _currentTrack.PropertyChanged += OnCurrentTrackPropertyChanged;
            }
            RefreshStageFromCurrentTrack();
        }

        private void OnCurrentTrackPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "AlbumArt" ||
                e.PropertyName == "Title" ||
                e.PropertyName == "Artist" ||
                e.PropertyName == "Album" ||
                e.PropertyName == "DisplayTitle" ||
                e.PropertyName == "ArtistAlbumLine")
            {
                RefreshStageFromCurrentTrack();
            }
        }

        private static bool IsLosslessTrack(AudioTrackItem track)
        {
            if (track == null) return false;
            string ext = (track.Extension ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant();
            if (string.IsNullOrEmpty(ext) && !string.IsNullOrEmpty(track.FilePath))
            {
                ext = (Path.GetExtension(track.FilePath) ?? string.Empty).TrimStart('.').ToUpperInvariant();
            }
            return ext == "FLAC" || ext == "WAV" || ext == "ALAC" || ext == "AIFF" || ext == "AIF" || ext == "APE" || ext == "WV";
        }

        private void UpdateLosslessBadge(bool isPlaying)
        {
            if (_losslessBadge == null || _losslessIcon == null || _losslessText == null) return;
            bool lossless = IsLosslessTrack(_currentTrack);
            if (!lossless)
            {
                _losslessBadge.Visibility = Visibility.Collapsed;
                SetLosslessPulse(false);
                return;
            }

            string ext = (_currentTrack.Extension ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant();
            _losslessText.Text = (ext == "FLAC" || ext == "WAV") ? ext : "LOSSLESS";
            _losslessBadge.Visibility = Visibility.Visible;
            SetLosslessPulse(isPlaying);
        }

        private void SetLosslessPulse(bool active)
        {
            if (_losslessIcon == null || _isLosslessPulseActive == active) return;
            _isLosslessPulseActive = active;
            if (active)
            {
                DoubleAnimation pulse = new DoubleAnimation(1.0, 0.38, new Duration(TimeSpan.FromMilliseconds(900)))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                _losslessIcon.BeginAnimation(UIElement.OpacityProperty, pulse);
            }
            else
            {
                _losslessIcon.BeginAnimation(UIElement.OpacityProperty, null);
                _losslessIcon.Opacity = 0.78;
            }
        }

        private void RefreshStageFromCurrentTrack()
        {
            if (_seekBarInteraction != null) _seekBarInteraction.CancelDrag();

            if (_currentTrack == null)
            {
                _lastTotalMs = 0;
                _coverArtImage.Source = null;
                _coverArtImage.Visibility = Visibility.Collapsed;
                _coverFallback.Visibility = Visibility.Visible;
                _elapsedText.Text = "00:00";
                _totalText.Text = "00:00";
                _seekSlider.Value = 0;
                _playPauseIcon.Kind = LucideIcon.Play;
                UpdateLosslessBadge(false);
                ClearLyrics("No lyrics yet", "Select a track from the list icon above to start listening.");
                _loadedLyricsForPath = null;
                return;
            }

            _lastTotalMs = _currentTrack.DurationMs;
            _elapsedText.Text = "00:00";
            _totalText.Text = VideoItem.FormatTime(_lastTotalMs);
            _seekSlider.Value = 0;

            if (_currentTrack.AlbumArt != null)
            {
                _coverArtImage.Source = _currentTrack.AlbumArt;
                _coverArtImage.Visibility = Visibility.Visible;
                _coverFallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                _coverArtImage.Source = null;
                _coverArtImage.Visibility = Visibility.Collapsed;
                _coverFallback.Visibility = Visibility.Visible;
            }

            UpdateLosslessBadge(_currentTrack.IsPlaying);

            if (!string.Equals(_loadedLyricsForPath, _currentTrack.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                _loadedLyricsForPath = _currentTrack.FilePath;
                LoadLyricsForTrack(_currentTrack.FilePath);
            }
        }

        private void ClearLyrics(string emptyTitle, string emptySub)
        {
            _lyricLines.Clear();
            _lyricsStack.Children.Clear();
            _lyricsAreSynced = false;
            _activeLyricIndex = -1;
            _lyricsEmptyTitle.Text = emptyTitle;
            _lyricsEmptySub.Text = emptySub;
            _lyricsEmptyState.Visibility = Visibility.Visible;
            _lyricsScroll.Visibility = Visibility.Collapsed;
        }

        private void LoadLyricsForTrack(string audioPath)
        {
            if (string.IsNullOrEmpty(audioPath))
            {
                ClearLyrics("No lyrics found", "Place a matching .lrc or .txt file next to your song.");
                return;
            }

            string lrcPath = null;
            string txtPath = null;
            try
            {
                lrcPath = Path.ChangeExtension(audioPath, ".lrc");
                txtPath = Path.ChangeExtension(audioPath, ".txt");
            }
            catch
            {
            }

            string sourcePath = null;
            bool isLrc = false;
            if (!string.IsNullOrEmpty(lrcPath) && File.Exists(lrcPath))
            {
                sourcePath = lrcPath;
                isLrc = true;
            }
            else if (!string.IsNullOrEmpty(txtPath) && File.Exists(txtPath))
            {
                sourcePath = txtPath;
            }

            if (string.IsNullOrEmpty(sourcePath))
            {
                ClearLyrics("No lyrics found", "Place a matching .lrc or .txt file next to your song.");
                return;
            }

            string[] rawLines;
            try
            {
                rawLines = File.ReadAllLines(sourcePath);
            }
            catch
            {
                ClearLyrics("Could not load lyrics", "Unable to read the lyrics file.");
                return;
            }

            _lyricLines.Clear();
            _lyricsStack.Children.Clear();
            _lyricsAreSynced = false;
            _activeLyricIndex = -1;

            if (isLrc)
            {
                foreach (string raw in rawLines)
                {
                    Match m = LrcLineRegex.Match(raw);
                    if (!m.Success) continue;
                    string tagsBlock = m.Groups[1].Value;
                    string text = m.Groups[2].Value.Trim();
                    foreach (Match tag in LrcTagRegex.Matches(tagsBlock))
                    {
                        int min = 0;
                        int sec = 0;
                        int ms = 0;
                        int.TryParse(tag.Groups[1].Value, out min);
                        int.TryParse(tag.Groups[2].Value, out sec);
                        string frac = tag.Groups[3].Value;
                        if (!string.IsNullOrEmpty(frac))
                        {
                            int fracVal = 0;
                            int.TryParse(frac, out fracVal);
                            if (frac.Length == 1) ms = fracVal * 100;
                            else if (frac.Length == 2) ms = fracVal * 10;
                            else ms = fracVal;
                        }
                        long totalMs = (min * 60000L) + (sec * 1000L) + ms;
                        _lyricLines.Add(new LyricLine { TimeMs = totalMs, Text = text });
                    }
                }
                if (_lyricLines.Count > 0)
                {
                    _lyricLines.Sort(delegate(LyricLine a, LyricLine b) { return a.TimeMs.CompareTo(b.TimeMs); });
                    _lyricsAreSynced = true;
                }
            }

            if (!_lyricsAreSynced)
            {
                foreach (string raw in rawLines)
                {
                    _lyricLines.Add(new LyricLine { TimeMs = -1, Text = raw.TrimEnd() });
                }
            }

            if (_lyricLines.Count == 0)
            {
                ClearLyrics("Lyrics file is empty", "Add lyrics text to " + Path.GetFileName(sourcePath) + ".");
                return;
            }

            foreach (LyricLine line in _lyricLines)
            {
                TextBlock tb = new TextBlock
                {
                    Text = string.IsNullOrEmpty(line.Text) ? " " : line.Text,
                    Foreground = _lyricsAreSynced ? LyricNextBrush : LyricActiveBrush,
                    FontFamily = BodyFont,
                    FontSize = _lyricsAreSynced ? 17.5 : 19.0,
                    FontWeight = _lyricsAreSynced ? FontWeights.Normal : FontWeights.Medium,
                    LineHeight = _lyricsAreSynced ? 28 : 30,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, _lyricsAreSynced ? 14 : 10)
                };
                line.Element = tb;
                _lyricsStack.Children.Add(tb);
            }

            _lyricsEmptyState.Visibility = Visibility.Collapsed;
            _lyricsScroll.Visibility = Visibility.Visible;
            _lyricsScroll.ScrollToTop();
        }

        public void UpdatePlaybackProgress(double ratio, long elapsedMs, long totalMs, bool isPlaying)
        {
            if (totalMs > 0) _lastTotalMs = totalMs;
            if (_seekSlider != null && (_seekBarInteraction == null || !_seekBarInteraction.IsDragging))
            {
                _seekSlider.Value = Math.Max(0, Math.Min(1000, ratio * 1000.0));
                _elapsedText.Text = VideoItem.FormatTime(elapsedMs);
            }
            if (_totalText != null && totalMs > 0) _totalText.Text = VideoItem.FormatTime(totalMs);
            if (_playPauseIcon != null) _playPauseIcon.Kind = isPlaying ? LucideIcon.Pause : LucideIcon.Play;
            if (IsLosslessTrack(_currentTrack)) SetLosslessPulse(isPlaying);

            if (!_lyricsAreSynced || _lyricLines.Count == 0) return;

            int newIdx = -1;
            for (int i = 0; i < _lyricLines.Count; i++)
            {
                if (_lyricLines[i].TimeMs <= elapsedMs + 150)
                {
                    newIdx = i;
                }
                else
                {
                    break;
                }
            }

            if (newIdx == _activeLyricIndex) return;
            _activeLyricIndex = newIdx;

            for (int i = 0; i < _lyricLines.Count; i++)
            {
                TextBlock tb = _lyricLines[i].Element;
                if (tb == null) continue;

                if (i == _activeLyricIndex)
                {
                    tb.Foreground = LyricActiveBrush;
                    tb.FontWeight = FontWeights.Bold;
                    tb.FontSize = 27.0;
                    tb.LineHeight = 36.0;
                }
                else if (i < _activeLyricIndex)
                {
                    tb.Foreground = LyricPastBrush;
                    tb.FontWeight = FontWeights.SemiBold;
                    tb.FontSize = 19.5;
                    tb.LineHeight = 29.0;
                }
                else
                {
                    tb.Foreground = LyricNextBrush;
                    tb.FontWeight = FontWeights.Normal;
                    tb.FontSize = 17.0;
                    tb.LineHeight = 27.0;
                }
            }

            if (_activeLyricIndex >= 0 && _activeLyricIndex < _lyricLines.Count)
            {
                TextBlock cur = _lyricLines[_activeLyricIndex].Element;
                if (cur != null && _lyricsScroll.Visibility == Visibility.Visible)
                {
                    try
                    {
                        Point pt = cur.TransformToAncestor(_lyricsStack).Transform(new Point(0, 0));
                        double targetOffset = Math.Max(0, pt.Y - (_lyricsScroll.ViewportHeight * 0.35));
                        _lyricsScroll.ScrollToVerticalOffset(targetOffset);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public void SyncVolumeAndMute(int volume, bool muted)
        {
        }

        public void SyncPlaybackModes(bool shuffle, LoopMode loop, float rate)
        {
            if (_shuffleBtn != null)
            {
                _shuffleBtn.Foreground = shuffle ? AccentPrimary : TextMuted;
                _shuffleBtn.ToolTip = shuffle ? "Shuffle: ON" : "Shuffle: OFF";
            }
            if (_loopIcon != null) _loopIcon.Kind = loop == LoopMode.One ? LucideIcon.Repeat1 : LucideIcon.Repeat;
            if (_loopBtn != null)
            {
                _loopBtn.Foreground = loop != LoopMode.Off ? AccentPrimary : TextMuted;
                _loopBtn.ToolTip = loop == LoopMode.One ? "Loop: One" : (loop == LoopMode.All ? "Loop: All" : "Loop: Off");
            }
        }

        private static Button CreateTransportIconButton(LucideIcon icon, double iconSize, double btnSize, Brush fg, string tip)
        {
            return new Button
            {
                Content = new LucideIconControl(icon, iconSize),
                Template = CreateFlatIconTemplate(btnSize / 2.0, WebplayerTheme.NavHoverBg),
                Width = btnSize,
                Height = btnSize,
                Background = Brushes.Transparent,
                Foreground = fg,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tip
            };
        }

        internal static ControlTemplate CreateFlatIconTemplate(double cornerRadius, Brush hoverBrush)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "FlatBd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBrush, "FlatBd"));
            tpl.Triggers.Add(hover);

            return tpl;
        }
    }

    public sealed class MusicMiniBar : Border
    {
        private static readonly Brush AccentPrimary = WebplayerTheme.Accent;
        private static readonly Brush AccentText = WebplayerTheme.AccentText;
        private static readonly Brush TextPrimary = WebplayerTheme.Text;
        private static readonly Brush TextMuted = WebplayerTheme.Muted;

        private readonly Image _artImage;
        private readonly LucideIconControl _artFallback;
        private readonly TextBlock _titleText;
        private readonly TextBlock _artistText;
        private readonly LucideIconControl _playPauseIcon;
        private readonly Border _progressFill;
        private readonly Grid _progressTrack;
        private AudioTrackItem _track;

        public event Action OpenMusicRequested;
        public event Action TogglePlayPauseRequested;
        public event Action PrevRequested;
        public event Action NextRequested;
        public event Action CloseRequested;
        public event Action<double> SeekRequested;

        public MusicMiniBar()
        {
            Height = 64;
            VerticalAlignment = VerticalAlignment.Bottom;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            Margin = new Thickness(104, 0, 24, 16);
            Background = WebplayerTheme.DropdownBg;
            BorderBrush = WebplayerTheme.Border;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(14);
            Visibility = Visibility.Collapsed;
            ClipToBounds = true;

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _progressTrack = new Grid
            {
                Background = WebplayerTheme.FreezeA(50, 255, 255, 255),
                Cursor = Cursors.Hand
            };
            _progressFill = new Border
            {
                Background = AccentPrimary,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            _progressTrack.Children.Add(_progressFill);
            _progressTrack.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                double w = _progressTrack.ActualWidth;
                if (w > 0 && SeekRequested != null)
                {
                    double ratio = Math.Max(0.0, Math.Min(1.0, e.GetPosition(_progressTrack).X / w));
                    SeekRequested(ratio);
                }
            };
            Grid.SetRow(_progressTrack, 0);
            root.Children.Add(_progressTrack);

            Grid bar = new Grid { Margin = new Thickness(12, 0, 12, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left clickable track info -> opens Music page
            StackPanel infoBtn = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            infoBtn.MouseLeftButtonUp += delegate { if (OpenMusicRequested != null) OpenMusicRequested(); };

            RoundedClipBorder artBox = new RoundedClipBorder
            {
                ClipRadius = 7,
                Width = 40,
                Height = 40,
                Background = WebplayerTheme.Surface,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid artGrid = new Grid();
            _artFallback = new LucideIconControl(LucideIcon.Music, 16) { Foreground = AccentPrimary };
            _artImage = new Image { Stretch = Stretch.UniformToFill };
            artGrid.Children.Add(_artFallback);
            artGrid.Children.Add(_artImage);
            artBox.Child = artGrid;
            infoBtn.Children.Add(artBox);

            StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock
            {
                Text = "Playing...",
                Foreground = TextPrimary,
                FontFamily = WebplayerTheme.BodyFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _artistText = new TextBlock
            {
                Text = "Flux Music",
                Foreground = TextMuted,
                FontFamily = WebplayerTheme.BodyFont,
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            texts.Children.Add(_titleText);
            texts.Children.Add(_artistText);
            infoBtn.Children.Add(texts);
            Grid.SetColumn(infoBtn, 0);
            bar.Children.Add(infoBtn);

            // Right controls
            StackPanel controls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button prev = MakeMiniBtn(LucideIcon.SkipBack, 16, 32, TextPrimary, "Previous (P)");
            prev.Click += delegate { if (PrevRequested != null) PrevRequested(); };

            _playPauseIcon = new LucideIconControl(LucideIcon.Pause, 16, true);
            Button playPause = new Button
            {
                Content = _playPauseIcon,
                Template = MusicPlayerView.CreateFlatIconTemplate(17, WebplayerTheme.Freeze(245, 178, 79)),
                Width = 34,
                Height = 34,
                Background = AccentPrimary,
                Foreground = AccentText,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(6, 0, 6, 0),
                ToolTip = "Play / Pause (Space)"
            };
            playPause.Click += delegate { if (TogglePlayPauseRequested != null) TogglePlayPauseRequested(); };

            Button next = MakeMiniBtn(LucideIcon.SkipForward, 16, 32, TextPrimary, "Next (N)");
            next.Click += delegate { if (NextRequested != null) NextRequested(); };

            Button close = MakeMiniBtn(LucideIcon.X, 15, 30, TextMuted, "Stop music");
            close.Margin = new Thickness(8, 0, 0, 0);
            close.Click += delegate { if (CloseRequested != null) CloseRequested(); };

            controls.Children.Add(prev);
            controls.Children.Add(playPause);
            controls.Children.Add(next);
            controls.Children.Add(close);
            Grid.SetColumn(controls, 1);
            bar.Children.Add(controls);

            Grid.SetRow(bar, 1);
            root.Children.Add(bar);
            Child = root;
        }

        private static Button MakeMiniBtn(LucideIcon icon, double iconSize, double btnSize, Brush fg, string tip)
        {
            return new Button
            {
                Content = new LucideIconControl(icon, iconSize),
                Template = MusicPlayerView.CreateFlatIconTemplate(btnSize / 2.0, WebplayerTheme.NavHoverBg),
                Width = btnSize,
                Height = btnSize,
                Background = Brushes.Transparent,
                Foreground = fg,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = tip
            };
        }

        public void ApplyResponsiveMargins(double left, double right)
        {
            Margin = new Thickness(left, 0, right, 16);
        }

        public void SetTrack(AudioTrackItem track)
        {
            if (_track != null) _track.PropertyChanged -= OnTrackChanged;
            _track = track;
            if (_track != null) _track.PropertyChanged += OnTrackChanged;
            RefreshInfo();
        }

        private void OnTrackChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "AlbumArt" || e.PropertyName == "DisplayTitle" || e.PropertyName == "Artist" || e.PropertyName == "Title")
            {
                RefreshInfo();
            }
        }

        private void RefreshInfo()
        {
            if (_track == null) return;
            _titleText.Text = _track.DisplayTitle;
            _artistText.Text = _track.DisplayArtist;
            if (_track.AlbumArt != null)
            {
                _artImage.Source = _track.AlbumArt;
                _artImage.Visibility = Visibility.Visible;
                _artFallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                _artImage.Source = null;
                _artImage.Visibility = Visibility.Collapsed;
                _artFallback.Visibility = Visibility.Visible;
            }
        }

        public void UpdateProgress(double ratio, bool isPlaying)
        {
            _playPauseIcon.Kind = isPlaying ? LucideIcon.Pause : LucideIcon.Play;
            double w = _progressTrack.ActualWidth;
            if (w > 0)
            {
                _progressFill.Width = Math.Max(0.0, Math.Min(w, w * Math.Max(0.0, Math.Min(1.0, ratio))));
            }
        }
    }
}
