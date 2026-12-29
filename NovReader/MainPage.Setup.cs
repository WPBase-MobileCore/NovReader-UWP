using System;
using System.Threading.Tasks;
using MegaApp.Sdk.Uwp;
using NovReader.Models;
using NovReader.Services;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace NovReader
{
    public sealed partial class MainPage
    {
        private SetupPage _setup;
        private bool _openingLink;

        internal void OpenSetup(bool manual)
        {
            if (_setup?.IsOpen == true || (!manual && _openingLink)) return;
            _setup = SetupPage.Show(SetupHost, "MobileCore Read", ReaderPreferences, AccountOptions, manual);
            if (_setup == null) return;
            HeaderBar.Visibility = ShellSplit.Visibility = Visibility.Collapsed;
            UpdateBackButton(true);
            _setup.Closed += (s, e) =>
            {
                _setup = null;
                HeaderBar.Visibility = ShellSplit.Visibility = Visibility.Visible;
                UpdateBackButton(false);
                (ContentFrame.Content as Views.SettingsPage)?.ReloadSetupChoices();
            };
        }

        internal void OpeningBook()
        {
            _openingLink = true;
            _setup?.Dismiss(false);
        }

        private static void UpdateBackButton(bool visible)
        {
            var manager = SystemNavigationManager.GetForCurrentView();
            manager.AppViewBackButtonVisibility = visible || Nav.Frame.CanGoBack
                ? AppViewBackButtonVisibility.Visible : AppViewBackButtonVisibility.Collapsed;
        }

        private static void ReaderPreferences(SetupSection section)
        {
            var current = AppState.Settings;
            var theme = new ComboBox
            {
                Header = "应用外观",
                ItemsSource = new[] { "跟随系统", "浅色", "深色" },
                SelectedIndex = (int)current.AppTheme,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 12)
            };
            section.Panel.Children.Add(theme);
            var scroll = section.Option("连续滚动阅读", current.PageTurn == PageTurnMode.Scroll);
            var awake = section.Option("阅读时保持屏幕常亮", current.KeepAwake);
            section.Text("在设置中可以调整字号、行距、纸张颜色和缓存。更新通过 MobileCore Store 稳定通道提供。");
            section.SaveAsync = async () =>
            {
                var next = current.Clone();
                next.AppTheme = (AppThemeMode)Math.Max(0, theme.SelectedIndex);
                next.PageTurn = scroll.IsChecked == true ? PageTurnMode.Scroll : PageTurnMode.Page;
                next.KeepAwake = awake.IsChecked == true;
                if (current.AppTheme != next.AppTheme)
                {
                    if (next.AppTheme == AppThemeMode.Dark && current.Theme == ReaderTheme.Day)
                        next.Theme = ReaderTheme.Night;
                    else if (next.AppTheme == AppThemeMode.Light && current.Theme == ReaderTheme.Night)
                        next.Theme = ReaderTheme.Day;
                }
                await AppState.SettingsStore.SaveAsync(next);
                current.AppTheme = next.AppTheme;
                current.Theme = next.Theme;
                current.PageTurn = next.PageTurn;
                current.KeepAwake = next.KeepAwake;
                ThemeManager.Apply(current.AppTheme);
            };
        }

        private static Task AccountOptions(SetupSection section)
        {
            section.Text("无需账号即可阅读。书架、书源和阅读进度保存在本机，不会随账号设置上传。");
            section.Text("在书架、阅读菜单或详情点“分享书籍”，选择 Social 可预览书卡。默认仅分享书名、作者和搜索链接，可单独附带公开书源标识。阅读活动须在「设置」中另行开启。");
            section.Action("管理 MobileCore 账号", () => OpenAccount("/account"));
            section.Action("账号隐私与应用授权", () => OpenAccount("/account/privacy#apps"));
            section.Text("账号设置在系统浏览器中打开。你可以直接点“完成”进入书架。");
            return Task.CompletedTask;
        }

        private static async Task OpenAccount(string path)
        {
            if (!await Launcher.LaunchUriAsync(new Uri(MegaApp.Sdk.Uwp.ServiceDirectory.Current.Origin(MegaApp.Sdk.Uwp.MobileService.Identity) + path)))
                throw new InvalidOperationException();
        }
    }
}
