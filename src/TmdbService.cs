using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VeloPlayer
{
    public sealed class TmdbMediaResult
    {
        public int Id { get; set; }
        public string MediaType { get; set; }
        public string Title { get; set; }
        public string Overview { get; set; }
        public string ReleaseDate { get; set; }
        public double VoteAverage { get; set; }
        public string PosterPath { get; set; }
        public string BackdropPath { get; set; }
        public int NumberOfSeasons { get; set; }
        public int NumberOfEpisodes { get; set; }

        public string YearText
        {
            get
            {
                if (!string.IsNullOrEmpty(ReleaseDate) && ReleaseDate.Length >= 4)
                {
                    return ReleaseDate.Substring(0, 4);
                }
                return string.Empty;
            }
        }

        public string TypeLabel
        {
            get
            {
                if (string.Equals(MediaType, "tv", StringComparison.OrdinalIgnoreCase)) return "TV";
                if (string.Equals(MediaType, "movie", StringComparison.OrdinalIgnoreCase)) return "MOVIE";
                return "MEDIA";
            }
        }
    }

    public sealed class TmdbFolderMeta
    {
        public int Id { get; set; }
        public string MediaType { get; set; }
        public string Title { get; set; }
        public string Overview { get; set; }
        public string ReleaseDate { get; set; }
        public double VoteAverage { get; set; }
        public string PosterPath { get; set; }
        public string BackdropPath { get; set; }
        public int NumberOfSeasons { get; set; }
        public int NumberOfEpisodes { get; set; }

        public bool IsTv
        {
            get { return string.Equals(MediaType, "tv", StringComparison.OrdinalIgnoreCase); }
        }

        public string YearText
        {
            get
            {
                if (!string.IsNullOrEmpty(ReleaseDate) && ReleaseDate.Length >= 4)
                {
                    return ReleaseDate.Substring(0, 4);
                }
                return string.Empty;
            }
        }
    }

    public sealed class TmdbEpisodeInfo
    {
        public int EpisodeNumber { get; set; }
        public string Name { get; set; }
        public string StillPath { get; set; }
    }

    public sealed class TmdbService
    {
        private readonly Dispatcher _dispatcher;
        private readonly string _cacheDir;
        private readonly string _metaFilePath;
        private readonly string _manualEpisodesPath;
        private readonly object _storeLock = new object();

        private readonly Dictionary<string, TmdbFolderMeta> _folderMetas =
            new Dictionary<string, TmdbFolderMeta>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _manualSeasons =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int?> _manualEpisodes =
            new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BitmapSource> _imageMemoryCache =
            new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        static TmdbService()
        {
        }

        public static void ConfigureTls()
        {
            try
            {
                Type appCtx = Type.GetType("System.AppContext");
                if (appCtx != null)
                {
                    System.Reflection.MethodInfo setSwitch = appCtx.GetMethod("SetSwitch", new Type[] { typeof(string), typeof(bool) });
                    if (setSwitch != null)
                    {
                        setSwitch.Invoke(null, new object[] { "Switch.System.Net.DontEnableSchUseStrongCrypto", false });
                        setSwitch.Invoke(null, new object[] { "Switch.System.Net.DontEnableSystemDefaultTlsVersions", false });
                    }
                }
            }
            catch
            {
            }

            try
            {
                ServicePointManager.Expect100Continue = false;
                try
                {
                    // Prefer TLS 1.3 (12288) and TLS 1.2 (3072) without legacy TLS 1.0
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)12288 | (SecurityProtocolType)3072;
                }
                catch
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
            }
            catch
            {
            }
        }

        public TmdbService(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            string appDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VeloPlayer");
            _cacheDir = Path.Combine(appDir, "tmdb_cache");
            if (!Directory.Exists(_cacheDir)) Directory.CreateDirectory(_cacheDir);

            _metaFilePath = Path.Combine(appDir, "tmdb_folders.json");
            _manualEpisodesPath = Path.Combine(appDir, "manual_episodes.txt");
            ThreadPool.QueueUserWorkItem(delegate
            {
                ConfigureTls();
                LoadStores();
            });
        }

        private void LoadStores()
        {
            lock (_storeLock)
            {
                try
                {
                    if (File.Exists(_metaFilePath))
                    {
                        string json = File.ReadAllText(_metaFilePath, Encoding.UTF8);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                        if (root != null)
                        {
                            foreach (KeyValuePair<string, object> kv in root)
                            {
                                Dictionary<string, object> d = kv.Value as Dictionary<string, object>;
                                if (d == null) continue;
                                TmdbFolderMeta meta = MetaFromDict(d);
                                if (meta != null && meta.Id > 0)
                                {
                                    _folderMetas[AppSettings.NormalizeFolderPath(kv.Key)] = meta;
                                }
                            }
                        }
                    }
                }
                catch
                {
                }

                try
                {
                    if (File.Exists(_manualEpisodesPath))
                    {
                        foreach (string line in File.ReadAllLines(_manualEpisodesPath, Encoding.UTF8))
                        {
                            string[] parts = line.Split('|');
                            if (parts.Length < 3) continue;
                            string filePath = parts[0].Trim();
                            int season;
                            if (string.IsNullOrEmpty(filePath) || !int.TryParse(parts[1].Trim(), out season)) continue;
                            _manualSeasons[filePath] = season;
                            int ep;
                            if (int.TryParse(parts[2].Trim(), out ep))
                            {
                                _manualEpisodes[filePath] = ep;
                            }
                            else
                            {
                                _manualEpisodes[filePath] = null;
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        private void SaveFolderMetasToDisk()
        {
            lock (_storeLock)
            {
                try
                {
                    Dictionary<string, object> root = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    foreach (KeyValuePair<string, TmdbFolderMeta> kv in _folderMetas)
                    {
                        root[kv.Key] = MetaToDict(kv.Value);
                    }
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    File.WriteAllText(_metaFilePath, ser.Serialize(root), Encoding.UTF8);
                }
                catch
                {
                }
            }
        }

        private void SaveManualEpisodesToDisk()
        {
            lock (_storeLock)
            {
                try
                {
                    List<string> lines = new List<string>();
                    foreach (KeyValuePair<string, int> kv in _manualSeasons)
                    {
                        int? ep = null;
                        _manualEpisodes.TryGetValue(kv.Key, out ep);
                        lines.Add(string.Format("{0}|{1}|{2}", kv.Key, kv.Value, ep.HasValue ? ep.Value.ToString() : string.Empty));
                    }
                    File.WriteAllLines(_manualEpisodesPath, lines.ToArray(), Encoding.UTF8);
                }
                catch
                {
                }
            }
        }

        public TmdbFolderMeta GetFolderMeta(string folderPath)
        {
            string norm = AppSettings.NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return null;
            lock (_storeLock)
            {
                TmdbFolderMeta meta;
                return _folderMetas.TryGetValue(norm, out meta) ? meta : null;
            }
        }

        public void SaveFolderMeta(string folderPath, TmdbFolderMeta meta)
        {
            string norm = AppSettings.NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm) || meta == null) return;
            lock (_storeLock)
            {
                _folderMetas[norm] = meta;
            }
            SaveFolderMetasToDisk();
        }

        public void ClearFolderMeta(string folderPath)
        {
            string norm = AppSettings.NormalizeFolderPath(folderPath);
            if (string.IsNullOrEmpty(norm)) return;
            bool removed;
            lock (_storeLock)
            {
                removed = _folderMetas.Remove(norm);
            }
            if (removed) SaveFolderMetasToDisk();
        }

        public void SetManualSeasonEpisode(string filePath, int season, int? episode)
        {
            if (string.IsNullOrEmpty(filePath)) return;
            lock (_storeLock)
            {
                _manualSeasons[filePath] = season;
                _manualEpisodes[filePath] = episode;
            }
            SaveManualEpisodesToDisk();
        }

        public int ParseSeasonNumber(string fileNameWithoutExt, string relativePath, string fullPath)
        {
            lock (_storeLock)
            {
                int manual;
                if (!string.IsNullOrEmpty(fullPath) && _manualSeasons.TryGetValue(fullPath, out manual))
                {
                    return manual;
                }
            }

            string name = fileNameWithoutExt ?? string.Empty;
            Match m = Regex.Match(name, @"S(\d+)E\d+", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(name, @"Season\s*(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(name, @"(?:^|[^\d])(\d+)x\d+", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(name, @"(?:^|[^\w])S(\d+)(?:[^\w]|$)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            string rel = relativePath ?? string.Empty;
            m = Regex.Match(rel, @"Season\s*(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(rel, @"S(\d+)E\d+", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            return 0;
        }

        public int ParseEpisodeNumber(string fileNameWithoutExt, string fullPath)
        {
            lock (_storeLock)
            {
                int? manual;
                if (!string.IsNullOrEmpty(fullPath) && _manualEpisodes.TryGetValue(fullPath, out manual) && manual.HasValue)
                {
                    return manual.Value;
                }
            }

            string name = fileNameWithoutExt ?? string.Empty;
            Match m = Regex.Match(name, @"E(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(name, @"(?:^|[^\d])\d+x(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            m = Regex.Match(name, @"Episode\s*(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);

            return 0;
        }

        public void SearchMultiAsync(string apiKey, string query, Action<List<TmdbMediaResult>, string> callback)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                InvokeUi(delegate { callback(new List<TmdbMediaResult>(), "No TMDB API Key found. Please add it in Settings."); });
                return;
            }
            if (string.IsNullOrWhiteSpace(query))
            {
                InvokeUi(delegate { callback(new List<TmdbMediaResult>(), "Enter a search title."); });
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string url = string.Format(
                        "https://api.themoviedb.org/3/search/multi?api_key={0}&query={1}",
                        Uri.EscapeDataString(apiKey.Trim()),
                        Uri.EscapeDataString(query.Trim()));

                    string json = DownloadString(url);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    List<TmdbMediaResult> results = new List<TmdbMediaResult>();

                    object rawList;
                    if (root != null && root.TryGetValue("results", out rawList))
                    {
                        object[] arr = rawList as object[];
                        if (arr != null)
                        {
                            foreach (object obj in arr)
                            {
                                Dictionary<string, object> item = obj as Dictionary<string, object>;
                                if (item == null) continue;
                                string poster = GetStr(item, "poster_path");
                                if (string.IsNullOrEmpty(poster)) continue;

                                string mediaType = GetStr(item, "media_type");
                                if (!string.Equals(mediaType, "movie", StringComparison.OrdinalIgnoreCase) &&
                                    !string.Equals(mediaType, "tv", StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                string title = GetStr(item, "title");
                                if (string.IsNullOrEmpty(title)) title = GetStr(item, "name");
                                string relDate = GetStr(item, "release_date");
                                if (string.IsNullOrEmpty(relDate)) relDate = GetStr(item, "first_air_date");

                                results.Add(new TmdbMediaResult
                                {
                                    Id = GetInt(item, "id"),
                                    MediaType = mediaType,
                                    Title = title,
                                    Overview = GetStr(item, "overview"),
                                    ReleaseDate = relDate,
                                    VoteAverage = GetDouble(item, "vote_average"),
                                    PosterPath = poster,
                                    BackdropPath = GetStr(item, "backdrop_path")
                                });

                                if (results.Count >= 20) break;
                            }
                        }
                    }

                    string err = results.Count == 0 ? "No results found." : string.Empty;
                    InvokeUi(delegate { callback(results, err); });
                }
                catch (WebException wex)
                {
                    string msg = "Failed to fetch from TMDB: " + wex.Message;
                    HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                    if (httpResp != null && httpResp.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        msg = "Invalid TMDB API Key (401 Unauthorized). Check your key in Settings.";
                    }
                    InvokeUi(delegate { callback(new List<TmdbMediaResult>(), msg); });
                }
                catch (Exception ex)
                {
                    string msg = "Failed to fetch from TMDB: " + ex.Message;
                    InvokeUi(delegate { callback(new List<TmdbMediaResult>(), msg); });
                }
            });
        }

        public void FetchTvDetailsAndBuildMetaAsync(string apiKey, TmdbMediaResult picked, Action<TmdbFolderMeta> callback)
        {
            TmdbFolderMeta meta = new TmdbFolderMeta
            {
                Id = picked.Id,
                MediaType = picked.MediaType,
                Title = picked.Title,
                Overview = picked.Overview,
                ReleaseDate = picked.ReleaseDate,
                VoteAverage = picked.VoteAverage,
                PosterPath = picked.PosterPath,
                BackdropPath = picked.BackdropPath
            };

            if (!meta.IsTv || string.IsNullOrWhiteSpace(apiKey))
            {
                InvokeUi(delegate { callback(meta); });
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string url = string.Format(
                        "https://api.themoviedb.org/3/tv/{0}?api_key={1}",
                        meta.Id,
                        Uri.EscapeDataString(apiKey.Trim()));
                    string json = DownloadString(url);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> details = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (details != null)
                    {
                        meta.NumberOfSeasons = GetInt(details, "number_of_seasons");
                        meta.NumberOfEpisodes = GetInt(details, "number_of_episodes");
                    }
                }
                catch
                {
                }
                InvokeUi(delegate { callback(meta); });
            });
        }

        public void GetSeasonEpisodesAsync(string apiKey, int tvId, int seasonNumber, Action<Dictionary<int, TmdbEpisodeInfo>> callback)
        {
            if (tvId <= 0 || seasonNumber <= 0)
            {
                InvokeUi(delegate { callback(new Dictionary<int, TmdbEpisodeInfo>()); });
                return;
            }

            string cacheFile = Path.Combine(_cacheDir, string.Format("season_{0}_{1}.json", tvId, seasonNumber));

            ThreadPool.QueueUserWorkItem(delegate
            {
                string json = null;
                try
                {
                    if (File.Exists(cacheFile))
                    {
                        json = File.ReadAllText(cacheFile, Encoding.UTF8);
                    }
                    else if (!string.IsNullOrWhiteSpace(apiKey))
                    {
                        string url = string.Format(
                            "https://api.themoviedb.org/3/tv/{0}/season/{1}?api_key={2}",
                            tvId,
                            seasonNumber,
                            Uri.EscapeDataString(apiKey.Trim()));
                        json = DownloadString(url);
                        if (!string.IsNullOrEmpty(json) && json.Contains("\"episodes\""))
                        {
                            File.WriteAllText(cacheFile, json, Encoding.UTF8);
                        }
                    }
                }
                catch
                {
                }

                Dictionary<int, TmdbEpisodeInfo> epMap = ParseEpisodesJson(json);
                InvokeUi(delegate { callback(epMap); });
            });
        }

        private static Dictionary<int, TmdbEpisodeInfo> ParseEpisodesJson(string json)
        {
            Dictionary<int, TmdbEpisodeInfo> epMap = new Dictionary<int, TmdbEpisodeInfo>();
            if (string.IsNullOrEmpty(json)) return epMap;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                object rawEps;
                if (root != null && root.TryGetValue("episodes", out rawEps))
                {
                    object[] arr = rawEps as object[];
                    if (arr != null)
                    {
                        foreach (object obj in arr)
                        {
                            Dictionary<string, object> ep = obj as Dictionary<string, object>;
                            if (ep == null) continue;
                            int epNum = GetInt(ep, "episode_number");
                            string epName = GetStr(ep, "name");
                            string still = GetStr(ep, "still_path");
                            if (epNum > 0 && !string.IsNullOrEmpty(epName))
                            {
                                epMap[epNum] = new TmdbEpisodeInfo
                                {
                                    EpisodeNumber = epNum,
                                    Name = epName,
                                    StillPath = still
                                };
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return epMap;
        }

        public void LoadImageAsync(string tmdbImagePath, string size, Action<BitmapSource> callback)
        {
            if (string.IsNullOrEmpty(tmdbImagePath))
            {
                InvokeUi(delegate { callback(null); });
                return;
            }

            string cleanSize = string.IsNullOrEmpty(size) ? "w500" : size;
            string key = cleanSize + "_" + tmdbImagePath;

            lock (_storeLock)
            {
                BitmapSource cachedBmp;
                if (_imageMemoryCache.TryGetValue(key, out cachedBmp))
                {
                    InvokeUi(delegate { callback(cachedBmp); });
                    return;
                }
            }

            string safeName = tmdbImagePath.TrimStart('/').Replace('/', '_');
            string cachePath = Path.Combine(_cacheDir, "img_" + cleanSize + "_" + safeName);

            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource bmp = null;
                try
                {
                    if (!File.Exists(cachePath))
                    {
                        string url = string.Format("https://image.tmdb.org/t/p/{0}{1}", cleanSize, tmdbImagePath);
                        using (WebClient wc = new WebClient())
                        {
                            byte[] data = wc.DownloadData(url);
                            if (data != null && data.Length > 0)
                            {
                                File.WriteAllBytes(cachePath, data);
                            }
                        }
                    }

                    if (File.Exists(cachePath))
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.UriSource = new Uri(cachePath, UriKind.Absolute);
                        bi.EndInit();
                        bi.Freeze();
                        bmp = bi;
                        lock (_storeLock)
                        {
                            _imageMemoryCache[key] = bmp;
                        }
                    }
                }
                catch
                {
                }

                InvokeUi(delegate { callback(bmp); });
            });
        }

        private static string DownloadString(string url)
        {
            using (WebClient wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "FluxPlayer/1.0";
                return wc.DownloadString(url);
            }
        }

        private void InvokeUi(Action action)
        {
            if (_dispatcher != null)
            {
                _dispatcher.BeginInvoke(action, DispatcherPriority.Normal);
            }
        }

        private static Dictionary<string, object> MetaToDict(TmdbFolderMeta m)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = m.Id;
            d["media_type"] = m.MediaType ?? string.Empty;
            d["title"] = m.Title ?? string.Empty;
            d["overview"] = m.Overview ?? string.Empty;
            d["release_date"] = m.ReleaseDate ?? string.Empty;
            d["vote_average"] = m.VoteAverage;
            d["poster_path"] = m.PosterPath ?? string.Empty;
            d["backdrop_path"] = m.BackdropPath ?? string.Empty;
            d["number_of_seasons"] = m.NumberOfSeasons;
            d["number_of_episodes"] = m.NumberOfEpisodes;
            return d;
        }

        private static TmdbFolderMeta MetaFromDict(Dictionary<string, object> d)
        {
            return new TmdbFolderMeta
            {
                Id = GetInt(d, "id"),
                MediaType = GetStr(d, "media_type"),
                Title = GetStr(d, "title"),
                Overview = GetStr(d, "overview"),
                ReleaseDate = GetStr(d, "release_date"),
                VoteAverage = GetDouble(d, "vote_average"),
                PosterPath = GetStr(d, "poster_path"),
                BackdropPath = GetStr(d, "backdrop_path"),
                NumberOfSeasons = GetInt(d, "number_of_seasons"),
                NumberOfEpisodes = GetInt(d, "number_of_episodes")
            };
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object val;
            if (d.TryGetValue(key, out val) && val != null) return val.ToString();
            return string.Empty;
        }

        private static int GetInt(Dictionary<string, object> d, string key)
        {
            object val;
            if (!d.TryGetValue(key, out val) || val == null) return 0;
            int res;
            if (val is int) return (int)val;
            if (int.TryParse(val.ToString(), out res)) return res;
            return 0;
        }

        private static double GetDouble(Dictionary<string, object> d, string key)
        {
            object val;
            if (!d.TryGetValue(key, out val) || val == null) return 0.0;
            double res;
            if (val is double) return (double)val;
            if (val is decimal) return (double)(decimal)val;
            if (val is int) return (int)val;
            if (double.TryParse(val.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out res)) return res;
            return 0.0;
        }
    }
}
