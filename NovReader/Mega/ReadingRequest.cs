using System;
using MegaApp.Sdk.Uwp;
using Newtonsoft.Json.Linq;
using NovReader.Models;

namespace NovReader.Mega
{
    internal static class ReadingRequest
    {
        internal const string ClientId = "novreader";
        internal const string Redirect = "novreader://auth/callback";
        internal const string Type = "novreader.reading.started";
        internal static readonly string[] Scopes = { "profile.read", "activity.write", "offline_access" };

        internal static MegaActivityStartRequest Create(string title, BookSource source, bool includeSource)
        {
            title = BookLink.SafeTitle(title);
            if (title == null) return null;
            var data = new JObject { ["title"] = title };
            var id = includeSource ? PublicSources.Identify(source) : null;
            if (id != null) data["source_id"] = id;
            return new MegaActivityStartRequest
            {
                ActivityTypeId = Type,
                ClientActivityId = Guid.NewGuid().ToString("N"),
                ContentRef = new MegaContentRef(ClientId, "novreader.book", BookLink.Digest(title)),
                StartedAtUtc = DateTimeOffset.UtcNow,
                Payload = data
            };
        }

        internal static bool Allowed(AppSharing permissions, string grant, string storedChoice)
        {
            var choice = permissions?.Find(Type);
            return permissions?.AppId == ClientId && permissions.CanPublishLive(Type) &&
                choice != null && (choice.Audience == "self" || choice.Audience == "friends" || choice.Audience == "public") &&
                Guid.TryParse(grant, out var id) && id != Guid.Empty &&
                storedChoice == Key(permissions, grant, choice.Audience);
        }

        internal static string Key(AppSharing permissions, string grant, string audience) =>
            permissions.Account.UserId.ToString("N") + ":" + grant + ":" + audience;
    }
}
