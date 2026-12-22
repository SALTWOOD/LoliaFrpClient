using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;

namespace LoliaFrpClient.Services;

/// <summary>
/// Windows 状态栏（系统托盘）图标。窗口收起来之后，用户从这里恢复窗口或退出。
/// 只在 Windows 桌面宿主里创建；其他平台没有状态栏可放。
/// </summary>
internal sealed class StatusTray : IDisposable
{
    private const string IconUri = "avares://LoliaFrpClient/Assets/icon.png";

    private const string ToolTipText = "LoliaFrp";

    private readonly Window _window;
    private readonly TrayIcon _icon;
    private bool _disposed;

    public StatusTray(Application application, Window window, Action exit)
    {
        _window = window;

        var showItem = new NativeMenuItem("显示主窗口");
        showItem.Click += (_, _) => ShowWindow();

        var exitItem = new NativeMenuItem("退出");
        exitItem.Click += (_, _) => exit();

        var menu = new NativeMenu();
        menu.Add(showItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(exitItem);

        _icon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri(IconUri))),
            ToolTipText = ToolTipText,
            Menu = menu,
            IsVisible = true
        };

        // Windows 上左键单击托盘图标触发 Clicked；右键弹的是上面那套菜单。
        _icon.Clicked += (_, _) => ShowWindow();

        // TrayIcon 只有挂到 Application 的 TrayIcons 集合上才会真正出现在状态栏。
        var icons = new TrayIcons();
        TrayIcon.SetIcons(application, icons);
        icons.Add(_icon);
    }

    /// <summary>Windows 桌面端才有状态栏选项。</summary>
    public static bool IsSupported =>
        OperatingSystem.IsWindows() && Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    /// <summary>把主窗口收进状态栏。窗口只是隐藏，进程和隧道继续运行。</summary>
    public void HideToTray()
    {
        // 以窗口自己的可见状态为准：开机自启那一路是 MainWindow 自己 Hide 的，这里不能另记一份状态。
        if (_disposed || !_window.IsVisible) return;

        _window.Hide();

        // 隐藏期间改窗口状态不会触发显示；顺手清掉最小化状态，
        // 否则从状态栏恢复时弹出来的还是最小化的窗口。
        if (_window.WindowState != WindowState.Normal) _window.WindowState = WindowState.Normal;
    }

    /// <summary>恢复并激活主窗口；窗口已经在桌面上时只把它调到最前。</summary>
    public void ShowWindow()
    {
        if (_disposed) return;

        if (!_window.IsVisible)
        {
            _window.Show();
            _window.WindowState = WindowState.Normal;
        }
        else if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _icon.Dispose();
    }
}