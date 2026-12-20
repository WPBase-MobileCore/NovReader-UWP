using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using NovReader.Mega;

namespace NovReader.Tests
{
    public static class MegaPrivacyTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static IEnumerable<TestCase> Cases()
        {
            yield return new TestCase("NovReader 深链", "仅匹配同名同作者并拒绝外部指令", delegate
            {
                var id = BookLink.Id("合成书名", "合成作者");
                var link = "novreader://book/" + id;
                TestSuite.Equal(id, BookLink.Parse(new Uri(link)), "解析合法本地链接");
                TestSuite.Require(BookLink.Id("合成书名", "另一作者") != id, "作者应参与本地匹配");
                TestSuite.Require(BookLink.Parse(new Uri(link + "?command=open")) == null, "拒绝附加参数");
                TestSuite.Require(BookLink.Parse(new Uri("novreader://book/https%3A%2F%2Fexample.org")) == null, "拒绝书源 URL");
                TestSuite.Require(BookLink.Parse(new Uri("novreader://other/" + id)) == null, "拒绝其他主机");
                var message = BookLink.Message("合成书名", "合成作者");
                string source;
                TestSuite.Equal("合成书名", BookLink.ParseSearch(new Uri(message.Split('\n')[2]), out source), "搜索链接");
                TestSuite.Require(source == null, "默认无书源");
            });
            yield return new TestCase("MobileCore 隐私", "活动和书卡只可携带已知公开目录标识", delegate
            {
                foreach (var provider in PublicSources.Catalog())
                {
                    var id = PublicSources.Identify(provider);
                    TestSuite.Require(id != null && id.Length == 64 && PublicSources.Resolve(id).Url == provider.Url, "双向映射");
                    var request = ReadingRequest.Create("查找 A+B & C", provider, false);
                    TestSuite.Require(request.Payload.Count == 1 && request.DeviceId == null, "默认仅书名");
                    var optedIn = ReadingRequest.Create("查找 A+B & C", provider, true);
                    TestSuite.Require(optedIn.Payload.Count == 2 && (string)optedIn.Payload["source_id"] == id, "显式附带公开标识");
                    TestSuite.NotContains(Newtonsoft.Json.JsonConvert.SerializeObject(optedIn), provider.Url, "不透露网址");
                    var text = BookLink.Message("查找 A+B & C", "", id);
                    string parsed;
                    TestSuite.Equal("查找 A+B & C", BookLink.ParseSearch(new Uri(text.Split('\n')[2]), out parsed), "标题编码");
                    TestSuite.Equal(id, parsed, "公开标识往返");
                    provider.Header = "Authorization: Bearer private";
                    TestSuite.Require(PublicSources.Identify(provider) == null, "拒绝认证书源");
                    provider.Header = "";
                    provider.Content.Content = "@js:unsafe";
                    TestSuite.Require(PublicSources.Identify(provider) == null, "拒绝脚本");
                }
            });
            yield return new TestCase("MobileCore 隐私", "拒绝来源指令和伪造书名", delegate
            {
                foreach (var query in new[] { "A&title=B", "A&url=http://example.org", "A#fragment",
                    "https%3A%2F%2Fexample.org", "%0A", "A&source_id=%20", "%257B%257Bjs", "A&script=1" })
                {
                    string source;
                    TestSuite.Require(BookLink.ParseSearch(new Uri("novreader://search?title=" + query), out source) == null, "拒绝非法链接");
                }
                TestSuite.Require(ReadingRequest.Create("https://private.invalid/path", null, true) == null, "拒绝 URL");
                TestSuite.Require(ReadingRequest.Create(new string('A', 121), null, false) == null, "拒绝超长标题");
            });
            yield return new TestCase("MobileCore 隐私", "默认关闭且缺少令牌时不能分享", delegate
            {
                var adapter = new MegaNovReaderAdapter(new MegaNovReaderOptions());
                TestSuite.Require(!adapter.CanShare, "默认应关闭");
                TestSuite.Throws<InvalidOperationException>(delegate
                {
                    adapter.CreateBookRegistration("book-1", "书名", "作者");
                }, "关闭时应拒绝注册");
            });

            yield return new TestCase("MobileCore 隐私", "书籍注册只包含公开最小字段且 audience=self", delegate
            {
                var adapter = new MegaNovReaderAdapter(new MegaNovReaderOptions
                {
                    Enabled = true,
                    AccessToken = "test-token",
                    AppId = "novreader-app"
                });
                var payload = adapter.CreateBookRegistration("book-1", "合成书名", "合成作者", "https://cdn.test/cover.jpg");
                var json = JsonSerializer.Serialize(payload, JsonOptions);
                TestSuite.Contains(json, "\"audience\":\"self\"", "默认仅自己可见");
                TestSuite.Contains(json, "\"content_type_id\":\"novreader.book\"", "内容类型");
                TestSuite.Contains(json, "\"provider_content_id\":\"book-1\"", "稳定内容 ID");
                TestSuite.NotContains(json, "password", "不包含密码");
                TestSuite.NotContains(json, "cookie", "不包含 Cookie");
                TestSuite.NotContains(json, "access_token", "不包含访问令牌");
                TestSuite.NotContains(json, "progress", "不包含阅读进度");
                TestSuite.NotContains(json, "source_url", "不包含书源地址");
                TestSuite.NotContains(json, "local_path", "不包含本地路径");
            });

            yield return new TestCase("MobileCore 隐私", "未显式选择的短书摘被拒绝", delegate
            {
                var adapter = new MegaNovReaderAdapter(new MegaNovReaderOptions
                {
                    Enabled = true,
                    AccessToken = "test-token",
                    AppId = "novreader-app"
                });
                TestSuite.Throws<ArgumentException>(delegate
                {
                    adapter.CreateBookRegistration("book-1", "书名", "作者", null, "用户没有主动选择的书摘");
                }, "书摘必须由 UI 显式选择");
            });

            yield return new TestCase("MobileCore 隐私", "阅读活动不包含进度、设备或书源凭据", delegate
            {
                var adapter = new MegaNovReaderAdapter(new MegaNovReaderOptions
                {
                    Enabled = true,
                    AccessToken = "test-token",
                    AppId = "novreader-app"
                });
                var payload = adapter.CreateReadingActivity("book-1", "合成书名");
                var json = JsonSerializer.Serialize(payload, JsonOptions);
                TestSuite.Contains(json, "\"activity_type_id\":\"novreader.reading.started\"", "活动类型");
                TestSuite.Contains(json, "\"title\":\"合成书名\"", "最小展示字段");
                TestSuite.NotContains(json, "progress", "不包含进度");
                TestSuite.NotContains(json, "cookie", "不包含凭据");
                TestSuite.NotContains(json, "source_url", "不包含书源地址");
                TestSuite.NotContains(json, "local_path", "不包含本地路径");
            });

            yield return new TestCase("MobileCore 隐私", "深链转义书籍 ID 且不自动执行动作", delegate
            {
                var adapter = new MegaNovReaderAdapter(new MegaNovReaderOptions());
                TestSuite.Equal("novreader://book/..%2Fbook%201", adapter.CreateBookDeepLink("../book 1"), "深链 ID 转义");
            });
        }
    }
}
