using System;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml.Controls;

namespace NovReader.Mega
{
    internal static class BookShare
    {
        private static DataTransferManager _manager;
        private static string _pending;
        private static int _sequence;

        internal static async void Show(string title, string author, Models.BookSource source)
        {
            Cancel();
            var sequence = _sequence;
            try
            {
                if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException();
                var sourceId = PublicSources.Identify(source);
                var choice = new CheckBox { Content = "附带公开书源标识", IsChecked = false,
                    Visibility = sourceId == null ? Windows.UI.Xaml.Visibility.Collapsed : Windows.UI.Xaml.Visibility.Visible };
                var panel = new StackPanel();
                panel.Children.Add(new TextBlock { Text = sourceId == null ?
                    "将分享书名、作者和搜索链接。当前书源不在可分享的公开目录中。" :
                    "将分享书名、作者和搜索链接。选中后，接收方也可以识别并导入 " +
                    PublicSources.Resolve(sourceId).Name + "。不会分享规则、凭据或进度。",
                    TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap });
                panel.Children.Add(choice);
                var answer = await Services.Dialogs.ShowAsync(new ContentDialog { Title = "分享书籍",
                    Content = panel, PrimaryButtonText = "分享", SecondaryButtonText = "取消" });
                if (answer != ContentDialogResult.Primary || sequence != _sequence) return;
                _pending = BookLink.Message(title, author, choice.IsChecked == true ? sourceId : null);
                _manager = DataTransferManager.GetForCurrentView();
                _manager.DataRequested += Send;
                DataTransferManager.ShowShareUI();
            }
            catch (Exception)
            {
                Cancel();
                await Services.Dialogs.ShowAsync(new ContentDialog { Title = "无法分享书籍",
                    Content = "请检查书名和系统分享设置后重试。", PrimaryButtonText = "关闭" });
            }
        }

        private static void Send(DataTransferManager sender, DataRequestedEventArgs args)
        {
            try
            {
                if (_pending == null) return;
                args.Request.Data.Properties.Title = "MobileCore Read · 分享书籍";
                args.Request.Data.SetText(_pending);
            }
            finally { Cancel(); }
        }

        internal static void Cancel()
        {
            _sequence++;
            if (_manager != null) _manager.DataRequested -= Send;
            _manager = null;
            _pending = null;
        }
    }
}
