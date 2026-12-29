using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    internal static class FriendPresence
    {
        private const string Option = "ACCESSIBILITY_FRIEND_PRESENCE";
        private enum Notices { Both, Online, Neither }
        private static Notices Setting => (Notices)StoredOptions.GetInt(Option, 0);

        internal static string Label() => Setting switch
        {
            Notices.Online => Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_SIGN_IN", "Friend announcements, online only"),
            Notices.Neither => Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_PRESENCE_OFF", "Friend announcements, off"),
            _ => Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_SIGN_IN_OUT", "Friend announcements, online and offline")
        };

        internal static string Cycle()
        {
            StoredOptions.Set(Option, ((int)Setting + 1) % 3);
            return Label();
        }

        // SocialToastMgr retains only the final message and a sound flag, not
        // the event type. Compare the localized parts surrounding the name.
        internal static bool ShouldRead(string message, bool audible)
        {
            if (string.IsNullOrEmpty(message)) return false;
            bool Matches(string key, string color)
            {
                const string name = "__friend_name__";
                string template = GameStrings.Format(key, color, name);
                int at = template?.IndexOf(name, StringComparison.Ordinal) ?? -1;
                return at >= 0 && template.Length > name.Length && message.Length > template.Length - name.Length
                    && message.StartsWith(template.Substring(0, at), StringComparison.Ordinal)
                    && message.EndsWith(template.Substring(at + name.Length), StringComparison.Ordinal);
            }
            if (Matches("GLOBAL_SOCIAL_TOAST_FRIEND_OFFLINE", "999999ff")) return Setting == Notices.Both;
            if (Matches("GLOBAL_SOCIAL_TOAST_FRIEND_ONLINE", "5ecaf0ff")) return Setting != Notices.Neither;
            return audible;
        }
    }
}
