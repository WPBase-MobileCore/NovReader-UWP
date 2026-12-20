using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NovReader.Models;
using NovReader.Services.Legado;

namespace NovReader.Mega
{
    // A share can select one compiled template. It can never supply a URL,
    // header, rule or executable expression. Disabled sources stay disabled.
    internal static class PublicSources
    {
        private static BookSource Template(string name, string host, string query, string list,
            string title, string author, string link, string chapters, string text)
        {
            return new BookSource
            {
                Name = name, Group = "公开书源", Url = "https://" + host, SearchUrl = query,
                Search = new SearchRule { BookList = list, Name = title, Author = author, BookUrl = link },
                Toc = new TocRule { ChapterList = chapters, ChapterName = "text", ChapterUrl = "href" },
                Content = new ContentRule { Content = text }
            };
        }

        internal static IEnumerable<BookSource> Catalog()
        {
            yield return Template("Project Gutenberg", "www.gutenberg.org", "/ebooks/search/?query={{key}}",
                "@css:li.booklink", "@css:.title @text", "@css:.subtitle @text", "@css:a.link @href",
                "@css:a[type^=text/plain]", "text");
            // Fixed, script-free templates for public entries in the reader's
            // source plaza. No remote collection is fetched during activation.
            yield return Template("饭前小说", "www.fanqianxs.com", "/api/search?q={{key}}",
                "$..search[*]", "$..book_name", "$..author", "$..book_list_url",
                "@css:#list dd a", "@css:#htmlContent");
            yield return Template("无错小说", "www.wucuoxs.com", "/api/search?q={{key}}",
                "$..search[*]", "$..book_name", "$..author", "$..book_list_url",
                "@css:#list dd a", "@css:#htmlContent");
            yield return Template("三优小说", "www.3uxs.org", "/tag/?key={{key}}", ".item",
                "a.1@text", "a.2@text", "a.1@href", "@css:#list li a", "@css:.con");
            yield return Template("精华书阁", "m.richvv.com", "/search.html?ie=utf-8&word={{key}}",
                ".searchbook", "a.1@text", ".author@text", "a.1@href", "@css:.chapter li a", "@css:#nr1");
            yield return Template("笔趣阁fun", "www.bqg.fun", "/search.php?searchkey={{key}}",
                "tbody@tr!0", "a.0@text", "td.2@text", "a.0@href", "@css:#list dd a", "@css:#booktext");
        }

        private static string Id(BookSource source) => BookLink.Id("novreader.public.v1", source.Url);

        internal static BookSource Resolve(string id) => id == null ? null : Catalog().FirstOrDefault(s => Id(s) == id);

        internal static string Identify(BookSource source)
        {
            if (source == null || !source.Enabled || !source.IsUsable || !string.IsNullOrWhiteSpace(source.Header)) return null;
            var entry = Catalog().FirstOrDefault(s => s.Url == (source.Url ?? "").TrimEnd('/') &&
                (source.SearchUrl == s.SearchUrl || source.SearchUrl == s.Url + s.SearchUrl));
            if (entry == null) return null;
            // Reject script-bearing variants even though no rules leave the device.
            var definition = LegadoSourceJson.ToJson(source).ToJson().Replace("{{key}}", "");
            if (Regex.IsMatch(definition, @"(?i)@js:|<js|javascript:|\{\{|cookie|authorization|password|access_token|webview"))
                return null;
            return Id(entry);
        }

        internal static bool SameOrigin(string url, BookSource source)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(url) && url.IndexOfAny(new[] { '{', '}', '\\' }) < 0 &&
                Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.UserInfo.Length == 0 &&
                uri.Scheme == "https" && "https://" + uri.Authority == source.Url;
        }
    }
}
