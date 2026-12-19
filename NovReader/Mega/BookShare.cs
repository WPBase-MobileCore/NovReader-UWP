using System;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml.Controls;

namespace NovReader.Mega
{
    internal static class BookShare
    {
        private static DataTransferManager _manager;
        private static string _pending;

        internal static async void Show(string title, string author)
        {
            Cancel();
            try
            {
                if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException();
                _pending = BookLink.Message(title, author);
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
                args.Request.Data.Properties.Title = "NovReader · 分享书籍";
                args.Request.Data.SetText(_pending);
            }
            finally { Cancel(); }
        }

        internal static void Cancel()
        {
            if (_manager != null) _manager.DataRequested -= Send;
            _manager = null;
            _pending = null;
        }
    }
}
