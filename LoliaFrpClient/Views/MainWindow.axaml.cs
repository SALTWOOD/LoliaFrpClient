using System;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;
using LoliaFrpClient.Services;
using LoliaFrpClient.ViewModels;

namespace LoliaFrpClient.Views;

/// <summary>
/// 主窗口。只做导航切换,不含业务逻辑。
/// </summary>
public partial class MainWindow : Window
{
    // 窗口隐藏到状态栏后再次 Show() 会重新触发 Opened，更新检查只做一次。
    private bool _updateChecked;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // 开机自启以 --minimized 拉起：第一次打开就藏进状态栏（此时 Opened 已触发过一次，
        // 再次 Show() 会重新走到这里，所以用 Consume 保证只藏这一次）。
        // 不做首屏刷新，也不弹更新提示——窗口都看不见，弹了也没人点。
        if (App.ConsumeStartMinimized())
        {
            Hide();
            return;
        }

        // 首屏不经过导航事件,补一次取数。从状态栏恢复窗口时再走一遍也无妨,正好刷新数据。
        if (DataContext is MainViewModel viewModel) await viewModel.RefreshAsync();

        // 放在取数之后:更新是次要的,别拖慢首屏。
        if (_updateChecked) return;

        _updateChecked = true;
        if (AppSettings.Current.AutoCheckUpdates) await UpdatePrompt.CheckAndShowAsync(this);
    }

    private async void OnNavigationSelectionChanged(object? sender, FANavigationViewSelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && e.SelectedItem is FANavigationViewItem item)
            await viewModel.NavigateAsync(item.Tag as string);
    }
}