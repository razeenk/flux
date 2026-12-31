using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.VisualBasic.FileIO;

namespace VeloPlayer
{
    public sealed class MainWindow : Window
    {
        // Theme brushes (exact webplayer tokens.css)
        private static readonly Brush BgDeep = WebplayerTheme.Bg;
        private static readonly Brush BgPanel = WebplayerTheme.Surface;
        private static readonly Brush BgCard = WebplayerTheme.Surface;
        private static readonly Brush BgCardHover = WebplayerTheme.SurfaceHover;
        private static readonly Brush BgActive = WebplayerTheme.SurfaceActive;
        private static readonly Brush BorderSubtle = WebplayerTheme.Border;
        private static readonly Brush AccentPrimary = WebplayerTheme.Accent;
        private static readonly Brush AccentText = WebplayerTheme.AccentText;
        private static readonly Brush AccentCyan = WebplayerTheme.Accent;
        private static readonly Brush TallyBrush = WebplayerTheme.Tally;
        private static readonly Brush DangerBrush = WebplayerTheme.DangerRed;
        private static readonly Brush TextPrimary = WebplayerTheme.Text;
        private static readonly Brush TextMuted = WebplayerTheme.Muted;
        private static readonly FontFamily BodyFont = WebplayerTheme.BodyFont;
        private static readonly FontFamily MonoFont = WebplayerTheme.MonoFont;
        private static readonly FontFamily DisplayFont = WebplayerTheme.DisplayFont;

        private readonly AppSettings _settings;
        private readonly object _vlcInitLock = new object();
        private LibVlcInstance _mainVlc;
        private LibVlcPlayer _mainPlayer;
        private volatile bool _vlcInitStarted;
        private int _scanGeneration;
        private readonly ThumbnailService _thumbService;
        private readonly MusicMetadataService _musicMetaService;
        private readonly TmdbService _tmdbService;
        private HoverPlaybackController _hoverController;
        private SeekPreviewController _seekPreviewController;
        private HudOverlayWindow _hudWindow;
        private PopOutPipWindow _popOutWindow;
        private readonly DispatcherTimer _playbackTimer;
        private readonly DispatcherTimer _fsWatchDebounce;
        private readonly DispatcherTimer _mouseHold2xTimer;
        private readonly DispatcherTimer _fsIdleTimer;
        private readonly Random _rng = new Random();

        private readonly ObservableCollection<VideoItem> _allVideos = new ObservableCollection<VideoItem>();
        private readonly ObservableCollection<VideoItem> _filteredVideos = new ObservableCollection<VideoItem>();
        private readonly ObservableCollection<VideoItem> _libraryFolderVideos = new ObservableCollection<VideoItem>();
        private readonly ObservableCollection<LibraryFolderItem> _libraryFolderSubfolders = new ObservableCollection<LibraryFolderItem>();
        private readonly Dictionary<string, VideoItem> _videoCache = new Dictionary<string, VideoItem>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _thumbEnqueuedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly ObservableCollection<QueueEntry> _queueEntries = new ObservableCollection<QueueEntry>();
        private readonly ObservableCollection<AudioTrackItem> _allAudioTracks = new ObservableCollection<AudioTrackItem>();
        private readonly ObservableCollection<AudioTrackItem> _filteredAudioTracks = new ObservableCollection<AudioTrackItem>();
        private readonly Dictionary<string, AudioTrackItem> _audioTrackCache = new Dictionary<string, AudioTrackItem>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _audioMetaEnqueuedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly ObservableCollection<AudioQueueEntry> _audioQueueEntries = new ObservableCollection<AudioQueueEntry>();
        private readonly List<FileSystemWatcher> _musicWatchers = new List<FileSystemWatcher>();
        private int _audioScanGeneration;
        private int _audioWatcherGeneration;
        private bool _musicInitialized;
        private bool _isMusicPageOpen;
        private bool _isMusicFullscreen;
        private bool _isAudioMediaActive;
        private AudioQueueEntry _currentAudioEntry;
        private AudioTrackItem _currentAudioTrack;
        private float _audioPlaybackRate = 1.0f;
        private DateTime _ignoreAudioEndedUntilUtc = DateTime.MinValue;
        private readonly CardLayoutMetrics _cardMetrics = new CardLayoutMetrics();

        private System.Windows.Forms.Panel _videoPanel;
        private readonly List<FileSystemWatcher> _folderWatchers = new List<FileSystemWatcher>();

        // UI Elements
        private Grid _rootGrid;
        private Border _landingOverlay;

        // Home Page (webplayer HomePage.tsx)
        private Grid _homeView;
        private Border _homeHeader;
        private Border _navHoverZone;
        private StackPanel _floatingNavWrapper;
        private Border _floatingBackPill;
        private Button _railBackBtn;
        private Border _floatingNavRail;
        private TranslateTransform _floatingRailTransform;
        private bool? _isRailExpanded;
        private Button _railHomeBtn;
        private Button _railMusicBtn;
        private Button _railFavBtn;
        private Button _railLibraryBtn;
        private Button _railSettingsBtn;
        private Grid _homeMainArea;
        private MusicPlayerView _musicPage;
        private MusicMiniBar _musicMiniBar;
        private Grid _libraryPage;
        private Grid _tmdbBackdropGrid;
        private Image _tmdbBackdropImage;
        private ScrollViewer _libraryPageScroll;
        private StackPanel _libraryContentStack;
        private bool _isLibraryPageOpen;
        private string _currentLibraryFolder;
        private string _currentLibraryRoot;
        private bool _isSeriesPageActive;
        private int _activeSeriesSeason = 1;
        private string _lastSeriesFolderPath;
        private bool _showFavoritesOnly;
        private string _activeSourceFilter;

        private TextBlock _folderCountText;
        private ScrollViewer _libraryScroll;
        private ItemsControl _libraryItems;
        private Border _homeEmptyState;
        private TextBlock _homeEmptyTitle;
        private TextBlock _homeEmptySub;
        private Button _homeEmptyBtn;

        // Player Page (webplayer PlayerPage.tsx + VideoPlayer.tsx + UpNextSidebar.tsx)
        private Grid _playerView;
        private ColumnDefinition _upNextColumn;
        private Grid _watchLeftGrid;
        private Border _theaterFrame;
        private Grid _theaterInnerGrid;
        private WindowsFormsHost _theaterHost;
        private Border _theaterControlsDock;
        private Border _watchMetaBar;
        private TextBlock _watchTitleText;
        private TextBlock _watchMetaSubText;
        private DockPanel _fsTitleRow;
        private TextBlock _nowPlayingTitle;
        private TextBlock _timeElapsedText;
        private TextBlock _timeTotalText;
        private Slider _seekSlider;
        private SeekBarInteraction _seekBarInteraction;
        private Grid _seekContainer;
        private Popup _seekPreviewPopup;
        private Image _seekPreviewImage;
        private TextBlock _seekPreviewTime;
        private Button _playPauseBtn;
        private LucideIconControl _playPauseIcon;
        private Button _muteBtn;
        private LucideIconControl _muteIcon;
        private Slider _volumeSlider;
        private Slider _speedSlider;
        private TextBlock _speedLabel;
        private Button _audioTrackBtn;
        private Button _subTrackBtn;
        private Button _playerLoopBtn;
        private LucideIconControl _playerLoopIcon;
        private Button _playerShuffleBtn;
        private Button _playlistToggleBtn;
        private Border _theater2xBadge;
        private Button _fullscreenBtn;
        private LucideIconControl _fullscreenIcon;
        private FullscreenControlsOverlayWindow _fsControlsWindow;
        private static readonly SolidColorBrush YtBgWatch = WebplayerTheme.Freeze(15, 15, 15);
        private static readonly SolidColorBrush YtBgCard = WebplayerTheme.Freeze(24, 24, 24);
        private static readonly SolidColorBrush YtBgChip = WebplayerTheme.Freeze(39, 39, 39);

        private Border _upNextSidebar;
        private ListBox _queueListBox;
        private TextBlock _queueHeaderCount;
        private Button _shuffleBtn;
        private Button _loopBtn;
        private LucideIconControl _loopIcon;

        // Settings, Properties & TMDB Modals
        private Border _settingsOverlay;
        private TextBox _tmdbApiKeyBox;
        private StackPanel _settingsSourcesList;
        private StackPanel _settingsMusicSourcesList;
        private Button _hotkey2xBtn;
        private CheckBox _autoHideNavChk;
        private CheckBox _inAppPipChk;
        private CheckBox _showTmdbEpChk;
        private Border _propertiesOverlay;
        private TextBlock _propTitleText;
        private TextBlock _propDetailsText;
        private Border _tmdbSyncOverlay;
        private TextBox _tmdbSearchBox;
        private TextBlock _tmdbStatusText;
        private WrapPanel _tmdbResultsGrid;
        private LibraryFolderItem _tmdbTargetFolder;
        private Border _assignEpOverlay;
        private TextBox _assignSeasonBox;
        private TextBox _assignEpBox;
        private VideoItem _assignTargetVideo;
        private int _assignMaxSeasons;
        private Border _deleteConfirmOverlay;
        private TextBlock _deleteConfirmTitle;
        private TextBlock _deleteConfirmMessage;
        private TextBlock _deleteConfirmSubtext;
        private Button _deleteConfirmActionBtn;
        private string _pendingDeletePath;
        private bool _pendingDeletePermanent;

        // In-App PiP Floating Card (optional via Settings)
        private Border _inAppPipCard;
        private WindowsFormsHost _inAppPipHost;
        private TranslateTransform _inAppPipTransform;
        private PipControlsOverlayWindow _inAppPipOverlay;

        // Playback & state
        private PlayerViewMode _viewMode = PlayerViewMode.Library;
        private bool _inAppPipEnabled;
        private QueueEntry _currentQueueEntry;
        private string _currentPlayingPath;
        private bool _hasActiveMedia;
        private double _pendingSeekTargetRatio = -1.0;
        private long _pendingSeekTargetMs = -1;
        private DateTime _pendingSeekUntilUtc = DateTime.MinValue;
        private double _deferredSeekRatio = -1.0;
        private bool _isFullscreen;
        private bool _fsPlaylistOpen;
        private bool _fsCursorHidden;
        private NativeMethods.POINT _lastFsCursorPt;
        private bool _hasLastFsCursorPt;
        private WindowState _preFsWindowState;
        private WindowStyle _preFsWindowStyle;
        private ResizeMode _preFsResizeMode;
        private double _preFsLeft;
        private double _preFsTop;
        private double _preFsWidth;
        private double _preFsHeight;
        private bool _startupWorkStarted;
        private bool _capturing2xKey;

        // 2x Hold state
        private bool _is2xHeld;
        private bool _isMouse2xHeld;
        private float _rateBefore2x = 1.0f;
        private DateTime _videoMouseDownTime;
        private bool _videoMouseDown;

        public MainWindow(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            _inAppPipEnabled = _settings.InAppPip;

            Title = "Flux Player";
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;

            Rect workArea = SystemParameters.WorkArea;
            MinWidth = Math.Min(920, Math.Max(480, workArea.Width - 20));
            MinHeight = Math.Min(600, Math.Max(360, workArea.Height - 20));
            Width = Math.Min(1280, Math.Max(MinWidth, workArea.Width - 24));
            Height = Math.Min(800, Math.Max(MinHeight, workArea.Height - 24));
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2.0);
            Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2.0);

            Background = BgDeep;
            Foreground = TextPrimary;
            FontFamily = BodyFont;
            if (WebplayerTheme.AppWindowIcon != null) Icon = WebplayerTheme.AppWindowIcon;

            SourceInitialized += delegate
            {
                EnableDarkTitleBar();
                ClampWindowToWorkArea();
            };

            _thumbService = new ThumbnailService(Dispatcher);
            _musicMetaService = new MusicMetadataService(Dispatcher);
            _tmdbService = new TmdbService(Dispatcher);

            BuildUi();

            Loaded += delegate
            {
                UpdateResponsiveCardLayout();
                if (_settings.Sources.Count == 0)
                {
                    UpdateEmptyState();
                }
                else if (_folderCountText != null)
                {
                    _folderCountText.Text = "Loading library...";
                }
            };

            ContentRendered += delegate
            {
                if (_startupWorkStarted) return;
                _startupWorkStarted = true;
                StartBackgroundVlcInit();
                if (_settings.Sources.Count > 0)
                {
                    SetupFolderWatchers();
                    RefreshFolderContents();
                }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isClosingApp) return;
                    EnsureHoverController();
                    EnsureHudWindow();
                    EnsurePlayerViewBuilt();
                }), DispatcherPriority.Background);
            };

            _playbackTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            _playbackTimer.Interval = TimeSpan.FromMilliseconds(80);
            _playbackTimer.Tick += OnPlaybackTick;
            _playbackTimer.Start();

            _fsWatchDebounce = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            _fsWatchDebounce.Interval = TimeSpan.FromMilliseconds(350);
            _fsWatchDebounce.Tick += delegate
            {
                _fsWatchDebounce.Stop();
                if (_settings.Sources.Count > 0)
                {
                    RefreshFolderContents();
                }
            };

            _mouseHold2xTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            _mouseHold2xTimer.Interval = TimeSpan.FromMilliseconds(220);
            _mouseHold2xTimer.Tick += delegate
            {
                _mouseHold2xTimer.Stop();
                if (_videoMouseDown && _hasActiveMedia)
                {
                    _isMouse2xHeld = true;
                    Activate2xHold();
                }
            };

            _fsIdleTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher);
            _fsIdleTimer.Interval = TimeSpan.FromMilliseconds(2500);
            _fsIdleTimer.Tick += OnFullscreenIdleTick;

            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewKeyUp += OnWindowPreviewKeyUp;
            Deactivated += delegate { Release2xHold(); SetFsCursorHidden(false); };
            LostKeyboardFocus += delegate { Release2xHold(); };
            LocationChanged += delegate { SyncHudPosition(); SyncFsControlsPosition(); };
            SizeChanged += delegate { SyncHudPosition(); ClampInAppPipPosition(); UpdateResponsiveCardLayout(); SyncFsControlsPosition(); };
            StateChanged += delegate { SyncHudPosition(); SyncFsControlsPosition(); };
            Closing += OnWindowClosing;
        }

        private void StartBackgroundVlcInit()
        {
            if (_vlcInitStarted || _mainPlayer != null) return;
            _vlcInitStarted = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!_isClosingApp)
                    {
                        EnsureMainVlcReady();
                    }
                }
                catch
                {
                }
            });
        }

        private void EnsureMainVlcReady()
        {
            if (_mainPlayer != null) return;
            lock (_vlcInitLock)
            {
                if (_mainPlayer != null) return;
                LibVlcInstance vlc = new LibVlcInstance("--no-video-title-show", "--quiet", "--no-osd", "--ignore-config");
                LibVlcPlayer player = new LibVlcPlayer(vlc);
                player.Volume = _settings.Volume;
                player.Muted = _settings.Muted;
                _mainVlc = vlc;
                _mainPlayer = player;
            }

            if (Dispatcher.CheckAccess())
            {
                if (!_isClosingApp && _videoPanel != null && _videoPanel.IsHandleCreated)
                {
                    _mainPlayer.SetHwnd(_videoPanel.Handle);
                }
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!_isClosingApp && _mainPlayer != null && _videoPanel != null && _videoPanel.IsHandleCreated)
                    {
                        _mainPlayer.SetHwnd(_videoPanel.Handle);
                    }
                }));
            }
        }

        private static Brush CreateBrush(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = 1;
                if (NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
                {
                    NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref dark, sizeof(int));
                }
            }
            catch
            {
            }
        }

        private void ClampWindowToWorkArea()
        {
            if (_isFullscreen || WindowState != WindowState.Normal) return;
            Rect workArea = SystemParameters.WorkArea;
            if (Width > workArea.Width) Width = workArea.Width;
            if (Height > workArea.Height) Height = workArea.Height;
            if (Left < workArea.Left) Left = workArea.Left;
            if (Top < workArea.Top) Top = workArea.Top;
            if (Left + Width > workArea.Right) Left = Math.Max(workArea.Left, workArea.Right - Width);
            if (Top + Height > workArea.Bottom) Top = Math.Max(workArea.Top, workArea.Bottom - Height);
        }

        private void BuildUi()
        {
            _rootGrid = new Grid { Background = BgDeep };

            BuildHomeView();
            _rootGrid.Children.Add(_homeView);

            if (_settings.Sources.Count == 0)
            {
                EnsureLandingOverlayBuilt();
            }

            Content = _rootGrid;
            ApplyAutoHideNavSetting();
            SwitchViewMode(PlayerViewMode.Library);
        }

        private void EnsureHudWindow()
        {
            if (_hudWindow == null) _hudWindow = new HudOverlayWindow();
        }

        private void ShowToast(string message)
        {
            EnsureHudWindow();
            _hudWindow.ShowToast(message);
        }

        private void ShowSeekIndicator(int deltaSeconds)
        {
            EnsureHudWindow();
            SyncHudPosition();
            _hudWindow.ShowSeekIndicator(deltaSeconds);
        }

        private void ShowPlayPauseIndicator(bool isPlaying)
        {
            EnsureHudWindow();
            SyncHudPosition();
            _hudWindow.ShowPlayPauseIndicator(isPlaying);
        }

        private void EnsureHoverController()
        {
            if (_hoverController == null) _hoverController = new HoverPlaybackController(Dispatcher);
        }

        private void EnsureSeekPreviewController()
        {
            if (_seekPreviewController == null) _seekPreviewController = new SeekPreviewController(Dispatcher);
        }

        private void EnsurePopOutWindow()
        {
            if (_popOutWindow != null) return;
            _popOutWindow = new PopOutPipWindow();
            WirePopOutWindow();
        }

        private void EnsureVideoPanel()
        {
            if (_videoPanel != null) return;
            _videoPanel = new System.Windows.Forms.Panel
            {
                BackColor = System.Drawing.Color.Black,
                Dock = System.Windows.Forms.DockStyle.Fill
            };
            _videoPanel.MouseDown += OnVideoPanelMouseDown;
            _videoPanel.MouseUp += OnVideoPanelMouseUp;
            _videoPanel.MouseMove += OnVideoPanelMouseMove;
            _videoPanel.DoubleClick += OnVideoPanelDoubleClick;
        }

        private void EnsurePlayerViewBuilt()
        {
            if (_playerView != null) return;
            EnsureSeekPreviewController();
            EnsureVideoPanel();
            EnsureFullscreenControlsWindow();
            BuildPlayerView();
            int insertIdx = Math.Min(1, _rootGrid.Children.Count);
            _rootGrid.Children.Insert(insertIdx, _playerView);
            _theaterHost.Child = _videoPanel;
            if (_mainPlayer != null && _videoPanel.IsHandleCreated)
            {
                _mainPlayer.SetHwnd(_videoPanel.Handle);
            }
        }

        private void EnsureInAppPipBuilt()
        {
            if (_inAppPipCard != null) return;
            BuildInAppPipCard();
            int insertIdx = Math.Min(_playerView != null ? 2 : 1, _rootGrid.Children.Count);
            _rootGrid.Children.Insert(insertIdx, _inAppPipCard);
        }

        private void EnsureLibraryPageBuilt()
        {
            if (_libraryPage != null) return;
            BuildLibraryPage();
            int idx = _homeView.Children.IndexOf(_homeMainArea);
            _homeView.Children.Insert(idx >= 0 ? idx + 1 : _homeView.Children.Count, _libraryPage);
        }

        private void EnsureLandingOverlayBuilt()
        {
            if (_landingOverlay != null) return;
            BuildLandingOverlay();
            _rootGrid.Children.Add(_landingOverlay);
        }

        private void BuildLandingOverlay()
        {
            _landingOverlay = new Border
            {
                Background = BgDeep,
                Padding = new Thickness(32),
                Visibility = Visibility.Collapsed
            };

            StackPanel center = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 480
            };

            StackPanel brandRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 28) // 1.25rem gap + 0.5rem margin-bottom
            };
            if (WebplayerTheme.AppLogoImage != null)
            {
                Image logoImg = new Image
                {
                    Source = WebplayerTheme.AppLogoImage,
                    Width = 54,
                    Height = 54,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
                brandRow.Children.Add(logoImg);
            }
            TextBlock logoText = new TextBlock
            {
                Text = "FLUX PLAYER",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 32, // 2rem
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            brandRow.Children.Add(logoText);

            TextBlock headline = new TextBlock
            {
                Text = "Your personal screening room",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 28, // 1.75rem
                FontWeight = FontWeights.SemiBold,
                LineHeight = 33.6, // 1.2
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };
            TextBlock sub = new TextBlock
            {
                Text = "Browse and play videos directly from any folder on your device.",
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 16, // 1rem
                LineHeight = 25.6, // 1.6
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 28), // 1.25rem gap + 0.5rem pickBtn top
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Button pickBtn = CreateAccentButton("Choose a folder", "Choose a folder containing videos");
            pickBtn.FontFamily = BodyFont;
            pickBtn.Padding = new Thickness(32, 12, 32, 12); // 0.75rem 2rem
            pickBtn.FontSize = 16; // 1rem
            pickBtn.FontWeight = FontWeights.SemiBold;
            pickBtn.HorizontalAlignment = HorizontalAlignment.Center;
            pickBtn.Click += delegate { PromptAddFolder(); };

            StackPanel privacyRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 36, 0, 0) // 1.25rem gap + 1rem margin-top
            };
            privacyRow.Children.Add(new TextBlock
            {
                Text = "●",
                Foreground = TallyBrush,
                FontSize = 8, // 0.5rem
                Margin = new Thickness(0, 0, 6.4, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            privacyRow.Children.Add(new TextBlock
            {
                Text = "Nothing here is uploaded — your files never leave this device.",
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 12.8, // 0.8rem
                VerticalAlignment = VerticalAlignment.Center
            });

            center.Children.Add(brandRow);
            center.Children.Add(headline);
            center.Children.Add(sub);
            center.Children.Add(pickBtn);
            center.Children.Add(privacyRow);
            _landingOverlay.Child = center;
        }

        private void BuildHomeView()
        {
            _homeView = new Grid { Background = BgDeep };

            // Main content grid (Home & Favorites) — .main padding: 1.5rem 1.5rem 1.5rem 6rem
            _homeMainArea = new Grid();

            _folderCountText = new TextBlock
            {
                Text = "0 videos",
                Foreground = TextMuted,
                FontFamily = MonoFont,
                FontSize = 12.8, // 0.8rem
                Margin = new Thickness(8, 0, 8, 16)
            };

            _libraryScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(88, 96, 16, 24)
            };
            _libraryItems = new ItemsControl
            {
                ItemsSource = _filteredVideos,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsPanel = CreateWrapItemsPanel(),
                ItemTemplate = CreateVideoCardTemplate()
            };
            _libraryItems.SizeChanged += delegate { UpdateResponsiveCardLayout(); };
            _libraryScroll.SizeChanged += delegate { UpdateResponsiveCardLayout(); };

            StackPanel homeScrollStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            homeScrollStack.Children.Add(_folderCountText);
            homeScrollStack.Children.Add(_libraryItems);
            _libraryScroll.Content = homeScrollStack;
            _homeMainArea.Children.Add(_libraryScroll);

            // Clean empty state inside Home (exact .empty / .emptyTitle / .emptySub / .emptyBtn)
            _homeEmptyState = new Border
            {
                Background = BgDeep,
                Visibility = Visibility.Collapsed
            };
            StackPanel emptyStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 360
            };
            _homeEmptyTitle = new TextBlock
            {
                Text = "No playable videos found",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 20, // 1.25rem
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
            _homeEmptySub = new TextBlock
            {
                Text = "This folder has no supported videos (.mp4, .mkv).",
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 14, // 0.875rem
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 12, 0, 20), // gap: 0.75rem + 0.5rem
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _homeEmptyBtn = CreateNavButton("Pick a different folder", "Choose another folder");
            _homeEmptyBtn.Background = BgPanel;
            _homeEmptyBtn.FontFamily = BodyFont;
            _homeEmptyBtn.Padding = new Thickness(24, 9.6, 24, 9.6); // 0.6rem 1.5rem
            _homeEmptyBtn.FontSize = 14; // 0.875rem
            _homeEmptyBtn.HorizontalAlignment = HorizontalAlignment.Center;
            _homeEmptyBtn.Click += delegate
            {
                if (_showFavoritesOnly)
                {
                    _showFavoritesOnly = false;
                    ApplyFilterAndSort();
                    UpdateHeaderModeStyles();
                }
                else
                {
                    PromptAddFolder();
                }
            };
            emptyStack.Children.Add(_homeEmptyTitle);
            emptyStack.Children.Add(_homeEmptySub);
            emptyStack.Children.Add(_homeEmptyBtn);
            _homeEmptyState.Child = emptyStack;
            _homeMainArea.Children.Add(_homeEmptyState);

            _homeView.Children.Add(_homeMainArea);

            // Exact webplayer HomePage.module.css .header: sticky transparent overlay at top: 0, pointer-events: none
            _homeHeader = new Border
            {
                Background = null,
                Padding = new Thickness(96, 16, 24, 16),
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            DockPanel hdrDock = new DockPanel();
            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (WebplayerTheme.AppLogoImage != null)
            {
                Image logoImg = new Image
                {
                    Source = WebplayerTheme.AppLogoImage,
                    Width = 40,
                    Height = 40,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 0, 4, 0), // gap: 0.25rem
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
                brand.Children.Add(logoImg);
            }
            TextBlock brandTitle = new TextBlock
            {
                Text = "FLUX",
                Foreground = AccentPrimary,
                FontFamily = DisplayFont,
                FontSize = 20, // 1.25rem
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 2, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            brand.Children.Add(brandTitle);
            DockPanel.SetDock(brand, Dock.Left);
            hdrDock.Children.Add(brand);

            _homeHeader.Child = hdrDock;
            _homeView.Children.Add(_homeHeader);

            // Auto-hide left hover zone (active when AutoHideNav = true; width 4rem = 64px)
            _navHoverZone = new Border
            {
                Width = 84,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            };
            _navHoverZone.MouseEnter += delegate { SetFloatingRailExpanded(true); };
            _navHoverZone.MouseLeave += delegate
            {
                if (_settings.AutoHideNav && !_floatingNavWrapper.IsMouseOver)
                {
                    SetFloatingRailExpanded(false);
                }
            };
            _homeView.Children.Add(_navHoverZone);

            // Floating Vertical Left Navigation Wrapper (left: 1.5rem = 24px, gap: 1rem = 16px)
            _floatingRailTransform = new TranslateTransform(0, 0);
            _floatingNavWrapper = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24, 0, 0, 0),
                RenderTransform = _floatingRailTransform
            };
            _floatingNavWrapper.MouseEnter += delegate
            {
                if (_settings.AutoHideNav) SetFloatingRailExpanded(true);
            };
            _floatingNavWrapper.MouseLeave += delegate
            {
                if (_settings.AutoHideNav && !_navHoverZone.IsMouseOver)
                {
                    SetFloatingRailExpanded(false);
                }
            };

            _railBackBtn = CreateRailIconButton(LucideIcon.ArrowLeft, "Back");
            _railBackBtn.Click += delegate { NavigateLibraryBack(); };
            _floatingBackPill = new Border
            {
                Width = 60, // 3.75rem
                Height = 60,
                CornerRadius = new CornerRadius(30),
                Background = WebplayerTheme.NavGlass,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16), // 1rem
                Visibility = Visibility.Collapsed,
                Child = _railBackBtn
            };

            _floatingNavRail = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = WebplayerTheme.NavGlass,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(32), // 2rem
                Padding = new Thickness(8, 16, 8, 16) // 1rem 0.5rem
            };

            StackPanel railStack = new StackPanel();
            _railHomeBtn = CreateRailIconButton(LucideIcon.Home, "Home");
            _railHomeBtn.Click += delegate
            {
                ShowHomePage(false);
            };

            _railMusicBtn = CreateRailIconButton(LucideIcon.Music, "Music");
            _railMusicBtn.Margin = new Thickness(0, 24, 0, 0);
            _railMusicBtn.Click += delegate
            {
                ShowMusicPage();
            };

            _railFavBtn = CreateRailIconButton(LucideIcon.Star, "Favorites");
            _railFavBtn.Margin = new Thickness(0, 24, 0, 0); // gap: 1.5rem
            _railFavBtn.Click += delegate
            {
                ShowHomePage(!_isLibraryPageOpen && !_isMusicPageOpen && _showFavoritesOnly ? false : true);
            };

            _railLibraryBtn = CreateRailIconButton(LucideIcon.ListVideo, "Playlist / Library");
            _railLibraryBtn.Margin = new Thickness(0, 24, 0, 0);
            _railLibraryBtn.Click += delegate
            {
                ShowLibraryPage();
            };

            _railSettingsBtn = CreateRailIconButton(LucideIcon.Settings, "Settings");
            _railSettingsBtn.Margin = new Thickness(0, 24, 0, 0);
            _railSettingsBtn.Click += delegate
            {
                OpenSettingsModal();
            };

            railStack.Children.Add(_railHomeBtn);
            railStack.Children.Add(_railMusicBtn);
            railStack.Children.Add(_railFavBtn);
            railStack.Children.Add(_railLibraryBtn);
            railStack.Children.Add(_railSettingsBtn);
            _floatingNavRail.Child = railStack;

            _floatingNavWrapper.Children.Add(_floatingBackPill);
            _floatingNavWrapper.Children.Add(_floatingNavRail);

            _musicMiniBar = new MusicMiniBar();
            _musicMiniBar.OpenMusicRequested += delegate { ShowMusicPage(); };
            _musicMiniBar.TogglePlayPauseRequested += delegate { TogglePlayPause(); };
            _musicMiniBar.PrevRequested += delegate { PlayPreviousAudioInQueue(); };
            _musicMiniBar.NextRequested += delegate { PlayNextAudioInQueue(false); };
            _musicMiniBar.CloseRequested += delegate { StopAndClearAudioPlayback(); };
            _musicMiniBar.SeekRequested += delegate(double ratio) { SeekToRatio(ratio); };
            _homeView.Children.Add(_musicMiniBar);

            _homeView.Children.Add(_floatingNavWrapper);
        }

        private void BuildLibraryPage()
        {
            _libraryPage = new Grid
            {
                Background = BgDeep,
                Visibility = Visibility.Collapsed
            };

            // Full-bleed TMDB backdrop behind Library content (matching FolderExplorer.tsx)
            _tmdbBackdropGrid = new Grid
            {
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _tmdbBackdropImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Opacity = 1.0
            };
            RenderOptions.SetBitmapScalingMode(_tmdbBackdropImage, BitmapScalingMode.HighQuality);
            Border vertFade = new Border
            {
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(26, 10, 10, 10), 0.0),
                        new GradientStop(Color.FromArgb(230, 10, 10, 10), 0.70),
                        new GradientStop(Color.FromArgb(255, 10, 10, 10), 1.0)
                    },
                    new Point(0.5, 0.0),
                    new Point(0.5, 1.0))
            };
            Border horizFade = new Border
            {
                Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(204, 10, 10, 10), 0.0),
                        new GradientStop(Color.FromArgb(0, 10, 10, 10), 0.50)
                    },
                    new Point(0.0, 0.5),
                    new Point(1.0, 0.5))
            };
            _tmdbBackdropGrid.Children.Add(_tmdbBackdropImage);
            _tmdbBackdropGrid.Children.Add(vertFade);
            _tmdbBackdropGrid.Children.Add(horizFade);
            _libraryPage.Children.Add(_tmdbBackdropGrid);

            _libraryPageScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(88, 96, 16, 24) // 72px transparent header + .main: 1.5rem 1.5rem 1.5rem 6rem
            };
            _libraryContentStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _libraryContentStack.SizeChanged += delegate { UpdateResponsiveCardLayout(); };
            _libraryPageScroll.SizeChanged += delegate { UpdateResponsiveCardLayout(); };
            _libraryPageScroll.Content = _libraryContentStack;

            _libraryPage.Children.Add(_libraryPageScroll);
        }

        private void EnsureMusicPageBuilt()
        {
            if (_musicPage != null) return;
            _musicPage = new MusicPlayerView(
                _filteredAudioTracks,
                _audioQueueEntries,
                _settings.MusicSort,
                _settings.Volume,
                _settings.Muted);
            _musicPage.PlayTrackRequested += delegate(AudioTrackItem t) { PlayAudioTrack(t); };
            _musicPage.AddToQueueRequested += delegate(AudioTrackItem t, bool playNext) { AddAudioToQueue(t, playNext); };
            _musicPage.ToggleFavoriteRequested += delegate(AudioTrackItem t) { ToggleAudioFavorite(t); };
            _musicPage.PlayQueueEntryRequested += delegate(AudioQueueEntry e) { PlayAudioQueueEntry(e); };
            _musicPage.MoveQueueEntryRequested += delegate(AudioQueueEntry e, int delta) { MoveAudioQueueEntry(e, delta); };
            _musicPage.RemoveQueueEntryRequested += delegate(AudioQueueEntry e) { RemoveAudioQueueEntry(e); };
            _musicPage.ClearQueueRequested += delegate { ClearAudioQueue(); };
            _musicPage.TogglePlayPauseRequested += delegate { TogglePlayPause(); };
            _musicPage.NextRequested += delegate { PlayNextAudioInQueue(false); };
            _musicPage.PrevRequested += delegate { PlayPreviousAudioInQueue(); };
            _musicPage.SeekCommitted += delegate(double ratio) { SeekToRatio(ratio); };
            _musicPage.VolumeChanged += delegate(int vol)
            {
                _settings.Volume = vol;
                if (_mainPlayer != null) _mainPlayer.Volume = vol;
                if (_volumeSlider != null && Math.Abs(_volumeSlider.Value - vol) > 0.5)
                {
                    _volumeSlider.Value = vol;
                }
            };
            _musicPage.VolumeChangeCommitted += delegate { _settings.Save(); };
            _musicPage.MuteToggled += delegate { ToggleMute(); };
            _musicPage.ShuffleToggled += delegate { ToggleShuffleMode(); };
            _musicPage.LoopCycled += delegate { CycleLoopMode(); };
            _musicPage.SpeedChanged += delegate(float rate)
            {
                _audioPlaybackRate = rate;
                if (_isAudioMediaActive && _mainPlayer != null)
                {
                    _mainPlayer.Rate = rate;
                }
                ShowToast(string.Format("Speed {0:0.##}x", rate));
            };
            _musicPage.AddMusicFolderRequested += delegate { PromptAddMusicFolder(); };
            _musicPage.FilterOrSortChanged += delegate
            {
                if (_musicPage != null && _settings.MusicSort != _musicPage.SortMode)
                {
                    _settings.MusicSort = _musicPage.SortMode;
                    _settings.Save();
                }
                ApplyAudioFilterAndSort();
            };
            _musicPage.FullscreenToggleRequested += delegate { ToggleMusicFullscreen(); };

            int idx = _homeView.Children.IndexOf(_homeMainArea);
            _homeView.Children.Insert(idx >= 0 ? idx + 1 : _homeView.Children.Count, _musicPage);
        }

        private void ToggleMusicFullscreen()
        {
            EnsureMusicPageBuilt();
            if (!_isMusicFullscreen)
            {
                if (!_isMusicPageOpen) ShowMusicPage();
                if (_isFullscreen) ToggleFullscreen();

                _preFsWindowState = WindowState;
                _preFsWindowStyle = WindowStyle;
                _preFsResizeMode = ResizeMode;
                if (WindowState == WindowState.Normal)
                {
                    _preFsLeft = Left;
                    _preFsTop = Top;
                    _preFsWidth = Width;
                    _preFsHeight = Height;
                }
                else
                {
                    _preFsLeft = RestoreBounds.Left;
                    _preFsTop = RestoreBounds.Top;
                    _preFsWidth = RestoreBounds.Width;
                    _preFsHeight = RestoreBounds.Height;
                }

                _isMusicFullscreen = true;
                if (_homeHeader != null) _homeHeader.Visibility = Visibility.Collapsed;
                if (_floatingNavWrapper != null) _floatingNavWrapper.Visibility = Visibility.Collapsed;
                if (_navHoverZone != null) _navHoverZone.Visibility = Visibility.Collapsed;
                if (_musicMiniBar != null) _musicMiniBar.Visibility = Visibility.Collapsed;
                _musicPage.SetCoverFullscreen(true);

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                System.Windows.Forms.Screen screen = hwnd != IntPtr.Zero
                    ? System.Windows.Forms.Screen.FromHandle(hwnd)
                    : System.Windows.Forms.Screen.PrimaryScreen;
                System.Drawing.Rectangle bounds = screen.Bounds;
                PresentationSource src = PresentationSource.FromVisual(this);
                double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;

                if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Normal;
                Left = bounds.Left / dpiX;
                Top = bounds.Top / dpiY;
                Width = bounds.Width / dpiX;
                Height = bounds.Height / dpiY;
                UpdateLayout();
            }
            else
            {
                _isMusicFullscreen = false;
                WindowStyle = _preFsWindowStyle;
                ResizeMode = _preFsResizeMode;
                if (_preFsWindowState == WindowState.Maximized)
                {
                    WindowState = WindowState.Maximized;
                }
                else
                {
                    WindowState = WindowState.Normal;
                    Left = _preFsLeft;
                    Top = _preFsTop;
                    Width = _preFsWidth;
                    Height = _preFsHeight;
                }
                EnableDarkTitleBar();
                ClampWindowToWorkArea();

                if (_homeHeader != null) _homeHeader.Visibility = Visibility.Visible;
                if (_floatingNavWrapper != null) _floatingNavWrapper.Visibility = Visibility.Visible;
                if (_navHoverZone != null) _navHoverZone.Visibility = _settings.AutoHideNav ? Visibility.Visible : Visibility.Collapsed;
                if (_musicPage != null) _musicPage.SetCoverFullscreen(false);
                UpdateMusicMiniBarVisibility();
                UpdateLayout();
            }
        }

        private void ShowHomePage(bool favoritesOnly)
        {
            if (_isMusicFullscreen) ToggleMusicFullscreen();
            _isLibraryPageOpen = false;
            _isMusicPageOpen = false;
            _isSeriesPageActive = false;
            _showFavoritesOnly = favoritesOnly;
            foreach (VideoItem v in _videoCache.Values) v.UseTmdbDisplay = false;
            if (_tmdbBackdropGrid != null) _tmdbBackdropGrid.Visibility = Visibility.Collapsed;
            _homeMainArea.Visibility = Visibility.Visible;
            if (_libraryPage != null) _libraryPage.Visibility = Visibility.Collapsed;
            if (_musicPage != null) _musicPage.Visibility = Visibility.Collapsed;
            UpdateFloatingBackVisibility();
            UpdateMusicMiniBarVisibility();
            ApplyFilterAndSort();
            UpdateHeaderModeStyles();
            UpdateResponsiveCardLayout();
        }

        private void ShowMusicPage()
        {
            EnsureMusicPageBuilt();
            _isMusicPageOpen = true;
            _isLibraryPageOpen = false;
            _isSeriesPageActive = false;
            _showFavoritesOnly = false;
            if (_tmdbBackdropGrid != null) _tmdbBackdropGrid.Visibility = Visibility.Collapsed;
            _homeMainArea.Visibility = Visibility.Collapsed;
            if (_libraryPage != null) _libraryPage.Visibility = Visibility.Collapsed;
            _musicPage.Visibility = Visibility.Visible;

            if (!_musicInitialized)
            {
                _musicInitialized = true;
                SetupMusicFolderWatchers();
                RefreshAudioLibrary();
            }

            _musicPage.SyncVolumeAndMute(_settings.Volume, _settings.Muted);
            _musicPage.SyncPlaybackModes(_settings.Shuffle, _settings.Loop, _audioPlaybackRate);
            _musicPage.SetCurrentTrack(_isAudioMediaActive ? _currentAudioTrack : null);
            if (_isAudioMediaActive && _mainPlayer != null)
            {
                long aLen = _mainPlayer.LengthMs;
                long aCur = _mainPlayer.TimeMs;
                double aPos = (aLen > 0 && aCur >= 0)
                    ? Math.Max(0.0, Math.Min(1.0, (double)aCur / aLen))
                    : Math.Max(0.0, Math.Min(1.0, _mainPlayer.Position));
                _musicPage.UpdatePlaybackProgress(aPos, aCur, aLen, _mainPlayer.IsPlaying);
            }
            UpdateFloatingBackVisibility();
            UpdateMusicMiniBarVisibility();
            UpdateHeaderModeStyles();
        }

        private void ShowLibraryPage()
        {
            if (_isMusicFullscreen) ToggleMusicFullscreen();
            EnsureLibraryPageBuilt();
            _isLibraryPageOpen = true;
            _isMusicPageOpen = false;
            _showFavoritesOnly = false;
            _homeMainArea.Visibility = Visibility.Collapsed;
            if (_musicPage != null) _musicPage.Visibility = Visibility.Collapsed;
            _libraryPage.Visibility = Visibility.Visible;
            RefreshLibraryPage();
            UpdateMusicMiniBarVisibility();
            UpdateHeaderModeStyles();
            UpdateResponsiveCardLayout();
        }

        private void UpdateFloatingBackVisibility()
        {
            if (_floatingBackPill == null) return;
            _floatingBackPill.Visibility = (_isLibraryPageOpen && !string.IsNullOrEmpty(_currentLibraryFolder))
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private Thickness GetResponsiveContentPadding(double bottomPad)
        {
            double w = ActualWidth > 0 ? ActualWidth : Width;
            double left = _settings.AutoHideNav
                ? (w >= 1400.0 ? 52.0 : (w >= 1000.0 ? 36.0 : 24.0))
                : (w >= 1400.0 ? 116.0 : (w >= 1000.0 ? 108.0 : 98.0));
            double right = w >= 1400.0 ? 52.0 : (w >= 1000.0 ? 36.0 : 24.0);
            double top = w >= 1400.0 ? 88.0 : 80.0;
            return new Thickness(left, top, right, bottomPad);
        }

        private void ApplyResponsiveMarginsToAllScreens()
        {
            bool showMini = _isAudioMediaActive && _currentAudioTrack != null && _viewMode == PlayerViewMode.Library && !_isMusicPageOpen;
            double bottomPad = showMini ? 96.0 : 32.0;
            Thickness pad = GetResponsiveContentPadding(bottomPad);

            if (_homeHeader != null)
            {
                _homeHeader.Padding = new Thickness(pad.Left, 16.0, pad.Right, 16.0);
            }
            if (_folderCountText != null)
            {
                _folderCountText.Margin = new Thickness(8, 0, 8, 16);
            }
            if (_libraryScroll != null)
            {
                // Cards inside ItemsControl carry 8px horizontal margin, so subtract 8px to align outer card edges with the FLUX header
                _libraryScroll.Padding = new Thickness(Math.Max(0, pad.Left - 8.0), pad.Top, Math.Max(0, pad.Right - 8.0), pad.Bottom);
            }
            if (_libraryPageScroll != null)
            {
                _libraryPageScroll.Padding = new Thickness(Math.Max(0, pad.Left - 8.0), pad.Top, Math.Max(0, pad.Right - 8.0), pad.Bottom);
            }
            if (_musicPage != null)
            {
                _musicPage.ApplyResponsiveMargins(new Thickness(pad.Left, pad.Top, pad.Right, 32.0));
            }
            if (_musicMiniBar != null)
            {
                _musicMiniBar.ApplyResponsiveMargins(pad.Left, pad.Right);
            }

            // Keep floating nav rail comfortable on short windows
            double h = ActualHeight > 0 ? ActualHeight : Height;
            double railGap = h < 660.0 ? 14.0 : 24.0;
            if (_railMusicBtn != null) _railMusicBtn.Margin = new Thickness(0, railGap, 0, 0);
            if (_railFavBtn != null) _railFavBtn.Margin = new Thickness(0, railGap, 0, 0);
            if (_railLibraryBtn != null) _railLibraryBtn.Margin = new Thickness(0, railGap, 0, 0);
            if (_railSettingsBtn != null) _railSettingsBtn.Margin = new Thickness(0, railGap, 0, 0);
            if (_floatingNavRail != null)
            {
                _floatingNavRail.Padding = h < 660.0 ? new Thickness(8, 10, 8, 10) : new Thickness(8, 16, 8, 16);
            }
        }

        private void ApplyAutoHideNavSetting()
        {
            if (_settings.AutoHideNav)
            {
                _navHoverZone.Visibility = Visibility.Visible;
                SetFloatingRailExpanded(false);
            }
            else
            {
                _navHoverZone.Visibility = Visibility.Collapsed;
                SetFloatingRailExpanded(true);
            }

            ApplyResponsiveMarginsToAllScreens();
            UpdateResponsiveCardLayout();
        }

        private void SetFloatingRailExpanded(bool expanded)
        {
            if (_isRailExpanded.HasValue && _isRailExpanded.Value == expanded) return;
            bool immediate = !_isRailExpanded.HasValue;
            _isRailExpanded = expanded;
            _floatingNavWrapper.IsHitTestVisible = expanded;

            double targetX = expanded ? 0.0 : -76.0;
            double targetOpacity = expanded ? 1.0 : 0.0;

            if (immediate)
            {
                _floatingRailTransform.BeginAnimation(TranslateTransform.XProperty, null);
                _floatingNavWrapper.BeginAnimation(UIElement.OpacityProperty, null);
                _floatingRailTransform.X = targetX;
                _floatingNavWrapper.Opacity = targetOpacity;
                return;
            }

            Duration dur = new Duration(TimeSpan.FromMilliseconds(260));
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            DoubleAnimation slideAnim = new DoubleAnimation(targetX, dur) { EasingFunction = ease };
            DoubleAnimation fadeAnim = new DoubleAnimation(targetOpacity, dur) { EasingFunction = ease };

            _floatingRailTransform.BeginAnimation(TranslateTransform.XProperty, slideAnim, HandoffBehavior.SnapshotAndReplace);
            _floatingNavWrapper.BeginAnimation(UIElement.OpacityProperty, fadeAnim, HandoffBehavior.SnapshotAndReplace);
        }

        private static Button CreateRailIconButton(LucideIcon icon, string tip)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "RailCircle";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(22)); // 50% of 44px
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, WebplayerTheme.NavHoverBg, "RailCircle"));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, TextPrimary));
            tpl.Triggers.Add(hover);

            return new Button
            {
                Content = new LucideIconControl(icon, 20),
                ToolTip = tip,
                Template = tpl,
                Width = 44, // 2.75rem
                Height = 44,
                Background = Brushes.Transparent,
                Foreground = TextMuted,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Cursor = Cursors.Hand
            };
        }

        private static ControlTemplate CreateRoundIconTemplate(double cornerRadius, Brush hoverBrush)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "IconBd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBrush, "IconBd"));
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0));
            tpl.Triggers.Add(hover);

            return tpl;
        }

        private void UpdateResponsiveCardLayout()
        {
            ApplyResponsiveMarginsToAllScreens();

            double availableWidth = 0;
            if (_isLibraryPageOpen && _libraryPageScroll != null)
            {
                if (_libraryContentStack != null && _libraryContentStack.ActualWidth > 0)
                {
                    availableWidth = _libraryContentStack.ActualWidth;
                }
                else if (_libraryPageScroll.ViewportWidth > 0)
                {
                    availableWidth = _libraryPageScroll.ViewportWidth - _libraryPageScroll.Padding.Left - _libraryPageScroll.Padding.Right;
                }
            }
            else if (_libraryItems != null && _libraryItems.ActualWidth > 0)
            {
                availableWidth = _libraryItems.ActualWidth;
            }
            else if (_libraryScroll != null && _libraryScroll.ViewportWidth > 0)
            {
                availableWidth = _libraryScroll.ViewportWidth - _libraryScroll.Padding.Left - _libraryScroll.Padding.Right;
            }

            if (availableWidth <= 0)
            {
                if (_homeView != null && _homeView.ActualWidth > 0)
                {
                    availableWidth = _homeView.ActualWidth - 104.0 - 16.0;
                }
                else
                {
                    availableWidth = ActualWidth - 128.0;
                }
            }

            if (availableWidth <= 100.0) return;

            // Exact HomePage.module.css .grid breakpoints:
            // gap: 1rem (16px); minmax(200px, 1fr), >=640px minmax(220px, 1fr), >=1024px minmax(240px, 1fr)
            const double cardGap = 16.0;
            double winW = ActualWidth > 0 ? ActualWidth : availableWidth + 120.0;
            double minCardWidth = winW >= 1024.0 ? 240.0 : (winW >= 640.0 ? 220.0 : 200.0);

            int cols = Math.Max(1, (int)Math.Floor((availableWidth + cardGap) / (minCardWidth + cardGap)));
            double slotWidth = Math.Floor((availableWidth - 1.0) / cols);
            double cardWidth = Math.Max(180.0, slotWidth - cardGap);
            double thumbHeight = Math.Round(cardWidth * 9.0 / 16.0);

            _cardMetrics.CardWidth = cardWidth;
            _cardMetrics.ThumbHeight = thumbHeight;

            // Folder cards use the same .grid in FolderExplorer.tsx
            _cardMetrics.FolderCardWidth = cardWidth;
            _cardMetrics.FolderPosterHeight = Math.Round(cardWidth * 1.5);

            // Responsive PlayerPage.module.css sidebar width (400px desktop, 320px below 1024px)
            ApplyPlayerLayoutState();
        }

        private ItemsPanelTemplate CreateWrapItemsPanel()
        {
            FrameworkElementFactory wrap = new FrameworkElementFactory(typeof(WrapPanel));
            wrap.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
            return new ItemsPanelTemplate(wrap);
        }

        private static BeginStoryboard CreateDoubleBeginStoryboard(PropertyPath targetProp, double toValue, int durationMs)
        {
            Storyboard sb = new Storyboard();
            DoubleAnimation anim = new DoubleAnimation
            {
                To = toValue,
                Duration = TimeSpan.FromMilliseconds(durationMs),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            Storyboard.SetTargetProperty(anim, targetProp);
            sb.Children.Add(anim);
            return new BeginStoryboard { Storyboard = sb };
        }

        private static Style CreateCardHoverRadiusStyle()
        {
            Style thumbStyle = new Style(typeof(RoundedClipBorder));
            thumbStyle.Setters.Add(new Setter(RoundedClipBorder.ClipRadiusProperty, 8.0));

            DataTrigger cardHoverTrig = new DataTrigger
            {
                Binding = new Binding("IsMouseOver")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(CardRootBorder), 1)
                },
                Value = true
            };
            cardHoverTrig.EnterActions.Add(CreateDoubleBeginStoryboard(new PropertyPath(RoundedClipBorder.ClipRadiusProperty), 0.0, 150));
            cardHoverTrig.ExitActions.Add(CreateDoubleBeginStoryboard(new PropertyPath(RoundedClipBorder.ClipRadiusProperty), 8.0, 150));
            thumbStyle.Triggers.Add(cardHoverTrig);
            return thumbStyle;
        }

        private DataTemplate CreateVideoCardTemplate()
        {
            DataTemplate template = new DataTemplate(typeof(VideoItem));

            // Responsive VideoCard (exact VideoCard.module.css + HomePage.module.css 16px grid gap)
            FrameworkElementFactory card = new FrameworkElementFactory(typeof(CardRootBorder));
            card.SetBinding(FrameworkElement.WidthProperty, new Binding("CardWidth") { Source = _cardMetrics });
            card.SetValue(Border.MarginProperty, new Thickness(8, 0, 8, 16));
            card.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            card.AddHandler(UIElement.MouseEnterEvent, new MouseEventHandler(OnCardMouseEnter));
            card.AddHandler(UIElement.MouseLeaveEvent, new MouseEventHandler(OnCardMouseLeave));

            FrameworkElementFactory cardStack = new FrameworkElementFactory(typeof(StackPanel));

            // 16:9 Thumbnail Frame: ClipRadius 8px -> 0px over 150ms on .card:hover
            FrameworkElementFactory thumbFrame = new FrameworkElementFactory(typeof(RoundedClipBorder));
            thumbFrame.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            thumbFrame.SetBinding(FrameworkElement.HeightProperty, new Binding("ThumbHeight") { Source = _cardMetrics });
            thumbFrame.SetValue(Border.BackgroundProperty, WebplayerTheme.ThumbBg);
            thumbFrame.SetValue(Border.CursorProperty, Cursors.Hand);
            thumbFrame.SetValue(FrameworkElement.StyleProperty, CreateCardHoverRadiusStyle());
            thumbFrame.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnCardThumbnailClick));

            FrameworkElementFactory thumbBox = new FrameworkElementFactory(typeof(Grid));

            // Subtle placeholder matching .thumbPlaceholder
            FrameworkElementFactory loadingBg = new FrameworkElementFactory(typeof(Border));
            loadingBg.SetValue(Border.BackgroundProperty, BgActive);
            FrameworkElementFactory loadingDot = new FrameworkElementFactory(typeof(TextBlock));
            loadingDot.SetValue(TextBlock.TextProperty, "●");
            loadingDot.SetValue(TextBlock.ForegroundProperty, BorderSubtle);
            loadingDot.SetValue(TextBlock.FontSizeProperty, 16.0);
            loadingDot.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            loadingDot.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            loadingBg.AppendChild(loadingDot);
            thumbBox.AppendChild(loadingBg);

            FrameworkElementFactory previewImg = new FrameworkElementFactory(typeof(Image));
            previewImg.SetBinding(Image.SourceProperty, new Binding("ActivePreviewImage"));
            previewImg.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            thumbBox.AppendChild(previewImg);

            // Centered 44px Lucide Play icon overlay (smooth 150ms fade on card hover, hidden when live preview is playing)
            FrameworkElementFactory playOverlay = new FrameworkElementFactory(typeof(LucideIconControl));
            playOverlay.SetValue(LucideIconControl.KindProperty, LucideIcon.Play);
            playOverlay.SetValue(LucideIconControl.IconSizeProperty, 44.0);
            playOverlay.SetValue(Control.ForegroundProperty, Brushes.White);
            playOverlay.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            playOverlay.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            playOverlay.SetValue(UIElement.IsHitTestVisibleProperty, false);

            Style playOverlayStyle = new Style(typeof(LucideIconControl));
            playOverlayStyle.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            DataTrigger hoverThumbPlay = new DataTrigger
            {
                Binding = new Binding("IsMouseOver")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(CardRootBorder), 1)
                },
                Value = true
            };
            hoverThumbPlay.EnterActions.Add(CreateDoubleBeginStoryboard(new PropertyPath(UIElement.OpacityProperty), 1.0, 150));
            hoverThumbPlay.ExitActions.Add(CreateDoubleBeginStoryboard(new PropertyPath(UIElement.OpacityProperty), 0.0, 150));
            playOverlayStyle.Triggers.Add(hoverThumbPlay);
            DataTrigger hidePlayWhenLive = new DataTrigger { Binding = new Binding("IsHoverPlaying"), Value = true };
            hidePlayWhenLive.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            playOverlayStyle.Triggers.Add(hidePlayWhenLive);
            playOverlay.SetValue(FrameworkElement.StyleProperty, playOverlayStyle);
            thumbBox.AppendChild(playOverlay);

            // Currently playing tally dot (top-left, exact .playingDot 8x8)
            FrameworkElementFactory playingDot = new FrameworkElementFactory(typeof(Border));
            playingDot.SetValue(Border.WidthProperty, 8.0);
            playingDot.SetValue(Border.HeightProperty, 8.0);
            playingDot.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            playingDot.SetValue(Border.BackgroundProperty, TallyBrush);
            playingDot.SetValue(Border.BorderBrushProperty, WebplayerTheme.FreezeA(102, 201, 67, 47));
            playingDot.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            playingDot.SetValue(Border.MarginProperty, new Thickness(8));
            playingDot.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            playingDot.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Top);
            playingDot.SetBinding(UIElement.VisibilityProperty, new Binding("IsPlaying") { Converter = new BooleanToVisibilityConverter() });
            thumbBox.AppendChild(playingDot);

            // Play Next button — bottom-left, fades & slides up (4px -> 0px) over 150ms on card hover
            FrameworkElementFactory quickNextBtn = new FrameworkElementFactory(typeof(PlayNextPillButton));
            FrameworkElementFactory quickNextContent = new FrameworkElementFactory(typeof(StackPanel));
            quickNextContent.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            FrameworkElementFactory quickNextIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            quickNextIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.ListVideo);
            quickNextIcon.SetValue(LucideIconControl.IconSizeProperty, 13.0);
            quickNextIcon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
            FrameworkElementFactory quickNextLabel = new FrameworkElementFactory(typeof(TextBlock));
            quickNextLabel.SetValue(TextBlock.TextProperty, "Play next");
            quickNextLabel.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            quickNextLabel.SetValue(TextBlock.FontSizeProperty, 10.4); // 0.65rem
            quickNextLabel.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            quickNextLabel.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            quickNextContent.AppendChild(quickNextIcon);
            quickNextContent.AppendChild(quickNextLabel);
            quickNextBtn.AppendChild(quickNextContent);

            quickNextBtn.SetValue(Button.BackgroundProperty, WebplayerTheme.FreezeA(224, 11, 12, 14));
            quickNextBtn.SetValue(Button.ForegroundProperty, AccentPrimary);
            quickNextBtn.SetValue(Button.BorderBrushProperty, WebplayerTheme.FreezeA(102, 232, 163, 61));
            quickNextBtn.SetValue(Button.BorderThicknessProperty, new Thickness(1));
            quickNextBtn.SetValue(Button.PaddingProperty, new Thickness(7, 3, 7, 3));
            quickNextBtn.SetValue(Button.MarginProperty, new Thickness(6));
            quickNextBtn.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            quickNextBtn.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Bottom);
            quickNextBtn.SetValue(Button.CursorProperty, Cursors.Hand);
            quickNextBtn.SetValue(FrameworkElement.ToolTipProperty, "Play next in Up Next");
            quickNextBtn.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnCardPlayNextClick));

            Style nextHoverStyle = new Style(typeof(PlayNextPillButton), (Style)Application.Current.Resources[typeof(Button)]);
            nextHoverStyle.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            DataTrigger cardHoverNext = new DataTrigger
            {
                Binding = new Binding("IsMouseOver")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(CardRootBorder), 1)
                },
                Value = true
            };

            Storyboard nextEnterSb = new Storyboard();
            DoubleAnimation nextFadeIn = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTargetProperty(nextFadeIn, new PropertyPath(UIElement.OpacityProperty));
            DoubleAnimation nextSlideIn = new DoubleAnimation { To = 0.0, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTargetProperty(nextSlideIn, new PropertyPath("(0).(1)", UIElement.RenderTransformProperty, TranslateTransform.YProperty));
            nextEnterSb.Children.Add(nextFadeIn);
            nextEnterSb.Children.Add(nextSlideIn);
            cardHoverNext.EnterActions.Add(new BeginStoryboard { Storyboard = nextEnterSb });

            Storyboard nextExitSb = new Storyboard();
            DoubleAnimation nextFadeOut = new DoubleAnimation { To = 0.0, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTargetProperty(nextFadeOut, new PropertyPath(UIElement.OpacityProperty));
            DoubleAnimation nextSlideOut = new DoubleAnimation { To = 4.0, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            Storyboard.SetTargetProperty(nextSlideOut, new PropertyPath("(0).(1)", UIElement.RenderTransformProperty, TranslateTransform.YProperty));
            nextExitSb.Children.Add(nextFadeOut);
            nextExitSb.Children.Add(nextSlideOut);
            cardHoverNext.ExitActions.Add(new BeginStoryboard { Storyboard = nextExitSb });

            nextHoverStyle.Triggers.Add(cardHoverNext);
            quickNextBtn.SetValue(FrameworkElement.StyleProperty, nextHoverStyle);
            thumbBox.AppendChild(quickNextBtn);

            // Duration Badge (bottom-right, exact .duration: 0.7rem = 11.2px JetBrains Mono)
            FrameworkElementFactory durBorder = new FrameworkElementFactory(typeof(Border));
            durBorder.SetValue(Border.BackgroundProperty, WebplayerTheme.FreezeA(209, 0, 0, 0)); // rgba(0,0,0,0.82)
            durBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            durBorder.SetValue(Border.PaddingProperty, new Thickness(5, 2, 5, 2));
            durBorder.SetValue(Border.MarginProperty, new Thickness(6));
            durBorder.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            durBorder.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Bottom);
            durBorder.SetValue(UIElement.IsHitTestVisibleProperty, false);

            Style durVisStyle = new Style(typeof(Border));
            durVisStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            DataTrigger hideDurLive = new DataTrigger { Binding = new Binding("IsHoverPlaying"), Value = true };
            hideDurLive.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            durVisStyle.Triggers.Add(hideDurLive);
            durBorder.SetValue(FrameworkElement.StyleProperty, durVisStyle);

            FrameworkElementFactory durText = new FrameworkElementFactory(typeof(TextBlock));
            durText.SetBinding(TextBlock.TextProperty, new Binding("DurationText"));
            durText.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            durText.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            durText.SetValue(TextBlock.FontSizeProperty, 11.2); // 0.7rem
            durBorder.AppendChild(durText);
            thumbBox.AppendChild(durBorder);

            thumbFrame.AppendChild(thumbBox);
            cardStack.AppendChild(thumbFrame);

            // Clean Info row below thumbnail (exact VideoCard.module.css: gap 0.75rem = 12px, padding 0 0.2rem = 3.2px)
            FrameworkElementFactory infoGrid = new FrameworkElementFactory(typeof(Grid));
            infoGrid.SetValue(Grid.MarginProperty, new Thickness(3.2, 12, 3.2, 0));
            FrameworkElementFactory colTitle = new FrameworkElementFactory(typeof(ColumnDefinition));
            colTitle.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            FrameworkElementFactory colMore = new FrameworkElementFactory(typeof(ColumnDefinition));
            colMore.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            infoGrid.AppendChild(colTitle);
            infoGrid.AppendChild(colMore);

            FrameworkElementFactory titleColStack = new FrameworkElementFactory(typeof(StackPanel));
            titleColStack.SetValue(Grid.ColumnProperty, 0);
            titleColStack.SetValue(StackPanel.CursorProperty, Cursors.Hand);
            titleColStack.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnCardThumbnailClick));

            FrameworkElementFactory titleWrap = new FrameworkElementFactory(typeof(DockPanel));

            FrameworkElementFactory favStar = new FrameworkElementFactory(typeof(LucideIconControl));
            favStar.SetValue(DockPanel.DockProperty, Dock.Left);
            favStar.SetValue(LucideIconControl.KindProperty, LucideIcon.Star);
            favStar.SetValue(LucideIconControl.IconSizeProperty, 12.0);
            favStar.SetValue(LucideIconControl.IsFilledProperty, true);
            favStar.SetValue(Control.ForegroundProperty, AccentPrimary);
            favStar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 4, 0));
            favStar.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
            favStar.SetBinding(UIElement.VisibilityProperty, new Binding("IsFavorite") { Converter = new BooleanToVisibilityConverter() });
            titleWrap.AppendChild(favStar);

            FrameworkElementFactory titleText = new FrameworkElementFactory(typeof(TextBlock));
            titleText.SetBinding(TextBlock.TextProperty, new Binding("CardDisplayTitle"));
            titleText.SetBinding(FrameworkElement.ToolTipProperty, new Binding("FileName"));
            titleText.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            titleText.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            titleText.SetValue(TextBlock.FontSizeProperty, 15.2); // 0.95rem
            titleText.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            titleText.SetValue(TextBlock.LineHeightProperty, 21.28); // 1.4
            titleText.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            titleText.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            titleText.SetValue(TextBlock.MaxHeightProperty, 42.6);
            titleWrap.AppendChild(titleText);

            FrameworkElementFactory epBadge = new FrameworkElementFactory(typeof(TextBlock));
            epBadge.SetBinding(TextBlock.TextProperty, new Binding("EpisodeBadgeText"));
            epBadge.SetValue(TextBlock.ForegroundProperty, AccentPrimary);
            epBadge.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            epBadge.SetValue(TextBlock.FontSizeProperty, 12.0);
            epBadge.SetValue(TextBlock.MarginProperty, new Thickness(0, 4, 0, 0));
            epBadge.SetBinding(UIElement.VisibilityProperty, new Binding("HasEpisodeBadge") { Converter = new BooleanToVisibilityConverter() });

            titleColStack.AppendChild(titleWrap);
            titleColStack.AppendChild(epBadge);
            infoGrid.AppendChild(titleColStack);

            infoGrid.AppendChild(CreateMoreDotsButtonFactory(OnCardMoreClick));

            cardStack.AppendChild(infoGrid);
            card.AppendChild(cardStack);

            template.VisualTree = card;
            return template;
        }

        private DataTemplate CreateSubfolderCardTemplate()
        {
            DataTemplate template = new DataTemplate(typeof(LibraryFolderItem));

            // Exact webplayer FolderCardItem (2:3 poster card + 48px amber Folder icon + "No Cover Found" + Title + ⋮ menu)
            FrameworkElementFactory card = new FrameworkElementFactory(typeof(CardRootBorder));
            card.SetBinding(FrameworkElement.WidthProperty, new Binding("FolderCardWidth") { Source = _cardMetrics });
            card.SetValue(Border.MarginProperty, new Thickness(8, 0, 8, 16));
            card.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            card.AddHandler(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(OnLibraryFolderRightClick));

            FrameworkElementFactory cardStack = new FrameworkElementFactory(typeof(StackPanel));

            FrameworkElementFactory thumbFrame = new FrameworkElementFactory(typeof(RoundedClipBorder));
            thumbFrame.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            thumbFrame.SetBinding(FrameworkElement.HeightProperty, new Binding("FolderPosterHeight") { Source = _cardMetrics });
            thumbFrame.SetValue(Border.BackgroundProperty, WebplayerTheme.ThumbBg);
            thumbFrame.SetValue(Border.CursorProperty, Cursors.Hand);
            thumbFrame.SetValue(FrameworkElement.StyleProperty, CreateCardHoverRadiusStyle());
            thumbFrame.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnLibraryFolderCardClick));

            FrameworkElementFactory thumbBox = new FrameworkElementFactory(typeof(Grid));

            // Placeholder matching FolderExplorer.tsx FolderCardItem (Folder size=48 + "No Cover Found" 12px)
            FrameworkElementFactory placeholderBg = new FrameworkElementFactory(typeof(Border));
            placeholderBg.SetValue(Border.BackgroundProperty, BgActive);
            placeholderBg.SetValue(Border.PaddingProperty, new Thickness(16));
            FrameworkElementFactory placeholderStack = new FrameworkElementFactory(typeof(StackPanel));
            placeholderStack.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            placeholderStack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            FrameworkElementFactory folderIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            folderIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.Folder);
            folderIcon.SetValue(LucideIconControl.IconSizeProperty, 48.0);
            folderIcon.SetValue(Control.ForegroundProperty, AccentPrimary);
            folderIcon.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);

            FrameworkElementFactory noCoverText = new FrameworkElementFactory(typeof(TextBlock));
            noCoverText.SetValue(TextBlock.TextProperty, "No Cover Found");
            noCoverText.SetValue(TextBlock.ForegroundProperty, TextMuted);
            noCoverText.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            noCoverText.SetValue(TextBlock.FontSizeProperty, 12.0);
            noCoverText.SetValue(TextBlock.MarginProperty, new Thickness(0, 8, 0, 0));
            noCoverText.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);

            placeholderStack.AppendChild(folderIcon);
            placeholderStack.AppendChild(noCoverText);
            placeholderBg.AppendChild(placeholderStack);
            thumbBox.AppendChild(placeholderBg);

            // Preview cover image if available
            FrameworkElementFactory previewImg = new FrameworkElementFactory(typeof(Image));
            previewImg.SetBinding(Image.SourceProperty, new Binding("PreviewThumbnail"));
            previewImg.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            thumbBox.AppendChild(previewImg);

            thumbFrame.AppendChild(thumbBox);
            cardStack.AppendChild(thumbFrame);

            // Clean Info row matching FolderCardItem: Title (0.95rem = 15.2px) + ⋮ button
            FrameworkElementFactory infoGrid = new FrameworkElementFactory(typeof(Grid));
            infoGrid.SetValue(Grid.MarginProperty, new Thickness(3.2, 12, 3.2, 0));
            FrameworkElementFactory colTitle = new FrameworkElementFactory(typeof(ColumnDefinition));
            colTitle.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            FrameworkElementFactory colMore = new FrameworkElementFactory(typeof(ColumnDefinition));
            colMore.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            infoGrid.AppendChild(colTitle);
            infoGrid.AppendChild(colMore);

            FrameworkElementFactory titleWrap = new FrameworkElementFactory(typeof(DockPanel));
            titleWrap.SetValue(Grid.ColumnProperty, 0);
            titleWrap.SetValue(DockPanel.CursorProperty, Cursors.Hand);
            titleWrap.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnLibraryFolderCardClick));

            FrameworkElementFactory folderTitle = new FrameworkElementFactory(typeof(TextBlock));
            folderTitle.SetBinding(TextBlock.TextProperty, new Binding("FolderName"));
            folderTitle.SetBinding(FrameworkElement.ToolTipProperty, new Binding("FolderPath"));
            folderTitle.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            folderTitle.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            folderTitle.SetValue(TextBlock.FontSizeProperty, 15.2); // 0.95rem
            folderTitle.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            folderTitle.SetValue(TextBlock.LineHeightProperty, 21.28); // 1.4
            folderTitle.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
            folderTitle.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            folderTitle.SetValue(TextBlock.MaxHeightProperty, 42.6);
            titleWrap.AppendChild(folderTitle);
            infoGrid.AppendChild(titleWrap);

            infoGrid.AppendChild(CreateMoreDotsButtonFactory(OnLibraryFolderMoreClick));

            cardStack.AppendChild(infoGrid);
            card.AppendChild(cardStack);

            template.VisualTree = card;
            return template;
        }

        private FrameworkElementFactory CreateMoreDotsButtonFactory(RoutedEventHandler clickHandler)
        {
            FrameworkElementFactory moreBtn = new FrameworkElementFactory(typeof(Button));
            moreBtn.SetValue(Grid.ColumnProperty, 1);
            moreBtn.SetValue(Control.TemplateProperty, CreateRoundIconTemplate(12, BgCardHover));
            FrameworkElementFactory moreIcon = new FrameworkElementFactory(typeof(LucideIconControl));
            moreIcon.SetValue(LucideIconControl.KindProperty, LucideIcon.MoreVertical);
            moreIcon.SetValue(LucideIconControl.IconSizeProperty, 20.0);
            moreBtn.AppendChild(moreIcon);
            moreBtn.SetValue(Button.WidthProperty, 24.0);
            moreBtn.SetValue(Button.HeightProperty, 24.0);
            moreBtn.SetValue(Button.MarginProperty, new Thickness(8, -2, 0, 0));
            moreBtn.SetValue(Button.BackgroundProperty, Brushes.Transparent);
            moreBtn.SetValue(Button.ForegroundProperty, TextPrimary);
            moreBtn.SetValue(Button.VerticalAlignmentProperty, VerticalAlignment.Top);
            moreBtn.SetValue(Button.CursorProperty, Cursors.Hand);
            moreBtn.SetValue(FrameworkElement.ToolTipProperty, "More options");
            moreBtn.AddHandler(ButtonBase.ClickEvent, clickHandler);
            return moreBtn;
        }

        private void BuildPlayerView()
        {
            // YouTube Watch layout: pure video frame + floating bottom gradient controls, Watch title bar below, Up Next on right
            _playerView = new Grid { Background = YtBgWatch, Visibility = Visibility.Collapsed };
            _playerView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _upNextColumn = new ColumnDefinition { Width = new GridLength(400) };
            _playerView.ColumnDefinitions.Add(_upNextColumn);

            _watchLeftGrid = new Grid { Background = Brushes.Transparent };
            _watchLeftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _watchLeftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _theaterFrame = new Border
            {
                Margin = new Thickness(20, 16, 10, 8),
                CornerRadius = new CornerRadius(12),
                BorderBrush = WebplayerTheme.FreezeA(20, 255, 255, 255),
                BorderThickness = new Thickness(1),
                Background = Brushes.Black,
                ClipToBounds = true
            };

            _theaterInnerGrid = new Grid { Background = Brushes.Black };
            _theaterHost = new WindowsFormsHost { Background = Brushes.Black };
            _theaterInnerGrid.Children.Add(_theaterHost);
            _theaterFrame.Child = _theaterInnerGrid;
            Grid.SetRow(_theaterFrame, 0);
            _watchLeftGrid.Children.Add(_theaterFrame);

            // YouTube Watch-mode Title & Back Bar directly below the video frame
            _watchMetaBar = new Border
            {
                Margin = new Thickness(20, 2, 10, 14),
                Padding = new Thickness(2, 4, 2, 4),
                Background = Brushes.Transparent
            };
            DockPanel watchMetaDock = new DockPanel();

            Button watchBackBtn = new Button
            {
                ToolTip = "Back to Library",
                Template = CreateRoundIconTemplate(18, YtBgChip),
                Height = 36,
                Padding = new Thickness(12, 0, 14, 0),
                Background = WebplayerTheme.FreezeA(28, 255, 255, 255),
                Foreground = Brushes.White,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel backContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            backContent.Children.Add(new LucideIconControl(LucideIcon.ArrowLeft, 16) { Foreground = Brushes.White, Margin = new Thickness(0, 0, 6, 0) });
            backContent.Children.Add(new TextBlock
            {
                Text = "Back",
                Foreground = Brushes.White,
                FontFamily = BodyFont,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            });
            watchBackBtn.Content = backContent;
            watchBackBtn.Click += delegate { GoHomeFromPlayer(); };
            DockPanel.SetDock(watchBackBtn, Dock.Left);
            watchMetaDock.Children.Add(watchBackBtn);

            _theater2xBadge = new Border
            {
                Background = WebplayerTheme.FreezeA(210, 0, 0, 0),
                BorderBrush = AccentPrimary,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 4, 10, 4),
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = "2x >>",
                    Foreground = AccentPrimary,
                    FontFamily = BodyFont,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold
                }
            };
            DockPanel.SetDock(_theater2xBadge, Dock.Right);
            watchMetaDock.Children.Add(_theater2xBadge);

            StackPanel watchTitleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _watchTitleText = new TextBlock
            {
                Text = "Select a video to play",
                Foreground = WebplayerTheme.Freeze(241, 241, 241),
                FontFamily = BodyFont,
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _watchMetaSubText = new TextBlock
            {
                Text = "Flux Player",
                Foreground = WebplayerTheme.Freeze(170, 170, 170),
                FontFamily = BodyFont,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            watchTitleStack.Children.Add(_watchTitleText);
            watchTitleStack.Children.Add(_watchMetaSubText);
            watchMetaDock.Children.Add(watchTitleStack);

            _watchMetaBar.Child = watchMetaDock;
            Grid.SetRow(_watchMetaBar, 1);
            _watchLeftGrid.Children.Add(_watchMetaBar);

            Grid.SetColumn(_watchLeftGrid, 0);
            _playerView.Children.Add(_watchLeftGrid);

            // Floating YouTube-style Bottom Gradient Controls Overlay (used in both Windowed Theater & Fullscreen)
            _theaterControlsDock = new Border
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(16, 22, 16, 10)
            };

            StackPanel dockStack = new StackPanel();

            // Fullscreen-only top title row inside gradient overlay
            _fsTitleRow = new DockPanel
            {
                Margin = new Thickness(2, 0, 2, 6),
                Visibility = Visibility.Collapsed
            };
            Button fsBackBtn = CreatePlayerIconButton(LucideIcon.ArrowLeft, 18, "Back to Library");
            fsBackBtn.Margin = new Thickness(0, 0, 8, 0);
            fsBackBtn.Click += delegate { GoHomeFromPlayer(); };
            DockPanel.SetDock(fsBackBtn, Dock.Left);
            _fsTitleRow.Children.Add(fsBackBtn);

            _nowPlayingTitle = new TextBlock
            {
                Text = "Select a video to play",
                Foreground = Brushes.White,
                FontFamily = BodyFont,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _fsTitleRow.Children.Add(_nowPlayingTitle);
            dockStack.Children.Add(_fsTitleRow);

            // YouTube Red Progress / Seek Bar Row with Live Hover Preview Popup
            _seekContainer = new Grid { Margin = new Thickness(0, 2, 0, 4), Background = Brushes.Transparent };
            _seekSlider = new Slider
            {
                Minimum = 0,
                Maximum = 1000,
                Value = 0,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _seekBarInteraction = new SeekBarInteraction(
                _seekSlider,
                delegate { return _hasActiveMedia && _mainPlayer != null; },
                OnSeekBarScrubChanged,
                OnSeekBarCommitted);
            _seekContainer.MouseMove += OnSeekBarMouseMove;
            _seekContainer.MouseLeave += delegate
            {
                if (_seekBarInteraction == null || !_seekBarInteraction.IsDragging)
                {
                    _seekPreviewPopup.IsOpen = false;
                }
            };
            _seekContainer.Children.Add(_seekSlider);
            dockStack.Children.Add(_seekContainer);

            // YouTube-style Seek Hover Preview Popup
            _seekPreviewImage = new Image
            {
                Width = SeekPreviewController.Width,
                Height = SeekPreviewController.Height,
                Stretch = Stretch.UniformToFill,
                Source = _seekPreviewController.PreviewBitmap
            };
            _seekPreviewTime = new TextBlock
            {
                Text = "00:00",
                Foreground = Brushes.White,
                FontFamily = BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 2)
            };
            StackPanel popStack = new StackPanel();
            popStack.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(6),
                ClipToBounds = true,
                Background = Brushes.Black,
                Child = _seekPreviewImage
            });
            popStack.Children.Add(_seekPreviewTime);

            _seekPreviewPopup = new Popup
            {
                PlacementTarget = _seekContainer,
                Placement = PlacementMode.Relative,
                AllowsTransparency = true,
                StaysOpen = true,
                IsHitTestVisible = false,
                Child = new Border
                {
                    Background = YtBgWatch,
                    BorderBrush = AccentPrimary,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(4),
                    Child = popStack
                }
            };

            // YouTube Control Row
            DockPanel controlsRow = new DockPanel();

            StackPanel leftBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _playPauseIcon = new LucideIconControl(LucideIcon.Play, 20, true);
            _playPauseBtn = CreatePlayerIconButton(_playPauseIcon, "Play / Pause (Space / K)");
            _playPauseBtn.Click += delegate { TogglePlayPause(); };

            Button prevBtn = CreatePlayerIconButton(new LucideIconControl(LucideIcon.SkipBack, 16, true), "Previous video (P)");
            prevBtn.Margin = new Thickness(2, 0, 0, 0);
            prevBtn.Click += delegate { PlayPreviousInQueue(); };

            Button nextBtn = CreatePlayerIconButton(new LucideIconControl(LucideIcon.SkipForward, 16, true), "Next video (N)");
            nextBtn.Margin = new Thickness(2, 0, 0, 0);
            nextBtn.Click += delegate { PlayNextInQueue(false); };

            _muteIcon = new LucideIconControl(_settings.Muted ? LucideIcon.VolumeX : LucideIcon.Volume2, 18);
            _muteBtn = CreatePlayerIconButton(_muteIcon, "Mute / Unmute (M)");
            _muteBtn.Margin = new Thickness(4, 0, 0, 0);
            _muteBtn.Click += delegate { ToggleMute(); };

            _volumeSlider = new Slider
            {
                Minimum = 0,
                Maximum = 125,
                Value = _settings.Volume,
                Width = 68,
                Margin = new Thickness(4, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsMoveToPointEnabled = true,
                Focusable = false,
                ToolTip = "Volume"
            };
            _volumeSlider.ValueChanged += delegate
            {
                int vol = (int)Math.Round(_volumeSlider.Value);
                _settings.Volume = vol;
                if (_mainPlayer != null) _mainPlayer.Volume = vol;
                if (_musicPage != null) _musicPage.SyncVolumeAndMute(vol, _settings.Muted);
            };
            _volumeSlider.PreviewMouseLeftButtonUp += delegate
            {
                _settings.Save();
            };

            _timeElapsedText = new TextBlock { Text = "00:00", Foreground = Brushes.White, FontFamily = BodyFont, FontSize = 12.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            TextBlock timeSlash = new TextBlock { Text = " / ", Foreground = WebplayerTheme.FreezeA(185, 255, 255, 255), FontFamily = BodyFont, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
            _timeTotalText = new TextBlock { Text = "00:00", Foreground = WebplayerTheme.FreezeA(185, 255, 255, 255), FontFamily = BodyFont, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };

            leftBtns.Children.Add(_playPauseBtn);
            leftBtns.Children.Add(prevBtn);
            leftBtns.Children.Add(nextBtn);
            leftBtns.Children.Add(_muteBtn);
            leftBtns.Children.Add(_volumeSlider);
            leftBtns.Children.Add(_timeElapsedText);
            leftBtns.Children.Add(timeSlash);
            leftBtns.Children.Add(_timeTotalText);
            DockPanel.SetDock(leftBtns, Dock.Left);
            controlsRow.Children.Add(leftBtns);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            _speedLabel = new TextBlock
            {
                Text = "1x",
                Foreground = AccentPrimary,
                FontFamily = BodyFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 28,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(4, 0, 6, 0)
            };
            _speedSlider = new Slider
            {
                Minimum = 0.25,
                Maximum = 3.0,
                Value = 1.0,
                SmallChange = 0.25,
                LargeChange = 0.25,
                IsSnapToTickEnabled = true,
                TickFrequency = 0.25,
                Width = 56,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsMoveToPointEnabled = true,
                Focusable = false,
                ToolTip = "Playback speed (0.25x - 3.0x)"
            };
            _speedSlider.ValueChanged += delegate
            {
                double val = Math.Round(_speedSlider.Value * 4.0) / 4.0;
                _speedLabel.Text = string.Format("{0:0.##}x", val);
                if (!_is2xHeld) ApplyBasePlaybackRate();
            };

            _audioTrackBtn = CreatePlayerIconButton(LucideIcon.Music, 17, "Cycle audio tracks (MKV/MP4)");
            _audioTrackBtn.Margin = new Thickness(2, 0, 0, 0);
            _audioTrackBtn.Click += delegate { CycleAudioTrack(); };

            _subTrackBtn = CreatePlayerIconButton(LucideIcon.Captions, 18, "Cycle subtitle tracks (MKV/MP4)");
            _subTrackBtn.Margin = new Thickness(2, 0, 0, 0);
            _subTrackBtn.Click += delegate { CycleSubtitleTrack(); };

            _playerLoopIcon = new LucideIconControl(LucideIcon.Repeat, 17);
            _playerLoopBtn = CreatePlayerIconButton(_playerLoopIcon, "Cycle loop mode (Shift+L)");
            _playerLoopBtn.Margin = new Thickness(2, 0, 0, 0);
            _playerLoopBtn.Click += delegate { CycleLoopMode(); };

            _playerShuffleBtn = CreatePlayerIconButton(LucideIcon.Shuffle, 17, "Toggle shuffle");
            _playerShuffleBtn.Margin = new Thickness(2, 0, 0, 0);
            _playerShuffleBtn.Click += delegate { ToggleShuffleMode(); };

            _playlistToggleBtn = CreatePlayerIconButton(LucideIcon.ListVideo, 18, "Toggle Up Next Playlist (Q)");
            _playlistToggleBtn.Margin = new Thickness(2, 0, 0, 0);
            _playlistToggleBtn.Click += delegate { TogglePlaylistSidebar(); };

            Button pipBtn = CreatePlayerIconButton(LucideIcon.PictureInPicture2, 17, "Miniplayer / Pop-Out PiP (Shift+P)");
            pipBtn.Margin = new Thickness(2, 0, 0, 0);
            pipBtn.Click += delegate { TogglePopOutPip(); };

            _fullscreenIcon = new LucideIconControl(LucideIcon.Maximize, 18);
            _fullscreenBtn = CreatePlayerIconButton(_fullscreenIcon, "Fullscreen (F)");
            _fullscreenBtn.Margin = new Thickness(2, 0, 0, 0);
            _fullscreenBtn.Click += delegate { ToggleFullscreen(); };

            rightBtns.Children.Add(_speedLabel);
            rightBtns.Children.Add(_speedSlider);
            rightBtns.Children.Add(_audioTrackBtn);
            rightBtns.Children.Add(_subTrackBtn);
            rightBtns.Children.Add(_playerLoopBtn);
            rightBtns.Children.Add(_playerShuffleBtn);
            rightBtns.Children.Add(_playlistToggleBtn);
            rightBtns.Children.Add(pipBtn);
            rightBtns.Children.Add(_fullscreenBtn);
            DockPanel.SetDock(rightBtns, Dock.Right);
            controlsRow.Children.Add(rightBtns);

            dockStack.Children.Add(controlsRow);

            _theaterControlsDock.Child = dockStack;
            EnsureFullscreenControlsWindow();
            _fsControlsWindow.SetContent(_theaterControlsDock);

            BuildUpNextSidebar();
            Grid.SetColumn(_upNextSidebar, 1);
            _playerView.Children.Add(_upNextSidebar);

            ApplyPlayerLayoutState();
        }

        private static Button CreatePlayerIconButton(LucideIcon icon, double size, string tip)
        {
            return CreatePlayerIconButton(new LucideIconControl(icon, size), tip);
        }

        private static Button CreatePlayerIconButton(UIElement iconContent, string tip)
        {
            return new Button
            {
                Content = iconContent,
                ToolTip = tip,
                Template = CreateRoundIconTemplate(17, WebplayerTheme.FreezeA(38, 255, 255, 255)),
                Width = 34,
                Height = 34,
                Opacity = 0.92,
                Background = Brushes.Transparent,
                Foreground = Brushes.White,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Focusable = false,
                Cursor = Cursors.Hand
            };
        }

        private void BuildInAppPipCard()
        {
            _inAppPipTransform = new TranslateTransform(0, 0);
            _inAppPipCard = new Border
            {
                Width = 340,
                Height = 192,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 18, 18),
                Background = Brushes.Black,
                BorderBrush = WebplayerTheme.FreezeA(38, 255, 255, 255),
                BorderThickness = new Thickness(1),
                RenderTransform = _inAppPipTransform,
                Visibility = Visibility.Collapsed
            };

            _inAppPipHost = new WindowsFormsHost { Background = Brushes.Black };
            _inAppPipCard.Child = _inAppPipHost;

            _inAppPipOverlay = new PipControlsOverlayWindow
            {
                ShowPopOutButton = true
            };
            _inAppPipOverlay.PreviewKeyDown += OnWindowPreviewKeyDown;
            _inAppPipOverlay.PreviewKeyUp += OnWindowPreviewKeyUp;
            _inAppPipOverlay.SetMuted(_settings.Muted);
            _inAppPipOverlay.PlayPauseRequested += delegate { TogglePlayPause(); };
            _inAppPipOverlay.MuteRequested += delegate { ToggleMute(); };
            _inAppPipOverlay.PopOutRequested += delegate { SwitchViewMode(PlayerViewMode.PopOutPip); };
            _inAppPipOverlay.ExpandRequested += delegate { SwitchViewMode(PlayerViewMode.Theater); };
            _inAppPipOverlay.CloseRequested += delegate
            {
                StopAndClearPlayback();
                UpdateInAppPipVisibility();
            };
            _inAppPipOverlay.SeekRequested += delegate(double ratio)
            {
                SeekToRatio(ratio);
            };
            _inAppPipOverlay.DragDeltaRequested += delegate(double dx, double dy)
            {
                _inAppPipTransform.X += dx;
                _inAppPipTransform.Y += dy;
                ClampInAppPipPosition();
                SyncHudPosition();
            };
        }

        private void BuildUpNextSidebar()
        {
            // YouTube Watch right-side Up Next / Playlist panel
            _upNextSidebar = new Border
            {
                Margin = new Thickness(10, 16, 20, 16),
                CornerRadius = new CornerRadius(12),
                Background = YtBgCard,
                BorderBrush = WebplayerTheme.FreezeA(26, 255, 255, 255),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            Grid qGrid = new Grid();
            qGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            qGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border qHeader = new Border
            {
                Background = CreateBrush(33, 33, 33),
                Padding = new Thickness(16, 14, 16, 12),
                BorderBrush = WebplayerTheme.FreezeA(24, 255, 255, 255),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            StackPanel hdrStack = new StackPanel();

            DockPanel headerTop = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; // 0.75rem
            TextBlock heading = new TextBlock
            {
                Text = "Up Next",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 14, // 0.875rem
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(heading, Dock.Left);

            Button closeQueueBtn = CreatePlayerIconButton(LucideIcon.X, 15, "Hide Playlist (Q)");
            closeQueueBtn.Width = 24;
            closeQueueBtn.Height = 24;
            closeQueueBtn.Opacity = 0.7;
            closeQueueBtn.Margin = new Thickness(8, 0, 0, 0);
            closeQueueBtn.Click += delegate { TogglePlaylistSidebar(); };
            DockPanel.SetDock(closeQueueBtn, Dock.Right);

            _queueHeaderCount = new TextBlock
            {
                Text = "0 / 0",
                Foreground = TextMuted,
                FontFamily = MonoFont,
                FontSize = 12, // 0.75rem
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(_queueHeaderCount, Dock.Right);
            headerTop.Children.Add(closeQueueBtn);
            headerTop.Children.Add(_queueHeaderCount);
            headerTop.Children.Add(heading);
            hdrStack.Children.Add(headerTop);

            StackPanel modeBar = new StackPanel { Orientation = Orientation.Horizontal };
            _shuffleBtn = CreatePlayerIconButton(LucideIcon.Shuffle, 18, "Shuffle");
            _shuffleBtn.Opacity = 0.6;
            _shuffleBtn.Click += delegate { ToggleShuffleMode(); };

            _loopIcon = new LucideIconControl(LucideIcon.Repeat, 18);
            _loopBtn = CreatePlayerIconButton(_loopIcon, "Loop: Off");
            _loopBtn.Opacity = 0.6;
            _loopBtn.Margin = new Thickness(8, 0, 0, 0); // gap: 0.5rem
            _loopBtn.Click += delegate { CycleLoopMode(); };

            modeBar.Children.Add(_shuffleBtn);
            modeBar.Children.Add(_loopBtn);
            hdrStack.Children.Add(modeBar);

            qHeader.Child = hdrStack;
            Grid.SetRow(qHeader, 0);
            qGrid.Children.Add(qHeader);

            _queueListBox = new ListBox
            {
                ItemsSource = _queueEntries,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0, 4, 0, 4), // 0.25rem 0
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ItemTemplate = CreateQueueItemTemplate()
            };
            _queueListBox.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            _queueListBox.MouseDoubleClick += delegate
            {
                QueueEntry entry = _queueListBox.SelectedItem as QueueEntry;
                if (entry != null) PlayQueueEntry(entry);
            };
            Grid.SetRow(_queueListBox, 1);
            qGrid.Children.Add(_queueListBox);

            _upNextSidebar.Child = qGrid;
        }

        private void ToggleShuffleMode()
        {
            _settings.Shuffle = !_settings.Shuffle;
            _settings.Save();
            if (_queueEntries.Count > 1)
            {
                List<QueueEntry> rest;
                if (_settings.Shuffle)
                {
                    rest = _queueEntries.Where(delegate(QueueEntry q) { return q != _currentQueueEntry; }).OrderBy(delegate(QueueEntry q) { return _rng.Next(); }).ToList();
                }
                else
                {
                    rest = _queueEntries.Where(delegate(QueueEntry q) { return q != _currentQueueEntry; }).OrderBy(delegate(QueueEntry q) { return q.DisplayName; }, StringComparer.OrdinalIgnoreCase).ToList();
                }
                QueueEntry cur = _currentQueueEntry;
                _queueEntries.Clear();
                if (cur != null) _queueEntries.Add(cur);
                foreach (QueueEntry e in rest) _queueEntries.Add(e);
                ReindexQueue();
            }
            if (_isAudioMediaActive && _audioQueueEntries.Count > 1)
            {
                List<AudioQueueEntry> rest;
                if (_settings.Shuffle)
                {
                    rest = _audioQueueEntries.Where(delegate(AudioQueueEntry q) { return q != _currentAudioEntry; }).OrderBy(delegate(AudioQueueEntry q) { return _rng.Next(); }).ToList();
                }
                else
                {
                    rest = _audioQueueEntries.Where(delegate(AudioQueueEntry q) { return q != _currentAudioEntry; }).OrderBy(delegate(AudioQueueEntry q) { return q.DisplayTitle; }, StringComparer.OrdinalIgnoreCase).ToList();
                }
                AudioQueueEntry curA = _currentAudioEntry;
                _audioQueueEntries.Clear();
                if (curA != null) _audioQueueEntries.Add(curA);
                foreach (AudioQueueEntry ae in rest) _audioQueueEntries.Add(ae);
                ReindexAudioQueue();
            }
            UpdateQueueModeButtonStyles();
            ShowToast(_settings.Shuffle ? "Shuffle: ON" : "Shuffle: OFF");
        }

        private void CycleLoopMode()
        {
            _settings.Loop = (LoopMode)(((int)_settings.Loop + 1) % 3);
            _settings.Save();
            UpdateQueueModeButtonStyles();
            ShowToast(FormatLoopLabel());
        }

        private void UpdateQueueModeButtonStyles()
        {
            bool loopActive = _settings.Loop != LoopMode.Off;
            LucideIcon loopKind = _settings.Loop == LoopMode.One ? LucideIcon.Repeat1 : LucideIcon.Repeat;
            string loopTip = FormatLoopLabel();

            if (_shuffleBtn != null)
            {
                _shuffleBtn.Foreground = _settings.Shuffle ? AccentPrimary : Brushes.White;
                _shuffleBtn.Opacity = _settings.Shuffle ? 1.0 : 0.65;
                _shuffleBtn.ToolTip = _settings.Shuffle ? "Shuffle: ON" : "Shuffle: OFF";
            }
            if (_playerShuffleBtn != null)
            {
                _playerShuffleBtn.Foreground = _settings.Shuffle ? AccentPrimary : Brushes.White;
                _playerShuffleBtn.Opacity = _settings.Shuffle ? 1.0 : 0.85;
                _playerShuffleBtn.ToolTip = _settings.Shuffle ? "Shuffle: ON" : "Shuffle: OFF";
            }
            if (_loopBtn != null)
            {
                if (_loopIcon != null) _loopIcon.Kind = loopKind;
                _loopBtn.Foreground = loopActive ? AccentPrimary : Brushes.White;
                _loopBtn.Opacity = loopActive ? 1.0 : 0.65;
                _loopBtn.ToolTip = loopTip;
            }
            if (_playerLoopBtn != null)
            {
                if (_playerLoopIcon != null) _playerLoopIcon.Kind = loopKind;
                _playerLoopBtn.Foreground = loopActive ? AccentPrimary : Brushes.White;
                _playerLoopBtn.Opacity = loopActive ? 1.0 : 0.85;
                _playerLoopBtn.ToolTip = loopTip;
            }
            if (_musicPage != null)
            {
                _musicPage.SyncPlaybackModes(_settings.Shuffle, _settings.Loop, _audioPlaybackRate);
            }
            if (_playlistToggleBtn != null)
            {
                bool queueOn = IsPlaylistVisibleInCurrentMode();
                _playlistToggleBtn.Foreground = queueOn ? AccentPrimary : Brushes.White;
                _playlistToggleBtn.Opacity = queueOn ? 1.0 : 0.85;
                _playlistToggleBtn.ToolTip = queueOn ? "Hide Up Next (Q)" : "Show Up Next (Q)";
            }
        }

        private DataTemplate CreateQueueItemTemplate()
        {
            DataTemplate template = new DataTemplate(typeof(QueueEntry));

            // Exact webplayer UpNextSidebar.module.css (.item + 90px 16:9 thumb + .info)
            FrameworkElementFactory box = new FrameworkElementFactory(typeof(Border));
            box.SetValue(Border.BorderThicknessProperty, new Thickness(2, 0, 0, 0));
            box.SetValue(Border.PaddingProperty, new Thickness(9.6, 7.2, 9.6, 7.2)); // 0.45rem 0.6rem
            box.SetValue(Border.CursorProperty, Cursors.Hand);
            box.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnQueueItemClick));
            box.AddHandler(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(OnQueueItemRightClick));

            Style itemBoxStyle = new Style(typeof(Border));
            itemBoxStyle.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.Transparent));
            itemBoxStyle.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.Transparent));
            Trigger hoverItem = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverItem.Setters.Add(new Setter(Border.BackgroundProperty, BgCardHover));
            itemBoxStyle.Triggers.Add(hoverItem);
            DataTrigger curItem = new DataTrigger { Binding = new Binding("IsCurrent"), Value = true };
            curItem.Setters.Add(new Setter(Border.BackgroundProperty, BgActive));
            curItem.Setters.Add(new Setter(Border.BorderBrushProperty, AccentPrimary));
            itemBoxStyle.Triggers.Add(curItem);
            box.SetValue(FrameworkElement.StyleProperty, itemBoxStyle);

            FrameworkElementFactory row = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory c0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c0.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            FrameworkElementFactory c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            row.AppendChild(c0);
            row.AppendChild(c1);

            // 90x50.6 16:9 thumbnail
            FrameworkElementFactory thumbWrap = new FrameworkElementFactory(typeof(RoundedClipBorder));
            thumbWrap.SetValue(Grid.ColumnProperty, 0);
            thumbWrap.SetValue(Border.WidthProperty, 90.0);
            thumbWrap.SetValue(Border.HeightProperty, 50.6);
            thumbWrap.SetValue(RoundedClipBorder.ClipRadiusProperty, 4.0);
            thumbWrap.SetValue(Border.BackgroundProperty, BgActive);
            thumbWrap.SetValue(Border.MarginProperty, new Thickness(0, 0, 9.6, 0)); // gap: 0.6rem

            FrameworkElementFactory thumbGrid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory thumbImg = new FrameworkElementFactory(typeof(Image));
            thumbImg.SetBinding(Image.SourceProperty, new Binding("Thumbnail"));
            thumbImg.SetValue(Image.StretchProperty, Stretch.UniformToFill);
            thumbGrid.AppendChild(thumbImg);

            // Now playing overlay with tally dot
            FrameworkElementFactory nowOverlay = new FrameworkElementFactory(typeof(Border));
            nowOverlay.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(115, 11, 12, 14)));
            nowOverlay.SetBinding(UIElement.VisibilityProperty, new Binding("IsCurrent") { Converter = new BooleanToVisibilityConverter() });
            FrameworkElementFactory nowDot = new FrameworkElementFactory(typeof(Border));
            nowDot.SetValue(Border.WidthProperty, 8.0);
            nowDot.SetValue(Border.HeightProperty, 8.0);
            nowDot.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            nowDot.SetValue(Border.BackgroundProperty, TallyBrush);
            nowDot.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            nowDot.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Center);
            nowOverlay.AppendChild(nowDot);
            thumbGrid.AppendChild(nowOverlay);

            // Duration chip (0.6rem = 9.6px JetBrains Mono)
            FrameworkElementFactory durChip = new FrameworkElementFactory(typeof(Border));
            durChip.SetValue(Border.BackgroundProperty, WebplayerTheme.FreezeA(209, 0, 0, 0));
            durChip.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            durChip.SetValue(Border.PaddingProperty, new Thickness(4, 1, 4, 1));
            durChip.SetValue(Border.MarginProperty, new Thickness(3));
            durChip.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            durChip.SetValue(Border.VerticalAlignmentProperty, VerticalAlignment.Bottom);
            FrameworkElementFactory durChipTxt = new FrameworkElementFactory(typeof(TextBlock));
            durChipTxt.SetBinding(TextBlock.TextProperty, new Binding("DurationText"));
            durChipTxt.SetValue(TextBlock.ForegroundProperty, TextPrimary);
            durChipTxt.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            durChipTxt.SetValue(TextBlock.FontSizeProperty, 9.6); // 0.6rem
            durChip.AppendChild(durChipTxt);
            thumbGrid.AppendChild(durChip);

            thumbWrap.AppendChild(thumbGrid);
            row.AppendChild(thumbWrap);

            // Text info stack (queue num 0.62rem, single-line title 0.8rem, duration • size 0.62rem)
            FrameworkElementFactory textStack = new FrameworkElementFactory(typeof(StackPanel));
            textStack.SetValue(Grid.ColumnProperty, 1);
            textStack.SetValue(StackPanel.VerticalAlignmentProperty, VerticalAlignment.Top);
            textStack.SetValue(StackPanel.MarginProperty, new Thickness(0, 1.6, 0, 0)); // padding-top: 0.1rem

            FrameworkElementFactory idxText = new FrameworkElementFactory(typeof(TextBlock));
            idxText.SetBinding(TextBlock.TextProperty, new Binding("IndexFormatted"));
            idxText.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            idxText.SetValue(TextBlock.FontSizeProperty, 9.92); // 0.62rem
            Style idxStyle = new Style(typeof(TextBlock));
            idxStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, TextMuted));
            DataTrigger idxCur = new DataTrigger { Binding = new Binding("IsCurrent"), Value = true };
            idxCur.Setters.Add(new Setter(TextBlock.ForegroundProperty, AccentPrimary));
            idxStyle.Triggers.Add(idxCur);
            idxText.SetValue(FrameworkElement.StyleProperty, idxStyle);
            textStack.AppendChild(idxText);

            FrameworkElementFactory nameTxt = new FrameworkElementFactory(typeof(TextBlock));
            nameTxt.SetBinding(TextBlock.TextProperty, new Binding("DisplayName"));
            nameTxt.SetBinding(FrameworkElement.ToolTipProperty, new Binding("DisplayName"));
            nameTxt.SetValue(TextBlock.FontFamilyProperty, BodyFont);
            nameTxt.SetValue(TextBlock.FontSizeProperty, 12.8); // 0.8rem
            nameTxt.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium);
            nameTxt.SetValue(TextBlock.LineHeightProperty, 16.64); // 1.3
            nameTxt.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
            nameTxt.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            nameTxt.SetValue(TextBlock.MarginProperty, new Thickness(0, 2.4, 0, 2.4)); // gap: 0.15rem
            Style nameStyle = new Style(typeof(TextBlock));
            nameStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, TextPrimary));
            DataTrigger nameCur = new DataTrigger { Binding = new Binding("IsCurrent"), Value = true };
            nameCur.Setters.Add(new Setter(TextBlock.ForegroundProperty, AccentPrimary));
            nameStyle.Triggers.Add(nameCur);
            nameTxt.SetValue(FrameworkElement.StyleProperty, nameStyle);
            textStack.AppendChild(nameTxt);

            FrameworkElementFactory metaStack = new FrameworkElementFactory(typeof(StackPanel));
            metaStack.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            FrameworkElementFactory durTxt = new FrameworkElementFactory(typeof(TextBlock));
            durTxt.SetBinding(TextBlock.TextProperty, new Binding("DurationText"));
            durTxt.SetValue(TextBlock.ForegroundProperty, TextMuted);
            durTxt.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            durTxt.SetValue(TextBlock.FontSizeProperty, 9.92); // 0.62rem
            metaStack.AppendChild(durTxt);

            FrameworkElementFactory dotSep = new FrameworkElementFactory(typeof(TextBlock));
            dotSep.SetValue(TextBlock.TextProperty, "  ");
            dotSep.SetValue(TextBlock.ForegroundProperty, TextMuted);
            dotSep.SetValue(TextBlock.FontSizeProperty, 9.92);
            metaStack.AppendChild(dotSep);

            FrameworkElementFactory sizeTxt = new FrameworkElementFactory(typeof(TextBlock));
            sizeTxt.SetBinding(TextBlock.TextProperty, new Binding("FileSizeText"));
            sizeTxt.SetValue(TextBlock.ForegroundProperty, TextMuted);
            sizeTxt.SetValue(TextBlock.FontFamilyProperty, MonoFont);
            sizeTxt.SetValue(TextBlock.FontSizeProperty, 9.92); // 0.62rem
            metaStack.AppendChild(sizeTxt);

            textStack.AppendChild(metaStack);
            row.AppendChild(textStack);

            box.AppendChild(row);
            template.VisualTree = box;
            return template;
        }

        private void BuildSettingsModal()
        {
            // Exact webplayer SettingsModal.tsx + SettingsModal.module.css
            _settingsOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(153, 0, 0, 0)), // rgba(0,0,0,0.6)
                Visibility = Visibility.Collapsed
            };
            _settingsOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _settingsOverlay) CloseSettingsModal();
            };

            Border modal = new Border
            {
                Width = 500, // max-width: 500px
                MaxHeight = 680,
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), // --radius-lg
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true
            };

            Grid mGrid = new Grid();
            mGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border header = new Border
            {
                Background = BgDeep,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 16, 24, 16) // 1rem 1.5rem
            };
            DockPanel hDock = new DockPanel();
            TextBlock title = new TextBlock
            {
                Text = "Settings",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 20, // 1.25rem
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);

            Button closeBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.X, 20),
                Template = CreateRoundIconTemplate(4, BgCardHover),
                Foreground = TallyBrush,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Width = 28,
                Height = 28,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            closeBtn.Click += delegate { CloseSettingsModal(); };
            DockPanel.SetDock(closeBtn, Dock.Right);
            hDock.Children.Add(closeBtn);
            hDock.Children.Add(title);
            header.Child = hDock;
            Grid.SetRow(header, 0);
            mGrid.Children.Add(header);

            ScrollViewer contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(24) // 1.5rem
            };
            StackPanel content = new StackPanel();

            // TMDB Integration Section (matching webplayer SettingsModal.tsx)
            content.Children.Add(CreateSettingsHeading("TMDB Integration"));
            content.Children.Add(new TextBlock
            {
                Text = "Enter your TMDB API Key to fetch folder covers.",
                Foreground = TallyBrush, // .sectionSub: color var(--tally)
                FontFamily = BodyFont,
                FontSize = 13.6, // 0.85rem
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 8)
            });

            Grid tmdbRow = new Grid { Margin = new Thickness(0, 0, 0, 32) }; // gap: 2rem
            tmdbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tmdbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _tmdbApiKeyBox = new TextBox
            {
                Text = _settings.TmdbApiKey ?? string.Empty,
                Background = BgDeep,
                Foreground = TextPrimary,
                CaretBrush = AccentPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                FontFamily = BodyFont,
                FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_tmdbApiKeyBox, 0);

            Button saveTmdbBtn = CreateNavButton("Save", "Save TMDB API Key");
            saveTmdbBtn.Background = BgCardHover;
            saveTmdbBtn.FontFamily = BodyFont;
            saveTmdbBtn.FontSize = 14.4; // 0.9rem
            saveTmdbBtn.FontWeight = FontWeights.Medium;
            saveTmdbBtn.Margin = new Thickness(8, 0, 0, 0);
            saveTmdbBtn.Padding = new Thickness(14, 10, 14, 10);
            saveTmdbBtn.Click += delegate
            {
                _settings.TmdbApiKey = (_tmdbApiKeyBox.Text ?? string.Empty).Trim();
                _settings.Save();
                ShowToast("TMDB API Key saved!");
            };
            Grid.SetColumn(saveTmdbBtn, 1);

            tmdbRow.Children.Add(_tmdbApiKeyBox);
            tmdbRow.Children.Add(saveTmdbBtn);
            content.Children.Add(tmdbRow);

            // Appearance Section
            content.Children.Add(CreateSettingsHeading("Appearance"));
            _autoHideNavChk = new CheckBox
            {
                Content = "Auto-hide Navigation (Hover left edge to show)",
                IsChecked = _settings.AutoHideNav,
                Margin = new Thickness(0, 12, 0, 12)
            };
            _autoHideNavChk.Checked += delegate { _settings.AutoHideNav = true; _settings.Save(); ApplyAutoHideNavSetting(); };
            _autoHideNavChk.Unchecked += delegate { _settings.AutoHideNav = false; _settings.Save(); ApplyAutoHideNavSetting(); };
            content.Children.Add(_autoHideNavChk);

            _inAppPipChk = new CheckBox
            {
                Content = "Show In-App Mini Player when returning to Home",
                IsChecked = _settings.InAppPip,
                Margin = new Thickness(0, 0, 0, 12)
            };
            _inAppPipChk.Checked += delegate { _settings.InAppPip = true; _inAppPipEnabled = true; _settings.Save(); };
            _inAppPipChk.Unchecked += delegate { _settings.InAppPip = false; _inAppPipEnabled = false; _settings.Save(); UpdateInAppPipVisibility(); };
            content.Children.Add(_inAppPipChk);

            _showTmdbEpChk = new CheckBox
            {
                Content = "Show TMDB Episode Names & Covers instead of local data",
                IsChecked = _settings.ShowTmdbEpisodeNames,
                Margin = new Thickness(0, 0, 0, 32)
            };
            _showTmdbEpChk.Checked += delegate
            {
                _settings.ShowTmdbEpisodeNames = true;
                _settings.Save();
                if (_isLibraryPageOpen && !string.IsNullOrEmpty(_currentLibraryFolder)) RefreshLibraryPage();
            };
            _showTmdbEpChk.Unchecked += delegate
            {
                _settings.ShowTmdbEpisodeNames = false;
                _settings.Save();
                if (_isLibraryPageOpen && !string.IsNullOrEmpty(_currentLibraryFolder)) RefreshLibraryPage();
            };
            content.Children.Add(_showTmdbEpChk);

            // Playback & 2x Boost Hotkey Section
            content.Children.Add(CreateSettingsHeading("Playback & Boost"));
            DockPanel keyRow = new DockPanel { Margin = new Thickness(0, 12, 0, 32) };
            TextBlock keyDesc = new TextBlock
            {
                Text = "Temporary 2x speed hold key",
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 13.6,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(keyDesc, Dock.Left);

            _hotkey2xBtn = CreateNavButton(Format2xKeyLabel(), "Click and press any key to bind Hold-to-2x");
            _hotkey2xBtn.FontFamily = MonoFont;
            _hotkey2xBtn.FontSize = 12;
            _hotkey2xBtn.Click += delegate
            {
                _capturing2xKey = true;
                _hotkey2xBtn.Content = "Press any key...";
                _hotkey2xBtn.Background = AccentPrimary;
                _hotkey2xBtn.Foreground = AccentText;
                _hotkey2xBtn.BorderBrush = AccentPrimary;
            };
            DockPanel.SetDock(_hotkey2xBtn, Dock.Right);
            keyRow.Children.Add(_hotkey2xBtn);
            keyRow.Children.Add(keyDesc);
            content.Children.Add(keyRow);

            // Sources Section
            content.Children.Add(CreateSettingsHeading("Sources"));
            content.Children.Add(new TextBlock
            {
                Text = "Folders you have added to your library.",
                Foreground = TallyBrush, // .sectionSub: color var(--tally)
                FontFamily = BodyFont,
                FontSize = 13.6, // 0.85rem
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 12)
            });

            _settingsSourcesList = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 8)
            };
            content.Children.Add(_settingsSourcesList);

            StackPanel addBtnContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            addBtnContent.Children.Add(new LucideIconControl(LucideIcon.Plus, 16) { Margin = new Thickness(0, 0, 8, 0) });
            addBtnContent.Children.Add(new TextBlock
            {
                Text = "Add Folder",
                FontFamily = BodyFont,
                FontSize = 14.4, // 0.9rem
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            });
            Button addFolderBtn = CreateNavButton(string.Empty, "Add a video folder source");
            addFolderBtn.Content = addBtnContent;
            addFolderBtn.Background = BgCardHover;
            addFolderBtn.Padding = new Thickness(12, 12, 12, 12); // 0.75rem
            addFolderBtn.Margin = new Thickness(0, 0, 0, 28);
            addFolderBtn.Click += delegate { PromptAddFolder(); };
            content.Children.Add(addFolderBtn);

            // Dedicated Music Folders Section
            content.Children.Add(CreateSettingsHeading("Music Folders"));
            content.Children.Add(new TextBlock
            {
                Text = "Extra audio folders scanned alongside your library sources.",
                Foreground = TallyBrush,
                FontFamily = BodyFont,
                FontSize = 13.6,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 12)
            });

            _settingsMusicSourcesList = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 8)
            };
            content.Children.Add(_settingsMusicSourcesList);

            StackPanel addMusicBtnContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            addMusicBtnContent.Children.Add(new LucideIconControl(LucideIcon.Music, 16) { Margin = new Thickness(0, 0, 8, 0) });
            addMusicBtnContent.Children.Add(new TextBlock
            {
                Text = "Add Music Folder",
                FontFamily = BodyFont,
                FontSize = 14.4,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            });
            Button addMusicFolderBtn = CreateNavButton(string.Empty, "Add a dedicated music folder source");
            addMusicFolderBtn.Content = addMusicBtnContent;
            addMusicFolderBtn.Background = BgCardHover;
            addMusicFolderBtn.Padding = new Thickness(12, 12, 12, 12);
            addMusicFolderBtn.Margin = new Thickness(0, 0, 0, 32);
            addMusicFolderBtn.Click += delegate { PromptAddMusicFolder(); };
            content.Children.Add(addMusicFolderBtn);

            // Keyboard Shortcuts Table (matching SettingsModal.tsx)
            content.Children.Add(CreateSettingsHeading("Keyboard Shortcuts"));
            StackPanel shortcutList = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            AddShortcutRow(shortcutList, "Space / K", "Play / Pause");
            AddShortcutRow(shortcutList, "F", "Fullscreen");
            AddShortcutRow(shortcutList, "Q", "Toggle Playlist");
            AddShortcutRow(shortcutList, "M", "Mute / Unmute");
            AddShortcutRow(shortcutList, "↑ / ↓", "Volume Up / Down");
            AddShortcutRow(shortcutList, "← / →", "Seek backward / forward 5s");
            AddShortcutRow(shortcutList, "J / L", "Seek backward / forward 10s");
            AddShortcutRow(shortcutList, "Shift + L", "Cycle loop mode");
            AddShortcutRow(shortcutList, "P / N", "Previous / Next video");
            AddShortcutRow(shortcutList, "< / > (Shift + , / .)", "Decrease / Increase speed");
            AddShortcutRow(shortcutList, "S (Hold)", "Temporary 2x speed boost");
            AddShortcutRow(shortcutList, "0 – 9", "Seek to 0% – 90%");
            AddShortcutRow(shortcutList, "Shift + P", "Pop-Out PiP window");
            content.Children.Add(shortcutList);

            contentScroll.Content = content;
            Grid.SetRow(contentScroll, 1);
            mGrid.Children.Add(contentScroll);

            modal.Child = mGrid;
            _settingsOverlay.Child = modal;
        }

        private TextBlock CreateSettingsHeading(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = TextPrimary,
                FontFamily = BodyFont, // .sectionTitle inherits Inter
                FontSize = 16, // 1rem
                FontWeight = FontWeights.SemiBold
            };
        }

        private void AddShortcutRow(StackPanel parent, string keyText, string actionText)
        {
            Border rowBorder = new Border
            {
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 8, 0, 8) // 0.5rem 0
            };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) }); // 45% of ~452px
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border kbd = new Border
            {
                Background = BgDeep,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6.4, 2.4, 6.4, 2.4), // 0.15rem 0.4rem
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock
                {
                    Text = keyText,
                    Foreground = TextPrimary,
                    FontFamily = MonoFont,
                    FontSize = 12 // 0.75rem
                }
            };
            Grid.SetColumn(kbd, 0);

            TextBlock desc = new TextBlock
            {
                Text = actionText,
                Foreground = TextPrimary, // .shortcutsTable td: color var(--text)
                FontFamily = BodyFont,
                FontSize = 13.6, // 0.85rem
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(desc, 1);

            g.Children.Add(kbd);
            g.Children.Add(desc);
            rowBorder.Child = g;
            parent.Children.Add(rowBorder);
        }

        private void OpenSettingsModal()
        {
            if (_settingsOverlay == null)
            {
                BuildSettingsModal();
                _rootGrid.Children.Add(_settingsOverlay);
            }
            if (_tmdbApiKeyBox != null) _tmdbApiKeyBox.Text = _settings.TmdbApiKey ?? string.Empty;
            if (_showTmdbEpChk != null) _showTmdbEpChk.IsChecked = _settings.ShowTmdbEpisodeNames;
            RefreshSettingsSourcesList();
            RefreshSettingsMusicSourcesList();
            _hotkey2xBtn.Content = Format2xKeyLabel();
            _settingsOverlay.Visibility = Visibility.Visible;
        }

        private void RefreshSettingsSourcesList()
        {
            if (_settingsSourcesList == null) return;
            _settingsSourcesList.Children.Clear();

            if (_settings.Sources.Count == 0)
            {
                _settingsSourcesList.Children.Add(new TextBlock
                {
                    Text = "No sources added.",
                    Foreground = TallyBrush, // .emptySources
                    FontFamily = BodyFont,
                    FontSize = 14.4, // 0.9rem
                    FontStyle = FontStyles.Italic,
                    Padding = new Thickness(0, 8, 0, 8)
                });
                return;
            }

            foreach (string sourcePath in _settings.Sources)
            {
                string capturedPath = sourcePath;
                bool exists = Directory.Exists(capturedPath);

                Border rowCard = new Border
                {
                    Background = BgDeep,
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8), // --radius-md
                    Padding = new Thickness(16, 12, 16, 12), // 0.75rem 1rem
                    Margin = new Thickness(0, 0, 0, 8)
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock sourceNameTxt = new TextBlock
                {
                    Text = capturedPath,
                    Foreground = exists ? TextPrimary : TallyBrush,
                    FontFamily = MonoFont,
                    FontSize = 12.8, // 0.8rem
                    TextWrapping = TextWrapping.Wrap,
                    ToolTip = capturedPath,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid.SetColumn(sourceNameTxt, 0);
                g.Children.Add(sourceNameTxt);

                Button removeBtn = new Button
                {
                    Content = new LucideIconControl(LucideIcon.Trash2, 16),
                    Template = CreateRoundIconTemplate(4, WebplayerTheme.FreezeA(26, 255, 77, 79)),
                    ToolTip = "Remove source",
                    Background = Brushes.Transparent,
                    Foreground = WebplayerTheme.RemoveRed,
                    Width = 26,
                    Height = 26,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                removeBtn.Click += delegate { RemoveSource(capturedPath); };
                Grid.SetColumn(removeBtn, 1);
                g.Children.Add(removeBtn);

                rowCard.Child = g;
                _settingsSourcesList.Children.Add(rowCard);
            }

            RefreshSettingsMusicSourcesList();
        }

        private void RefreshSettingsMusicSourcesList()
        {
            if (_settingsMusicSourcesList == null) return;
            _settingsMusicSourcesList.Children.Clear();

            if (_settings.MusicSources.Count == 0)
            {
                _settingsMusicSourcesList.Children.Add(new TextBlock
                {
                    Text = "No extra music folders added (library sources are still scanned for audio).",
                    Foreground = TextMuted,
                    FontFamily = BodyFont,
                    FontSize = 13.0,
                    FontStyle = FontStyles.Italic,
                    TextWrapping = TextWrapping.Wrap,
                    Padding = new Thickness(0, 6, 0, 8)
                });
                return;
            }

            foreach (string sourcePath in _settings.MusicSources)
            {
                string capturedPath = sourcePath;
                bool exists = Directory.Exists(capturedPath);

                Border rowCard = new Border
                {
                    Background = BgDeep,
                    BorderBrush = BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16, 12, 16, 12),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock sourceNameTxt = new TextBlock
                {
                    Text = capturedPath,
                    Foreground = exists ? TextPrimary : TallyBrush,
                    FontFamily = MonoFont,
                    FontSize = 12.8,
                    TextWrapping = TextWrapping.Wrap,
                    ToolTip = capturedPath,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid.SetColumn(sourceNameTxt, 0);
                g.Children.Add(sourceNameTxt);

                Button removeBtn = new Button
                {
                    Content = new LucideIconControl(LucideIcon.Trash2, 16),
                    Template = CreateRoundIconTemplate(4, WebplayerTheme.FreezeA(26, 255, 77, 79)),
                    ToolTip = "Remove music folder",
                    Background = Brushes.Transparent,
                    Foreground = WebplayerTheme.RemoveRed,
                    Width = 26,
                    Height = 26,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                removeBtn.Click += delegate { RemoveMusicSource(capturedPath); };
                Grid.SetColumn(removeBtn, 1);
                g.Children.Add(removeBtn);

                rowCard.Child = g;
                _settingsMusicSourcesList.Children.Add(rowCard);
            }
        }

        private void CloseSettingsModal()
        {
            _capturing2xKey = false;
            _hotkey2xBtn.Content = Format2xKeyLabel();
            _hotkey2xBtn.Background = BgCard;
            _hotkey2xBtn.Foreground = TextPrimary;
            _hotkey2xBtn.BorderBrush = BorderSubtle;
            _settingsOverlay.Visibility = Visibility.Collapsed;
        }

        private void BuildPropertiesModal()
        {
            // Exact VideoCard.tsx Properties Modal
            _propertiesOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(178, 0, 0, 0)), // rgba(0,0,0,0.7)
                Visibility = Visibility.Collapsed
            };
            _propertiesOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _propertiesOverlay) _propertiesOverlay.Visibility = Visibility.Collapsed;
            };

            Border modal = new Border
            {
                Width = 450,
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true
            };

            StackPanel rootStack = new StackPanel();

            Border hdrBorder = new Border
            {
                Background = WebplayerTheme.FreezeA(5, 255, 255, 255),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 16, 20, 16)
            };
            DockPanel top = new DockPanel();
            StackPanel hdrTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            hdrTitleRow.Children.Add(new LucideIconControl(LucideIcon.Info, 18) { Foreground = AccentPrimary, Margin = new Thickness(0, 0, 8, 0) });
            _propTitleText = new TextBlock
            {
                Text = "Video Properties",
                Foreground = TextPrimary,
                FontFamily = BodyFont,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            hdrTitleRow.Children.Add(_propTitleText);
            DockPanel.SetDock(hdrTitleRow, Dock.Left);

            Button closeBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.X, 18),
                Template = CreateRoundIconTemplate(4, BgCardHover),
                Foreground = TextMuted,
                Background = Brushes.Transparent,
                Width = 26,
                Height = 26,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            closeBtn.Click += delegate { _propertiesOverlay.Visibility = Visibility.Collapsed; };
            DockPanel.SetDock(closeBtn, Dock.Right);
            top.Children.Add(closeBtn);
            top.Children.Add(hdrTitleRow);
            hdrBorder.Child = top;

            _propDetailsText = new TextBlock
            {
                Foreground = TextPrimary,
                FontFamily = MonoFont,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Padding = new Thickness(20)
            };

            Border footBorder = new Border
            {
                Background = WebplayerTheme.FreezeA(5, 255, 255, 255),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 16, 20, 16)
            };
            Button closeFooterBtn = new Button
            {
                Content = "Close",
                Background = AccentPrimary,
                Foreground = Brushes.White,
                BorderBrush = AccentPrimary,
                BorderThickness = new Thickness(1),
                FontFamily = BodyFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(16, 8, 16, 8),
                HorizontalAlignment = HorizontalAlignment.Right,
                Cursor = Cursors.Hand
            };
            closeFooterBtn.Click += delegate { _propertiesOverlay.Visibility = Visibility.Collapsed; };
            footBorder.Child = closeFooterBtn;

            rootStack.Children.Add(hdrBorder);
            rootStack.Children.Add(_propDetailsText);
            rootStack.Children.Add(footBorder);
            modal.Child = rootStack;
            _propertiesOverlay.Child = modal;
        }

        private void ShowPropertiesModal(VideoItem item)
        {
            if (item == null) return;
            if (_propertiesOverlay == null)
            {
                BuildPropertiesModal();
                _rootGrid.Children.Add(_propertiesOverlay);
            }
            _propTitleText.Text = item.DisplayName;
            _propDetailsText.Text = string.Format(
                "File:      {0}\nFormat:    {1}\nDuration:  {2}\nSize:      {3}\nModified:  {4:yyyy-MM-dd HH:mm}\nPath:      {5}",
                item.FileName,
                item.Extension,
                item.DurationText,
                item.FileSizeText,
                item.ModifiedTime,
                item.FilePath);
            _propertiesOverlay.Visibility = Visibility.Visible;
        }

        private void BuildDeleteConfirmModal()
        {
            _deleteConfirmOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(178, 0, 0, 0)),
                Visibility = Visibility.Collapsed
            };
            _deleteConfirmOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _deleteConfirmOverlay) CloseDeleteConfirmModal();
            };

            Border modal = new Border
            {
                Width = 440,
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true
            };

            StackPanel rootStack = new StackPanel();

            Border hdrBorder = new Border
            {
                Background = WebplayerTheme.FreezeA(5, 255, 255, 255),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 16, 20, 16)
            };
            DockPanel top = new DockPanel();
            StackPanel hdrTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            hdrTitleRow.Children.Add(new LucideIconControl(LucideIcon.Trash2, 18) { Foreground = WebplayerTheme.RemoveRed, Margin = new Thickness(0, 0, 8, 0) });
            _deleteConfirmTitle = new TextBlock
            {
                Text = "Delete Video",
                Foreground = TextPrimary,
                FontFamily = DisplayFont,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            hdrTitleRow.Children.Add(_deleteConfirmTitle);
            DockPanel.SetDock(hdrTitleRow, Dock.Left);

            Button closeBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.X, 18),
                Template = CreateRoundIconTemplate(4, BgCardHover),
                Foreground = TextMuted,
                Background = Brushes.Transparent,
                Width = 26,
                Height = 26,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            closeBtn.Click += delegate { CloseDeleteConfirmModal(); };
            DockPanel.SetDock(closeBtn, Dock.Right);
            top.Children.Add(closeBtn);
            top.Children.Add(hdrTitleRow);
            hdrBorder.Child = top;

            StackPanel bodyStack = new StackPanel { Margin = new Thickness(20, 18, 20, 20) };
            _deleteConfirmMessage = new TextBlock
            {
                Foreground = TextPrimary,
                FontFamily = BodyFont,
                FontSize = 14,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap
            };
            _deleteConfirmSubtext = new TextBlock
            {
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 12.5,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            bodyStack.Children.Add(_deleteConfirmMessage);
            bodyStack.Children.Add(_deleteConfirmSubtext);

            Border footBorder = new Border
            {
                Background = WebplayerTheme.FreezeA(5, 255, 255, 255),
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 14, 20, 14)
            };
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button cancelBtn = CreateNavButton("Cancel", "Keep video");
            cancelBtn.FontFamily = BodyFont;
            cancelBtn.FontSize = 13.5;
            cancelBtn.Padding = new Thickness(16, 8, 16, 8);
            cancelBtn.Click += delegate { CloseDeleteConfirmModal(); };

            _deleteConfirmActionBtn = new Button
            {
                Content = "Move to Recycle Bin",
                Background = WebplayerTheme.RemoveRed,
                Foreground = Brushes.White,
                BorderBrush = WebplayerTheme.RemoveRed,
                BorderThickness = new Thickness(1),
                FontFamily = BodyFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(10, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            _deleteConfirmActionBtn.Click += delegate
            {
                string path = _pendingDeletePath;
                bool perm = _pendingDeletePermanent;
                CloseDeleteConfirmModal();
                ExecuteDeleteFileByPath(path, perm);
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(_deleteConfirmActionBtn);
            footBorder.Child = btnRow;

            rootStack.Children.Add(hdrBorder);
            rootStack.Children.Add(bodyStack);
            rootStack.Children.Add(footBorder);
            modal.Child = rootStack;
            _deleteConfirmOverlay.Child = modal;
        }

        private void CloseDeleteConfirmModal()
        {
            _pendingDeletePath = null;
            _pendingDeletePermanent = false;
            if (_deleteConfirmOverlay != null)
            {
                _deleteConfirmOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void BuildTmdbSyncModal()
        {
            _tmdbSyncOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(204, 0, 0, 0)), // rgba(0,0,0,0.8)
                Visibility = Visibility.Collapsed
            };
            _tmdbSyncOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _tmdbSyncOverlay) _tmdbSyncOverlay.Visibility = Visibility.Collapsed;
            };

            Border modal = new Border
            {
                Width = 800, // max-width: 800px
                MaxHeight = 640,
                Margin = new Thickness(24),
                Background = WebplayerTheme.TmdbModalBg, // #1C1D21
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid mGrid = new Grid();
            mGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            TextBlock title = new TextBlock
            {
                Text = "Sync Cover",
                Foreground = TextPrimary,
                FontFamily = BodyFont,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);

            Button closeBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.X, 24),
                Template = CreateRoundIconTemplate(4, BgCardHover),
                Foreground = TextMuted,
                Background = Brushes.Transparent,
                Width = 30,
                Height = 30,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            closeBtn.Click += delegate { _tmdbSyncOverlay.Visibility = Visibility.Collapsed; };
            DockPanel.SetDock(closeBtn, Dock.Right);
            hdr.Children.Add(closeBtn);
            hdr.Children.Add(title);
            Grid.SetRow(hdr, 0);
            mGrid.Children.Add(hdr);

            Grid searchRow = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _tmdbSearchBox = new TextBox
            {
                Background = BgDeep,
                Foreground = Brushes.White,
                CaretBrush = AccentPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                FontFamily = BodyFont,
                FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _tmdbSearchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    RunTmdbSearch();
                }
            };
            Grid.SetColumn(_tmdbSearchBox, 0);

            Button searchBtn = CreateAccentButton(string.Empty, "Search TMDB");
            searchBtn.Content = new LucideIconControl(LucideIcon.Search, 18);
            searchBtn.Foreground = Brushes.White;
            searchBtn.Margin = new Thickness(8, 0, 0, 0);
            searchBtn.Padding = new Thickness(16, 8, 16, 8);
            searchBtn.Click += delegate { RunTmdbSearch(); };
            Grid.SetColumn(searchBtn, 1);

            searchRow.Children.Add(_tmdbSearchBox);
            searchRow.Children.Add(searchBtn);
            Grid.SetRow(searchRow, 1);
            mGrid.Children.Add(searchRow);

            _tmdbStatusText = new TextBlock
            {
                Foreground = TextMuted,
                FontFamily = BodyFont,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 16),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_tmdbStatusText, 2);
            mGrid.Children.Add(_tmdbStatusText);

            ScrollViewer resScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _tmdbResultsGrid = new WrapPanel { Orientation = Orientation.Horizontal };
            resScroll.Content = _tmdbResultsGrid;
            Grid.SetRow(resScroll, 3);
            mGrid.Children.Add(resScroll);

            modal.Child = mGrid;
            _tmdbSyncOverlay.Child = modal;
        }

        private void OpenTmdbSyncModal(LibraryFolderItem folderItem)
        {
            if (folderItem == null) return;
            if (_tmdbSyncOverlay == null)
            {
                BuildTmdbSyncModal();
                _rootGrid.Children.Add(_tmdbSyncOverlay);
            }
            _tmdbTargetFolder = folderItem;
            _tmdbSearchBox.Text = folderItem.FolderName ?? string.Empty;
            _tmdbResultsGrid.Children.Clear();
            _tmdbStatusText.Visibility = Visibility.Collapsed;
            _tmdbSyncOverlay.Visibility = Visibility.Visible;
            _tmdbSearchBox.Focus();
            _tmdbSearchBox.SelectAll();
            if (!string.IsNullOrWhiteSpace(_tmdbSearchBox.Text))
            {
                RunTmdbSearch();
            }
        }

        private void RunTmdbSearch()
        {
            string query = (_tmdbSearchBox.Text ?? string.Empty).Trim();
            _tmdbResultsGrid.Children.Clear();
            _tmdbStatusText.Foreground = TextMuted;
            _tmdbStatusText.Text = "Searching...";
            _tmdbStatusText.Visibility = Visibility.Visible;

            _tmdbService.SearchMultiAsync(_settings.TmdbApiKey, query, delegate(List<TmdbMediaResult> results, string err)
            {
                if (_tmdbSyncOverlay.Visibility != Visibility.Visible) return;

                if (!string.IsNullOrEmpty(err))
                {
                    _tmdbStatusText.Foreground = TallyBrush;
                    _tmdbStatusText.Text = err;
                    _tmdbStatusText.Visibility = Visibility.Visible;
                    return;
                }

                _tmdbStatusText.Visibility = Visibility.Collapsed;
                foreach (TmdbMediaResult res in results)
                {
                    TmdbMediaResult capturedRes = res;
                    RoundedClipBorder card = new RoundedClipBorder
                    {
                        Width = 132,
                        Margin = new Thickness(0, 0, 12, 14),
                        Background = BgDeep,
                        BorderBrush = BorderSubtle,
                        BorderThickness = new Thickness(1),
                        ClipRadius = 8.0,
                        Cursor = Cursors.Hand
                    };
                    card.MouseEnter += delegate { card.BorderBrush = AccentPrimary; };
                    card.MouseLeave += delegate { card.BorderBrush = BorderSubtle; };

                    StackPanel st = new StackPanel();
                    Grid imgWrap = new Grid
                    {
                        Height = 192,
                        Background = BgActive
                    };
                    Image poster = new Image { Stretch = Stretch.UniformToFill };
                    imgWrap.Children.Add(poster);

                    Border typeBadge = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(210, 11, 12, 14)),
                        CornerRadius = new CornerRadius(3),
                        Padding = new Thickness(5, 2, 5, 2),
                        Margin = new Thickness(5),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top,
                        Child = new TextBlock
                        {
                            Text = capturedRes.TypeLabel,
                            Foreground = AccentPrimary,
                            FontFamily = MonoFont,
                            FontSize = 9.5,
                            FontWeight = FontWeights.Bold
                        }
                    };
                    imgWrap.Children.Add(typeBadge);
                    st.Children.Add(imgWrap);

                    string caption = string.IsNullOrEmpty(capturedRes.YearText)
                        ? capturedRes.Title
                        : string.Format("{0} ({1})", capturedRes.Title, capturedRes.YearText);
                    st.Children.Add(new TextBlock
                    {
                        Text = caption,
                        ToolTip = caption,
                        Foreground = TextPrimary,
                        FontFamily = BodyFont,
                        FontSize = 12,
                        Padding = new Thickness(8),
                        TextAlignment = TextAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    card.Child = st;
                    _tmdbService.LoadImageAsync(capturedRes.PosterPath, "w300", delegate(System.Windows.Media.Imaging.BitmapSource bmp)
                    {
                        if (bmp != null) poster.Source = bmp;
                    });

                    card.MouseLeftButtonUp += delegate
                    {
                        if (_tmdbTargetFolder == null) return;
                        LibraryFolderItem targetFolder = _tmdbTargetFolder;
                        _tmdbStatusText.Foreground = AccentPrimary;
                        _tmdbStatusText.Text = "Applying cover & metadata...";
                        _tmdbStatusText.Visibility = Visibility.Visible;

                        _tmdbService.FetchTvDetailsAndBuildMetaAsync(_settings.TmdbApiKey, capturedRes, delegate(TmdbFolderMeta meta)
                        {
                            _tmdbService.SaveFolderMeta(targetFolder.FolderPath, meta);
                            if (meta.IsTv && _settings.GetFolderCategory(targetFolder.FolderPath) == FolderCategory.General)
                            {
                                _settings.SetFolderCategory(targetFolder.FolderPath, FolderCategory.Series);
                                _settings.Save();
                                targetFolder.Category = FolderCategory.Series;
                            }
                            else if (!meta.IsTv && _settings.GetFolderCategory(targetFolder.FolderPath) == FolderCategory.General)
                            {
                                _settings.SetFolderCategory(targetFolder.FolderPath, FolderCategory.Movies);
                                _settings.Save();
                                targetFolder.Category = FolderCategory.Movies;
                            }

                            _tmdbService.LoadImageAsync(meta.PosterPath, "w500", delegate(System.Windows.Media.Imaging.BitmapSource coverBmp)
                            {
                                if (coverBmp != null) targetFolder.PreviewThumbnail = coverBmp;
                            });

                            _tmdbSyncOverlay.Visibility = Visibility.Collapsed;
                            ShowToast("Synced cover: " + meta.Title);
                            if (_isLibraryPageOpen) RefreshLibraryPage();
                        });
                    };

                    _tmdbResultsGrid.Children.Add(card);
                }
            });
        }

        private void BuildAssignEpisodeModal()
        {
            _assignEpOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(175, 0, 0, 0)),
                Visibility = Visibility.Collapsed
            };
            _assignEpOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _assignEpOverlay) _assignEpOverlay.Visibility = Visibility.Collapsed;
            };

            Border modal = new Border
            {
                Width = 340,
                Background = BgPanel,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            StackPanel st = new StackPanel();
            DockPanel hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            TextBlock title = new TextBlock
            {
                Text = "Assign Season / Ep",
                Foreground = TextPrimary,
                FontFamily = BodyFont,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);
            Button closeBtn = new Button
            {
                Content = new LucideIconControl(LucideIcon.X, 18),
                Template = CreateRoundIconTemplate(4, BgCardHover),
                Foreground = TextMuted,
                Background = Brushes.Transparent,
                Width = 26,
                Height = 26,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            closeBtn.Click += delegate { _assignEpOverlay.Visibility = Visibility.Collapsed; };
            DockPanel.SetDock(closeBtn, Dock.Right);
            hdr.Children.Add(closeBtn);
            hdr.Children.Add(title);
            st.Children.Add(hdr);

            Grid inputGrid = new Grid { Margin = new Thickness(0, 4, 0, 16) };
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel sStack = new StackPanel();
            sStack.Children.Add(new TextBlock { Text = "SEASON (0 = EXTRAS)", Foreground = TextMuted, FontFamily = BodyFont, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            _assignSeasonBox = new TextBox
            {
                Background = BgDeep,
                Foreground = TextPrimary,
                CaretBrush = AccentPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                FontFamily = MonoFont,
                FontSize = 13
            };
            sStack.Children.Add(_assignSeasonBox);
            Grid.SetColumn(sStack, 0);

            StackPanel eStack = new StackPanel();
            eStack.Children.Add(new TextBlock { Text = "EPISODE (OPTIONAL)", Foreground = TextMuted, FontFamily = BodyFont, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            _assignEpBox = new TextBox
            {
                Background = BgDeep,
                Foreground = TextPrimary,
                CaretBrush = AccentPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                FontFamily = MonoFont,
                FontSize = 13
            };
            eStack.Children.Add(_assignEpBox);
            Grid.SetColumn(eStack, 2);

            inputGrid.Children.Add(sStack);
            inputGrid.Children.Add(eStack);
            st.Children.Add(inputGrid);

            Button setBtn = CreateAccentButton("Set", "Save season and episode assignment");
            setBtn.HorizontalAlignment = HorizontalAlignment.Right;
            setBtn.Padding = new Thickness(18, 7, 18, 7);
            setBtn.Click += delegate
            {
                if (_assignTargetVideo == null) return;
                int sVal;
                if (!int.TryParse((_assignSeasonBox.Text ?? string.Empty).Trim(), out sVal) || sVal < 0)
                {
                    ShowToast("Enter a valid season number (0 or greater)");
                    return;
                }
                if (_assignMaxSeasons > 0 && sVal > _assignMaxSeasons)
                {
                    MessageBox.Show(this,
                        string.Format("Cannot assign to Season {0} because TMDB metadata only shows {1} seasons.", sVal, _assignMaxSeasons),
                        "Invalid Season",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                int? epVal = null;
                string epRaw = (_assignEpBox.Text ?? string.Empty).Trim();
                int parsedEp;
                if (!string.IsNullOrEmpty(epRaw) && int.TryParse(epRaw, out parsedEp) && parsedEp >= 0)
                {
                    epVal = parsedEp;
                }

                _tmdbService.SetManualSeasonEpisode(_assignTargetVideo.FilePath, sVal, epVal);
                _assignEpOverlay.Visibility = Visibility.Collapsed;
                _activeSeriesSeason = sVal;
                RefreshLibraryPage();
                ShowToast("Updated episode assignment");
            };
            st.Children.Add(setBtn);

            modal.Child = st;
            _assignEpOverlay.Child = modal;
        }

        private void OpenAssignEpisodeModal(VideoItem item)
        {
            if (item == null) return;
            if (_assignEpOverlay == null)
            {
                BuildAssignEpisodeModal();
                _rootGrid.Children.Add(_assignEpOverlay);
            }
            _assignTargetVideo = item;
            TmdbFolderMeta meta = !string.IsNullOrEmpty(_currentLibraryFolder)
                ? _tmdbService.GetFolderMeta(_currentLibraryFolder)
                : null;
            _assignMaxSeasons = meta != null ? meta.NumberOfSeasons : 0;

            string rel = !string.IsNullOrEmpty(_currentLibraryFolder) && item.FilePath.StartsWith(_currentLibraryFolder, StringComparison.OrdinalIgnoreCase)
                ? item.FilePath.Substring(_currentLibraryFolder.Length)
                : item.FileName;
            int curS = _tmdbService.ParseSeasonNumber(item.DisplayName, rel, item.FilePath);
            int curEp = _tmdbService.ParseEpisodeNumber(item.DisplayName, item.FilePath);

            _assignSeasonBox.Text = curS.ToString();
            _assignEpBox.Text = curEp > 0 ? curEp.ToString() : string.Empty;
            _assignEpOverlay.Visibility = Visibility.Visible;
            _assignSeasonBox.Focus();
            _assignSeasonBox.SelectAll();
        }

        private static Button CreateAccentButton(string text, string tip)
        {
            return new Button
            {
                Content = text,
                ToolTip = tip,
                Background = AccentPrimary,
                Foreground = AccentText,
                BorderBrush = AccentPrimary,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 6, 12, 6),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
        }

        private static Button CreateNavButton(string text, string tip)
        {
            return new Button
            {
                Content = text,
                ToolTip = tip,
                Background = BgCard,
                Foreground = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand
            };
        }

        private void WirePopOutWindow()
        {
            _popOutWindow.SetMuted(_settings.Muted);
            _popOutWindow.RestoreRequested += delegate
            {
                SwitchViewMode(PlayerViewMode.Theater);
            };
            _popOutWindow.ClosePipRequested += delegate
            {
                SwitchViewMode(PlayerViewMode.Library);
            };
            _popOutWindow.PlayPauseRequested += delegate
            {
                TogglePlayPause();
            };
            _popOutWindow.MuteRequested += delegate
            {
                ToggleMute();
            };
            _popOutWindow.SeekRequested += delegate(double ratio)
            {
                SeekToRatio(ratio);
            };
            _popOutWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
            _popOutWindow.PreviewKeyUp += OnWindowPreviewKeyUp;
            _popOutWindow.ControlsOverlay.PreviewKeyDown += OnWindowPreviewKeyDown;
            _popOutWindow.ControlsOverlay.PreviewKeyUp += OnWindowPreviewKeyUp;
            _popOutWindow.Deactivated += delegate { Release2xHold(); };
            _popOutWindow.Closing += delegate(object s, CancelEventArgs e)
            {
                if (!_isClosingApp)
                {
                    e.Cancel = true;
                    SwitchViewMode(PlayerViewMode.Library);
                }
            };
        }

        private bool _isClosingApp;

        // ============================================================
        // Multi-Source Folder Management (Strictly Selected Folders' MP4 & MKV)
        // ============================================================

        private static string GetFolderDisplayName(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath)) return "Folder";
            string name = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrEmpty(name) ? folderPath : name;
        }

        private void PromptAddFolder()
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Add a folder (only MP4 and MKV files inside this folder will be shown)";
                if (!string.IsNullOrEmpty(_settings.LastFolder) && Directory.Exists(_settings.LastFolder))
                {
                    dlg.SelectedPath = _settings.LastFolder;
                }

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    AddSource(dlg.SelectedPath);
                }
            }
        }

        public void AddSource(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;

            string normalized = AppSettings.NormalizeFolderPath(folderPath);
            bool added = _settings.AddSource(normalized);
            _settings.Save();

            if (!added)
            {
                ShowToast("Source already added: " + GetFolderDisplayName(normalized));
                if (_isLibraryPageOpen) RefreshLibraryPage();
                RefreshSettingsSourcesList();
                UpdateHeaderModeStyles();
                return;
            }

            SetupFolderWatchers();
            RefreshFolderContents();
            RefreshSettingsSourcesList();
            UpdateHeaderModeStyles();
            ShowToast("Added source: " + GetFolderDisplayName(normalized));
        }

        public void RemoveSource(string folderPath)
        {
            string normalized = AppSettings.NormalizeFolderPath(folderPath);
            if (!_settings.RemoveSource(normalized)) return;

            _settings.Save();
            if (string.Equals(_activeSourceFilter, normalized, StringComparison.OrdinalIgnoreCase))
            {
                _activeSourceFilter = null;
            }
            if (!string.IsNullOrEmpty(_currentLibraryRoot) &&
                string.Equals(_currentLibraryRoot, normalized, StringComparison.OrdinalIgnoreCase))
            {
                _currentLibraryRoot = null;
                _currentLibraryFolder = null;
            }

            SetupFolderWatchers();
            RefreshFolderContents();
            RefreshSettingsSourcesList();
            UpdateHeaderModeStyles();
            ShowToast("Removed source: " + GetFolderDisplayName(normalized));
        }

        private void DisposeFolderWatchers()
        {
            foreach (FileSystemWatcher w in _folderWatchers)
            {
                try
                {
                    w.EnableRaisingEvents = false;
                    w.Dispose();
                }
                catch
                {
                }
            }
            _folderWatchers.Clear();
        }

        private int _watcherGeneration;

        private void SetupFolderWatchers()
        {
            DisposeFolderWatchers();
            int gen = System.Threading.Interlocked.Increment(ref _watcherGeneration);
            List<string> sources = new List<string>(_settings.Sources);
            if (sources.Count == 0) return;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<FileSystemWatcher> created = new List<FileSystemWatcher>();
                foreach (string folderPath in sources)
                {
                    if (_isClosingApp || gen != _watcherGeneration) break;
                    if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) continue;
                    try
                    {
                        FileSystemWatcher watcher = new FileSystemWatcher(folderPath)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
                        };
                        watcher.Created += delegate { Dispatcher.BeginInvoke(new Action(TriggerDebounceRefresh)); };
                        watcher.Deleted += delegate { Dispatcher.BeginInvoke(new Action(TriggerDebounceRefresh)); };
                        watcher.Renamed += delegate { Dispatcher.BeginInvoke(new Action(TriggerDebounceRefresh)); };
                        watcher.EnableRaisingEvents = true;
                        created.Add(watcher);
                    }
                    catch
                    {
                    }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isClosingApp || gen != _watcherGeneration)
                    {
                        foreach (FileSystemWatcher w in created)
                        {
                            try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
                        }
                        return;
                    }
                    _folderWatchers.AddRange(created);
                }), DispatcherPriority.Background);
            });
        }

        private void TriggerDebounceRefresh()
        {
            _fsWatchDebounce.Stop();
            _fsWatchDebounce.Start();
            if (_musicInitialized) RefreshAudioLibrary();
        }

        private void PromptAddMusicFolder()
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Add a music folder (.mp3, .flac, .wav, .m4a, .aac, .ogg, .opus, .wma)";
                if (_settings.MusicSources.Count > 0 && Directory.Exists(_settings.MusicSources[0]))
                {
                    dlg.SelectedPath = _settings.MusicSources[0];
                }
                else if (!string.IsNullOrEmpty(_settings.LastFolder) && Directory.Exists(_settings.LastFolder))
                {
                    dlg.SelectedPath = _settings.LastFolder;
                }

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    AddMusicSource(dlg.SelectedPath);
                }
            }
        }

        public void AddMusicSource(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;

            string normalized = AppSettings.NormalizeFolderPath(folderPath);
            bool added = _settings.AddMusicSource(normalized);
            _settings.Save();

            if (!added)
            {
                ShowToast("Music folder already added: " + GetFolderDisplayName(normalized));
                RefreshSettingsMusicSourcesList();
                return;
            }

            _musicInitialized = true;
            SetupMusicFolderWatchers();
            RefreshAudioLibrary();
            RefreshSettingsMusicSourcesList();
            ShowToast("Added music folder: " + GetFolderDisplayName(normalized));
        }

        public void RemoveMusicSource(string folderPath)
        {
            string normalized = AppSettings.NormalizeFolderPath(folderPath);
            if (!_settings.RemoveMusicSource(normalized)) return;

            _settings.Save();
            SetupMusicFolderWatchers();
            RefreshAudioLibrary();
            RefreshSettingsMusicSourcesList();
            ShowToast("Removed music folder: " + GetFolderDisplayName(normalized));
        }

        private void DisposeMusicFolderWatchers()
        {
            foreach (FileSystemWatcher w in _musicWatchers)
            {
                try
                {
                    w.EnableRaisingEvents = false;
                    w.Dispose();
                }
                catch
                {
                }
            }
            _musicWatchers.Clear();
        }

        private void SetupMusicFolderWatchers()
        {
            DisposeMusicFolderWatchers();
            int gen = System.Threading.Interlocked.Increment(ref _audioWatcherGeneration);
            List<string> sources = new List<string>(_settings.MusicSources);
            if (sources.Count == 0) return;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<FileSystemWatcher> created = new List<FileSystemWatcher>();
                foreach (string folderPath in sources)
                {
                    if (_isClosingApp || gen != _audioWatcherGeneration) break;
                    if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) continue;
                    try
                    {
                        FileSystemWatcher watcher = new FileSystemWatcher(folderPath)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
                        };
                        watcher.Created += delegate { Dispatcher.BeginInvoke(new Action(RefreshAudioLibrary)); };
                        watcher.Deleted += delegate { Dispatcher.BeginInvoke(new Action(RefreshAudioLibrary)); };
                        watcher.Renamed += delegate { Dispatcher.BeginInvoke(new Action(RefreshAudioLibrary)); };
                        watcher.EnableRaisingEvents = true;
                        created.Add(watcher);
                    }
                    catch
                    {
                    }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isClosingApp || gen != _audioWatcherGeneration)
                    {
                        foreach (FileSystemWatcher w in created)
                        {
                            try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
                        }
                        return;
                    }
                    _musicWatchers.AddRange(created);
                }), DispatcherPriority.Background);
            });
        }

        private static bool IsSupportedAudioFile(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            return ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".flac", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".aac", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".opus", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".wma", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class ScannedAudioMeta
        {
            public string FilePath;
            public string SourceFolder;
            public string FileName;
            public string DisplayName;
            public string Extension;
            public long FileSizeBytes;
            public DateTime ModifiedTime;
        }

        private void RefreshAudioLibrary()
        {
            int gen = System.Threading.Interlocked.Increment(ref _audioScanGeneration);
            List<string> roots = new List<string>();
            HashSet<string> rootSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string s in _settings.MusicSources)
            {
                if (!string.IsNullOrEmpty(s) && rootSet.Add(s)) roots.Add(s);
            }
            foreach (string s in _settings.Sources)
            {
                if (!string.IsNullOrEmpty(s) && rootSet.Add(s)) roots.Add(s);
            }

            if (roots.Count == 0)
            {
                _allAudioTracks.Clear();
                ApplyAudioFilterAndSort();
                return;
            }

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<ScannedAudioMeta> scanned = new List<ScannedAudioMeta>();

                foreach (string folder in roots)
                {
                    if (_isClosingApp || gen != _audioScanGeneration) return;
                    if (!Directory.Exists(folder)) continue;

                    Queue<string> pendingDirs = new Queue<string>();
                    pendingDirs.Enqueue(folder);
                    int visited = 0;

                    while (pendingDirs.Count > 0 && visited < 1000)
                    {
                        if (_isClosingApp || gen != _audioScanGeneration) return;
                        string curDir = pendingDirs.Dequeue();
                        visited++;

                        try
                        {
                            string[] files = Directory.GetFiles(curDir, "*.*", System.IO.SearchOption.TopDirectoryOnly);
                            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                            foreach (string file in files)
                            {
                                if (!IsSupportedAudioFile(file)) continue;
                                if (!seen.Add(file)) continue;
                                try
                                {
                                    FileInfo fi = new FileInfo(file);
                                    string ext = Path.GetExtension(file);
                                    scanned.Add(new ScannedAudioMeta
                                    {
                                        FilePath = file,
                                        SourceFolder = folder,
                                        FileName = fi.Name,
                                        DisplayName = Path.GetFileNameWithoutExtension(fi.Name),
                                        Extension = string.IsNullOrEmpty(ext) ? string.Empty : ext.TrimStart('.').ToUpperInvariant(),
                                        FileSizeBytes = fi.Length,
                                        ModifiedTime = fi.LastWriteTime
                                    });
                                }
                                catch
                                {
                                }
                            }
                        }
                        catch
                        {
                        }

                        try
                        {
                            string[] subDirs = Directory.GetDirectories(curDir);
                            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
                            foreach (string d in subDirs)
                            {
                                if (!IsSkippableDirectory(d)) pendingDirs.Enqueue(d);
                            }
                        }
                        catch
                        {
                        }
                    }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isClosingApp || gen != _audioScanGeneration) return;

                    _allAudioTracks.Clear();
                    foreach (ScannedAudioMeta meta in scanned)
                    {
                        AudioTrackItem item;
                        if (_audioTrackCache.TryGetValue(meta.FilePath, out item))
                        {
                            item.SourceFolder = meta.SourceFolder;
                            item.FileSizeBytes = meta.FileSizeBytes;
                            item.FileSizeText = VideoItem.FormatSize(meta.FileSizeBytes);
                            item.ModifiedTime = meta.ModifiedTime;
                            item.IsPlaying = _isAudioMediaActive && _currentAudioTrack != null &&
                                string.Equals(meta.FilePath, _currentAudioTrack.FilePath, StringComparison.OrdinalIgnoreCase);
                            item.IsFavorite = _settings.MusicFavorites.Contains(meta.FilePath);
                        }
                        else
                        {
                            item = new AudioTrackItem
                            {
                                FilePath = meta.FilePath,
                                SourceFolder = meta.SourceFolder,
                                FileName = meta.FileName,
                                DisplayName = meta.DisplayName,
                                Extension = meta.Extension,
                                FileSizeBytes = meta.FileSizeBytes,
                                FileSizeText = VideoItem.FormatSize(meta.FileSizeBytes),
                                ModifiedTime = meta.ModifiedTime,
                                IsFavorite = _settings.MusicFavorites.Contains(meta.FilePath)
                            };
                            _audioTrackCache[meta.FilePath] = item;
                        }

                        if (!item.MetadataLoaded && _audioMetaEnqueuedPaths.Add(meta.FilePath))
                        {
                            _musicMetaService.Enqueue(item);
                        }
                        _allAudioTracks.Add(item);
                    }

                    ApplyAudioFilterAndSort();
                }), DispatcherPriority.Background);
            });
        }

        private void ApplyAudioFilterAndSort()
        {
            if (_musicPage == null) return;
            string query = _musicPage.SearchQuery;
            bool favOnly = _musicPage.ShowFavoritesOnly;
            AudioSortMode sort = _musicPage.SortMode;

            IEnumerable<AudioTrackItem> q = _allAudioTracks;
            if (favOnly)
            {
                q = q.Where(delegate(AudioTrackItem t) { return t.IsFavorite; });
            }
            if (!string.IsNullOrEmpty(query))
            {
                q = q.Where(delegate(AudioTrackItem t)
                {
                    return (t.DisplayTitle != null && t.DisplayTitle.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (t.DisplayArtist != null && t.DisplayArtist.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (t.DisplayAlbum != null && t.DisplayAlbum.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (t.FileName != null && t.FileName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                });
            }

            List<AudioTrackItem> sorted;
            if (sort == AudioSortMode.ArtistAsc)
            {
                sorted = q.OrderBy(delegate(AudioTrackItem t) { return t.DisplayArtist; }, StringComparer.OrdinalIgnoreCase)
                          .ThenBy(delegate(AudioTrackItem t) { return t.DisplayTitle; }, StringComparer.OrdinalIgnoreCase)
                          .ToList();
            }
            else if (sort == AudioSortMode.AlbumAsc)
            {
                sorted = q.OrderBy(delegate(AudioTrackItem t) { return t.DisplayAlbum; }, StringComparer.OrdinalIgnoreCase)
                          .ThenBy(delegate(AudioTrackItem t) { return t.DisplayTitle; }, StringComparer.OrdinalIgnoreCase)
                          .ToList();
            }
            else if (sort == AudioSortMode.DateDesc)
            {
                sorted = q.OrderByDescending(delegate(AudioTrackItem t) { return t.ModifiedTime; }).ToList();
            }
            else if (sort == AudioSortMode.DurationDesc)
            {
                sorted = q.OrderByDescending(delegate(AudioTrackItem t) { return t.DurationMs; }).ToList();
            }
            else
            {
                sorted = q.OrderBy(delegate(AudioTrackItem t) { return t.DisplayTitle; }, StringComparer.OrdinalIgnoreCase).ToList();
            }

            _filteredAudioTracks.Clear();
            foreach (AudioTrackItem item in sorted) _filteredAudioTracks.Add(item);

            _musicPage.UpdateTrackCount(_filteredAudioTracks.Count, _allAudioTracks.Count);
            if (_allAudioTracks.Count == 0)
            {
                _musicPage.UpdateEmptyState(false, "No music tracks found",
                    "Add a folder containing audio files (.mp3, .flac, .wav, .m4a, .aac, .ogg, .opus, .wma).");
            }
            else if (_filteredAudioTracks.Count == 0)
            {
                _musicPage.UpdateEmptyState(false, favOnly ? "No favorite tracks yet" : "No matching tracks",
                    favOnly ? "Click the star icon on any track to add it to Favorites." : "Try a different search term.");
            }
            else
            {
                _musicPage.UpdateEmptyState(true, null, null);
            }
        }

        private static bool IsSupportedVideoFile(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            return ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".mkv", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class ScannedVideoMeta
        {
            public string FilePath;
            public string SourceFolder;
            public string FileName;
            public string DisplayName;
            public string Extension;
            public long FileSizeBytes;
            public DateTime ModifiedTime;
        }

        private VideoItem GetOrCreateVideoItem(ScannedVideoMeta meta)
        {
            VideoItem item;
            if (_videoCache.TryGetValue(meta.FilePath, out item))
            {
                item.SourceFolder = meta.SourceFolder;
                item.FileSizeBytes = meta.FileSizeBytes;
                item.FileSizeText = VideoItem.FormatSize(meta.FileSizeBytes);
                item.ModifiedTime = meta.ModifiedTime;
                item.IsPlaying = string.Equals(meta.FilePath, _currentPlayingPath, StringComparison.OrdinalIgnoreCase);
                item.IsFavorite = _settings.Favorites.Contains(meta.FilePath);
            }
            else
            {
                item = new VideoItem
                {
                    FilePath = meta.FilePath,
                    SourceFolder = meta.SourceFolder,
                    FileName = meta.FileName,
                    DisplayName = meta.DisplayName,
                    Extension = meta.Extension,
                    FileSizeBytes = meta.FileSizeBytes,
                    FileSizeText = VideoItem.FormatSize(meta.FileSizeBytes),
                    ModifiedTime = meta.ModifiedTime,
                    IsPlaying = string.Equals(meta.FilePath, _currentPlayingPath, StringComparison.OrdinalIgnoreCase),
                    IsFavorite = _settings.Favorites.Contains(meta.FilePath)
                };
                _videoCache[meta.FilePath] = item;
            }

            if (item.Thumbnail == null && _thumbEnqueuedPaths.Add(meta.FilePath))
            {
                _thumbService.Enqueue(item);
            }
            return item;
        }

        private VideoItem GetOrCreateVideoItem(string filePath, string sourceFolder)
        {
            FileInfo fi = new FileInfo(filePath);
            string ext = Path.GetExtension(filePath);
            return GetOrCreateVideoItem(new ScannedVideoMeta
            {
                FilePath = filePath,
                SourceFolder = sourceFolder,
                FileName = fi.Name,
                DisplayName = Path.GetFileNameWithoutExtension(fi.Name),
                Extension = string.IsNullOrEmpty(ext) ? string.Empty : ext.TrimStart('.').ToUpperInvariant(),
                FileSizeBytes = fi.Length,
                ModifiedTime = fi.LastWriteTime
            });
        }

        private void RefreshFolderContents()
        {
            int gen = System.Threading.Interlocked.Increment(ref _scanGeneration);
            List<string> sources = new List<string>(_settings.Sources);

            if (sources.Count == 0)
            {
                _allVideos.Clear();
                if (_isLibraryPageOpen) RefreshLibraryPage();
                ApplyFilterAndSort();
                RefreshSettingsSourcesList();
                return;
            }

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<ScannedVideoMeta> scanned = new List<ScannedVideoMeta>();

                foreach (string folder in sources)
                {
                    if (_isClosingApp || gen != _scanGeneration) return;
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;

                    Queue<string> pendingDirs = new Queue<string>();
                    pendingDirs.Enqueue(folder);
                    int visitedDirs = 0;

                    while (pendingDirs.Count > 0 && visitedDirs < 1000)
                    {
                        if (_isClosingApp || gen != _scanGeneration) return;
                        string curDir = pendingDirs.Dequeue();
                        visitedDirs++;

                        try
                        {
                            string[] files = Directory.GetFiles(curDir, "*.*", System.IO.SearchOption.TopDirectoryOnly);
                            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                            foreach (string file in files)
                            {
                                if (!IsSupportedVideoFile(file)) continue;
                                if (!seenPaths.Add(file)) continue;
                                try
                                {
                                    FileInfo fi = new FileInfo(file);
                                    string ext = Path.GetExtension(file);
                                    scanned.Add(new ScannedVideoMeta
                                    {
                                        FilePath = file,
                                        SourceFolder = folder,
                                        FileName = fi.Name,
                                        DisplayName = Path.GetFileNameWithoutExtension(fi.Name),
                                        Extension = string.IsNullOrEmpty(ext) ? string.Empty : ext.TrimStart('.').ToUpperInvariant(),
                                        FileSizeBytes = fi.Length,
                                        ModifiedTime = fi.LastWriteTime
                                    });
                                }
                                catch
                                {
                                }
                            }
                        }
                        catch
                        {
                        }

                        try
                        {
                            string[] subDirs = Directory.GetDirectories(curDir);
                            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
                            foreach (string d in subDirs)
                            {
                                if (!IsSkippableDirectory(d)) pendingDirs.Enqueue(d);
                            }
                        }
                        catch
                        {
                        }
                    }
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_isClosingApp || gen != _scanGeneration) return;

                    _allVideos.Clear();
                    foreach (ScannedVideoMeta meta in scanned)
                    {
                        _allVideos.Add(GetOrCreateVideoItem(meta));
                    }

                    if (_isLibraryPageOpen) RefreshLibraryPage();
                    if (_musicInitialized) RefreshAudioLibrary();
                    ApplyFilterAndSort();
                    RefreshSettingsSourcesList();
                }), DispatcherPriority.Background);
            });
        }

        private static bool IsSkippableDirectory(string dirPath)
        {
            string name = Path.GetFileName(dirPath);
            if (string.IsNullOrEmpty(name)) return false;
            if (name.StartsWith("$", StringComparison.Ordinal)) return true;
            if (string.Equals(name, "System Volume Information", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private LibraryFolderItem BuildLibraryFolderItem(string folderPath, string rootPath)
        {
            string normPath = AppSettings.NormalizeFolderPath(folderPath);
            LibraryFolderItem folderItem = new LibraryFolderItem
            {
                FolderPath = normPath,
                FolderName = GetFolderDisplayName(normPath),
                RootFolderPath = rootPath,
                Category = _settings.GetFolderCategory(normPath)
            };

            int directSubfolders = 0;
            try
            {
                string[] subDirs = Directory.GetDirectories(normPath);
                foreach (string d in subDirs)
                {
                    if (!IsSkippableDirectory(d)) directSubfolders++;
                }
            }
            catch
            {
            }
            folderItem.SubfolderCount = directSubfolders;

            int videoCount = 0;
            string firstVideoPath = null;
            Queue<string> pending = new Queue<string>();
            pending.Enqueue(normPath);
            int visitedDirs = 0;

            while (pending.Count > 0 && visitedDirs < 400)
            {
                string cur = pending.Dequeue();
                visitedDirs++;

                try
                {
                    string[] files = Directory.GetFiles(cur, "*.*", System.IO.SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string f in files)
                    {
                        if (!IsSupportedVideoFile(f)) continue;
                        videoCount++;
                        if (firstVideoPath == null) firstVideoPath = f;
                    }
                }
                catch
                {
                }

                try
                {
                    string[] dirs = Directory.GetDirectories(cur);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    foreach (string d in dirs)
                    {
                        if (!IsSkippableDirectory(d)) pending.Enqueue(d);
                    }
                }
                catch
                {
                }
            }

            folderItem.VideoCount = videoCount;

            TmdbFolderMeta tmdbMeta = _tmdbService.GetFolderMeta(normPath);
            if (tmdbMeta != null && !string.IsNullOrEmpty(tmdbMeta.PosterPath))
            {
                _tmdbService.LoadImageAsync(tmdbMeta.PosterPath, "w500", delegate(System.Windows.Media.Imaging.BitmapSource bmp)
                {
                    if (bmp != null) folderItem.PreviewThumbnail = bmp;
                });
            }
            else if (!string.IsNullOrEmpty(firstVideoPath))
            {
                VideoItem previewVid = GetOrCreateVideoItem(firstVideoPath, rootPath ?? normPath);
                if (previewVid.Thumbnail != null)
                {
                    folderItem.PreviewThumbnail = previewVid.Thumbnail;
                }
                else
                {
                    PropertyChangedEventHandler handler = null;
                    handler = delegate(object sender, PropertyChangedEventArgs args)
                    {
                        if (args.PropertyName == "Thumbnail" && previewVid.Thumbnail != null)
                        {
                            folderItem.PreviewThumbnail = previewVid.Thumbnail;
                            previewVid.PropertyChanged -= handler;
                        }
                    };
                    previewVid.PropertyChanged += handler;
                }
            }

            return folderItem;
        }

        private void RefreshLibraryPage()
        {
            if (_libraryContentStack == null) return;
            _libraryContentStack.Children.Clear();
            _libraryFolderSubfolders.Clear();
            _libraryFolderVideos.Clear();

            if (!string.IsNullOrEmpty(_currentLibraryFolder) && !Directory.Exists(_currentLibraryFolder))
            {
                _currentLibraryFolder = null;
                _currentLibraryRoot = null;
            }

            if (string.IsNullOrEmpty(_currentLibraryFolder))
            {
                RenderLibraryRootView();
            }
            else
            {
                RenderOpenedFolderView();
            }
        }

        private void RenderLibraryRootView()
        {
            _isSeriesPageActive = false;
            _lastSeriesFolderPath = null;
            if (_tmdbBackdropGrid != null) _tmdbBackdropGrid.Visibility = Visibility.Collapsed;
            foreach (VideoItem v in _videoCache.Values) v.UseTmdbDisplay = false;
            UpdateFloatingBackVisibility();

            if (_settings.Sources.Count == 0)
            {
                _libraryContentStack.Children.Add(new TextBlock
                {
                    Text = "This folder is empty.",
                    Foreground = TextMuted,
                    FontSize = 13.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 60, 0, 60)
                });
                return;
            }

            // Like webplayer FolderExplorer LCA: skip root folder(s) and show subfolders directly,
            // plus any direct videos at the root level underneath.
            foreach (string rootPath in _settings.Sources)
            {
                if (!Directory.Exists(rootPath)) continue;

                try
                {
                    string[] dirs = Directory.GetDirectories(rootPath);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    foreach (string d in dirs)
                    {
                        if (IsSkippableDirectory(d)) continue;
                        _libraryFolderSubfolders.Add(BuildLibraryFolderItem(d, rootPath));
                    }
                }
                catch
                {
                }

                try
                {
                    string[] files = Directory.GetFiles(rootPath, "*.*", System.IO.SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string f in files)
                    {
                        if (!IsSupportedVideoFile(f)) continue;
                        _libraryFolderVideos.Add(GetOrCreateVideoItem(f, rootPath));
                    }
                }
                catch
                {
                }
            }

            RenderLibraryGrids();
        }

        private void RenderOpenedFolderView()
        {
            UpdateFloatingBackVisibility();
            foreach (VideoItem v in _videoCache.Values) v.UseTmdbDisplay = false;

            TmdbFolderMeta folderMeta = _tmdbService.GetFolderMeta(_currentLibraryFolder);
            _isSeriesPageActive = (folderMeta != null && folderMeta.IsTv);

            if (folderMeta != null)
            {
                if (!string.IsNullOrEmpty(folderMeta.BackdropPath))
                {
                    _tmdbBackdropImage.Source = null;
                    _tmdbBackdropGrid.Visibility = Visibility.Visible;
                    string expectedFolder = _currentLibraryFolder;
                    _tmdbService.LoadImageAsync(folderMeta.BackdropPath, "original", delegate(System.Windows.Media.Imaging.BitmapSource bmp)
                    {
                        if (bmp != null && _isLibraryPageOpen &&
                            string.Equals(_currentLibraryFolder, expectedFolder, StringComparison.OrdinalIgnoreCase))
                        {
                            _tmdbBackdropImage.Source = bmp;
                        }
                    });
                }
                else
                {
                    _tmdbBackdropGrid.Visibility = Visibility.Collapsed;
                }

                RenderTmdbHeroBanner(folderMeta);
            }
            else
            {
                _tmdbBackdropGrid.Visibility = Visibility.Collapsed;
            }

            if (_isSeriesPageActive)
            {
                RenderSeriesFolderContents(folderMeta);
            }
            else
            {
                _lastSeriesFolderPath = null;
                try
                {
                    string[] dirs = Directory.GetDirectories(_currentLibraryFolder);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    foreach (string d in dirs)
                    {
                        if (IsSkippableDirectory(d)) continue;
                        _libraryFolderSubfolders.Add(BuildLibraryFolderItem(d, _currentLibraryRoot ?? _currentLibraryFolder));
                    }
                }
                catch
                {
                }

                try
                {
                    string[] files = Directory.GetFiles(_currentLibraryFolder, "*.*", System.IO.SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string f in files)
                    {
                        if (!IsSupportedVideoFile(f)) continue;
                        _libraryFolderVideos.Add(GetOrCreateVideoItem(f, _currentLibraryRoot ?? _currentLibraryFolder));
                    }
                }
                catch
                {
                }

                RenderLibraryGrids();
            }
        }

        private static System.Windows.Media.Effects.DropShadowEffect CreateFrozenShadow(double blurRadius, double shadowDepth, double opacity)
        {
            System.Windows.Media.Effects.DropShadowEffect fx = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = blurRadius,
                ShadowDepth = shadowDepth,
                Direction = 270,
                Opacity = opacity
            };
            fx.Freeze();
            return fx;
        }

        private void RenderTmdbHeroBanner(TmdbFolderMeta meta)
        {
            // Exact FolderExplorer.tsx hero banner (paddingTop: 20vh, 220px poster, 48px ExtraBold title, 16px meta, 15px overview)
            double topPad = ActualHeight > 0 ? Math.Round(ActualHeight * 0.20) : 160;
            Grid hero = new Grid
            {
                Margin = new Thickness(8, topPad, 8, 64)
            };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            System.Windows.Media.Effects.DropShadowEffect titleShadow = CreateFrozenShadow(8.0, 2.0, 0.8);
            System.Windows.Media.Effects.DropShadowEffect subShadow = CreateFrozenShadow(4.0, 1.0, 0.8);

            if (!string.IsNullOrEmpty(meta.PosterPath))
            {
                Border posterShadowHost = new Border
                {
                    Margin = new Thickness(0, 0, 32, 0),
                    Effect = CreateFrozenShadow(32.0, 12.0, 0.6)
                };
                RoundedClipBorder posterBox = new RoundedClipBorder
                {
                    Width = 220,
                    Height = 330,
                    ClipRadius = 12.0,
                    Background = BgActive
                };
                Image posterImg = new Image { Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(posterImg, BitmapScalingMode.HighQuality);
                posterBox.Child = posterImg;
                posterShadowHost.Child = posterBox;
                Grid.SetColumn(posterShadowHost, 0);
                hero.Children.Add(posterShadowHost);

                _tmdbService.LoadImageAsync(meta.PosterPath, "w300", delegate(System.Windows.Media.Imaging.BitmapSource bmp)
                {
                    if (bmp != null) posterImg.Source = bmp;
                });
            }

            StackPanel info = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 16)
            };
            info.Children.Add(new TextBlock
            {
                Text = meta.Title,
                Foreground = Brushes.White,
                FontFamily = BodyFont,
                FontSize = 48,
                FontWeight = FontWeights.ExtraBold,
                TextWrapping = TextWrapping.Wrap,
                Effect = titleShadow
            });

            StackPanel metaRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 12, 0, 20),
                Effect = subShadow
            };
            if (!string.IsNullOrEmpty(meta.YearText))
            {
                metaRow.Children.Add(new TextBlock
                {
                    Text = meta.YearText,
                    Foreground = WebplayerTheme.FreezeA(230, 255, 255, 255),
                    FontFamily = BodyFont,
                    FontSize = 16,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(0, 0, 16, 0)
                });
            }
            if (meta.VoteAverage > 0)
            {
                metaRow.Children.Add(new TextBlock
                {
                    Text = string.Format("★ {0:F1}", meta.VoteAverage),
                    Foreground = AccentPrimary,
                    FontFamily = BodyFont,
                    FontSize = 16,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(0, 0, 16, 0)
                });
            }
            if (meta.NumberOfSeasons > 0)
            {
                metaRow.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} {1}", meta.NumberOfSeasons, meta.NumberOfSeasons == 1 ? "Season" : "Seasons"),
                    Foreground = WebplayerTheme.FreezeA(230, 255, 255, 255),
                    FontFamily = BodyFont,
                    FontSize = 16,
                    FontWeight = FontWeights.Medium,
                    Margin = new Thickness(0, 0, 16, 0)
                });
            }
            if (meta.NumberOfEpisodes > 0)
            {
                metaRow.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} Episodes", meta.NumberOfEpisodes),
                    Foreground = WebplayerTheme.FreezeA(230, 255, 255, 255),
                    FontFamily = BodyFont,
                    FontSize = 16,
                    FontWeight = FontWeights.Medium
                });
            }
            info.Children.Add(metaRow);

            if (!string.IsNullOrEmpty(meta.Overview))
            {
                info.Children.Add(new TextBlock
                {
                    Text = meta.Overview,
                    Foreground = WebplayerTheme.FreezeA(217, 255, 255, 255),
                    FontFamily = BodyFont,
                    FontSize = 15,
                    LineHeight = 24, // 1.6
                    MaxWidth = 700,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    TextWrapping = TextWrapping.Wrap,
                    Effect = subShadow
                });
            }

            Grid.SetColumn(info, 1);
            hero.Children.Add(info);
            _libraryContentStack.Children.Add(hero);
        }

        private void RenderSeriesFolderContents(TmdbFolderMeta meta)
        {
            List<VideoItem> allSeriesVideos = new List<VideoItem>();
            Queue<string> pending = new Queue<string>();
            pending.Enqueue(_currentLibraryFolder);
            int visited = 0;

            while (pending.Count > 0 && visited < 400)
            {
                string cur = pending.Dequeue();
                visited++;
                try
                {
                    foreach (string f in Directory.GetFiles(cur, "*.*", System.IO.SearchOption.TopDirectoryOnly))
                    {
                        if (!IsSupportedVideoFile(f)) continue;
                        allSeriesVideos.Add(GetOrCreateVideoItem(f, _currentLibraryRoot ?? _currentLibraryFolder));
                    }
                }
                catch
                {
                }
                try
                {
                    foreach (string d in Directory.GetDirectories(cur))
                    {
                        if (!IsSkippableDirectory(d)) pending.Enqueue(d);
                    }
                }
                catch
                {
                }
            }

            allSeriesVideos.Sort(delegate(VideoItem a, VideoItem b)
            {
                int epA = _tmdbService.ParseEpisodeNumber(a.DisplayName, a.FilePath);
                int epB = _tmdbService.ParseEpisodeNumber(b.DisplayName, b.FilePath);
                int cmp = epA.CompareTo(epB);
                return cmp != 0 ? cmp : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            Dictionary<VideoItem, int> seasonByVideo = new Dictionary<VideoItem, int>();
            int maxAssignedSeason = 0;
            int minPositiveSeason = int.MaxValue;
            bool hasExtras = false;

            foreach (VideoItem v in allSeriesVideos)
            {
                string rel = v.FilePath.StartsWith(_currentLibraryFolder, StringComparison.OrdinalIgnoreCase)
                    ? v.FilePath.Substring(_currentLibraryFolder.Length)
                    : v.FileName;
                int s = _tmdbService.ParseSeasonNumber(v.DisplayName, rel, v.FilePath);
                seasonByVideo[v] = s;
                if (s > maxAssignedSeason) maxAssignedSeason = s;
                if (s > 0 && s < minPositiveSeason) minPositiveSeason = s;
                if (s == 0) hasExtras = true;
            }

            if (!string.Equals(_lastSeriesFolderPath, _currentLibraryFolder, StringComparison.OrdinalIgnoreCase))
            {
                _lastSeriesFolderPath = _currentLibraryFolder;
                _activeSeriesSeason = minPositiveSeason < int.MaxValue ? minPositiveSeason : (hasExtras ? 0 : 1);
            }

            int totalTabs = Math.Max(meta.NumberOfSeasons > 0 ? meta.NumberOfSeasons : 1, maxAssignedSeason);
            List<int> seasonTabs = new List<int>();
            for (int i = 1; i <= totalTabs; i++) seasonTabs.Add(i);
            seasonTabs.Add(0); // Extras tab always available on Series page (matching FolderExplorer.tsx)

            // Season Tabs Bar (exact FolderExplorer.tsx: 20px Bold Inter, 32px gap, #e50914 3px rounded active bar)
            Border tabsBorder = new Border
            {
                BorderBrush = WebplayerTheme.FreezeA(38, 255, 255, 255),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Margin = new Thickness(8, 0, 8, 64)
            };
            ScrollViewer tabsScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            StackPanel tabsRow = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (int seasonNum in seasonTabs)
            {
                int capturedSeason = seasonNum;
                bool active = (_activeSeriesSeason == capturedSeason);
                Grid tabWrap = new Grid
                {
                    Background = Brushes.Transparent,
                    Margin = new Thickness(0, 0, 32, 0),
                    Cursor = Cursors.Hand
                };
                TextBlock tabTxt = new TextBlock
                {
                    Text = capturedSeason == 0 ? "Extras" : "Season " + capturedSeason,
                    Foreground = active ? Brushes.White : WebplayerTheme.FreezeA(128, 255, 255, 255),
                    FontFamily = BodyFont,
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 8, 0, 24)
                };
                tabWrap.Children.Add(tabTxt);
                if (active)
                {
                    tabWrap.Children.Add(new Border
                    {
                        Height = 3,
                        Background = WebplayerTheme.SeriesTabRed,
                        CornerRadius = new CornerRadius(3, 3, 0, 0),
                        VerticalAlignment = VerticalAlignment.Bottom
                    });
                }
                else
                {
                    tabWrap.MouseEnter += delegate { tabTxt.Foreground = WebplayerTheme.FreezeA(217, 255, 255, 255); };
                    tabWrap.MouseLeave += delegate { tabTxt.Foreground = WebplayerTheme.FreezeA(128, 255, 255, 255); };
                }
                tabWrap.MouseLeftButtonUp += delegate
                {
                    _activeSeriesSeason = capturedSeason;
                    RefreshLibraryPage();
                };
                tabsRow.Children.Add(tabWrap);
            }
            tabsScroll.Content = tabsRow;
            tabsBorder.Child = tabsScroll;
            _libraryContentStack.Children.Add(tabsBorder);

            foreach (VideoItem v in allSeriesVideos)
            {
                if (seasonByVideo[v] != _activeSeriesSeason) continue;
                int epNum = _tmdbService.ParseEpisodeNumber(v.DisplayName, v.FilePath);
                v.DisplayTitleOverride = null;
                v.TmdbStillImage = null;
                v.EpisodeBadgeText = epNum > 0 ? "Episode " + epNum : null;
                v.UseTmdbDisplay = _settings.ShowTmdbEpisodeNames;
                _libraryFolderVideos.Add(v);
            }

            if (_activeSeriesSeason > 0 && _libraryFolderVideos.Count > 0)
            {
                string expectedFolder = _currentLibraryFolder;
                int expectedSeason = _activeSeriesSeason;
                _tmdbService.GetSeasonEpisodesAsync(_settings.TmdbApiKey, meta.Id, _activeSeriesSeason, delegate(Dictionary<int, TmdbEpisodeInfo> epMap)
                {
                    if (!_isLibraryPageOpen ||
                        !string.Equals(_currentLibraryFolder, expectedFolder, StringComparison.OrdinalIgnoreCase) ||
                        _activeSeriesSeason != expectedSeason)
                    {
                        return;
                    }

                    foreach (VideoItem v in _libraryFolderVideos)
                    {
                        int epNum = _tmdbService.ParseEpisodeNumber(v.DisplayName, v.FilePath);
                        TmdbEpisodeInfo epInfo;
                        if (epNum > 0 && epMap.TryGetValue(epNum, out epInfo))
                        {
                            v.DisplayTitleOverride = epInfo.Name;
                            v.UseTmdbDisplay = _settings.ShowTmdbEpisodeNames;
                            if (!string.IsNullOrEmpty(epInfo.StillPath))
                            {
                                VideoItem capturedVid = v;
                                _tmdbService.LoadImageAsync(epInfo.StillPath, "w500", delegate(System.Windows.Media.Imaging.BitmapSource bmp)
                                {
                                    if (bmp != null) capturedVid.TmdbStillImage = bmp;
                                });
                            }
                        }
                    }
                });
            }

            RenderLibraryGrids();
        }

        private void RenderLibraryGrids()
        {
            if (_libraryFolderSubfolders.Count > 0)
            {
                ItemsControl subGrid = new ItemsControl
                {
                    ItemsSource = _libraryFolderSubfolders,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ItemsPanel = CreateWrapItemsPanel(),
                    ItemTemplate = CreateSubfolderCardTemplate(),
                    Margin = new Thickness(0, 0, 0, _libraryFolderVideos.Count > 0 ? 48 : 0)
                };
                _libraryContentStack.Children.Add(subGrid);
            }

            if (_libraryFolderVideos.Count > 0)
            {
                ItemsControl vidGrid = new ItemsControl
                {
                    ItemsSource = _libraryFolderVideos,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ItemsPanel = CreateWrapItemsPanel(),
                    ItemTemplate = CreateVideoCardTemplate()
                };
                _libraryContentStack.Children.Add(vidGrid);
            }

            if (_libraryFolderSubfolders.Count == 0 && _libraryFolderVideos.Count == 0)
            {
                _libraryContentStack.Children.Add(new TextBlock
                {
                    Text = "This folder is empty.",
                    Foreground = TextMuted,
                    FontSize = 13.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 60, 0, 60)
                });
            }
        }

        private void OpenLibraryFolder(string folderPath, string rootPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;
            _currentLibraryFolder = AppSettings.NormalizeFolderPath(folderPath);
            _currentLibraryRoot = AppSettings.NormalizeFolderPath(string.IsNullOrEmpty(rootPath) ? folderPath : rootPath);
            RefreshLibraryPage();
            if (_libraryPageScroll != null) _libraryPageScroll.ScrollToTop();
            UpdateResponsiveCardLayout();
        }

        private void NavigateLibraryBack()
        {
            if (string.IsNullOrEmpty(_currentLibraryFolder)) return;

            if (string.IsNullOrEmpty(_currentLibraryRoot) ||
                string.Equals(_currentLibraryFolder, _currentLibraryRoot, StringComparison.OrdinalIgnoreCase))
            {
                _currentLibraryFolder = null;
                _currentLibraryRoot = null;
            }
            else
            {
                DirectoryInfo parent = Directory.GetParent(_currentLibraryFolder);
                string parentNorm = parent != null ? AppSettings.NormalizeFolderPath(parent.FullName) : null;
                if (string.IsNullOrEmpty(parentNorm) ||
                    parentNorm.Length <= _currentLibraryRoot.Length ||
                    !parentNorm.StartsWith(_currentLibraryRoot, StringComparison.OrdinalIgnoreCase))
                {
                    _currentLibraryFolder = null;
                    _currentLibraryRoot = null;
                }
                else
                {
                    _currentLibraryFolder = parentNorm;
                }
            }

            RefreshLibraryPage();
            if (_libraryPageScroll != null) _libraryPageScroll.ScrollToTop();
            UpdateResponsiveCardLayout();
        }

        private void SetSubfolderCategory(LibraryFolderItem folderItem, FolderCategory category)
        {
            if (folderItem == null) return;
            _settings.SetFolderCategory(folderItem.FolderPath, category);
            _settings.Save();
            folderItem.Category = category;
            ShowToast(string.Format("Marked \"{0}\" as {1}", folderItem.FolderName, category));
        }

        private void ShowFolderPropertiesModal(LibraryFolderItem item)
        {
            if (item == null) return;
            if (_propertiesOverlay == null)
            {
                BuildPropertiesModal();
                _rootGrid.Children.Add(_propertiesOverlay);
            }
            _propTitleText.Text = item.FolderName;
            _propDetailsText.Text = string.Format(
                "Name:       {0}\nCategory:   {1}\nSubfolders: {2}\nVideos:     {3}\nPath:       {4}",
                item.FolderName,
                item.Category.ToString(),
                item.SubfolderCount,
                item.VideoCount,
                item.FolderPath);
            _propertiesOverlay.Visibility = Visibility.Visible;
        }

        private void OpenFolderCategoryMenu(UIElement target, LibraryFolderItem folderItem, bool includeProperties)
        {
            if (target == null || folderItem == null) return;
            ContextMenu menu = new ContextMenu
            {
                PlacementTarget = target,
                Placement = PlacementMode.Bottom
            };

            if (includeProperties)
            {
                MenuItem syncItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.RefreshCw, "Sync Cover") };
                syncItem.Click += delegate { OpenTmdbSyncModal(folderItem); };
                menu.Items.Add(syncItem);

                if (_tmdbService.GetFolderMeta(folderItem.FolderPath) != null)
                {
                    MenuItem clearSyncItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.X, "Clear Synced Cover") };
                    clearSyncItem.Click += delegate
                    {
                        _tmdbService.ClearFolderMeta(folderItem.FolderPath);
                        if (_isLibraryPageOpen) RefreshLibraryPage();
                        ShowToast("Cleared synced cover");
                    };
                    menu.Items.Add(clearSyncItem);
                }

                MenuItem propItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.Info, "Properties") };
                propItem.Click += delegate { ShowFolderPropertiesModal(folderItem); };
                menu.Items.Add(propItem);
                menu.Items.Add(new Separator());
            }

            MenuItem setCatParent = new MenuItem { Header = CreateMenuHeader(LucideIcon.Tag, "Set Category") };

            MenuItem moviesItem = new MenuItem
            {
                Header = (folderItem.Category == FolderCategory.Movies ? "✓  " : "    ") + "Movies",
                Foreground = folderItem.Category == FolderCategory.Movies ? AccentPrimary : TextPrimary
            };
            moviesItem.Click += delegate { SetSubfolderCategory(folderItem, FolderCategory.Movies); };

            MenuItem seriesItem = new MenuItem
            {
                Header = (folderItem.Category == FolderCategory.Series ? "✓  " : "    ") + "Series",
                Foreground = folderItem.Category == FolderCategory.Series ? CreateBrush(92, 184, 255) : TextPrimary
            };
            seriesItem.Click += delegate { SetSubfolderCategory(folderItem, FolderCategory.Series); };

            MenuItem generalItem = new MenuItem
            {
                Header = (folderItem.Category == FolderCategory.General ? "✓  " : "    ") + "General",
                Foreground = folderItem.Category == FolderCategory.General ? AccentPrimary : TextPrimary
            };
            generalItem.Click += delegate { SetSubfolderCategory(folderItem, FolderCategory.General); };

            setCatParent.Items.Add(moviesItem);
            setCatParent.Items.Add(seriesItem);
            setCatParent.Items.Add(generalItem);
            menu.Items.Add(setCatParent);

            menu.IsOpen = true;
        }

        private void OnLibraryFolderCardClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            LibraryFolderItem item = fe != null ? fe.DataContext as LibraryFolderItem : null;
            if (item != null)
            {
                e.Handled = true;
                OpenLibraryFolder(item.FolderPath, item.RootFolderPath);
            }
        }

        private void OnLibraryFolderMoreClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            Button btn = sender as Button;
            LibraryFolderItem item = btn != null ? btn.DataContext as LibraryFolderItem : null;
            if (btn != null && item != null) OpenFolderCategoryMenu(btn, item, true);
        }

        private void OnLibraryFolderRightClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            LibraryFolderItem item = fe != null ? fe.DataContext as LibraryFolderItem : null;
            if (fe != null && item != null)
            {
                e.Handled = true;
                OpenFolderCategoryMenu(fe, item, true);
            }
        }

        private void ApplyFilterAndSort()
        {
            IEnumerable<VideoItem> seq = _allVideos;
            if (!string.IsNullOrEmpty(_activeSourceFilter))
            {
                seq = seq.Where(delegate(VideoItem v)
                {
                    return string.Equals(v.SourceFolder, _activeSourceFilter, StringComparison.OrdinalIgnoreCase);
                });
            }
            if (_showFavoritesOnly)
            {
                seq = seq.Where(delegate(VideoItem v) { return v.IsFavorite; });
            }

            seq = seq.OrderBy(delegate(VideoItem v) { return v.FileName; }, StringComparer.OrdinalIgnoreCase);

            _filteredVideos.Clear();
            foreach (VideoItem v in seq)
            {
                _filteredVideos.Add(v);
            }

            string sourceSuffix = string.Empty;
            if (!string.IsNullOrEmpty(_activeSourceFilter))
            {
                sourceSuffix = "  •  " + GetFolderDisplayName(_activeSourceFilter);
            }
            else if (_settings.Sources.Count > 1)
            {
                sourceSuffix = string.Format("  •  {0} sources", _settings.Sources.Count);
            }

            _folderCountText.Text = string.Format("{0} video{1}{2}{3}",
                _filteredVideos.Count,
                _filteredVideos.Count == 1 ? string.Empty : "s",
                sourceSuffix,
                _showFavoritesOnly ? "  •  favorites" : string.Empty);
            UpdateEmptyState();
        }

        private void UpdateEmptyState()
        {
            if (_settings.Sources.Count == 0)
            {
                EnsureLandingOverlayBuilt();
                _landingOverlay.Visibility = Visibility.Visible;
                _homeEmptyState.Visibility = Visibility.Collapsed;
                return;
            }

            if (_landingOverlay != null) _landingOverlay.Visibility = Visibility.Collapsed;
            bool anySourceExists = _settings.Sources.Any(delegate(string s) { return Directory.Exists(s); });

            if (!anySourceExists)
            {
                _homeEmptyTitle.Text = "Source folders unavailable";
                _homeEmptySub.Text = "Configured source folders could not be found. Check external drives or add a folder.";
                _homeEmptyBtn.Content = "Add a folder";
                _homeEmptyState.Visibility = Visibility.Visible;
            }
            else if (_allVideos.Count == 0)
            {
                _homeEmptyTitle.Text = "No playable videos found";
                _homeEmptySub.Text = "Your source folders have no supported videos (.mp4, .mkv).";
                _homeEmptyBtn.Content = "Add another folder";
                _homeEmptyState.Visibility = Visibility.Visible;
            }
            else if (_showFavoritesOnly && _filteredVideos.Count == 0)
            {
                _homeEmptyTitle.Text = "No favorite videos yet";
                _homeEmptySub.Text = "Click ⋮ on any video card to add it to Favorites.";
                _homeEmptyBtn.Content = "Show all videos";
                _homeEmptyState.Visibility = Visibility.Visible;
            }
            else if (!string.IsNullOrEmpty(_activeSourceFilter) && _filteredVideos.Count == 0)
            {
                _homeEmptyTitle.Text = "No videos in this source";
                _homeEmptySub.Text = "This source folder has no supported videos (.mp4, .mkv).";
                _homeEmptyBtn.Content = "Show all sources";
                _homeEmptyState.Visibility = Visibility.Visible;
            }
            else
            {
                _homeEmptyState.Visibility = Visibility.Collapsed;
            }
        }

        // ============================================================
        // Card Hover Playback & Card Actions
        // ============================================================

        private void OnCardMouseEnter(object sender, MouseEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            VideoItem item = fe.DataContext as VideoItem;
            if (item != null && _viewMode == PlayerViewMode.Library)
            {
                EnsureHoverController();
                _hoverController.RequestHover(item);
            }
        }

        private void OnCardMouseLeave(object sender, MouseEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null) return;
            VideoItem item = fe.DataContext as VideoItem;
            if (item != null && _hoverController != null)
            {
                _hoverController.CancelHover(item);
            }
        }

        private void OnCardThumbnailClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            VideoItem item = fe != null ? fe.DataContext as VideoItem : null;
            if (item != null) PlayVideoFromLibrary(item, true);
        }

        private void OnCardPlayNextClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            FrameworkElement fe = sender as FrameworkElement;
            VideoItem item = fe != null ? fe.DataContext as VideoItem : null;
            if (item != null)
            {
                AddToQueue(item, true);
                ShowToast("Playing Next: " + item.DisplayName);
            }
        }

        private static UIElement CreateMenuHeader(LucideIcon icon, string text)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new LucideIconControl(icon, 16) { Margin = new Thickness(0, 0, 10, 0) });
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = BodyFont,
                FontSize = 13.6, // 0.85rem
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            });
            return sp;
        }

        private void OnCardMoreClick(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            Button btn = sender as Button;
            VideoItem item = btn != null ? btn.DataContext as VideoItem : null;
            if (btn == null || item == null) return;

            ContextMenu menu = new ContextMenu
            {
                PlacementTarget = btn,
                Placement = PlacementMode.Bottom
            };

            MenuItem favItem = new MenuItem
            {
                Header = CreateMenuHeader(
                    item.IsFavorite ? LucideIcon.StarOff : LucideIcon.Star,
                    item.IsFavorite ? "Remove Favorite" : "Add Favorite")
            };
            favItem.Click += delegate
            {
                item.IsFavorite = !item.IsFavorite;
                if (item.IsFavorite) _settings.Favorites.Add(item.FilePath);
                else _settings.Favorites.Remove(item.FilePath);
                _settings.Save();
                if (_showFavoritesOnly) ApplyFilterAndSort();
            };

            MenuItem nextItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.ListVideo, "Play Next") };
            nextItem.Click += delegate
            {
                AddToQueue(item, true);
                ShowToast("Playing Next: " + item.DisplayName);
            };

            MenuItem propItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.Info, "Properties") };
            propItem.Click += delegate { ShowPropertiesModal(item); };

            MenuItem delItem = new MenuItem
            {
                Header = CreateMenuHeader(LucideIcon.Trash2, "Delete"),
                Foreground = WebplayerTheme.DangerRed
            };
            delItem.Click += delegate
            {
                bool permanent = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                DeleteFileByPath(item.FilePath, permanent);
            };

            menu.Items.Add(favItem);
            menu.Items.Add(nextItem);
            menu.Items.Add(propItem);
            if (_isLibraryPageOpen && _isSeriesPageActive)
            {
                MenuItem assignItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.Hash, "Assign Season / Ep") };
                assignItem.Click += delegate { OpenAssignEpisodeModal(item); };
                menu.Items.Add(assignItem);
            }
            menu.Items.Add(delItem);
            menu.IsOpen = true;
        }

        private void OnQueueItemRightClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            QueueEntry entry = fe != null ? fe.DataContext as QueueEntry : null;
            if (fe == null || entry == null) return;

            ContextMenu menu = new ContextMenu();
            MenuItem upItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.ChevronUp, "Move Up") };
            upItem.Click += delegate
            {
                int idx = _queueEntries.IndexOf(entry);
                if (idx > 0) { _queueEntries.Move(idx, idx - 1); ReindexQueue(); }
            };
            MenuItem downItem = new MenuItem { Header = CreateMenuHeader(LucideIcon.ChevronDown, "Move Down") };
            downItem.Click += delegate
            {
                int idx = _queueEntries.IndexOf(entry);
                if (idx >= 0 && idx < _queueEntries.Count - 1) { _queueEntries.Move(idx, idx + 1); ReindexQueue(); }
            };
            MenuItem remItem = new MenuItem
            {
                Header = CreateMenuHeader(LucideIcon.X, "Remove from Up Next"),
                Foreground = WebplayerTheme.DangerRed
            };
            remItem.Click += delegate
            {
                if (_currentQueueEntry == entry) _currentQueueEntry = null;
                _queueEntries.Remove(entry);
                ReindexQueue();
            };
            menu.Items.Add(upItem);
            menu.Items.Add(downItem);
            menu.Items.Add(remItem);
            fe.ContextMenu = menu;
        }

        // ============================================================
        // Queue Management
        // ============================================================

        private QueueEntry AddToQueue(VideoItem item, bool playNext)
        {
            if (item == null) return null;
            QueueEntry entry = new QueueEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                Video = item
            };

            if (playNext && _currentQueueEntry != null)
            {
                int idx = _queueEntries.IndexOf(_currentQueueEntry);
                if (idx >= 0 && idx + 1 <= _queueEntries.Count)
                {
                    _queueEntries.Insert(idx + 1, entry);
                }
                else
                {
                    _queueEntries.Add(entry);
                }
            }
            else
            {
                _queueEntries.Add(entry);
            }

            item.InQueue = true;
            ReindexQueue();
            return entry;
        }

        private void QueueAllFolderVideos()
        {
            if (_filteredVideos.Count == 0) return;
            foreach (VideoItem v in _filteredVideos)
            {
                bool exists = _queueEntries.Any(delegate(QueueEntry q)
                {
                    return string.Equals(q.FilePath, v.FilePath, StringComparison.OrdinalIgnoreCase);
                });
                if (!exists)
                {
                    AddToQueue(v, false);
                }
            }
            ShowToast(string.Format("Queued {0} videos", _filteredVideos.Count));
        }

        private void ClearQueue()
        {
            _queueEntries.Clear();
            foreach (VideoItem v in _allVideos) v.InQueue = false;
            foreach (VideoItem v in _libraryFolderVideos) v.InQueue = false;
            _currentQueueEntry = null;
            ReindexQueue();
        }

        private void ReindexQueue()
        {
            int curIdx = -1;
            for (int i = 0; i < _queueEntries.Count; i++)
            {
                _queueEntries[i].IndexDisplay = i + 1;
                bool isCur = (_queueEntries[i] == _currentQueueEntry);
                if (isCur) curIdx = i;
                _queueEntries[i].IsCurrent = isCur;
                _queueEntries[i].RefreshFromVideo();
            }
            if (_queueHeaderCount != null)
            {
                _queueHeaderCount.Text = string.Format("{0} / {1}", curIdx >= 0 ? curIdx + 1 : 0, _queueEntries.Count);
            }
        }

        private void OnQueueItemClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            QueueEntry entry = fe != null ? fe.DataContext as QueueEntry : null;
            if (entry != null) PlayQueueEntry(entry);
        }

        private void OnQueueUpClick(object sender, RoutedEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            QueueEntry entry = fe != null ? fe.DataContext as QueueEntry : null;
            if (entry == null) return;
            int idx = _queueEntries.IndexOf(entry);
            if (idx > 0)
            {
                _queueEntries.Move(idx, idx - 1);
                ReindexQueue();
            }
        }

        private void OnQueueDownClick(object sender, RoutedEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            QueueEntry entry = fe != null ? fe.DataContext as QueueEntry : null;
            if (entry == null) return;
            int idx = _queueEntries.IndexOf(entry);
            if (idx >= 0 && idx < _queueEntries.Count - 1)
            {
                _queueEntries.Move(idx, idx + 1);
                ReindexQueue();
            }
        }

        private void OnQueueRemoveClick(object sender, RoutedEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            QueueEntry entry = fe != null ? fe.DataContext as QueueEntry : null;
            if (entry == null) return;
            if (_currentQueueEntry == entry) _currentQueueEntry = null;
            _queueEntries.Remove(entry);
            ReindexQueue();
        }

        // ============================================================
        // Playback & View Modes (Theater / In-App PiP / Pop-Out PiP)
        // ============================================================

        private void PlayVideoFromLibrary(VideoItem item, bool openTheater)
        {
            if (item == null || !File.Exists(item.FilePath)) return;
            if (_hoverController != null) _hoverController.StopImmediate();

            // Populate Up Next queue from active view list (opened Library subfolder or Home library)
            if (_queueEntries.Count == 0)
            {
                List<VideoItem> list = (_isLibraryPageOpen && _libraryFolderVideos.Count > 0)
                    ? new List<VideoItem>(_libraryFolderVideos)
                    : new List<VideoItem>(_filteredVideos);
                if (_settings.Shuffle && list.Count > 1)
                {
                    list.Remove(item);
                    list = list.OrderBy(delegate(VideoItem v) { return _rng.Next(); }).ToList();
                    list.Insert(0, item);
                }
                foreach (VideoItem v in list)
                {
                    _queueEntries.Add(new QueueEntry { Id = Guid.NewGuid().ToString("N"), Video = v });
                    v.InQueue = true;
                }
            }

            QueueEntry match = _queueEntries.FirstOrDefault(delegate(QueueEntry q)
            {
                return string.Equals(q.FilePath, item.FilePath, StringComparison.OrdinalIgnoreCase);
            });
            if (match == null)
            {
                match = AddToQueue(item, false);
            }

            PlayQueueEntry(match);
            if (openTheater && _viewMode == PlayerViewMode.Library)
            {
                SwitchViewMode(PlayerViewMode.Theater);
            }
        }

        private void PlayQueueEntry(QueueEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FilePath) || !File.Exists(entry.FilePath)) return;

            if (_hoverController != null) _hoverController.StopImmediate();
            if (_seekPreviewController != null) _seekPreviewController.ReleaseMedia();
            ClearPendingSeekState();
            EnsurePlayerViewBuilt();

            if (_isAudioMediaActive)
            {
                _isAudioMediaActive = false;
                _currentAudioEntry = null;
                _currentAudioTrack = null;
                foreach (AudioTrackItem at in _allAudioTracks) at.IsPlaying = false;
                ReindexAudioQueue();
                if (_musicPage != null) _musicPage.SetCurrentTrack(null);
                UpdateMusicMiniBarVisibility();
            }

            _currentQueueEntry = entry;
            _currentPlayingPath = entry.FilePath;
            _hasActiveMedia = true;

            foreach (VideoItem v in _allVideos)
            {
                v.IsPlaying = string.Equals(v.FilePath, _currentPlayingPath, StringComparison.OrdinalIgnoreCase);
            }
            foreach (VideoItem v in _libraryFolderVideos)
            {
                v.IsPlaying = string.Equals(v.FilePath, _currentPlayingPath, StringComparison.OrdinalIgnoreCase);
            }
            ReindexQueue();

            EnsureVideoPanelAttachedForCurrentMode();
            EnsureMainVlcReady();
            _mainPlayer.SetHwnd(_videoPanel.Handle);
            _mainPlayer.LoadAndPlay(entry.FilePath);
            ApplyBasePlaybackRate();

            _nowPlayingTitle.Text = entry.DisplayName;
            if (_watchTitleText != null) _watchTitleText.Text = entry.DisplayName;
            UpdateWatchSubtitle(entry, 0);
            if (_inAppPipOverlay != null) _inAppPipOverlay.SetTitle(entry.DisplayName);
            if (_popOutWindow != null) _popOutWindow.SetTitle(entry.DisplayName);
            if (_playPauseIcon != null) _playPauseIcon.Kind = LucideIcon.Pause;

            UpdateInAppPipVisibility();
            SyncHudPosition();
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
        }

        private void PlayNextInQueue(bool fromAutoEnd)
        {
            if (_queueEntries.Count == 0)
            {
                if (fromAutoEnd) StopAndClearPlayback();
                return;
            }

            if (fromAutoEnd && _settings.Loop == LoopMode.One && _currentQueueEntry != null)
            {
                PlayQueueEntry(_currentQueueEntry);
                return;
            }

            if (_settings.Shuffle && _queueEntries.Count > 1)
            {
                List<QueueEntry> candidates = _queueEntries.Where(delegate(QueueEntry q) { return q != _currentQueueEntry; }).ToList();
                if (candidates.Count > 0)
                {
                    PlayQueueEntry(candidates[_rng.Next(candidates.Count)]);
                    return;
                }
            }

            int idx = _currentQueueEntry != null ? _queueEntries.IndexOf(_currentQueueEntry) : -1;
            int nextIdx = idx + 1;
            if (nextIdx < _queueEntries.Count)
            {
                PlayQueueEntry(_queueEntries[nextIdx]);
            }
            else if (_settings.Loop == LoopMode.All)
            {
                PlayQueueEntry(_queueEntries[0]);
            }
            else if (fromAutoEnd)
            {
                if (_playPauseIcon != null) _playPauseIcon.Kind = LucideIcon.Play;
                if (_viewMode == PlayerViewMode.Theater)
                {
                    SwitchViewMode(PlayerViewMode.Library);
                }
            }
        }

        private void PlayPreviousInQueue()
        {
            if (_queueEntries.Count == 0) return;
            if (_hasActiveMedia && _mainPlayer != null && _mainPlayer.TimeMs > 3000)
            {
                SeekToRatio(0.0);
                return;
            }

            int idx = _currentQueueEntry != null ? _queueEntries.IndexOf(_currentQueueEntry) : 0;
            int prevIdx = idx - 1;
            if (prevIdx >= 0)
            {
                PlayQueueEntry(_queueEntries[prevIdx]);
            }
            else if (_settings.Loop == LoopMode.All)
            {
                PlayQueueEntry(_queueEntries[_queueEntries.Count - 1]);
            }
        }

        private void PlayAudioTrack(AudioTrackItem track)
        {
            if (track == null || string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath)) return;

            if (_audioQueueEntries.Count == 0)
            {
                List<AudioTrackItem> list = new List<AudioTrackItem>(_filteredAudioTracks);
                if (_settings.Shuffle && list.Count > 1)
                {
                    list.Remove(track);
                    list = list.OrderBy(delegate(AudioTrackItem t) { return _rng.Next(); }).ToList();
                    list.Insert(0, track);
                }
                foreach (AudioTrackItem t in list)
                {
                    _audioQueueEntries.Add(new AudioQueueEntry { Id = Guid.NewGuid().ToString("N"), Track = t });
                    t.InQueue = true;
                }
            }

            AudioQueueEntry match = _audioQueueEntries.FirstOrDefault(delegate(AudioQueueEntry q)
            {
                return string.Equals(q.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase);
            });
            if (match == null)
            {
                match = AddAudioToQueue(track, false);
            }

            PlayAudioQueueEntry(match);
        }

        private AudioQueueEntry AddAudioToQueue(AudioTrackItem track, bool playNext)
        {
            if (track == null) return null;
            AudioQueueEntry entry = new AudioQueueEntry { Id = Guid.NewGuid().ToString("N"), Track = track };
            track.InQueue = true;

            if (playNext && _currentAudioEntry != null)
            {
                int idx = _audioQueueEntries.IndexOf(_currentAudioEntry);
                if (idx >= 0 && idx + 1 <= _audioQueueEntries.Count)
                {
                    _audioQueueEntries.Insert(idx + 1, entry);
                }
                else
                {
                    _audioQueueEntries.Add(entry);
                }
            }
            else
            {
                _audioQueueEntries.Add(entry);
            }

            ReindexAudioQueue();
            ShowToast(playNext ? "Playing next: " + track.DisplayTitle : "Added to queue: " + track.DisplayTitle);
            return entry;
        }

        private void PlayAudioQueueEntry(AudioQueueEntry entry)
        {
            if (entry == null || entry.Track == null || !File.Exists(entry.FilePath)) return;

            if (_hoverController != null) _hoverController.StopImmediate();
            if (_seekPreviewController != null) _seekPreviewController.ReleaseMedia();
            ClearPendingSeekState();

            // Clear active video state cleanly before switching shared LibVlcPlayer to audio
            _hasActiveMedia = false;
            _currentPlayingPath = null;
            _currentQueueEntry = null;
            foreach (VideoItem v in _allVideos) v.IsPlaying = false;
            foreach (VideoItem v in _libraryFolderVideos) v.IsPlaying = false;
            ReindexQueue();
            if (_inAppPipCard != null) _inAppPipCard.Visibility = Visibility.Collapsed;
            if (_popOutWindow != null && _popOutWindow.IsVisible) _popOutWindow.Hide();

            _isAudioMediaActive = true;
            _currentAudioEntry = entry;
            _currentAudioTrack = entry.Track;

            foreach (AudioTrackItem t in _allAudioTracks)
            {
                t.IsPlaying = string.Equals(t.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase);
            }
            ReindexAudioQueue();

            EnsureMainVlcReady();
            _ignoreAudioEndedUntilUtc = DateTime.UtcNow.AddMilliseconds(750);
            _deferredSeekRatio = -1.0;
            _mainPlayer.StopAndReleaseMedia();
            _mainPlayer.SetHwnd(IntPtr.Zero);
            _mainPlayer.Volume = _settings.Volume;
            _mainPlayer.Muted = _settings.Muted;
            _mainPlayer.LoadAndPlay(entry.FilePath);
            if (Math.Abs(_audioPlaybackRate - 1.0f) > 0.01f)
            {
                _mainPlayer.Rate = _audioPlaybackRate;
            }

            if (_musicPage != null)
            {
                _musicPage.SetCurrentTrack(_currentAudioTrack);
                _musicPage.UpdatePlaybackProgress(0.0, 0, entry.Track.DurationMs, true);
                _musicPage.SyncVolumeAndMute(_settings.Volume, _settings.Muted);
                _musicPage.SyncPlaybackModes(_settings.Shuffle, _settings.Loop, _audioPlaybackRate);
            }
            if (_musicMiniBar != null)
            {
                _musicMiniBar.SetTrack(_currentAudioTrack);
                _musicMiniBar.UpdateProgress(0.0, true);
            }
            UpdateMusicMiniBarVisibility();
        }

        private void EnsureAudioQueuePopulated()
        {
            if (_audioQueueEntries.Count > 0 || _filteredAudioTracks.Count == 0) return;
            List<AudioTrackItem> list = new List<AudioTrackItem>(_filteredAudioTracks);
            if (_settings.Shuffle && list.Count > 1)
            {
                list = list.OrderBy(delegate(AudioTrackItem t) { return _rng.Next(); }).ToList();
            }
            foreach (AudioTrackItem t in list)
            {
                _audioQueueEntries.Add(new AudioQueueEntry { Id = Guid.NewGuid().ToString("N"), Track = t });
                t.InQueue = true;
            }
            ReindexAudioQueue();
        }

        private void PlayNextAudioInQueue(bool fromAutoEnd)
        {
            if (_audioQueueEntries.Count == 0)
            {
                if (!fromAutoEnd)
                {
                    EnsureAudioQueuePopulated();
                    if (_audioQueueEntries.Count > 0)
                    {
                        PlayAudioQueueEntry(_audioQueueEntries[0]);
                        return;
                    }
                }
                if (fromAutoEnd) StopAndClearAudioPlayback();
                return;
            }

            if (fromAutoEnd && _settings.Loop == LoopMode.One && _currentAudioEntry != null)
            {
                PlayAudioQueueEntry(_currentAudioEntry);
                return;
            }

            if (_settings.Shuffle && _audioQueueEntries.Count > 1)
            {
                List<AudioQueueEntry> candidates = _audioQueueEntries.Where(delegate(AudioQueueEntry q) { return q != _currentAudioEntry; }).ToList();
                if (candidates.Count > 0)
                {
                    PlayAudioQueueEntry(candidates[_rng.Next(candidates.Count)]);
                    return;
                }
            }

            int idx = _currentAudioEntry != null ? _audioQueueEntries.IndexOf(_currentAudioEntry) : -1;
            int nextIdx = idx + 1;
            if (nextIdx < _audioQueueEntries.Count)
            {
                PlayAudioQueueEntry(_audioQueueEntries[nextIdx]);
            }
            else if (_settings.Loop == LoopMode.All)
            {
                PlayAudioQueueEntry(_audioQueueEntries[0]);
            }
            else if (fromAutoEnd && _musicPage != null)
            {
                _musicPage.UpdatePlaybackProgress(0.0, 0, _currentAudioTrack != null ? _currentAudioTrack.DurationMs : 0, false);
            }
            else if (!fromAutoEnd)
            {
                PlayAudioQueueEntry(_audioQueueEntries[0]);
            }
        }

        private void PlayPreviousAudioInQueue()
        {
            if (_audioQueueEntries.Count == 0)
            {
                EnsureAudioQueuePopulated();
                if (_audioQueueEntries.Count > 0) PlayAudioQueueEntry(_audioQueueEntries[0]);
                return;
            }
            if (_isAudioMediaActive && _mainPlayer != null && _mainPlayer.TimeMs > 3000)
            {
                SeekToRatio(0.0);
                return;
            }

            int idx = _currentAudioEntry != null ? _audioQueueEntries.IndexOf(_currentAudioEntry) : 0;
            int prevIdx = idx - 1;
            if (prevIdx >= 0)
            {
                PlayAudioQueueEntry(_audioQueueEntries[prevIdx]);
            }
            else if (_settings.Loop == LoopMode.All)
            {
                PlayAudioQueueEntry(_audioQueueEntries[_audioQueueEntries.Count - 1]);
            }
            else
            {
                SeekToRatio(0.0);
            }
        }

        private void MoveAudioQueueEntry(AudioQueueEntry entry, int delta)
        {
            int idx = _audioQueueEntries.IndexOf(entry);
            int target = idx + delta;
            if (idx < 0 || target < 0 || target >= _audioQueueEntries.Count) return;
            _audioQueueEntries.Move(idx, target);
            ReindexAudioQueue();
        }

        private void RemoveAudioQueueEntry(AudioQueueEntry entry)
        {
            if (entry == null) return;
            bool wasCurrent = entry == _currentAudioEntry;
            _audioQueueEntries.Remove(entry);
            if (entry.Track != null)
            {
                entry.Track.InQueue = _audioQueueEntries.Any(delegate(AudioQueueEntry q) { return q.Track == entry.Track; });
            }
            ReindexAudioQueue();
            if (wasCurrent)
            {
                if (_audioQueueEntries.Count > 0) PlayNextAudioInQueue(false);
                else StopAndClearAudioPlayback();
            }
        }

        private void ClearAudioQueue()
        {
            foreach (AudioQueueEntry q in _audioQueueEntries)
            {
                if (q.Track != null) q.Track.InQueue = false;
            }
            _audioQueueEntries.Clear();
            if (_isAudioMediaActive)
            {
                StopAndClearAudioPlayback();
            }
        }

        private void ReindexAudioQueue()
        {
            for (int i = 0; i < _audioQueueEntries.Count; i++)
            {
                AudioQueueEntry entry = _audioQueueEntries[i];
                entry.IndexDisplay = i + 1;
                entry.IsCurrent = (entry == _currentAudioEntry);
                entry.RefreshFromTrack();
            }
        }

        private void ToggleAudioFavorite(AudioTrackItem track)
        {
            if (track == null || string.IsNullOrEmpty(track.FilePath)) return;
            if (_settings.MusicFavorites.Contains(track.FilePath))
            {
                _settings.MusicFavorites.Remove(track.FilePath);
                track.IsFavorite = false;
                ShowToast("Removed from music favorites");
            }
            else
            {
                _settings.MusicFavorites.Add(track.FilePath);
                track.IsFavorite = true;
                ShowToast("Added to music favorites");
            }
            _settings.Save();
            if (_musicPage != null && _musicPage.ShowFavoritesOnly)
            {
                ApplyAudioFilterAndSort();
            }
        }

        private void StopAndClearAudioPlayback()
        {
            ClearPendingSeekState();
            if (_isAudioMediaActive && _mainPlayer != null)
            {
                _mainPlayer.StopAndReleaseMedia();
            }
            _isAudioMediaActive = false;
            _currentAudioEntry = null;
            _currentAudioTrack = null;
            foreach (AudioTrackItem t in _allAudioTracks) t.IsPlaying = false;
            ReindexAudioQueue();
            if (_musicPage != null) _musicPage.SetCurrentTrack(null);
            UpdateMusicMiniBarVisibility();
        }

        private void UpdateMusicMiniBarVisibility()
        {
            if (_musicMiniBar == null) return;
            bool showMini = _isAudioMediaActive && _currentAudioTrack != null && _viewMode == PlayerViewMode.Library && !_isMusicPageOpen;
            _musicMiniBar.Visibility = showMini ? Visibility.Visible : Visibility.Collapsed;
            ApplyResponsiveMarginsToAllScreens();
        }

        private void StopAndClearPlayback()
        {
            Release2xHold();
            ClearPendingSeekState();
            if (_mainPlayer != null) _mainPlayer.StopAndReleaseMedia();
            if (_seekPreviewController != null) _seekPreviewController.ReleaseMedia();
            _hasActiveMedia = false;
            _currentPlayingPath = null;
            _currentQueueEntry = null;
            if (_nowPlayingTitle != null) _nowPlayingTitle.Text = "Select a video to play";
            if (_watchTitleText != null) _watchTitleText.Text = "Select a video to play";
            if (_watchMetaSubText != null) _watchMetaSubText.Text = "Flux Player";
            if (_inAppPipOverlay != null) _inAppPipOverlay.SetTitle(string.Empty);
            if (_timeElapsedText != null) _timeElapsedText.Text = "00:00";
            if (_timeTotalText != null) _timeTotalText.Text = "00:00";
            if (_seekSlider != null) _seekSlider.Value = 0;
            if (_playPauseIcon != null) _playPauseIcon.Kind = LucideIcon.Play;
            foreach (VideoItem v in _allVideos) v.IsPlaying = false;
            foreach (VideoItem v in _libraryFolderVideos) v.IsPlaying = false;
            ReindexQueue();
            UpdateInAppPipVisibility();
        }

        private void GoHomeFromPlayer()
        {
            if (!_settings.InAppPip && _hasActiveMedia && _mainPlayer != null && _mainPlayer.IsPlaying)
            {
                _mainPlayer.TogglePause();
            }
            SwitchViewMode(PlayerViewMode.Library);
        }

        private void SwitchViewMode(PlayerViewMode target)
        {
            if (_seekPreviewPopup != null) _seekPreviewPopup.IsOpen = false;
            if (_seekBarInteraction != null) _seekBarInteraction.CancelDrag();

            if (target != PlayerViewMode.Theater && _isFullscreen)
            {
                ToggleFullscreen();
            }

            _viewMode = target;

            if (target == PlayerViewMode.Library)
            {
                if (_fsControlsWindow != null) _fsControlsWindow.SetControlsVisible(false, true);
                if (_popOutWindow != null && _popOutWindow.IsVisible) _popOutWindow.Hide();
                if (_playerView != null) _playerView.Visibility = Visibility.Collapsed;
                _homeView.Visibility = Visibility.Visible;
                UpdateInAppPipVisibility();
            }
            else if (target == PlayerViewMode.Theater)
            {
                EnsurePlayerViewBuilt();
                if (_popOutWindow != null && _popOutWindow.IsVisible) _popOutWindow.Hide();
                if (_hoverController != null) _hoverController.StopImmediate();
                if (_inAppPipCard != null) _inAppPipCard.Visibility = Visibility.Collapsed;
                _homeView.Visibility = Visibility.Collapsed;
                _playerView.Visibility = Visibility.Visible;
                EnsureVideoPanelAttachedForCurrentMode();
                UpdateLayout();
                WakeFullscreenControls();
            }
            else if (target == PlayerViewMode.PopOutPip)
            {
                if (_fsControlsWindow != null) _fsControlsWindow.SetControlsVisible(false, true);
                EnsurePopOutWindow();
                if (!string.IsNullOrEmpty(_currentPlayingPath) && _currentQueueEntry != null)
                {
                    _popOutWindow.SetTitle(_currentQueueEntry.DisplayName);
                }
                if (_inAppPipCard != null) _inAppPipCard.Visibility = Visibility.Collapsed;
                if (_playerView != null) _playerView.Visibility = Visibility.Collapsed;
                _homeView.Visibility = Visibility.Visible;
                EnsureVideoPanelAttachedForCurrentMode();
                if (!_popOutWindow.IsVisible)
                {
                    _popOutWindow.Left = SystemParameters.WorkArea.Right - _popOutWindow.Width - 24;
                    _popOutWindow.Top = SystemParameters.WorkArea.Bottom - _popOutWindow.Height - 24;
                    _popOutWindow.Show();
                }
                _popOutWindow.Activate();
            }

            UpdateHeaderModeStyles();
            SyncHudPosition();
        }

        private void UpdateInAppPipVisibility()
        {
            if (_viewMode == PlayerViewMode.Library && _hasActiveMedia && _inAppPipEnabled)
            {
                EnsureInAppPipBuilt();
                _inAppPipCard.Visibility = Visibility.Visible;
                EnsureVideoPanelAttachedForCurrentMode();
            }
            else
            {
                if (_inAppPipCard != null)
                {
                    _inAppPipCard.Visibility = Visibility.Collapsed;
                    if (_inAppPipHost != null && _inAppPipHost.Child == _videoPanel)
                    {
                        _inAppPipHost.Child = null;
                    }
                }
            }
            SyncHudPosition();
        }

        private void EnsureVideoPanelAttachedForCurrentMode()
        {
            EnsureVideoPanel();
            WindowsFormsHost targetHost = null;
            if (_viewMode == PlayerViewMode.Theater)
            {
                EnsurePlayerViewBuilt();
                targetHost = _theaterHost;
            }
            else if (_viewMode == PlayerViewMode.Library && _hasActiveMedia && _inAppPipEnabled)
            {
                EnsureInAppPipBuilt();
                targetHost = _inAppPipHost;
            }
            else if (_viewMode == PlayerViewMode.PopOutPip)
            {
                EnsurePopOutWindow();
                targetHost = _popOutWindow.VideoHost;
            }

            if (targetHost == null) return;
            if (targetHost.Child == _videoPanel) return;

            if (_theaterHost != null && _theaterHost.Child == _videoPanel) _theaterHost.Child = null;
            if (_inAppPipHost != null && _inAppPipHost.Child == _videoPanel) _inAppPipHost.Child = null;
            if (_popOutWindow != null && _popOutWindow.VideoHost.Child == _videoPanel) _popOutWindow.VideoHost.Child = null;

            targetHost.Child = _videoPanel;
        }

        private void TogglePopOutPip()
        {
            if (_viewMode == PlayerViewMode.PopOutPip)
            {
                SwitchViewMode(PlayerViewMode.Theater);
            }
            else
            {
                SwitchViewMode(PlayerViewMode.PopOutPip);
            }
        }

        private void UpdateHeaderModeStyles()
        {
            ApplyRailStyle(_railHomeBtn, _viewMode == PlayerViewMode.Library && !_isLibraryPageOpen && !_isMusicPageOpen && !_showFavoritesOnly);
            ApplyRailStyle(_railMusicBtn, _viewMode == PlayerViewMode.Library && _isMusicPageOpen);
            ApplyRailStyle(_railFavBtn, _viewMode == PlayerViewMode.Library && !_isLibraryPageOpen && !_isMusicPageOpen && _showFavoritesOnly);
            ApplyRailStyle(_railLibraryBtn, _viewMode == PlayerViewMode.Library && _isLibraryPageOpen);
            ApplyRailStyle(_railSettingsBtn, _settingsOverlay != null && _settingsOverlay.Visibility == Visibility.Visible);
            UpdateQueueModeButtonStyles();
        }

        private static void ApplyRailStyle(Button btn, bool active)
        {
            if (btn == null) return;
            btn.Background = active ? WebplayerTheme.NavHoverBg : Brushes.Transparent;
            btn.Foreground = active ? AccentPrimary : TextMuted;
            btn.BorderBrush = Brushes.Transparent;
        }

        private void ClampInAppPipPosition()
        {
            if (_inAppPipCard == null || _homeView == null || _homeView.ActualWidth <= 0 || _homeView.ActualHeight <= 0) return;
            double maxNegX = -Math.Max(0, _homeView.ActualWidth - _inAppPipCard.Width - 28);
            double maxNegY = -Math.Max(0, _homeView.ActualHeight - _inAppPipCard.Height - 28);
            if (_inAppPipTransform.X > 0) _inAppPipTransform.X = 0;
            if (_inAppPipTransform.Y > 0) _inAppPipTransform.Y = 0;
            if (_inAppPipTransform.X < maxNegX) _inAppPipTransform.X = maxNegX;
            if (_inAppPipTransform.Y < maxNegY) _inAppPipTransform.Y = maxNegY;
        }

        private bool IsAnyModalOpen()
        {
            return (_settingsOverlay != null && _settingsOverlay.Visibility == Visibility.Visible) ||
                   (_propertiesOverlay != null && _propertiesOverlay.Visibility == Visibility.Visible) ||
                   (_tmdbSyncOverlay != null && _tmdbSyncOverlay.Visibility == Visibility.Visible) ||
                   (_assignEpOverlay != null && _assignEpOverlay.Visibility == Visibility.Visible) ||
                   (_deleteConfirmOverlay != null && _deleteConfirmOverlay.Visibility == Visibility.Visible) ||
                   (_landingOverlay != null && _landingOverlay.Visibility == Visibility.Visible);
        }

        private void SyncHudPosition()
        {
            bool showInAppOverlay = (_viewMode == PlayerViewMode.Library && _inAppPipCard != null && _inAppPipCard.IsVisible && _inAppPipHost != null && _inAppPipHost.IsVisible && !IsAnyModalOpen());
            if (_inAppPipOverlay != null)
            {
                _inAppPipOverlay.SyncAndUpdateHover(_inAppPipHost, this, showInAppOverlay);
            }

            if (_hudWindow == null) return;

            if (_viewMode == PlayerViewMode.Theater && _theaterHost != null && _theaterHost.IsVisible)
            {
                _hudWindow.SyncToVisual(_theaterHost, this);
            }
            else if (_viewMode == PlayerViewMode.Library && _inAppPipCard != null && _inAppPipCard.IsVisible && _inAppPipHost != null && _inAppPipHost.IsVisible)
            {
                _hudWindow.SyncToVisual(_inAppPipHost, this);
            }
            else if (_viewMode == PlayerViewMode.PopOutPip && _popOutWindow != null && _popOutWindow.IsVisible)
            {
                _hudWindow.SyncToVisual(_popOutWindow.VideoHost, _popOutWindow);
            }
            else
            {
                if (_hudWindow.IsVisible) _hudWindow.Hide();
            }
        }

        // ============================================================
        // Delete File Safely (Releasing LibVLC Handles First)
        // ============================================================

        private void DeleteFileByPath(string filePath, bool permanent)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;

            if (_deleteConfirmOverlay == null)
            {
                BuildDeleteConfirmModal();
                _rootGrid.Children.Add(_deleteConfirmOverlay);
            }

            string name = Path.GetFileName(filePath);
            _pendingDeletePath = filePath;
            _pendingDeletePermanent = permanent;

            _deleteConfirmTitle.Text = permanent ? "Delete Permanently" : "Move to Recycle Bin";
            _deleteConfirmMessage.Text = permanent
                ? string.Format("Permanently delete \"{0}\"?", name)
                : string.Format("Move \"{0}\" to the Recycle Bin?", name);
            _deleteConfirmSubtext.Text = permanent
                ? "This file will be removed from disk and cannot be undone."
                : "You can restore it later from the Windows Recycle Bin.";
            _deleteConfirmSubtext.Foreground = permanent ? TallyBrush : TextMuted;
            _deleteConfirmActionBtn.Content = permanent ? "Delete Permanently" : "Move to Recycle Bin";

            _deleteConfirmOverlay.Visibility = Visibility.Visible;
        }

        private void ExecuteDeleteFileByPath(string filePath, bool permanent)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;

            string name = Path.GetFileName(filePath);
            bool wasPlayingThis = string.Equals(_currentPlayingPath, filePath, StringComparison.OrdinalIgnoreCase);

            // Release all LibVLC locks before deleting
            if (_hoverController != null) _hoverController.ReleaseIfFile(filePath);
            if (_seekPreviewController != null) _seekPreviewController.ReleaseIfFile(filePath);
            _thumbService.ReleaseFileLock(filePath);

            int nextIndexAfterDelete = -1;
            if (wasPlayingThis)
            {
                if (_currentQueueEntry != null)
                {
                    nextIndexAfterDelete = _queueEntries.IndexOf(_currentQueueEntry);
                }
                StopAndClearPlayback();
            }

            try
            {
                if (permanent)
                {
                    File.Delete(filePath);
                }
                else
                {
                    FileSystem.DeleteFile(filePath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                }
            }
            catch (Exception ex)
            {
                _thumbService.ClearFileBlock();
                ShowToast("Could not delete file: " + ex.Message);
                return;
            }
            finally
            {
                _thumbService.ClearFileBlock();
            }

            // Remove from library and queue
            _videoCache.Remove(filePath);
            _thumbEnqueuedPaths.Remove(filePath);

            List<VideoItem> toRemoveLib = _allVideos.Where(delegate(VideoItem v)
            {
                return string.Equals(v.FilePath, filePath, StringComparison.OrdinalIgnoreCase);
            }).ToList();
            foreach (VideoItem v in toRemoveLib) _allVideos.Remove(v);

            List<VideoItem> toRemoveFolderLib = _libraryFolderVideos.Where(delegate(VideoItem v)
            {
                return string.Equals(v.FilePath, filePath, StringComparison.OrdinalIgnoreCase);
            }).ToList();
            foreach (VideoItem v in toRemoveFolderLib) _libraryFolderVideos.Remove(v);

            List<QueueEntry> toRemoveQ = _queueEntries.Where(delegate(QueueEntry q)
            {
                return string.Equals(q.FilePath, filePath, StringComparison.OrdinalIgnoreCase);
            }).ToList();
            foreach (QueueEntry q in toRemoveQ) _queueEntries.Remove(q);

            ReindexQueue();
            if (_isLibraryPageOpen) RefreshLibraryPage();
            ApplyFilterAndSort();
            RefreshSettingsSourcesList();

            ShowToast(permanent ? "Deleted permanently: " + name : "Moved to Recycle Bin: " + name);

            if (wasPlayingThis && _queueEntries.Count > 0)
            {
                int targetIdx = Math.Max(0, Math.Min(nextIndexAfterDelete, _queueEntries.Count - 1));
                PlayQueueEntry(_queueEntries[targetIdx]);
            }
        }

        // ============================================================
        // Playback Controls, Tracks, Seek Preview, Fullscreen, 2x Hold
        // ============================================================

        private void OnPlaybackTick(object sender, EventArgs e)
        {
            if (_viewMode == PlayerViewMode.Theater)
            {
                UpdateFullscreenMouseActivity();
            }
            else if (_fsControlsWindow != null && _fsControlsWindow.IsVisible)
            {
                _fsControlsWindow.SetControlsVisible(false, true);
            }

            if (_isAudioMediaActive && _mainPlayer != null)
            {
                LibVlcState ast = _mainPlayer.State;
                if (ast == LibVlcState.Ended)
                {
                    if (DateTime.UtcNow >= _ignoreAudioEndedUntilUtc)
                    {
                        PlayNextAudioInQueue(true);
                    }
                    return;
                }

                bool aPlaying = (ast == LibVlcState.Playing);
                long aCur = _mainPlayer.TimeMs;
                long aLen = _mainPlayer.LengthMs;
                if (aLen <= 0 && _currentAudioTrack != null && _currentAudioTrack.DurationMs > 0)
                {
                    aLen = _currentAudioTrack.DurationMs;
                }
                float aRawPos = _mainPlayer.Position;

                if (_deferredSeekRatio >= 0.0 && (ast == LibVlcState.Playing || ast == LibVlcState.Paused) && _mainPlayer.LengthMs > 0)
                {
                    double defA = _deferredSeekRatio;
                    _deferredSeekRatio = -1.0;
                    SeekToRatio(defA);
                    return;
                }

                float aPos = (aLen > 0 && aCur >= 0)
                    ? (float)Math.Max(0.0, Math.Min(1.0, (double)aCur / aLen))
                    : Math.Max(0.0f, Math.Min(1.0f, aRawPos));

                if (_currentAudioTrack != null && aLen > 0 && _currentAudioTrack.DurationMs <= 0)
                {
                    _currentAudioTrack.DurationMs = aLen;
                    if (_currentAudioEntry != null) _currentAudioEntry.RefreshFromTrack();
                }

                float aDisplayPos = aPos;
                long aDisplayCur = aCur;
                if (DateTime.UtcNow < _pendingSeekUntilUtc && _pendingSeekTargetRatio >= 0.0)
                {
                    long catchUpMs = aLen > 0 ? Math.Max(150, Math.Min(900, aLen / 20)) : 900;
                    bool caughtUp = (aLen > 0 && _pendingSeekTargetMs >= 0 && aCur >= 0 && Math.Abs(aCur - _pendingSeekTargetMs) < catchUpMs)
                        || (aLen <= 0 && Math.Abs(aPos - _pendingSeekTargetRatio) < 0.012);
                    if (caughtUp)
                    {
                        _pendingSeekUntilUtc = DateTime.MinValue;
                    }
                    else
                    {
                        aDisplayPos = (float)_pendingSeekTargetRatio;
                        aDisplayCur = _pendingSeekTargetMs >= 0
                            ? _pendingSeekTargetMs
                            : (aLen > 0 ? (long)Math.Round(_pendingSeekTargetRatio * aLen) : aCur);
                    }
                }

                if (_musicPage != null) _musicPage.UpdatePlaybackProgress(aDisplayPos, aDisplayCur, aLen, aPlaying);
                if (_musicMiniBar != null && _musicMiniBar.Visibility == Visibility.Visible)
                {
                    _musicMiniBar.UpdateProgress(aDisplayPos, aPlaying);
                }
                return;
            }

            if (!_hasActiveMedia || _mainPlayer == null) return;

            LibVlcState st = _mainPlayer.State;
            if (st == LibVlcState.Ended)
            {
                PlayNextInQueue(true);
                return;
            }

            bool playing = (st == LibVlcState.Playing);
            if (_playPauseIcon != null) _playPauseIcon.Kind = playing ? LucideIcon.Pause : LucideIcon.Play;

            long cur = _mainPlayer.TimeMs;
            long len = _mainPlayer.LengthMs;
            float rawPos = _mainPlayer.Position;

            if (_deferredSeekRatio >= 0.0 && (st == LibVlcState.Playing || st == LibVlcState.Paused) && len > 0)
            {
                double deferred = _deferredSeekRatio;
                _deferredSeekRatio = -1.0;
                SeekToRatio(deferred);
                return;
            }

            float pos = (len > 0 && cur >= 0)
                ? (float)Math.Max(0.0, Math.Min(1.0, (double)cur / len))
                : Math.Max(0.0f, Math.Min(1.0f, rawPos));

            if (_currentQueueEntry != null && _currentQueueEntry.Video != null && len > 0 && _currentQueueEntry.Video.DurationMs <= 0)
            {
                _currentQueueEntry.Video.DurationMs = len;
                _currentQueueEntry.RefreshFromVideo();
                UpdateWatchSubtitle(_currentQueueEntry, len);
            }

            float displayPos = pos;
            long displayCur = cur;
            if (DateTime.UtcNow < _pendingSeekUntilUtc && _pendingSeekTargetRatio >= 0.0)
            {
                long catchUpThresholdMs = len > 0 ? Math.Max(150, Math.Min(900, len / 20)) : 900;
                bool caughtUp = (len > 0 && _pendingSeekTargetMs >= 0 && cur >= 0 && Math.Abs(cur - _pendingSeekTargetMs) < catchUpThresholdMs)
                    || (len <= 0 && Math.Abs(pos - _pendingSeekTargetRatio) < 0.012);
                if (caughtUp)
                {
                    _pendingSeekUntilUtc = DateTime.MinValue;
                }
                else
                {
                    displayPos = (float)_pendingSeekTargetRatio;
                    displayCur = _pendingSeekTargetMs >= 0
                        ? _pendingSeekTargetMs
                        : (len > 0 ? (long)Math.Round(_pendingSeekTargetRatio * len) : cur);
                }
            }

            if (_seekBarInteraction == null || !_seekBarInteraction.IsDragging)
            {
                _seekSlider.Value = Math.Max(0, Math.Min(1000, displayPos * 1000.0));
                _timeElapsedText.Text = VideoItem.FormatTime(displayCur);
            }
            _timeTotalText.Text = VideoItem.FormatTime(len);

            if (_inAppPipOverlay != null && _viewMode == PlayerViewMode.Library && _inAppPipCard != null && _inAppPipCard.IsVisible)
            {
                _inAppPipOverlay.UpdateProgress(displayPos, playing);
                _inAppPipOverlay.SyncAndUpdateHover(_inAppPipHost, this, _inAppPipHost.IsVisible && !IsAnyModalOpen());
            }

            if (_popOutWindow != null && _popOutWindow.IsVisible)
            {
                _popOutWindow.UpdateProgress(displayPos, playing);
            }
        }

        private void UpdateWatchSubtitle(QueueEntry entry, long durationMsOverride)
        {
            if (_watchMetaSubText == null || entry == null) return;
            string dir = !string.IsNullOrEmpty(entry.FilePath) ? Path.GetDirectoryName(entry.FilePath) : null;
            string folder = !string.IsNullOrEmpty(dir) ? Path.GetFileName(dir) : "Library";
            if (string.IsNullOrEmpty(folder)) folder = "Library";
            long durMs = durationMsOverride > 0
                ? durationMsOverride
                : (entry.Video != null && entry.Video.DurationMs > 0 ? entry.Video.DurationMs : 0);
            string dur = durMs > 0 ? VideoItem.FormatTime(durMs) : "";
            _watchMetaSubText.Text = string.IsNullOrEmpty(dur) ? folder : string.Format("{0}  •  {1}", folder, dur);
        }

        private void ClearPendingSeekState()
        {
            _pendingSeekTargetRatio = -1.0;
            _pendingSeekTargetMs = -1;
            _pendingSeekUntilUtc = DateTime.MinValue;
            _deferredSeekRatio = -1.0;
            if (_seekBarInteraction != null) _seekBarInteraction.CancelDrag();
            if (_seekPreviewPopup != null) _seekPreviewPopup.IsOpen = false;
        }

        private void SetPendingSeekTarget(double ratio, long targetMs, int holdMs = 550)
        {
            _pendingSeekTargetRatio = Math.Max(0.0, Math.Min(1.0, ratio));
            _pendingSeekTargetMs = targetMs;
            _pendingSeekUntilUtc = DateTime.UtcNow.AddMilliseconds(holdMs);
        }

        private void UpdateSeekUiImmediate(double ratio)
        {
            double clamped = Math.Max(0.0, Math.Min(1.0, ratio));
            if (_seekSlider != null && (_seekBarInteraction == null || !_seekBarInteraction.IsDragging))
            {
                _seekSlider.Value = clamped * 1000.0;
            }
            if (_timeElapsedText != null && _mainPlayer != null)
            {
                long len = _mainPlayer.LengthMs;
                if (len > 0)
                {
                    _timeElapsedText.Text = VideoItem.FormatTime((long)Math.Round(clamped * len));
                }
            }
            bool playing = _mainPlayer != null && _mainPlayer.State == LibVlcState.Playing;
            if (_inAppPipOverlay != null && _viewMode == PlayerViewMode.Library && _inAppPipCard != null && _inAppPipCard.IsVisible)
            {
                _inAppPipOverlay.UpdateProgress((float)clamped, playing);
            }
            if (_popOutWindow != null && _popOutWindow.IsVisible)
            {
                _popOutWindow.UpdateProgress((float)clamped, playing);
            }
        }

        private void SeekToRatio(double ratio)
        {
            bool active = _hasActiveMedia || _isAudioMediaActive;
            if (!active || _mainPlayer == null) return;
            double clamped = Math.Max(0.0, Math.Min(1.0, ratio));

            LibVlcState st = _mainPlayer.State;
            if (st == LibVlcState.Ended || st == LibVlcState.Stopped)
            {
                string resumePath = _isAudioMediaActive
                    ? (_currentAudioTrack != null ? _currentAudioTrack.FilePath : null)
                    : _currentPlayingPath;
                if (!string.IsNullOrEmpty(resumePath))
                {
                    _deferredSeekRatio = clamped;
                    _mainPlayer.LoadAndPlay(resumePath);
                    if (_isAudioMediaActive) _mainPlayer.Rate = _audioPlaybackRate;
                    else ApplyBasePlaybackRate();
                    SetPendingSeekTarget(clamped, -1, 1500);
                    if (!_isAudioMediaActive) UpdateSeekUiImmediate(clamped);
                }
                return;
            }

            if (_isAudioMediaActive && (st == LibVlcState.Opening || st == LibVlcState.Buffering))
            {
                long knownLen = _currentAudioTrack != null ? _currentAudioTrack.DurationMs : 0;
                long estMs = knownLen > 0 ? (long)Math.Round(clamped * knownLen) : 0;
                _deferredSeekRatio = clamped;
                SetPendingSeekTarget(clamped, estMs > 0 ? estMs : -1, 1500);
                if (_musicPage != null) _musicPage.UpdatePlaybackProgress(clamped, estMs, knownLen, true);
                if (_musicMiniBar != null) _musicMiniBar.UpdateProgress(clamped, true);
                return;
            }

            _deferredSeekRatio = -1.0;
            long len = _mainPlayer.LengthMs;
            if (len > 0)
            {
                long maxMs = len > 300 ? len - 200 : len;
                long targetMs = (long)Math.Round(clamped * len);
                targetMs = Math.Max(0, Math.Min(maxMs, targetMs));
                _mainPlayer.TimeMs = targetMs;
                double finalRatio = Math.Max(0.0, Math.Min(1.0, (double)targetMs / len));
                SetPendingSeekTarget(finalRatio, targetMs, _isAudioMediaActive ? 950 : 550);
                if (_isAudioMediaActive)
                {
                    if (_musicPage != null) _musicPage.UpdatePlaybackProgress(finalRatio, targetMs, len, _mainPlayer.IsPlaying);
                    if (_musicMiniBar != null) _musicMiniBar.UpdateProgress(finalRatio, _mainPlayer.IsPlaying);
                }
                else
                {
                    UpdateSeekUiImmediate(finalRatio);
                }
            }
            else
            {
                float pos = (float)Math.Min(0.999, clamped);
                _mainPlayer.Position = pos;
                SetPendingSeekTarget(pos, -1, _isAudioMediaActive ? 950 : 550);
                if (_isAudioMediaActive)
                {
                    long knownLen = _currentAudioTrack != null ? _currentAudioTrack.DurationMs : 0;
                    long estMs = knownLen > 0 ? (long)Math.Round(pos * knownLen) : 0;
                    if (_musicPage != null) _musicPage.UpdatePlaybackProgress(pos, estMs, knownLen, _mainPlayer.IsPlaying);
                    if (_musicMiniBar != null) _musicMiniBar.UpdateProgress(pos, _mainPlayer.IsPlaying);
                }
                else
                {
                    UpdateSeekUiImmediate(pos);
                }
            }
        }

        private void OnSeekBarScrubChanged(double ratio)
        {
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            if (!_hasActiveMedia || _mainPlayer == null) return;
            long len = _mainPlayer.LengthMs;
            if (len > 0 && _timeElapsedText != null)
            {
                _timeElapsedText.Text = VideoItem.FormatTime((long)Math.Round(ratio * len));
            }
        }

        private void OnSeekBarCommitted(double ratio)
        {
            SeekToRatio(ratio);
            if (_seekPreviewPopup != null && _seekContainer != null && !_seekContainer.IsMouseOver)
            {
                _seekPreviewPopup.IsOpen = false;
            }
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
        }

        private void OnSeekBarMouseMove(object sender, MouseEventArgs e)
        {
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            if (!_hasActiveMedia || _mainPlayer == null) return;
            long len = _mainPlayer.LengthMs;
            if (len <= 0 || _seekContainer.ActualWidth <= 0) return;

            double ratio = _seekSlider != null && _seekSlider.ActualWidth > 0
                ? SeekBarInteraction.GetRatioFromSlider(_seekSlider, e.GetPosition(_seekSlider))
                : Math.Max(0.0, Math.Min(1.0, e.GetPosition(_seekContainer).X / _seekContainer.ActualWidth));
            long hoverMs = (long)Math.Round(ratio * len);

            double cursorX = e.GetPosition(_seekContainer).X;
            double popupWidth = SeekPreviewController.Width + 11.0;
            double maxLeft = Math.Max(0.0, _seekContainer.ActualWidth - popupWidth);

            _seekPreviewTime.Text = VideoItem.FormatTime(hoverMs);
            _seekPreviewPopup.HorizontalOffset = Math.Max(0.0, Math.Min(maxLeft, cursorX - (popupWidth * 0.5)));
            _seekPreviewPopup.VerticalOffset = -(SeekPreviewController.Height + 42);
            if (!_seekPreviewPopup.IsOpen) _seekPreviewPopup.IsOpen = true;

            _seekPreviewController.RequestTime(_currentPlayingPath, hoverMs);
        }

        private void TogglePlayPause()
        {
            if (_isAudioMediaActive)
            {
                if (_mainPlayer == null) return;
                bool willPlayAudio = !_mainPlayer.IsPlaying;
                _mainPlayer.TogglePause();
                ShowPlayPauseIndicator(willPlayAudio);
                return;
            }
            if (!_hasActiveMedia)
            {
                if (_isMusicPageOpen)
                {
                    if (_audioQueueEntries.Count > 0) PlayAudioQueueEntry(_audioQueueEntries[0]);
                    else if (_filteredAudioTracks.Count > 0) PlayAudioTrack(_filteredAudioTracks[0]);
                    return;
                }
                if (_queueEntries.Count > 0) PlayQueueEntry(_queueEntries[0]);
                else if (_filteredVideos.Count > 0) PlayVideoFromLibrary(_filteredVideos[0], true);
                return;
            }
            if (_mainPlayer == null) return;
            bool willPlay = !_mainPlayer.IsPlaying;
            _mainPlayer.TogglePause();
            ShowPlayPauseIndicator(willPlay);
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
        }

        private void SeekRelativeMs(long deltaMs)
        {
            if ((!_hasActiveMedia && !_isAudioMediaActive) || _mainPlayer == null) return;
            LibVlcState st = _mainPlayer.State;
            if (st == LibVlcState.Ended || st == LibVlcState.Stopped)
            {
                long baseEndedMs = _isAudioMediaActive
                    ? (_currentAudioTrack != null && _currentAudioTrack.DurationMs > 0 ? _currentAudioTrack.DurationMs : 0)
                    : ((_currentQueueEntry != null && _currentQueueEntry.Video != null && _currentQueueEntry.Video.DurationMs > 0)
                        ? _currentQueueEntry.Video.DurationMs
                        : 0);
                if (deltaMs < 0 && baseEndedMs > 0)
                {
                    double ratio = Math.Max(0.0, Math.Min(1.0, (double)(baseEndedMs + deltaMs) / baseEndedMs));
                    SeekToRatio(ratio);
                    ShowSeekIndicator((int)(deltaMs / 1000));
                    if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
                }
                return;
            }

            long len = _mainPlayer.LengthMs;
            if (len <= 0 && _isAudioMediaActive && _currentAudioTrack != null) len = _currentAudioTrack.DurationMs;
            long baseMs = (DateTime.UtcNow < _pendingSeekUntilUtc && _pendingSeekTargetMs >= 0)
                ? _pendingSeekTargetMs
                : Math.Max(0, _mainPlayer.TimeMs);
            long maxMs = len > 0 ? (len > 300 ? len - 200 : len) : long.MaxValue;
            long target = Math.Max(0, Math.Min(maxMs, baseMs + deltaMs));
            _mainPlayer.TimeMs = target;

            double targetRatio = len > 0
                ? Math.Max(0.0, Math.Min(1.0, (double)target / len))
                : Math.Max(0.0, Math.Min(1.0, _mainPlayer.Position));
            SetPendingSeekTarget(targetRatio, target, _isAudioMediaActive ? 950 : 550);
            if (_isAudioMediaActive)
            {
                if (_musicPage != null) _musicPage.UpdatePlaybackProgress(targetRatio, target, len, _mainPlayer.IsPlaying);
                if (_musicMiniBar != null) _musicMiniBar.UpdateProgress(targetRatio, _mainPlayer.IsPlaying);
            }
            else
            {
                UpdateSeekUiImmediate(targetRatio);
            }

            ShowSeekIndicator((int)(deltaMs / 1000));
            if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
        }

        private void ToggleMute()
        {
            _settings.Muted = !_settings.Muted;
            if (_mainPlayer != null) _mainPlayer.Muted = _settings.Muted;
            if (_muteIcon != null) _muteIcon.Kind = _settings.Muted ? LucideIcon.VolumeX : LucideIcon.Volume2;
            if (_inAppPipOverlay != null) _inAppPipOverlay.SetMuted(_settings.Muted);
            if (_popOutWindow != null) _popOutWindow.SetMuted(_settings.Muted);
            if (_musicPage != null) _musicPage.SyncVolumeAndMute(_settings.Volume, _settings.Muted);
            _settings.Save();
            ShowToast(_settings.Muted ? "Muted" : string.Format("Volume {0}%", _settings.Volume));
            if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
        }

        private float GetSelectedBaseRate()
        {
            if (_speedSlider == null) return 1.0f;
            return (float)Math.Max(0.25, Math.Min(3.0, Math.Round(_speedSlider.Value * 4.0) / 4.0));
        }

        private void ApplyBasePlaybackRate()
        {
            if (!_hasActiveMedia || _is2xHeld || _mainPlayer == null) return;
            _mainPlayer.Rate = GetSelectedBaseRate();
        }

        private void CycleAudioTrack()
        {
            if (!_hasActiveMedia || _mainPlayer == null) return;
            List<TrackInfo> tracks = _mainPlayer.GetAudioTracks();
            if (tracks.Count <= 1)
            {
                ShowToast("Single audio track");
                return;
            }
            int cur = _mainPlayer.GetAudioTrack();
            int idx = tracks.FindIndex(delegate(TrackInfo t) { return t.Id == cur; });
            TrackInfo next = tracks[(idx + 1) % tracks.Count];
            _mainPlayer.SetAudioTrack(next.Id);
            ShowToast("Audio: " + next.Name);
        }

        private void CycleSubtitleTrack()
        {
            if (!_hasActiveMedia || _mainPlayer == null) return;
            List<TrackInfo> tracks = _mainPlayer.GetSubtitleTracks();
            if (tracks.Count == 0)
            {
                ShowToast("No subtitles in file");
                return;
            }
            int cur = _mainPlayer.GetSubtitleTrack();
            int idx = tracks.FindIndex(delegate(TrackInfo t) { return t.Id == cur; });
            TrackInfo next = tracks[(idx + 1) % tracks.Count];
            _mainPlayer.SetSubtitleTrack(next.Id);
            ShowToast("Subs: " + next.Name);
        }

        private bool IsPlaylistVisibleInCurrentMode()
        {
            return _isFullscreen ? _fsPlaylistOpen : _settings.QueueOpen;
        }

        private void ApplyPlayerLayoutState()
        {
            if (_upNextColumn == null || _theaterFrame == null || _upNextSidebar == null) return;

            bool showQueue = IsPlaylistVisibleInCurrentMode();
            if (_isFullscreen)
            {
                _theaterFrame.Margin = new Thickness(0);
                _theaterFrame.CornerRadius = new CornerRadius(0);
                _theaterFrame.BorderThickness = new Thickness(0);
                if (_watchMetaBar != null) _watchMetaBar.Visibility = Visibility.Collapsed;
                if (_fsTitleRow != null) _fsTitleRow.Visibility = Visibility.Visible;
                if (_theaterControlsDock != null) _theaterControlsDock.Padding = new Thickness(24, 34, 24, 16);

                _upNextSidebar.Margin = new Thickness(0);
                _upNextSidebar.CornerRadius = new CornerRadius(0);
                _upNextSidebar.BorderThickness = new Thickness(1, 0, 0, 0);

                if (showQueue)
                {
                    _upNextSidebar.Visibility = Visibility.Visible;
                    _upNextColumn.Width = new GridLength(360.0);
                }
                else
                {
                    _upNextSidebar.Visibility = Visibility.Collapsed;
                    _upNextColumn.Width = new GridLength(0);
                }
            }
            else
            {
                double winW = ActualWidth > 0 ? ActualWidth : 1280.0;
                _upNextSidebar.CornerRadius = new CornerRadius(12);
                _upNextSidebar.BorderThickness = new Thickness(1);
                _theaterFrame.CornerRadius = new CornerRadius(12);
                _theaterFrame.BorderThickness = new Thickness(1);
                if (_watchMetaBar != null) _watchMetaBar.Visibility = Visibility.Visible;
                if (_fsTitleRow != null) _fsTitleRow.Visibility = Visibility.Collapsed;
                if (_theaterControlsDock != null) _theaterControlsDock.Padding = new Thickness(16, 22, 16, 10);

                if (showQueue)
                {
                    _theaterFrame.Margin = new Thickness(20, 16, 10, 8);
                    if (_watchMetaBar != null) _watchMetaBar.Margin = new Thickness(20, 2, 10, 14);
                    _upNextSidebar.Margin = new Thickness(10, 16, 20, 16);
                    _upNextSidebar.Visibility = Visibility.Visible;
                    _upNextColumn.Width = new GridLength(winW >= 1024.0 ? 400.0 : 320.0);
                }
                else
                {
                    _theaterFrame.Margin = new Thickness(20, 16, 20, 8);
                    if (_watchMetaBar != null) _watchMetaBar.Margin = new Thickness(20, 2, 20, 14);
                    _upNextSidebar.Visibility = Visibility.Collapsed;
                    _upNextColumn.Width = new GridLength(0);
                }
            }

            if (_fullscreenIcon != null)
            {
                _fullscreenIcon.Kind = _isFullscreen ? LucideIcon.Minimize : LucideIcon.Maximize;
            }
            if (_fullscreenBtn != null)
            {
                _fullscreenBtn.ToolTip = _isFullscreen ? "Exit Fullscreen (F)" : "Toggle Fullscreen (F)";
            }
            UpdateQueueModeButtonStyles();
        }

        private void TogglePlaylistSidebar()
        {
            if (_viewMode != PlayerViewMode.Theater) return;

            if (_isFullscreen)
            {
                _fsPlaylistOpen = !_fsPlaylistOpen;
                ApplyPlayerLayoutState();
                UpdateLayout();
                SyncFsControlsPosition();
                SyncHudPosition();
                WakeFullscreenControls();
                ShowToast(_fsPlaylistOpen ? "Playlist: ON" : "Playlist: OFF");
            }
            else
            {
                _settings.QueueOpen = !_settings.QueueOpen;
                _settings.Save();
                ApplyPlayerLayoutState();
                UpdateLayout();
                SyncFsControlsPosition();
                SyncHudPosition();
                WakeFullscreenControls();
                ShowToast(_settings.QueueOpen ? "Playlist: ON" : "Playlist: OFF");
            }
        }

        private void EnsureFullscreenControlsWindow()
        {
            if (_fsControlsWindow != null) return;
            _fsControlsWindow = new FullscreenControlsOverlayWindow();
            _fsControlsWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
            _fsControlsWindow.PreviewKeyUp += OnWindowPreviewKeyUp;
            _fsControlsWindow.MouseMove += delegate
            {
                if (_viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            };
        }

        private void SyncFsControlsPosition()
        {
            if (_fsControlsWindow == null) return;
            if (_viewMode != PlayerViewMode.Theater || _theaterHost == null || !_theaterHost.IsVisible || WindowState == WindowState.Minimized || !IsVisible || IsAnyModalOpen())
            {
                _fsControlsWindow.SetControlsVisible(false, true);
                return;
            }
            _fsControlsWindow.SyncToHost(_theaterHost, this);
        }

        private void SetFsCursorHidden(bool hidden)
        {
            if (_fsCursorHidden == hidden) return;
            _fsCursorHidden = hidden;
            if (hidden) System.Windows.Forms.Cursor.Hide();
            else System.Windows.Forms.Cursor.Show();
        }

        private void WakeFullscreenControls()
        {
            if (_viewMode != PlayerViewMode.Theater || IsAnyModalOpen() || WindowState == WindowState.Minimized || !IsVisible) return;
            SetFsCursorHidden(false);
            if (_fsControlsWindow != null && _theaterHost != null && _theaterHost.IsVisible)
            {
                _fsControlsWindow.SyncToHost(_theaterHost, this);
                _fsControlsWindow.SetControlsVisible(true, false);
            }
            _fsIdleTimer.Stop();
            _fsIdleTimer.Start();
        }

        private void UpdateFullscreenMouseActivity()
        {
            if (_viewMode != PlayerViewMode.Theater) return;
            if (IsAnyModalOpen() || WindowState == WindowState.Minimized || !IsVisible || _theaterHost == null || !_theaterHost.IsVisible)
            {
                if (_fsControlsWindow != null) _fsControlsWindow.SetControlsVisible(false, true);
                return;
            }

            if (_hasActiveMedia && _mainPlayer != null && !_mainPlayer.IsPlaying)
            {
                SetFsCursorHidden(false);
                if (_fsControlsWindow != null && !_fsControlsWindow.IsControlsVisible)
                {
                    _fsControlsWindow.SyncToHost(_theaterHost, this);
                    _fsControlsWindow.SetControlsVisible(true, false);
                }
            }

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;
            if (!_hasLastFsCursorPt || Math.Abs(pt.X - _lastFsCursorPt.X) >= 2 || Math.Abs(pt.Y - _lastFsCursorPt.Y) >= 2)
            {
                _lastFsCursorPt = pt;
                _hasLastFsCursorPt = true;
                if (_isFullscreen)
                {
                    WakeFullscreenControls();
                    return;
                }
                IntPtr hitHwnd = NativeMethods.WindowFromPoint(pt);
                if (hitHwnd != IntPtr.Zero)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hitHwnd, out pid);
                    if (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id)
                    {
                        try
                        {
                            Point topLeft = _theaterHost.PointToScreen(new Point(0, 0));
                            PresentationSource src = PresentationSource.FromVisual(this);
                            double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                            double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                            double physW = _theaterHost.ActualWidth * dpiX;
                            double physH = _theaterHost.ActualHeight * dpiY;
                            if (pt.X >= topLeft.X && pt.X <= topLeft.X + physW &&
                                pt.Y >= topLeft.Y && pt.Y <= topLeft.Y + physH)
                            {
                                WakeFullscreenControls();
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        private void OnFullscreenIdleTick(object sender, EventArgs e)
        {
            _fsIdleTimer.Stop();
            if (_viewMode != PlayerViewMode.Theater || IsAnyModalOpen()) return;

            // Keep controls visible while paused so user can easily inspect or resume
            if (_hasActiveMedia && _mainPlayer != null && !_mainPlayer.IsPlaying)
            {
                return;
            }

            if ((_fsControlsWindow != null && _fsControlsWindow.IsCursorInside()) ||
                (_seekPreviewPopup != null && _seekPreviewPopup.IsOpen) ||
                (_seekBarInteraction != null && _seekBarInteraction.IsDragging) ||
                (_volumeSlider != null && _volumeSlider.IsMouseCaptureWithin) ||
                (_speedSlider != null && _speedSlider.IsMouseCaptureWithin) ||
                _videoMouseDown)
            {
                _fsIdleTimer.Start();
                return;
            }

            if (_fsControlsWindow != null)
            {
                _fsControlsWindow.SetControlsVisible(false, false);
            }

            if (_isFullscreen && IsActive && _theaterHost != null && _theaterHost.IsVisible)
            {
                try
                {
                    Point topLeft = _theaterHost.PointToScreen(new Point(0, 0));
                    PresentationSource src = PresentationSource.FromVisual(this);
                    double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                    double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                    double physW = _theaterHost.ActualWidth * dpiX;
                    double physH = _theaterHost.ActualHeight * dpiY;
                    NativeMethods.POINT pt;
                    if (NativeMethods.GetCursorPos(out pt) &&
                        pt.X >= topLeft.X && pt.X <= topLeft.X + physW &&
                        pt.Y >= topLeft.Y && pt.Y <= topLeft.Y + physH)
                    {
                        SetFsCursorHidden(true);
                    }
                }
                catch
                {
                }
            }
        }

        private void ToggleFullscreen()
        {
            if (_seekPreviewPopup != null) _seekPreviewPopup.IsOpen = false;
            if (_seekBarInteraction != null) _seekBarInteraction.CancelDrag();

            if (!_isFullscreen)
            {
                if (_viewMode != PlayerViewMode.Theater) SwitchViewMode(PlayerViewMode.Theater);
                _preFsWindowState = WindowState;
                _preFsWindowStyle = WindowStyle;
                _preFsResizeMode = ResizeMode;
                if (WindowState == WindowState.Normal)
                {
                    _preFsLeft = Left;
                    _preFsTop = Top;
                    _preFsWidth = Width;
                    _preFsHeight = Height;
                }
                else
                {
                    _preFsLeft = RestoreBounds.Left;
                    _preFsTop = RestoreBounds.Top;
                    _preFsWidth = RestoreBounds.Width;
                    _preFsHeight = RestoreBounds.Height;
                }

                // Set _isFullscreen BEFORE layout/window state changes so SizeChanged never resets playlist column
                _isFullscreen = true;
                _fsPlaylistOpen = false;
                _hasLastFsCursorPt = false;

                ApplyPlayerLayoutState();

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                System.Windows.Forms.Screen screen = hwnd != IntPtr.Zero
                    ? System.Windows.Forms.Screen.FromHandle(hwnd)
                    : System.Windows.Forms.Screen.PrimaryScreen;
                System.Drawing.Rectangle bounds = screen.Bounds;
                PresentationSource src = PresentationSource.FromVisual(this);
                double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;

                if (WindowState == WindowState.Maximized)
                {
                    WindowState = WindowState.Normal;
                }
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Normal;
                Left = bounds.Left / dpiX;
                Top = bounds.Top / dpiY;
                Width = bounds.Width / dpiX;
                Height = bounds.Height / dpiY;

                UpdateLayout();
                WakeFullscreenControls();
            }
            else
            {
                _isFullscreen = false;
                SetFsCursorHidden(false);

                WindowStyle = _preFsWindowStyle;
                ResizeMode = _preFsResizeMode;
                if (_preFsWindowState == WindowState.Maximized)
                {
                    WindowState = WindowState.Maximized;
                }
                else
                {
                    WindowState = WindowState.Normal;
                    Left = _preFsLeft;
                    Top = _preFsTop;
                    Width = _preFsWidth;
                    Height = _preFsHeight;
                }
                EnableDarkTitleBar();
                ClampWindowToWorkArea();
                ApplyPlayerLayoutState();
                UpdateLayout();
                WakeFullscreenControls();
            }
            SyncHudPosition();
        }

        private void OnVideoPanelMouseMove(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (_viewMode == PlayerViewMode.Theater)
            {
                WakeFullscreenControls();
            }
        }

        // Video mouse click / hold-for-2x / double-click
        private void OnVideoPanelMouseDown(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left) return;
            _videoMouseDown = true;
            _isMouse2xHeld = false;
            _videoMouseDownTime = DateTime.UtcNow;
            _mouseHold2xTimer.Start();
        }

        private void OnVideoPanelMouseUp(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left) return;
            _mouseHold2xTimer.Stop();
            _videoMouseDown = false;

            if (_isMouse2xHeld)
            {
                _isMouse2xHeld = false;
                Release2xHold();
            }
            else if ((DateTime.UtcNow - _videoMouseDownTime).TotalMilliseconds < 220)
            {
                if (_viewMode == PlayerViewMode.Theater)
                {
                    TogglePlayPause();
                }
            }
        }

        private void OnVideoPanelDoubleClick(object sender, EventArgs e)
        {
            _mouseHold2xTimer.Stop();
            _videoMouseDown = false;
            if (_viewMode == PlayerViewMode.Theater)
            {
                ToggleFullscreen();
            }
            else if (_viewMode == PlayerViewMode.Library || _viewMode == PlayerViewMode.PopOutPip)
            {
                SwitchViewMode(PlayerViewMode.Theater);
            }
        }

        // ============================================================
        // Hold-to-2x Hotkey & Global Player Shortcuts
        // ============================================================

        private string Format2xKeyLabel()
        {
            return string.Format("2x Key: [{0}]", _settings.Hold2xKey);
        }

        private string FormatLoopLabel()
        {
            if (_settings.Loop == LoopMode.All) return "Loop: All";
            if (_settings.Loop == LoopMode.One) return "Loop: One";
            return "Loop: Off";
        }

        private Key ResolveEffectiveKey(KeyEventArgs e)
        {
            return e.Key == Key.System ? e.SystemKey : e.Key;
        }

        private void Activate2xHold()
        {
            if (_is2xHeld || !_hasActiveMedia || _mainPlayer == null) return;
            _rateBefore2x = GetSelectedBaseRate();
            _is2xHeld = true;
            _mainPlayer.Rate = 2.0f;

            if (_theater2xBadge != null) _theater2xBadge.Visibility = Visibility.Visible;
            if (_inAppPipOverlay != null) _inAppPipOverlay.Set2xActive(true);
            if (_popOutWindow != null) _popOutWindow.Set2xActive(true);
            EnsureHudWindow();
            _hudWindow.Set2xBadge(true, _settings.Hold2xKey.ToString());
        }

        private void Release2xHold()
        {
            if (!_is2xHeld) return;
            _is2xHeld = false;
            if (_hasActiveMedia && _mainPlayer != null)
            {
                _mainPlayer.Rate = _rateBefore2x;
            }
            if (_theater2xBadge != null) _theater2xBadge.Visibility = Visibility.Collapsed;
            if (_inAppPipOverlay != null) _inAppPipOverlay.Set2xActive(false);
            if (_popOutWindow != null) _popOutWindow.Set2xActive(false);
            if (_hudWindow != null) _hudWindow.Set2xBadge(false, null);
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            Key k = ResolveEffectiveKey(e);

            if (_capturing2xKey)
            {
                e.Handled = true;
                if (k == Key.Escape)
                {
                    _capturing2xKey = false;
                    _hotkey2xBtn.Content = Format2xKeyLabel();
                    _hotkey2xBtn.Background = BgCard;
                    _hotkey2xBtn.Foreground = TextPrimary;
                    _hotkey2xBtn.BorderBrush = BorderSubtle;
                    return;
                }
                _settings.Hold2xKey = k;
                _settings.Save();
                _capturing2xKey = false;
                _hotkey2xBtn.Content = Format2xKeyLabel();
                _hotkey2xBtn.Background = BgCard;
                _hotkey2xBtn.Foreground = TextPrimary;
                _hotkey2xBtn.BorderBrush = BorderSubtle;
                ShowToast("Hold-to-2x bound to [" + k + "]");
                return;
            }

            if (Keyboard.FocusedElement is TextBox && k != Key.Escape) return;
            if (IsAnyModalOpen() && k != Key.Escape) return;

            bool shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            bool noModifiers = (Keyboard.Modifiers == ModifierKeys.None);

            // Temporary 2x speed boost: Hold S (or custom bound Hold2xKey)
            if ((k == Key.S && noModifiers) || k == _settings.Hold2xKey)
            {
                e.Handled = true;
                if (!e.IsRepeat)
                {
                    Activate2xHold();
                }
                return;
            }

            if (k == Key.Space || k == Key.K)
            {
                e.Handled = true;
                TogglePlayPause();
            }
            else if (k == Key.Left && (_hasActiveMedia || _isAudioMediaActive || _viewMode != PlayerViewMode.Library))
            {
                e.Handled = true;
                SeekRelativeMs(-5000);
            }
            else if (k == Key.Right && (_hasActiveMedia || _isAudioMediaActive || _viewMode != PlayerViewMode.Library))
            {
                e.Handled = true;
                SeekRelativeMs(5000);
            }
            else if (k == Key.J)
            {
                e.Handled = true;
                SeekRelativeMs(-10000);
            }
            else if (k == Key.L && shiftHeld)
            {
                e.Handled = true;
                CycleLoopMode();
            }
            else if (k == Key.L)
            {
                e.Handled = true;
                SeekRelativeMs(10000);
            }
            else if (k == Key.OemComma && shiftHeld)
            {
                e.Handled = true;
                EnsurePlayerViewBuilt();
                _speedSlider.Value = Math.Max(0.25, _speedSlider.Value - 0.25);
                ShowToast(string.Format("Speed {0:0.##}x", GetSelectedBaseRate()));
            }
            else if (k == Key.OemPeriod && shiftHeld)
            {
                e.Handled = true;
                EnsurePlayerViewBuilt();
                _speedSlider.Value = Math.Min(3.0, _speedSlider.Value + 0.25);
                ShowToast(string.Format("Speed {0:0.##}x", GetSelectedBaseRate()));
            }
            else if (k >= Key.D0 && k <= Key.D9 && (_hasActiveMedia || _isAudioMediaActive) && _mainPlayer != null)
            {
                e.Handled = true;
                float pct = (k - Key.D0) * 0.1f;
                SeekToRatio(pct);
                ShowToast(string.Format("{0}%", (int)(pct * 100)));
                if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            }
            else if (k >= Key.NumPad0 && k <= Key.NumPad9 && (_hasActiveMedia || _isAudioMediaActive) && _mainPlayer != null)
            {
                e.Handled = true;
                float pct = (k - Key.NumPad0) * 0.1f;
                SeekToRatio(pct);
                ShowToast(string.Format("{0}%", (int)(pct * 100)));
                if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            }
            else if (k == Key.Up && (_hasActiveMedia || _isAudioMediaActive || _viewMode != PlayerViewMode.Library))
            {
                e.Handled = true;
                EnsurePlayerViewBuilt();
                _volumeSlider.Value = Math.Min(125, _volumeSlider.Value + 5);
                _settings.Save();
                ShowToast(string.Format("Volume {0}%", (int)_volumeSlider.Value));
                if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            }
            else if (k == Key.Down && (_hasActiveMedia || _isAudioMediaActive || _viewMode != PlayerViewMode.Library))
            {
                e.Handled = true;
                EnsurePlayerViewBuilt();
                _volumeSlider.Value = Math.Max(0, _volumeSlider.Value - 5);
                _settings.Save();
                ShowToast(string.Format("Volume {0}%", (int)_volumeSlider.Value));
                if (!_isAudioMediaActive && _viewMode == PlayerViewMode.Theater) WakeFullscreenControls();
            }
            else if (k == Key.M)
            {
                e.Handled = true;
                ToggleMute();
            }
            else if (k == Key.Q && _viewMode == PlayerViewMode.Theater)
            {
                e.Handled = true;
                TogglePlaylistSidebar();
            }
            else if (k == Key.F && _isMusicPageOpen)
            {
                e.Handled = true;
                ToggleMusicFullscreen();
            }
            else if (k == Key.F && !_isAudioMediaActive && !_isMusicPageOpen)
            {
                e.Handled = true;
                ToggleFullscreen();
            }
            else if (k == Key.P && shiftHeld && !_isAudioMediaActive && !_isMusicPageOpen)
            {
                e.Handled = true;
                TogglePopOutPip();
            }
            else if (k == Key.P)
            {
                e.Handled = true;
                if (_isAudioMediaActive || _isMusicPageOpen) PlayPreviousAudioInQueue();
                else PlayPreviousInQueue();
            }
            else if (k == Key.N)
            {
                e.Handled = true;
                if (_isAudioMediaActive || _isMusicPageOpen) PlayNextAudioInQueue(false);
                else PlayNextInQueue(false);
            }
            else if (k == Key.Escape)
            {
                if (_deleteConfirmOverlay != null && _deleteConfirmOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CloseDeleteConfirmModal();
                }
                else if (_assignEpOverlay != null && _assignEpOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    _assignEpOverlay.Visibility = Visibility.Collapsed;
                }
                else if (_tmdbSyncOverlay != null && _tmdbSyncOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    _tmdbSyncOverlay.Visibility = Visibility.Collapsed;
                }
                else if (_propertiesOverlay != null && _propertiesOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    _propertiesOverlay.Visibility = Visibility.Collapsed;
                }
                else if (_settingsOverlay != null && _settingsOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CloseSettingsModal();
                }
                else if (_isLibraryPageOpen && !string.IsNullOrEmpty(_currentLibraryFolder))
                {
                    e.Handled = true;
                    NavigateLibraryBack();
                }
                else if (_isMusicFullscreen)
                {
                    e.Handled = true;
                    ToggleMusicFullscreen();
                }
                else if (_isFullscreen)
                {
                    e.Handled = true;
                    ToggleFullscreen();
                }
            }
        }

        private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
        {
            Key k = ResolveEffectiveKey(e);
            if ((k == Key.S || k == _settings.Hold2xKey) && _is2xHeld)
            {
                e.Handled = true;
                Release2xHold();
            }
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            _isClosingApp = true;
            SetFsCursorHidden(false);
            _playbackTimer.Stop();
            _fsWatchDebounce.Stop();
            _mouseHold2xTimer.Stop();
            if (_fsIdleTimer != null) _fsIdleTimer.Stop();

            _settings.Save();
            DisposeFolderWatchers();
            DisposeMusicFolderWatchers();

            if (_hoverController != null) _hoverController.Dispose();
            if (_seekPreviewController != null) _seekPreviewController.Dispose();
            _thumbService.Dispose();
            _musicMetaService.Dispose();
            if (_mainPlayer != null) _mainPlayer.Dispose();
            if (_mainVlc != null) _mainVlc.Dispose();

            if (_fsControlsWindow != null) _fsControlsWindow.Close();
            if (_hudWindow != null) _hudWindow.Close();
            if (_inAppPipOverlay != null) _inAppPipOverlay.Close();
            if (_popOutWindow != null) _popOutWindow.Close();
        }
    }
}
