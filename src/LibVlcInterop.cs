using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace VeloPlayer
{
    public static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetDllDirectory(string lpPathName);

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", SetLastError = false)]
        public static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    }

    public enum LibVlcMeta
    {
        Title = 0,
        Artist = 1,
        Genre = 2,
        Copyright = 3,
        Album = 4,
        TrackNumber = 5,
        Description = 6,
        Rating = 7,
        Date = 8,
        Setting = 9,
        URL = 10,
        Language = 11,
        NowPlaying = 12,
        Publisher = 13,
        EncodedBy = 14,
        ArtworkURL = 15,
        TrackID = 16
    }

    public enum LibVlcState
    {
        NothingSpecial = 0,
        Opening = 1,
        Buffering = 2,
        Playing = 3,
        Paused = 4,
        Stopped = 5,
        Ended = 6,
        Error = 7
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LibVlcTrackDescription
    {
        public int Id;
        public IntPtr Name;
        public IntPtr Next;
    }

    public sealed class TrackInfo
    {
        public int Id { get; set; }
        public string Name { get; set; }

        public override string ToString()
        {
            return Name ?? string.Format("Track {0}", Id);
        }
    }

    internal static class LibVlcNative
    {
        private const string Dll = "libvlc.dll";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate IntPtr VideoLockCb(IntPtr opaque, IntPtr planes);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void VideoUnlockCb(IntPtr opaque, IntPtr picture, IntPtr planes);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void VideoDisplayCb(IntPtr opaque, IntPtr picture);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_new(int argc, IntPtr[] argv);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_release(IntPtr pInstance);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_media_new_path(IntPtr pInstance, IntPtr pathUtf8);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_release(IntPtr pMedia);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern long libvlc_media_get_duration(IntPtr pMedia);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_parse_with_options(IntPtr pMedia, int parseFlag, int timeout);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_get_parsed_status(IntPtr pMedia);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_media_get_meta(IntPtr pMedia, int eMeta);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_free(IntPtr ptr);

        public static string ReadAndFreeMeta(IntPtr pMedia, LibVlcMeta meta)
        {
            if (pMedia == IntPtr.Zero) return string.Empty;
            IntPtr ptr = libvlc_media_get_meta(pMedia, (int)meta);
            if (ptr == IntPtr.Zero) return string.Empty;
            try
            {
                return PtrToUtf8String(ptr);
            }
            finally
            {
                libvlc_free(ptr);
            }
        }

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_media_player_new(IntPtr pInstance);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_release(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_set_media(IntPtr pMediaPlayer, IntPtr pMedia);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_set_hwnd(IntPtr pMediaPlayer, IntPtr drawable);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_player_play(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_set_pause(IntPtr pMediaPlayer, int doPause);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_stop(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_player_is_playing(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_player_get_state(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern long libvlc_media_player_get_length(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern long libvlc_media_player_get_time(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_set_time(IntPtr pMediaPlayer, long iTime);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern float libvlc_media_player_get_position(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_media_player_set_position(IntPtr pMediaPlayer, float fPos);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_media_player_set_rate(IntPtr pMediaPlayer, float rate);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern float libvlc_media_player_get_rate(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_audio_set_volume(IntPtr pMediaPlayer, int iVolume);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_audio_get_volume(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_audio_set_mute(IntPtr pMediaPlayer, int status);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_audio_get_mute(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_video_get_size(IntPtr pMediaPlayer, uint num, out uint px, out uint py);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_video_set_callbacks(
            IntPtr mp,
            VideoLockCb lockCb,
            VideoUnlockCb unlockCb,
            VideoDisplayCb displayCb,
            IntPtr opaque);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_video_set_mouse_input(IntPtr mp, uint on);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_video_set_key_input(IntPtr mp, uint on);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_video_set_format(
            IntPtr mp,
            IntPtr chromaUtf8,
            uint width,
            uint height,
            uint pitch);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_audio_get_track_description(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_audio_get_track(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_audio_set_track(IntPtr pMediaPlayer, int iTrack);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr libvlc_video_get_spu_description(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_video_get_spu(IntPtr pMediaPlayer);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern int libvlc_video_set_spu(IntPtr pMediaPlayer, int iSpu);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void libvlc_track_description_list_release(IntPtr pTrackDescription);

        public static IntPtr StringToUtf8Ptr(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value + "\0");
            IntPtr ptr = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            return ptr;
        }

        public static string PtrToUtf8String(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return string.Empty;
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0) len++;
            if (len == 0) return string.Empty;
            byte[] buf = new byte[len];
            Marshal.Copy(ptr, buf, 0, len);
            return Encoding.UTF8.GetString(buf);
        }
    }

    public static class VlcBootstrap
    {
        private static bool _initialized;
        public static string VlcDirectory { get; private set; }

        public static string FindVlcDirectory()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files\VideoLAN\VLC",
                @"C:\Program Files (x86)\VideoLAN\VLC"
            };
            foreach (string dir in candidates)
            {
                if (File.Exists(Path.Combine(dir, "libvlc.dll")))
                {
                    return dir;
                }
            }
            return null;
        }

        public static bool EnsureInitialized(out string error)
        {
            if (_initialized)
            {
                error = null;
                return true;
            }

            string dir = FindVlcDirectory();
            if (string.IsNullOrEmpty(dir))
            {
                error = "Could not find VideoLAN VLC (libvlc.dll) in C:\\Program Files\\VideoLAN\\VLC.";
                return false;
            }

            VlcDirectory = dir;
            NativeMethods.SetDllDirectory(dir);
            string pluginPath = Path.Combine(dir, "plugins");
            if (Directory.Exists(pluginPath))
            {
                Environment.SetEnvironmentVariable("VLC_PLUGIN_PATH", pluginPath);
            }

            _initialized = true;
            error = null;
            return true;
        }
    }

    public sealed class LibVlcInstance : IDisposable
    {
        private IntPtr _handle;
        public IntPtr Handle { get { return _handle; } }

        public LibVlcInstance(params string[] args)
        {
            List<string> argList = new List<string>();
            if (args != null) argList.AddRange(args);

            IntPtr[] ptrs = new IntPtr[argList.Count];
            try
            {
                for (int i = 0; i < argList.Count; i++)
                {
                    ptrs[i] = LibVlcNative.StringToUtf8Ptr(argList[i]);
                }
                _handle = LibVlcNative.libvlc_new(ptrs.Length, ptrs);
                if (_handle == IntPtr.Zero)
                {
                    throw new InvalidOperationException("Failed to initialize libvlc instance.");
                }
            }
            finally
            {
                for (int i = 0; i < ptrs.Length; i++)
                {
                    if (ptrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(ptrs[i]);
                }
            }
        }

        public IntPtr CreateMedia(string filePath)
        {
            IntPtr pathPtr = LibVlcNative.StringToUtf8Ptr(filePath);
            try
            {
                return LibVlcNative.libvlc_media_new_path(_handle, pathPtr);
            }
            finally
            {
                Marshal.FreeHGlobal(pathPtr);
            }
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                LibVlcNative.libvlc_release(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }

    public sealed class LibVlcPlayer : IDisposable
    {
        private readonly LibVlcInstance _instance;
        private IntPtr _mp;
        private IntPtr _currentMedia;

        public string CurrentFilePath { get; private set; }

        public LibVlcPlayer(LibVlcInstance instance)
        {
            _instance = instance;
            _mp = LibVlcNative.libvlc_media_player_new(instance.Handle);
            if (_mp == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create libvlc media player.");
            }
            LibVlcNative.libvlc_video_set_mouse_input(_mp, 0);
            LibVlcNative.libvlc_video_set_key_input(_mp, 0);
        }

        public IntPtr Handle { get { return _mp; } }

        public void SetHwnd(IntPtr hwnd)
        {
            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_set_hwnd(_mp, hwnd);
            }
        }

        public bool LoadAndPlay(string filePath)
        {
            if (_mp == IntPtr.Zero || string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            ReleaseMedia();
            _currentMedia = _instance.CreateMedia(filePath);
            if (_currentMedia == IntPtr.Zero)
            {
                return false;
            }

            LibVlcNative.libvlc_media_player_set_media(_mp, _currentMedia);
            CurrentFilePath = filePath;
            return LibVlcNative.libvlc_media_player_play(_mp) == 0;
        }

        public void StopAndReleaseMedia()
        {
            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_stop(_mp);
                LibVlcNative.libvlc_media_player_set_media(_mp, IntPtr.Zero);
            }
            ReleaseMedia();
            CurrentFilePath = null;
        }

        private void ReleaseMedia()
        {
            if (_currentMedia != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_release(_currentMedia);
                _currentMedia = IntPtr.Zero;
            }
        }

        public void Play()
        {
            if (_mp != IntPtr.Zero) LibVlcNative.libvlc_media_player_play(_mp);
        }

        public void SetPaused(bool paused)
        {
            if (_mp != IntPtr.Zero) LibVlcNative.libvlc_media_player_set_pause(_mp, paused ? 1 : 0);
        }

        public void TogglePause()
        {
            if (_mp == IntPtr.Zero) return;
            LibVlcState st = State;
            if (st == LibVlcState.Playing)
            {
                SetPaused(true);
            }
            else if (st == LibVlcState.Paused)
            {
                SetPaused(false);
            }
            else if (st == LibVlcState.Ended || st == LibVlcState.Stopped)
            {
                if (!string.IsNullOrEmpty(CurrentFilePath))
                {
                    LoadAndPlay(CurrentFilePath);
                }
            }
        }

        public LibVlcState State
        {
            get
            {
                if (_mp == IntPtr.Zero) return LibVlcState.NothingSpecial;
                return (LibVlcState)LibVlcNative.libvlc_media_player_get_state(_mp);
            }
        }

        public bool IsPlaying
        {
            get { return _mp != IntPtr.Zero && LibVlcNative.libvlc_media_player_is_playing(_mp) != 0; }
        }

        public long TimeMs
        {
            get { return _mp != IntPtr.Zero ? LibVlcNative.libvlc_media_player_get_time(_mp) : 0; }
            set { if (_mp != IntPtr.Zero) LibVlcNative.libvlc_media_player_set_time(_mp, value); }
        }

        public long LengthMs
        {
            get { return _mp != IntPtr.Zero ? LibVlcNative.libvlc_media_player_get_length(_mp) : 0; }
        }

        public float Position
        {
            get { return _mp != IntPtr.Zero ? LibVlcNative.libvlc_media_player_get_position(_mp) : 0f; }
            set { if (_mp != IntPtr.Zero) LibVlcNative.libvlc_media_player_set_position(_mp, value); }
        }

        public float Rate
        {
            get { return _mp != IntPtr.Zero ? LibVlcNative.libvlc_media_player_get_rate(_mp) : 1.0f; }
            set { if (_mp != IntPtr.Zero) LibVlcNative.libvlc_media_player_set_rate(_mp, value); }
        }

        public int Volume
        {
            get { return _mp != IntPtr.Zero ? LibVlcNative.libvlc_audio_get_volume(_mp) : 100; }
            set { if (_mp != IntPtr.Zero) LibVlcNative.libvlc_audio_set_volume(_mp, Math.Max(0, Math.Min(125, value))); }
        }

        public bool Muted
        {
            get { return _mp != IntPtr.Zero && LibVlcNative.libvlc_audio_get_mute(_mp) != 0; }
            set { if (_mp != IntPtr.Zero) LibVlcNative.libvlc_audio_set_mute(_mp, value ? 1 : 0); }
        }

        public List<TrackInfo> GetAudioTracks()
        {
            return ReadTrackList(LibVlcNative.libvlc_audio_get_track_description(_mp));
        }

        public int GetAudioTrack()
        {
            return _mp != IntPtr.Zero ? LibVlcNative.libvlc_audio_get_track(_mp) : -1;
        }

        public void SetAudioTrack(int id)
        {
            if (_mp != IntPtr.Zero) LibVlcNative.libvlc_audio_set_track(_mp, id);
        }

        public List<TrackInfo> GetSubtitleTracks()
        {
            return ReadTrackList(LibVlcNative.libvlc_video_get_spu_description(_mp));
        }

        public int GetSubtitleTrack()
        {
            return _mp != IntPtr.Zero ? LibVlcNative.libvlc_video_get_spu(_mp) : -1;
        }

        public void SetSubtitleTrack(int id)
        {
            if (_mp != IntPtr.Zero) LibVlcNative.libvlc_video_set_spu(_mp, id);
        }

        private static List<TrackInfo> ReadTrackList(IntPtr head)
        {
            List<TrackInfo> list = new List<TrackInfo>();
            if (head == IntPtr.Zero) return list;
            try
            {
                IntPtr cur = head;
                while (cur != IntPtr.Zero)
                {
                    LibVlcTrackDescription td = (LibVlcTrackDescription)Marshal.PtrToStructure(
                        cur, typeof(LibVlcTrackDescription));
                    list.Add(new TrackInfo
                    {
                        Id = td.Id,
                        Name = LibVlcNative.PtrToUtf8String(td.Name)
                    });
                    cur = td.Next;
                }
            }
            finally
            {
                LibVlcNative.libvlc_track_description_list_release(head);
            }
            return list;
        }

        public void Dispose()
        {
            StopAndReleaseMedia();
            if (_mp != IntPtr.Zero)
            {
                LibVlcNative.libvlc_media_player_release(_mp);
                _mp = IntPtr.Zero;
            }
        }
    }
}
