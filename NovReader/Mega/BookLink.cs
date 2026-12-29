using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NovReader.Mega
{
    // No book source URL, progress, local file path or credentials enter the link.
    internal static class BookLink
    {
        private const string Prefix = "novreader://book/";
        internal static string Id(string title, string author)
        {
            return Digest((title ?? "").Trim() + "\0" + (author ?? "").Trim());
        }

        internal static string Digest(string key)
        {
            using (var sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key)))
                    .Replace("-", "").ToLowerInvariant();
            }
        }

        internal static string Parse(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri ||
                !Regex.IsMatch(uri.OriginalString, @"\Anovreader://book/[0-9a-f]{64}\z")) return null;
            return uri.OriginalString.Substring(Prefix.Length);
        }

        internal static string SafeTitle(string title)
        {
            // Book names come from untrusted providers. Reject URLs, file
            // paths, request options and control characters, never truncate.
            if (string.IsNullOrWhiteSpace(title) || title.Length > 120 ||
                Regex.IsMatch(title, @"(?i)[\p{Cc}\p{Cf}\\/{}`<>]|(?:https?|file|data|javascript):|www\.|(?:token|key|password|cookie|auth)\s*=|%[a-f0-9]{2}"))
                return null;
            return title.Trim();
        }

        internal static string ParseSearch(Uri uri, out string sourceId)
        {
            sourceId = null;
            if (uri == null || !uri.IsAbsoluteUri || uri.OriginalString.Length > 1600) return null;
            var match = Regex.Match(uri.OriginalString,
                @"\Anovreader://search/?\?title=([^&#?]+)(?:&source_id=([a-f0-9]{64}))?\z");
            if (!match.Success) return null;
            var encoded = match.Groups[1].Value;
            if (Regex.IsMatch(encoded, @"%(?![A-Fa-f0-9]{2})")) return null;
            var title = SafeTitle(Uri.UnescapeDataString(encoded.Replace("+", " ")));
            if (title == null || title.Contains("\uFFFD")) return null;
            if (match.Groups[2].Success) sourceId = match.Groups[2].Value;
            return title;
        }

        internal static string Message(string title, string author, string sourceId = null)
        {
            title = SafeTitle(title) ?? throw new ArgumentException("Invalid book title.");
            author = SafeTitle(author);
            if (sourceId != null && PublicSources.Resolve(sourceId) == null) throw new ArgumentException("Unknown source.");
            return "《" + title + "》" + (author == null ? "" : " · " + author) +
                "\n使用 MobileCore Read 搜索书籍\nnovreader://search?title=" + Uri.EscapeDataString(title) +
                (sourceId == null ? "" : "&source_id=" + sourceId);
        }
    }
}
