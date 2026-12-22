using System;
using System.IO;
using Microsoft.Win32;

namespace LoliaFrpClient.Services;

/// <summary>
/// Windows 开机自启。在 HKCU\Software\Microsoft\Windows\CurrentVersion\Run 下维护一个
/// 以当前可执行文件为目标的启动项：只影响当前用户，也不需要管理员权限。
/// </summary>
internal static class AutoStart
{
    // 开机自启拉起时带上这个参数，App 看到它就把首次打开的窗口直接藏进状态栏。
    public const string MinimizedArgument = "--minimized";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string ValueName = "LoliaFrpClient";

    /// <summary>只有 Windows 才有开机自启这回事。</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>当前是否已登记开机自启。注册表是唯一的事实来源，设置页每次都现读。</summary>
    public static bool IsEnabled()
    {
        if (!OperatingSystem.IsWindows()) return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) is string { Length: > 0 };
        }
        catch (Exception ex) when (IsAccessFailure(ex))
        {
            return false;
        }
    }

    /// <summary>登记或取消开机自启。写注册表失败时返回 false，调用方应把开关拨回去。</summary>
    public static bool SetEnabled(bool enabled)
    {
        if (!OperatingSystem.IsWindows()) return false;

        try
        {
            var command = BuildCommand();
            if (enabled && command.Length == 0) return false;

            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null) return false;

            if (enabled)
                key.SetValue(ValueName, command);
            else
                // 没登记过时关掉开关不算失败。
                key.DeleteValue(ValueName, throwOnMissingValue: false);

            return true;
        }
        catch (Exception ex) when (IsAccessFailure(ex))
        {
            return false;
        }
    }

    /// <summary>
    /// 启动时调用：已经登记过开机自启的话，顺手把启动项改写为当前可执行文件路径。
    /// 程序目录被移动或升级后注册表里的旧路径会失效，这样能自愈；没登记过就不动。
    /// </summary>
    public static void RefreshIfEnabled()
    {
        if (!OperatingSystem.IsWindows() || !IsEnabled()) return;

        try
        {
            var command = BuildCommand();
            if (command.Length == 0) return;

            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null) return;

            if (key.GetValue(ValueName) is string existing &&
                string.Equals(existing, command, StringComparison.Ordinal))
                return;

            key.SetValue(ValueName, command);
        }
        catch (Exception ex) when (IsAccessFailure(ex))
        {
            // 自愈失败不影响启动；用户仍可在设置里重新开关一次。
        }
    }

    private static string BuildCommand()
    {
        var exe = Environment.ProcessPath;
        return string.IsNullOrWhiteSpace(exe)
            ? string.Empty
            : $"\"{exe}\" {MinimizedArgument}";
    }

    private static bool IsAccessFailure(Exception ex)
    {
        return ex is UnauthorizedAccessException or System.Security.SecurityException or IOException;
    }
}