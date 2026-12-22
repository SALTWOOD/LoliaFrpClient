using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LoliaFrpClient.Core;
using LoliaFrpClient.Services;
using LoliaFrpClient.ViewModels;
using LoliaFrpClient.Views;

namespace LoliaFrpClient;

public partial class App : Application
{
    // 开机自启带 --minimized 拉起时置位；主窗口首次打开时消费一次，直接藏进状态栏。
    private static bool _startMinimized;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var session = new ApiSession();

        session.UnauthorizedDetected += session.SignOut;
        ApiSession.Initialize(session);

        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                var mainWindow = new MainWindow
                {
                    DataContext = new MainViewModel()
                };

                desktop.MainWindow = mainWindow;
                desktop.Exit += (_, _) => Shutdown(session);

                if (OperatingSystem.IsMacOS())
                {
                    KeepRunningInDock(desktop, mainWindow);
                }
                else if (OperatingSystem.IsWindows())
                {
                    // 程序目录被移动/升级后，把开机自启项修正到当前 exe 路径。
                    AutoStart.RefreshIfEnabled();
                    AttachTray(desktop, mainWindow);
                }

                break;

            case ISingleViewApplicationLifetime singleView:
                singleView.MainView = new MobileShellView
                {
                    DataContext = new MainViewModel()
                };
                break;
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    ///     主窗口本次打开是否应该直接藏进状态栏（<c>--minimized</c>，仅 Windows 桌面端）。
    ///     只生效一次：之后从状态栏恢复窗口时照常显示。
    /// </summary>
    internal static bool ConsumeStartMinimized()
    {
        if (!_startMinimized) return false;

        _startMinimized = false;
        return true;
    }

    private void KeepRunningInDock(IClassicDesktopStyleApplicationLifetime desktop, Window window)
    {
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        window.Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.WindowClosing || e.IsProgrammatic) return;

            e.Cancel = true;
            window.Hide();
        };

        if (this.TryGetFeature<IActivatableLifetime>() is not { } activatable) return;

        activatable.Activated += (_, e) =>
        {
            if (e.Kind != ActivationKind.Reopen) return;

            window.Show();
            window.Activate();
        };
    }

    // Windows 状态栏（系统托盘）：关闭 / 最小化默认收进状态栏，进程与隧道留在后台。
    private void AttachTray(IClassicDesktopStyleApplicationLifetime desktop, Window window)
    {
        // 保留「关掉主窗口就退出」的原有语义；要隐藏时在 Closing 里取消关闭。
        desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

        _startMinimized = Environment.GetCommandLineArgs().Any(a =>
            string.Equals(a, AutoStart.MinimizedArgument, StringComparison.OrdinalIgnoreCase));

        // 托盘菜单的「退出」走 desktop.Shutdown()，与关闭窗口一样会触发 Exit，
        // 由 Shutdown(session) 收掉 frpc 子进程。
        var tray = new StatusTray(this, window, () => desktop.Shutdown());
        desktop.Exit += (_, _) => tray.Dispose();

        window.Closing += (_, e) =>
        {
            // ApplicationShutdown（托盘退出 / desktop.Shutdown）与 OSShutdown 放行；
            // 只有用户点窗口的关闭按钮才按设置拦截。
            if (e.CloseReason != WindowCloseReason.WindowClosing || e.IsProgrammatic) return;
            if (!AppSettings.Current.CloseToTray) return;

            e.Cancel = true;
            tray.HideToTray();
        };

        window.PropertyChanged += (_, e) =>
        {
            if (e.Property != Window.WindowStateProperty) return;
            if (window.WindowState != WindowState.Minimized) return;
            if (!AppSettings.Current.MinimizeToTray) return;

            tray.HideToTray();
        };
    }

    private static void Shutdown(ApiSession session)
    {
        // frpc runs as a child process and does not exit with us. Leaving it behind keeps
        // the tunnel occupied and makes the next start fight the orphan.
        FrpcProcessManager.Current.Dispose();
        session.Dispose();
        CrashReporting.Shutdown();
    }
}