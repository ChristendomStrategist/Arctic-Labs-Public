using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Hearthstone.UI;

namespace HearthstoneAccess
{
    // What the game queued each dialog with: every one passes through DialogManager.ProcessRequest with its type and
    // its data (the dialog-request hook), kept here with the dialog for its reader (Screens/Dialogs) and logged ("popup
    // data: ..."), so a dialog nobody has written a reader for yet can be added from a player's log.
    internal static class PopupData
    {
        internal sealed class Request
        {
            public string Type;     // DialogManager.DialogType
            public object Info;     // the request's data (AlertPopup.PopupInfo, a dialog's own Info...)
            public bool IsWidget;
            public IDataModel Model; // a widget popup's data model, when the request gives one
        }

        private static readonly ConditionalWeakTable<DialogBase, Request> s_requests = new ConditionalWeakTable<DialogBase, Request>();

        internal static void Register()
        {
            Hooks.Prefix("dialog-request", (instance, args) =>
            {
                try
                {
                    Note(args[0] as DialogManager.DialogRequest, args[1] as DialogBase);
                }
                catch (Exception e)
                {
                    ModLog.Error("popup data: " + e.Message);
                }
                return false;
            });
        }

        internal static Request For(DialogBase dialog) => dialog != null && s_requests.TryGetValue(dialog, out var r) ? r : null;

        private static void Note(DialogManager.DialogRequest request, DialogBase dialog)
        {
            if (request == null || dialog == null)
            {
                return;
            }
            // (TryGetValue and Add only: the game's trimmed mscorlib has no GetValue, and Remove isn't needed)
            if (!s_requests.TryGetValue(dialog, out var r))
            {
                r = new Request();
                s_requests.Add(dialog, r);
            }
            r.Type = request.m_type.ToString();
            r.Info = request.m_info;
            r.IsWidget = request.m_isWidget;
            r.Model = request.m_dataModel;
            var parts = new List<string>();
            if (r.Info != null)
            {
                parts.Add(r.Info.GetType().Name + " " + Describe(r.Info));
            }
            if (r.Model != null)
            {
                parts.Add(DescribeModel(r.Model));
            }
            ModLog.Info($"popup data: {r.Type} ({dialog.GetType().Name}{(r.IsWidget ? ", widget" : "")}): {(parts.Count == 0 ? "no data" : string.Join("; ", parts.ToArray()))}");
        }

        // ---------- what the data holds (log only) ----------

        private static string Describe(object info)
        {
            var parts = new List<string>();
            foreach (var f in info.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string v;
                try
                {
                    v = Value(f.GetValue(info));
                }
                catch (Exception)
                {
                    continue;
                }
                if (v != null && parts.Count < 16)
                {
                    parts.Add(f.Name + " " + v);
                }
            }
            return parts.Count == 0 ? "(nothing to say)" : string.Join(", ", parts.ToArray());
        }

        private static string DescribeModel(IDataModel model)
        {
            var parts = new List<string>();
            try
            {
                foreach (var p in model.Properties)
                {
                    if (parts.Count >= 16)
                    {
                        break;
                    }
                    if (model.GetPropertyValue(p.PropertyId, out var value))
                    {
                        var v = Value(value);
                        if (v != null)
                        {
                            parts.Add(p.PropertyDisplayName + " " + v);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                parts.Add("(couldn't read: " + e.Message + ")");
            }
            return model.DataModelDisplayName + " {" + string.Join(", ", parts.ToArray()) + "}";
        }

        // Things a popup could say: text, numbers, flags that are on, choices, how many items; not callbacks or objects
        private static string Value(object v)
        {
            switch (v)
            {
                case null:
                    return null;
                case string s:
                    s = s.Replace("\r", "").Replace("\n", " / ").Trim();
                    return s.Length == 0 ? null : "\"" + (s.Length > 160 ? s.Substring(0, 160) + "..." : s) + "\"";
                case bool b:
                    return b ? "yes" : null;
                case Enum e:
                    return e.ToString();
                case int i:
                    return i == 0 ? null : i.ToString(CultureInfo.InvariantCulture);
                case long l:
                    return l == 0 ? null : l.ToString(CultureInfo.InvariantCulture);
                case float f:
                    return f == 0 ? null : f.ToString("0.##", CultureInfo.InvariantCulture);
                case IDataModel m:
                    return m.DataModelDisplayName;
                case ICollection c:
                    return c.Count == 0 ? null : c.Count + " items";
                default:
                    return null;
            }
        }
    }
}
