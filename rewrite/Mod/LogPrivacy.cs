using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The log can be sent to the project's public Issues page from the mod options (LogReport), so it never holds other
    // people's names, chat, or what was typed. Every line is cleaned as it's written (ModLog.Write), and again when
    // it's sent:
    // - names: the player's own ([you]), friends' ([friend]: BattleTag and real name), friend requests, recent and
    //   nearby players, everyone in the party, invited to it or inviting you to one, and every person in the current game
    //   ([player]: opponents, a Duos partner, the Battlegrounds lobby). They're gathered from the game once a second, and
    //   right before a spoken line is written (ModLog.Speech). A word shaped like a BattleTag is replaced
    //   even when it isn't known. In Chinese, Japanese, Korean and Thai text a name counts as a word next to letters of
    //   those scripts too (LogText.ReplaceNames).
    //   A name is looked for as it's written and as it's said (LogText.AsSaid).
    // - chat: each message is registered before it's said (ChatHistory.Sentence), and becomes [chat message].
    // - typing: while a text box has the focus, and for a second after, what's said and the debug lines aren't written
    //   ([said while typing]). The echo says each character, so a chat message would be spelled out.
    // - the home folder's path (it holds the computer's user name) becomes ~.
    // Every log file starts with Marker, and each session's start line follows one, so LogReport sends only lines
    // written this way. A log without it, from an early version of the mod, is kept whole as "HearthstoneAccess (older
    // version).log" (ModLog.Open), and never sent. The number in Marker goes up when a gap here is closed (2: chat
    // typed without capitals, and names on a second game account; 3: a name that begins with a small letter, said at the
    // start of a sentence; 4: someone in a party whom the game knows only from the party; 5: VoiceOver timing lines
    // that repeated typed text), so lines written with the gap aren't sent either.
    internal static class LogPrivacy
    {
        internal const string Marker = "Log privacy 5: other people's names, chat messages and typed text are left out of this log";

        // The names by first character (LogText.Index). Replaced as a whole when a name is added, so the log can read
        // it from any thread.
        private static volatile Dictionary<char, LogText.Name[]> s_index = new Dictionary<char, LogText.Name[]>();
        private static readonly Dictionary<string, string> s_labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly object s_lock = new object();

        private static volatile bool s_typing;
        private static float s_typingUntil;
        private static float s_nextGather;
        private static readonly HashSet<string> s_failed = new HashSet<string>();

        private static string s_home;
        private static bool s_homeLooked;

        // The names are also gathered right before a spoken line is written (BeforeSpeech, at most once a frame): a
        // name can be said in the same second the game first has it (a new opponent's, a Battlegrounds lobby's, a
        // spectator invite's), before the once-a-second round has seen it, and a report sent in a later session
        // couldn't clean it, since the game no longer lists that person. This is the frame they were last gathered in
        // (-1: not yet).
        private static int s_gatheredFrame = -1;

        // Every frame (AccessBehaviour.Frame): whether a text box has the focus, and once a second the names
        internal static void Frame(float now)
        {
            // The same check the key routing makes each frame (never throws)
            bool typing = Game.GameBinding.IsTextInputActive();
            if (typing)
            {
                s_typingUntil = now + 1f;
            }
            s_typing = typing || now < s_typingUntil;

            if (now < s_nextGather)
            {
                return;
            }
            s_nextGather = now + 1f;
            TryGather();
        }

        // A key reached a text box (TextBoxKeys): what's said for it isn't written, whatever this frame's check found
        internal static void Typing()
        {
            s_typing = true;
            s_typingUntil = UnityEngine.Time.realtimeSinceStartup + 1f;
        }

        // Right before a spoken line is written (ModLog.Speech, on the game's thread): the names, at most once a frame,
        // from the first gather on (Frame makes it)
        internal static void BeforeSpeech()
        {
            if (s_gatheredFrame >= 0 && s_gatheredFrame != UnityEngine.Time.frameCount)
            {
                TryGather();
            }
        }

        // Right before a social toast is said (PopupHooks): its name can arrive in the same moment, after this frame's
        // gather (a friend coming online)
        internal static void GatherNow() => TryGather();

        // On the game's thread only (Frame, BeforeSpeech, GatherNow)
        private static void TryGather()
        {
            s_gatheredFrame = UnityEngine.Time.frameCount;
            Gather(GatherPeople);
            Gather(GatherGame);
            Gather(GatherPartyInvites);
            Gather(GatherParty);
        }

        // Each on its own: when one of them can't be read, the names it already had and those of the others are still
        // left out
        private static void Gather(Action<List<LogText.Name>> from)
        {
            var found = new List<LogText.Name>();
            try
            {
                from(found);
            }
            catch (Exception e)
            {
                if (s_failed.Add(from.Method.Name))
                {
                    ModLog.Error($"log privacy: couldn't gather all the names to leave out ({from.Method.Name}): " + e.Message);
                }
            }
            AddWithSaid(found, 2);
        }

        // A chat message about to be said, and the whole sentence saying it
        internal static void HideChat(string message, string sentence)
        {
            var found = new List<LogText.Name>();
            Note(found, sentence, "[chat message]", 3);
            Note(found, message, "[chat message]", 3);
            AddWithSaid(found, 3);
        }

        // Each as it's written and as it's said
        private static void AddWithSaid(List<LogText.Name> found, int minimum)
        {
            int count = found.Count;
            for (int i = 0; i < count; i++)
            {
                foreach (var said in LogText.AsSaid(found[i].Full))
                {
                    Note(found, said, found[i].Label, minimum);
                }
            }
            Add(found);
        }

        // As a line is written: names, chat, and while typing, what's said
        internal static string Clean(string level, string text)
        {
            if (s_typing && (level == "SAY " || level == "SAY!" || level == "DBG "))
            {
                return "[said while typing]";
            }
            return CleanNames(text);
        }

        internal static string CleanNames(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            try
            {
                text = LogText.ReplaceNames(text, s_index);
                text = LogText.ReplaceBattleTags(text, "[player]");
                return LogText.ReplaceFolder(text, Home(), "~");
            }
            catch (Exception)
            {
                // Privacy first: a line that couldn't be checked isn't written
                return "[left out: names couldn't be checked]";
            }
        }

        private static string Home()
        {
            if (!s_homeLooked)
            {
                s_homeLooked = true;
                try
                {
                    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    if (string.IsNullOrEmpty(home))
                    {
                        home = Environment.GetEnvironmentVariable("HOME");
                    }
                    home = home?.TrimEnd('/', '\\');
                    // Not a root folder ("/" or "C:"), which would turn every path into ~
                    if (!string.IsNullOrEmpty(home) && home.Length > 3)
                    {
                        s_home = home;
                    }
                }
                catch (Exception)
                {
                    // No home folder: nothing to replace
                }
            }
            return s_home;
        }

        // The names the game knows now, of friends, recent and nearby players and everyone else. Read from the managers'
        // own instances (s_instance), never through Get(), which would create a manager before the game does.
        private static void GatherPeople(List<LogText.Name> found)
        {
            var presence = Reflect.StaticField<BnetPresenceMgr>(typeof(BnetPresenceMgr), "s_instance");
            NotePlayer(found, presence?.GetMyPlayer(), "[you]");
            var friends = Reflect.StaticField<BnetFriendMgr>(typeof(BnetFriendMgr), "s_instance");
            if (friends != null)
            {
                var list = friends.GetFriends();
                if (list != null)
                {
                    foreach (var friend in list)
                    {
                        NotePlayer(found, friend, "[friend]");
                    }
                }
                var invites = friends.GetReceivedInvites();
                if (invites != null)
                {
                    foreach (var invite in invites)
                    {
                        Note(found, invite?.GetTargetName(), "[player]", 2);
                    }
                }
            }
            var recent = Reflect.StaticField<BnetRecentPlayerMgr>(typeof(BnetRecentPlayerMgr), "s_instance")?.GetRecentPlayers();
            if (recent != null)
            {
                foreach (var player in recent)
                {
                    NotePlayer(found, player, "[player]");
                }
            }
            var nearby = Reflect.StaticField<BnetNearbyPlayerMgr>(typeof(BnetNearbyPlayerMgr), "s_instance")?.GetNearbyPlayers();
            if (nearby != null)
            {
                foreach (var player in nearby)
                {
                    NotePlayer(found, player, "[player]");
                }
            }
            // Everyone else the game has a name for. A friend whose name hadn't arrived isn't in the friends list: the
            // name comes as they come online, and "has come online" is said in that same moment.
            var known = presence?.Field<Blizzard.T5.Core.Map<BnetAccountId, BnetPlayer>>("m_players");
            if (known != null)
            {
                foreach (var player in known.Values)
                {
                    NotePlayer(found, player, "[player]");
                }
            }
        }

        // In a game: people's Battle.net names. Not the names on their banners (Player.GetName): some brawls and bosses
        // put a card's or hero's name there, and the computer's opponents have made-up names.
        private static void GatherGame(List<LogText.Name> found)
        {
            var game = GameState.Get();
            if (game != null)
            {
                var players = game.GetPlayerMap();
                if (players != null)
                {
                    foreach (var player in players.Values)
                    {
                        if (player != null && player.IsHuman())
                        {
                            NotePlayer(found, player.GetBnetPlayer(), player.IsLocalUser() ? "[you]" : "[player]");
                        }
                    }
                }
                // The Battlegrounds lobby (the leaderboard's names)
                var lobby = game.GetPlayerInfoMap();
                if (lobby != null)
                {
                    string hidden = GameStrings.Get("GAMEPLAY_HIDDEN_PLAYER_NAME");
                    foreach (var info in lobby.Values)
                    {
                        var name = info?.GetName();
                        // Not "Player 3", the game's stand-in before the name is known, nor its word for a hidden name
                        if (name != null && name != hidden && !Regex.IsMatch(name, @"^Player \d+$"))
                        {
                            Note(found, name, "[player]", 2);
                        }
                    }
                }
            }
        }

        // Whoever invites you to a party
        private static void GatherPartyInvites(List<LogText.Name> found)
        {
            if (!BattleNet.IsInitialized())
            {
                return;
            }
            foreach (var invite in BnetParty.GetReceivedInvites())
            {
                NoteBattleTag(found, invite.InviterName);
            }
        }

        // The party you're in (Battlegrounds or Mercenaries): its members, who is invited, and whom members would like
        // invited. They can be friends of someone else in it, whom the game knows by the party's own names only.
        private static void GatherParty(List<LogText.Name> found)
        {
            if (!BattleNet.IsInitialized() || !Blizzard.T5.Services.ServiceManager.TryGet<PartyManager>(out var parties) || !parties.IsInParty())
            {
                return;
            }
            foreach (var member in parties.GetMembers())
            {
                NoteBattleTag(found, member.BattleTag);
            }
            foreach (var invite in parties.GetPendingInvites())
            {
                NoteBattleTag(found, invite.InviteeName);
                NoteBattleTag(found, invite.InviterName);
            }
            foreach (var request in BnetParty.GetInviteRequests(parties.GetCurrentPartyId()))
            {
                NoteBattleTag(found, request.TargetName);
                NoteBattleTag(found, request.RequesterName);
            }
        }

        // A BattleTag spoken without its numeric suffix
        private static void NoteBattleTag(List<LogText.Name> found, string tag)
        {
            int number = tag?.IndexOf('#') ?? -1;
            Note(found, number < 0 ? tag : tag.Substring(0, number), "[player]", 2);
        }

        private static void NotePlayer(List<LogText.Name> found, BnetPlayer player, string label)
        {
            if (player == null)
            {
                return;
            }
            Note(found, player.GetBattleTag()?.GetName(), label, 2);
            Note(found, player.GetFullName(), label, 2);
            // Someone who isn't a friend may have the name on any of their games' accounts, not only the first, which is
            // the one GetBattleTag looks at. (GetBestName, which is what's said, is one of these; not asked itself: for
            // the player it can be the game's word for a hidden name.)
            var accounts = player.GetGameAccounts();
            if (accounts != null)
            {
                foreach (var account in accounts.Values)
                {
                    Note(found, account?.GetBattleTag()?.GetName(), label, 2);
                }
            }
        }

        private static void Note(List<LogText.Name> found, string text, string label, int minimum)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length < minimum)
            {
                return;
            }
            lock (s_lock)
            {
                if (s_labels.ContainsKey(text))
                {
                    return;
                }
            }
            found.Add(new LogText.Name { Full = text, Label = label });
        }

        // New names: the lists are rebuilt and swapped in whole (the first label a name gets stays)
        private static void Add(List<LogText.Name> found)
        {
            if (found.Count == 0)
            {
                return;
            }
            lock (s_lock)
            {
                bool added = false;
                foreach (var name in found)
                {
                    if (!s_labels.ContainsKey(name.Full))
                    {
                        s_labels[name.Full] = name.Label;
                        added = true;
                    }
                }
                if (!added)
                {
                    return;
                }
                s_index = LogText.Index(s_labels);
            }
        }
    }
}
