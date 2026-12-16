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
            using (var sha = SHA256.Create())
            {
                var key = (title ?? "").Trim() + "\0" + (author ?? "").Trim();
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

        internal static string Message(string title, string author)
        {
            return "《" + title + "》" + (String.IsNullOrWhiteSpace(author) ? "" : " · " + author) +
                "\n使用 NovReader 从本机书架打开\n" + Prefix + Id(title, author);
        }
    }
}
