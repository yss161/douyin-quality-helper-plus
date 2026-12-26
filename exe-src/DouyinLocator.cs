using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DouyinQualityHelper
{
    public static class DouyinLocator
    {
        static readonly Regex DouyinNameRegex = new Regex(@"douyin|抖音", RegexOptions.IgnoreCase);
        static readonly Regex VendorNameRegex = new Regex(@"bytedance|字节跳动", RegexOptions.IgnoreCase);
        static readonly Regex UninstallRegex = new Regex(@"douyin|抖音|bytedance|字节跳动", RegexOptions.IgnoreCase);

        public static bool TestInstallRoot(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string cfg = Path.Combine(dir, "launcher_config.json");
            if (!File.Exists(cfg)) return false;
            try
            {
                var c = JsonUtil.AsDict(JsonUtil.Parse(File.ReadAllText(cfg, System.Text.Encoding.UTF8)));
                string cur = JsonUtil.GetString(c, "cur_path");
                if (string.IsNullOrEmpty(cur)) return false;
                string pre = Path.Combine(Path.Combine(dir, cur), "resources\\app.asar.unpacked\\preload.js");
                return File.Exists(pre);
            }
            catch { return false; }
        }

        public static string ResolveInstallRoot(string picked)
        {
            if (string.IsNullOrWhiteSpace(picked)) return null;
            var candidates = new List<string>();

            string full = picked;
            if (File.Exists(picked) || Directory.Exists(picked))
            {
                var attr = File.GetAttributes(picked);
                if ((attr & FileAttributes.Directory) == 0)
                    full = Path.GetDirectoryName(picked);
                else
                    full = picked;
            }
            candidates.Add(full);
            try { candidates.Add(Path.GetDirectoryName(full)); } catch { }

            string d = full;
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    d = Path.GetDirectoryName(d);
                    if (!string.IsNullOrEmpty(d)) candidates.Add(d);
                    else break;
                }
                catch { break; }
            }

            foreach (var c in candidates)
            {
                if (TestInstallRoot(c))
                {
                    try { return Path.GetFullPath(c); }
                    catch { return c; }
                }
            }
            return null;
        }

        /// <summary>
        /// 收集所有可能的抖音位置。顺序大致按可信度：
        /// 运行中的进程 → 常见安装路径 → 注册表 → 扫描各磁盘的 Program Files / 根目录。
        /// </summary>
        public static IEnumerable<string> AutoDetectCandidates()
        {
            var list = new List<string>();

            // 1) 正在运行的抖音：直接拿到 exe 的真实路径
            try
            {
                foreach (var p in Process.GetProcessesByName("douyin").Concat(Process.GetProcessesByName("douyin_guard")))
                {
                    try
                    {
                        string file = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(file)) list.Add(Path.GetDirectoryName(file));
                    }
                    catch { }
                }
            }
            catch { }

            // 2) 官方默认安装位置（ByteDance 目录，很多机器装在这里）
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roamingApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            AddIfNotEmpty(list, pf, @"ByteDance\douyin");
            AddIfNotEmpty(list, pf86, @"ByteDance\douyin");
            AddIfNotEmpty(list, pf, @"ByteDance\抖音");
            AddIfNotEmpty(list, pf86, @"ByteDance\抖音");
            AddIfNotEmpty(list, localApp, @"ByteDance\douyin");
            AddIfNotEmpty(list, roamingApp, @"ByteDance\douyin");
            AddIfNotEmpty(list, localApp, @"Programs\douyin");
            AddIfNotEmpty(list, localApp, @"douyin");
            AddIfNotEmpty(list, roamingApp, @"douyin");

            foreach (var c in new[]
            {
                @"D:\douyin", @"C:\douyin", @"E:\douyin", @"F:\douyin",
                @"C:\Program Files\douyin", @"C:\Program Files (x86)\douyin",
                @"D:\Program Files\douyin", @"D:\Program Files (x86)\douyin",
                @"D:\Program Files\ByteDance\douyin", @"D:\Program Files (x86)\ByteDance\douyin",
                @"D:\software\douyin", @"D:\soft\douyin", @"D:\apps\douyin",
                @"D:\software\ByteDance\douyin", @"D:\soft\ByteDance\douyin"
            })
            {
                list.Add(c);
            }

            // 3) 注册表：App Paths + 卸载信息（32/64 位视图都看）
            try
            {
                foreach (var hive in new[] { Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryHive.CurrentUser })
                {
                    foreach (var view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                    {
                        try
                        {
                            using (var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, view))
                            {
                                using (var app = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\douyin.exe"))
                                {
                                    if (app != null)
                                    {
                                        string v = app.GetValue(null) as string;
                                        if (!string.IsNullOrEmpty(v)) list.Add(Path.GetDirectoryName(CleanPath(v)));
                                    }
                                }
                                using (var un = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                                {
                                    AddFromUninstallKey(un, list);
                                }
                                using (var unWow = baseKey.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"))
                                {
                                    AddFromUninstallKey(unWow, list);
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // 4) 扫描各固定磁盘：根目录、Program Files、Program Files (x86)
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed) continue;
                    ScanDirectoryForDouyin(drive.RootDirectory.FullName, list, true);
                    ScanDirectoryForDouyin(Path.Combine(drive.RootDirectory.FullName, "Program Files"), list, false);
                    ScanDirectoryForDouyin(Path.Combine(drive.RootDirectory.FullName, "Program Files (x86)"), list, false);
                }
            }
            catch { }

            return list;
        }

        static void AddIfNotEmpty(List<string> list, string root, string relative)
        {
            if (string.IsNullOrEmpty(root)) return;
            try { list.Add(Path.Combine(root, relative)); } catch { }
        }

        static string CleanPath(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                if (end > 0) return s.Substring(1, end - 1);
            }
            int exe = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exe > 0) return s.Substring(0, exe + 4).Trim();
            return s;
        }

        static void ScanDirectoryForDouyin(string parent, List<string> list, bool rootLevel)
        {
            if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)) return;
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(parent))
                {
                    string name = Path.GetFileName(dir);
                    if (DouyinNameRegex.IsMatch(name))
                    {
                        list.Add(dir);
                    }
                    else if (VendorNameRegex.IsMatch(name))
                    {
                        list.Add(dir);
                        try
                        {
                            foreach (var sub in Directory.EnumerateDirectories(dir))
                            {
                                string subName = Path.GetFileName(sub);
                                if (DouyinNameRegex.IsMatch(subName) || VendorNameRegex.IsMatch(subName))
                                    list.Add(sub);
                                else if (rootLevel)
                                    list.Add(sub);
                            }
                        }
                        catch { }
                    }
                    else if (rootLevel && File.Exists(Path.Combine(dir, "launcher_config.json")))
                    {
                        // 用户可能把抖音重命名成任意目录（例如 D:\Apps\DouyinClient）；根目录带配置文件的也算候选
                        list.Add(dir);
                    }
                }
            }
            catch { }
        }

        static void AddFromUninstallKey(Microsoft.Win32.RegistryKey parent, List<string> list)
        {
            if (parent == null) return;
            foreach (var subName in parent.GetSubKeyNames())
            {
                try
                {
                    using (var sk = parent.OpenSubKey(subName))
                    {
                        if (sk == null) continue;
                        string display = (sk.GetValue("DisplayName") as string) ?? "";
                        string icon = (sk.GetValue("DisplayIcon") as string) ?? "";
                        string loc = (sk.GetValue("InstallLocation") as string) ?? "";
                        string uninst = (sk.GetValue("UninstallString") as string) ?? "";
                        string publisher = (sk.GetValue("Publisher") as string) ?? "";
                        if (!UninstallRegex.IsMatch(display + " " + publisher + " " + icon + " " + uninst)) continue;
                        if (!string.IsNullOrEmpty(loc)) list.Add(loc.Trim().Trim('"'));
                        if (!string.IsNullOrEmpty(icon))
                        {
                            string ic = CleanPath(icon);
                            if (File.Exists(ic)) list.Add(Path.GetDirectoryName(ic));
                        }
                        if (!string.IsNullOrEmpty(uninst))
                        {
                            string us = CleanPath(uninst);
                            if (File.Exists(us)) list.Add(Path.GetDirectoryName(us));
                        }
                    }
                }
                catch { }
            }
        }

        /// <summary>
        /// 返回所有真正通过校验的抖音安装根目录（已去重，按优先级排序）。
        /// 找不到时返回空列表。
        /// </summary>
        public static List<string> FindAllInstallRoots()
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in AutoDetectCandidates())
            {
                if (string.IsNullOrEmpty(c)) continue;
                string r = ResolveInstallRoot(c);
                if (r == null) continue;
                string key;
                try { key = Path.GetFullPath(r).TrimEnd('\\'); }
                catch { key = r.TrimEnd('\\'); }
                if (seen.Add(key)) result.Add(key);
            }
            return result;
        }

        public static string FindHintDir()
        {
            var all = FindAllInstallRoots();
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>
        /// 抖音是否还在运行（含托盘、守护、崩溃上报等附属进程）。
        /// installRoot 已知时会用它判断通用组件名是否属于抖音；名字专属抖音的进程一律计入。
        /// </summary>
        public static bool IsDouyinRunning(string installRoot = null)
        {
            return ProcessKiller.IsAnyRunning(installRoot);
        }

        public static InstallPaths GetInstallPaths(string root)
        {
            if (!TestInstallRoot(root)) throw new InvalidOperationException("不是有效的抖音安装目录：" + root);
            var cfg = JsonUtil.AsDict(JsonUtil.Parse(File.ReadAllText(Path.Combine(root, "launcher_config.json"), System.Text.Encoding.UTF8)));
            string ver = JsonUtil.GetString(cfg, "cur_path");
            string versionDir = Path.Combine(root, ver);
            return new InstallPaths
            {
                Root = root,
                VersionDir = versionDir,
                Preload = Path.Combine(versionDir, "resources\\app.asar.unpacked\\preload.js"),
                Asar = Path.Combine(versionDir, "resources\\app.asar"),
                Md5Json = Path.Combine(versionDir, "md5.json"),
                LauncherConfig = Path.Combine(root, "launcher_config.json")
            };
        }
    }
}