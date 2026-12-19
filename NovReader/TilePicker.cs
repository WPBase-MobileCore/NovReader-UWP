using System;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.UI.StartScreen;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace MobileCore.Personalization
{
    // A separate, stable ID keeps live updates and badges on the default tile intact.
    internal static class TilePicker
    {
        private const string Id = "MobileCorePersonal";
        private static bool busy;
        private static Uri Logo(bool color) => new Uri("ms-appx:///Assets/Pin" + (color ? "Color" : "Clear") + ".png");

        private static RadioButton Choice(bool color, bool selected)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new Image { Width = 60, Height = 60, Source = new BitmapImage(Logo(color)) });
            row.Children.Add(new TextBlock { Text = color ? "带底色" : "透明图标", VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0) });
            return new RadioButton { Content = row, GroupName = Id, IsChecked = selected, Margin = new Thickness(0,4,0,4) };
        }

        public static async Task ShowAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                var settings = ApplicationData.Current.LocalSettings.Values;
                bool colored = settings[Id] as bool? ?? false;
                bool pinned = SecondaryTile.Exists(Id);
                var body = new StackPanel();
                var color = Choice(true, colored);
                body.Children.Add(Choice(false, !colored));
                body.Children.Add(color);
                body.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,12,0,0),
                    Text = "个性磁贴用于启动应用，原动态磁贴不变。透明区域跟随系统的开始屏幕设置。" });
                var dialog = new ContentDialog { Title = "个性磁贴", Content = body,
                    PrimaryButtonText = pinned ? "更新磁贴" : "固定到开始屏幕", SecondaryButtonText = "取消" };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
                colored = color.IsChecked == true;
                var tile = pinned ? new SecondaryTile(Id) :
                    new SecondaryTile(Id, Package.Current.DisplayName, "personalTile", Logo(colored), TileSize.Square150x150);
                tile.VisualElements.Square150x150Logo = Logo(colored);
                tile.VisualElements.Square71x71Logo = Logo(colored);
                tile.VisualElements.Square44x44Logo = Logo(colored);
                tile.VisualElements.ShowNameOnSquare150x150Logo = false;
                if (pinned ? await tile.UpdateAsync() : await tile.RequestCreateAsync())
                    settings[Id] = colored;
                else if (pinned) throw new InvalidOperationException();
            }
            catch (Exception)
            {
                try { await new Windows.UI.Popups.MessageDialog("系统未能固定或更新磁贴，请检查开始屏幕设置并重试。").ShowAsync(); }
                catch (Exception) { /* Another system surface is active. */ }
            }
            finally { busy = false; }
        }
    }
}
