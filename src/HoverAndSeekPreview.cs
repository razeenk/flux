using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VeloPlayer
{
    public sealed class HoverPlaybackController : IDisposable
    {
        private const int Width = 480;
        private const int Height = 270;
        private const int Stride = Width * 4;

        private readonly Dispatcher _dispatcher;
        private readonly DispatcherTimer _dwellTimer;
        private readonly DispatcherTimer _loopTimer;
        private readonly object _bufLock = new object();

        private LibVlcInstance _vlc;
        private IntPtr _mp;
        private IntPtr _media;
        private IntPtr _nativeBuffer;
        private byte[] _managedBuffer;
        private WriteableBitmap _bitmap;
        private int _uiFramePending;
        private bool _disposed;

        private VideoItem _pendingItem;
        private VideoItem _activeItem;
        private bool _seekApplied;

        private LibVlcNative.VideoLockCb _lockCb;
        private LibVlcNative.VideoUnlockCb _unlockCb;
        private LibVlcNative.VideoDisplayCb _displayCb;

        public HoverPlaybackController(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _managedBuffer = new byte[Stride * Height];
            _nativeBuffer = Marshal.AllocHGlobal(Stride * Height);

            _lockCb = OnLock;
            _unlockCb = OnUnlock;
            _displayCb = OnDisplay;

            _dwellTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _dwellTimer.Interval = TimeSpan.FromMilliseconds(180);
            _dwellTimer.Tick += OnDwellTick;

            _loopTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _loopTimer.Interval = TimeSpan.FromMilliseconds(250);
            _loopTimer.Tick += OnLoopTick;
        }

        private void EnsureInitialized()
        {
            if (_vlc != null) return;
            _vlc = new LibVlcInstance("--no-audio", "--no-video-title-show", "--quiet", "--no-osd", "--ignore-config");
            _mp = LibVlcNative.libvlc_media_player_new(_vlc.Handle);
            LibVlcNative.libvlc_video_set_callbacks(_mp, _lockCb, _unlockCb, _displayCb, IntPtr.Zero);
            IntPtr chroma = LibVlcNative.StringToUtf8Ptr("RV32");
            try
            {
                LibVlcNative.libvlc_video_set_format(_mp, chroma, Width, Height, Stride);
            }
            finally
            {
                Marshal.FreeHGlobal(chroma);
            }
        }

        public void RequestHover(VideoItem item)
        {
            if (_disposed || item == null) return;
            if (_activeItem == item) return;

            StopImmediate();
            _pendingItem = item;
            _dwellTimer.Stop();
            _dwellTimer.Start();
        }

        public void CancelHover(VideoItem item)
        {
            if (item == null || _pendingItem == item)
            {
                _pendingItem = null;
                _dwellTimer.Stop();
            }
            if (item == null || _activeItem == item)
            {
                StopImmediate();
            }
        }

        public void ReleaseIfFile(string filePath)
        {
            if (_pendingItem != null && string.Equals(_pendingItem.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                _pendingItem = null;
                _dwellTimer.Stop();
            }
            if (_activeItem != null && string.Equals(_activeItem.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                StopImmediate();
            }
        }

        private void OnDwellTick(object sender, EventArgs e)
        {
            _dwellTimer.Stop();
            VideoItem target = _pendingItem;
            _pendingItem = null;
            if (target == null || !File.Exists(target.FilePath)) return;

            StartPlayback(target);
        }

        private void StartPlayback(VideoItem item)
        {
            try
            {
                EnsureInitialized();
            }
            catch
            {
                return;
            }

            StopImmediate();

            _activeItem = item;
            _seekApplied = false;
            _bitmap = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Bgra32, null);
            item.HoverFrame = _bitmap;
            item.IsHoverPlaying = true;

            _media = _vlc.CreateMedia(item.FilePath);
            if (_media == IntPtr.Zero)
            {
                StopImmediate();
                return;
            }

            LibVlcNative.libvlc_media_player_set_media(_mp, _media);
            if (LibVlcNative.libvlc_media_player_play(_mp) != 0)
            {
                StopImmediate();
                return;
            }

            _loopTimer.Start();
        }

        private void OnLoopTick(object sender, EventArgs e)
        {
            if (_mp == IntPtr.Zero || _activeItem == null) return;

            LibVlcState state = (LibVlcState)LibVlcNative.libvlc_media_player_get_state(_mp);
            if (!_seekApplied && state == LibVlcState.Playing)
            {
                long len = LibVlcNative.libvlc_media_player_get_length(_mp);
                if (len > 10000)
                {
                    LibVlcNative.libvlc_media_player_set_position(_mp, 0.06f);
                }
                _seekApplied = true;
            }
            else if (state == LibVlcState.Ended)
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_play(_mp);
                _seekApplied = false;
            }
        }

        public void StopImmediate()
        {
            _dwellTimer.Stop();
            _loopTimer.Stop();
            _pendingItem = null;

            if (_activeItem != null)
            {
                _activeItem.IsHoverPlaying = false;
                _activeItem.HoverFrame = null;
                _activeItem = null;
            }

            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_set_media(_mp, IntPtr.Zero);
            }

            if (_media != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_release(_media);
                _media = IntPtr.Zero;
            }

            _bitmap = null;
        }

        private IntPtr OnLock(IntPtr opaque, IntPtr planes)
        {
            Marshal.WriteIntPtr(planes, _nativeBuffer);
            return IntPtr.Zero;
        }

        private void OnUnlock(IntPtr opaque, IntPtr picture, IntPtr planes)
        {
        }

        private void OnDisplay(IntPtr opaque, IntPtr picture)
        {
            if (_disposed || _activeItem == null) return;

            lock (_bufLock)
            {
                Marshal.Copy(_nativeBuffer, _managedBuffer, 0, _managedBuffer.Length);
            }

            if (Interlocked.CompareExchange(ref _uiFramePending, 1, 0) == 0)
            {
                _dispatcher.BeginInvoke(new Action(UpdateBitmapOnUi), DispatcherPriority.Render);
            }
        }

        private void UpdateBitmapOnUi()
        {
            try
            {
                if (_disposed || _activeItem == null || _bitmap == null) return;
                lock (_bufLock)
                {
                    _bitmap.WritePixels(new Int32Rect(0, 0, Width, Height), _managedBuffer, Stride, 0);
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _uiFramePending, 0);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            StopImmediate();
            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_release(_mp);
                _mp = IntPtr.Zero;
            }
            if (_vlc != null)
            {
                _vlc.Dispose();
                _vlc = null;
            }
            if (_nativeBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_nativeBuffer);
                _nativeBuffer = IntPtr.Zero;
            }
        }
    }

    public sealed class SeekPreviewController : IDisposable
    {
        public const int Width = 192;
        public const int Height = 108;
        private const int Stride = Width * 4;

        private readonly Dispatcher _dispatcher;
        private readonly DispatcherTimer _seekTimer;
        private readonly object _bufLock = new object();

        private LibVlcInstance _vlc;
        private IntPtr _mp;
        private IntPtr _media;
        private IntPtr _nativeBuffer;
        private byte[] _managedBuffer;
        private int _uiFramePending;
        private bool _disposed;

        private string _loadedPath;
        private long _pendingSeekMs = -1;
        private long _lastSeekMs = -1;
        private volatile bool _hasFirstFrame;

        public WriteableBitmap PreviewBitmap { get; private set; }

        private LibVlcNative.VideoLockCb _lockCb;
        private LibVlcNative.VideoUnlockCb _unlockCb;
        private LibVlcNative.VideoDisplayCb _displayCb;

        public SeekPreviewController(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _managedBuffer = new byte[Stride * Height];
            _nativeBuffer = Marshal.AllocHGlobal(Stride * Height);
            PreviewBitmap = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Bgra32, null);

            _lockCb = OnLock;
            _unlockCb = OnUnlock;
            _displayCb = OnDisplay;

            _seekTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _seekTimer.Interval = TimeSpan.FromMilliseconds(75);
            _seekTimer.Tick += OnSeekTimerTick;
        }

        private void EnsureInitialized()
        {
            if (_vlc != null) return;
            _vlc = new LibVlcInstance("--no-audio", "--no-video-title-show", "--quiet", "--no-osd", "--ignore-config");
            _mp = LibVlcNative.libvlc_media_player_new(_vlc.Handle);
            LibVlcNative.libvlc_video_set_callbacks(_mp, _lockCb, _unlockCb, _displayCb, IntPtr.Zero);
            IntPtr chroma = LibVlcNative.StringToUtf8Ptr("RV32");
            try
            {
                LibVlcNative.libvlc_video_set_format(_mp, chroma, Width, Height, Stride);
            }
            finally
            {
                Marshal.FreeHGlobal(chroma);
            }
        }

        private void ClearPreviewBitmap()
        {
            lock (_bufLock)
            {
                Array.Clear(_managedBuffer, 0, _managedBuffer.Length);
            }
            try
            {
                PreviewBitmap.WritePixels(new Int32Rect(0, 0, Width, Height), _managedBuffer, Stride, 0);
            }
            catch
            {
            }
        }

        public void PrepareMedia(string filePath)
        {
            if (_disposed || string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
            if (string.Equals(_loadedPath, filePath, StringComparison.OrdinalIgnoreCase)) return;

            ReleaseMedia();
            try
            {
                EnsureInitialized();
            }
            catch
            {
                return;
            }

            _media = _vlc.CreateMedia(filePath);
            if (_media == IntPtr.Zero) return;

            _loadedPath = filePath;
            _lastSeekMs = -1;
            _hasFirstFrame = false;
            LibVlcNative.libvlc_media_player_set_media(_mp, _media);
            LibVlcNative.libvlc_media_player_play(_mp);
        }

        public void RequestTime(string filePath, long targetMs)
        {
            if (_disposed) return;
            PrepareMedia(filePath);
            _pendingSeekMs = Math.Max(0, targetMs);
            if (!_seekTimer.IsEnabled)
            {
                _seekTimer.Start();
            }
        }

        private void OnSeekTimerTick(object sender, EventArgs e)
        {
            if (_mp == IntPtr.Zero || _pendingSeekMs < 0)
            {
                _seekTimer.Stop();
                return;
            }

            LibVlcState state = (LibVlcState)LibVlcNative.libvlc_media_player_get_state(_mp);
            if (state == LibVlcState.Error)
            {
                _seekTimer.Stop();
                return;
            }
            if (state == LibVlcState.Ended || state == LibVlcState.Stopped)
            {
                _hasFirstFrame = false;
                _lastSeekMs = -1;
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_play(_mp);
                return;
            }
            if (state == LibVlcState.Opening || state == LibVlcState.Buffering || !_hasFirstFrame)
            {
                return;
            }

            if (state == LibVlcState.Playing)
            {
                LibVlcNative.libvlc_media_player_set_pause(_mp, 1);
            }

            long target = _pendingSeekMs;
            long len = LibVlcNative.libvlc_media_player_get_length(_mp);
            if (len > 300 && target > len - 250)
            {
                target = len - 250;
            }

            if (target != _lastSeekMs)
            {
                _lastSeekMs = target;
                LibVlcNative.libvlc_media_player_set_time(_mp, target);
            }

            _seekTimer.Stop();
        }

        public void ReleaseIfFile(string filePath)
        {
            if (string.Equals(_loadedPath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                ReleaseMedia();
            }
        }

        public void ReleaseMedia()
        {
            _seekTimer.Stop();
            _pendingSeekMs = -1;
            _lastSeekMs = -1;
            _loadedPath = null;
            _hasFirstFrame = false;

            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_set_media(_mp, IntPtr.Zero);
            }
            if (_media != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_release(_media);
                _media = IntPtr.Zero;
            }
            ClearPreviewBitmap();
        }

        private IntPtr OnLock(IntPtr opaque, IntPtr planes)
        {
            Marshal.WriteIntPtr(planes, _nativeBuffer);
            return IntPtr.Zero;
        }

        private void OnUnlock(IntPtr opaque, IntPtr picture, IntPtr planes)
        {
        }

        private void OnDisplay(IntPtr opaque, IntPtr picture)
        {
            if (_disposed || _loadedPath == null) return;
            _hasFirstFrame = true;
            lock (_bufLock)
            {
                Marshal.Copy(_nativeBuffer, _managedBuffer, 0, _managedBuffer.Length);
            }
            if (Interlocked.CompareExchange(ref _uiFramePending, 1, 0) == 0)
            {
                _dispatcher.BeginInvoke(new Action(UpdateBitmap), DispatcherPriority.Render);
            }
        }

        private void UpdateBitmap()
        {
            try
            {
                if (_disposed || _loadedPath == null) return;
                lock (_bufLock)
                {
                    PreviewBitmap.WritePixels(new Int32Rect(0, 0, Width, Height), _managedBuffer, Stride, 0);
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _uiFramePending, 0);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            ReleaseMedia();
            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_release(_mp);
                _mp = IntPtr.Zero;
            }
            if (_vlc != null)
            {
                _vlc.Dispose();
                _vlc = null;
            }
            if (_nativeBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_nativeBuffer);
                _nativeBuffer = IntPtr.Zero;
            }
        }
    }

    /// <summary>
    /// Provides smooth click-anywhere-to-seek and drag-to-scrub behavior on a WPF Slider
    /// without interference from RepeatButton stepping or timer updates during drag.
    /// </summary>
    public sealed class SeekBarInteraction
    {
        private readonly Slider _slider;
        private readonly Func<bool> _canSeek;
        private readonly Action<double> _onScrubChanged;
        private readonly Action<double> _onSeekCommitted;
        private double _grabOffset;

        public bool IsDragging { get; private set; }

        public SeekBarInteraction(
            Slider slider,
            Func<bool> canSeek,
            Action<double> onScrubChanged,
            Action<double> onSeekCommitted)
        {
            _slider = slider;
            _canSeek = canSeek;
            _onScrubChanged = onScrubChanged;
            _onSeekCommitted = onSeekCommitted;

            _slider.Focusable = false;
            _slider.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            _slider.PreviewMouseMove += OnPreviewMouseMove;
            _slider.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
            _slider.LostMouseCapture += OnLostMouseCapture;
        }

        public void CancelDrag()
        {
            if (!IsDragging) return;
            IsDragging = false;
            if (_slider.IsMouseCaptured)
            {
                _slider.ReleaseMouseCapture();
            }
        }

        public static double GetRatioFromSlider(Slider slider, Point ptOnSlider)
        {
            if (slider == null || slider.ActualWidth <= 0) return 0.0;
            Track track = slider.Template != null ? slider.Template.FindName("PART_Track", slider) as Track : null;
            double thumbW = (track != null && track.Thumb != null && track.Thumb.ActualWidth > 0)
                ? track.Thumb.ActualWidth
                : 0.0;
            double usableW = slider.ActualWidth - thumbW;
            if (usableW <= 1.0)
            {
                return Math.Max(0.0, Math.Min(1.0, ptOnSlider.X / slider.ActualWidth));
            }
            double x = ptOnSlider.X - (thumbW * 0.5);
            return Math.Max(0.0, Math.Min(1.0, x / usableW));
        }

        private double ApplySliderRatio(double ratio)
        {
            double clamped = Math.Max(0.0, Math.Min(1.0, ratio));
            double range = _slider.Maximum - _slider.Minimum;
            _slider.Value = _slider.Minimum + (clamped * range);
            return clamped;
        }

        private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (_canSeek != null && !_canSeek())
            {
                e.Handled = true;
                return;
            }

            Point pt = e.GetPosition(_slider);
            _grabOffset = 0.0;
            Track track = _slider.Template != null ? _slider.Template.FindName("PART_Track", _slider) as Track : null;
            if (track != null && track.Thumb != null && track.Thumb.IsMouseOver)
            {
                double thumbW = track.Thumb.ActualWidth;
                double usableW = _slider.ActualWidth - thumbW;
                double range = _slider.Maximum - _slider.Minimum;
                if (usableW > 1.0 && range > 0.0)
                {
                    double curRatio = Math.Max(0.0, Math.Min(1.0, (_slider.Value - _slider.Minimum) / range));
                    double thumbCenterX = (curRatio * usableW) + (thumbW * 0.5);
                    _grabOffset = pt.X - thumbCenterX;
                }
            }

            IsDragging = true;
            double ratio = ApplySliderRatio(GetRatioFromSlider(_slider, new Point(pt.X - _grabOffset, pt.Y)));
            _slider.CaptureMouse();
            e.Handled = true;

            if (_onScrubChanged != null) _onScrubChanged(ratio);
        }

        private void OnPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!IsDragging) return;
            Point pt = e.GetPosition(_slider);
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                CommitDrag(pt);
                return;
            }

            double ratio = ApplySliderRatio(GetRatioFromSlider(_slider, new Point(pt.X - _grabOffset, pt.Y)));
            if (_onScrubChanged != null) _onScrubChanged(ratio);
        }

        private void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!IsDragging) return;
            CommitDrag(e.GetPosition(_slider));
            e.Handled = true;
        }

        private void CommitDrag(Point pt)
        {
            double ratio = ApplySliderRatio(GetRatioFromSlider(_slider, new Point(pt.X - _grabOffset, pt.Y)));
            IsDragging = false;
            if (_slider.IsMouseCaptured)
            {
                _slider.ReleaseMouseCapture();
            }
            if (_onSeekCommitted != null) _onSeekCommitted(ratio);
        }

        private void OnLostMouseCapture(object sender, MouseEventArgs e)
        {
            IsDragging = false;
        }
    }
}
