using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MegaApp.Sdk.Uwp;
using NovReader.Models;
using Windows.Storage;
using Windows.UI.Xaml;

namespace NovReader.Mega
{
    // A local opt-in is bound to one user, OAuth grant and audience. A remote
    // grant alone never permits uploading a title. No offline activity queue.
    internal static class ReadingActivity
    {
        private const string Preference = "NovReader.Activity.v1";
        private const string Include = "NovReader.Activity.Source.v1";
        private static readonly PasswordVaultTokenStore Vault = new PasswordVaultTokenStore(ReadingRequest.ClientId);
        private static readonly Lazy<MobileCoreClient> Instance = new Lazy<MobileCoreClient>(() =>
            new MobileCoreClient(new MobileCoreClientOptions
            {
                ClientId = ReadingRequest.ClientId, RedirectUri = ReadingRequest.Redirect
            }, new WindowsMegaApiTransport(), Vault, new WindowsOAuthBrowserLauncher(),
                new PasswordVaultAuthorizationStore(ReadingRequest.ClientId)));
        private static MobileCoreClient Client => Instance.Value;
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static string _grant;
        private static int _revision;
        private static CancellationTokenSource _session;
        private static Task _running = Task.CompletedTask;
        internal static string Status { get; private set; } = "尚未连接 MobileCore。";
        internal static AppSharing Privacy { get; private set; }
        internal static bool Connected { get; private set; }
        internal static bool Busy { get; private set; }
        internal static event Action Changed;

        private static string Read(string key)
        {
            try { return ApplicationData.Current.LocalSettings.Values[key] as string; }
            catch (Exception) { return null; }
        }

        internal static bool Enabled => Read(Preference) != null;
        internal static bool IncludeSource => Enabled && Read(Include) == Read(Preference);
        internal static bool IsCallback(Uri uri) => OAuthPkce.IsMatchingRedirect(uri, ReadingRequest.Redirect);

        private static void Disable()
        {
            ++_revision;
            _ = Stop();
            var values = ApplicationData.Current.LocalSettings.Values;
            values.Remove(Preference);
            values.Remove(Include);
        }

        private static async Task ChangeAsync(Func<Task> operation, string failure)
        {
            if (Busy) return;
            Busy = true;
            Changed?.Invoke();
            try
            {
                await Gate.WaitAsync();
                try { await operation(); }
                finally { Gate.Release(); }
            }
            catch (Exception error)
            {
                Privacy = null;
                Status = error is MegaApiException api && api.StatusCode == 409
                    ? "隐私设置已在其他设备变更，请刷新后重新选择。" : failure;
            }
            finally { Busy = false; Changed?.Invoke(); }
        }

        internal static Task ConnectAsync() => ChangeAsync(async () =>
        {
            Disable();
            await Client.LaunchSignInAsync(ReadingRequest.Scopes);
            Status = "请在浏览器中完成授权。授权后仍需单独开启阅读活动。";
        }, "无法打开登录页，请检查网络后重试。");

        internal static async Task CompleteAsync(Uri uri)
        {
            if (!IsCallback(uri)) return;
            while (Busy) await Task.Delay(50);
            await ChangeAsync(async () =>
            {
                await Client.CompleteSignInAsync(uri);
                Disable();
                await LoadAsync();
            }, "授权未完成，请检查网络或重新连接。");
            await Services.Dialogs.ShowAsync(new Windows.UI.Xaml.Controls.ContentDialog
            {
                Title = "MobileCore 阅读活动", Content = Status + "\n可在「设置」中管理阅读活动。",
                PrimaryButtonText = "知道了"
            });
        }

        internal static Task RefreshAsync() => ChangeAsync(LoadAsync, "未能确认账号或权限。请联网刷新，或断开后重新连接。");

        private static async Task LoadAsync()
        {
            Privacy = null;
            var tokens = await Vault.LoadAsync();
            Connected = tokens != null;
            if (!Connected)
            {
                Disable();
                Status = "尚未连接 MobileCore。";
                return;
            }
            var user = await Client.GetUserInfoAsync();
            if (user.AppId != ReadingRequest.ClientId || user.ConsentId != tokens.ConsentId ||
                !Guid.TryParse(user.ConsentId, out var grant) || grant == Guid.Empty ||
                !(user.Scope ?? "").Split(' ').Contains("activity.write")) throw new InvalidOperationException();
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
            {
                var snapshot = await Client.GetAppSharingAsync(timeout.Token);
                if (!Guid.TryParse(user.Subject, out var id) || id != snapshot.Account.UserId ||
                    snapshot.Find(ReadingRequest.Type) == null) throw new InvalidOperationException();
                _grant = tokens.ConsentId;
                Privacy = snapshot;
                if (!ReadingRequest.Allowed(snapshot, _grant, Read(Preference))) Disable();
                Status = "已连接 @" + user.Username + (snapshot.Account.ActivitySharingEnabled
                    ? Enabled ? " · 已开启" : " · 本机未开启" : " · 请先在账号隐私中允许活动共享。");
            }
        }

        internal static Task EnableAsync(string audience, bool includeSource) => ChangeAsync(async () =>
        {
            Disable();
            var revision = _revision;
            var snapshot = Privacy;
            var tokens = await Vault.LoadAsync();
            if (snapshot == null || !snapshot.Account.ActivitySharingEnabled || tokens?.ConsentId != _grant)
                throw new InvalidOperationException();
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
            {
                var updated = await Client.UpdateActivityAudienceAsync(snapshot, ReadingRequest.Type, audience,
                    realtime: true, cancellationToken: timeout.Token);
                if (revision != _revision) return;
                var key = ReadingRequest.Key(updated, _grant, audience);
                if (!ReadingRequest.Allowed(updated, _grant, key)) throw new InvalidOperationException();
                var values = ApplicationData.Current.LocalSettings.Values;
                if (includeSource) values[Include] = key;
                values[Preference] = key;
                Privacy = updated;
                Status = "已开启。下次阅读时生效。";
            }
        }, "没有开启阅读活动，请联网刷新并检查账号隐私设置。");

        internal static void TurnOff()
        {
            try { Disable(); Status = "本机已停止分享。已发布的历史可在账号隐私中管理。"; }
            catch (Exception) { Status = "无法保存关闭设置，请断开账号或在账号隐私中撤销授权。"; }
            Changed?.Invoke();
        }

        internal static async Task DisconnectAsync()
        {
            TurnOff();
            await ChangeAsync(async () =>
            {
                Privacy = null;
                Connected = false;
                _grant = null;
                await Client.SignOutAsync();
                Status = "已断开 MobileCore。";
            }, "本机已停止分享，无法确认服务器撤销结果。请在账号隐私中检查授权。");
        }

        internal static Task Stop()
        {
            var session = _session;
            _session = null;
            session?.Cancel();
            return _running;
        }

        internal static void Show(string title, BookSource source)
        {
            if (_session != null || Busy || !Window.Current.Visible || !Enabled) return;
            try
            {
                var request = ReadingRequest.Create(title, source, IncludeSource);
                if (request == null) return;
                var session = new CancellationTokenSource();
                _session = session;
                _running = RunAsync(request, session);
            }
            catch (Exception) { Status = "阅读活动不可用，仍可正常阅读。"; }
        }

        private static async Task RunAsync(MegaActivityStartRequest request, CancellationTokenSource session)
        {
            var ct = session.Token;
            Guid id = Guid.Empty;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await Gate.WaitAsync(ct);
                    try
                    {
                        var tokens = await Vault.LoadAsync();
                        var grant = tokens?.ConsentId;
                        if (string.IsNullOrEmpty(grant)) { Disable(); break; }
                        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            deadline.CancelAfter(TimeSpan.FromSeconds(15));
                            var privacy = await Client.GetAppSharingAsync(deadline.Token);
                            ct.ThrowIfCancellationRequested();
                            if (!ReadingRequest.Allowed(privacy, grant, Read(Preference)))
                            {
                                Disable();
                                Status = "阅读活动权限已变更，已停止分享。";
                                break;
                            }
                            if (id == Guid.Empty)
                            {
                                var live = await Client.StartActivityAsync(request, false, deadline.Token);
                                id = live.ActivityId;
                                if (id == Guid.Empty || live.UserId != privacy.Account.UserId ||
                                    live.Audience != privacy.Find(ReadingRequest.Type).Audience)
                                    throw new InvalidOperationException();
                            }
                            else
                            {
                                await Client.HeartbeatActivityAsync(id,
                                    new MegaActivityHeartbeatRequest { OccurredAtUtc = DateTimeOffset.UtcNow }, deadline.Token);
                            }
                        }
                    }
                    finally { Gate.Release(); }
                    await Task.Delay(TimeSpan.FromSeconds(45), ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception error)
            {
                Status = "本次阅读活动已停止。请检查网络和授权。";
                if (_session == session && (error is MegaApiException api && api.IsAuthorizationFailure || error is OAuthClientException))
                    TurnOff();
            }
            finally
            {
                // A lost network or process termination leaves only the server's
                // short live TTL. Never replay the reading session on reconnect.
                if (id != Guid.Empty)
                {
                    try
                    {
                        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                            await Client.EndActivityAsync(id, timeout.Token);
                    }
                    catch (Exception) { }
                }
                if (_session == session) _session = null;
                session.Dispose();
            }
        }
    }
}
