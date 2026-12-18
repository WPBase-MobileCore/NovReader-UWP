using System;
using System.Text.RegularExpressions;

namespace MobileCore.Updates
{
    // Validate catalog metadata locally. Only the Store can acquire and verify the actual APPX.
    internal sealed class UpdateCandidate
    {
        internal const string Channel = "Stable";
        internal static bool AcceptsChannel(string reported) =>
            String.Equals(reported, Channel, StringComparison.OrdinalIgnoreCase);

        internal string Slug, Identity, Publisher, Architecture, VersionText, Minimum, Maximum, Signature;

        internal bool Matches(string identity, string publisher, string architecture, Version installed, Version system)
        {
            Version minimum, maximum, release;
            return Identity == identity && Publisher == publisher &&
                !String.IsNullOrWhiteSpace(Publisher) && !String.IsNullOrWhiteSpace(Identity) &&
                (String.Equals(Architecture, architecture, StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(Architecture, "Neutral", StringComparison.OrdinalIgnoreCase)) &&
                (Signature == "Present" || Signature == "Verified") &&
                !String.IsNullOrEmpty(Slug) && Regex.IsMatch(Slug, @"\A[a-z0-9][a-z0-9_-]{0,79}\z") &&
                ParseVersion(VersionText, out release) && release > installed &&
                ParseVersion(Minimum, out minimum) && minimum <= system &&
                (String.IsNullOrEmpty(Maximum) || (ParseVersion(Maximum, out maximum) && system <= maximum));
        }

        private static bool ParseVersion(string text, out Version value)
        {
            return Version.TryParse(text, out value) && value.Revision >= 0 && value.Major <= UInt16.MaxValue &&
                value.Minor <= UInt16.MaxValue && value.Build <= UInt16.MaxValue && value.Revision <= UInt16.MaxValue &&
                value.ToString() == text;
        }
    }
}
