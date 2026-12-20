using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MegaApp.Sdk.Uwp;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NovReader.Mega;
using NovReader.Services.Legado;

namespace NovReader.Tests
{
    // Deliberately restricted to a disposable combined server. Nothing is
    // persisted or redirected, and no existing account or credentials are used.
    internal sealed class LiveReading : IMegaApiTransport, IOAuthBrowserLauncher, IOAuthTokenStore
    {
        private const string Origin = "http://127.0.0.1:57397";
        private readonly HttpClient _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false,
            UseCookies = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(12) };
        private string _login;
        private Uri _callback;
        private OAuthTokenSet _tokens;
        public Task<OAuthTokenSet> LoadAsync() => Task.FromResult(_tokens);
        public Task SaveAsync(OAuthTokenSet value) { _tokens = value; return Task.CompletedTask; }
        public Task ClearAsync() => SaveAsync(null);

        public async Task<bool> LaunchAsync(Uri uri)
        {
            var response = await SendAsync("GET", uri.AbsoluteUri, _login, null, CancellationToken.None);
            return response.StatusCode == 302 && OAuthPkce.IsMatchingRedirect(_callback, ReadingRequest.Redirect);
        }

        public async Task<MegaApiResponse> SendAsync(string method, string url, string accessToken,
            string json, CancellationToken ct)
        {
            if (!url.StartsWith(Origin + "/", StringComparison.Ordinal)) throw new InvalidOperationException();
            using (var request = new HttpRequestMessage(new HttpMethod(method), url))
            {
                if (accessToken != null) request.Headers.Add("Authorization", "Bearer " + accessToken);
                if (json != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using (var response = await _http.SendAsync(request, ct))
                {
                    Console.WriteLine(method + " " + request.RequestUri.AbsolutePath + " " + (int)response.StatusCode);
                    if ((int)response.StatusCode == 302) _callback = response.Headers.Location;
                    return new MegaApiResponse((int)response.StatusCode, await response.Content.ReadAsStringAsync());
                }
            }
        }

        internal static async Task<int> VerifyAsync()
        {
            var transport = new LiveReading();
            var ct = CancellationToken.None;
            using (transport._http)
            using (var sdk = new MobileCoreClient(new MobileCoreClientOptions { ClientId = ReadingRequest.ClientId,
                RedirectUri = ReadingRequest.Redirect, ApiBaseUrl = Origin, AllowInsecureTransport = true },
                transport, transport, transport))
            {
                try
                {
                    var username = "reader" + Guid.NewGuid().ToString("N").Substring(0, 10);
                    var password = "A!23a" + Guid.NewGuid().ToString("N");
                    var register = await transport.SendAsync("POST", Origin + "/api/v1/auth/register", null,
                        JsonConvert.SerializeObject(new { username, password, nickname = username }), ct);
                    TestSuite.Require(register.StatusCode == 201, "register");
                    var login = await transport.SendAsync("POST", Origin + "/api/v1/auth/login", null,
                        JsonConvert.SerializeObject(new { username, password }), ct);
                    transport._login = JObject.Parse(login.Body).Value<string>("accessToken");
                    await sdk.LaunchSignInAsync(ReadingRequest.Scopes);
                    var tokens = await sdk.CompleteSignInAsync(transport._callback);
                    var owner = await sdk.GetUserInfoAsync();
                    TestSuite.Require(owner.AppId == ReadingRequest.ClientId && owner.ConsentId == tokens.ConsentId, "identity");
                    var privacy = await sdk.GetAppSharingAsync(ct);
                    TestSuite.Require(!ReadingRequest.Allowed(privacy, tokens.ConsentId, null), "default off");
                    privacy = await sdk.UpdateActivityAudienceAsync(privacy, ReadingRequest.Type, "friends", realtime: true);
                    var optIn = ReadingRequest.Key(privacy, tokens.ConsentId, "friends");
                    TestSuite.Require(ReadingRequest.Allowed(privacy, tokens.ConsentId, optIn), "authorized");
                    TestSuite.Require(!ReadingRequest.Allowed(privacy, Guid.NewGuid().ToString(), optIn), "grant isolation");
                    foreach (var withSource in new[] { false, true })
                    {
                        var request = ReadingRequest.Create("Alice's Adventures in Wonderland", PublicSources.Catalog().First(), withSource);
                        var live = await sdk.StartActivityAsync(request, false, ct);
                        TestSuite.Require(live.ActivityId != Guid.Empty && live.UserId == privacy.Account.UserId &&
                            live.Audience == "friends" && JToken.DeepEquals(live.Payload, request.Payload), "live");
                        var pulse = await sdk.HeartbeatActivityAsync(live.ActivityId,
                            new MegaActivityHeartbeatRequest { OccurredAtUtc = DateTimeOffset.UtcNow }, ct);
                        TestSuite.Require(JToken.DeepEquals(pulse.Payload, request.Payload), "heartbeat");
                        await sdk.EndActivityAsync(live.ActivityId, ct);
                    }
                    privacy = await sdk.UpdateActivityAudienceAsync(privacy, ReadingRequest.Type, "self", realtime: false);
                    TestSuite.Require(!ReadingRequest.Allowed(privacy, tokens.ConsentId, optIn), "disabled");
                    await sdk.SignOutAsync();
                    Console.WriteLine("PASS NovReader OAuth, audience, live title, optional public ID, heartbeat, end, revoke");
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("FAIL " + ex.GetType().Name + " " + (ex as MegaApiException)?.Code +
                        " " + (ex as OAuthClientException)?.Code);
                    return 1;
                }
            }
        }

        internal static async Task<int> CheckSourceAsync()
        {
            var source = PublicSources.Catalog().First();
            var engine = new LegadoEngine();
            var books = await engine.SearchAsync(source, "Alice's Adventures in Wonderland");
            var book = books.FirstOrDefault(b => b.Name == "Alice's Adventures in Wonderland" &&
                PublicSources.SameOrigin(b.Url, source));
            Console.WriteLine("Gutenberg search results " + books.Count + ", title match " + (book != null));
            if (book == null) return 1;
            await engine.GetBookInfoAsync(book);
            var chapters = await engine.GetChaptersAsync(book);
            Console.WriteLine("Gutenberg detail, entries " + chapters.Count);
            return chapters.Count > 0 ? 0 : 1;
        }
    }
}
