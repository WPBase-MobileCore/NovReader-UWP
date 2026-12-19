using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Foundation.Metadata;
using Windows.Data.Json;
using Windows.System;
using Windows.System.Profile;
using Windows.UI.Xaml.Controls;

namespace MobileCore.Updates
{
    // Anonymous, user-initiated check. No account, device identifier, source list or other app data.
    internal static class StoreUpdates
    {
        private static string Endpoint => MegaApp.Sdk.Uwp.ServiceDirectory.Current.Origin(MegaApp.Sdk.Uwp.MobileService.Updates) + "/api/v1/updates/check";
        private static int _busy;

        internal static async Task<string> CheckAsync()
        {
            if (Interlocked.Exchange(ref _busy, 1) != 0) return "正在检查更新…";
            try
            {
                _ = MegaApp.Sdk.Uwp.ServiceDirectory.RefreshAsync();
                var update = await FindAsync();
                if (update == null) return "商店暂无适合此设备的更新。";
                var dialog = new ContentDialog
                {
                    Title = "发现新版本 " + update.VersionText,
                    Content = "是否在 MobileCore Store 中查看版本说明和安装选项？",
                    PrimaryButtonText = "查看更新",
                    SecondaryButtonText = "稍后"
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return "可更新至 " + update.VersionText + "。";
                return await OpenAsync(update.Slug) ? "已打开更新页面。" : "未能打开商店或浏览器。";
            }
            catch (OperationCanceledException) { return "检查更新超时，请稍后重试。"; }
            catch (Exception) { return "无法检查更新，请检查网络连接后重试。"; }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }

        private static async Task<UpdateCandidate> FindAsync()
        {
            var id = Package.Current.Id;
            var v = id.Version;
            var installed = new Version(v.Major, v.Minor, v.Build, v.Revision);
            var a = id.Architecture.ToString();
            ulong packed = UInt64.Parse(AnalyticsInfo.VersionInfo.DeviceFamilyVersion);
            var system = new Version((int)(packed >> 48), (int)(packed >> 32 & 65535),
                (int)(packed >> 16 & 65535), (int)(packed & 65535));
            var current = new JsonObject
            {
                ["identityName"] = JsonValue.CreateStringValue(id.Name),
                ["publisher"] = JsonValue.CreateStringValue(id.Publisher),
                ["version"] = JsonValue.CreateStringValue(installed.ToString()),
                ["architecture"] = JsonValue.CreateStringValue(a),
                ["systemVersion"] = JsonValue.CreateStringValue(system.ToString())
            };
            var request = new JsonObject
            {
                ["systemVersion"] = JsonValue.CreateStringValue(system.ToString()),
                ["channel"] = JsonValue.CreateStringValue(UpdateCandidate.Channel),
                ["deviceFamily"] = JsonValue.CreateStringValue(AnalyticsInfo.VersionInfo.DeviceFamily),
                ["installedPackages"] = new JsonArray { current }
            };
            using (var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 256 * 1024 })
            using (var body = new StringContent(request.Stringify(), Encoding.UTF8, "application/json"))
            using (var response = await http.PostAsync(Endpoint, body))
            {
                response.EnsureSuccessStatusCode();
                var items = JsonObject.Parse(await response.Content.ReadAsStringAsync()).GetNamedArray("items");
                foreach (var value in items)
                {
                    var entry = value.GetObject();
                    var package = entry.GetNamedObject("package");
                    if (!UpdateCandidate.AcceptsChannel(entry.GetNamedString("channel", ""))) continue;
                    if (entry.GetNamedString("identityName") != id.Name ||
                        entry.GetNamedString("latestVersion") != package.GetNamedString("version")) continue;
                    var candidate = new UpdateCandidate
                    {
                        Slug = entry.GetNamedString("applicationSlug"),
                        Identity = package.GetNamedString("identityName"),
                        Publisher = package.GetNamedString("publisher"),
                        Architecture = package.GetNamedString("architecture"),
                        VersionText = package.GetNamedString("version"),
                        Signature = package.GetNamedString("signatureStatus"),
                        Minimum = package.GetNamedString("minSystemVersion"),
                        Maximum = package.ContainsKey("maxSystemVersion") &&
                            package["maxSystemVersion"].ValueType != JsonValueType.Null
                            ? package.GetNamedString("maxSystemVersion") : null
                    };
                    if (candidate.Matches(id.Name, id.Publisher, a, installed, system)) return candidate;
                }
                return null;
            }
        }

        private static async Task<bool> OpenAsync(string slug)
        {
            try
            {
                var uri = new Uri("mobilecore://store/update/" + slug);
                if ((!ApiInformation.IsMethodPresent("Windows.System.Launcher", "QueryUriSupportAsync", 2) ||
                     await Launcher.QueryUriSupportAsync(uri, LaunchQuerySupportType.Uri) == LaunchQuerySupportStatus.Available) &&
                    await Launcher.LaunchUriAsync(uri)) return true;
            }
            catch (Exception) { /* No registered Store or launch unavailable. */ }
            try { return await Launcher.LaunchUriAsync(new Uri("https://store.wpbase.org/Apps/" + slug + "#versions")); }
            catch (Exception) { return false; }
        }
    }
}
