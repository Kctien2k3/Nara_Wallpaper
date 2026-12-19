using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KMO_LiveWallpaper
{
    public class WallpaperConfig
    {
        public string VideoPath { get; set; } = string.Empty;
        public int StretchMode { get; set; } = 1; // 0: Lấp đầy, 1: Vừa khít (Mặc định Nara Wallpaper), 2: Kéo giãn
        public double ZoomScale { get; set; } = 1.0;
        public double OffsetX { get; set; } = 0.0;
        public double OffsetY { get; set; } = 83.0; // Mặc định Nara Wallpaper: 83
        public double ContrastValue { get; set; } = 1.01; // Mặc định Nara Wallpaper: 101%
        public double SaturationValue { get; set; } = 1.25; // Mặc định Nara Wallpaper: 125%
        public int FpsMode { get; set; } = 1; // 0: 30 FPS, 1: 60 FPS, 2: 120 FPS
        public bool DayNightEnabled { get; set; } = true; // Mặc định BẬT lịch Ngày & Đêm (06:00 / 18:00)
        public int DayStartHour { get; set; } = 6;
        public int DayStartMinute { get; set; } = 0;
        public int NightStartHour { get; set; } = 18;
        public int NightStartMinute { get; set; } = 0;
        public string DayVideoPath { get; set; } = string.Empty;
        public string NightVideoPath { get; set; } = string.Empty;
        public bool LockScreenEnabled { get; set; } = true;
        public bool ScreenSaverEnabled { get; set; } = true;
        public bool SyncLockScreenSettings { get; set; } = true;
        public int LockGravityMode { get; set; } = 1;
        public double LockZoomScale { get; set; } = 1.0;
        public double LockOffsetX { get; set; } = 0.0;
        public double LockOffsetY { get; set; } = 83.0;
        public double LockContrastValue { get; set; } = 1.01;
        public double LockSaturationValue { get; set; } = 1.25;
        public bool AutoPause90Enabled { get; set; } = true;
        public bool CeilingEnabled { get; set; } = true;
        public bool IsMuted { get; set; } = true;
        public int ResolutionMode { get; set; } = 2; // 0: 1080p, 1: 2K, 2: 4K Gốc
        public bool AutoLaunchStartup { get; set; } = true;
    }

    public class WallpaperManager
    {
        private static WallpaperManager? _instance;
        public static WallpaperManager Instance => _instance ??= new WallpaperManager();

        private readonly List<WallpaperWindow> _wallpaperWindows = new();
        private readonly DispatcherTimer _monitorTimer;
        private DispatcherTimer? _pauseDebounceTimer;
        private DispatcherTimer? _eventDebounceTimer;
        private DispatcherTimer? _dayNightTimer;
        private IntPtr _hWinEventHook = IntPtr.Zero;
        private Win32.WinEventDelegate? _winEventProc;

        private WallpaperConfig _config = new();
        private bool _isScreenLocked = false;
        private bool _isSuspended = false;
        private bool _userPaused = false;
        private double _lastCoverage = 0.0;
        private double _smoothedCPU = 0.0;
        private string _currentLoadedVideoPath = string.Empty;

        // Bộ tự động cập nhật (Mở app → tự check 1 lần → tự tải & tự thay thế file .exe, 0% CPU chạy nền)
        public const string CurrentAppVersion = "2.0.10";
        public const string UpdateManifestApiUrl = "https://api.github.com/repos/Kctien2k3/Nara_Wallpaper/contents/version.json?ref=main";
        public const string UpdateManifestUrl = "https://raw.githubusercontent.com/Kctien2k3/Nara_Wallpaper/main/version.json";
        public string? AvailableUpdateVersion { get; private set; }
        public string? AvailableUpdateUrl { get; private set; }
        public string? AvailableUpdateNotes { get; private set; }
        private DateTime _lastUpdateCheckAt = DateTime.MinValue;
        private string? _attemptedAutoUpdateVersion;
        private bool _isDownloadingUpdate = false;
        public event Action<string?, string?, string?>? UpdateAvailableChanged;

        public WallpaperConfig Config => _config;
        public double LastCoverage => _lastCoverage;
        public double SmoothedCPU => _smoothedCPU;
        public bool IsUserPaused => _userPaused;

        public event Action? StateChanged;
        public event Action<int, int, TimeSpan>? VideoInfoUpdated;

        public int CurrentVideoWidth { get; private set; }
        public int CurrentVideoHeight { get; private set; }
        public TimeSpan CurrentVideoDuration { get; private set; }

        private string ConfigFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KMO_LiveWallpaper",
            "config.json"
        );

        public WallpaperManager()
        {
            LoadConfig();

            // Đăng ký sự kiện nguồn, thời gian và hiển thị của Windows
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.TimeChanged += OnSystemTimeChanged;

            // Lắng nghe sự kiện cửa sổ tức thì (60ms) như macOS: chuyển app, di chuyển, phóng to, thu nhỏ
            _winEventProc = new Win32.WinEventDelegate(OnWinEvent);
            _hWinEventHook = Win32.SetWinEventHook(
                Win32.EVENT_SYSTEM_FOREGROUND,
                Win32.EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero,
                _winEventProc,
                0,
                0,
                Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS
            );

            // Tự động kiểm tra và đăng ký khởi động cùng Windows nếu bật
            if (_config.AutoLaunchStartup)
            {
                SetAutoLaunchStartup(true);
            }

            // Timer kiểm tra tài nguyên và che phủ định kỳ (1.5 giây) làm dự phòng
            _monitorTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.5)
            };
            _monitorTimer.Tick += OnMonitorTick;
            _monitorTimer.Start();
        }

        private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (idObject != 0) return; // Chỉ xử lý OBJID_WINDOW (0)

            // Debounce 60ms mượt mà giống hệt schedulePlaybackStateUpdate(delay: 0.06) trên macOS
            _eventDebounceTimer?.Stop();
            _eventDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            _eventDebounceTimer.Tick += (s, e) =>
            {
                _eventDebounceTimer?.Stop();
                _eventDebounceTimer = null;
                UpdatePlaybackState();
            };
            _eventDebounceTimer.Start();
        }

        public static string EnsureDefaultVideoAvailable() => EnsureBundledVideoAvailable("default_light.mp4");
        public static string EnsureDefaultLightVideoAvailable() => EnsureBundledVideoAvailable("default_light.mp4");
        public static string EnsureDefaultDarkVideoAvailable() => EnsureBundledVideoAvailable("default_dark.mp4");

        private static string EnsureBundledVideoAvailable(string fileName)
        {
            try
            {
                string appDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Nara_Wallpaper");
                if (!Directory.Exists(appDataDir))
                {
                    Directory.CreateDirectory(appDataDir);
                }

                string targetPath = Path.Combine(appDataDir, fileName);

                // 1. Ưu tiên tệp nằm cùng thư mục với tệp exe (tự cập nhật nếu dung lượng khác bản cũ trong AppData)
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string localDefault = Path.Combine(baseDir, fileName);
                if (File.Exists(localDefault) && new FileInfo(localDefault).Length > 512 * 1024)
                {
                    long localLen = new FileInfo(localDefault).Length;
                    if (!File.Exists(targetPath) || new FileInfo(targetPath).Length != localLen)
                    {
                        try
                        {
                            File.Copy(localDefault, targetPath, true);
                            return targetPath;
                        }
                        catch
                        {
                            return localDefault;
                        }
                    }
                    return targetPath;
                }

                // 2. Luôn kiểm tra Embedded Resource tích hợp sẵn trong file exe.
                // Nếu dung lượng khác bản cũ trong AppData (vd: bản cũ HEVC H.265 -> bản mới H.264), tự động ghi đè!
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                using var stream = assembly.GetManifestResourceStream($"KMO_LiveWallpaper.{fileName}");
                if (stream != null)
                {
                    bool needsExtract = !File.Exists(targetPath) || new FileInfo(targetPath).Length != stream.Length;
                    if (needsExtract)
                    {
                        try
                        {
                            using var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write);
                            stream.CopyTo(fs);
                            App.Log($"[WallpaperManager] Extracted embedded {fileName} to {targetPath} ({fs.Length} bytes)");
                        }
                        catch (IOException)
                        {
                            // File cũ đang bị tiến trình phát khóa: giải nén ra tệp dự phòng để phát được ngay
                            string fallbackPath = Path.Combine(appDataDir, $"h264_{fileName}");
                            if (!File.Exists(fallbackPath) || new FileInfo(fallbackPath).Length != stream.Length)
                            {
                                stream.Position = 0;
                                using var fs = new FileStream(fallbackPath, FileMode.Create, FileAccess.Write);
                                stream.CopyTo(fs);
                                App.Log($"[WallpaperManager] Extracted embedded {fileName} to fallback {fallbackPath} ({fs.Length} bytes)");
                            }
                            return fallbackPath;
                        }
                    }
                    return targetPath;
                }

                // 3. Dự phòng: đã có sẵn trong AppData và có dung lượng hợp lệ (> 500KB)
                if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 512 * 1024)
                {
                    return targetPath;
                }

                if (File.Exists(targetPath)) return targetPath;
                if (File.Exists(localDefault)) return localDefault;
            }
            catch (Exception ex)
            {
                App.Log($"[WallpaperManager] EnsureBundledVideoAvailable({fileName}) error: {ex.Message}");
            }

            return string.Empty;
        }

        // MARK: - Bộ Lập Lịch Ngày & Đêm Không Đếm (Zero-Polling One-Shot Timer)
        public bool IsCurrentlyDaytime(DateTime? nowOpt = null)
        {
            var now = nowOpt ?? DateTime.Now;
            int nowMin = now.Hour * 60 + now.Minute;
            int dayMin = _config.DayStartHour * 60 + _config.DayStartMinute;
            int nightMin = _config.NightStartHour * 60 + _config.NightStartMinute;

            if (dayMin == nightMin) return true;
            if (dayMin < nightMin)
                return nowMin >= dayMin && nowMin < nightMin;
            return nowMin >= dayMin || nowMin < nightMin;
        }

        public string ResolvedScheduledVideoPath(DateTime? nowOpt = null)
        {
            string path = IsCurrentlyDaytime(nowOpt) ? _config.DayVideoPath : _config.NightVideoPath;
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
            return IsCurrentlyDaytime(nowOpt) ? EnsureDefaultLightVideoAvailable() : EnsureDefaultDarkVideoAvailable();
        }

        public void ScheduleNextDayNightTransition()
        {
            _dayNightTimer?.Stop();
            _dayNightTimer = null;
            if (!_config.DayNightEnabled) return;

            var now = DateTime.Now;
            DateTime NextOccur(int h, int m)
            {
                var cand = new DateTime(now.Year, now.Month, now.Day, h, m, 0);
                return cand <= now ? cand.AddDays(1) : cand;
            }

            var nextDay = NextOccur(_config.DayStartHour, _config.DayStartMinute);
            var nextNight = NextOccur(_config.NightStartHour, _config.NightStartMinute);
            var nextTransition = nextDay < nextNight ? nextDay : nextNight;
            var delay = nextTransition - now;
            if (delay < TimeSpan.FromSeconds(1)) delay = TimeSpan.FromSeconds(1);

            _dayNightTimer = new DispatcherTimer { Interval = delay };
            _dayNightTimer.Tick += (s, e) =>
            {
                _dayNightTimer?.Stop();
                _dayNightTimer = null;
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            };
            _dayNightTimer.Start();
            App.Log($"[DayNight] Scheduled next one-shot transition at {nextTransition:HH:mm:ss} (in {delay.TotalMinutes:F1} min)");
        }

        public void ApplyDayNightVideoIfNeeded()
        {
            if (!_config.DayNightEnabled) return;
            string target = ResolvedScheduledVideoPath();
            if (!string.IsNullOrEmpty(target) && File.Exists(target) &&
                !string.Equals(_currentLoadedVideoPath, target, StringComparison.OrdinalIgnoreCase))
            {
                _currentLoadedVideoPath = target;
                foreach (var win in _wallpaperWindows)
                {
                    win.LoadVideo(target);
                }
                StateChanged?.Invoke();
            }
        }

        public void SetDayNightEnabled(bool enabled)
        {
            _config.DayNightEnabled = enabled;
            SaveConfig();
            if (enabled)
            {
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            }
            else
            {
                _dayNightTimer?.Stop();
                _dayNightTimer = null;
                if (!string.IsNullOrEmpty(_config.VideoPath) && File.Exists(_config.VideoPath) &&
                    !string.Equals(_currentLoadedVideoPath, _config.VideoPath, StringComparison.OrdinalIgnoreCase))
                {
                    _currentLoadedVideoPath = _config.VideoPath;
                    foreach (var win in _wallpaperWindows) win.LoadVideo(_config.VideoPath);
                }
            }
            StateChanged?.Invoke();
        }

        public void SetDayNightTimes(int dayH, int dayM, int nightH, int nightM)
        {
            _config.DayStartHour = Math.Clamp(dayH, 0, 23);
            _config.DayStartMinute = Math.Clamp(dayM, 0, 59);
            _config.NightStartHour = Math.Clamp(nightH, 0, 23);
            _config.NightStartMinute = Math.Clamp(nightM, 0, 59);
            SaveConfig();
            if (_config.DayNightEnabled)
            {
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            }
            StateChanged?.Invoke();
        }

        public void SetDayVideoPath(string path)
        {
            _config.DayVideoPath = path;
            SaveConfig();
            if (_config.DayNightEnabled)
            {
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            }
            StateChanged?.Invoke();
        }

        public void SetNightVideoPath(string path)
        {
            _config.NightVideoPath = path;
            SaveConfig();
            if (_config.DayNightEnabled)
            {
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            }
            StateChanged?.Invoke();
        }

        private void OnSystemTimeChanged(object? sender, EventArgs e)
        {
            if (_config.DayNightEnabled)
            {
                ApplyDayNightVideoIfNeeded();
                ScheduleNextDayNightTransition();
            }
        }

        // MARK: - Bộ Tự Động Kiểm Tra Cập Nhật Từ GitHub (Zero-Polling)
        public async System.Threading.Tasks.Task CheckForUpdatesAsync(bool userInitiated)
        {
            if (!userInitiated && (DateTime.Now - _lastUpdateCheckAt).TotalMinutes < 5)
            {
                return;
            }
            _lastUpdateCheckAt = DateTime.Now;

            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd($"Nara-Wallpaper-Win/{CurrentAppVersion}");
                string jsonStr;
                try
                {
                    using var apiReq = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, UpdateManifestApiUrl);
                    apiReq.Headers.Accept.ParseAdd("application/vnd.github.raw");
                    using var apiResp = await http.SendAsync(apiReq);
                    apiResp.EnsureSuccessStatusCode();
                    jsonStr = await apiResp.Content.ReadAsStringAsync();
                }
                catch (Exception apiEx)
                {
                    App.Log($"[AutoUpdater] api.github.com failed ({apiEx.Message}); trying raw.githubusercontent.com...");
                    jsonStr = await http.GetStringAsync(UpdateManifestUrl);
                }
                using var doc = JsonDocument.Parse(jsonStr);
                var root = doc.RootElement;

                string latestVer = root.TryGetProperty("version", out var vProp) ? (vProp.GetString() ?? "") : "";
                string exeUrl = root.TryGetProperty("win_exe_url", out var eProp) ? (eProp.GetString() ?? "") : "";
                string zipUrl = root.TryGetProperty("win_zip_url", out var uProp)
                    ? (uProp.GetString() ?? "https://github.com/Kctien2k3/Nara_Wallpaper/archive/refs/heads/main.zip")
                    : "https://github.com/Kctien2k3/Nara_Wallpaper/archive/refs/heads/main.zip";
                string winUrl = !string.IsNullOrEmpty(exeUrl) ? exeUrl : zipUrl;
                string notes = root.TryGetProperty("notes", out var nProp) ? (nProp.GetString() ?? "") : "";

                if (Version.TryParse(latestVer, out var remoteV) && Version.TryParse(CurrentAppVersion, out var localV) && remoteV > localV)
                {
                    AvailableUpdateVersion = latestVer;
                    AvailableUpdateUrl = winUrl;
                    AvailableUpdateNotes = notes;
                    UpdateAvailableChanged?.Invoke(latestVer, winUrl, notes);

                    // Tự động tải & tự thay thế nếu có link file .exe trực tiếp (mỗi phiên bản chỉ tự thử 1 lần)
                    if (!userInitiated && !_isDownloadingUpdate && _attemptedAutoUpdateVersion != latestVer &&
                        !string.IsNullOrEmpty(exeUrl) && exeUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        _attemptedAutoUpdateVersion = latestVer;
                        _ = DownloadAndApplyExeUpdateAsync(exeUrl, latestVer);
                    }
                    else if (userInitiated)
                    {
                        string msg = $"Đã có phiên bản mới Nara Wallpaper v{latestVer}!\n";
                        if (!string.IsNullOrEmpty(notes)) msg += $"\nCó gì mới:\n{notes}\n";
                        msg += "\nBạn có muốn mở trang tải gói cập nhật ngay bây giờ không?";
                        var res = System.Windows.MessageBox.Show(
                            msg,
                            "Cập nhật mới — Nara Wallpaper",
                            System.Windows.MessageBoxButton.YesNo,
                            System.Windows.MessageBoxImage.Information);
                        if (res == System.Windows.MessageBoxResult.Yes)
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo { FileName = winUrl, UseShellExecute = true });
                            }
                            catch { }
                        }
                    }
                }
                else
                {
                    AvailableUpdateVersion = null;
                    UpdateAvailableChanged?.Invoke(null, null, null);
                    if (userInitiated)
                    {
                        System.Windows.MessageBox.Show(
                            $"Nara Wallpaper (v{CurrentAppVersion}) đã là phiên bản mới nhất hiện tại!",
                            "Không có bản cập nhật mới",
                            System.Windows.MessageBoxButton.OK,
                            System.Windows.MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                App.Log($"[AutoUpdater] Check failed: {ex.Message}");
                if (userInitiated)
                {
                    System.Windows.MessageBox.Show(
                        "Không thể kết nối đến máy chủ GitHub để kiểm tra cập nhật. Vui lòng thử lại sau.",
                        "Lỗi kiểm tra cập nhật",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Warning);
                }
            }
        }

        private async System.Threading.Tasks.Task DownloadAndApplyExeUpdateAsync(string exeUrl, string version)
        {
            _isDownloadingUpdate = true;
            try
            {
                string currentExe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";
                if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe)) return;

                string tempExe = Path.Combine(Path.GetTempPath(), $"Nara_Wallpaper_Update_{version}.exe");
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(3) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd($"Nara-Wallpaper-Win/{CurrentAppVersion}");
                byte[] bytes = await http.GetByteArrayAsync(exeUrl);

                // Xác thực file .exe hợp lệ (> 1 MB, không phải trang HTML lỗi)
                if (bytes.Length < 1024 * 1024)
                {
                    App.Log($"[AutoUpdater] Downloaded file too small ({bytes.Length} bytes), skipping auto-replace.");
                    return;
                }

                await File.WriteAllBytesAsync(tempExe, bytes);
                string dir = Path.GetDirectoryName(currentExe) ?? "";
                string scrPath = Path.Combine(dir, "Nara_Wallpaper.scr");
                string helperCmd = Path.Combine(Path.GetTempPath(), "nara_wall_update.cmd");
                int pid = Process.GetCurrentProcess().Id;

                string script =
                    "@echo off\r\n" +
                    $"timeout /t 2 /nobreak >nul\r\n" +
                    $"taskkill /F /PID {pid} >nul 2>nul\r\n" +
                    $"copy /Y \"{tempExe}\" \"{currentExe}\" >nul\r\n" +
                    $"if exist \"{scrPath}\" copy /Y \"{tempExe}\" \"{scrPath}\" >nul\r\n" +
                    $"start \"\" \"{currentExe}\" --background\r\n" +
                    $"del /F /Q \"{tempExe}\" >nul 2>nul\r\n" +
                    "del /F /Q \"%~f0\" >nul 2>nul\r\n";
                await File.WriteAllTextAsync(helperCmd, script, System.Text.Encoding.ASCII);

                App.Log($"[AutoUpdater] Launching silent self-update to v{version}...");
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/C \"{helperCmd}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });

                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    (System.Windows.Application.Current as App)?.ExitApplication();
                });
            }
            catch (Exception ex)
            {
                App.Log($"[AutoUpdater] Auto-update download/apply failed: {ex.Message}");
            }
            finally
            {
                _isDownloadingUpdate = false;
            }
        }

        public void InitializeDisplays()
        {
            CloseAllDisplays();

            if (string.IsNullOrEmpty(_config.VideoPath) || !File.Exists(_config.VideoPath))
            {
                string defaultVid = EnsureDefaultVideoAvailable();
                if (!string.IsNullOrEmpty(defaultVid))
                {
                    _config.VideoPath = defaultVid;
                    SaveConfig();
                }
                else
                {
                    App.Log("[WallpaperManager] No video configured and no default video found. Skipping wallpaper window creation.");
                    return;
                }
            }

            string initialVideo = _config.DayNightEnabled ? ResolvedScheduledVideoPath() : _config.VideoPath;
            if (string.IsNullOrEmpty(initialVideo) || !File.Exists(initialVideo))
            {
                initialVideo = _config.VideoPath;
            }
            _currentLoadedVideoPath = initialVideo;

            foreach (var screen in Screen.AllScreens)
            {
                var win = new WallpaperWindow(screen);
                win.SetMuted(_config.IsMuted);
                win.SetFpsMode(_config.FpsMode);
                win.SetStretchMode(_config.StretchMode);
                win.SetResolutionMode(_config.ResolutionMode);
                win.SetColorControls(_config.ContrastValue, _config.SaturationValue);
                win.ApplyTransform(_config.ZoomScale, _config.OffsetX, _config.OffsetY);
                win.VideoOpened += (w, h, dur) =>
                {
                    CurrentVideoWidth = w;
                    CurrentVideoHeight = h;
                    CurrentVideoDuration = dur;
                    VideoInfoUpdated?.Invoke(w, h, dur);
                };
                win.Show();
                win.LoadVideo(initialVideo);
                _wallpaperWindows.Add(win);
            }

            // Đăng ký tệp Screen Saver .scr & Lên lịch Ngày/Đêm không đếm
            LockScreenManager.RegisterScreenSaverExecutable();
            ScheduleNextDayNightTransition();

            UpdatePlaybackState();
        }

        public void LoadVideo(string filePath)
        {
            _config.VideoPath = filePath;
            SaveConfig();
            InitializeDisplays();
        }

        public void SetResolutionMode(int mode)
        {
            _config.ResolutionMode = Math.Max(0, Math.Min(2, mode));
            SaveConfig();
            foreach (var win in _wallpaperWindows)
            {
                win.SetResolutionMode(_config.ResolutionMode);
            }
            StateChanged?.Invoke();
        }

        public void TogglePlayPause()
        {
            _userPaused = !_userPaused;
            UpdatePlaybackState();
        }

        public void SetAutoPause90(bool enabled)
        {
            _config.AutoPause90Enabled = enabled;
            SaveConfig();
            UpdatePlaybackState();
        }

        public void SetCeilingEnabled(bool enabled)
        {
            _config.CeilingEnabled = enabled;
            SaveConfig();
            UpdatePlaybackState();
        }

        public void SetMuted(bool muted)
        {
            _config.IsMuted = muted;
            SaveConfig();
            foreach (var win in _wallpaperWindows)
            {
                win.SetMuted(muted);
            }
        }

        public void SetFpsMode(int mode)
        {
            _config.FpsMode = Math.Max(0, Math.Min(2, mode));
            SaveConfig();
            foreach (var win in _wallpaperWindows)
            {
                win.SetFpsMode(_config.FpsMode);
            }
            StateChanged?.Invoke();
        }

        public void SetColorControls(double contrast, double saturation)
        {
            _config.ContrastValue = Math.Max(0.80, Math.Min(1.30, contrast));
            _config.SaturationValue = Math.Max(0.50, Math.Min(1.50, saturation));

            if (_config.SyncLockScreenSettings)
            {
                _config.LockContrastValue = _config.ContrastValue;
                _config.LockSaturationValue = _config.SaturationValue;
            }

            SaveConfig();

            foreach (var win in _wallpaperWindows)
            {
                win.SetColorControls(_config.ContrastValue, _config.SaturationValue);
            }
            StateChanged?.Invoke();
        }

        public void SetLockScreenColorControls(double contrast, double saturation)
        {
            _config.LockContrastValue = Math.Max(0.80, Math.Min(1.30, contrast));
            _config.LockSaturationValue = Math.Max(0.50, Math.Min(1.50, saturation));
            SaveConfig();
            StateChanged?.Invoke();
        }

        public void SetDisplayTransform(int stretchMode, double zoom, double offsetX, double offsetY)
        {
            _config.StretchMode = stretchMode;
            _config.ZoomScale = zoom;
            _config.OffsetX = offsetX;
            _config.OffsetY = offsetY;

            if (_config.SyncLockScreenSettings)
            {
                _config.LockGravityMode = stretchMode;
                _config.LockZoomScale = zoom;
                _config.LockOffsetX = offsetX;
                _config.LockOffsetY = offsetY;
            }

            SaveConfig();

            foreach (var win in _wallpaperWindows)
            {
                win.SetStretchMode(stretchMode);
                win.ApplyTransform(zoom, offsetX, offsetY);
            }
        }

                public void CaptureLockScreenSnapshot()
        {
            try
            {
                if (_wallpaperWindows.Count == 0) return;
                var primaryWin = _wallpaperWindows[0];
                primaryWin.Dispatcher.Invoke(() =>
                {
                    int w = (int)primaryWin.Width;
                    int h = (int)primaryWin.Height;
                    if (w <= 0 || h <= 0) return;

                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(primaryWin);

                    string dir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "KMO_LiveWallpaper");
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                    string path = Path.Combine(dir, "lockscreen_wallpaper.jpg");
                    using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                    var encoder = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 95 };
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    encoder.Save(fs);
                    App.Log($"[WallpaperManager] Lock screen snapshot saved: {path} ({w}x{h})");
                });
            }
            catch (Exception ex)
            {
                App.Log($"[WallpaperManager] CaptureLockScreenSnapshot error: {ex.Message}");
            }
        }

        public void SetLockScreenTransform(int stretchMode, double zoom, double offsetX, double offsetY)
        {
            _config.LockGravityMode = stretchMode;
            _config.LockZoomScale = zoom;
            _config.LockOffsetX = offsetX;
            _config.LockOffsetY = offsetY;
            SaveConfig();
            StateChanged?.Invoke();
        }

        public void SetLockScreenEnabled(bool enabled)
        {
            _config.LockScreenEnabled = enabled;
            SaveConfig();
            if (enabled)
            {
                LockScreenManager.Instance.ApplyLockScreenWallpaper();
            }
            StateChanged?.Invoke();
        }

        public void SetScreenSaverEnabled(bool enabled)
        {
            _config.ScreenSaverEnabled = enabled;
            SaveConfig();
            StateChanged?.Invoke();
        }

        public void SetSyncLockScreenSettings(bool enabled)
        {
            _config.SyncLockScreenSettings = enabled;
            if (enabled)
            {
                _config.LockGravityMode = _config.StretchMode;
                _config.LockZoomScale = _config.ZoomScale;
                _config.LockOffsetX = _config.OffsetX;
                _config.LockOffsetY = _config.OffsetY;
                _config.LockContrastValue = _config.ContrastValue;
                _config.LockSaturationValue = _config.SaturationValue;
            }
            SaveConfig();
            StateChanged?.Invoke();
        }

        public void UpdatePlaybackState()
        {
            if (_isScreenLocked || _isSuspended || _userPaused)
            {
                _pauseDebounceTimer?.Stop();
                PauseAll();
                StateChanged?.Invoke();
                return;
            }

            bool proApp = ScreenCoverageMonitor.IsProEditorOrHeavyAppActive();
            double cov = proApp ? 100.0 : ScreenCoverageMonitor.CalculateScreenCoveragePercent(Screen.PrimaryScreen ?? Screen.AllScreens[0]);
            _lastCoverage = cov;

            bool shouldPause = proApp || (_config.AutoPause90Enabled && cov >= 90.0);
            App.Log($"[PlaybackState] Cov={cov:F1}%, ProApp={proApp}, ShouldPause={shouldPause}, AnyPlaying={IsAnyPlaying()}");

            if (!shouldPause)
            {
                // Khi về Desktop: Phát lại tức thì (0ms)
                _pauseDebounceTimer?.Stop();
                _pauseDebounceTimer = null;
                PlayAll();
            }
            else
            {
                // Khi che > 90%: Chờ mượt 0.45s cho cửa sổ Windows trượt xong rồi mới ngắt
                if (_pauseDebounceTimer == null && IsAnyPlaying())
                {
                    _pauseDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
                    _pauseDebounceTimer.Tick += (s, e) =>
                    {
                        _pauseDebounceTimer.Stop();
                        _pauseDebounceTimer = null;
                        PauseAll();
                        CompactMemoryIfNeeded();
                        StateChanged?.Invoke();
                    };
                    _pauseDebounceTimer.Start();
                }
            }

            StateChanged?.Invoke();
        }

        private void OnMonitorTick(object? sender, EventArgs e)
        {
            try
            {
                App.Log("[Tick] OnMonitorTick starting...");
                UpdatePlaybackState();
                CheckResourceCeiling();
                App.Log("[Tick] OnMonitorTick completed.");
            }
            catch (Exception ex)
            {
                App.Log($"[Tick ERROR] {ex}");
            }
        }

        private void CheckResourceCeiling()
        {
            try
            {
                using var proc = Process.GetCurrentProcess();
                proc.Refresh();

                double ramMB = proc.WorkingSet64 / (1024.0 * 1024.0);

                // Nếu RAM vượt ngưỡng an toàn 75MB, tự động thu gọn bộ nhớ đệm để giữ vững trần 80MB
                if (_config.CeilingEnabled && ramMB > 75.0)
                {
                    CompactMemoryIfNeeded();
                }
            }
            catch { }
        }

        public void CompactMemoryIfNeeded()
        {
            GC.Collect(2, GCCollectionMode.Forced, true);
            GC.WaitForPendingFinalizers();
            try
            {
                Win32.EmptyWorkingSet(Process.GetCurrentProcess().Handle);
            }
            catch { }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                _isScreenLocked = true;
                PauseAll();
                CompactMemoryIfNeeded();
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                _isScreenLocked = false;
                if (_config.DayNightEnabled)
                {
                    ApplyDayNightVideoIfNeeded();
                    ScheduleNextDayNightTransition();
                }
                UpdatePlaybackState();
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                _isSuspended = true;
                PauseAll();
                CompactMemoryIfNeeded();
            }
            else if (e.Mode == PowerModes.Resume)
            {
                _isSuspended = false;
                if (_config.DayNightEnabled)
                {
                    ApplyDayNightVideoIfNeeded();
                    ScheduleNextDayNightTransition();
                }
                UpdatePlaybackState();
            }
        }

        private void OnDisplaySettingsChanged(object? sender, EventArgs e)
        {
            // Tự động nhận diện thay đổi khi cắm/rút HDMI hoặc chiếu TV (Mirroring/Extended)
            var screens = Screen.AllScreens;
            if (_wallpaperWindows.Count == screens.Length)
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    _wallpaperWindows[i].AutoFitScreen(screens[i]);
                }
            }
            else
            {
                InitializeDisplays();
            }
        }

        private void PlayAll()
        {
            foreach (var win in _wallpaperWindows)
            {
                win.PlayVideo();
            }
        }

        private void PauseAll()
        {
            foreach (var win in _wallpaperWindows)
            {
                win.PauseVideo();
            }
        }

        private bool IsAnyPlaying()
        {
            foreach (var win in _wallpaperWindows)
            {
                if (win.IsPlaying) return true;
            }
            return false;
        }

        private void CloseAllDisplays()
        {
            foreach (var win in _wallpaperWindows)
            {
                win.Close();
            }
            _wallpaperWindows.Clear();
        }

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    string json = File.ReadAllText(ConfigFilePath);
                    _config = JsonSerializer.Deserialize<WallpaperConfig>(json) ?? new WallpaperConfig();
                }
            }
            catch { }

            // Tự động gắn bộ đôi video Ngày (Light) & Đêm (Dark) mặc định khi mới cài
            bool configChanged = false;
            if (string.IsNullOrEmpty(_config.DayVideoPath) || !File.Exists(_config.DayVideoPath))
            {
                string lightVid = EnsureDefaultLightVideoAvailable();
                if (!string.IsNullOrEmpty(lightVid)) { _config.DayVideoPath = lightVid; configChanged = true; }
            }
            if (string.IsNullOrEmpty(_config.NightVideoPath) || !File.Exists(_config.NightVideoPath))
            {
                string darkVid = EnsureDefaultDarkVideoAvailable();
                if (!string.IsNullOrEmpty(darkVid)) { _config.NightVideoPath = darkVid; configChanged = true; }
            }
            if (string.IsNullOrEmpty(_config.VideoPath) || !File.Exists(_config.VideoPath))
            {
                string defaultVid = EnsureDefaultLightVideoAvailable();
                if (!string.IsNullOrEmpty(defaultVid))
                {
                    _config.VideoPath = defaultVid;
                    configChanged = true;
                    App.Log($"[WallpaperManager] Loaded default fallback wallpaper: {defaultVid}");
                }
            }
            if (configChanged) SaveConfig();
        }

        public void SaveConfig()
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigFilePath)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigFilePath, json);
            }
            catch { }
        }

        public bool IsAutoLaunchStartupEnabled()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
                if (key?.GetValue("KMO_LiveWallpaper") != null) return true;

                string startupShortcut = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "KMO Live Wallpaper.lnk");
                return File.Exists(startupShortcut);
            }
            catch
            {
                return _config.AutoLaunchStartup;
            }
        }

        public void SetAutoLaunchStartup(bool enable)
        {
            try
            {
                _config.AutoLaunchStartup = enable;
                SaveConfig();

                string installedExe = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KMO_LiveWallpaper", "KMO_LiveWallpaper.exe");
                string exePath = File.Exists(installedExe) ? installedExe : (Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "");

                // 1. Ghi Registry Run
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
                if (key != null)
                {
                    if (enable)
                    {
                        if (!string.IsNullOrEmpty(exePath))
                        {
                            key.SetValue("KMO_LiveWallpaper", $"\"{exePath}\" --background");
                        }
                    }
                    else
                    {
                        key.DeleteValue("KMO_LiveWallpaper", false);
                    }
                }

                // 2. Đồng bộ phím tắt trong thư mục Startup
                string startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string shortcutPath = Path.Combine(startupFolder, "KMO Live Wallpaper.lnk");
                if (enable)
                {
                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    {
                        CreateStartupShortcut(shortcutPath, exePath);
                    }
                }
                else
                {
                    if (File.Exists(shortcutPath))
                    {
                        File.Delete(shortcutPath);
                    }
                }
            }
            catch (Exception ex)
            {
                App.Log($"[SetAutoLaunchStartup ERROR] {ex.Message}");
            }
        }

        private static void CreateStartupShortcut(string shortcutPath, string targetExe)
        {
            try
            {
                Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType)!;
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetExe;
                shortcut.Arguments = "--background";
                shortcut.WorkingDirectory = Path.GetDirectoryName(targetExe);
                shortcut.Description = "KMO Live Wallpaper";
                shortcut.Save();
            }
            catch { }
        }

        public static (TimeSpan Duration, int Width, int Height) GetVideoMetadata(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                    return (TimeSpan.Zero, 0, 0);

                var shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType != null)
                {
                    dynamic shell = Activator.CreateInstance(shellType)!;
                    string dir = Path.GetDirectoryName(filePath) ?? "";
                    string file = Path.GetFileName(filePath);
                    var folder = shell.Namespace(dir);
                    if (folder == null) return (TimeSpan.Zero, 0, 0);
                    var folderItem = folder.ParseName(file);

                    if (folderItem != null)
                    {
                        TimeSpan duration = TimeSpan.Zero;
                        int width = 0, height = 0;

                        for (int i = 0; i < 320; i++)
                        {
                            string header = folder.GetDetailsOf(null, i) ?? "";
                            if ((header.IndexOf("length", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 header.IndexOf("duration", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 header.IndexOf("thời lượng", StringComparison.OrdinalIgnoreCase) >= 0) && duration == TimeSpan.Zero)
                            {
                                string val = folder.GetDetailsOf(folderItem, i) ?? "";
                                if (TimeSpan.TryParse(val, out var ts))
                                {
                                    duration = ts;
                                }
                            }

                            if ((header.IndexOf("width", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 header.IndexOf("chiều rộng", StringComparison.OrdinalIgnoreCase) >= 0) && width == 0)
                            {
                                string val = folder.GetDetailsOf(folderItem, i) ?? "";
                                val = System.Text.RegularExpressions.Regex.Replace(val, @"[^\d]", "");
                                if (int.TryParse(val, out var w)) width = w;
                            }

                            if ((header.IndexOf("height", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 header.IndexOf("chiều cao", StringComparison.OrdinalIgnoreCase) >= 0) && height == 0)
                            {
                                string val = folder.GetDetailsOf(folderItem, i) ?? "";
                                val = System.Text.RegularExpressions.Regex.Replace(val, @"[^\d]", "");
                                if (int.TryParse(val, out var h)) height = h;
                            }

                            if (duration != TimeSpan.Zero && width > 0 && height > 0)
                                break;
                        }

                        return (duration, width, height);
                    }
                }
            }
            catch (Exception ex)
            {
                App.Log($"[WallpaperManager] GetVideoMetadata error: {ex.Message}");
            }

            return (TimeSpan.Zero, 0, 0);
        }

        public void Shutdown()
        {
            if (_hWinEventHook != IntPtr.Zero)
            {
                Win32.UnhookWinEvent(_hWinEventHook);
                _hWinEventHook = IntPtr.Zero;
            }
            _eventDebounceTimer?.Stop();
            _monitorTimer.Stop();
            _pauseDebounceTimer?.Stop();
            _dayNightTimer?.Stop();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.TimeChanged -= OnSystemTimeChanged;
            CloseAllDisplays();
        }
    }
}
