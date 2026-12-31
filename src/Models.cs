using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace VeloPlayer
{
    public enum LoopMode
    {
        Off = 0,
        All = 1,
        One = 2
    }

    public enum SortMode
    {
        NameAsc = 0,
        DateDesc = 1,
        SizeDesc = 2
    }

    public enum AudioSortMode
    {
        TitleAsc = 0,
        ArtistAsc = 1,
        AlbumAsc = 2,
        DateDesc = 3,
        DurationDesc = 4
    }

    public enum PlayerViewMode
    {
        Library = 0,
        Theater = 1,
        PopOutPip = 2
    }

    public enum FolderCategory
    {
        General = 0,
        Movies = 1,
        Series = 2
    }

    public sealed class LibraryFolderItem : INotifyPropertyChanged
    {
        private FolderCategory _category;
        private BitmapSource _previewThumbnail;
        private int _videoCount;
        private int _subfolderCount;

        public string FolderPath { get; set; }
        public string FolderName { get; set; }
        public string RootFolderPath { get; set; }

        public FolderCategory Category
        {
            get { return _category; }
            set
            {
                if (_category != value)
                {
                    _category = value;
                    OnPropertyChanged("Category");
                    OnPropertyChanged("CategoryLabel");
                    OnPropertyChanged("IsMovies");
                    OnPropertyChanged("IsSeries");
                    OnPropertyChanged("IsGeneral");
                }
            }
        }

        public string CategoryLabel
        {
            get
            {
                if (_category == FolderCategory.Movies) return "MOVIES";
                if (_category == FolderCategory.Series) return "SERIES";
                return "GENERAL";
            }
        }

        public bool IsMovies { get { return _category == FolderCategory.Movies; } }
        public bool IsSeries { get { return _category == FolderCategory.Series; } }
        public bool IsGeneral { get { return _category == FolderCategory.General; } }

        public int VideoCount
        {
            get { return _videoCount; }
            set
            {
                if (_videoCount != value)
                {
                    _videoCount = value;
                    OnPropertyChanged("VideoCount");
                    OnPropertyChanged("CountBadgeText");
                }
            }
        }

        public int SubfolderCount
        {
            get { return _subfolderCount; }
            set
            {
                if (_subfolderCount != value)
                {
                    _subfolderCount = value;
                    OnPropertyChanged("SubfolderCount");
                    OnPropertyChanged("CountBadgeText");
                }
            }
        }

        public string CountBadgeText
        {
            get
            {
                if (_subfolderCount > 0 && _videoCount > 0)
                {
                    return string.Format("{0} folder{1} • {2} video{3}",
                        _subfolderCount, _subfolderCount == 1 ? "" : "s",
                        _videoCount, _videoCount == 1 ? "" : "s");
                }
                if (_subfolderCount > 0)
                {
                    return string.Format("{0} folder{1}", _subfolderCount, _subfolderCount == 1 ? "" : "s");
                }
                if (_videoCount > 0)
                {
                    return string.Format("{0} video{1}", _videoCount, _videoCount == 1 ? "" : "s");
                }
                return "Empty";
            }
        }

        public BitmapSource PreviewThumbnail
        {
            get { return _previewThumbnail; }
            set
            {
                _previewThumbnail = value;
                OnPropertyChanged("PreviewThumbnail");
                OnPropertyChanged("HasPreviewThumbnail");
            }
        }

        public bool HasPreviewThumbnail
        {
            get { return _previewThumbnail != null; }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class VideoItem : INotifyPropertyChanged
    {
        private long _durationMs;
        private BitmapSource _thumbnail;
        private BitmapSource _hoverFrame;
        private BitmapSource _tmdbStillImage;
        private bool _useTmdbDisplay;
        private string _displayTitleOverride;
        private string _episodeBadgeText;
        private bool _isHoverPlaying;
        private bool _isPlaying;
        private bool _inQueue;
        private bool _isFavorite;

        public string FilePath { get; set; }
        public string SourceFolder { get; set; }
        public string FileName { get; set; }
        public string DisplayName { get; set; }
        public string Extension { get; set; }
        public long FileSizeBytes { get; set; }
        public string FileSizeText { get; set; }
        public DateTime ModifiedTime { get; set; }

        public long DurationMs
        {
            get { return _durationMs; }
            set
            {
                if (_durationMs != value)
                {
                    _durationMs = value;
                    OnPropertyChanged("DurationMs");
                    OnPropertyChanged("DurationText");
                }
            }
        }

        public string DurationText
        {
            get { return FormatTime(_durationMs); }
        }

        public BitmapSource Thumbnail
        {
            get { return _thumbnail; }
            set
            {
                _thumbnail = value;
                OnPropertyChanged("Thumbnail");
                OnPropertyChanged("ActivePreviewImage");
                OnPropertyChanged("HasPreviewImage");
            }
        }

        public BitmapSource HoverFrame
        {
            get { return _hoverFrame; }
            set
            {
                _hoverFrame = value;
                OnPropertyChanged("HoverFrame");
                OnPropertyChanged("ActivePreviewImage");
                OnPropertyChanged("HasPreviewImage");
            }
        }

        public BitmapSource TmdbStillImage
        {
            get { return _tmdbStillImage; }
            set
            {
                _tmdbStillImage = value;
                OnPropertyChanged("TmdbStillImage");
                OnPropertyChanged("ActivePreviewImage");
                OnPropertyChanged("HasPreviewImage");
            }
        }

        public bool UseTmdbDisplay
        {
            get { return _useTmdbDisplay; }
            set
            {
                if (_useTmdbDisplay != value)
                {
                    _useTmdbDisplay = value;
                    OnPropertyChanged("UseTmdbDisplay");
                    OnPropertyChanged("CardDisplayTitle");
                    OnPropertyChanged("HasEpisodeBadge");
                    OnPropertyChanged("ActivePreviewImage");
                    OnPropertyChanged("HasPreviewImage");
                }
            }
        }

        public string DisplayTitleOverride
        {
            get { return _displayTitleOverride; }
            set
            {
                if (!string.Equals(_displayTitleOverride, value, StringComparison.Ordinal))
                {
                    _displayTitleOverride = value;
                    OnPropertyChanged("DisplayTitleOverride");
                    OnPropertyChanged("CardDisplayTitle");
                }
            }
        }

        public string EpisodeBadgeText
        {
            get { return _episodeBadgeText; }
            set
            {
                if (!string.Equals(_episodeBadgeText, value, StringComparison.Ordinal))
                {
                    _episodeBadgeText = value;
                    OnPropertyChanged("EpisodeBadgeText");
                    OnPropertyChanged("HasEpisodeBadge");
                }
            }
        }

        public string CardDisplayTitle
        {
            get
            {
                if (_useTmdbDisplay && !string.IsNullOrEmpty(_displayTitleOverride)) return _displayTitleOverride;
                return DisplayName;
            }
        }

        public bool HasEpisodeBadge
        {
            get { return _useTmdbDisplay && !string.IsNullOrEmpty(_episodeBadgeText); }
        }

        public bool IsHoverPlaying
        {
            get { return _isHoverPlaying; }
            set
            {
                if (_isHoverPlaying != value)
                {
                    _isHoverPlaying = value;
                    OnPropertyChanged("IsHoverPlaying");
                    OnPropertyChanged("ActivePreviewImage");
                    OnPropertyChanged("HasPreviewImage");
                }
            }
        }

        public BitmapSource ActivePreviewImage
        {
            get
            {
                if (_isHoverPlaying && _hoverFrame != null) return _hoverFrame;
                if (_useTmdbDisplay && _tmdbStillImage != null) return _tmdbStillImage;
                return _thumbnail;
            }
        }

        public bool HasPreviewImage
        {
            get { return ActivePreviewImage != null; }
        }

        public bool IsPlaying
        {
            get { return _isPlaying; }
            set
            {
                if (_isPlaying != value)
                {
                    _isPlaying = value;
                    OnPropertyChanged("IsPlaying");
                }
            }
        }

        public bool InQueue
        {
            get { return _inQueue; }
            set
            {
                if (_inQueue != value)
                {
                    _inQueue = value;
                    OnPropertyChanged("InQueue");
                }
            }
        }

        public bool IsFavorite
        {
            get { return _isFavorite; }
            set
            {
                if (_isFavorite != value)
                {
                    _isFavorite = value;
                    OnPropertyChanged("IsFavorite");
                }
            }
        }

        public static string FormatTime(long ms)
        {
            if (ms <= 0) return "--:--";
            TimeSpan ts = TimeSpan.FromMilliseconds(ms);
            if (ts.TotalHours >= 1)
            {
                return string.Format("{0}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            }
            return string.Format("{0:D2}:{1:D2}", ts.Minutes, ts.Seconds);
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return string.Format("{0:F0} KB", kb);
            double mb = kb / 1024.0;
            if (mb < 1024) return string.Format("{0:F1} MB", mb);
            double gb = mb / 1024.0;
            return string.Format("{0:F2} GB", gb);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class AudioTrackItem : INotifyPropertyChanged
    {
        private string _title;
        private string _artist;
        private string _album;
        private string _genre;
        private string _trackNumber;
        private long _durationMs;
        private BitmapSource _albumArt;
        private bool _isPlaying;
        private bool _isFavorite;
        private bool _inQueue;
        private bool _metadataLoaded;

        public string FilePath { get; set; }
        public string SourceFolder { get; set; }
        public string FileName { get; set; }
        public string DisplayName { get; set; }
        public string Extension { get; set; }
        public long FileSizeBytes { get; set; }
        public string FileSizeText { get; set; }
        public DateTime ModifiedTime { get; set; }

        public string Title
        {
            get { return _title; }
            set
            {
                if (!string.Equals(_title, value, StringComparison.Ordinal))
                {
                    _title = value;
                    OnPropertyChanged("Title");
                    OnPropertyChanged("DisplayTitle");
                }
            }
        }

        public string Artist
        {
            get { return _artist; }
            set
            {
                if (!string.Equals(_artist, value, StringComparison.Ordinal))
                {
                    _artist = value;
                    OnPropertyChanged("Artist");
                    OnPropertyChanged("DisplayArtist");
                    OnPropertyChanged("ArtistAlbumLine");
                }
            }
        }

        public string Album
        {
            get { return _album; }
            set
            {
                if (!string.Equals(_album, value, StringComparison.Ordinal))
                {
                    _album = value;
                    OnPropertyChanged("Album");
                    OnPropertyChanged("DisplayAlbum");
                    OnPropertyChanged("ArtistAlbumLine");
                }
            }
        }

        public string Genre
        {
            get { return _genre; }
            set
            {
                if (!string.Equals(_genre, value, StringComparison.Ordinal))
                {
                    _genre = value;
                    OnPropertyChanged("Genre");
                }
            }
        }

        public string TrackNumber
        {
            get { return _trackNumber; }
            set
            {
                if (!string.Equals(_trackNumber, value, StringComparison.Ordinal))
                {
                    _trackNumber = value;
                    OnPropertyChanged("TrackNumber");
                }
            }
        }

        public string DisplayTitle
        {
            get
            {
                return !string.IsNullOrWhiteSpace(_title) ? _title.Trim() : (DisplayName ?? FileName ?? string.Empty);
            }
        }

        public string DisplayArtist
        {
            get
            {
                return !string.IsNullOrWhiteSpace(_artist) ? _artist.Trim() : "Unknown Artist";
            }
        }

        public string DisplayAlbum
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_album)) return _album.Trim();
                try
                {
                    string dir = !string.IsNullOrEmpty(FilePath) ? Path.GetDirectoryName(FilePath) : null;
                    string folder = !string.IsNullOrEmpty(dir) ? Path.GetFileName(dir) : null;
                    if (!string.IsNullOrEmpty(folder)) return folder;
                }
                catch
                {
                }
                return "Single";
            }
        }

        public string ArtistAlbumLine
        {
            get
            {
                string artist = DisplayArtist;
                string album = DisplayAlbum;
                if (string.IsNullOrEmpty(album)) return artist;
                return artist + "  •  " + album;
            }
        }

        public long DurationMs
        {
            get { return _durationMs; }
            set
            {
                if (_durationMs != value)
                {
                    _durationMs = value;
                    OnPropertyChanged("DurationMs");
                    OnPropertyChanged("DurationText");
                }
            }
        }

        public string DurationText
        {
            get { return VideoItem.FormatTime(_durationMs); }
        }

        public BitmapSource AlbumArt
        {
            get { return _albumArt; }
            set
            {
                _albumArt = value;
                OnPropertyChanged("AlbumArt");
                OnPropertyChanged("HasAlbumArt");
            }
        }

        public bool HasAlbumArt
        {
            get { return _albumArt != null; }
        }

        public bool IsPlaying
        {
            get { return _isPlaying; }
            set
            {
                if (_isPlaying != value)
                {
                    _isPlaying = value;
                    OnPropertyChanged("IsPlaying");
                }
            }
        }

        public bool IsFavorite
        {
            get { return _isFavorite; }
            set
            {
                if (_isFavorite != value)
                {
                    _isFavorite = value;
                    OnPropertyChanged("IsFavorite");
                }
            }
        }

        public bool InQueue
        {
            get { return _inQueue; }
            set
            {
                if (_inQueue != value)
                {
                    _inQueue = value;
                    OnPropertyChanged("InQueue");
                }
            }
        }

        public bool MetadataLoaded
        {
            get { return _metadataLoaded; }
            set
            {
                if (_metadataLoaded != value)
                {
                    _metadataLoaded = value;
                    OnPropertyChanged("MetadataLoaded");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class AudioQueueEntry : INotifyPropertyChanged
    {
        private bool _isCurrent;
        private int _indexDisplay;

        public string Id { get; set; }
        public AudioTrackItem Track { get; set; }

        public string FilePath { get { return Track != null ? Track.FilePath : string.Empty; } }
        public string DisplayTitle { get { return Track != null ? Track.DisplayTitle : string.Empty; } }
        public string DisplayArtist { get { return Track != null ? Track.DisplayArtist : string.Empty; } }
        public string DurationText { get { return Track != null ? Track.DurationText : "--:--"; } }
        public BitmapSource AlbumArt { get { return Track != null ? Track.AlbumArt : null; } }
        public string IndexFormatted { get { return _indexDisplay.ToString("D2"); } }

        public bool IsCurrent
        {
            get { return _isCurrent; }
            set
            {
                if (_isCurrent != value)
                {
                    _isCurrent = value;
                    OnPropertyChanged("IsCurrent");
                }
            }
        }

        public int IndexDisplay
        {
            get { return _indexDisplay; }
            set
            {
                if (_indexDisplay != value)
                {
                    _indexDisplay = value;
                    OnPropertyChanged("IndexDisplay");
                    OnPropertyChanged("IndexFormatted");
                }
            }
        }

        public void RefreshFromTrack()
        {
            OnPropertyChanged("DisplayTitle");
            OnPropertyChanged("DisplayArtist");
            OnPropertyChanged("DurationText");
            OnPropertyChanged("AlbumArt");
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class QueueEntry : INotifyPropertyChanged
    {
        private bool _isCurrent;
        private int _indexDisplay;
        private string _durationText;

        public string Id { get; set; }
        public VideoItem Video { get; set; }

        public string FilePath { get { return Video != null ? Video.FilePath : string.Empty; } }
        public string DisplayName { get { return Video != null ? Video.DisplayName : string.Empty; } }
        public string Extension { get { return Video != null ? Video.Extension : string.Empty; } }
        public string FileSizeText { get { return Video != null ? Video.FileSizeText : string.Empty; } }
        public BitmapSource Thumbnail { get { return Video != null ? Video.ActivePreviewImage : null; } }
        public string IndexFormatted { get { return _indexDisplay.ToString("D2"); } }

        public string DurationText
        {
            get
            {
                if (Video != null && Video.DurationMs > 0) return Video.DurationText;
                return _durationText ?? "--:--";
            }
            set
            {
                _durationText = value;
                OnPropertyChanged("DurationText");
            }
        }

        public bool IsCurrent
        {
            get { return _isCurrent; }
            set
            {
                if (_isCurrent != value)
                {
                    _isCurrent = value;
                    OnPropertyChanged("IsCurrent");
                }
            }
        }

        public int IndexDisplay
        {
            get { return _indexDisplay; }
            set
            {
                if (_indexDisplay != value)
                {
                    _indexDisplay = value;
                    OnPropertyChanged("IndexDisplay");
                    OnPropertyChanged("IndexFormatted");
                }
            }
        }

        public void RefreshFromVideo()
        {
            OnPropertyChanged("DurationText");
            OnPropertyChanged("DisplayName");
            OnPropertyChanged("Thumbnail");
            OnPropertyChanged("FileSizeText");
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class CardLayoutMetrics : INotifyPropertyChanged
    {
        private double _cardWidth = 340.0;
        private double _thumbHeight = 191.0;
        private double _folderCardWidth = 235.0;
        private double _folderPosterHeight = 352.0;

        public double CardWidth
        {
            get { return _cardWidth; }
            set
            {
                if (Math.Abs(_cardWidth - value) >= 0.5)
                {
                    _cardWidth = value;
                    OnPropertyChanged("CardWidth");
                }
            }
        }

        public double ThumbHeight
        {
            get { return _thumbHeight; }
            set
            {
                if (Math.Abs(_thumbHeight - value) >= 0.5)
                {
                    _thumbHeight = value;
                    OnPropertyChanged("ThumbHeight");
                }
            }
        }

        public double FolderCardWidth
        {
            get { return _folderCardWidth; }
            set
            {
                if (Math.Abs(_folderCardWidth - value) >= 0.5)
                {
                    _folderCardWidth = value;
                    OnPropertyChanged("FolderCardWidth");
                }
            }
        }

        public double FolderPosterHeight
        {
            get { return _folderPosterHeight; }
            set
            {
                if (Math.Abs(_folderPosterHeight - value) >= 0.5)
                {
                    _folderPosterHeight = value;
                    OnPropertyChanged("FolderPosterHeight");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class AppSettings
    {
        public string LastFolder { get; set; }
        public List<string> Sources { get; private set; }
        public List<string> MusicSources { get; private set; }
        public Key Hold2xKey { get; set; }
        public int Volume { get; set; }
        public bool Muted { get; set; }
        public LoopMode Loop { get; set; }
        public bool Shuffle { get; set; }
        public bool QueueOpen { get; set; }
        public SortMode Sort { get; set; }
        public AudioSortMode MusicSort { get; set; }
        public bool AutoHideNav { get; set; }
        public bool InAppPip { get; set; }
        public string TmdbApiKey { get; set; }
        public bool ShowTmdbEpisodeNames { get; set; }
        public HashSet<string> Favorites { get; private set; }
        public HashSet<string> MusicFavorites { get; private set; }
        public Dictionary<string, FolderCategory> FolderCategories { get; private set; }

        public AppSettings()
        {
            LastFolder = string.Empty;
            Sources = new List<string>();
            MusicSources = new List<string>();
            Hold2xKey = Key.S;
            Volume = 85;
            Muted = false;
            Loop = LoopMode.Off;
            Shuffle = false;
            QueueOpen = true;
            Sort = SortMode.NameAsc;
            MusicSort = AudioSortMode.TitleAsc;
            AutoHideNav = false;
            InAppPip = false;
            TmdbApiKey = string.Empty;
            ShowTmdbEpisodeNames = true;
            Favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MusicFavorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            FolderCategories = new Dictionary<string, FolderCategory>(StringComparer.OrdinalIgnoreCase);
        }

        public static string NormalizeFolderPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string trimmed = path.Trim();
            try
            {
                string full = Path.GetFullPath(trimmed);
                string root = Path.GetPathRoot(full);
                if (!string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                {
                    full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                }
                return full;
            }
            catch
            {
                return trimmed.TrimEnd('\\', '/');
            }
        }

        public bool AddSource(string folderPath)
        {
            string norm = NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return false;

            for (int i = 0; i < Sources.Count; i++)
            {
                if (string.Equals(Sources[i], norm, StringComparison.OrdinalIgnoreCase))
                {
                    LastFolder = Sources[i];
                    return false;
                }
            }

            Sources.Add(norm);
            LastFolder = norm;
            return true;
        }

        public bool RemoveSource(string folderPath)
        {
            string norm = NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return false;

            bool removed = false;
            for (int i = Sources.Count - 1; i >= 0; i--)
            {
                if (string.Equals(Sources[i], norm, StringComparison.OrdinalIgnoreCase))
                {
                    Sources.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed && string.Equals(NormalizeFolderPath(LastFolder), norm, StringComparison.OrdinalIgnoreCase))
            {
                LastFolder = Sources.Count > 0 ? Sources[0] : string.Empty;
            }
            return removed;
        }

        public bool AddMusicSource(string folderPath)
        {
            string norm = NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return false;

            for (int i = 0; i < MusicSources.Count; i++)
            {
                if (string.Equals(MusicSources[i], norm, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            MusicSources.Add(norm);
            return true;
        }

        public bool RemoveMusicSource(string folderPath)
        {
            string norm = NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return false;

            bool removed = false;
            for (int i = MusicSources.Count - 1; i >= 0; i--)
            {
                if (string.Equals(MusicSources[i], norm, StringComparison.OrdinalIgnoreCase))
                {
                    MusicSources.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        public FolderCategory GetFolderCategory(string folderPath)
        {
            string norm = NormalizeFolderPath(folderPath);
            FolderCategory cat;
            if (!string.IsNullOrEmpty(norm) && FolderCategories.TryGetValue(norm, out cat))
            {
                return cat;
            }
            return FolderCategory.General;
        }

        public void SetFolderCategory(string folderPath, FolderCategory category)
        {
            string norm = NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return;
            FolderCategories[norm] = category;
        }

        private static string GetFolderCategoriesPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "folder_categories.txt");
        }

        private static string GetSourcesPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "sources.txt");
        }

        private static string GetFavoritesPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "favorites.txt");
        }

        private static string GetMusicSourcesPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "music_sources.txt");
        }

        private static string GetMusicFavoritesPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "music_favorites.txt");
        }

        private static string GetSettingsPath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.ini");
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = GetSettingsPath();
                if (File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path);
                    foreach (string line in lines)
                    {
                        int idx = line.IndexOf('=');
                        if (idx <= 0) continue;
                        string k = line.Substring(0, idx).Trim();
                        string v = line.Substring(idx + 1).Trim();
                        if (k == "LastFolder") s.LastFolder = v;
                        else if (k == "Hold2xKey")
                        {
                            Key parsed;
                            if (Enum.TryParse<Key>(v, true, out parsed) && parsed != Key.None)
                            {
                                s.Hold2xKey = parsed;
                            }
                        }
                        else if (k == "Volume")
                        {
                            int vol;
                            if (int.TryParse(v, out vol)) s.Volume = Math.Max(0, Math.Min(125, vol));
                        }
                        else if (k == "Muted")
                        {
                            bool m;
                            if (bool.TryParse(v, out m)) s.Muted = m;
                        }
                        else if (k == "Loop")
                        {
                            LoopMode lm;
                            if (Enum.TryParse<LoopMode>(v, true, out lm)) s.Loop = lm;
                        }
                        else if (k == "Shuffle")
                        {
                            bool sh;
                            if (bool.TryParse(v, out sh)) s.Shuffle = sh;
                        }
                        else if (k == "QueueOpen")
                        {
                            bool qo;
                            if (bool.TryParse(v, out qo)) s.QueueOpen = qo;
                        }
                        else if (k == "Sort")
                        {
                            SortMode sm;
                            if (Enum.TryParse<SortMode>(v, true, out sm)) s.Sort = sm;
                        }
                        else if (k == "MusicSort")
                        {
                            AudioSortMode asm;
                            if (Enum.TryParse<AudioSortMode>(v, true, out asm)) s.MusicSort = asm;
                        }
                        else if (k == "AutoHideNav")
                        {
                            bool ah;
                            if (bool.TryParse(v, out ah)) s.AutoHideNav = ah;
                        }
                        else if (k == "InAppPip")
                        {
                            bool pip;
                            if (bool.TryParse(v, out pip)) s.InAppPip = pip;
                        }
                        else if (k == "TmdbApiKey")
                        {
                            s.TmdbApiKey = v;
                        }
                        else if (k == "ShowTmdbEpisodeNames")
                        {
                            bool showEp;
                            if (bool.TryParse(v, out showEp)) s.ShowTmdbEpisodeNames = showEp;
                        }
                    }
                }

                string sourcesPath = GetSourcesPath();
                if (File.Exists(sourcesPath))
                {
                    foreach (string src in File.ReadAllLines(sourcesPath))
                    {
                        if (!string.IsNullOrWhiteSpace(src))
                        {
                            string savedLast = s.LastFolder;
                            s.AddSource(src);
                            if (!string.IsNullOrEmpty(savedLast)) s.LastFolder = savedLast;
                        }
                    }
                }

                if (s.Sources.Count == 0 && !string.IsNullOrEmpty(s.LastFolder) && Directory.Exists(s.LastFolder))
                {
                    s.AddSource(s.LastFolder);
                }

                string catsPath = GetFolderCategoriesPath();
                if (File.Exists(catsPath))
                {
                    foreach (string line in File.ReadAllLines(catsPath))
                    {
                        int sep = line.LastIndexOf('|');
                        if (sep <= 0) continue;
                        string folder = line.Substring(0, sep).Trim();
                        string catText = line.Substring(sep + 1).Trim();
                        FolderCategory parsedCat;
                        if (!string.IsNullOrEmpty(folder) && Enum.TryParse<FolderCategory>(catText, true, out parsedCat))
                        {
                            s.SetFolderCategory(folder, parsedCat);
                        }
                    }
                }

                string favPath = GetFavoritesPath();
                if (File.Exists(favPath))
                {
                    foreach (string f in File.ReadAllLines(favPath))
                    {
                        if (!string.IsNullOrWhiteSpace(f)) s.Favorites.Add(f.Trim());
                    }
                }

                string musicSourcesPath = GetMusicSourcesPath();
                if (File.Exists(musicSourcesPath))
                {
                    foreach (string src in File.ReadAllLines(musicSourcesPath))
                    {
                        if (!string.IsNullOrWhiteSpace(src)) s.AddMusicSource(src);
                    }
                }

                string musicFavPath = GetMusicFavoritesPath();
                if (File.Exists(musicFavPath))
                {
                    foreach (string f in File.ReadAllLines(musicFavPath))
                    {
                        if (!string.IsNullOrWhiteSpace(f)) s.MusicFavorites.Add(f.Trim());
                    }
                }
            }
            catch
            {
            }
            return s;
        }

        public void Save()
        {
            try
            {
                List<string> lines = new List<string>();
                lines.Add("LastFolder=" + (LastFolder ?? string.Empty));
                lines.Add("Hold2xKey=" + Hold2xKey.ToString());
                lines.Add("Volume=" + Volume.ToString());
                lines.Add("Muted=" + Muted.ToString());
                lines.Add("Loop=" + Loop.ToString());
                lines.Add("Shuffle=" + Shuffle.ToString());
                lines.Add("QueueOpen=" + QueueOpen.ToString());
                lines.Add("Sort=" + Sort.ToString());
                lines.Add("MusicSort=" + MusicSort.ToString());
                lines.Add("AutoHideNav=" + AutoHideNav.ToString());
                lines.Add("InAppPip=" + InAppPip.ToString());
                lines.Add("TmdbApiKey=" + (TmdbApiKey ?? string.Empty));
                lines.Add("ShowTmdbEpisodeNames=" + ShowTmdbEpisodeNames.ToString());
                File.WriteAllLines(GetSettingsPath(), lines.ToArray());

                File.WriteAllLines(GetSourcesPath(), Sources.ToArray());

                List<string> catLines = new List<string>();
                foreach (KeyValuePair<string, FolderCategory> kv in FolderCategories)
                {
                    catLines.Add(kv.Key + "|" + kv.Value.ToString());
                }
                File.WriteAllLines(GetFolderCategoriesPath(), catLines.ToArray());

                string[] favArr = new string[Favorites.Count];
                Favorites.CopyTo(favArr);
                File.WriteAllLines(GetFavoritesPath(), favArr);

                File.WriteAllLines(GetMusicSourcesPath(), MusicSources.ToArray());

                string[] musicFavArr = new string[MusicFavorites.Count];
                MusicFavorites.CopyTo(musicFavArr);
                File.WriteAllLines(GetMusicFavoritesPath(), musicFavArr);
            }
            catch
            {
            }
        }
    }
}
