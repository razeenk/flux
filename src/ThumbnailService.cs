using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VeloPlayer
{
    public sealed class ThumbnailService : IDisposable
    {
        private const int ThumbWidth = 480;
        private const int ThumbHeight = 270;
        private const int ThumbStride = ThumbWidth * 4;

        private readonly Dispatcher _dispatcher;
        private readonly ConcurrentQueue<VideoItem> _queue = new ConcurrentQueue<VideoItem>();
        private readonly AutoResetEvent _wakeEvent = new AutoResetEvent(false);
        private readonly AutoResetEvent _frameEvent = new AutoResetEvent(false);
        private readonly object _bufferLock = new object();

        private Thread _worker;
        private volatile bool _disposed;
        private int _generation;
        private volatile string _blockingDeletePath;
        private readonly ManualResetEventSlim _idleBetweenFiles = new ManualResetEventSlim(true);

        private LibVlcInstance _vlc;
        private IntPtr _mp;
        private IntPtr _nativeBuffer;
        private byte[] _managedBuffer;
        private int _frameCount;

        private LibVlcNative.VideoLockCb _lockCb;
        private LibVlcNative.VideoUnlockCb _unlockCb;
        private LibVlcNative.VideoDisplayCb _displayCb;

        public ThumbnailService(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _managedBuffer = new byte[ThumbStride * ThumbHeight];
            _nativeBuffer = Marshal.AllocHGlobal(ThumbStride * ThumbHeight);

            _lockCb = OnLock;
            _unlockCb = OnUnlock;
            _displayCb = OnDisplay;

            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "VeloThumbnailWorker";
            _worker.Start();
        }

        public void Enqueue(VideoItem item)
        {
            if (_disposed || item == null) return;
            _queue.Enqueue(item);
            _wakeEvent.Set();
        }

        public void ClearPending()
        {
            Interlocked.Increment(ref _generation);
            VideoItem ignored;
            while (_queue.TryDequeue(out ignored)) { }
        }

        public void ReleaseFileLock(string filePath)
        {
            _blockingDeletePath = filePath;
            _idleBetweenFiles.Wait(2000);
        }

        public void ClearFileBlock()
        {
            _blockingDeletePath = null;
            _wakeEvent.Set();
        }

        private void EnsureVlc()
        {
            if (_vlc != null) return;
            _vlc = new LibVlcInstance("--no-audio", "--no-video-title-show", "--quiet", "--no-osd", "--ignore-config");
            _mp = LibVlcNative.libvlc_media_player_new(_vlc.Handle);
            LibVlcNative.libvlc_video_set_callbacks(_mp, _lockCb, _unlockCb, _displayCb, IntPtr.Zero);
            IntPtr chroma = LibVlcNative.StringToUtf8Ptr("RV32");
            try
            {
                LibVlcNative.libvlc_video_set_format(_mp, chroma, ThumbWidth, ThumbHeight, ThumbStride);
            }
            finally
            {
                Marshal.FreeHGlobal(chroma);
            }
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
            lock (_bufferLock)
            {
                Marshal.Copy(_nativeBuffer, _managedBuffer, 0, _managedBuffer.Length);
            }
            Interlocked.Increment(ref _frameCount);
            _frameEvent.Set();
        }

        private void WorkerLoop()
        {
            while (!_disposed)
            {
                VideoItem item;
                if (!_queue.TryDequeue(out item))
                {
                    _wakeEvent.WaitOne(250);
                    continue;
                }

                if (_disposed) break;

                if (_vlc == null)
                {
                    try
                    {
                        EnsureVlc();
                    }
                    catch
                    {
                        return;
                    }
                }

                if (!string.IsNullOrEmpty(_blockingDeletePath) &&
                    string.Equals(_blockingDeletePath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!File.Exists(item.FilePath)) continue;

                int myGen = _generation;
                _idleBetweenFiles.Reset();
                try
                {
                    ProcessItem(item, myGen);
                }
                catch
                {
                }
                finally
                {
                    _idleBetweenFiles.Set();
                }
            }
        }

        private void ProcessItem(VideoItem item, int gen)
        {
            if (_disposed || gen != _generation) return;

            IntPtr media = _vlc.CreateMedia(item.FilePath);
            if (media == IntPtr.Zero) return;

            try
            {
                Interlocked.Exchange(ref _frameCount, 0);
                _frameEvent.Reset();

                LibVlcNative.libvlc_media_player_set_media(_mp, media);
                if (LibVlcNative.libvlc_media_player_play(_mp) != 0)
                {
                    return;
                }

                long lengthMs = 0;
                int waited = 0;
                while (waited < 2500 && !_disposed && gen == _generation)
                {
                    if (!string.IsNullOrEmpty(_blockingDeletePath) &&
                        string.Equals(_blockingDeletePath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }

                    lengthMs = LibVlcNative.libvlc_media_player_get_length(_mp);
                    int fc = _frameCount;
                    if (fc >= 1 && lengthMs > 0) break;
                    if (LibVlcNative.libvlc_media_player_get_state(_mp) == (int)LibVlcState.Error) return;
                    _frameEvent.WaitOne(80);
                    waited += 80;
                }

                if (lengthMs <= 0)
                {
                    lengthMs = LibVlcNative.libvlc_media_get_duration(media);
                }

                if (lengthMs > 8000 && !_disposed && gen == _generation)
                {
                    int beforeSeekFrames = _frameCount;
                    _frameEvent.Reset();
                    LibVlcNative.libvlc_media_player_set_position(_mp, 0.12f);
                    int seekWait = 0;
                    while (seekWait < 1200 && !_disposed && gen == _generation)
                    {
                        if (!string.IsNullOrEmpty(_blockingDeletePath) &&
                            string.Equals(_blockingDeletePath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }
                        if (_frameCount > beforeSeekFrames + 1) break;
                        _frameEvent.WaitOne(60);
                        seekWait += 60;
                    }
                }

                if (_frameCount > 0 && !_disposed && gen == _generation)
                {
                    byte[] copy = new byte[_managedBuffer.Length];
                    lock (_bufferLock)
                    {
                        Buffer.BlockCopy(_managedBuffer, 0, copy, 0, copy.Length);
                    }

                    BitmapSource bmp = BitmapSource.Create(
                        ThumbWidth, ThumbHeight, 96, 96,
                        PixelFormats.Bgra32, null, copy, ThumbStride);
                    bmp.Freeze();

                    long finalLen = lengthMs > 0 ? lengthMs : 0;
                    _dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (finalLen > 0) item.DurationMs = finalLen;
                        item.Thumbnail = bmp;
                    }), DispatcherPriority.Background);
                }
                else if (lengthMs > 0 && !_disposed && gen == _generation)
                {
                    long finalLen = lengthMs;
                    _dispatcher.BeginInvoke(new Action(delegate
                    {
                        item.DurationMs = finalLen;
                    }), DispatcherPriority.Background);
                }
            }
            finally
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_set_media(_mp, IntPtr.Zero);
                LibVlcNative.libvlc_media_release(media);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _generation++;
            _wakeEvent.Set();
            _frameEvent.Set();

            if (_worker != null && _worker.IsAlive)
            {
                _worker.Join(1500);
            }

            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_set_media(_mp, IntPtr.Zero);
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

            _wakeEvent.Dispose();
            _frameEvent.Dispose();
            _idleBetweenFiles.Dispose();
        }
    }
}
