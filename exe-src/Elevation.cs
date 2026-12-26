using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;

namespace DouyinQualityHelper
{
    /// <summary>
    /// 管理员权限检测与 UAC 提权重启。
    /// 抖音装在 Program Files 下时，写它的文件需要管理员权限；
    /// 遇到权限不足时用 runas 重新启动自己，并自动继续刚才的操作。
    /// </summary>
    public static class Elevation
    {
        public static bool IsAdministrator()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        /// <summary>
        /// 当前用户能不能往 path 所在目录里写文件。
        /// 用“在目录里新建一个临时文件”来实测，避免误判 Program Files 的只读 ACL。
        /// </summary>
        public static bool CanWriteFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string dir = null;
            try { dir = Path.GetDirectoryName(path); } catch { return false; }
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;

            string probe = Path.Combine(dir, ".dy-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    fs.WriteByte(0);
                }
                return true;
            }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch
            {
                // 不是权限问题（例如杀软拦截、磁盘满），交给真正的写入步骤去报错
                return File.Exists(path) || Directory.Exists(dir);
            }
        }

        /// <summary>
        /// 以管理员身份重新启动本程序，并带上自动执行参数。
        /// 用户点了 UAC 的“否”或启动失败时返回 false。
        /// </summary>
        public static bool RelaunchAsAdministrator(string arguments)
        {
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                var psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = arguments ?? "";
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                try { psi.WorkingDirectory = AppPaths.AppDir; } catch { }
                Process.Start(psi);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // 1223 = 用户在 UAC 弹窗里点了“否”
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}