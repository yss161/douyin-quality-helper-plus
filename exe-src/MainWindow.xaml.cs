using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace DouyinQualityHelper
{
    /// <summary>
    /// UI controller. The visual tree is loaded from embedded XAML at runtime,
    /// so this class does not depend on MSBuild-generated InitializeComponent.
    /// </summary>
    public sealed class MainWindow
    {
        Window _win;
        TextBlock StatusIcon, StatusText, StatusDetail, RunBadge, ToolVersionText;
        TextBlock VersionValue, PreloadValue, AsarValue, BackupValue;
        TextBox PathBox, LogBox;
        TextBlock FootText;
        TextBlock KillTitle, KillDetail;
        TextBlock ScriptValue, ScriptPathValue;
        RadioButton ModeBoth, ModeQuality, ModeScript;
        Button BtnBrowse, BtnAutoLocate, BtnInstall, BtnRestore, BtnCheck, BtnRefresh, BtnKill;
        Button BtnUploadScript, BtnResetScript;
        // 更新检测相关的控件
        Border UpdateBanner;
        TextBlock UpdateTitle, UpdateDesc, UpdateDetail;
        Button BtnCheckUpdate, BtnGoDownload, BtnDismissUpdate;
        // 抖音自动更新
        TextBlock AutoUpdateDetail, AutoUpdateWarnDetail;
        Border AutoUpdateWarn;
        Button BtnAutoUpdate;

        UpdateInfo _updateInfo;
        bool _updateChecking;

        string _installRoot;
        string _hintDir;
        string _elevatedAction;
        string _elevatedRoot;
        bool _isElevatedLaunch;
        VersionInfo _versionInfo;
        bool _busy;
        ScrollViewer _rootScroll;
        System.Windows.Threading.DispatcherTimer _watch;

        public void Bind(Window win)
        {
            _win = win;
            StatusIcon = win.FindName("StatusIcon") as TextBlock;
            StatusText = win.FindName("StatusText") as TextBlock;
            StatusDetail = win.FindName("StatusDetail") as TextBlock;
            RunBadge = win.FindName("RunBadge") as TextBlock;
            ToolVersionText = win.FindName("ToolVersionText") as TextBlock;
            VersionValue = win.FindName("VersionValue") as TextBlock;
            PreloadValue = win.FindName("PreloadValue") as TextBlock;
            AsarValue = win.FindName("AsarValue") as TextBlock;
            BackupValue = win.FindName("BackupValue") as TextBlock;
            PathBox = win.FindName("PathBox") as TextBox;
            LogBox = win.FindName("LogBox") as TextBox;
            FootText = win.FindName("FootText") as TextBlock;
            BtnBrowse = win.FindName("BtnBrowse") as Button;
            BtnAutoLocate = win.FindName("BtnAutoLocate") as Button;
            BtnInstall = win.FindName("BtnInstall") as Button;
            BtnRestore = win.FindName("BtnRestore") as Button;
            BtnCheck = win.FindName("BtnCheck") as Button;
            BtnRefresh = win.FindName("BtnRefresh") as Button;
            BtnKill = win.FindName("BtnKill") as Button;
            _rootScroll = win.FindName("RootScroll") as ScrollViewer;
            ScriptValue = win.FindName("ScriptValue") as TextBlock;
            ScriptPathValue = win.FindName("ScriptPathValue") as TextBlock;
            ModeBoth = win.FindName("ModeBoth") as RadioButton;
            ModeQuality = win.FindName("ModeQuality") as RadioButton;
            ModeScript = win.FindName("ModeScript") as RadioButton;
            BtnUploadScript = win.FindName("BtnUploadScript") as Button;
            BtnResetScript = win.FindName("BtnResetScript") as Button;
            KillTitle = win.FindName("KillTitle") as TextBlock;
            KillDetail = win.FindName("KillDetail") as TextBlock;

            UpdateBanner = win.FindName("UpdateBanner") as Border;
            UpdateTitle = win.FindName("UpdateTitle") as TextBlock;
            UpdateDesc = win.FindName("UpdateDesc") as TextBlock;
            UpdateDetail = win.FindName("UpdateDetail") as TextBlock;
            BtnCheckUpdate = win.FindName("BtnCheckUpdate") as Button;
            BtnGoDownload = win.FindName("BtnGoDownload") as Button;
            BtnDismissUpdate = win.FindName("BtnDismissUpdate") as Button;

            AutoUpdateDetail = win.FindName("AutoUpdateDetail") as TextBlock;
            AutoUpdateWarn = win.FindName("AutoUpdateWarn") as Border;
            AutoUpdateWarnDetail = win.FindName("AutoUpdateWarnDetail") as TextBlock;
            BtnAutoUpdate = win.FindName("BtnAutoUpdate") as Button;

            if (StatusIcon == null || BtnInstall == null || LogBox == null)
                throw new InvalidOperationException("gui xaml missing named controls");

            BtnBrowse.Click += (s, e) => InvokeBrowse();
            if (BtnAutoLocate != null) BtnAutoLocate.Click += (s, e) => InvokeAutoLocate();
            BtnInstall.Click += (s, e) => InvokeInstall();
            BtnRestore.Click += (s, e) => InvokeRestore();
            BtnCheck.Click += (s, e) => InvokeCheck();
            BtnKill.Click += (s, e) => { KillDouyinProcesses(true, true); };
            BtnUploadScript.Click += (s, e) => UploadScript();
            BtnResetScript.Click += (s, e) => ResetScript();
            ModeBoth.Checked += (s, e) => { Config.SaveInjectMode(InjectMode.Both); WriteLog("注入方式：最高画质 + 抖音优化脚本"); };
            ModeQuality.Checked += (s, e) => { Config.SaveInjectMode(InjectMode.QualityOnly); WriteLog("注入方式：只装最高画质"); };
            ModeScript.Checked += (s, e) => { Config.SaveInjectMode(InjectMode.ScriptOnly); WriteLog("注入方式：只装抖音优化脚本"); };
            BtnRefresh.Click += (s, e) =>
            {
                LogBox.Clear();
                WriteLog("状态已刷新。");
                UpdateVersionInfo(_installRoot);
                UpdateView();
            };

            ApplyIconFont(win);

            // 更新检测
            if (BtnCheckUpdate != null)
                BtnCheckUpdate.Click += (s, e) => { CheckUpdate(true); };
            if (BtnGoDownload != null)
                BtnGoDownload.Click += (s, e) => { OpenReleasePage(); };
            if (BtnAutoUpdate != null)
                BtnAutoUpdate.Click += (s, e) => { ToggleAutoUpdate(); };
            if (BtnDismissUpdate != null)
                BtnDismissUpdate.Click += (s, e) =>
                {
                    if (UpdateBanner != null) UpdateBanner.Visibility = Visibility.Collapsed;
                };
        }

        public void OnLoadedInternal()
        {
            try
            {
                AppPaths.EnsureVersionsFile();
                string toolVer = "v" + VersionChecker.GetToolVersion();
                if (ToolVersionText != null) ToolVersionText.Text = toolVer;
                if (FootText != null) FootText.Text = "数据目录：" + AppPaths.AppDir + "  ｜  " + toolVer + "  ｜  无需 Node.js";

                WriteLog("工具已就绪。");

                // 解析提权重启时带过来的参数：--elevated-action <动作> --root <目录>
                string[] rawArgs = Environment.GetCommandLineArgs();
                for (int i = 1; i + 1 < rawArgs.Length; i++)
                {
                    if (rawArgs[i] == "--elevated-action") { _elevatedAction = rawArgs[i + 1]; i++; }
                    else if (rawArgs[i] == "--root") { _elevatedRoot = rawArgs[i + 1]; i++; }
                }
                _isElevatedLaunch = !string.IsNullOrEmpty(_elevatedAction);

                string hint = DouyinLocator.FindHintDir();
                if (hint != null)
                {
                    _hintDir = hint;
                    WriteLog("检测到抖音位置：" + hint);
                }
                else
                {
                    WriteLog("未能自动找到抖音，请点「一键获取位置」或「浏览…」手动定位。", "warn");
                }

                SetInstallRoot(null, false);

                // 优先用提权实例带来的目录，其次恢复上次选的目录，最后用自动探测结果
                string saved = Config.ReadDouyinDir();
                if (!string.IsNullOrEmpty(_elevatedRoot) &&
                    Directory.Exists(_elevatedRoot) &&
                    DouyinLocator.TestInstallRoot(_elevatedRoot))
                {
                    SetInstallRoot(_elevatedRoot, true);
                    WriteLog("已以管理员身份启动，继续处理：" + _elevatedRoot, "ok");
                }
                else if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved) &&
                    DouyinLocator.TestInstallRoot(saved))
                {
                    SetInstallRoot(saved, false);
                    WriteLog("已恢复上次的抖音位置：" + saved, "ok");
                }
                else if (!string.IsNullOrEmpty(hint))
                {
                    SetInstallRoot(hint, true);
                    WriteLog("已自动获取抖音位置：" + hint, "ok");
                }
                else
                {
                    SetStatus("?", "请先选择抖音程序", "点「一键获取位置」自动定位，或点「浏览…」手动选择 douyin.exe", "#D25F00");
                }

                // 记住上次选的注入方式
                ApplyModeToUi(Config.ReadInjectMode());

                UpdateView();
                StartWatcher();

                // 提权后的实例：窗口出来后自动继续刚才点的那一步
                if (_isElevatedLaunch)
                {
                    string act = _elevatedAction;
                    _win.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        RunElevatedAction(act);
                    }));
                }

                // 启动后自动查一次更新（静默，失败不打扰）
                CheckUpdate(false);
                WriteLog("提示：douyin.exe 通常在 <抖音安装目录>\\douyin.exe");
                // 日志框的 ScrollToEnd 会把外层 ScrollViewer 一起带下去，这里拉回顶部
                if (_rootScroll != null) _rootScroll.ScrollToTop();
            }
            catch (Exception ex)
            {
                WriteLog("启动出错：" + ex.Message, "err");
            }
        }

        void WriteLog(string msg, string level = "info")
        {
            string ts = DateTime.Now.ToString("HH:mm:ss");
            string prefix = level == "ok" ? "[ OK ]"
                : level == "warn" ? "[WARN]"
                : level == "err" ? "[FAIL]"
                : "[INFO]";
            LogBox.AppendText("[" + ts + "] " + prefix + " " + msg + Environment.NewLine);
            LogBox.ScrollToEnd();
        }

        void SetStatus(string icon, string text, string detail, string color)
        {
            StatusIcon.Text = icon;
            StatusText.Text = text;
            try { StatusText.Foreground = (SolidColorBrush)new BrushConverter().ConvertFromString(color); }
            catch { StatusText.Foreground = Brushes.Black; }
            StatusDetail.Text = detail ?? "";
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            _win.Cursor = busy ? System.Windows.Input.Cursors.Wait : System.Windows.Input.Cursors.Arrow;
            BtnInstall.IsEnabled = !busy;
            BtnRestore.IsEnabled = !busy;
            BtnCheck.IsEnabled = !busy;
            BtnRefresh.IsEnabled = !busy;
            BtnBrowse.IsEnabled = !busy;
            if (BtnAutoLocate != null) BtnAutoLocate.IsEnabled = !busy;
            if (BtnKill != null) BtnKill.IsEnabled = !busy;
        }

        /// <summary>
        /// 定时看抖音还在不在，让徽标和"结束抖音进程"这条横幅自动跟上
        /// —— 用户在托盘里退出了抖音，界面不用再点刷新。
        /// </summary>
        void StartWatcher()
        {
            if (_watch != null) return;
            _watch = new System.Windows.Threading.DispatcherTimer();
            _watch.Interval = TimeSpan.FromSeconds(2.5);
            _watch.Tick += (s, e) =>
            {
                if (_busy) return;
                try { UpdateRunState(); } catch { }
            };
            _watch.Start();
        }

        /// <summary>刷新"抖音运行中/未运行"和结束进程横幅。</summary>
        void UpdateRunState()
        {
            var found = ProcessKiller.Find(_installRoot);
            bool running = found.Count > 0;
            if (RunBadge != null)
            {
                RunBadge.Text = running ? ("抖音运行中 · " + found.Count + " 个进程") : "抖音未运行";
                RunBadge.Foreground = running
                    ? new SolidColorBrush(Color.FromRgb(0xF5, 0x3F, 0x3F))
                    : new SolidColorBrush(Color.FromRgb(0x00, 0xB4, 0x2A));
            }
            UpdateKillBar(found);
        }

        /// <summary>
        /// "结束抖音进程"横幅：抖音没在运行时给出提示并禁掉按钮，
        /// 在运行时列出到底是哪几个进程占着文件。
        /// </summary>
        void UpdateKillBar(List<DouyinProcess> found)
        {
            if (KillTitle == null || KillDetail == null || BtnKill == null) return;
            if (found == null) found = ProcessKiller.Find(_installRoot);
            if (found.Count == 0)
            {
                KillTitle.Text = "抖音未运行";
                KillDetail.Text = "没有检测到抖音进程，可以直接启用或还原补丁。";
                BtnKill.IsEnabled = false;
                return;
            }
            KillTitle.Text = "抖音正在运行：" + found.Count + " 个进程需要结束";
            KillDetail.Text = ProcessKiller.Describe(found) + "。只关窗口不算退出，点右侧按钮一键结束。";
            BtnKill.IsEnabled = !_busy;
        }

        void SetInstallRoot(string root, bool persist)
        {
            _installRoot = root;
            if (persist && !string.IsNullOrEmpty(root)) Config.SaveDouyinDir(root);
            UpdateVersionInfo(root);
            PathBox.Text = string.IsNullOrEmpty(root) ? "尚未选择" : root;
        }

        void UpdateVersionInfo(string root)
        {
            _versionInfo = null;
            if (string.IsNullOrEmpty(root)) return;
            try { _versionInfo = VersionChecker.GetInfo(root); }
            catch (Exception ex) { WriteLog("版本检查失败：" + ex.Message, "warn"); }
        }

        void UpdateView()
        {
            if (string.IsNullOrEmpty(_installRoot))
            {
                SetStatus("?", "请先选择抖音程序", "点下面的「浏览…」，选中抖音安装目录里的 douyin.exe", "#D25F00");
                BtnInstall.IsEnabled = false;
                BtnRestore.IsEnabled = false;
                BtnCheck.IsEnabled = false;
                BtnBrowse.IsEnabled = true;
                if (BtnAutoLocate != null) BtnAutoLocate.IsEnabled = true;
                if (string.IsNullOrEmpty(PathBox.Text)) PathBox.Text = "尚未选择";
                VersionValue.Text = "待选择（选好后自动识别）";
                VersionValue.Foreground = new SolidColorBrush(Color.FromRgb(0x86, 0x90, 0x9C));
                PreloadValue.Text = "-";
                AsarValue.Text = "-";
                BackupValue.Text = "-";
                UpdateRunState();
                // 未选目录时也要显示脚本状态：脚本包与抖音目录无关
                UpdateScriptInfo();
                RefreshAutoUpdateUi();
                return;
            }

            InstallPaths p;
            try { p = DouyinLocator.GetInstallPaths(_installRoot); }
            catch (Exception ex)
            {
                SetStatus("!", "抖音目录有问题", ex.Message, "#C0392B");
                BtnInstall.IsEnabled = false;
                BtnRestore.IsEnabled = false;
                BtnCheck.IsEnabled = false;
                UpdateScriptInfo();
                RefreshAutoUpdateUi();
                return;
            }

            string curMd5 = HashUtil.GetMd5(p.Preload);
            bool patched = false;
            if (File.Exists(p.Preload))
            {
                try { patched = Patcher.HasMark(File.ReadAllText(p.Preload, Encoding.UTF8)); }
                catch { }
            }

            if (_versionInfo != null)
            {
                VersionValue.Text = _versionInfo.Label;
                VersionValue.Foreground = StatusColor(_versionInfo.Status);
                if (_versionInfo.IsPatched || patched)
                {
                    PreloadValue.Text = "已启用最高画质补丁";
                    PreloadValue.Foreground = new SolidColorBrush(Color.FromRgb(0x00, 0xB4, 0x2A));
                    SetStatus("✓", "最高画质已启用", "启动抖音看视频即可；没有 4K 的会自动降档。", "#00B42A");
                }
                else if (curMd5 == Patcher.ORIG_PRELOAD_MD5 || curMd5 == _versionInfo.PristineMd5)
                {
                    PreloadValue.Text = "官方原版（未启用补丁）";
                    PreloadValue.Foreground = new SolidColorBrush(Color.FromRgb(0x1D, 0x21, 0x29));
                    SetStatus("○", "尚未启用最高画质", "退出抖音后点「① 一键启用最高画质」。", "#165DFF");
                }
                else
                {
                    PreloadValue.Text = "文件与原版不一致（非本工具标记）";
                    PreloadValue.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7D, 0x00));
                    SetStatus("!", "检测到未知修改", "建议先还原官方原版，再启用补丁。", "#D25F00");
                }
            }
            else
            {
                VersionValue.Text = Path.GetFileName(_installRoot.TrimEnd('\\'));
                PreloadValue.Text = patched ? "已启用补丁" : "未启用";
            }

            if (File.Exists(p.Asar))
            {
                string sha = HashUtil.GetSha256(p.Asar);
                AsarValue.Text = "sha256 " + (sha.Length >= 12 ? sha.Substring(0, 12) : sha) + "…（未改动）";
            }
            else AsarValue.Text = "未找到 app.asar";

            bool hasBackup = File.Exists(AppPaths.OrigPreload) &&
                             HashUtil.GetMd5(AppPaths.OrigPreload) == Patcher.ORIG_PRELOAD_MD5;
            BackupValue.Text = hasBackup ? "已固化（可一键还原）" : "尚未固化（首次启用时自动备份）";
            BackupValue.Foreground = hasBackup
                ? new SolidColorBrush(Color.FromRgb(0x00, 0xB4, 0x2A))
                : new SolidColorBrush(Color.FromRgb(0x86, 0x90, 0x9C));

            bool canInstall = _versionInfo == null || _versionInfo.IsSupported;
            BtnInstall.IsEnabled = canInstall;
            BtnRestore.IsEnabled = true;
            BtnCheck.IsEnabled = File.Exists(AppPaths.PageLog);
            BtnBrowse.IsEnabled = true;
            if (BtnAutoLocate != null) BtnAutoLocate.IsEnabled = true;

            UpdateRunState();
            UpdateScriptInfo();
            RefreshAutoUpdateUi();

            if (_versionInfo != null && !_versionInfo.IsSupported)
            {
                SetStatus("×", "此抖音版本不受支持", _versionInfo.Detail, "#C0392B");
                BtnInstall.IsEnabled = false;
            }
        }

        static SolidColorBrush StatusColor(string status)
        {
            switch (status)
            {
                case "verified": return new SolidColorBrush(Color.FromRgb(0x00, 0xB4, 0x2A));
                case "unsupported": return new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
                default: return new SolidColorBrush(Color.FromRgb(0xFF, 0x7D, 0x00));
            }
        }

        /// <summary>
        /// 一键获取抖音的具体位置：扫描进程、常见路径、注册表、各磁盘，
        /// 找到可用安装目录后自动填入并记住。
        /// </summary>
        void InvokeAutoLocate()
        {
            WriteLog("正在自动查找抖音安装位置…");
            _win.Cursor = System.Windows.Input.Cursors.Wait;
            try
            {
                List<string> found = DouyinLocator.FindAllInstallRoots();
                if (found.Count == 0)
                {
                    WriteLog("没有找到抖音安装目录，请点「浏览…」手动选择 douyin.exe。", "warn");
                    MessageBox.Show(_win,
                        "没有找到抖音的安装位置。\n\n请点「浏览…」手动选择抖音安装目录里的 douyin.exe。",
                        "未找到抖音", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string root = found[0];
                SetInstallRoot(root, true);
                UpdateView();
                WriteLog("已获取抖音位置：" + root, "ok");
                if (found.Count > 1)
                {
                    WriteLog("还发现其他候选位置（已优先选用第一个）：", "info");
                    for (int i = 1; i < found.Count; i++)
                        WriteLog("  候选 " + (i + 1) + "：" + found[i]);
                }
                WriteLog("接下来：退出抖音 → 点「① 一键启用最高画质」");
            }
            catch (Exception ex)
            {
                WriteLog("自动获取位置失败：" + ex.Message, "err");
            }
            finally
            {
                _win.Cursor = System.Windows.Input.Cursors.Arrow;
            }
        }

        /// <summary>判断异常链里是否包含权限不足。</summary>
        static bool IsPermissionError(Exception ex)
        {
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                if (e is UnauthorizedAccessException || e is System.Security.SecurityException)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 权限不足时通过 UAC 重新启动自己（管理员），把当前目录和要执行的动作传过去；
        /// 新窗口会自动继续执行。用户拒绝 UAC 或提权失败时给出提示并返回 false。
        /// </summary>
        bool ElevateAndRun(string action, string root)
        {
            if (Elevation.IsAdministrator() || _isElevatedLaunch)
            {
                WriteLog("当前权限不足，且无法再次提权；请右键本程序选择「以管理员身份运行」。", "err");
                return false;
            }
            if (string.IsNullOrEmpty(root))
            {
                WriteLog("尚未获取抖音位置，无法提权执行。", "err");
                return false;
            }

            WriteLog("修改抖音安装目录需要管理员权限，正在请求提权（UAC）…", "warn");
            string args = "--elevated-action " + action + " --root \"" +
                          root.TrimEnd('\\').Replace("\"", "\\\"") + "\"";
            if (Elevation.RelaunchAsAdministrator(args))
            {
                WriteLog("已打开管理员窗口，本窗口自动关闭并继续执行。", "ok");
                try { _win.Close(); } catch { }
                return true;
            }

            WriteLog("未获得管理员授权，本次操作未执行。", "warn");
            MessageBox.Show(_win,
                "修改抖音安装目录需要管理员权限。\n\n你取消了权限请求（UAC），本次操作没有执行。\n再次点击按钮，并在系统弹窗中点「是」即可。",
                "需要管理员权限", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        /// <summary>提权后的窗口自动执行入口。</summary>
        void RunElevatedAction(string action)
        {
            WriteLog("管理员权限已获取，继续执行刚才的操作…", "ok");
            string act = (action ?? "").ToLowerInvariant();
            switch (act)
            {
                case "install":
                    InvokeInstall();
                    break;
                case "restore":
                    InvokeRestore();
                    break;
                case "autoupdate-disable":
                case "autoupdate-enable":
                    ToggleAutoUpdate();
                    break;
                case "kill":
                    KillDouyinProcesses(false, true);
                    break;
                default:
                    WriteLog("未知的提权动作：" + action, "warn");
                    break;
            }
        }

        void InvokeBrowse()
        {
            var dlg = new OpenFileDialog
            {
                Title = "请选择抖音程序 douyin.exe",
                Filter = "douyin.exe|douyin.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            string hint = _installRoot ?? _hintDir;
            if (!string.IsNullOrEmpty(hint) && Directory.Exists(hint)) dlg.InitialDirectory = hint;

            if (dlg.ShowDialog(_win) != true)
            {
                WriteLog("已取消选择。", "warn");
                return;
            }

            string picked = dlg.FileName;
            WriteLog("已选择：" + picked);
            if (!Regex.IsMatch(Path.GetFileName(picked), @"^douyin.*\.exe$", RegexOptions.IgnoreCase))
                WriteLog("注意：文件名不叫 douyin.exe，继续尝试识别所在目录。", "warn");

            string root = DouyinLocator.ResolveInstallRoot(picked);
            if (root == null)
            {
                WriteLog("该文件不在抖音安装目录里，无法识别。", "err");
                MessageBox.Show(_win,
                    "该文件不在抖音安装目录中，无法识别。\n\n请选择抖音安装目录里的 douyin.exe，例如：\n  D:\\douyin\\douyin.exe\n  C:\\Program Files\\douyin\\douyin.exe",
                    "位置不正确", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetInstallRoot(root, true);
            WriteLog("已确认抖音位置：" + root, "ok");
            WriteLog("接下来：退出抖音 → 点「① 一键启用最高画质」");
            UpdateView();
        }

        void InvokeInstall()
        {
            LogBox.Clear();
            WriteLog("开始启用最高画质…");
            if (string.IsNullOrEmpty(_installRoot))
            {
                WriteLog("尚未选择抖音位置，请先点「浏览…」。", "err");
                return;
            }

            InstallPaths p;
            try { p = DouyinLocator.GetInstallPaths(_installRoot); }
            catch (Exception ex) { WriteLog(ex.Message, "err"); return; }

            // 抖音装在 Program Files 等受保护目录时，普通权限写不进去：
            // 先实测目录权限，不够就弹 UAC 提权重启并自动继续。
            if (!Elevation.IsAdministrator() && !Elevation.CanWriteFile(p.Preload))
            {
                ElevateAndRun("install", _installRoot);
                return;
            }

            if (!EnsureDouyinClosed())
            {
                WriteLog("抖音仍在运行，已中止；补丁没有做任何改动。", "err");
                return;
            }

            SetBusy(true);
            try
            {
                WriteLog("使用安装目录：" + _installRoot);
                WriteLog("检查原始文件备份…");
                Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.OrigPreload));
                bool haveOrig = HashUtil.GetMd5(AppPaths.OrigPreload) == Patcher.ORIG_PRELOAD_MD5;

                if (haveOrig)
                {
                    WriteLog("原始备份已固化并通过校验。", "ok");
                }
                else if (HashUtil.GetMd5(p.Preload) == Patcher.ORIG_PRELOAD_MD5)
                {
                    File.Copy(p.Preload, AppPaths.OrigPreload, true);
                    haveOrig = true;
                    WriteLog("已创建原始文件备份。", "ok");
                }
                else
                {
                    WriteLog("文件已被修改，尝试剥离本工具的标记以还原原始内容…", "warn");
                    string txt = File.ReadAllText(p.Preload, Encoding.UTF8);
                    string stripped;
                    if (Patcher.TryStrip(txt, out stripped))
                    {
                        Directory.CreateDirectory(AppPaths.BuildDir);
                        string tmp = Path.Combine(AppPaths.BuildDir, "recovered-orig.js");
                        File.WriteAllText(tmp, stripped, new UTF8Encoding(false));
                        if (HashUtil.GetMd5(tmp) == Patcher.ORIG_PRELOAD_MD5)
                        {
                            File.Copy(tmp, AppPaths.OrigPreload, true);
                            haveOrig = true;
                            WriteLog("原始文件已成功恢复。", "ok");
                        }
                    }
                }

                if (!haveOrig)
                {
                    WriteLog("无法取得官方原始文件，已中止。", "err");
                    MessageBox.Show(_win,
                        "无法取得官方原始文件，因此没有做任何修改。\n\n请重新安装抖音客户端后再试。",
                        "启用失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                WriteLog("生成注入文件…");
                InjectMode mode = CurrentMode();
                WriteLog("注入内容：" + Config.InjectModeLabel(mode));

                string embedded = AppPaths.ReadEmbeddedText("payload.js");
                string payload = PayloadComposer.Compose(embedded, mode);
                PayloadComposer.Validate(payload, mode);

                string built = Path.Combine(AppPaths.BuildDir, "gui-patched.js");
                Directory.CreateDirectory(AppPaths.BuildDir);
                string original = File.ReadAllText(AppPaths.OrigPreload, Encoding.UTF8);
                string patched = Patcher.PatchText(original, payload);
                File.WriteAllText(built, patched, new UTF8Encoding(false));
                WriteLog(string.Format("生成成功（{0:N0} 字节）", new FileInfo(built).Length), "ok");

                WriteLog("写入抖音目录…");
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string snap = Path.Combine(AppPaths.BackupDir, stamp);
                Directory.CreateDirectory(snap);
                File.Copy(p.Preload, Path.Combine(snap, "preload.js.before"), true);
                File.Copy(built, p.Preload, true);
                WriteLog("已写入（md5 " + HashUtil.GetMd5(p.Preload).Substring(0, 8) + "）", "ok");

                try
                {
                    if (File.Exists(AppPaths.PageLog)) File.Delete(AppPaths.PageLog);
                    string mainLog = Path.Combine(AppPaths.UserData, "dy-force-main.log");
                    if (File.Exists(mainLog)) File.Delete(mainLog);
                }
                catch { }

                if (File.Exists(AppPaths.AsarOrig) &&
                    HashUtil.GetSha256(p.Asar) != HashUtil.GetSha256(AppPaths.AsarOrig))
                {
                    File.Copy(AppPaths.AsarOrig, p.Asar, true);
                    WriteLog("app.asar 已还原为官方版本。", "ok");
                }

                try
                {
                    Directory.CreateDirectory(AppPaths.BackupDir);
                    var meta = new System.Collections.Generic.Dictionary<string, object>
                    {
                        { "timestamp", DateTime.Now.ToString("o") },
                        { "versionDir", p.VersionDir },
                        { "targetFile", p.Preload },
                        { "origMd5", Patcher.ORIG_PRELOAD_MD5 },
                        { "newMd5", HashUtil.GetMd5(p.Preload) },
                        { "pristinePath", AppPaths.OrigPreload },
                        { "payload", "embedded" },
                        { "installedBy", "exe" },
                        { "douyinVersion", _versionInfo != null ? _versionInfo.Version : "" },
                        { "toolVersion", _versionInfo != null ? _versionInfo.ToolVersion : VersionChecker.GetToolVersion() }
                    };
                    File.WriteAllText(Path.Combine(AppPaths.BackupDir, "deploy-meta.json"),
                        JsonUtil.Serialize(meta), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(AppPaths.BackupDir, "LATEST"), stamp, new UTF8Encoding(false));
                    WriteLog("还原元数据已写入 backup\\deploy-meta.json。", "ok");
                }
                catch (Exception ex)
                {
                    WriteLog("无法写入还原元数据：" + ex.Message, "warn");
                }

                // 脚本包 + 开关：两者都放 %APPDATA%\douyin\，换脚本版本不用再提权
                try { ApplyBundleAndFlags(mode); }
                catch (Exception ex) { WriteLog("抖音优化脚本部署失败：" + ex.Message, "warn"); }

                WriteLog("完成。现在可以启动抖音了。", "ok");
                MessageBox.Show(_win,
                    "最高画质已启用。\n\n接下来：\n  1. 正常启动抖音\n  2. 打开任意支持 4K 的视频\n  3. 清晰度会直接是 4K\n\n没有 4K 的视频会自动降为 2K 或 1080P。",
                    "已启用", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                if (IsPermissionError(ex))
                {
                    WriteLog("写入抖音安装目录时权限不足。", "warn");
                    if (ElevateAndRun("install", _installRoot)) return;
                    WriteLog("启用出错：没有权限写入抖音目录。", "err");
                    MessageBox.Show(_win,
                        "没有权限写入抖音安装目录。\n\n请点击「一键启用最高画质」并在系统 UAC 弹窗中点「是」，\n或右键本程序选择「以管理员身份运行」。",
                        "需要管理员权限", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    WriteLog("启用出错：" + ex.Message, "err");
                    MessageBox.Show(_win, "启用出错：\n\n" + ex.Message, "出错", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                SetBusy(false);
                UpdateView();
            }
        }

        void InvokeRestore()
        {
            LogBox.Clear();
            WriteLog("开始还原…");
            if (string.IsNullOrEmpty(_installRoot))
            {
                WriteLog("尚未选择抖音位置。", "err");
                return;
            }

            InstallPaths p;
            try { p = DouyinLocator.GetInstallPaths(_installRoot); }
            catch (Exception ex) { WriteLog(ex.Message, "err"); return; }

            if (!Elevation.IsAdministrator() && !Elevation.CanWriteFile(p.Preload))
            {
                ElevateAndRun("restore", _installRoot);
                return;
            }

            if (!EnsureDouyinClosed())
            {
                WriteLog("抖音仍在运行，已取消还原。", "err");
                return;
            }

            var ans = MessageBox.Show(_win,
                "要还原成抖音官方原版吗？\n\n最高画质强制将停止（以后可以再启用）。",
                "确认还原", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ans != MessageBoxResult.Yes)
            {
                WriteLog("已取消还原。");
                return;
            }

            SetBusy(true);
            try
            {
                if (HashUtil.GetMd5(AppPaths.OrigPreload) != Patcher.ORIG_PRELOAD_MD5)
                    throw new InvalidOperationException("原始备份缺失或校验失败，拒绝还原。");

                File.Copy(AppPaths.OrigPreload, p.Preload, true);
                if (HashUtil.GetMd5(p.Preload) != Patcher.ORIG_PRELOAD_MD5)
                    throw new InvalidOperationException("还原后校验失败");
                WriteLog("preload.js 已还原为官方原版。", "ok");

                if (File.Exists(AppPaths.AsarOrig) &&
                    HashUtil.GetSha256(p.Asar) != HashUtil.GetSha256(AppPaths.AsarOrig))
                {
                    File.Copy(AppPaths.AsarOrig, p.Asar, true);
                    WriteLog("app.asar 已还原为官方原版。", "ok");
                }

                foreach (var n in new[] { "dy-force.log", "dy-force-main.log" })
                {
                    string f = Path.Combine(AppPaths.UserData, n);
                    if (File.Exists(f)) File.Delete(f);
                }

                foreach (var path in new[] { AppPaths.UserscriptBundle, AppPaths.InjectModeFile })
                {
                    if (!File.Exists(path)) continue;
                    try { File.Delete(path); }
                    catch (Exception ex) { WriteLog("无法删除 " + Path.GetFileName(path) + "：" + ex.Message, "warn"); }
                }
                WriteLog("抖音优化脚本已移除。", "ok");

                WriteLog("还原完成，抖音已回到官方状态。", "ok");
                MessageBox.Show(_win, "已还原为官方原版。", "还原完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                if (IsPermissionError(ex))
                {
                    WriteLog("还原时权限不足。", "warn");
                    if (ElevateAndRun("restore", _installRoot)) return;
                    WriteLog("还原出错：没有权限写入抖音目录。", "err");
                    MessageBox.Show(_win,
                        "没有权限写入抖音安装目录。\n\n请再次点击「还原官方原版」并在系统 UAC 弹窗中点「是」，\n或右键本程序选择「以管理员身份运行」。",
                        "需要管理员权限", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    WriteLog("还原出错：" + ex.Message, "err");
                    MessageBox.Show(_win, "还原出错：\n\n" + ex.Message, "出错", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                SetBusy(false);
                UpdateView();
            }
        }

        /// <summary>
        /// 启用/还原之前统一走这里：抖音还有进程在跑就给出提示并结束它们。
        /// 返回 true 表示现在可以安全地改文件了。
        /// </summary>
        bool EnsureDouyinClosed()
        {
            var found = ProcessKiller.Find(_installRoot);
            if (found.Count == 0) return true;

            WriteLog("抖音正在运行：" + ProcessKiller.Describe(found), "warn");
            var ans = MessageBox.Show(_win,
                "抖音正在运行，补丁没法写入（改文件时会被占用，而且运行中的旧进程会把补丁覆盖掉）。\n\n"
                + "检测到 " + found.Count + " 个进程：" + ProcessKiller.Describe(found) + "\n\n"
                + "现在就结束它们吗？（只关窗口不算退出，这里会连托盘、守护进程一起结束）",
                "结束抖音进程", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ans != MessageBoxResult.Yes)
            {
                WriteLog("已取消结束抖音进程。", "warn");
                return false;
            }
            return KillDouyinProcesses(false, true);
        }

        /// <summary>
        /// 结束抖音的所有进程（主程序 / 托盘 / 守护 / 崩溃上报等）。
        /// askOnly=false 时不再二次确认（调用方刚刚问过）。
        /// </summary>
        bool KillDouyinProcesses(bool askOnly, bool quietSuccess)
        {
            var found = ProcessKiller.Find(_installRoot);
            if (found.Count == 0)
            {
                WriteLog("没有检测到正在运行的抖音进程。", "ok");
                UpdateRunState();
                if (!quietSuccess)
                    MessageBox.Show(_win, "没有检测到正在运行的抖音进程。", "无需操作", MessageBoxButton.OK, MessageBoxImage.Information);
                return true;
            }

            if (askOnly)
            {
                var confirm = MessageBox.Show(_win,
                    "要结束以下抖音进程吗？\n\n  " + ProcessKiller.Describe(found) + "\n\n"
                    + "抖音里未保存的操作会丢失；守护进程和崩溃上报也会一起结束，避免它们重新拉起或占着文件。",
                    "结束抖音进程", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes)
                {
                    WriteLog("已取消结束抖音进程。", "warn");
                    return ProcessKiller.Find(_installRoot).Count == 0;
                }
            }

            SetBusy(true);
            try
            {
                WriteLog("正在结束抖音进程…");
                KillResult r;
                try { r = ProcessKiller.KillAll(_installRoot, 2500, 5000, delegate(string m) { WriteLog(m); }); }
                catch (Exception ex)
                {
                    WriteLog("结束进程出错：" + ex.Message, "err");
                    MessageBox.Show(_win, "结束抖音进程时出错：\n\n" + ex.Message, "出错", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }

                if (r.AllGone)
                {
                    WriteLog("抖音已完全退出。", "ok");
                    if (!quietSuccess)
                        MessageBox.Show(_win, "抖音已完全退出，现在可以启用或还原补丁了。", "已完成",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    return true;
                }

                foreach (var f in r.Failures) WriteLog(f, "err");

                // 有的抖音进程权限更高（例如以管理员身份启动过），普通权限杀不掉：自动提权后再结束一次
                if (r.RequiresElevation && !Elevation.IsAdministrator() && !_isElevatedLaunch)
                {
                    if (ElevateAndRun("kill", _installRoot)) return false;
                }

                string detail = "还有 " + r.Remaining.Count + " 个进程没能结束：\n  "
                    + ProcessKiller.Describe(r.Remaining) + "\n\n";
                detail += r.RequiresElevation
                    ? "其中有的进程权限比本工具高（例如抖音以管理员身份启动过）。\n请右键点击本程序 →「以管理员身份运行」后再试一次。"
                    : "请稍后重试；仍不行就在任务管理器里手动结束这些进程。";
                MessageBox.Show(_win, detail, "未能完全结束", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            finally
            {
                SetBusy(false);
                UpdateView();
            }
        }

        // ---------------------------------------------------------------------
        // 注入方式 / 脚本管理
        // ---------------------------------------------------------------------
        InjectMode CurrentMode()
        {
            if (ModeQuality != null && ModeQuality.IsChecked == true) return InjectMode.QualityOnly;
            if (ModeScript != null && ModeScript.IsChecked == true) return InjectMode.ScriptOnly;
            return InjectMode.Both;
        }

        void ApplyModeToUi(InjectMode mode)
        {
            if (ModeBoth == null) return;
            ModeBoth.IsChecked = mode == InjectMode.Both;
            ModeQuality.IsChecked = mode == InjectMode.QualityOnly;
            ModeScript.IsChecked = mode == InjectMode.ScriptOnly;
        }

        /// <summary>
        /// 把脚本包与开关写进 %APPDATA%\douyin\。
        /// 「只装最高画质」时只写开关、不落地脚本，页面里就完全不会跑用户脚本。
        /// </summary>
        void ApplyBundleAndFlags(InjectMode mode)
        {
            Directory.CreateDirectory(AppPaths.UserData);

            bool wantScripts = mode != InjectMode.QualityOnly;
            bool wantQuality = mode != InjectMode.ScriptOnly;

            if (wantScripts)
            {
                string bundle;
                if (File.Exists(AppPaths.UserscriptBundle))
                {
                    // 用户上传过脚本：保留它，不要被内置版本覆盖
                    bundle = File.ReadAllText(AppPaths.UserscriptBundle, Encoding.UTF8);
                    WriteLog("保留已上传的脚本，未用内置版本覆盖。", "ok");
                }
                else
                {
                    bundle = AppPaths.ReadEmbeddedText("userscript.bundle.js");
                }
                File.WriteAllText(AppPaths.UserscriptBundle, bundle, new UTF8Encoding(false));
                WriteLog("抖音优化脚本已部署（" + (bundle.Length / 1024) + " KB）。", "ok");
            }

            var flags = new System.Collections.Generic.Dictionary<string, object>
            {
                { "scripts", wantScripts },
                { "quality", wantQuality },
                { "mode", Config.InjectModeKey(mode) },
                { "savedAt", DateTime.Now.ToString("o") }
            };
            File.WriteAllText(AppPaths.InjectModeFile, JsonUtil.Serialize(flags), new UTF8Encoding(false));

            if (!wantScripts) WriteLog("已关闭用户脚本（只装最高画质）。", "ok");
            if (!wantQuality) WriteLog("已关闭画质强制（只装抖音优化脚本）。", "ok");
        }

        /// <summary>当前 bundle 里装的是哪个脚本 + 是否上传过。</summary>
        void UpdateScriptInfo()
        {
            if (ScriptValue == null) return;
            try
            {
                string builtInBundle = AppPaths.ReadEmbeddedText("userscript.bundle.js");
                bool builtInMetaDummy;
                var builtInMeta = UserscriptBundler.ReadBundleMeta(builtInBundle, out builtInMetaDummy);

                if (!File.Exists(AppPaths.UserscriptBundle))
                {
                    // 没有外部文件也没关系：装载器会用 EXE 里内置的那份
                    ScriptValue.Text = builtInMeta == null
                        ? "内置脚本（未检出）"
                        : builtInMeta.Summary() + "（内置）";
                    ScriptPathValue.Text = "使用 EXE 内置副本（无外部文件）";
                    BtnResetScript.IsEnabled = false;
                    return;
                }

                string live = File.ReadAllText(AppPaths.UserscriptBundle, Encoding.UTF8);
                bool builtIn;
                var meta = UserscriptBundler.ReadBundleMeta(live, out builtIn);

                // 装载器按 __DY_BUNDLE_VERSION__ 取新者：外部更新才生效，
                // 外部更旧时仍跑内置。这里把判断结果如实显示出来。
                long liveVer = UserscriptBundler.ReadBundleVersion(live);
                long builtInVer = UserscriptBundler.ReadEmbeddedBundleVersion();

                string suffix;
                if (liveVer > builtInVer) suffix = "（外部，更新）";
                else if (liveVer > 0 && liveVer == builtInVer) suffix = "（外部，与内置相同）";
                else suffix = "（外部，比内置旧 → 实际用内置）";

                if (builtInMeta != null && meta != null &&
                    (!string.Equals(meta.Version, builtInMeta.Version, StringComparison.Ordinal) ||
                     !string.Equals(meta.Name, builtInMeta.Name, StringComparison.Ordinal)))
                    suffix += "·已上传";

                ScriptValue.Text = (meta == null ? "无法识别" : meta.Summary()) + suffix;
                ScriptPathValue.Text = AppPaths.UserscriptBundle;
                BtnResetScript.IsEnabled = true;
            }
            catch (Exception ex)
            {
                ScriptValue.Text = "无法读取：" + ex.Message;
                ScriptPathValue.Text = "-";
                if (BtnResetScript != null) BtnResetScript.IsEnabled = false;
            }
        }

        /// <summary>上传一个 .user.js，替换 bundle 里的脚本段（依赖保持不动）。</summary>
        void UploadScript()
        {
            var dlg = new OpenFileDialog
            {
                Title = "选择要安装的用户脚本（.user.js）",
                Filter = "用户脚本 (*.user.js;*.js)|*.user.js;*.js|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            if (!string.IsNullOrEmpty(_installRoot))
            {
                string hint = Path.Combine(AppPaths.AppDir, "userscripts");
                if (Directory.Exists(hint)) dlg.InitialDirectory = hint;
            }

            if (dlg.ShowDialog(_win) != true) return;

            string picked = dlg.FileName;
            string src;
            try { src = File.ReadAllText(picked, Encoding.UTF8); }
            catch (Exception ex)
            {
                MessageBox.Show(_win, "读取文件失败：\n\n" + ex.Message, "上传失败", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            UserscriptBundler.ScriptMeta meta;
            string error;
            if (!UserscriptBundler.LooksLikeUserscript(src, out meta, out error))
            {
                WriteLog("上传失败：" + error.Replace("\n", " "), "err");
                MessageBox.Show(_win, error, "不是用户脚本", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(_win,
                "要安装这个脚本吗？\n\n"
                + "名称：" + meta.Name + "\n"
                + "版本：" + (string.IsNullOrEmpty(meta.Version) ? "未知" : meta.Version) + "\n"
                + "作者：" + (string.IsNullOrEmpty(meta.Author) ? "未知" : meta.Author) + "\n"
                + (string.IsNullOrEmpty(meta.Description) ? "" : "\n" + meta.Description + "\n")
                + "\n只替换脚本本体，GM 兼容层和依赖保持不变；重启抖音后生效。",
                "确认上传", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                WriteLog("已取消上传。");
                return;
            }

            try
            {
                Directory.CreateDirectory(AppPaths.UserData);

                // 没有现成 bundle 时用内置那份做底板
                string bundle = File.Exists(AppPaths.UserscriptBundle)
                    ? File.ReadAllText(AppPaths.UserscriptBundle, Encoding.UTF8)
                    : AppPaths.ReadEmbeddedText("userscript.bundle.js");

                string updated = UserscriptBundler.ReplaceScript(bundle, src, meta);
                File.WriteAllText(AppPaths.UserscriptBundle, updated, new UTF8Encoding(false));

                bool dummy;
                var check = UserscriptBundler.ReadBundleMeta(updated, out dummy);
                if (check == null || check.Name != meta.Name)
                    throw new InvalidOperationException("写入后回读校验失败，脚本包可能已损坏。");

                WriteLog("已上传脚本：" + meta.Summary() + "（" + picked + "）", "ok");
                UpdateScriptInfo();
                UpdateView();

                MessageBox.Show(_win,
                    "脚本已更新：" + meta.Summary() + "\n\n重启抖音后生效（点「结束抖音进程」再重新打开抖音即可）。",
                    "上传成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                WriteLog("上传脚本失败：" + ex.Message, "err");
                MessageBox.Show(_win, "上传脚本失败：\n\n" + ex.Message, "出错", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>丢掉上传的脚本，恢复成 EXE 内置那份。</summary>
        void ResetScript()
        {
            try
            {
                if (File.Exists(AppPaths.UserscriptBundle))
                {
                    string live = File.ReadAllText(AppPaths.UserscriptBundle, Encoding.UTF8);
                    string builtInBundle = AppPaths.ReadEmbeddedText("userscript.bundle.js");
                    if (string.Equals(live, builtInBundle, StringComparison.Ordinal))
                    {
                        WriteLog("当前已经是内置脚本，无需恢复。", "ok");
                        return;
                    }
                }

                var ans = MessageBox.Show(_win,
                    "要恢复成内置的「抖音优化」脚本吗？\n\n上传的脚本会被丢弃（重启抖音后生效）。",
                    "恢复内置脚本", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ans != MessageBoxResult.Yes) { WriteLog("已取消恢复。"); return; }

                Directory.CreateDirectory(AppPaths.UserData);
                File.WriteAllText(AppPaths.UserscriptBundle, AppPaths.ReadEmbeddedText("userscript.bundle.js"), new UTF8Encoding(false));
                WriteLog("已恢复内置脚本。", "ok");
                UpdateScriptInfo();
                UpdateView();
            }
            catch (Exception ex)
            {
                WriteLog("恢复内置脚本失败：" + ex.Message, "err");
                MessageBox.Show(_win, "恢复失败：\n\n" + ex.Message, "出错", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 图标字体适配。
        ///
        /// Win11 才有 "Segoe Fluent Icons"，Win10 只有 "Segoe MDL2 Assets"。
        /// WPF 的 FontFamily 逗号回退在找不到第一个字体时不会自动降级，
        /// 结果是显示成方框（缺字）。所以这里主动检测系统装了哪个，再统一设置。
        /// 两个字体的常用图标码位基本一致，不需要改 XAML 里的 Glyph。
        /// </summary>
        static void ApplyIconFont(Window win)
        {
            string chosen = PickIconFont();
            if (chosen == null) return;

            try
            {
                var family = new System.Windows.Media.FontFamily(chosen);
                ApplyIconFontTo(win, family);
            }
            catch { }
        }

        static string PickIconFont()
        {
            try
            {
                var installed = System.Windows.Media.Fonts.SystemFontFamilies;
                bool hasFluent = false, hasMdl2 = false;

                foreach (var f in installed)
                {
                    string n = f.Source;
                    if (n.IndexOf("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase) >= 0) hasFluent = true;
                    else if (n.IndexOf("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase) >= 0) hasMdl2 = true;
                }

                if (hasFluent) return "Segoe Fluent Icons";
                if (hasMdl2) return "Segoe MDL2 Assets";
            }
            catch { }
            return null;
        }

        /// <summary>递归把图标字体的 FontFamily 应用到所有 TextBlock 上。</summary>
        static void ApplyIconFontTo(DependencyObject root, System.Windows.Media.FontFamily family)
        {
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

                var tb = child as TextBlock;
                if (tb != null)
                {
                    string fam = tb.FontFamily == null ? "" : tb.FontFamily.Source;
                    // 只替换图标字体，正文保持 YaHei
                    if (fam.IndexOf("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        fam.IndexOf("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase) >= 0)
                        tb.FontFamily = family;
                }

                ApplyIconFontTo(child, family);
            }
        }

        // ---------------------------------------------------------------------
        // 抖音自动更新（launcher_config.json）
        // ---------------------------------------------------------------------
        /// <summary>把「禁止自动更新」的状态刷到界面。</summary>
        void RefreshAutoUpdateUi()
        {
            if (AutoUpdateDetail == null || BtnAutoUpdate == null) return;

            if (string.IsNullOrEmpty(_installRoot))
            {
                AutoUpdateDetail.Text = "待选择抖音位置";
                AutoUpdateDetail.Foreground = new SolidColorBrush(Color.FromRgb(0x86, 0x90, 0x9C));
                BtnAutoUpdate.Content = "禁止自动更新";
                BtnAutoUpdate.IsEnabled = false;
                if (AutoUpdateWarn != null) AutoUpdateWarn.Visibility = Visibility.Collapsed;
                return;
            }

            AutoUpdateState st = AutoUpdateBlocker.Inspect(_installRoot);

            if (st.Error != null && !st.ConfigFound)
            {
                AutoUpdateDetail.Text = st.Error;
                AutoUpdateDetail.Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
                BtnAutoUpdate.Content = "禁止自动更新";
                BtnAutoUpdate.IsEnabled = false;
                if (AutoUpdateWarn != null) AutoUpdateWarn.Visibility = Visibility.Collapsed;
                return;
            }

            AutoUpdateDetail.Text = st.Detail;

            if (st.Blocked)
            {
                // 已禁止：绿色，按钮变成「恢复」
                AutoUpdateDetail.Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x7B, 0x0F));
                BtnAutoUpdate.Content = "恢复自动更新";
            }
            else if (!st.NeedUpdate)
            {
                // 半吊子状态：值改了但没设只读
                AutoUpdateDetail.Foreground = new SolidColorBrush(Color.FromRgb(0xCA, 0x50, 0x10));
                BtnAutoUpdate.Content = "禁止自动更新";
            }
            else
            {
                AutoUpdateDetail.Foreground = new SolidColorBrush(Color.FromRgb(0x86, 0x90, 0x9C));
                BtnAutoUpdate.Content = "禁止自动更新";
            }

            BtnAutoUpdate.IsEnabled = true;

            // 有已下载的更新包时提醒
            if (AutoUpdateWarn != null && AutoUpdateWarnDetail != null)
            {
                if (!st.Blocked && st.PendingFields.Count > 0)
                {
                    AutoUpdateWarn.Visibility = Visibility.Visible;
                    AutoUpdateWarnDetail.Text =
                        "抖音已经下载好更新包，下次启动可能会直接装上，补丁随之失效。" +
                        Environment.NewLine +
                        "点「禁止自动更新」会把这些待安装记录一并清掉。";
                }
                else
                {
                    AutoUpdateWarn.Visibility = Visibility.Collapsed;
                }
            }
        }

        /// <summary>禁止 / 恢复 抖音自动更新。</summary>
        void ToggleAutoUpdate()
        {
            if (string.IsNullOrEmpty(_installRoot))
            {
                WriteLog("还没有选择抖音位置。", "warn");
                return;
            }

            AutoUpdateState st = AutoUpdateBlocker.Inspect(_installRoot);
            string err;

            // launcher_config.json 也在抖音安装目录里，普通权限改不动，先提权
            string cfgPath = AutoUpdateBlocker.ConfigPathOf(_installRoot);
            if (!Elevation.IsAdministrator() && !Elevation.CanWriteFile(cfgPath))
            {
                ElevateAndRun(st.Blocked ? "autoupdate-enable" : "autoupdate-disable", _installRoot);
                return;
            }

            if (st.Blocked)
            {
                var ans = MessageBox.Show(_win,
                    "要让抖音恢复自动检查更新吗？\n\n" +
                    "注意：抖音一旦升级，会换一个新的版本号目录，" +
                    "新版目录里的 preload.js 是官方原版，画质补丁会失效，" +
                    "需要重新点一次「一键启用最高画质」。",
                    "恢复自动更新", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ans != MessageBoxResult.Yes) { WriteLog("已取消。"); return; }

                err = AutoUpdateBlocker.Enable(_installRoot);
                if (err != null)
                {
                    WriteLog("恢复自动更新失败：" + err, "err");
                    MessageBox.Show(_win, err, "恢复失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                else
                {
                    WriteLog("已恢复抖音自动更新。", "ok");
                }
            }
            else
            {
                var ans = MessageBox.Show(_win,
                    "要禁止抖音自动更新吗？\n\n" +
                    "会做三件事：\n" +
                    "  1. need_update 改为 false\n" +
                    "  2. 清空已下载更新包的记录\n" +
                    "  3. 把 launcher_config.json 设为只读\n\n" +
                    "这样抖音升级时就不会替换掉画质补丁。随时可以在这里恢复。",
                    "禁止自动更新", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ans != MessageBoxResult.Yes) { WriteLog("已取消。"); return; }

                err = AutoUpdateBlocker.Disable(_installRoot);
                if (err != null)
                {
                    WriteLog("禁止自动更新失败：" + err, "err");
                    MessageBox.Show(_win, err, "禁止失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                else
                {
                    WriteLog("已禁止抖音自动更新（need_update=false，文件已只读）。", "ok");
                }
            }

            RefreshAutoUpdateUi();
        }

        // ---------------------------------------------------------------------
        // 更新检测（GitHub Releases）
        // ---------------------------------------------------------------------
        /// <summary>
        /// 检查 GitHub 上有没有新版本。
        /// 网络请求放在后台线程，结果回到 UI 线程更新界面。
        /// manual=false 时（启动自动检查）失败只写日志，不弹窗。
        /// </summary>
        void CheckUpdate(bool manual)
        {
            if (_updateChecking) return;
            _updateChecking = true;

            if (BtnCheckUpdate != null) BtnCheckUpdate.IsEnabled = false;
            if (manual && UpdateDetail != null) UpdateDetail.Text = "正在检查…";
            if (UpdateBanner != null) UpdateBanner.Visibility = Visibility.Collapsed;

            string current = VersionChecker.GetToolVersion();

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = UpdateChecker.Check(current);

                try
                {
                    _win.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ApplyUpdateResult(info, manual);
                        _updateChecking = false;
                        if (BtnCheckUpdate != null) BtnCheckUpdate.IsEnabled = true;
                    }));
                }
                catch
                {
                    _updateChecking = false;
                }
            });
        }

        /// <summary>把检测结果反映到界面。</summary>
        void ApplyUpdateResult(UpdateInfo info, bool manual)
        {
            _updateInfo = info;

            if (info == null)
            {
                if (UpdateDetail != null) UpdateDetail.Text = "检查失败";
                return;
            }

            if (!string.IsNullOrEmpty(info.Error))
            {
                if (UpdateDetail != null) UpdateDetail.Text = "检查失败：" + info.Error;
                if (manual) WriteLog("更新检查失败：" + info.Error, "warn");
                else WriteLog("自动检查更新失败（不影响使用）：" + info.Error, "warn");
                return;
            }

            string latest = string.IsNullOrEmpty(info.LatestVersion) ? "未知" : info.LatestVersion;
            string published = info.PublishedAt != DateTime.MinValue
                ? "（" + info.PublishedAt.ToLocalTime().ToString("yyyy-MM-dd") + "）"
                : "";

            if (info.HasUpdate)
            {
                if (UpdateDetail != null)
                    UpdateDetail.Text = "有新版本 " + latest + published + "，当前 " + info.CurrentVersion;

                if (UpdateBanner != null) UpdateBanner.Visibility = Visibility.Visible;
                if (UpdateTitle != null) UpdateTitle.Text = "发现新版本 v" + latest;
                if (UpdateDesc != null)
                {
                    string desc = string.IsNullOrEmpty(info.Title) ? "" : info.Title;
                    UpdateDesc.Text = desc + (string.IsNullOrEmpty(desc) ? "" : "  ") + "点击「前往下载」打开 GitHub 发布页";
                }

                WriteLog("发现新版本：" + latest + "（当前 " + info.CurrentVersion + "）", "ok");
            }
            else
            {
                if (UpdateDetail != null)
                    UpdateDetail.Text = "已是最新版本 " + info.CurrentVersion + published;
                if (UpdateBanner != null) UpdateBanner.Visibility = Visibility.Collapsed;
                WriteLog("已是最新版本 " + info.CurrentVersion, "ok");
            }
        }

        /// <summary>打开 Release 页面（默认浏览器）。</summary>
        void OpenReleasePage()
        {
            string url = (_updateInfo != null && !string.IsNullOrEmpty(_updateInfo.HtmlUrl))
                ? _updateInfo.HtmlUrl
                : UpdateChecker.ReleasesPageUrl;

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
                WriteLog("已在浏览器中打开：" + url);
            }
            catch (Exception ex)
            {
                WriteLog("打开链接失败：" + ex.Message, "err");
            }
        }

        void InvokeCheck()
        {
            LogBox.Clear();
            WriteLog("读取运行日志…");

            if (!File.Exists(AppPaths.PageLog))
            {
                WriteLog("还没有运行日志。请先启用，再打开一些视频。", "warn");
                MessageBox.Show(_win,
                    "还没有找到运行日志。\n\n请先这样做：\n  1. 退出抖音\n  2. 点「① 一键启用最高画质」\n  3. 启动抖音并打开几个视频\n  4. 回来点「③ 检查生效情况」",
                    "暂无数据", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var lines = File.ReadAllLines(AppPaths.PageLog);
            int onPage = lines.Count(l => Regex.IsMatch(l, "loose-preload .*url=https://www\\.douyin\\.com"));
            int created = lines.Count(l => l.IndexOf("[created]", StringComparison.Ordinal) >= 0);
            int forced = lines.Count(l => l.IndexOf("[forced]", StringComparison.Ordinal) >= 0);
            int skipped = lines.Count(l => l.IndexOf("[skip]", StringComparison.Ordinal) >= 0);
            int errs = lines.Count(l => Regex.IsMatch(l, "SecurityError|ERROR|error"));

            WriteLog("日志行数：" + lines.Length);
            if (onPage > 0) WriteLog("已确认注入到抖音页面。", "ok");
            else WriteLog("没有找到抖音页面注入记录。", "err");
            WriteLog("清晰度写入：created=" + created + " forced=" + forced + " kept-default=" + skipped);
            if (errs > 0) WriteLog("错误行数：" + errs, "warn");

            if (onPage > 0 && (created > 0 || forced > 0))
            {
                WriteLog("结论：工具工作正常。", "ok");
                MessageBox.Show(_win,
                    "工具工作正常。\n\n如果画面仍不像 4K，请检查：\n  - 该视频本身是否有 4K 选项\n  - 是否已登录（4K 通常需要登录）\n  - 打开清晰度菜单看当前档位",
                    "检查结果：正常", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                WriteLog("结论：暂未看到生效记录，请先打开一些视频。", "warn");
                MessageBox.Show(_win,
                    "暂未看到生效记录。\n\n请启动抖音、打开几个视频，然后再点「检查」。",
                    "检查结果：暂无数据", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
