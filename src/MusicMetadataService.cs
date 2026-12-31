using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VeloPlayer
{
    public sealed class MusicMetadataService : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly ConcurrentQueue<AudioTrackItem> _queue = new ConcurrentQueue<AudioTrackItem>();
        private readonly AutoResetEvent _wakeEvent = new AutoResetEvent(false);
        private readonly ManualResetEventSlim _idleBetweenFiles = new ManualResetEventSlim(true);
        private readonly Dictionary<string, BitmapSource> _artCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        private Thread _worker;
        private volatile bool _disposed;
        private int _generation;
        private volatile string _blockingDeletePath;
        private LibVlcInstance _vlc;

        private static readonly string[] FolderCoverNames = new string[]
        {
            "cover.jpg", "cover.png", "cover.jpeg",
            "folder.jpg", "folder.png",
            "album.jpg", "album.png",
            "front.jpg", "front.png"
        };

        public MusicMetadataService(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "VeloMusicMetaWorker";
            _worker.Start();
        }

        public void Enqueue(AudioTrackItem item)
        {
            if (_disposed || item == null) return;
            _queue.Enqueue(item);
            _wakeEvent.Set();
        }

        public void ClearPending()
        {
            Interlocked.Increment(ref _generation);
            AudioTrackItem ignored;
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
            _vlc = new LibVlcInstance("--no-audio", "--no-video", "--quiet", "--no-osd", "--ignore-config");
        }

        private void WorkerLoop()
        {
            while (!_disposed)
            {
                AudioTrackItem item;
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

        private void ProcessItem(AudioTrackItem item, int gen)
        {
            if (_disposed || gen != _generation) return;

            IntPtr media = _vlc.CreateMedia(item.FilePath);
            if (media == IntPtr.Zero) return;

            string title = null;
            string artist = null;
            string album = null;
            string genre = null;
            string trackNumber = null;
            string artUrl = null;
            long durationMs = 0;

            try
            {
                // 0 = libvlc_media_parse_local
                LibVlcNative.libvlc_media_parse_with_options(media, 0, 3500);

                int waited = 0;
                while (waited < 2500 && !_disposed && gen == _generation)
                {
                    int status = LibVlcNative.libvlc_media_get_parsed_status(media);
                    // 0 = init/parsing, 1 = skipped, 2 = failed, 3 = timeout, 4 = done
                    if (status != 0) break;
                    Thread.Sleep(40);
                    waited += 40;
                }

                if (_disposed || gen != _generation) return;

                title = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.Title);
                artist = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.Artist);
                album = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.Album);
                genre = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.Genre);
                trackNumber = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.TrackNumber);
                artUrl = LibVlcNative.ReadAndFreeMeta(media, LibVlcMeta.ArtworkURL);
                durationMs = LibVlcNative.libvlc_media_get_duration(media);
            }
            finally
            {
                LibVlcNative.libvlc_media_release(media);
            }

            if (_disposed || gen != _generation) return;

            BitmapSource art = ResolveAlbumArt(artUrl, item.FilePath);

            _dispatcher.BeginInvoke(new Action(delegate
            {
                if (_disposed || gen != _generation) return;
                if (!string.IsNullOrWhiteSpace(title)) item.Title = title.Trim();
                if (!string.IsNullOrWhiteSpace(artist)) item.Artist = artist.Trim();
                if (!string.IsNullOrWhiteSpace(album)) item.Album = album.Trim();
                if (!string.IsNullOrWhiteSpace(genre)) item.Genre = genre.Trim();
                if (!string.IsNullOrWhiteSpace(trackNumber)) item.TrackNumber = trackNumber.Trim();
                if (durationMs > 0) item.DurationMs = durationMs;
                if (art != null) item.AlbumArt = art;
                item.MetadataLoaded = true;
            }), DispatcherPriority.Background);
        }

        private BitmapSource ResolveAlbumArt(string artUrl, string audioFilePath)
        {
            string localPath = null;

            if (!string.IsNullOrWhiteSpace(artUrl))
            {
                string trimmed = artUrl.Trim();
                if (trimmed.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        Uri uri = new Uri(trimmed);
                        localPath = uri.LocalPath;
                    }
                    catch
                    {
                        localPath = null;
                    }
                }
                else if (File.Exists(trimmed))
                {
                    localPath = trimmed;
                }
            }

            if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(audioFilePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        foreach (string name in FolderCoverNames)
                        {
                            string candidate = Path.Combine(dir, name);
                            if (File.Exists(candidate))
                            {
                                localPath = candidate;
                                break;
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath)) return null;

            BitmapSource cached;
            if (_artCache.TryGetValue(localPath, out cached))
            {
                return cached;
            }

            try
            {
                BitmapImage bmp = new BitmapImage();
                using (FileStream fs = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    bmp.BeginInit();
                    bmp.DecodePixelWidth = 320;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = fs;
                    bmp.EndInit();
                    bmp.Freeze();
                }

                if (_artCache.Count < 250)
                {
                    _artCache[localPath] = bmp;
                }
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Interlocked.Increment(ref _generation);
            _wakeEvent.Set();

            if (_worker != null && _worker.IsAlive)
            {
                try { _worker.Join(1200); } catch { }
            }

            if (_vlc != null)
            {
                try { _vlc.Dispose(); } catch { }
                _vlc = null;
            }

            try { _wakeEvent.Dispose(); } catch { }
            try { _idleBetweenFiles.Dispose(); } catch { }
        }
    }
}
