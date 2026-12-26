using System;
using System.IO;
using System.Runtime.InteropServices;

namespace BlueSpeaker
{
    // Per-user, opt-in Windows Startup shortcut. Never replace unrelated shortcuts.
    sealed class LoginShortcut
    {
        internal const string TrayArgument = "--tray";
        const string Description = "BlueSpeaker - start in the notification area";
        readonly string shortcut, executable;

        internal LoginShortcut(string folder, string executable)
        {
            this.executable = Path.GetFullPath(executable);
            if (!String.IsNullOrWhiteSpace(folder))
                shortcut = Path.Combine(folder, "BlueSpeaker.lnk");
        }

        internal static bool IsTrayLaunch(string[] args)
        {
            return Array.Exists(args, arg => String.Equals(arg, TrayArgument, StringComparison.OrdinalIgnoreCase));
        }

        internal bool Enabled
        {
            get { return File.Exists(shortcut) && Access(false); }
        }

        internal void Set(bool enabled)
        {
            if (shortcut == null) throw new IOException("找不到当前用户的 Windows 启动文件夹。");
            if (enabled) {
                Directory.CreateDirectory(Path.GetDirectoryName(shortcut));
                Access(true);
                if (!Enabled) throw new IOException("无法验证开机自启动快捷方式。");
            } else if (Enabled) {
                File.Delete(shortcut);
            }
        }

        bool Access(bool write)
        {
            object shell = null, link = null;
            try {
                bool exists = File.Exists(shortcut);
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(shortcut);
                dynamic entry = link;
                if (exists && ((string)entry.Description != Description || (string)entry.Arguments != TrayArgument)) {
                    if (write) throw new IOException("启动文件夹已有同名快捷方式，请先检查 BlueSpeaker.lnk。");
                    return false;
                }
                if (write) {
                    entry.TargetPath = executable;
                    entry.Arguments = TrayArgument;
                    entry.WorkingDirectory = Path.GetDirectoryName(executable);
                    entry.Description = Description;
                    entry.Save();
                }
                return String.Equals((string)entry.TargetPath, executable, StringComparison.OrdinalIgnoreCase);
            } finally {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
