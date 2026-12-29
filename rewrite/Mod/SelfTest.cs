using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Checks, against the game that's running, the game names the mod depends on (ARCHITECTURE.md section 8). The ones
    // it looks up by reflection are listed in game-names.txt, built into the mod, by the part of the mod that needs
    // them; the table here has what the simple screens (Screens/MatchScreen, PlayScreen, DialogScreen) use. The full
    // result goes to the log at startup.
    internal static class SelfTest
    {
        private sealed class Check
        {
            internal string Part; // the part of the mod that needs it
            internal string Type;
            internal string Member;
            internal bool Found;
            internal bool Listed; // from game-names.txt

            public override string ToString() => Type + "." + Member;
        }

        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // part, type, member: a method, property or field (any overload counts)
        private static readonly string[,] s_names =
        {
            { "match", "GameState", "Get" },
            { "match", "GameState", "GetFriendlySidePlayer" },
            { "match", "GameState", "GetOpposingSidePlayer" },
            { "match", "GameState", "GetOptionsPacket" },
            { "match", "GameState", "GetResponseMode" },
            { "match", "GameState", "GetSelectedNetworkSubOption" },
            { "match", "GameState", "GetSelectedNetworkOption" },
            { "match", "GameState", "GetFriendlyEntityChoices" },
            { "match", "GameState", "IsChosenEntity" },
            { "match", "GameState", "GetChosenEntities" },
            { "match", "GameState", "SetSelectedOptionPosition" },
            { "match", "GameState", "SendChoices" },
            { "match", "GameState", "IsFriendlySidePlayerTurn" },
            { "match", "GameState", "GetTurn" },
            { "match", "GameState", "IsGameOver" },
            { "match", "GameState", "IsMulliganPhase" },
            { "match", "GameState", "GetErrorType" },
            { "match", "GameState", "GetErrorParam" },
            { "match", "GameState", "RegisterOptionsSentListener" },
            { "match", "GameState", "RegisterOptionRejectedListener" },
            { "match", "InputManager", "DoNetworkResponse" },
            { "match", "InputManager", "DoEndTurnButton" },
            { "match", "InputManager", "CancelTargetMode" },
            { "match", "InputManager", "CancelSubOptionMode" },
            { "match", "InputManager", "PermitDecisionMakingInput" },
            { "match", "InputManager", "GetControllersPlayZone" },
            { "match", "ZoneMgr", "PredictZonePosition" },
            { "match", "Player", "GetHandZone" },
            { "match", "Player", "GetBattlefieldZone" },
            { "match", "Player", "GetSecretZone" },
            { "match", "Player", "GetDeckZone" },
            { "match", "Player", "GetNumAvailableResources" },
            { "match", "Entity", "GetCardTextInHand" },
            { "match", "Zone", "GetCards" },
            { "mulligan", "MulliganManager", "ToggleHoldState" },
            { "mulligan", "MulliganManager", "OnMulliganButtonReleased" },
            { "mulligan", "MulliganManager", "GetMulliganButton" },
            { "results", "EndGameScreen", "ContinueEvents" },
            { "results", "EndGameScreen", "IsPlayingBlockingAnim" },
            { "play", "GameMgr", "FindGame" },
            { "play", "GameMgr", "IsFindingGame" },
            { "play", "GameMgr", "CancelFindGame" },
            { "play", "CollectionManager", "GetDecks" },
            { "errors", "PlayErrors", "GetErrorDescription" },
            { "dialogs", "DialogManager", "m_currentDialog" },
            { "dialogs", "DialogManager", "GoBack" },
            { "dialogs", "AlertPopup", "GetInfo" },
            { "dialogs", "AlertPopup", "ButtonPress" },
            { "scenes", "SceneMgr", "GetMode" },
            { "scenes", "UniversalInputManager", "IsTextInputActive" },
        };

        private static List<Check> s_results;

        private static List<Check> Results => s_results ?? (s_results = Run());

        private static List<Check> Run()
        {
            var results = new List<Check>();
            for (int i = 0; i < s_names.GetLength(0); i++)
            {
                var check = new Check { Part = s_names[i, 0], Type = s_names[i, 1], Member = s_names[i, 2] };
                check.Found = Find(check.Type, type => type.GetMember(check.Member, Any).Length > 0);
                results.Add(check);
            }
            string part = "";
            foreach (var raw in ReadList().Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("#@ "))
                {
                    part = line.Substring(3);
                }
                else if (line.Length > 0 && line[0] != '#')
                {
                    var check = CheckListed(line);
                    check.Part = part;
                    results.Add(check);
                }
            }
            return results;
        }

        private static string ReadList()
        {
            try
            {
                using (var stream = typeof(SelfTest).Assembly.GetManifestResourceStream("HearthstoneAccess.game-names.txt"))
                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (Exception e)
            {
                ModLog.Error("self-test: reading the list of names failed: " + e.Message);
                return "";
            }
        }

        // method:Type.Name/2, property:Type.Name (writable), get:Type.Name (readable), Type.Name (a field). Nested
        // types are written Outer/Inner.
        private static Check CheckListed(string line)
        {
            string kind = "field";
            int colon = line.IndexOf(':');
            if (colon > 0)
            {
                kind = line.Substring(0, colon);
                line = line.Substring(colon + 1);
            }
            int dot = line.LastIndexOf('.');
            var check = new Check { Listed = true, Type = line.Substring(0, dot).Replace('/', '+'), Member = line.Substring(dot + 1) };
            int slash = check.Member.IndexOf('/');
            int parameters = slash > 0 ? int.Parse(check.Member.Substring(slash + 1)) : -1;
            string name = slash > 0 ? check.Member.Substring(0, slash) : check.Member;

            // Up through the base classes, as the mod looks them up (Reflect): a private member of a base class isn't
            // found on the class itself
            check.Found = Find(check.Type, type =>
            {
                for (; type != null; type = type.BaseType)
                {
                    if (Declares(type, kind, name, parameters))
                    {
                        return true;
                    }
                }
                return false;
            });
            return check;
        }

        private static bool Declares(Type type, string kind, string name, int parameters)
        {
            const BindingFlags here = Any | BindingFlags.DeclaredOnly;
            switch (kind)
            {
                case "method":
                    return type.GetMember(name, MemberTypes.Method, here).Any(m => parameters < 0 || ((MethodInfo)m).GetParameters().Length == parameters);
                case "property":
                    return type.GetProperty(name, here)?.CanWrite ?? false;
                case "get":
                    return type.GetProperty(name, here)?.CanRead ?? false;
                default:
                    return type.GetField(name, here) != null;
            }
        }

        private static bool Find(string type, Func<Type, bool> has)
        {
            try
            {
                var found = typeof(GameState).Assembly.GetType(type);
                return found != null && has(found);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // What one of the simple screens needs
        internal static bool PartOk(string part, out string missing) => Ok(Results.Where(c => !c.Listed && c.Part == part), out missing);

        // Every name the mod looks up by reflection
        internal static bool ListOk(out string missing) => Ok(Results.Where(c => c.Listed), out missing);

        private static bool Ok(IEnumerable<Check> checks, out string missing)
        {
            missing = string.Join(", ", checks.Where(c => !c.Found).Select(c => c.ToString()).ToArray());
            return missing.Length == 0;
        }

        internal static void LogAll()
        {
            var missing = Results.Where(c => !c.Found).ToList();
            foreach (var check in missing)
            {
                ModLog.Error($"self-test: MISSING {check.Part}: {check}");
            }
            ModLog.Important($"self-test: {Results.Count - missing.Count} of {Results.Count} game names found");
        }
    }
}
